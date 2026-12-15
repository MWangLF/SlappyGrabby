"""Bake the preview's two faces at 64 dark amounts. Run with Python, Pillow, numpy and opencv-python."""
from math import atan2, cos, sin
from pathlib import Path

import cv2
import numpy as np
from PIL import Image


ART = Path(__file__).resolve().parents[2] / 'source' / 'HeartUi'
SHEET = Image.open(ART / 'peach_violet.png').convert('RGBA')
ATLAS = Image.new('RGBA', (1680, 2688))


def smooth(x):
    x = min(1, max(0, x))
    return x * x * (3 - 2 * x)


def cut(rect, sample):
    pixels = np.array(SHEET.crop(rect))
    _, labels = cv2.connectedComponents((pixels[:, :, 3] > 0).astype('uint8'))
    pixels[labels != labels[sample]] = 0
    return pixels


def bodies(d):
    # Same connected components and eye replacements as theme-preview/build.py.
    x = 412 * d
    pair = cut((x, 490, x + 400, 670), (110, 150))
    original = pair[94:138, 102:300].copy()
    for x0, y0, x1, y1 in [(107, 96, 121, 117), (162, 103, 176, 124),
                           (222, 111, 246, 127), (272, 103, 296, 119)]:
        pair[y0:y1, x0:x1] = pair[y0 - 4, (x0 + x1) // 2]
    x = 336 * d
    solo = cut((x + 90, 704, x + 230, 832), (50, 70))
    for col in (46, 93):
        solo[55:80, col - 16:col + 17] = solo[44, 70]
    return pair, solo, original


def eye(image, ink, x, y, w, h, bend, tilt=0):
    # Supersample the capsule or quadratic stroke with round caps in source pixels.
    scale = 32
    left, top = int(x) - 16, int(y) - 16
    mask = np.zeros((32 * scale, 32 * scale), np.uint8)
    if w <= h:
        half = (h - w) / 2
        u, v = np.zeros(2), np.array([-half, half])
    else:
        half = (w - h) / 2
        bend *= smooth(half / 1.6)
        t = np.linspace(0, 1, 65)
        u, v = half * (2 * t - 1), bend * (4 * t * (1 - t) - .5)
    points = np.column_stack((x - left + u * cos(tilt) - v * sin(tilt),
                              y - top + u * sin(tilt) + v * cos(tilt)))
    cv2.polylines(mask, [np.floor(points * scale).astype('int32')], False, 255, round(min(w, h) * scale))
    a = cv2.resize(mask, (32, 32), interpolation=cv2.INTER_AREA)[:, :, None] / 255
    area = image[top:top + 32, left:left + 32, :3]
    area[:] = np.rint(area * (1 - a) + ink * a)


def expression(pair, solo, original, dark):
    ink = np.array([80 - 38 * dark, 39 - 11 * dark, 57 + 8 * dark])
    rise, widen = smooth((dark - .27) / .73), smooth((dark - .2) / .8)
    for side in (-1, 1):
        eye(solo, ink, 70 + side * 9.4 / .4, 64 + 1.82 / .4,
            (5.1 + 6.4 * rise) / .4, (8.1 - 4.4 * dark) / .4, 1.95 * rise / .4)
        eye(pair, ink, 141.5 + 28 * side, 110.5 + 3.65 * side,
            8.4 + 10.6 * widen, 16.3 - 11.2 * dark, 0, atan2(3.65, 28))
        eye(pair, ink, 259 + 25 * side, 115.5 - 4.15 * side,
            20 - dark, 5.1, -8.1 * (1 - dark), atan2(-4.15, 25))
    if dark < .16:
        area = pair[94:138, 102:300]
        alpha = 1 - smooth(dark / .16)
        area[:] = cv2.addWeighted(area, 1 - alpha, original, alpha, 0)


def shadow(image, pos, sigma_x, sigma_y, padding):
    # Canvas shadowBlur corresponds to twice the Gaussian standard deviation.
    alpha = np.pad(image[:, :, 3], padding).astype('float32')
    blurred = cv2.GaussianBlur(alpha, (0, 0), sigmaX=sigma_x, sigmaY=sigma_y)
    mask = Image.new('RGBA', (alpha.shape[1], alpha.shape[0]), 'white')
    mask.putalpha(Image.fromarray(np.rint(blurred).astype('uint8')))
    ATLAS.paste(mask, pos)


def paste(image, pos):
    # ImGui samples straight RGBA. Extend edge colour into transparent texels to avoid dark fringes.
    pixels = image.copy()
    empty = pixels[:, :, 3] == 0
    pixels[empty, :3] = cv2.dilate(pixels[:, :, :3], np.ones((3, 3), np.uint8))[empty]
    ATLAS.paste(Image.fromarray(pixels), pos)


def build():
    day_pair, day_solo, original = bodies(0)
    night_pair, night_solo, _ = bodies(1)
    # Identical coverage makes this equivalent to the preview's premultiplied lighter blend.
    for day, night in [(day_pair, night_pair), (day_solo, night_solo)]:
        assert np.array_equal(day[:, :, 3], night[:, :, 3])
    shadow(day_pair[24:180, 56:336], (0, 0), 1.35 * 400 / 150, 1.35 * 180 / 68, 16)
    shadow(day_solo, (312, 0), 1.35 / .4, 1.35 / .4, 16)
    for frame in range(64):
        d = frame / 63
        pair = cv2.addWeighted(day_pair, 1 - d, night_pair, d, 0)
        solo = cv2.addWeighted(day_solo, 1 - d, night_solo, d, 0)
        expression(pair, solo, original, d)
        if frame == 0:
            assert np.array_equal(pair[94:138, 102:300], original)
        x, y = frame % 4 * 420, 192 + frame // 4 * 156
        paste(pair[24:180, 56:336], (x, y))
        paste(solo, (x + 280, y))

    # Original ornament pixels above their white masks, in the same order as UiMascots.cs.
    for i, (rect, width, aspect) in enumerate([
        ((382, 714, 407, 742), 10, 1.12), ((179, 497, 217, 532), 15, .92),
        ((24, 706, 84, 763), 22, .95), ((584, 706, 611, 738), 6.1, 1.18),
        ((382, 714, 407, 742), 6, 1.12), ((179, 497, 217, 532), 8, .92),
        ((584, 706, 611, 738), 4.2, 1.18), ((584, 706, 611, 738), 8.5, 1.18),
    ]):
        image = np.array(SHEET.crop(rect))
        h, w = image.shape[:2]
        x = 484 + 96 * i
        paste(np.pad(image, ((16, 16), (16, 16), (0, 0))), (x, 0))
        shadow(image, (x, 96), .675 * w / width, .675 * h / (width * aspect), 16)
    ATLAS.save(ART / 'mascots.png', optimize=True)


if __name__ == '__main__':
    build()
