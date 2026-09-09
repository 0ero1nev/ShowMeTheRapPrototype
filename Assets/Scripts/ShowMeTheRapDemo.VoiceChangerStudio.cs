using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string VoiceChangerStudioDeviceResource =
        "Room/Equipment/voice_changer_mixer_01";
    private static readonly Rect VoiceChangerStudioSourceRect =
        new Rect(1130f, 534f, 112f, 82f);
    private Texture2D voiceChangerStudioDeviceTexture;
    private bool voiceChangerStudioDevicePressed;

    private bool ShouldShowVoiceChangerStudioDevice()
    {
        return VoiceChangerUnlocked() && stage == Stage.Brief &&
               !showingPrologue && !internetStudioActive;
    }

    private Rect VoiceChangerStudioGuiRect()
    {
        RoomPlacementEditItem placement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.VoiceChangerPlacementKey,
                out placement))
            return StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        return studioHomeRoomTexture != null
            ? StudioHomeSourcePixelRectToGuiRect(
                VoiceChangerStudioSourceRect)
            : new Rect(665f, 390f, 108f, 80f);
    }

    private void HandleVoiceChangerStudioDeviceInput(bool blocked,
        bool placementOnly = false)
    {
        if (!ShouldShowVoiceChangerStudioDevice() || blocked ||
            placementOnly || Event.current == null)
            return;

        var input = Event.current;
        var device = VoiceChangerStudioGuiRect();
        if (input.type == EventType.MouseDown && input.button == 0 &&
            device.Contains(input.mousePosition))
        {
            voiceChangerStudioDevicePressed = true;
            input.Use();
            return;
        }
        if (input.type == EventType.MouseDrag && input.button == 0 &&
            voiceChangerStudioDevicePressed)
        {
            input.Use();
            return;
        }
        if (input.type != EventType.MouseUp || input.button != 0 ||
            !voiceChangerStudioDevicePressed)
            return;

        if (device.Contains(input.mousePosition))
            OpenVoiceChangerMixerFromStudio();
        voiceChangerStudioDevicePressed = false;
        input.Use();
    }

    private void DrawVoiceChangerStudioDevice(bool blocked)
    {
        if (!ShouldShowVoiceChangerStudioDevice()) return;
        LoadTextureIfMissing(ref voiceChangerStudioDeviceTexture,
            VoiceChangerStudioDeviceResource);
        var rect = VoiceChangerStudioGuiRect();
        var hovered = !blocked && rect.Contains(Event.current.mousePosition);
        var guidePending =
            !DemoPreferences.LoadHeartbreakVoiceFxMixerGuideDismissed();
        if (hovered || guidePending)
        {
            var pulse = .16f + .08f *
                (.5f + .5f * Mathf.Sin(Time.unscaledTime * 5.2f));
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(new Rect(rect.x - 7f, rect.y - 6f,
                rect.width + 14f, rect.height + 12f), whiteTexture);
        }

        if (voiceChangerStudioDeviceTexture != null)
        {
            GUI.color = blocked && !roomPlacementEditMode
                ? new Color(.46f, .44f, .50f, .82f)
                : Color.white;
            GUI.DrawTexture(rect, voiceChangerStudioDeviceTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
        {
            // Keep the purchased equipment discoverable if an asset import is
            // temporarily unavailable in the Editor.
            GUI.color = blocked
                ? new Color(.30f, .28f, .34f, .88f)
                : new Color(.10f, .055f, .14f, .98f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = blocked ? Color.gray : beatRose;
            DrawOutline(rect, 3f);
        }

        var label = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(1, 1, 0, 0)
        };
        label.normal.textColor = blocked
            ? new Color(.55f, .52f, .60f) : Color.white;
        if (voiceChangerStudioDeviceTexture == null)
            GUI.Label(new Rect(rect.x, rect.yMax - 17f, rect.width, 16f),
                "VOICE FX", label);
        GUI.color = Color.white;

        if (guidePending && !blocked)
        {
            var hint = new Rect(rect.x - 25f, rect.y - 27f,
                rect.width + 50f, 23f);
            GUI.color = beatRose;
            GUI.DrawTexture(hint, whiteTexture);
            label.normal.textColor = Color.white;
            GUI.Label(hint, SettingsText("NEW · 点击查看变音",
                "NEW · CLICK FOR VOICE FX"), label);
        }
        GUI.color = Color.white;
        if (blocked) return;
        UseHandCursor(rect);
        GUI.Label(rect, new GUIContent("", SettingsText(
            "点击打开 Mixer 的变音功能",
            "CLICK TO OPEN VOICE FX IN MIXER")), GUIStyle.none);
    }

    private void OpenVoiceChangerMixerFromStudio()
    {
        if (!VoiceChangerUnlocked()) return;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        settingsOpen = false;
        chapterOneFlowDirectEntry = true;
        StartMix();
        status = SettingsText(
            "已打开 Mixer · VOICE FX 可改变修音、质感、空间与音高",
            "MIXER OPEN · VOICE FX CONTROLS CORRECTION, TEXTURE, SPACE, AND PITCH");
        PlayAlchemyClick(1.08f);
    }

    private bool ShouldShowHeartbreakVoiceFxMixerGuide()
    {
        return VoiceChangerUnlocked() && stage == Stage.Mix &&
               !DemoPreferences.LoadHeartbreakVoiceFxMixerGuideDismissed() &&
               !settingsOpen && !phoneOpen && !storeOpen &&
               !MixDesktopDeleteConfirmationOpen();
    }

    private void AcknowledgeHeartbreakVoiceFxMixerGuide()
    {
        if (!ShouldShowHeartbreakVoiceFxMixerGuide()) return;
        DemoPreferences.MarkHeartbreakVoiceFxMixerGuideDismissed();
        status = SettingsText(
            "VOICE FX 已就绪 · 打开总开关后调整修音、质感、空间与音高",
            "VOICE FX READY · ENABLE FX, THEN SHAPE CORRECTION, TEXTURE, SPACE, AND PITCH");
    }

    private void DrawHeartbreakVoiceFxMixerGuide()
    {
        var panel = MixDesktopVoiceChangerPanelRect();
        var pulse = .72f + .20f * Mathf.Sin(Time.unscaledTime * 5f);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
        DrawOutline(new Rect(panel.x - 7f, panel.y - 7f,
            panel.width + 14f, panel.height + 14f), 4f);
        GUI.color = Color.white;

        var card = new Rect(panel.x - 26f, panel.y - 150f,
            panel.width + 52f, 126f);
        DrawBeatChassisPanel(card, true);
        GUI.color = new Color(.012f, .009f, .021f, .98f);
        GUI.DrawTexture(new Rect(card.x + 7f, card.y + 7f,
            card.width - 14f, card.height - 14f), whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(card.x + 7f, card.y + 7f,
            4f, card.height - 14f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 11,
            wordWrap = true
        };
        GUI.Label(new Rect(card.x + 24f, card.y + 14f,
                card.width - 48f, 25f),
            SettingsText("变音功能在这里", "VOICE FX IS HERE"), title);
        GUI.Label(new Rect(card.x + 24f, card.y + 43f,
                card.width - 48f, 49f),
            SettingsText(
                "先打开“效果”总开关，再用修音、质感、空间、音高四个滑杆塑造人声。",
                "ENABLE THE FX SWITCH, THEN USE CORRECTION, TEXTURE, SPACE, AND PITCH TO SHAPE THE VOCAL."),
            body);
        body.alignment = TextAnchor.MiddleRight;
        body.fontSize = 9;
        GUI.Label(new Rect(card.x + 24f, card.yMax - 27f,
                card.width - 48f, 17f),
            SettingsText("点击任意区域继续", "CLICK ANYWHERE TO CONTINUE"),
            body);
        GUI.color = Color.white;
    }
}
