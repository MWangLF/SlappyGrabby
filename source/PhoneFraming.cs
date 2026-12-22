using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private Vector2? phoneFrameRequest;
    private Vector2 phoneFramePan;
    private float phoneViewDistance = 1;
    private bool phoneLockDistance = true;

    // Keep an orthonormal image plane, including steep shots where the
    // projection of the vertical axis is very short.
    private static (Vector3 Right, Vector3 Up) PhoneAxes(Vector3 view, Vector3 vertical) {
        var right = Vector3.Cross(view, vertical);
        if(right.LengthSquared() < 1e-8f)
            right = Vector3.Cross(view, MathF.Abs(view.Z) < .9f ? Vector3.UnitZ : Vector3.UnitX);
        right = SafeNormal(right, Vector3.UnitX);
        return (right, SafeNormal(Vector3.Cross(right, view), vertical));
    }

    private static float SelfieLensDistance(float reach, float scale, float toward, float distance) =>
        Math.Clamp((MathF.Max(reach, .36f * scale) - toward * scale) * distance, .23f * scale, 3f);

    private static Quaternion PhoneLookTurn(Vector3 ray, Quaternion frame, PhonePose p, float share, float limit) {
        var facing = Vector3.Transform(Vector3.UnitZ, frame);
        // Rotate the eye offset with the skull. Solve from the pivot:
        // the vector to the lens has a fixed up component in head space.
        var forward = MathF.Sqrt(MathF.Max(0, ray.LengthSquared() - p.EyesUp * p.EyesUp));
        var from = SafeNormal(Vector3.Transform(new Vector3(0, p.EyesUp, MathF.Max(forward, p.EyesForward)), frame), facing);
        var to = SafeNormal(ray, from);
        var angle = MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1, 1));
        var most = Math.Clamp(MathF.Min(limit, p.LookMost), 0, 120) * MathF.PI / 180;
        var turn = FromTo(from, to);
        // Give each joint its share of the full remaining angle before
        // limiting it. Large side angles used to starve the neck.
        var fraction = MathF.Min(Math.Clamp(share, 0, 1), most / MathF.Max(angle, .0001f));
        return Quaternion.Slerp(Quaternion.Identity, turn, fraction);
    }

    private Vector2 PhoneAngles() {
        var way = phoneCam == 0 ? GameCameraWay : GameCameraLook;
        return new(WrapAngle(MathF.Atan2(way.X, way.Z) - myBodyYaw), MathF.Asin(Math.Clamp(way.Y, -1, 1)));
    }

    // Requests are consumed once, so subsequent mouse movement stays native.
    private unsafe void ApplyPhoneFrame() {
        if(phoneFrameRequest is not { } target || !phoneCamHeld || !myBodyYawKnown || !gameCameraKnown) return;
        var manager = FFXIVClientStructs.FFXIV.Client.Game.Control.CameraManager.Instance();
        var camera = manager != null ? manager->GetActiveCamera() : null;
        if(camera == null || camera->DirVMin > camera->DirVMax) return;
        phoneFrameRequest = null;
        selfieAiming = selfieAimReturning = selfieTurnStarted = false;
        selfieAimYaw = selfieAimPitch = 0;
        selfieRound = target.X;
        var current = PhoneAngles();
        camera->DirH = WrapAngle(camera->DirH + cameraTurnSign * WrapAngle(target.X - current.X));
        camera->DirV = Math.Clamp(phoneCam == 0 ? -target.Y : target.Y, camera->DirVMin, camera->DirVMax);
    }

    /// <summary>The camera back as the phone comes out: facing you level, at arm's length (the stick away), 1x, not panned.</summary>
    private void ResetPhoneFraming() {
        phoneFrameRequest = Vector2.Zero;
        phoneFramePan = default;
        phoneViewDistance = 1;
        selfieFar = 1;
        if(config.PhoneStick) { config.PhoneStick = false; selfieStickDirty = true; }
        phoneLockDistance = true;
        phoneFovNow = Math.Clamp(config.PhoneFovStart, PhoneFovLow, PhoneFovHigh);
    }

    private void DrawPhoneFraming() {
        if(!ImGui.BeginPopup("##phoneFrame")) return;
        var selfie = phoneCam == 0;
        var limit = selfie ? SelfieMostDown : 75 * MathF.PI / 180;
        var upper = selfie ? SelfieMostUp : 75 * MathF.PI / 180;
        var angle = PhoneAngles();
        const float degree = MathF.PI / 180;
        ImGui.TextColored(SettingsWindow.Teal, selfie ? "自拍构图" : "后置镜头");
        var size = new Vector2(ImGui.GetFontSize() * 5.4f, ImGui.GetFrameHeight());
        if(ImGui.Button(selfie ? "低角度" : "向下", size)) phoneFrameRequest = new(0, -MathF.Min(limit, 55 * degree));
        ImGui.SameLine();
        if(ImGui.Button("平视", size)) phoneFrameRequest = Vector2.Zero;
        ImGui.SameLine();
        if(ImGui.Button(selfie ? "高角度" : "向上", size)) phoneFrameRequest = new(0, MathF.Min(upper, 55 * degree));
        ImGui.PushItemWidth(size.X * 2.1f);
        var yaw = (selfie && !SelfieAimed ? selfieRound : angle.X) / degree;
        var pitch = angle.Y / degree;
        var moved = false;
        if(selfie) {
            var left = config.PhoneRightHand ? SelfieMostRight : SelfieMostLeft;
            var right = config.PhoneRightHand ? SelfieMostLeft : SelfieMostRight;
            moved = ImGui.SliderFloat("环绕", ref yaw, -right / degree, left / degree, "%.0f°");
        }
        moved |= ImGui.SliderFloat(selfie ? "仰俯" : "俯仰", ref pitch, -limit / degree, upper / degree, "%.0f°");
        if(moved) phoneFrameRequest = new(yaw * degree, pitch * degree);
        if(selfie) {
            // (one distance, the wheel's too: the arm bent to stretched, then - past its reach - the stick short to long)
            var distance = SelfieDistance;
            var said = SelfieStickOn ? FormattableString.Invariant($"自拍杆 {SelfieStickLength:0.00} 米") : $"手臂 {MathF.Round(distance * 100):0}%%";
            if(ImGui.SliderFloat("距离", ref distance, 0, 2, said, ImGuiSliderFlags.NoInput)) SelfieDistance = distance;
            if(ImGui.IsItemDeactivatedAfterEdit() && selfieStickDirty) { selfieStickDirty = false; Save(); }
            ImGui.Checkbox("环绕时保持距离", ref phoneLockDistance);
            var pose = config.PhoneSelfie;
            if(ImGui.Checkbox("看向镜头", ref pose.Look)) Save();
            ImGui.SameLine();
            if(ImGui.Checkbox("视线跟随", ref pose.Eyes)) Save();
            ImGui.SliderFloat("颈部跟随", ref pose.NeckShare, 0, 1, "%.2f");
            if(ImGui.IsItemDeactivatedAfterEdit()) Save();
        }
        if(!selfie) {
            ImGui.SliderFloat("行走抖动", ref config.PhoneShake, 0, 2, "%.1fx");
            if(ImGui.IsItemDeactivatedAfterEdit()) Save();
        }
        ImGui.SliderFloat("水平偏移", ref phoneFramePan.X, -.28f, .28f, "%.2f 米");
        ImGui.SliderFloat("垂直偏移", ref phoneFramePan.Y, -.45f, .3f, "%.2f 米");
        var fov = phoneFovNow / degree;
        if(ImGui.SliderFloat("视野角度", ref fov, PhoneFovLow / degree, PhoneFovHigh / degree, "%.0f°"))
            phoneFovNow = fov * degree;
        ImGui.PopItemWidth();
        if(ImGui.Button("重置构图")) ResetPhoneFraming();
        ImGui.SameLine();
        if(ImGui.Button("完成")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }
}
