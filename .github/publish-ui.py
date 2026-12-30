"""Publish the checked-in UI package to the existing ui-purple release only."""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile


PLUGIN = 'GrabbySlappyUI'
TAG = 'ui-purple'
REPO = 'MWangLF/SlappyGrabby'
PACKAGE = Path('latest.zip')


def gh(*args):
    return subprocess.check_output(['gh', *args], encoding='utf-8')


def api(path):
    return json.loads(gh('api', f'repos/{REPO}/{path}'))


def ui_entry(listing):
    entry, = [row for row in listing if row['InternalName'] == PLUGIN]
    return entry


def version_key(text):
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?', text):
        raise ValueError('Expected a three- or four-part plugin version')
    parts = tuple(map(int, text.split('.')))
    return parts if len(parts) == 4 else parts + (-1,)


def prepare(listing):
    version = Path('version.txt').read_text().strip()
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+', version):
        raise ValueError('Expected a four-part plugin version')
    project = ET.parse('source/GrabbySlappy.csproj')
    if project.findtext('.//AssemblyName') != PLUGIN or any(
            project.findtext('.//' + key) != version for key in ('Version', 'AssemblyVersion')):
        raise ValueError('UI project and version.txt disagree')
    with zipfile.ZipFile(PACKAGE) as archive:
        names = archive.namelist()
        bad_path = any(
            not name or name.startswith('/') or '\\' in name or '..' in Path(name).parts
            or not (len(Path(name).parts) == 1 or (len(Path(name).parts) == 2 and Path(name).parts[0] == 'Props'))
            for name in names
        )
        if (len(set(names)) != len(names) or PLUGIN + '.dll' not in names or 'GrabbySlappy.dll' in names
                or 'Props/catalog.json' not in names or 'Props/props.list' not in names
                or any(name.endswith('.prop') for name in names)
                or bad_path or archive.testzip()):
            raise ValueError('Invalid UI package')
        manifest = json.loads(archive.read(PLUGIN + '.json'))
    if manifest['InternalName'] != PLUGIN or manifest['AssemblyVersion'] != version:
        raise ValueError('Unexpected plugin or package version')
    entry = ui_entry(json.loads(Path('repo.json').read_bytes()))
    icon = entry.get('IconUrl')
    if not icon or icon != project.findtext('.//IconUrl') or icon != manifest.get('IconUrl'):
        raise ValueError('UI IconUrl must match in the project, package and listing')
    target = ui_entry(listing)
    if version_key(version) < version_key(target['AssemblyVersion']):
        raise ValueError('Refusing to downgrade the UI listing')
    url = f'https://github.com/{REPO}/releases/download/{TAG}/latest.zip?v={version}'
    if (entry['TestingAssemblyVersion'] != version or any(entry[k] != manifest[k] for k in
            ('Name', 'Description', 'Punchline', 'DalamudApiLevel', 'AssemblyVersion')) or any(
            entry['DownloadLink' + key] != url for key in ('Install', 'Testing', 'Update'))):
        raise ValueError('UI listing does not match the package or release URL')
    return version, entry, hashlib.sha256(PACKAGE.read_bytes()).hexdigest()


def publish(index):
    sha = os.environ['GITHUB_SHA']
    if (os.environ['GITHUB_REF'] != 'refs/heads/' + TAG or os.environ['GH_REPO'] != REPO
            or api('git/ref/heads/' + TAG)['object']['sha'] != sha):
        raise ValueError('Only publish the current UI branch head')
    listing = json.loads(index.read_bytes())
    version, entry, digest = prepare(listing)
    target = ui_entry(listing)
    notes = Path('.github/ui-release.md').read_text(encoding='utf-8').strip()
    release = api('releases/tags/' + TAG)
    if release['draft'] or release['prerelease'] or release['immutable']:
        raise ValueError('Expected the editable stable UI release')
    current = next((a for a in release['assets'] if a['name'] == PACKAGE.name), None)
    expected = 'sha256:' + digest
    count = int(target.get('DownloadCount', 0))
    if current and current['digest'] != expected:
        if target['AssemblyVersion'] == version:
            raise ValueError('Bump the UI version before changing an already published build')
        count += current['download_count']
    if not current or current['digest'] != expected:
        gh('release', 'upload', TAG, str(PACKAGE), '--clobber', '--repo', REPO)
    latest, = [a for a in api('releases/tags/' + TAG)['assets'] if a['name'] == PACKAGE.name]
    if latest['state'] != 'uploaded' or latest['digest'] != expected or latest['size'] != PACKAGE.stat().st_size:
        raise ValueError('Release asset verification failed')
    with tempfile.TemporaryDirectory() as tmp:
        body = Path(tmp) / 'notes.md'
        body.write_text(f'{notes}\n\n[本版源码](https://github.com/{REPO}/tree/{sha}) · SHA-256 `{digest}`\n', encoding='utf-8')
        gh('release', 'edit', TAG, '--repo', REPO, '--title', f"{entry['Name']} {version}", '--notes-file', str(body))
    target.update(entry)
    target['DownloadCount'] = max(count, entry.get('DownloadCount', 0))
    index.write_text(json.dumps(listing, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(f'Verified {PLUGIN} {version} {digest}')


if __name__ == '__main__':
    publish(Path(sys.argv[1]))
