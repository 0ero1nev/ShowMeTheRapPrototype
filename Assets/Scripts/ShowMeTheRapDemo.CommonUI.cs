using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo
{
    private AudioClip studioProductionFlowClickClip;
    private int studioProductionFlowPressedStep = -1;
    private Rect studioProductionFlowPressedRect;

    private static Rect SettingsButtonRect()
    {
        return new Rect(1118f, 8f, 52f, 52f);
    }

    private static Rect SettingsPanelRect()
    {
        // Keep the complete terminal inside the 708 px production canvas as
        // well as the 760 px studio canvas.
        return new Rect(245f, 12f, 690f, 684f);
    }

    private static Rect SettingsCloseRect(Rect panel)
    {
        return new Rect(panel.xMax - 67f, panel.y + 19f, 43f, 43f);
    }

    private static Rect SettingsVolumeRect(Rect panel)
    {
        return new Rect(panel.x + 45f, panel.y + 127f,
            panel.width - 177f, 45f);
    }

    private static Rect SettingsMuteRect(Rect panel)
    {
        return new Rect(panel.x + 45f, panel.y + 190f, 174f, 43f);
    }

    private static Rect SettingsUiLanguageRect(Rect panel, int index)
    {
        const float gap = 10f;
        var width = (panel.width - 90f - gap * 3f) * .25f;
        return new Rect(panel.x + 45f + index * (width + gap),
            panel.y + 388f, width, 45f);
    }

    private static Rect SettingsLanguageRect(Rect panel, int index)
    {
        const float gap = 10f;
        var width = (panel.width - 90f - gap * 2f) / 3f;
        var row = index / 3;
        var column = index % 3;
        return new Rect(panel.x + 45f + column * (width + gap),
            panel.y + 485f + row * 52f, width, 44f);
    }

    private static Rect SettingsDisplayRect(Rect panel)
    {
        return new Rect(panel.x + 45f, panel.y + 292f, 360f, 45f);
    }

    private static Rect SettingsQuitRect(Rect panel)
    {
        return new Rect(panel.center.x - 235f, panel.yMax - 59f, 470f, 47f);
    }

    private string SettingsText(string chinese, string english)
    {
        return GameLocalization.GetLegacy(CurrentUiLanguage(), chinese,
            english);
    }

    private int EffectiveContentLanguageIndex()
    {
        return Mathf.Clamp(uiLanguageIndex, 0, uiLanguageNames.Length - 1);
    }

    private GameUiLanguage CurrentUiLanguage()
    {
        switch (EffectiveContentLanguageIndex())
        {
            case 0: return GameUiLanguage.Chinese;
            case 2: return GameUiLanguage.Japanese;
            case 3: return GameUiLanguage.Korean;
            default: return GameUiLanguage.English;
        }
    }

    private string Loc(string key)
    {
        return GameLocalization.Get(CurrentUiLanguage(), key);
    }

    private string LocFormat(string key, params object[] args)
    {
        return GameLocalization.Format(CurrentUiLanguage(), key, args);
    }

    private bool UsesEnglishContent()
    {
        return EffectiveContentLanguageIndex() != 0;
    }

    private Vector2 BeginFunctionalVerticalScrollView(Rect viewport,
        Vector2 scrollPosition, Rect contentRect)
    {
        scrollPosition.x = 0f;
        var maxScroll = Mathf.Max(0f, contentRect.height - viewport.height);
        scrollPosition.y = Mathf.Clamp(scrollPosition.y, 0f, maxScroll);

        // Handle the wheel ourselves so scrolling remains reliable even when
        // a transparent row button occupies most of the scroll-view content.
        var currentEvent = Event.current;
        if (maxScroll > 0f && currentEvent != null &&
            currentEvent.type == EventType.ScrollWheel &&
            viewport.Contains(currentEvent.mousePosition))
        {
            scrollPosition.y = Mathf.Clamp(scrollPosition.y +
                currentEvent.delta.y * 34f, 0f, maxScroll);
            currentEvent.Use();
        }

        // The stock BeginScrollView bar looked interactive but its tiny IMGUI
        // hit target was unreliable at the scaled phone/diss resolutions. The
        // visible, explicitly interactive control is drawn after EndScrollView.
        return GUI.BeginScrollView(viewport, scrollPosition, contentRect,
            false, false, GUIStyle.none, GUIStyle.none);
    }

    private float activeVerticalScrollbarPointerY;

    private void EndFunctionalVerticalScrollView(Rect viewport,
        ref Vector2 scrollPosition, float contentHeight, int reservedControlId = 0)
    {
        GUI.EndScrollView();

        var maxScroll = Mathf.Max(0f, contentHeight - viewport.height);
        scrollPosition.x = 0f;
        scrollPosition.y = Mathf.Clamp(scrollPosition.y, 0f, maxScroll);
        if (maxScroll <= .5f)
            return;

        const float visualWidth = 14f;
        const float arrowHeight = 17f;
        var bar = new Rect(viewport.xMax - visualWidth, viewport.y,
            visualWidth, viewport.height);
        var up = new Rect(bar.x, bar.y, bar.width, arrowHeight);
        var down = new Rect(bar.x, bar.yMax - arrowHeight,
            bar.width, arrowHeight);
        var track = new Rect(bar.x, up.yMax + 2f, bar.width,
            Mathf.Max(1f, down.y - up.yMax - 4f));
        var thumbHeight = Mathf.Clamp(track.height * viewport.height /
            Mathf.Max(viewport.height, contentHeight), 28f, track.height);
        var travel = Mathf.Max(0f, track.height - thumbHeight);
        var thumbY = track.y + (maxScroll <= 0f ? 0f :
            scrollPosition.y / maxScroll * travel);
        var thumb = new Rect(track.x + 2f, thumbY,
            track.width - 4f, thumbHeight);
        var hitBar = new Rect(bar.x - 5f, bar.y, bar.width + 9f, bar.height);

        var controlId = reservedControlId != 0 ? reservedControlId : GUIUtility.GetControlID(
            "ShowMeTheRap.VerticalScrollbar".GetHashCode(),
            FocusType.Passive, hitBar);
        var currentEvent = Event.current;
        if (currentEvent != null && GUI.enabled)
        {
            var pointer = currentEvent.mousePosition;
            if (hitBar.Contains(pointer))
                UseHandCursor(hitBar);

            if (currentEvent.type == EventType.MouseDown &&
                currentEvent.button == 0 && hitBar.Contains(pointer))
            {
                if (up.Contains(pointer))
                    scrollPosition.y = Mathf.Max(0f, scrollPosition.y - 48f);
                else if (down.Contains(pointer))
                    scrollPosition.y = Mathf.Min(maxScroll, scrollPosition.y + 48f);
                else if (thumb.Contains(pointer))
                {
                    GUIUtility.hotControl = controlId;
                    activeVerticalScrollbarControl = controlId;
                    activeVerticalScrollbarDragOffset = pointer.y - thumb.y;
                    activeVerticalScrollbarPointerY = pointer.y;
                }
                else
                {
                    var page = viewport.height * .82f;
                    scrollPosition.y = Mathf.Clamp(scrollPosition.y +
                        (pointer.y < thumb.y ? -page : page), 0f, maxScroll);
                }
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseDrag &&
                     currentEvent.button == 0 &&
                     GUIUtility.hotControl == controlId &&
                     activeVerticalScrollbarControl == controlId)
            {
                if (reservedControlId != 0)
                {
                    // The chat may grow while held. Move from the current
                    // reading position instead of remapping an old thumb
                    // offset onto a newly resized track/content ratio.
                    var delta = pointer.y - activeVerticalScrollbarPointerY;
                    scrollPosition.y = Mathf.Clamp(scrollPosition.y +
                        (travel <= .01f ? 0f : delta / travel * maxScroll), 0f, maxScroll);
                    activeVerticalScrollbarPointerY = pointer.y;
                }
                else
                {
                    var nextThumbY = Mathf.Clamp(pointer.y -
                        activeVerticalScrollbarDragOffset, track.y,
                        track.y + travel);
                    scrollPosition.y = travel <= .01f ? 0f :
                        (nextThumbY - track.y) / travel * maxScroll;
                }
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseUp &&
                     currentEvent.button == 0 &&
                     GUIUtility.hotControl == controlId)
            {
                GUIUtility.hotControl = 0;
                activeVerticalScrollbarControl = 0;
                currentEvent.Use();
            }
        }

        // Recompute after pointer input so the thumb visibly follows the mouse
        // in the same frame instead of lagging one OnGUI pass behind.
        thumbY = track.y + scrollPosition.y / maxScroll * travel;
        thumb.y = thumbY;
        var hot = GUIUtility.hotControl == controlId;
        var hovered = currentEvent != null && hitBar.Contains(
            currentEvent.mousePosition);

        GUI.color = new Color(.018f, .012f, .028f, .96f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = new Color(.22f, .11f, .31f, .92f);
        GUI.DrawTexture(new Rect(track.x + 1f, track.y,
            track.width - 2f, track.height), whiteTexture);
        GUI.color = hot ? new Color(.65f, .24f, .82f) :
            hovered ? new Color(.50f, .20f, .67f) :
            new Color(.36f, .13f, .49f);
        GUI.DrawTexture(thumb, whiteTexture);
        GUI.color = new Color(.66f, .33f, .80f, .82f);
        GUI.DrawTexture(new Rect(thumb.x, thumb.y, thumb.width, 1f), whiteTexture);
        GUI.color = new Color(.46f, .24f, .58f);
        GUI.DrawTexture(up, whiteTexture);
        GUI.DrawTexture(down, whiteTexture);
        GUI.color = new Color(.025f, .016f, .035f);
        DrawScrollbarArrow(up, true);
        DrawScrollbarArrow(down, false);
        GUI.color = Color.white;
    }

    private void DrawScrollbarArrow(Rect rect, bool pointsUp)
    {
        var centerX = Mathf.Round(rect.center.x);
        var centerY = Mathf.Round(rect.center.y + (pointsUp ? 1f : -1f));
        for (var row = 0; row < 4; row++)
        {
            var halfWidth = pointsUp ? row : 3 - row;
            var y = pointsUp ? centerY - 2f + row : centerY - 1f + row;
            GUI.DrawTexture(new Rect(centerX - halfWidth, y,
                halfWidth * 2f + 1f, 1f), whiteTexture);
        }
    }

    private void HandleSettingsPointerInput()
    {
        var currentEvent = Event.current;
        if (currentEvent == null)
            return;

        var button = SettingsButtonRect();
        var panel = SettingsPanelRect();
        var pointer = currentEvent.mousePosition;
        if (!settingsOpen)
        {
            if (currentEvent.type == EventType.MouseDown &&
                currentEvent.button == 0 && button.Contains(pointer))
            {
                settingsOpen = true;
                PlayUiButtonSfx(UiButtonTone.Neutral);
                currentEvent.Use();
            }
            return;
        }

        if (currentEvent.type == EventType.MouseDrag &&
            currentEvent.button == 0 && settingsVolumeDragging)
        {
            SetMasterVolumeFromPointer(pointer.x, SettingsVolumeRect(panel));
            currentEvent.Use();
            return;
        }

        if (currentEvent.type == EventType.MouseUp &&
            currentEvent.button == 0)
        {
            settingsVolumeDragging = false;
            SaveSettings();
            currentEvent.Use();
            return;
        }

        if (currentEvent.type != EventType.MouseDown ||
            currentEvent.button != 0)
            return;

        if (!panel.Contains(pointer) ||
            SettingsCloseRect(panel).Contains(pointer))
        {
            PlayUiButtonSfx(UiButtonTone.Back);
            CloseSettings();
            currentEvent.Use();
            return;
        }

        var volumeRect = SettingsVolumeRect(panel);
        if (volumeRect.Contains(pointer))
        {
            settingsVolumeDragging = true;
            SetMasterVolumeFromPointer(pointer.x, volumeRect);
            PlayUiButtonSfx(UiButtonTone.Neutral);
            currentEvent.Use();
            return;
        }

        if (SettingsQuitRect(panel).Contains(pointer))
        {
            PlayUiButtonSfx(UiButtonTone.Back);
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            currentEvent.Use();
            return;
        }

        if (SettingsDisplayRect(panel).Contains(pointer))
        {
            PlayUiButtonSfx(UiButtonTone.Neutral);
            ToggleFullscreen();
            currentEvent.Use();
            return;
        }

        if (SettingsMuteRect(panel).Contains(pointer))
        {
            var wasMuted = masterVolume <= .001f;
            if (!wasMuted)
                PlayUiButtonSfx(UiButtonTone.Back);
            if (masterVolume > .001f)
            {
                volumeBeforeMute = Mathf.Max(.08f, masterVolume);
                masterVolume = 0f;
            }
            else
            {
                masterVolume = Mathf.Clamp01(
                    Mathf.Max(.08f, volumeBeforeMute));
            }
            AudioListener.volume = masterVolume;
            if (wasMuted)
                PlayUiButtonSfx(UiButtonTone.Primary);
            SaveSettings();
            currentEvent.Use();
            return;
        }

        for (var index = 0; index < uiLanguageNames.Length; index++)
        {
            if (!SettingsUiLanguageRect(panel, index).Contains(pointer))
                continue;
            PlayUiButtonSfx(UiButtonTone.Neutral);
            SetUiLanguage(index);
            currentEvent.Use();
            return;
        }

        if (!isRecording && !isTranscribing &&
            !lyricsAiGenerating && !aiGenerating)
        {
            for (var index = 0; index < gameLanguageNames.Length; index++)
            {
                if (!SettingsLanguageRect(panel, index).Contains(pointer))
                    continue;
                PlayUiButtonSfx(UiButtonTone.Neutral);
                SetGameLanguage(index);
                currentEvent.Use();
                return;
            }
        }

        // The modal owns every pointer press inside its chassis so controls
        // underneath it cannot receive an accidental click.
        currentEvent.Use();
    }

    private void SetMasterVolumeFromPointer(float pointerX, Rect rect)
    {
        masterVolume = Mathf.Clamp01((pointerX - rect.x) / rect.width);
        if (masterVolume > .001f)
            volumeBeforeMute = masterVolume;
        AudioListener.volume = masterVolume;
        DemoPreferences.SetMasterVolume(masterVolume);
    }

    private void SetGameLanguage(int index)
    {
        gameLanguageIndex = Mathf.Clamp(
            index, 0, gameLanguageNames.Length - 1);
        DemoPreferences.SelectRecognitionLanguage(gameLanguageIndex);
        liveTranscriptionStatus = gameLanguageIndex == 4
            ? Loc("settings.status.recognition_auto")
            : LocFormat("settings.status.recognition_selected",
                gameLanguageNames[gameLanguageIndex]);
        status = LocFormat("settings.status.recognition",
            gameLanguageNames[gameLanguageIndex]);
    }

    private void SetUiLanguage(int index)
    {
        var previousSuggestedLyrics = SuggestedLyrics();
        var nextLanguage = Mathf.Clamp(index, 0, uiLanguageNames.Length - 1);
        if (uiLanguageIndex == nextLanguage) return;
        uiLanguageIndex = nextLanguage;
        DemoPreferences.SelectUiLanguage(uiLanguageIndex);
        RefreshLocalizedRuntimeState(previousSuggestedLyrics);
    }

    private void RefreshLocalizedRuntimeState(string previousSuggestedLyrics)
    {
        // A language switch is a runtime refresh, not only a saved setting.
        // Invalidate requests that could otherwise write an old-language
        // response back into the freshly redrawn page a few frames later.
        if (lyricsAiGenerating)
        {
            lyricsGeneration++;
            lyricsAiGenerating = false;
        }
        bossLyricReactionGeneration++;
        bossLyricAiPending = false;
        bossLyricAiPendingLine = -1;
        bossLyricAiTrace = "BOSS // LANGUAGE CHANGED";
        ResetBeatBossReactionState();
        var rebuildReleaseComments = stage == Stage.Release &&
                                     liveComments.Count > 0;
        if (aiGenerating || rebuildReleaseComments)
        {
            releaseGeneration++;
            aiGenerating = false;
        }

        if (string.IsNullOrWhiteSpace(lyrics) ||
            string.Equals(lyrics, previousSuggestedLyrics,
                StringComparison.Ordinal))
            lyrics = SuggestedLyrics();
        RefreshLyricBuilderLanguage();

        if (stage == Stage.Beat)
        {
            var beat = AnalyzeBeat();
            SetBeatBossFeedback(Loc(beatboxMode
                ? "beat.boss.refresh.recording"
                : beat.kickCount + beat.snareCount + beat.hatCount == 0
                    ? "beat.boss.refresh.empty"
                    : "beat.boss.refresh.pattern"));
        }
        else if (stage == Stage.Lyrics && lyricBuilderInitialized)
        {
            // Chinese/English authored prompts are rebuilt above. Japanese
            // and Korean use a localized live prompt until every campaign
            // line has been migrated to a key.
            if (CurrentUiLanguage() == GameUiLanguage.Japanese ||
                CurrentUiLanguage() == GameUiLanguage.Korean)
                SetLyricBuilderBossFeedback(LocFormat(
                    "lyrics.boss.refresh", lyricBuilderLineIndex + 1));
        }
        else if (stage == Stage.Record)
        {
            if (isTranscribing)
            {
                liveTranscriptionStatus = Loc("record.status.processing");
                transcriptionStatus = Loc("record.status.processing");
            }
            else if (!isRecording)
            {
                liveTranscriptionStatus = transcriptionUsesLyricGuide
                    ? Loc("lyrics.record.guide_on")
                    : Loc("lyrics.record.freestyle_on");
                transcriptionStatus = Loc("record.status.pending");
            }
        }

        // Offline/AI comments are content snapshots rather than labels. When
        // the release page is already open, rebuild that snapshot so an old
        // request cannot keep appending comments in the previous language.
        if (rebuildReleaseComments)
            RebuildReleaseCommentsForLanguageChange();

        switch (stage)
        {
            case Stage.Brief:
                status = Loc("app.status.stage.brief");
                break;
            case Stage.Beat:
                status = Loc("app.status.stage.beat");
                break;
            case Stage.Lyrics:
                status = Loc("app.status.stage.lyrics");
                break;
            case Stage.Record:
                status = Loc("app.status.stage.record");
                break;
            case Stage.Mix:
                status = Loc("app.status.stage.mix");
                break;
            case Stage.Release:
                status = Loc("app.status.stage.release");
                break;
            case Stage.Freestyle:
                status = Loc("app.status.stage.freestyle");
                break;
        }

        GUI.FocusControl("");
    }

    private void SaveSettings()
    {
        DemoPreferences.SaveSettings(masterVolume);
    }

    private void ToggleFullscreen()
    {
        if (Screen.fullScreenMode == FullScreenMode.Windowed ||
            Screen.fullScreenMode == FullScreenMode.MaximizedWindow)
        {
            Screen.SetResolution(
                Display.main.systemWidth,
                Display.main.systemHeight,
                FullScreenMode.FullScreenWindow);
            Debug.Log($"[Display] Fullscreen requested: " +
                      $"{Display.main.systemWidth}x{Display.main.systemHeight}");
        }
        else
        {
            // Keep enough desktop visible that the player can reach other
            // applications even on common 1366x768 laptop displays. Preserve
            // the game's 16:9 layout and let the OS resize it afterwards.
            var displayWidth = Mathf.Max(640, Display.main.systemWidth);
            var displayHeight = Mathf.Max(360, Display.main.systemHeight);
            var width = Mathf.Min(1280,
                Mathf.Max(640, Mathf.FloorToInt(displayWidth * .85f)));
            var height = Mathf.RoundToInt(width * 9f / 16f);
            var maxHeight = Mathf.Max(360,
                Mathf.FloorToInt(displayHeight * .82f));
            if (height > maxHeight)
            {
                height = maxHeight;
                width = Mathf.RoundToInt(height * 16f / 9f);
            }
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            Debug.Log($"[Display] Resizable window requested: {width}x{height}");
        }
    }

    private bool HandleDisplayModeShortcut()
    {
        var altEnter = (Input.GetKey(KeyCode.LeftAlt) ||
                        Input.GetKey(KeyCode.RightAlt)) &&
                       Input.GetKeyDown(KeyCode.Return);
        if (!altEnter && !Input.GetKeyDown(KeyCode.F11)) return false;
        ToggleFullscreen();
        return true;
    }

    private void CloseSettings()
    {
        SaveSettings();
        settingsVolumeDragging = false;
        settingsOpen = false;
    }

    private void DrawSettingsControl()
    {
        if (!settingsOpen)
        {
            var button = SettingsButtonRect();
            var hovered = button.Contains(Event.current.mousePosition);
            if (hovered && studioLampGlowTexture != null)
            {
                GUI.color = new Color(beatIce.r, beatIce.g,
                    beatIce.b, .22f);
                GUI.DrawTexture(new Rect(button.x - 8f, button.y - 8f,
                    button.width + 16f, button.height + 16f),
                    studioLampGlowTexture);
            }
            if (settingsButtonIconTexture != null)
            {
                GUI.color = hovered
                    ? Color.white
                    : new Color(.88f, .85f, .94f, .96f);
                GUI.DrawTexture(button, settingsButtonIconTexture,
                    ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.color = new Color(.035f, .032f, .060f, .92f);
                GUI.DrawTexture(button, whiteTexture);
                GUI.color = hovered ? beatIce : beatLavender;
                GUI.Label(button, "⚙", beatHeaderStyle);
            }
            GUI.color = Color.white;
            GUI.Label(button, new GUIContent("",
                SettingsText("打开设置", "OPEN SETTINGS")),
                GUIStyle.none);
            if (hovered) UseHandCursor(button);
            return;
        }

        GUI.color = new Color(.002f, .002f, .010f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = SettingsPanelRect();
        DrawSettingsChassis(panel);

        var header = new Rect(panel.x + 22f, panel.y + 13f,
            panel.width - 101f, 54f);
        DrawSettingsInsetWell(header, beatIce, true);
        DrawPinnedLabel(new Rect(header.x + 20f, header.y + 8f,
                header.width - 40f, 38f),
            SettingsText("系统设置 // SETTINGS", "SETTINGS // LOCAL SYSTEM"),
            phoneHeaderStyle, beatIce);

        var close = SettingsCloseRect(panel);
        var closeHovered = close.Contains(Event.current.mousePosition);
        DrawSettingsDangerButton(close, "×", closeHovered, true);

        var audioSection = new Rect(panel.x + 22f, panel.y + 74f,
            panel.width - 44f, 174f);
        DrawSettingsHardwareSection(audioSection, beatLavender);
        DrawPinnedLabel(new Rect(audioSection.x + 22f,
                audioSection.y + 8f, 250f, 28f),
            SettingsText("主音量", "MASTER VOLUME"),
            phoneContactNameStyle, beatLavender);

        var percent = new Rect(audioSection.xMax - 102f,
            audioSection.y + 35f, 73f, 59f);
        DrawSettingsInsetWell(percent, beatIce, true);
        DrawPinnedLabel(percent,
            $"{Mathf.RoundToInt(masterVolume * 100f):000}%",
            phoneNavStyle, beatIce);

        var volume = SettingsVolumeRect(panel);
        DrawSettingsInsetWell(volume, beatIce, false);
        const int volumeSegments = 12;
        var litSegments = Mathf.RoundToInt(masterVolume * volumeSegments);
        var segmentArea = new Rect(volume.x + 9f, volume.y + 8f,
            volume.width - 18f, volume.height - 17f);
        var segmentWidth = segmentArea.width / volumeSegments;
        for (var index = 0; index < volumeSegments; index++)
        {
            var segment = new Rect(
                segmentArea.x + index * segmentWidth,
                segmentArea.y,
                segmentWidth - 4f,
                segmentArea.height);
            GUI.color = index < litSegments
                ? index >= 10 ? beatRose : beatIce
                : new Color(.055f, .060f, .10f);
            GUI.DrawTexture(segment, whiteTexture);
            if (index < litSegments)
            {
                GUI.color = new Color(1f, 1f, 1f, .18f);
                GUI.DrawTexture(new Rect(segment.x + 2f, segment.y + 2f,
                    segment.width - 4f, 2f), whiteTexture);
            }
        }
        GUI.color = Color.white;

        var mute = SettingsMuteRect(panel);
        DrawSettingsChoice(mute,
            masterVolume <= .001f
                ? SettingsText("恢复声音", "UNMUTE")
                : SettingsText("静音", "MUTE"),
            masterVolume <= .001f, false);
        var audioInfo = new Rect(mute.xMax + 13f, mute.y,
            audioSection.xMax - mute.xMax - 42f, mute.height);
        DrawSettingsInsetWell(audioInfo, acid, false);
        DrawSettingsLed(new Rect(audioInfo.x + 14f,
            audioInfo.center.y - 4f, 8f, 8f), acid);
        DrawPinnedLabel(new Rect(audioInfo.x + 31f, audioInfo.y + 6f,
                audioInfo.width - 39f, 31f),
            SettingsText("所有 Beat、人声与界面音效", "BEAT, VOCAL AND UI AUDIO"),
            releaseSmallStyle, new Color(.66f, .68f, .77f));

        var displaySection = new Rect(panel.x + 22f, panel.y + 254f,
            panel.width - 44f, 94f);
        DrawSettingsHardwareSection(displaySection, beatLavender);
        var isWindowed = Screen.fullScreenMode == FullScreenMode.Windowed ||
                         Screen.fullScreenMode == FullScreenMode.MaximizedWindow;
        DrawPinnedLabel(new Rect(displaySection.x + 22f,
                displaySection.y + 8f, 300f, 28f),
            SettingsText("显示模式", "DISPLAY MODE"),
            phoneContactNameStyle, beatLavender);
        var displayRect = SettingsDisplayRect(panel);
        DrawSettingsChoice(displayRect,
            isWindowed
                ? SettingsText("窗口模式 ▣", "WINDOWED ▣")
                : SettingsText("全屏 ■", "FULLSCREEN ■"),
            true, false);
        DrawSettingsVent(new Rect(displayRect.xMax + 23f,
            displayRect.y + 5f,
            displaySection.xMax - displayRect.xMax - 51f,
            displayRect.height - 10f));

        var uiSection = new Rect(panel.x + 22f, panel.y + 356f,
            panel.width - 44f, 82f);
        DrawSettingsHardwareSection(uiSection, beatLavender);
        DrawPinnedLabel(new Rect(uiSection.x + 22f,
                uiSection.y + 7f, 300f, 27f),
            Loc("settings.ui_language"),
            phoneContactNameStyle, beatLavender);
        for (var index = 0; index < uiLanguageNames.Length; index++)
            DrawSettingsChoice(SettingsUiLanguageRect(panel, index),
                uiLanguageNames[index], uiLanguageIndex == index, false);

        var recognitionSection = new Rect(panel.x + 22f, panel.y + 448f,
            panel.width - 44f, 136f);
        DrawSettingsHardwareSection(recognitionSection, beatLavender);
        DrawPinnedLabel(new Rect(recognitionSection.x + 22f,
                recognitionSection.y + 7f, 360f, 22f),
            Loc("settings.transcript_language"),
            phoneContactNameStyle, beatLavender);
        var languageLocked = isRecording || isTranscribing ||
                             lyricsAiGenerating || aiGenerating;
        for (var index = 0; index < gameLanguageNames.Length; index++)
            DrawSettingsChoice(SettingsLanguageRect(panel, index),
                gameLanguageNames[index], gameLanguageIndex == index,
                languageLocked);

        if (languageLocked)
        {
            var languageLockInfo = new Rect(panel.x + 34f,
                panel.y + 587f, panel.width - 68f, 34f);
            DrawSettingsInsetWell(languageLockInfo, beatRose, false);
            DrawSettingsLed(new Rect(languageLockInfo.x + 16f,
                languageLockInfo.center.y - 4f, 8f, 8f), beatRose);
            DrawPinnedLabel(new Rect(languageLockInfo.x + 35f,
                    languageLockInfo.y + 3f,
                    languageLockInfo.width - 45f, 31f),
                Loc("settings.language_locked"), releaseSmallStyle,
                new Color(.55f, .55f, .66f));
        }

        var quitRect = SettingsQuitRect(panel);
        var quitHovered = quitRect.Contains(Event.current.mousePosition);
        DrawSettingsDangerButton(quitRect,
            SettingsText("退出游戏", "QUIT GAME"), quitHovered, false);
        if (quitHovered) UseHandCursor(quitRect);

        GUI.color = new Color(0f, 0f, 0f, .10f);
        GUI.DrawTexture(panel, noiseTexture);
        GUI.color = Color.white;

        if (closeHovered) UseHandCursor(close);
        if (volume.Contains(Event.current.mousePosition))
            UseHandCursor(volume);
        if (mute.Contains(Event.current.mousePosition))
            UseHandCursor(mute);
        var displayHovered = SettingsDisplayRect(panel)
            .Contains(Event.current.mousePosition);
        if (displayHovered) UseHandCursor(SettingsDisplayRect(panel));
        for (var index = 0; index < uiLanguageNames.Length; index++)
            if (SettingsUiLanguageRect(panel, index)
                .Contains(Event.current.mousePosition))
                UseHandCursor(SettingsUiLanguageRect(panel, index));
        if (!languageLocked)
            for (var index = 0; index < gameLanguageNames.Length; index++)
                if (SettingsLanguageRect(panel, index)
                    .Contains(Event.current.mousePosition))
                    UseHandCursor(SettingsLanguageRect(panel, index));
    }

    private void DrawSettingsChoice(
        Rect rect, string label, bool selected, bool disabled)
    {
        var hovered = !disabled && rect.Contains(Event.current.mousePosition);
        GUI.color = new Color(0f, 0f, 0f, .65f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f,
            rect.width, rect.height), whiteTexture);
        var edge = disabled
            ? new Color(.16f, .15f, .20f)
            : selected ? beatIce : hovered ? beatRose : beatLavender;
        GUI.color = new Color(edge.r, edge.g, edge.b,
            selected || hovered ? .86f : .52f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = disabled
            ? new Color(.035f, .035f, .052f)
            : selected
                ? new Color(.055f, .18f, .22f)
                : hovered
                    ? new Color(.14f, .075f, .17f)
                    : new Color(.050f, .041f, .076f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(edge.r, edge.g, edge.b,
            selected ? .95f : .68f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 4f,
            rect.width - 6f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 4f,
            rect.width - 10f, 1f), whiteTexture);
        if (selected)
            DrawSettingsLed(new Rect(rect.xMax - 22f,
                rect.center.y - 5f, 10f, 10f), beatIce);
        var labelColor = disabled
            ? new Color(.38f, .37f, .44f)
            : selected ? beatIce : hovered
                ? Color.white : new Color(.80f, .75f, .84f);
        GUI.color = Color.white;
        DrawPinnedLabel(rect, label, phoneNavStyle, labelColor);
        GUI.color = Color.white;
    }

    private void DrawSettingsChassis(Rect rect)
    {
        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 15f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.095f, .078f, .105f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.030f, .028f, .036f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, rect.height - 8f), whiteTexture);
        GUI.color = new Color(.14f, .105f, .14f);
        DrawOutline(new Rect(rect.x + 6f, rect.y + 6f,
            rect.width - 12f, rect.height - 12f), 2f);
        GUI.color = new Color(.015f, .016f, .023f);
        GUI.DrawTexture(new Rect(rect.x + 10f, rect.y + 10f,
            rect.width - 20f, rect.height - 20f), whiteTexture);
        DrawSettingsScrew(new Vector2(rect.x + 15f, rect.y + 15f));
        DrawSettingsScrew(new Vector2(rect.xMax - 15f, rect.y + 15f));
        DrawSettingsScrew(new Vector2(rect.x + 15f, rect.yMax - 15f));
        DrawSettingsScrew(new Vector2(rect.xMax - 15f, rect.yMax - 15f));
        GUI.color = Color.white;
    }

    private void DrawSettingsHardwareSection(Rect rect, Color accentColor)
    {
        GUI.color = new Color(0f, 0f, 0f, .54f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.105f, .084f, .11f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.025f, .024f, .032f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .24f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 4f,
            rect.width - 10f, 1f), whiteTexture);
        DrawSettingsScrew(new Vector2(rect.x + 10f, rect.y + 10f));
        DrawSettingsScrew(new Vector2(rect.xMax - 10f, rect.y + 10f));
        GUI.color = Color.white;
    }

    private void DrawSettingsInsetWell(Rect rect, Color accentColor,
        bool brightEdge)
    {
        GUI.color = new Color(.12f, .09f, .13f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.004f, .010f, .016f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, brightEdge ? .72f : .24f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.yMax - 5f,
            rect.width - 8f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawSettingsDangerButton(Rect rect, string label,
        bool hovered, bool compact)
    {
        GUI.color = new Color(0f, 0f, 0f, .75f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.54f, .09f, .14f)
            : new Color(.22f, .065f, .09f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.10f, .025f, .040f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = hovered ? Color.white : beatRose;
        if (compact)
        {
            // phoneContactNameStyle is upper-left aligned for contact cards.
            // Reusing it for the square close control pinned the glyph into the
            // button's top-left corner. Give this control its own zero-padding,
            // optically centred label without changing any phone typography.
            var closeLabelStyle = new GUIStyle(phoneContactNameStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            DrawPinnedLabel(rect, label, closeLabelStyle,
                hovered ? Color.white : beatRose);
        }
        else
        {
            DrawPinnedLabel(rect, label, phoneNavStyle,
                hovered ? Color.white : beatRose);
        }
        if (!compact)
        {
            DrawSettingsLed(new Rect(rect.x + 16f,
                rect.center.y - 5f, 10f, 10f), beatRose);
            DrawSettingsLed(new Rect(rect.xMax - 26f,
                rect.center.y - 5f, 10f, 10f), beatRose);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioCurrentTaskBar()
    {
        var producerFeatTask = producerCollabActive;
        var track05Task = !EmoRapBeatTaskActive && briefIndex == 4 &&
                          track05MissionAccepted;
        if (!EmoRapBeatTaskActive && !producerFeatTask &&
            !track05Task &&
            (!studioTaskAccepted || briefIndex < 0 ||
            briefIndex >= completedTasks.Length || completedTasks[briefIndex]))
            return;

        var standardTask = !EmoRapBeatTaskActive && !producerFeatTask;
        var stillAliveTask = standardTask && briefIndex == 0;
        var streetStoryTask = standardTask && briefIndex == 1;
        var dreamTask = standardTask && briefIndex == 2;
        var heartbreakTask = standardTask && briefIndex == 3;
        var detailedTask = stillAliveTask || streetStoryTask || dreamTask ||
                           heartbreakTask || track05Task || producerFeatTask ||
                           EmoRapBeatTaskActive;
        var bar = StudioCurrentTaskBarRect(detailedTask);
        DrawBeatChassisPanel(bar, true);
        var screen = new Rect(bar.x + 9f, bar.y + 8f,
            bar.width - 18f, bar.height - 16f);
        GUI.color = new Color(.004f, .008f, .015f, .98f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(acid.r, acid.g, acid.b, .72f);
        GUI.DrawTexture(new Rect(screen.x, screen.y, 4f, screen.height),
            whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(screen.x + 10f, screen.y + 4f,
                screen.width - 20f, 18f),
            SettingsText("当前任务", "CURRENT TASK"), phoneNavStyle);
        var titleStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(screen.x + 10f, screen.y + 23f,
                screen.width - 20f, 39f),
            EmoRapBeatTaskActive ? "EMO RAP" : producerFeatTask
                ? "FEAT // BASEMENT CHROME" : CurrentBriefTitle(), titleStyle);
        var moodStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        if (stillAliveTask)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.UpperLeft,
                fontStyle = FontStyle.Bold
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    "【必须完成】\n□ 完成任务歌词\n□ 录音并保存 TAKE\n□ 混音并发布成品\n□ 最终综合得分 ≥ 60",
                    "【MUST COMPLETE】\n□ FINISH TASK LYRICS\n□ RECORD + SAVE A TAKE\n□ MIX + RELEASE A MASTER\n□ FINAL SCORE ≥ 60"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【任务方向】\nBOOM BAP · OLD SCHOOL\nJAZZ HIP HOP · 85–100 BPM",
                    "【JOB DIRECTION】\nBOOM BAP · OLD SCHOOL\nJAZZ HIP HOP · 85–100 BPM"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【推荐音色 / SOUNDS】\n爵士钢琴 / JAZZ PIANO\n黑胶采样 / VINYL SAMPLE\n老派鼓 / BOOM BAP DRUMS\n贝斯 / BASS",
                    "【SOUNDS / 推荐音色】\nJAZZ PIANO / 爵士钢琴\nVINYL SAMPLE / 黑胶采样\nBOOM BAP DRUMS / 老派鼓\nBASS / 贝斯"),
                requirementStyle);
        }
        else if (streetStoryTask)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    "【必须完成】\n□ 完成任务歌词\n□ 录音并保存 TAKE\n□ Beat 使用自己的声音采样\n□ 混音并发布成品",
                    "【MUST COMPLETE】\n□ FINISH TASK LYRICS\n□ RECORD + SAVE A TAKE\n□ SAMPLE YOUR OWN VOICE IN THE BEAT\n□ MIX + RELEASE A MASTER"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【任务方向】\n地下叙事 · 真实 · 怀旧",
                    "【JOB DIRECTION】\nSTREET STORY · AUTHENTIC · NOSTALGIC"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【奖励判定】\n自己的声音采样：$200\n最终评级 B 或以上：$400",
                    "【REWARD RULE】\nOWN-VOICE SAMPLE: $200\nFINAL GRADE B OR ABOVE: $400"),
                requirementStyle);
        }
        else if (dreamTask)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    "【必须完成】\n□ 完成任务歌词\n□ 录音并保存 TAKE\n□ 混音并发布成品\n□ TRAP 风格值 ≥ 60",
                    "【MUST COMPLETE】\n□ FINISH TASK LYRICS\n□ RECORD + SAVE A TAKE\n□ MIX + RELEASE A MASTER\n□ TRAP STYLE SCORE ≥ 60"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【任务方向】\nDREAM · 野心 · 未来 · 证明自己",
                    "【JOB DIRECTION】\nDREAM · AMBITION · FUTURE · PROVE IT"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【奖励判定】\nTRAP 达标：$300\n未达到 60：无任务奖励",
                    "【REWARD RULE】\nTRAP PASSED: $300\nBELOW 60: NO JOB REWARD"),
                requirementStyle);
        }
        else if (heartbreakTask)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    "【必须完成】\n□ 完成任务歌词\n□ 录音并保存 TAKE\n□ 混音并发布成品\n□ 给人声加入失真效果",
                    "【MUST COMPLETE】\n□ FINISH TASK LYRICS\n□ RECORD + SAVE A TAKE\n□ MIX + RELEASE A MASTER\n□ APPLY VOCAL DISTORTION"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【任务方向】\n失恋 · 阴暗 · 可辨识\n避免过于开心或混乱",
                    "【JOB DIRECTION】\nHEARTBROKEN · DARK · READABLE\nAVOID TOO HAPPY OR CHAOTIC"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【奖励判定】\n普通完成：$200\n精准命中：$400 · 失败：$0",
                    "【REWARD RULE】\nSTANDARD: $200\nPERFECT HIT: $400 · FAILED: $0"),
                requirementStyle);
        }
        else if (track05Task)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                Track05808ShoppingRequired()
                    ? SettingsText(
                        "【任务目标】\n□ 到商店购买 RARE 808 // F 单发\n让新的 808 成为成品中的关键落点",
                        "【MISSION】\n□ BUY RARE 808 // F ONE-SHOT IN THE STORE\nMAKE A NEW 808 THE DEFINING HIT IN THE TRACK")
                    : SettingsText(
                        "【任务目标】\n让新的 808 成为成品中的关键落点",
                        "【MISSION】\nMAKE A NEW 808 THE DEFINING HIT IN THE TRACK"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【创作方向】\n低频有冲击，也要给节奏留出空间",
                    "【DIRECTION】\nHIT HARD, BUT LEAVE ROOM FOR THE GROOVE"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【不作要求】\n无需任务写词\n可混入任意 Vocal",
                    "【NOT REQUIRED】\nNO TASK LYRICS NEEDED\nMIX IN ANY VOCAL"),
                requirementStyle);
        }
        else if (producerFeatTask)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    "【必须完成】\n□ Mixer 使用 BASEMENT CHROME\n□ 保存包含该 Beat 的成品\n□ 通过任务路线交付",
                    "【MUST COMPLETE】\n□ USE BASEMENT CHROME IN THE MIXER\n□ SAVE A MASTER CONTAINING THE BEAT\n□ DELIVER THROUGH THE TASK ROUTE"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【任务奖励】\n交付成功：¥120 · 粉丝 +12",
                    "【TASK REWARD】\nDELIVERED: ¥120 · FANS +12"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【不作要求】\n无需歌词、录音、音效或等级",
                    "【NOT REQUIRED】\nNO LYRICS, RECORDING, SFX, OR GRADE"),
                requirementStyle);
        }
        else if (EmoRapBeatTaskActive)
        {
            var requirementStyle = new GUIStyle(moodStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            GUI.color = beatRose;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 0),
                SettingsText(
                    $"【必须完成】\n□ 上传含吉他的文件\n□ 情绪达到 {EmoRapBeatPolicy.EmotionMinimum:0} 分\n□ 包含合格的 808 低频",
                    $"【MUST COMPLETE】\n□ UPLOAD A FILE WITH GUITAR\n□ EMOTION ≥ {EmoRapBeatPolicy.EmotionMinimum:0}\n□ INCLUDE QUALIFYING 808 BASS"),
                requirementStyle);
            GUI.color = beatIce;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 1),
                SettingsText(
                    "【交付方式】\n作品文档 → 联系人 → 上传文件",
                    "【DELIVERY】\nPROJECT FILES → CONTACT → UPLOAD"),
                requirementStyle);
            GUI.color = beatLavender;
            GUI.Label(StudioStillAliveTaskSectionRect(screen, 2),
                SettingsText(
                    "【失败处理】\n缺少的项目会标 × 并要求重新上传",
                    "【ON FAILURE】\nMISSING ITEMS SHOW ×; UPLOAD A REVISION"),
                requirementStyle);
        }
        else
        {
            GUI.Label(new Rect(screen.x + 10f, screen.y + 64f,
                    screen.width - 20f, 28f),
                EmoRapBeatTaskActive ? EmoRapBrief :
                    SettingsText($"方向：{CurrentBriefMood()}",
                        $"MOOD: {CurrentBriefMood()}"), moodStyle);
        }
        GUI.color = Color.white;
    }

    private static Rect StudioCurrentTaskBarRect(bool expanded)
    {
        var height = expanded ? 280f : 112f;
        var archive = StudioRapArchiveLauncherRect();
        return new Rect(archive.x, archive.yMax + 14f, 178f, height);
    }

    private static Rect StudioStillAliveTaskSectionRect(Rect screen,
        int section)
    {
        switch (section)
        {
            case 0:
                return new Rect(screen.x + 11f, screen.y + 65f,
                    screen.width - 22f, 82f);
            case 1:
                return new Rect(screen.x + 11f, screen.y + 151f,
                    screen.width - 22f, 43f);
            default:
                return new Rect(screen.x + 11f, screen.y + 198f,
                    screen.width - 22f, 62f);
        }
    }

    private static Rect MissionResultRequirementRect(Rect card, int index)
    {
        return new Rect(card.x + 16f, card.y + 63f + index * 17f,
            card.width - 32f, 16f);
    }

    private void DrawMissionResultRequirementLines(Rect card, string[] lines)
    {
        if (lines == null) return;
        var baseStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index] ?? "";
            var failed = line.StartsWith("×");
            GUI.color = line.StartsWith("✓") ? acid : failed
                ? beatRose : beatLavender;
            var lineRect = MissionResultRequirementRect(card, index);
            var lineStyle = new GUIStyle(baseStyle)
            {
                fontSize = failed ? 13 : 11,
                fontStyle = failed ? FontStyle.Bold : FontStyle.Normal
            };
            while (lineStyle.fontSize > 9 &&
                   lineStyle.CalcSize(new GUIContent(line)).x > lineRect.width)
                lineStyle.fontSize--;
            GUI.Label(lineRect, line, lineStyle);
        }
        GUI.color = Color.white;
    }

    private bool DrawProductionExitButton(Rect rect)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = hovered
            ? new Color(beatRose.r, beatRose.g, beatRose.b, .92f)
            : new Color(.055f, .035f, .082f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = hovered ? Color.white : beatLavender;
        DrawOutline(rect, 2f);
        GUI.color = Color.white;

        var labelStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 12,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(rect, SettingsText("退出", "EXIT"), labelStyle);
        if (hovered) UseHandCursor(rect);
        if (!UiButton(rect, GUIContent.none, GUIStyle.none)) return false;

        PlayAlchemyClick(.78f);
        if (stage == Stage.Release && !releaseUploadPending &&
            releaseSequenceStartedAt >= 0f)
        {
            chapterOneFlowDirectEntry = false;
            StopReleaseSongPlayback();
            ReturnToStudioAfterRelease();
        }
        else
        {
            ReturnDirectProductionFlowToStudio();
        }
        return true;
    }

    private void DrawSettingsVent(Rect rect)
    {
        GUI.color = new Color(.008f, .008f, .012f);
        GUI.DrawTexture(rect, whiteTexture);
        for (var line = 0; line < 5; line++)
        {
            GUI.color = new Color(.13f, .11f, .15f);
            GUI.DrawTexture(new Rect(rect.x + 12f,
                rect.y + 7f + line * 5f,
                rect.width - 24f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawSettingsLed(Rect rect, Color color)
    {
        GUI.color = new Color(color.r, color.g, color.b, .18f);
        GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f,
            rect.width + 6f, rect.height + 6f), whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .42f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 1f,
            Mathf.Max(1f, rect.width - 4f), 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawSettingsScrew(Vector2 center)
    {
        GUI.color = new Color(.22f, .18f, .21f);
        GUI.DrawTexture(new Rect(center.x - 4f, center.y - 4f,
            8f, 8f), whiteTexture);
        GUI.color = new Color(.025f, .022f, .028f);
        GUI.DrawTexture(new Rect(center.x - 2f, center.y - 1f,
            4f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private static void DrawPinnedLabel(
        Rect rect, string text, GUIStyle sourceStyle, Color textColor)
    {
        var style = new GUIStyle(sourceStyle);
        style.normal.textColor = textColor;
        style.hover.textColor = textColor;
        style.active.textColor = textColor;
        style.focused.textColor = textColor;
        style.onNormal.textColor = textColor;
        style.onHover.textColor = textColor;
        style.onActive.textColor = textColor;
        style.onFocused.textColor = textColor;
        GUI.Label(rect, text, style);
    }

    private void DrawBackground()
    {
        GUI.color = new Color(0.018f, 0.018f, 0.022f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);

        var studioHub = !showingPrologue && stage == Stage.Brief;
        var hardwarePage = !showingPrologue &&
                           (stage == Stage.Beat || stage == Stage.Lyrics ||
                            stage == Stage.Record || stage == Stage.Mix ||
                            stage == Stage.Release ||
                            tutorialRunActive);
        if (studioHub && (recordingDeskTexture != null ||
                          studioHomeRoomTexture != null))
        {
            GUI.color = Color.white;
            var usesHomeRoom = !internetStudioActive &&
                               studioHomeRoomTexture != null;
            var usesWideInternetRoom = internetStudioActive &&
                                       UsesWideInternetRoomBackground();
            var hubTexture = internetStudioActive && internetStudioTexture != null
                ? InternetStudioMotionTexture()
                : usesHomeRoom ? studioHomeRoomTexture : recordingDeskTexture;
            var roomRect = usesHomeRoom || usesWideInternetRoom
                ? StudioHomeBackgroundCanvasRect()
                : new Rect(0f, StudioBackgroundShiftY, 1180f, 760f);
            GUI.DrawTexture(roomRect, hubTexture,
                usesHomeRoom || usesWideInternetRoom
                ? StudioHomeBackgroundScaleMode
                : ScaleMode.StretchToFill);
            GUI.color = new Color(.02f, .008f, .035f, .08f);
            GUI.DrawTexture(new Rect(0, 108f, 1180, 652f), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .11f);
            for (var y = 109; y < 760; y += 4)
                GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (hardwarePage)
        {
            GUI.color = new Color(.018f, .012f, .034f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);
            if (studioLampGlowTexture != null)
            {
                GUI.color = new Color(.58f, .34f, .78f, .10f);
                GUI.DrawTexture(new Rect(-130f, -100f, 680f, 520f), studioLampGlowTexture);
            }
            GUI.color = new Color(0f, 0f, 0f, .16f);
            for (var y = 1; y < 760; y += 4)
                GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (showingPrologue)
        {
            GUI.color = new Color(.008f, .005f, .016f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);
            GUI.color = new Color(.34f, .12f, .46f, .12f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), noiseTexture);
            GUI.color = Color.white;
            return;
        }

        var beforeBeatDesk = showingPrologue || stage == Stage.Brief;
        if (beforeBeatDesk && recordingDeskTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 108, 1180, 568), recordingDeskTexture,
                ScaleMode.ScaleAndCrop);
            GUI.color = new Color(.015f, .008f, .025f, showingPrologue ? .28f : .18f);
            GUI.DrawTexture(new Rect(0, 108, 1180, 568), whiteTexture);
        }

        // Y2K 地下杂志式网格与扫描线。
        GUI.color = new Color(0.52f, 0.44f, 0.70f, beforeBeatDesk ? 0.045f : 0.10f);
        for (var x = 22; x < 1180; x += 42)
            GUI.DrawTexture(new Rect(x, 0, 1, 760), whiteTexture);
        for (var y = 18; y < 760; y += 42)
            GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .18f);
        for (var y = 1; y < 760; y += 4)
            GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);

        GUI.color = hardwarePage
            ? new Color(.075f, .065f, .145f, .96f)
            : new Color(0.35f, 0.12f, 0.64f, 0.46f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 108), whiteTexture);
        GUI.color = hardwarePage ? new Color(.40f, .88f, .94f, .74f) : new Color(.74f, 1f, .08f, .92f);
        GUI.DrawTexture(new Rect(0, 104, 1180, 4), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .055f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), noiseTexture);

        if (hardwarePage && studioLampGlowTexture != null)
        {
            GUI.color = new Color(.62f, .38f, .82f, .11f);
            GUI.DrawTexture(new Rect(-100f, -70f, 540f, 390f), studioLampGlowTexture);
            GUI.color = new Color(.28f, .36f, .66f, .055f);
            GUI.DrawTexture(new Rect(220f, 40f, 760f, 560f), studioLampGlowTexture);
        }
        GUI.color = hardwarePage
            ? new Color(.24f, .17f, .34f)
            : warning;
        var edgeWidth = hardwarePage ? 5f : 13f;
        GUI.DrawTexture(new Rect(0, 0, edgeWidth, 760), whiteTexture);
        GUI.DrawTexture(new Rect(1180f - edgeWidth, 0, edgeWidth, 760), whiteTexture);
        GUI.color = Color.white;

        if (hardwarePage)
        {
            var ab = new Rect(18, 676, 52, 25);
            var signal = new Rect(1058, 676, 96, 25);
            DrawPhoneInsetPanel(ab, new Color(.040f, .032f, .052f), false, false);
            DrawPhoneInsetPanel(signal, new Color(.040f, .032f, .052f), false, false);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(ab.x + 7f, ab.center.y - 2f, 4f, 4f), whiteTexture);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(signal.x + 7f, signal.center.y - 2f, 4f, 4f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(ab.x + 13f, ab.y + 2f, ab.width - 16f, ab.height - 4f),
                "A/B", phoneNavStyle);
            GUI.Label(new Rect(signal.x + 13f, signal.y + 2f, signal.width - 16f, signal.height - 4f),
                "NO SIGNAL", phoneNavStyle);
        }
        else
        {
            GUI.color = acid;
            GUI.DrawTexture(new Rect(18, 676, 42, 25), whiteTexture);
            GUI.DrawTexture(new Rect(1070, 676, 84, 25), whiteTexture);
            GUI.color = Color.black;
            GUI.Label(new Rect(18, 676, 42, 25), "A/B", tagStyle);
            GUI.Label(new Rect(1070, 676, 84, 25), "NO SIGNAL", tagStyle);
            GUI.color = Color.white;
        }
    }






    private void DrawHeader()
    {
        if (!showingPrologue && (stage == Stage.Beat || tutorialRunActive))
        {
            var header = new Rect(64f, 24f, 1052f, 76f);
            DrawBeatChassisPanel(header, false);
            GUI.color = beatLavender;
            GUI.DrawTexture(new Rect(header.x + 5f, header.y + 5f, 3f, header.height - 10f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(header.x + 28f, header.y + 12f, 390f, 32f),
                stage == Stage.Beat ? "UNDERGO // BEAT LAB" : "UNDERGO // FIRST RELEASE", beatHeaderStyle);
            GUI.Label(new Rect(header.x + 30f, header.y + 45f, 378f, 18f),
                tutorialRunActive
                    ? $"NO.{DisplayPlayerId()} · TUTORIAL {TutorialStepNumber()}/4"
                    : $"NO.{DisplayPlayerId()} · LOCAL SESSION", phoneNavStyle);

            var bpmPanel = new Rect(header.x + 414f, header.y + 13f, 112f, 48f);
            DrawBeatScreenPanel(bpmPanel);
            GUI.Label(new Rect(bpmPanel.x + 8f, bpmPanel.y + 7f, bpmPanel.width - 16f, 18f),
                $"{beatBpms[beatIndex]} BPM", phoneButtonLabelStyle);
            GUI.Label(new Rect(bpmPanel.x + 8f, bpmPanel.y + 26f, bpmPanel.width - 16f, 14f),
                "PATTERN 01", phoneNavStyle);

            var waveform = new Rect(header.x + 538f, header.y + 13f, 246f, 48f);
            DrawBeatScreenPanel(waveform);
            DrawBeatWaveform(waveform);

            var offline = new Rect(header.xMax - 252f, header.y + 13f, 230f, 48f);
            DrawBeatScreenPanel(offline);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(offline.x + 13f, offline.y + 18f, 7f, 7f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(offline.x + 28f, offline.y + 7f, 120f, 18f),
                "LOCAL / OFFLINE", phoneButtonLabelStyle);
            DrawMiniStereoMeter(new Rect(offline.x + 150f, offline.y + 9f, 66f, 28f));
            return;
        }

        GUI.Label(new Rect(64, 26, 680, 54), showingPrologue ? LabelName : "SHOW ME THE RAP", titleStyle);
        GUI.Label(new Rect(66, 82, 720, 28),
            showingPrologue
                ? Loc("app.header.incoming_call")
                : LocFormat("app.header.release_incident", DisplayPlayerId()),
            subtitleStyle);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(900, 30, 214, 42), whiteTexture);
        GUI.color = Color.black;
        GUI.Label(new Rect(914, 37, 190, 28), "● LOCAL // OFFLINE", tagStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(902, 76, 214, 22), "REC_0007  00:00:00", smallStyle);
    }

    private void DrawBackButton()
    {
        if (stage == Stage.Brief) return;
        if (stage == Stage.Beat || tutorialRunActive)
        {
            if (DrawBeatHardwareButton(new Rect(16, 34, 42, 42), "<", false))
                NavigateBack();
            GUI.Label(new Rect(10, 78, 58, 20), "ESC", phoneNavStyle);
            return;
        }
        var oldBackground = GUI.backgroundColor;
        GUI.backgroundColor = new Color(.25f, .20f, .32f);
        if (UiButton(new Rect(16, 34, 42, 42), "‹", buttonStyle))
            NavigateBack();
        GUI.backgroundColor = oldBackground;
        GUI.Label(new Rect(16, 78, 84, 20),
            SettingsText("ESC 返回", "ESC BACK"), smallStyle);
    }

    private void NavigateBack()
    {
        if (phoneOpen || storeOpen || notebookOpen || microphoneInspectOpen)
        {
            phoneOpen = false;
            storeOpen = false;
            notebookOpen = false;
            microphoneInspectOpen = false;
            status = SettingsText("已关闭当前窗口", "CURRENT WINDOW CLOSED");
            return;
        }

        if (showingPrologue)
        {
            if (prologuePage > 0)
            {
                prologuePage--;
                prologuePanelRevealAt = Time.unscaledTime;
                if (prologuePage == 1)
                {
                    nextPhoneNotificationPulseAt = Time.unscaledTime;
                    phoneNotificationPulseIndex = 0;
                }
                else if (phoneNotificationSource != null)
                {
                    phoneNotificationSource.Stop();
                }
                status = SettingsText("已返回上一格开场分镜",
                    "RETURNED TO THE PREVIOUS OPENING PANEL");
            }
            return;
        }

        if (stage == Stage.Brief) return;
        if (chapterOneFlowDirectEntry)
        {
            ReturnDirectProductionFlowToStudio();
            return;
        }
        StopTakePreview();
        switch (stage)
        {
            case Stage.Beat:
                StopBeatboxRecording();
                StopMelodyPadRecording();
                beatSource.Stop();
                padSource.Stop();
                stage = Stage.Brief;
                status = SettingsText("已回到录音室 · 当前 Beat 草稿仍然保留",
                    "BACK IN THE STUDIO · CURRENT BEAT DRAFT KEPT");
                break;
            case Stage.Lyrics:
                beatSource.Stop();
                stage = Stage.Beat;
                status = SettingsText("已返回编曲 · 歌词草稿仍然保留",
                    "BACK TO BEAT · LYRIC DRAFT KEPT");
                break;
            case Stage.Record:
                CancelRecordingForNavigation();
                stage = Stage.Lyrics;
                status = SettingsText("已返回歌词本 · 已保存的 Take 不会被删除",
                    "BACK TO LYRICS · SAVED TAKE KEPT");
                break;
            case Stage.Mix:
                isMixing = false;
                CancelMixAlchemyRender();
                CancelFinalTranscription();
                stage = Stage.Record;
                PrepareRecordingBackingSelection();
                BeginMicrophoneWarmup();
                status = SettingsText("已返回录音检查 · Beat、歌词和 Take 均已保留",
                    "BACK TO TAKE REVIEW · BEAT, LYRICS, AND TAKE KEPT");
                break;
            case Stage.Release:
                releaseGeneration++;
                aiGenerating = false;
                if (releaseUploadPending)
                {
                    releaseUploadPending = false;
                    stage = Stage.Brief;
                    status = SettingsText("已关闭发行电脑 · 返回录音棚",
                        "RELEASE TERMINAL CLOSED · BACK IN THE STUDIO");
                }
                else
                {
                    stage = Stage.Mix;
                    status = SettingsText("已返回后期页面 · 发行结果暂时保留",
                        "BACK TO MIX · RELEASE RESULT KEPT FOR NOW");
                }
                break;
        }
    }

    private void ReturnDirectProductionFlowToStudio()
    {
        var uploadedRelease = stage == Stage.Release &&
                              !releaseUploadPending &&
                              releaseSequenceStartedAt >= 0f;
        if (uploadedRelease)
        {
            chapterOneFlowDirectEntry = false;
            ReturnToStudioAfterRelease();
            return;
        }

        StopTakePreview();
        StopBeatboxRecording();
        StopMelodyPadRecording();
        CancelRecordingForNavigation();
        isMixing = false;
        CancelMixAlchemyRender();
        CancelFinalTranscription();
        releaseGeneration++;
        aiGenerating = false;
        releaseUploadPending = false;
        chapterOneFlowDirectEntry = false;
        stage = Stage.Brief;
        status = SettingsText("已返回录音棚主页面 · 当前草稿仍然保留",
            "BACK IN THE STUDIO · CURRENT DRAFT KEPT");
    }

    private void CancelRecordingForNavigation()
    {
        isRecording = false;
        isArmingRecording = false;
        StopFreestyleRecordingBgm();
        StopMicrophoneInput();
        CancelLiveTranscription(false);
        // Leaving the booth ends the active take session. Otherwise a final
        // recognizer started for the previous take can finish on the Lyrics
        // page and write its result into the next visit to the booth.
        CancelFinalTranscription();
        beatSource.Stop();
        vocalSource.Stop();
    }

    private void DrawPrologue()
    {
        GUI.color = new Color(.004f, .003f, .010f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);

        var elapsed = Mathf.Max(0f, Time.unscaledTime - prologuePanelRevealAt);
        if (prologuePage >= 4)
        {
            DrawOpeningIdentityPage(elapsed);
            return;
        }

        var comicRect = new Rect(0f, 0f, 1180f, 664f);
        for (var index = 0; index <= prologuePage && index < 4; index++)
        {
            var panelElapsed = index == prologuePage ? elapsed : 99f;
            var reveal = index == prologuePage
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .34f))
                : 1f;
            var panelRect = OpeningPanelRect(index);
            panelRect.x += (1f - reveal) * (index % 2 == 0 ? -46f : 46f);
            panelRect.y += (1f - reveal) * 14f;

            switch (index)
            {
                case 0:
                {
                    var breathe = (Mathf.Sin(Time.unscaledTime * .72f) + 1f) * .8f;
                    var roomRect = new Rect(panelRect.x - breathe, panelRect.y - breathe,
                        panelRect.width + breathe * 2f, panelRect.height + breathe * 2f);
                    DrawOpeningTexture(openingComicPanels[0], roomRect);

                    var flicker = .012f +
                                  Mathf.PerlinNoise(Time.unscaledTime * 3.1f, 2.7f) * .026f;
                    GUI.color = new Color(1f, .12f, .66f, flicker);
                    GUI.DrawTexture(new Rect(panelRect.x + panelRect.width * .60f,
                        panelRect.y + panelRect.height * .04f,
                        panelRect.width * .36f, panelRect.height * .43f), whiteTexture);
                    break;
                }
                case 1:
                {
                    var ringEnvelope = Mathf.Pow(
                        Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f)), 3f);
                    var shakeX = Mathf.Round(Mathf.Sin(Time.unscaledTime * 48f) *
                                             1.4f * ringEnvelope);
                    var shakeY = Mathf.Round(Mathf.Sin(Time.unscaledTime * 64f) *
                                             .7f * ringEnvelope);
                    var phoneRect = new Rect(panelRect.x + shakeX, panelRect.y + shakeY,
                        panelRect.width, panelRect.height);
                    DrawOpeningTexture(openingComicPanels[1], phoneRect);
                    if (studioLampGlowTexture != null)
                    {
                        // Use a feathered glow instead of a translucent solid
                        // rectangle. The old rectangle exposed a cyan box as
                        // soon as the ringing panel shifted by a few pixels.
                        GUI.color = new Color(.16f, .92f, 1f,
                            .09f + ringEnvelope * .16f);
                        GUI.DrawTexture(new Rect(
                                phoneRect.x + phoneRect.width * .22f,
                                phoneRect.y + phoneRect.height * .08f,
                                phoneRect.width * .60f,
                                phoneRect.height * .78f),
                            studioLampGlowTexture);
                    }
                    break;
                }
                case 2:
                {
                    var talkBob = Mathf.Sin(Time.unscaledTime * 8.5f) * 1.1f;
                    var bossRect = new Rect(panelRect.x, panelRect.y + talkBob,
                        panelRect.width, panelRect.height);
                    DrawOpeningTexture(openingComicPanels[2], bossRect);
                    DrawOpeningBossSpeech(bossRect, panelElapsed);
                    break;
                }
                default:
                    DrawOpeningDoorAnimation(panelRect, panelElapsed);
                    break;
            }

            if (index == prologuePage && reveal < 1f)
            {
                GUI.color = new Color(0f, 0f, 0f, 1f - reveal);
                GUI.DrawTexture(panelRect, whiteTexture);
            }
        }

        GUI.color = new Color(0f, 0f, 0f, .20f);
        GUI.DrawTexture(comicRect, noiseTexture);
        GUI.color = Color.white;

        DrawOpeningProgress();
        if (prologuePage < 4)
        {
            var prompt = prologuePage == 0 ? Loc("opening.prompt.continue") :
                prologuePage == 1 ? Loc("opening.prompt.answer") :
                prologuePage == 2 ? Loc("opening.prompt.studio") :
                Loc("opening.prompt.continue");
            GUI.color = new Color(.90f, .88f, .92f,
                .62f + (Mathf.Sin(Time.unscaledTime * 4f) + 1f) * .16f);
            GUI.Label(new Rect(916f, 700f, 210f, 28f), prompt + "  →",
                beatHardwareSmallLabelStyle);
            GUI.color = Color.white;
            var canAdvance = prologuePage < 3 || elapsed >= 1.05f;
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && canAdvance;
            var advanceClicked = UiButton(new Rect(0f, 0f, 1180f, 760f),
                GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            if (advanceClicked)
                AdvanceOpeningPrologue();
            return;
        }
    }

    private void DrawOpeningIdentityPage(float elapsed)
    {
        var doorTexture = openingComicPanels[3];
        if (doorTexture != null)
        {
            GUI.color = new Color(.72f, .68f, .78f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, 1180f, 760f),
                doorTexture, new Rect(.5f, 0f, .5f, .5f), true);
        }

        GUI.color = new Color(.004f, .004f, .014f, .58f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.002f, .002f, .010f, .62f);
        GUI.DrawTexture(new Rect(0f, 0f, 620f, 760f), whiteTexture);
        GUI.color = new Color(.95f, .12f, .54f,
            .035f + (Mathf.Sin(Time.unscaledTime * 2.7f) + 1f) * .018f);
        GUI.DrawTexture(new Rect(610f, 50f, 550f, 650f), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .18f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), noiseTexture);

        var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .38f));
        var slide = (1f - reveal) * 34f;

        // Left side keeps the page cinematic and lets the open studio remain visible.
        GUI.color = new Color(.96f, .18f, .58f, reveal);
        GUI.DrawTexture(new Rect(60f - slide, 58f, 8f, 98f), whiteTexture);
        GUI.color = Color.white;
        var eyebrowStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Overflow
        };
        DrawPinnedLabel(new Rect(84f - slide, 56f, 530f, 42f),
            "UNDERGO // NEW ARTIST INTAKE", eyebrowStyle,
            new Color(.92f, .30f, .62f, reveal));
        DrawPinnedLabel(new Rect(84f - slide, 99f, 500f, 38f),
            "SESSION 0007 · LOCAL / OFFLINE", eyebrowStyle,
            new Color(.48f, .87f, 1f, reveal));

        var numberStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 72,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Overflow,
            wordWrap = false
        };
        var numberRect = new Rect(50f - slide, 126f, 600f, 112f);
        DrawPinnedLabel(new Rect(numberRect.x + 3f, numberRect.y + 2f,
                numberRect.width, numberRect.height),
            "NEW VOICE", numberStyle,
            new Color(.14f, .76f, 1f, .13f * reveal));
        DrawPinnedLabel(numberRect, "NEW VOICE", numberStyle,
            new Color(.98f, .16f, .55f, .43f * reveal));

        var identityTitleStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 58,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        identityTitleStyle.normal.textColor = new Color(.97f, .94f, .97f, reveal);
        GUI.Label(new Rect(76f - slide, 214f, 500f, 158f),
            Loc("opening.identity.title"), identityTitleStyle);

        var subtitleStyle = new GUIStyle(beatSectionTitleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 26,
            fontStyle = FontStyle.Bold
        };
        subtitleStyle.normal.textColor = new Color(.25f, .88f, 1f, reveal);
        GUI.Label(new Rect(80f - slide, 370f, 480f, 48f),
            Loc("opening.identity.subtitle"), subtitleStyle);

        GUI.color = new Color(.60f, .55f, .68f, .72f * reveal);
        GUI.DrawTexture(new Rect(80f - slide, 438f, 408f, 2f), whiteTexture);
        GUI.color = Color.white;
        var copyStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 18,
            wordWrap = true
        };
        copyStyle.normal.textColor = new Color(.72f, .68f, .78f, reveal);
        GUI.Label(new Rect(80f - slide, 462f, 430f, 92f),
            Loc("opening.identity.copy"), copyStyle);

        eyebrowStyle.normal.textColor = new Color(.96f, .18f, .58f, reveal);
        GUI.color = Color.white;
        GUI.Label(new Rect(80f - slide, 600f, 260f, 32f),
            "///  SIGN THE NOISE", eyebrowStyle);

        // Right side is an asymmetrical registration terminal instead of a modal box.
        var cardRect = new Rect(646f + slide, 82f, 476f, 596f);
        GUI.color = new Color(.010f, .008f, .026f, .91f * reveal);
        GUI.DrawTexture(cardRect, whiteTexture);
        GUI.color = new Color(.82f, .76f, .84f, .82f * reveal);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, cardRect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.yMax - 2f, cardRect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, 2f, cardRect.height), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.xMax - 2f, cardRect.y, 2f, cardRect.height), whiteTexture);
        GUI.color = new Color(.96f, .18f, .58f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, 126f, 8f), whiteTexture);
        GUI.color = new Color(.18f, .84f, 1f, reveal);
        GUI.DrawTexture(new Rect(cardRect.xMax - 88f, cardRect.yMax - 8f, 88f, 8f),
            whiteTexture);
        GUI.color = Color.white;

        var terminalHeaderStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            clipping = TextClipping.Overflow
        };
        DrawPinnedLabel(new Rect(cardRect.x + 34f, cardRect.y + 26f,
                cardRect.width - 68f, 42f),
            "ARTIST REGISTRATION // 01", terminalHeaderStyle,
            new Color(.90f, .84f, .92f, reveal));
        GUI.color = new Color(.24f, .22f, .31f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x + 34f, cardRect.y + 78f,
            cardRect.width - 68f, 2f), whiteTexture);

        DrawPinnedLabel(new Rect(cardRect.x + 38f, cardRect.y + 106f,
                cardRect.width - 76f, 42f),
            Loc("opening.identity.stage_name"), terminalHeaderStyle,
            new Color(.26f, .88f, 1f, reveal));

        var playerIdRect = new Rect(cardRect.x + 36f, cardRect.y + 154f,
            cardRect.width - 72f, 68f);
        var playerIdFocused =
            GUI.GetNameOfFocusedControl() == "PlayerIdField";
        var inputAccent = playerIdFocused ? beatIce : beatLavender;
        GUI.color = new Color(inputAccent.r, inputAccent.g, inputAccent.b,
            (playerIdFocused ? .96f : .62f) * reveal);
        GUI.DrawTexture(playerIdRect, whiteTexture);
        GUI.color = new Color(.012f, .010f, .030f, .98f * reveal);
        GUI.DrawTexture(new Rect(playerIdRect.x + 2f, playerIdRect.y + 2f,
            playerIdRect.width - 4f, playerIdRect.height - 4f), whiteTexture);
        GUI.color = new Color(inputAccent.r, inputAccent.g, inputAccent.b,
            (playerIdFocused ? .92f : .48f) * reveal);
        GUI.DrawTexture(new Rect(playerIdRect.x + 2f, playerIdRect.y + 2f,
            6f, playerIdRect.height - 4f), whiteTexture);
        GUI.DrawTexture(new Rect(playerIdRect.x + 12f, playerIdRect.yMax - 7f,
            playerIdRect.width - 24f, 2f), whiteTexture);

        GUI.color = new Color(1f, 1f, 1f, reveal);
        var playerIdInputRect = new Rect(playerIdRect.x + 14f,
            playerIdRect.y, playerIdRect.width - 24f, playerIdRect.height);
        // TextField caret layout follows its padding more reliably than its
        // vertical alignment. Give this tall terminal field symmetric vertical
        // padding so the caret, entered text and placeholder share one baseline.
        var playerIdInputStyle = new GUIStyle(lyricEditorStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 14, 16, 16)
        };
        var nativeCursorColor = GUI.skin.settings.cursorColor;
        if (playerIdFocused)
            GUI.skin.settings.cursorColor = Color.clear;
        GUI.SetNextControlName("PlayerIdField");
        var playerIdInputEventType = Event.current.type;
        var playerIdInputEventCharacter = Event.current.character;
        var previousPlayerId = playerId;
        playerId = GUI.TextField(playerIdInputRect, playerId, 18,
            playerIdInputStyle);
        GUI.skin.settings.cursorColor = nativeCursorColor;
        DrawReactiveInputFx("PlayerIdField", playerIdInputRect,
            playerIdInputStyle, previousPlayerId, playerId,
            playerIdInputEventType, playerIdInputEventCharacter, beatIce);
        if (elapsed < .12f)
            GUI.FocusControl("PlayerIdField");
        playerIdFocused = GUI.GetNameOfFocusedControl() == "PlayerIdField";
        if (playerIdFocused && Event.current.type == EventType.Repaint &&
            Mathf.Repeat(Time.unscaledTime, 1f) < .58f)
        {
            var editor = (TextEditor)GUIUtility.GetStateObject(
                typeof(TextEditor), GUIUtility.keyboardControl);
            var cursorIndex = Mathf.Clamp(editor.cursorIndex, 0, playerId.Length);
            var beforeCursor = playerId.Substring(0, cursorIndex);
            var caretMeasureStyle = new GUIStyle(playerIdInputStyle)
            {
                padding = new RectOffset(),
                margin = new RectOffset(),
                border = new RectOffset(),
                overflow = new RectOffset()
            };
            var caretX = playerIdInputRect.x + playerIdInputStyle.padding.left +
                         caretMeasureStyle.CalcSize(
                             new GUIContent(beforeCursor)).x;
            const float caretHeight = 24f;
            GUI.color = new Color(.94f, .96f, .98f, reveal);
            GUI.DrawTexture(new Rect(caretX,
                playerIdInputRect.center.y - caretHeight * .5f,
                2f, caretHeight), whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, reveal);
        }
        if (string.IsNullOrEmpty(playerId))
        {
            var placeholderStyle = new GUIStyle(playerIdInputStyle)
            {
                fontSize = 16,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false
            };
            var placeholderRect = playerIdInputRect;
            if (playerIdFocused)
            {
                placeholderRect.x += 8f;
                placeholderRect.width -= 8f;
            }
            DrawPinnedLabel(placeholderRect,
                Loc("opening.identity.placeholder"),
                placeholderStyle,
                new Color(.46f, .52f, .62f, .82f * reveal));
        }
        GUI.color = Color.white;

        var hasName = !string.IsNullOrWhiteSpace(playerId);
        var helperStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16
        };
        helperStyle.normal.textColor = hasName
            ? new Color(.72f, .68f, .78f, reveal)
            : new Color(.58f, .54f, .64f, reveal);
        GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 238f,
                cardRect.width - 76f, 30f),
            hasName
                ? LocFormat("opening.identity.preview",
                    playerId.Trim().ToUpperInvariant())
                : Loc("opening.identity.waiting"),
            helperStyle);

        GUI.color = new Color(.24f, .22f, .31f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x + 34f, cardRect.y + 292f,
            cardRect.width - 68f, 2f), whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(cardRect.x + 38f, cardRect.y + 308f,
                cardRect.width - 76f, 40f),
            "STATUS", terminalHeaderStyle,
            new Color(.56f, .51f, .63f, reveal));
        var statusStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 17,
            wordWrap = true
        };
        statusStyle.normal.textColor = new Color(.78f, .73f, .82f, reveal);
        GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 350f,
                cardRect.width - 76f, 70f),
            hasName
                ? Loc("opening.identity.registered")
                : Loc("opening.identity.unregistered"),
            statusStyle);

        var actionRect = new Rect(cardRect.x + 36f, cardRect.y + 468f,
            cardRect.width - 72f, 78f);
        var hovered = hasName && actionRect.Contains(Event.current.mousePosition);
        GUI.color = hasName
            ? (hovered ? beatIce : beatRose)
            : new Color(.17f, .15f, .22f, reveal);
        GUI.DrawTexture(actionRect, whiteTexture);
        GUI.color = new Color(.022f, .016f, .042f, reveal);
        GUI.DrawTexture(new Rect(actionRect.x + 3f, actionRect.y + 3f,
            actionRect.width - 6f, actionRect.height - 6f), whiteTexture);
        GUI.color = Color.white;

        var actionStyle = new GUIStyle(beatHardwareLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        actionStyle.normal.textColor = hasName
            ? new Color(.94f, .90f, .96f, reveal)
            : new Color(.44f, .41f, .49f, reveal);
        var actionLabel = Loc("opening.identity.action");
        var availableLabelWidth = actionRect.width - 48f;
        while (actionStyle.fontSize > 13 &&
               actionStyle.CalcSize(new GUIContent(actionLabel)).x >
               availableLabelWidth)
            actionStyle.fontSize--;
        GUI.Label(new Rect(actionRect.x + 24f, actionRect.y,
                availableLabelWidth, actionRect.height), actionLabel,
            actionStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(actionRect);

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && hasName;
        var startClicked = UiButton(actionRect, GUIContent.none, GUIStyle.none);
        GUI.enabled = wasEnabled;
        if (!startClicked) return;

        playerId = playerId.Trim().ToUpperInvariant();
        showingPrologue = false;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        BeginFirstStudioBossGreeting();
        if (!TryTriggerHeartbreakDebugEvent() &&
            !TryTriggerProducerFeatDebugEvent())
        {
            firstStudioBossGreetingOpensJobPopup = true;
            status = LocFormat("opening.identity.entered", playerId);
        }
        SaveCareerProgress();
    }

    private static Rect OpeningPanelRect(int index)
    {
        switch (index)
        {
            case 0: return new Rect(16f, 18f, 676f, 290f);
            case 1: return new Rect(686f, 24f, 478f, 258f);
            case 2: return new Rect(22f, 314f, 626f, 332f);
            default: return new Rect(638f, 288f, 526f, 358f);
        }
    }

    private void DrawOpeningTexture(Texture2D texture, Rect rect)
    {
        if (texture == null) return;
        GUI.color = Color.white;
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
    }

    private void DrawOpeningBossSpeech(Rect panelRect, float elapsed)
    {
        var speech = Loc("opening.boss.speech");
        var visibleCount = Mathf.Clamp(
            Mathf.FloorToInt(Mathf.Max(0f, elapsed - .18f) / .045f),
            0, speech.Length);
        var visibleSpeech = speech.Substring(0, visibleCount);
        var speechStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(13, Mathf.RoundToInt(25f * panelRect.width / 1180f)),
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        var speechColor = new Color(.055f, .070f, .125f);
        // GUI.Label still switches to its inherited hover state when the
        // full-screen "continue" hotspot is under the pointer. Pin every
        // interaction state to the same ink color so the pale speech bubble
        // cannot wash the dialogue out.
        speechStyle.normal.textColor = speechColor;
        speechStyle.hover.textColor = speechColor;
        speechStyle.active.textColor = speechColor;
        speechStyle.focused.textColor = speechColor;
        speechStyle.onNormal.textColor = speechColor;
        speechStyle.onHover.textColor = speechColor;
        speechStyle.onActive.textColor = speechColor;
        speechStyle.onFocused.textColor = speechColor;
        GUI.Label(new Rect(
            panelRect.x + panelRect.width * (548f / 1180f),
            panelRect.y + panelRect.height * (72f / 664f),
            panelRect.width * (566f / 1180f),
            panelRect.height * (270f / 664f)), visibleSpeech, speechStyle);
    }

    private void DrawOpeningDoorAnimation(Rect rect, float elapsed)
    {
        var texture = openingComicPanels[3];
        if (texture == null) return;
        var frame = elapsed < .24f ? 0 :
            elapsed < .50f ? 1 :
            elapsed < .82f ? 2 : 3;
        Rect uv;
        switch (frame)
        {
            case 0: uv = new Rect(0f, .5f, .5f, .5f); break;
            case 1: uv = new Rect(.5f, .5f, .5f, .5f); break;
            case 2: uv = new Rect(0f, 0f, .5f, .5f); break;
            default: uv = new Rect(.5f, 0f, .5f, .5f); break;
        }

        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
        if (frame == 3)
        {
            var pulse = (Mathf.Sin(elapsed * 3.4f) + 1f) * .5f;
            GUI.color = new Color(.18f, .92f, 1f, .012f + pulse * .020f);
            GUI.DrawTexture(new Rect(
                rect.x + rect.width * .46f,
                rect.y + rect.height * .32f,
                rect.width * .30f,
                rect.height * .54f), whiteTexture);
            GUI.color = Color.white;
        }
    }

    private void DrawOpeningProgress()
    {
        GUI.color = new Color(.010f, .008f, .020f, .96f);
        GUI.DrawTexture(new Rect(0f, 664f, 1180f, 96f), whiteTexture);
        for (var index = 0; index < 4; index++)
        {
            GUI.color = index <= prologuePage
                ? (index == prologuePage ? beatIce : beatLavender)
                : new Color(.22f, .20f, .28f);
            GUI.DrawTexture(new Rect(48f + index * 28f, 708f, 16f, 6f), whiteTexture);
        }
        GUI.color = new Color(.56f, .53f, .62f);
        GUI.Label(new Rect(48f, 680f, 220f, 22f),
            $"OPENING // 0{prologuePage + 1}", releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void AdvanceOpeningPrologue()
    {
        if (prologuePage >= 4) return;
        prologuePage++;
        prologuePanelRevealAt = Time.unscaledTime;
        if (prologuePage == 1)
        {
            nextPhoneNotificationPulseAt = Time.unscaledTime;
            phoneNotificationPulseIndex = 0;
            status = SettingsText("地板上的手机正在响",
                "THE PHONE ON THE FLOOR IS RINGING");
        }
        else if (prologuePage == 2)
        {
            if (phoneNotificationSource != null)
                phoneNotificationSource.Stop();
            phoneNotificationSoundActive = false;
            status = SettingsText("老板正在电话里催你开工",
                "THE BOSS IS TELLING YOU TO GET TO WORK");
        }
        else if (prologuePage == 3)
        {
            status = SettingsText("录音室的门已经打开",
                "THE STUDIO DOOR IS OPEN");
        }
        else
        {
            status = SettingsText("输入名字 · 开启地下说唱生涯",
                "ENTER A NAME · START YOUR UNDERGROUND RAP CAREER");
        }
    }

    private void DrawComicCaption(Rect rect, string heading, string body, Color accentColor)
    {
        GUI.color = new Color(.006f, .004f, .014f, .88f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 6f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.028f, .020f, .048f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 6f, rect.height), whiteTexture);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 10f,
            rect.width - 30f, 32f), heading, subtitleStyle);
        GUI.color = new Color(.91f, .88f, .94f);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 45f,
            rect.width - 28f, rect.height - 54f), body, releaseCommentStyle);
        GUI.color = Color.white;
    }

    private string DisplayPlayerId()
    {
        return string.IsNullOrWhiteSpace(playerId) ? "NEW VOICE" : playerId.Trim().ToUpperInvariant();
    }

    private int TutorialStepNumber()
    {
        switch (stage)
        {
            case Stage.Beat: return 1;
            case Stage.Lyrics: return 2;
            case Stage.Record: return 2;
            case Stage.Mix: return 3;
            case Stage.Release: return 4;
            default: return 1;
        }
    }

    private Rect TutorialContentRect(Rect localRect)
    {
        if (stage == Stage.Beat || stage == Stage.Lyrics ||
            stage == Stage.Record || stage == Stage.Mix ||
            stage == Stage.Release)
            return localRect;
        return new Rect(localRect.x + 64f, localRect.y + 112f,
            localRect.width, localRect.height);
    }

    // Bottom navigation skin: the provided bar artwork is used directly.
    // bottom_bar_5 is the 5-slot module, bottom_bar_4 its spliced 4-slot
    // variant. The slots are transparent windows in the metalwork, so screen
    // fills, icons and labels are drawn into the windows while the frame
    // itself stays untouched art.
    private const float BottomBarSourceHeight = 232f;
    private const float BottomBarRailSourceHeight = 195f;
    private const float BottomBarRailDisplayHeight = 82f;
    private const float BottomBarWidth = 922f;
    private const float BottomBarX = 129f;   // (1180 - 922) / 2 — centered
    private const float BottomBarBottom = 758f;
    // Screen windows: the transparent core expanded to the baked inner
    // bevel, so the runtime fill covers the full recessed area.
    private static readonly Rect[] BottomBar5SlotRects =
    {
        new Rect(222f, 73f, 204f, 123f),
        new Rect(463f, 74f, 219f, 122f),
        new Rect(719f, 74f, 216f, 122f),
        new Rect(978f, 73f, 224f, 123f),
        new Rect(1245f, 74f, 227f, 122f)
    };
    private static readonly Rect BottomBar5DisplayRect =
        new Rect(1556f, 83f, 333f, 108f);
    private static readonly Rect[] BottomBar4SlotRects =
    {
        new Rect(222f, 73f, 204f, 123f),
        new Rect(463f, 74f, 219f, 122f),
        new Rect(719f, 74f, 216f, 122f),
        new Rect(978f, 73f, 224f, 123f)
    };
    private static readonly Rect BottomBar4DisplayRect =
        new Rect(1291f, 83f, 333f, 108f);
    private Texture2D bottomBarTexture4;
    private Texture2D bottomBarTexture5;
    private Texture2D bottomBarIconBeat;
    private Texture2D bottomBarIconRecord;
    private Texture2D bottomBarIconMix;
    private Texture2D bottomBarIconSfx;
    private Texture2D bottomBarIconRelease;
    private float nextBottomBarSkinRetryAt;

    private bool EnsureBottomBarSkin()
    {
        var ready = bottomBarTexture4 != null && bottomBarTexture5 != null &&
                    bottomBarIconRelease != null;
        if (ready) return true;
        if (Time.unscaledTime < nextBottomBarSkinRetryAt) return false;
        nextBottomBarSkinRetryAt = Time.unscaledTime + 2f;
        bottomBarTexture4 = LoadBundledTexture("UI/BottomBar/bottom_bar_4");
        bottomBarTexture5 = LoadBundledTexture("UI/BottomBar/bottom_bar_5");
        bottomBarIconBeat = LoadBundledTexture("UI/BottomBar/icon_beat");
        bottomBarIconRecord = LoadBundledTexture("UI/BottomBar/icon_record");
        bottomBarIconMix = LoadBundledTexture("UI/BottomBar/icon_mix");
        bottomBarIconSfx = LoadBundledTexture("UI/BottomBar/icon_sfx");
        bottomBarIconRelease = LoadBundledTexture("UI/BottomBar/icon_release");
        return bottomBarTexture4 != null && bottomBarTexture5 != null;
    }

    private Texture2D StudioProductionBarTexture()
    {
        return sfxSamplerUnlocked ? bottomBarTexture5 : bottomBarTexture4;
    }

    private Rect StudioProductionBarRect()
    {
        var height = BottomBarSourceHeight *
                     (BottomBarRailDisplayHeight / BottomBarRailSourceHeight);
        return new Rect(BottomBarX, BottomBarBottom - height,
            BottomBarWidth, height);
    }

    private Rect MapBottomBarSource(Rect source)
    {
        var bar = StudioProductionBarTexture();
        var barRect = StudioProductionBarRect();
        if (bar == null) return source;
        var scaleX = barRect.width / bar.width;
        var scaleY = barRect.height / bar.height;
        return new Rect(barRect.x + source.x * scaleX,
            barRect.y + source.y * scaleY, source.width * scaleX,
            source.height * scaleY);
    }

    // Button hit boxes are the artwork's transparent slot windows.
    private Rect[] StudioProductionSlotRects()
    {
        var sources = sfxSamplerUnlocked
            ? BottomBar5SlotRects : BottomBar4SlotRects;
        var rects = new Rect[sources.Length];
        for (var i = 0; i < sources.Length; i++)
            rects[i] = MapBottomBarSource(sources[i]);
        return rects;
    }

    private Rect StudioCareerDisplayRect()
    {
        var source = sfxSamplerUnlocked
            ? BottomBar5DisplayRect : BottomBar4DisplayRect;
        var display = MapBottomBarSource(source);
        return new Rect(display.x + 2f, display.y + 2f,
            display.width - 4f, display.height - 4f);
    }

    private Texture2D ProductionFlowIconTexture(int step)
    {
        switch (step)
        {
            case 0: return bottomBarIconBeat;
            case 1: return bottomBarIconRecord;
            case 2: return bottomBarIconMix;
            case 4: return bottomBarIconSfx;
            default: return bottomBarIconRelease;
        }
    }

    private void DrawStudioProductionFlow()
    {
        if (showingPrologue || stage != Stage.Brief || tutorialRunActive ||
            phoneOpen || storeOpen || notebookOpen || microphoneInspectOpen ||
            cityMapOpen || settingsOpen || dissBattleOpen ||
            feyaArrivalActive || feyaStudioVisitDialogueActive ||
            internetEpilogueActive ||
            internetStudioIntroActive)
            return;
        var steps = StudioProductionFlowSteps();
        var cnLabels = sfxSamplerUnlocked
            ? new[] { "制作 BEAT", "写词+录音", "混音", "插入音效", "发布" }
            : new[] { "制作 BEAT", "写词+录音", "混音", "发布" };
        var enLabels = sfxSamplerUnlocked
            ? new[] { "MAKE BEAT", "WRITE+REC", "MIX", "INSERT SFX", "RELEASE" }
            : new[] { "MAKE BEAT", "WRITE+REC", "MIX", "RELEASE" };
        var labels = UsesEnglishContent() ? enLabels : cnLabels;
        EnsureBottomBarSkin();
        var skinReady = bottomBarTexture5 != null;
        var slots = skinReady ? StudioProductionSlotRects() : null;
        var rack = StudioProductionRackRect();
        if (!skinReady) DrawBeatChassisPanel(rack, true);
        var firstSongGuide = ShouldShowFirstSongProductionGuide() &&
                             firstSongProductionGuideStep != 1;
        var guidedProductionIndex = firstSongProductionGuideStep == 0 ? 0 :
            firstSongProductionGuideStep == 2 ? 1 :
            firstSongProductionGuideStep == 3 ? 2 : labels.Length - 1;
        var progressLabelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };

        for (var i = 0; i < labels.Length; i++)
        {
            Rect screen;
            if (skinReady)
            {
                screen = slots[i];
            }
            else
            {
                var fallbackWidth = (rack.width - 20f -
                                     (labels.Length - 1) * 5f) / labels.Length;
                screen = new Rect(
                    rack.x + 10f + i * (fallbackWidth + 5f),
                    rack.y + 8f, fallbackWidth, 48f);
            }
            var hovered = screen.Contains(Event.current.mousePosition);
            var guided = firstSongGuide && i == guidedProductionIndex;
            var pressed = studioProductionFlowPressedStep == steps[i];
            var sink = pressed ? 2f : 0f;
            // Inner drawable area: the full measured window, 1 px inside the
            // baked bevel so the fill meets the frame with no bare strip.
            Rect fill = screen;
            if (skinReady)
                fill = new Rect(screen.x + 1f, screen.y + 1f,
                    screen.width - 2f, screen.height - 2f);
            if (skinReady)
            {
                // Lit screen fill inside the artwork's window. Hover only
                // brightens the screen; no outline frame is drawn.
                GUI.color = pressed
                    ? new Color(.11f, .10f, .17f, 1f)
                    : hovered
                        ? new Color(.085f, .078f, .125f, .97f)
                        : new Color(.043f, .038f, .066f, .96f);
                GUI.DrawTexture(fill, whiteTexture);
                GUI.color = Color.white;
            }
            else
            {
                // Recessed CRT window fallback when the bar artwork is
                // unavailable, matching the original cassette-era module.
                if (studioHomeRoomTexture != null)
                    DrawStudioHomeHotspotGlow(screen,
                        guided ? acid : i % 2 == 0 ? beatRose : beatIce,
                        hovered || guided, i * .61f);
                GUI.color = new Color(.006f, .009f, .018f, .97f);
                GUI.DrawTexture(screen, whiteTexture);
                GUI.color = new Color(.26f, .22f, .34f, .92f);
                GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(screen.x, screen.y, 1f, screen.height), whiteTexture);
                GUI.color = new Color(.008f, .006f, .014f, .96f);
                GUI.DrawTexture(new Rect(screen.x + 3f, screen.y + 3f,
                    screen.width - 6f, screen.height - 6f), whiteTexture);
            }

            // Icon and label form one group, vertically centered in the
            // window; the label never slides to the frame's bottom edge.
            var iconTex = ProductionFlowIconTexture(steps[i]);
            var iconHeight = skinReady ? 17f : 20f;
            var labelHeight = skinReady ? 13f : 16f;
            float iconY;
            float labelY;
            if (skinReady)
            {
                const float groupGap = 2f;
                var groupHeight = iconHeight + groupGap + labelHeight;
                var groupY = fill.y + (fill.height - groupHeight) * .5f
                    + sink;
                iconY = groupY;
                labelY = groupY + iconHeight + groupGap;
            }
            else
            {
                iconY = screen.y + 5f + sink;
                labelY = screen.y + 28f + sink;
            }
            if (iconTex != null)
            {
                var iconWidth = Mathf.Min(
                    iconHeight * iconTex.width / (float)iconTex.height,
                    screen.width - 12f);
                var iconRect = new Rect(screen.center.x - iconWidth * .5f,
                    iconY, iconWidth, iconHeight);
                GUI.color = hovered || guided || pressed
                    ? Color.white
                    : new Color(.60f, .57f, .70f, .92f);
                GUI.DrawTexture(iconRect, iconTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }
            else
            {
                var stateColor = guided ? acid : hovered
                    ? beatIce : new Color(.29f, .25f, .36f);
                GUI.color = new Color(stateColor.r, stateColor.g, stateColor.b,
                    hovered || guided ? 1f : .76f);
                DrawProductionFlowIcon(new Rect(screen.center.x - 10f,
                    iconY, 20f, 20f), steps[i], stateColor);
                GUI.color = Color.white;
            }

            // The state-lamp tint must not multiply the text colour. Without
            // this reset, inactive captions become almost black on the CRT.
            GUI.color = Color.white;
            var labelColor = guided ? acid : hovered
                ? new Color(.82f, .98f, 1f) : new Color(.66f, .61f, .75f);
            var labelRect = new Rect(screen.x + 3f, labelY,
                screen.width - 6f, labelHeight);
            var labelText = labels[i];
            var fittedLabelStyle = new GUIStyle(progressLabelStyle);
            var labelContent = new GUIContent(labelText);
            while (fittedLabelStyle.fontSize > 8 &&
                   fittedLabelStyle.CalcSize(labelContent).x > labelRect.width)
                fittedLabelStyle.fontSize--;
            DrawPinnedLabel(labelRect, labelText,
                fittedLabelStyle, labelColor);

            UseHandCursor(screen);
            var tooltip = UsesEnglishContent()
                ? $"OPEN {labels[i]}"
                : $"进入{labels[i]}页面";
            if (UiButton(screen, new GUIContent("", tooltip), GUIStyle.none))
            {
                OpenStudioProductionStep(steps[i]);
                GUI.color = Color.white;
                return;
            }
        }
        GUI.color = Color.white;
        DrawStudioCurrentTaskBar();
    }

    private static Rect StudioCareerTimeRect() =>
        new Rect(958f, 688f, 202f, 68f);

    private void DrawStudioCareerTime()
    {
        EnsureBottomBarSkin();
        Rect screen;
        float timeOffsetY, dayOffsetY, dayFontSize;
        if (bottomBarTexture5 != null)
        {
            // The provided bar artwork spans the whole bottom rail; the day
            // readout lives in its baked cyan display window. No drop shadow:
            // the artwork's silhouette is irregular, a rectangular shadow
            // would read as an extra box behind the rail.
            var barRect = StudioProductionBarRect();
            GUI.DrawTexture(barRect, StudioProductionBarTexture(),
                ScaleMode.StretchToFill, true);
            // Screens start off; the production flow lights them up. The
            // fill covers the measured window so no bare art shows inside.
            GUI.color = new Color(.043f, .038f, .066f, .96f);
            var slots = StudioProductionSlotRects();
            for (var i = 0; i < slots.Length; i++)
                GUI.DrawTexture(new Rect(slots[i].x + 1f,
                    slots[i].y + 1f, slots[i].width - 2f,
                    slots[i].height - 2f), whiteTexture);
            GUI.color = Color.white;
            screen = StudioCareerDisplayRect();
            timeOffsetY = 2f;
            dayOffsetY = 13f;
            dayFontSize = 16f;
        }
        else
        {
            var panel = StudioCareerTimeRect();
            DrawBeatChassisPanel(panel, true);

            screen = new Rect(panel.x + 10f, panel.y + 8f,
                panel.width - 20f, 48f);
            GUI.color = new Color(.006f, .009f, .018f, .97f);
            GUI.DrawTexture(screen, whiteTexture);
            GUI.color = new Color(.26f, .22f, .34f, .92f);
            GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(screen.x, screen.y, 1f, screen.height),
                whiteTexture);
            GUI.color = new Color(.008f, .006f, .014f, .96f);
            GUI.DrawTexture(new Rect(screen.x + 3f, screen.y + 3f,
                screen.width - 6f, screen.height - 6f), whiteTexture);
            GUI.color = Color.white;
            timeOffsetY = 3f;
            dayOffsetY = 16f;
            dayFontSize = 18f;
        }

        var captionStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 9,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var dayStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = (int)dayFontSize,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(new Rect(screen.x + 4f, screen.y + timeOffsetY,
                screen.width - 8f, 13f),
            SettingsText("时间", "TIME"), captionStyle,
            new Color(.58f, .63f, .73f));
        var day = economyGameClock.CurrentDayNumber;
        DrawPinnedLabel(new Rect(screen.x + 4f, screen.y + dayOffsetY,
                screen.width - 8f, 27f),
            SettingsText($"第 {day} 天", $"DAY {day}"), dayStyle, beatIce);
        GUI.Label(StudioCareerTimeRect(), new GUIContent("", SettingsText(
            "游戏时间从第 1 天开始，暂停和设置时不会流逝。",
            "Game time begins on Day 1 and stops while paused or in settings.")),
            GUIStyle.none);
    }

    private int[] StudioProductionFlowSteps()
    {
        return sfxSamplerUnlocked
            ? new[] { 0, 1, 2, 4, 3 }
            : new[] { 0, 1, 2, 3 };
    }

    private bool HandleStudioProductionFlowInput(Event input)
    {
        if (input == null) return false;

        var canInteract = !showingPrologue && stage == Stage.Brief &&
                          !tutorialRunActive && !phoneOpen && !storeOpen &&
                          !notebookOpen && !microphoneInspectOpen &&
                          !cityMapOpen && !settingsOpen && !dissBattleOpen &&
                          !feyaArrivalActive &&
                          !feyaStudioVisitDialogueActive &&
                          !internetEpilogueActive &&
                          !internetStudioIntroActive;
        if (!canInteract)
        {
            if (input.type == EventType.MouseUp && input.button == 0)
                studioProductionFlowPressedStep = -1;
            return false;
        }

        var steps = StudioProductionFlowSteps();
        EnsureBottomBarSkin();
        Rect[] rects;
        if (bottomBarTexture5 != null)
        {
            rects = StudioProductionSlotRects();
        }
        else
        {
            var rack = StudioProductionRackRect();
            var totalW = rack.width - 20f;
            var gap = 5f;
            var segmentWidth = (totalW - (steps.Length - 1) * gap) /
                               steps.Length;
            rects = new Rect[steps.Length];
            for (var i = 0; i < steps.Length; i++)
                rects[i] = new Rect(
                    rack.x + 10f + i * (segmentWidth + gap),
                    rack.y + 8f, segmentWidth, 48f);
        }
        var pointer = input.mousePosition;

        if (input.type == EventType.MouseDown && input.button == 0)
        {
            for (var index = 0; index < steps.Length; index++)
            {
                var rect = rects[index];
                if (!rect.Contains(pointer)) continue;

                // Lock the semantic step at MouseDown. The optional SFX item
                // can change the number of segments between MouseDown and
                // MouseUp; resolving the route again on release can otherwise
                // turn the first Beat button into the Lyrics button.
                studioProductionFlowPressedStep = steps[index];
                studioProductionFlowPressedRect = rect;
                input.Use();
                return true;
            }
        }

        if (studioProductionFlowPressedStep < 0) return false;

        if (input.type == EventType.MouseDrag)
        {
            input.Use();
            return true;
        }

        if (input.type == EventType.MouseUp && input.button == 0)
        {
            var step = studioProductionFlowPressedStep;
            var releasedInside = studioProductionFlowPressedRect
                .Contains(pointer);
            studioProductionFlowPressedStep = -1;
            input.Use();
            if (releasedInside)
                OpenStudioProductionStep(step);
            return true;
        }

        return false;
    }

    private void OpenStudioProductionStep(int step)
    {
        step = Mathf.Clamp(step, 0, 4);
        if (step == 4)
        {
            OpenSfxSamplerDesktop();
            return;
        }
        StopUiButtonSfxLayer();
        if (studioProductionFlowClickClip == null)
            studioProductionFlowClickClip = LoadBundledAudioClip(
                "Audio/UI/StudioProductionFlowClick");
        PlayReleaseSfx(studioProductionFlowClickClip, 1f, .82f);
        chapterOneFlowDirectEntry = true;
        if (step == 0)
        {
            EnterBeatWorkspace(true);
            return;
        }

        switch (step)
        {
            case 1:
                firstChapterLyricModeSelection = -1;
                if (stage == Stage.Brief)
                {
                    phoneOpen = false;
                    ResetLyricBuilderSession();
                }
                stage = Stage.Lyrics;
                status = CanSelectFirstChapterTaskMode()
                    ? SettingsText(
                        "写词 + 录音 · 请选择任务模式或自由模式",
                        "WRITE + RECORD · CHOOSE TASK MODE OR FREE MODE")
                    : SettingsText(
                        "当前没有已接任务 · 可选择自由模式，或先去手机接取任务",
                        "NO ACTIVE TASK · CHOOSE FREE MODE OR ACCEPT A TASK FROM THE PHONE");
                break;
            case 2:
                StartMix();
                break;
            case 3:
                StopTakePreview();
                isMixing = false;
                // A saved take may still be receiving its final local ASR
                // result. Release selection is not a reason to kill that
                // background job; its file id keeps the late result scoped to
                // the correct vocal and descendant mixes.
                PrepareReleaseTerminalFromLibrary();
                break;
        }
    }


    private void DrawProductionFlowIcon(Rect rect, int icon, Color color)
    {
        // Icons are drawn on the same pixel grid as the hardware UI, so they
        // stay crisp without introducing four extra texture assets.
        GUI.color = color;
        switch (icon)
        {
            case 0: // Beat: four sampler pads and a play marker.
                GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 2f, 7f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 2f, 7f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 11f, 7f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 11f, 7f, 6f), whiteTexture);
                GUI.color = new Color(.006f, .009f, .018f, .95f);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f, 3f, 2f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 13f, 3f, 2f), whiteTexture);
                break;
            case 1: // Writing + recording: lyric sheet beside a microphone.
                GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 2f, 9f, 16f), whiteTexture);
                GUI.color = new Color(.006f, .009f, .018f, .95f);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 6f, 5f, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 10f, 5f, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 14f, 4f, 1f), whiteTexture);
                GUI.color = color;
                GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 2f, 5f, 10f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 8f, 2f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 8f, 2f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 12f, 3f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 18f, 9f, 2f), whiteTexture);
                break;
            case 2: // Mix: three compact channel faders.
                for (var column = 0; column < 3; column++)
                {
                    var x = rect.x + 3f + column * 6f;
                    GUI.DrawTexture(new Rect(x, rect.y + 1f, 2f, 18f), whiteTexture);
                    var knobY = column == 0 ? rect.y + 5f :
                        column == 1 ? rect.y + 12f : rect.y + 8f;
                    GUI.DrawTexture(new Rect(x - 2f, knobY, 6f, 4f), whiteTexture);
                }
                break;
            case 4: // Insert SFX: a one-shot marker over a short timeline.
                GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 10f,
                    18f, 2f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 4f,
                    3f, 14f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 7f,
                    9f, 7f), whiteTexture);
                break;
            default: // Release: upload arrow leaving the finished master.
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 15f, 15f, 4f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 11f, 3f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 15f, rect.y + 11f, 3f, 6f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 2f, 3f, 12f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 5f, 9f, 3f), whiteTexture);
                GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 3f, 5f, 3f), whiteTexture);
                break;
        }
        GUI.color = Color.white;
    }

    private void DrawTutorialSpotlight()
    {
        if (!tutorialRunActive || stage == Stage.Brief) return;

        var target = new Rect();
        var heading = "";
        var instruction = "";
        Action action = null;

        switch (stage)
        {
            case Stage.Beat:
                if (!tutorialBeatEdited)
                {
                    target = tutorialBeatKickRect;
                    heading = SettingsText("STEP 1 // 放下一颗鼓点", "STEP 1 // PLACE A KICK");
                    instruction = SettingsText("点击这个暗格。亮起后，这个位置就会发声。",
                        "CLICK THE DARK PAD. A LIT PAD PLAYS ON THAT STEP.");
                    action = () =>
                    {
                        pattern[0, 1] = !pattern[0, 1];
                        tutorialBeatEdited = true;
                        padFlashUntil[0] = Time.unscaledTime + .28f;
                        RebuildBeat(1);
                        status = SettingsText("教程：已经加入一颗 KICK",
                            "TUTORIAL: KICK ADDED");
                    };
                }
                else if (!tutorialMelodyTabOpened)
                {
                    target = tutorialMelodyTabRect;
                    heading = SettingsText("STEP 2 // 找到旋律屏幕", "STEP 2 // FIND THE MELODY GRID");
                    instruction = SettingsText("右侧五层不是乐理考试：越高越明亮，越低越深沉。",
                        "NO THEORY TEST: HIGHER ROWS SOUND BRIGHTER, LOWER ROWS SOUND DEEPER.");
                    action = () =>
                    {
                        tutorialMelodyTabOpened = true;
                        status = SettingsText("教程：MELODY 屏幕已就绪",
                            "TUTORIAL: MELODY GRID READY");
                    };
                }
                else if (!tutorialMelodyAdded)
                {
                    target = tutorialMelodyGridRect;
                    heading = SettingsText("STEP 3 // 添加一个旋律音符", "STEP 3 // ADD A MELODY NOTE");
                    instruction = SettingsText("在 AIRY 到 DEEP 之间点击；游戏会自动限制在安全调式内。",
                        "CLICK BETWEEN AIRY AND DEEP. THE GAME KEEPS NOTES IN A SAFE SCALE.");
                    action = () =>
                    {
                        var grid = tutorialMelodyGridRect;
                        var point = Event.current.mousePosition;
                        var melodyStep = Mathf.Clamp(Mathf.FloorToInt(
                            (point.x - grid.x) / Mathf.Max(1f, grid.width) * 16f), 0, 15);
                        var melodyRow = Mathf.Clamp(Mathf.FloorToInt(
                            (point.y - grid.y) / Mathf.Max(1f, grid.height) * 5f), 0, 4);
                        var melodyPitch = 4 - melodyRow;
                        pattern[3, melodyStep] = true;
                        melodyPitches[melodyStep] = melodyPitch;
                        melodyLengths[melodyStep] = Mathf.Min(2, 16 - melodyStep);
                        tutorialMelodyAdded = true;
                        RebuildBeat(melodyStep);
                        status = SettingsText(
                            $"教程：旋律音符已加入第 {melodyStep + 1} 格 · 音高 {melodyPitch + 1}",
                            $"TUTORIAL: MELODY NOTE ADDED AT STEP {melodyStep + 1} · PITCH {melodyPitch + 1}");
                    };
                }
                else if (!tutorialBeatPreviewed)
                {
                    target = tutorialBeatPlayRect;
                    heading = SettingsText("STEP 4 // 听一遍", "STEP 4 // PLAY IT BACK");
                    instruction = SettingsText("点击 PLAY，听鼓点和旋律如何组合。",
                        "PRESS PLAY AND HEAR HOW THE DRUMS AND MELODY FIT TOGETHER.");
                    action = () =>
                    {
                        tutorialBeatPreviewed = true;
                        if (beatSource != null)
                        {
                            beatSource.Stop();
                            beatSource.time = 0f;
                            beatSource.Play();
                        }
                        status = SettingsText("教程：正在试听 Beat",
                            "TUTORIAL: PLAYING THE BEAT");
                    };
                }
                else
                {
                    target = tutorialBeatSaveRect;
                    heading = SettingsText("STEP 5 // 保存 Beat", "STEP 5 // SAVE THE BEAT");
                    instruction = SettingsText("点击保存。之后再写歌词和录音。",
                        "SAVE IT. LYRICS AND RECORDING COME NEXT.");
                    action = () =>
                    {
                        if (beatSource != null)
                        {
                            beatSource.Stop();
                            beatSource.time = 0f;
                        }
                        stage = Stage.Lyrics;
                        status = SettingsText("教程：Beat 已保存，下一步写几句歌词",
                            "TUTORIAL: BEAT SAVED · WRITE SOME LYRICS NEXT");
                    };
                }
                break;

            case Stage.Lyrics:
                if (UsesLyricPhraseBuilder())
                {
                    if (!LyricBuilderAllLinesConfirmed())
                    {
                        if (CurrentLineHasAllPhrases())
                        {
                            target = tutorialLyricsGenerateRect;
                            heading = SettingsText(
                                $"STEP 6 // 确认第 {lyricBuilderLineIndex + 1} 句",
                                $"STEP 6 // CONFIRM LINE {lyricBuilderLineIndex + 1}");
                            instruction = SettingsText(
                                "三块短语已经组成一句。确认后进入下一轮 Phrase Rush。",
                                "THE THREE PHRASES FORM A LINE. CONFIRM IT TO START THE NEXT PHRASE RUSH.");
                            action = ConfirmCurrentLyricLine;
                        }
                        else
                        {
                            target = tutorialLyricsTextRect;
                            heading = SettingsText(
                                $"STEP 6 // 组合第 {lyricBuilderLineIndex + 1} 句",
                                $"STEP 6 // BUILD LINE {lyricBuilderLineIndex + 1}");
                            instruction = SettingsText(
                                "短语会从上往下掉。点击抓住三块，系统会自动放进对应位置。漏掉不会失败。",
                                "PHRASES FALL FROM THE TOP. CATCH THREE; THEY DROP INTO THE RIGHT SLOTS AUTOMATICALLY. A MISS IS NOT FAILURE.");
                        }
                    }
                    else
                    {
                        target = tutorialLyricsContinueRect;
                        heading = SettingsText("STEP 7 // 带歌词录音", "STEP 7 // RECORD WITH LYRICS");
                        instruction = SettingsText(
                            "进入录音棚后，四句歌词会继续显示。也可以随时选择 Freestyle。",
                            "THE FOUR LINES STAY ON SCREEN IN THE BOOTH. FREESTYLE REMAINS AVAILABLE AS A SEPARATE PATH.");
                        action = EnterGuidedRecordingFromLyricBuilder;
                    }
                    break;
                }
                if (lyricsAiGenerating)
                {
                    target = tutorialLyricsTextRect;
                    heading = SettingsText("厂牌写手 // 正在写新歌词", "LABEL WRITER // WORKING");
                    instruction = SettingsText("根据任务主题和关键词生成中，请稍等。",
                        "GENERATING A DRAFT FROM THE BRIEF AND REQUIRED KEYWORD.");
                }
                else if (!tutorialLyricsGenerated)
                {
                    target = tutorialLyricsGenerateRect;
                    heading = SettingsText("STEP 6 // 准备歌词", "STEP 6 // PREPARE THE LYRICS");
                    instruction = SettingsText("点击后，厂牌写手会根据这次任务写一版新歌词。",
                        "GENERATE A FOUR-LINE DRAFT FROM THIS JOB, OR EDIT IT AFTERWARD.");
                    action = RequestNewLyrics;
                }
                else
                {
                    target = tutorialLyricsContinueRect;
                    heading = SettingsText("STEP 7 // 带上歌词本", "STEP 7 // KEEP THIS DRAFT");
                    instruction = SettingsText("进入录音棚后，歌词仍会留在屏幕上。",
                        "THE LYRICS STAY ON SCREEN WHEN YOU ENTER THE BOOTH.");
                    action = () => EnterRecordingStudio(true);
                }
                break;

            case Stage.Record:
                if (isArmingRecording)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("COUNT-IN // 再按一次取消", "COUNT-IN // PRESS AGAIN TO CANCEL");
                    instruction = SettingsText("三拍后开始录音；如果还没准备好，再按一次按钮。",
                        "RECORDING STARTS AFTER THREE COUNTS. PRESS THE BUTTON AGAIN TO CANCEL.");
                    action = CancelRecordingCountIn;
                }
                else if (isRecording)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("REC // 唱完按 STOP", "REC // PRESS STOP WHEN DONE");
                    instruction = SettingsText("最多录 60 秒；点击 STOP 后可以试听或保存，再按 RECORD 可重录。",
                        "RECORD UP TO 60 SECONDS; PRESS STOP TO PREVIEW OR SAVE. PRESS RECORD AGAIN FOR A NEW TAKE.");
                    action = StopRecording;
                }
                else if (vocalClip == null)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("STEP 8 // 开始录音", "STEP 8 // START RECORDING");
                    instruction = SettingsText("点击后先听四拍倒数，再从第一句开始。",
                        "PRESS RECORD, WAIT FOR FOUR COUNTS, THEN START FROM LINE ONE.");
                    action = StartRecording;
                }
                else if (!tutorialTakePreviewed)
                {
                    target = tutorialTakePreviewRect;
                    heading = SettingsText("STEP 9 // 配 Beat 试听", "STEP 9 // PREVIEW THE TAKE");
                    instruction = SettingsText("先听一遍。不满意时，再按 RECORD 重新录制。",
                        "HEAR YOUR VOICE WITH THE BEAT. PRESS RECORD AGAIN IF YOU WANT A NEW TAKE.");
                    action = () =>
                    {
                        PlayTakeTogether();
                        tutorialTakePreviewed = true;
                    };
                }
                else
                {
                    target = tutorialTakeUseRect;
                    heading = SettingsText("STEP 10 // 保存这个 Take", "STEP 10 // SAVE THIS TAKE");
                    instruction = SettingsText("点击保存后，再为人声文件命名。",
                        "SAVE THE TAKE, THEN NAME THE VOCAL FILE.");
                    action = SaveCurrentVocalTake;
                }
                break;

            case Stage.Mix:
                if (isMixing)
                {
                    target = new Rect(82f, 150f, 1016f, 360f);
                    heading = SettingsText("MIX ROOM // 混音师处理中", "MIX ROOM // PROCESSING");
                    instruction = SettingsText("这里不需要操作，等待进度完成。",
                        "NO INPUT NEEDED. WAIT FOR THE ENGINEER TO FINISH.");
                }
                else
                {
                    target = tutorialMixSubmitRect;
                    heading = SettingsText("STEP 11 // 提交厂牌", "STEP 11 // SUBMIT TO THE LABEL");
                    instruction = SettingsText("混音完成。提交后会得到评分和网友评论。",
                        "SUBMIT THE MIX TO RECEIVE A GRADE, PLAYS, MONEY, AND COMMENTS.");
                    action = () =>
                    {
                        if (!GenerateRelease()) return;
                        stage = Stage.Release;
                        status = Loc("mix.status.released");
                        BeginReleaseCommentsFromCaller();
                    };
                }
                break;

            case Stage.Release:
                if (firstReleaseKitEventActive || ReleaseDesktopIntroActive())
                {
                    // The reveal and story event own their controls. Do not
                    // expose the result's comments action over the animation.
                    target = Rect.zero;
                    break;
                }
                if (!releaseResultAcknowledged)
                {
                    target = TutorialContentRect(
                        ReleaseDesktopContentRect(ReleaseDesktopRect(927f, 752f, 330f, 48f)));
                    heading = SettingsText("发行结算已生成", "RELEASE RESULT READY");
                    instruction = SettingsText(
                        "看完等级、演唱评分和收益后，点击这里进入评论区。",
                        "REVIEW THE GRADE, PERFORMANCE, AND REWARDS, THEN OPEN THE RELEASE THREAD.");
                    action = OpenReleaseDesktopThread;
                    break;
                }
                if (!ReleaseSequenceComplete())
                {
                    target = TutorialContentRect(ReleaseDesktopScreenRect());
                    heading = SettingsText("发行中 // 正在结算", "RELEASING // CALCULATING RESULTS");
                    instruction = SettingsText("等级、收益和评价会依次揭晓。按空格可以跳过动画。",
                        "GRADE, REWARDS, AND REACTIONS WILL APPEAR IN ORDER. PRESS SPACE TO SKIP.");
                    break;
                }
                if (aiGenerating || releaseVisibleCommentCount < liveComments.Count ||
                    !tutorialReleaseCommentsAcknowledged)
                {
                    target = TutorialContentRect(
                        ReleaseDesktopContentRect(ReleaseDesktopRect(405f, 254f, 890f, 500f)));
                    heading = aiGenerating || releaseVisibleCommentCount < liveComments.Count
                        ? SettingsText("STEP 12 // 评论正在出现", "STEP 12 // COMMENTS ARE ARRIVING")
                        : SettingsText("STEP 12 // 看看评论区", "STEP 12 // READ THE COMMENTS");
                    instruction = aiGenerating || releaseVisibleCommentCount < liveComments.Count
                        ? SettingsText("先看看老板和听众怎么说。等回复加载完成后再点击这里。",
                            "READ THE BOSS AND AUDIENCE REACTIONS. WAIT FOR THE REPLIES TO FINISH LOADING.")
                        : SettingsText("滚动可以查看更多回复。看完后点击评论区继续。",
                            "SCROLL FOR MORE REPLIES. CLICK THE COMMENT AREA WHEN YOU ARE DONE READING.");
                    if (!aiGenerating && releaseVisibleCommentCount >= liveComments.Count &&
                        liveComments.Count > 0)
                        action = () => tutorialReleaseCommentsAcknowledged = true;
                }
                else
                {
                    target = tutorialReleaseFinishRect;
                    heading = SettingsText("教程完成 // 继续生涯", "TUTORIAL COMPLETE // START YOUR CAREER");
                    instruction = SettingsText("评论已经看过了。点击后开放完整游戏功能。",
                        "YOU HAVE SEEN THE REACTION. CONTINUE TO UNLOCK THE FULL CAREER.");
                    action = () => ContinueAfterReleaseResult(false);
                }
                break;
        }

        if (target.width < 2f || target.height < 2f) return;
        target = new Rect(target.x - 6f, target.y - 6f,
            target.width + 12f, target.height + 12f);

        // Once RECORD is pressed the waveform, meters and deck must keep moving.
        // A heavy tutorial mask here made the otherwise responsive count-in look
        // like a frozen/black frame, especially on the first take.
        var keepRecordingDeckVisible =
            stage == Stage.Record && (isArmingRecording || isRecording);
        if (!keepRecordingDeckVisible)
        {
            DrawTutorialDimRect(new Rect(0f, 0f, 1180f, Mathf.Max(0f, target.y)));
            DrawTutorialDimRect(new Rect(0f, target.yMax, 1180f,
                Mathf.Max(0f, 760f - target.yMax)));
            DrawTutorialDimRect(new Rect(0f, target.y,
                Mathf.Max(0f, target.x), target.height));
            DrawTutorialDimRect(new Rect(target.xMax, target.y,
                Mathf.Max(0f, 1180f - target.xMax), target.height));
        }

        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 5.5f) * .20f;
        GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
        GUI.DrawTexture(new Rect(target.x, target.y, target.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(target.x, target.yMax - 3f, target.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(target.x, target.y, 3f, target.height), whiteTexture);
        GUI.DrawTexture(new Rect(target.xMax - 3f, target.y, 3f, target.height), whiteTexture);
        GUI.color = Color.white;

        var bubbleWidth = 430f;
        var bubbleHeight = 82f;
        var bubbleX = Mathf.Clamp(target.center.x - bubbleWidth * .5f, 36f, 1180f - bubbleWidth - 36f);
        var bubbleY = target.yMax + 16f;
        if (bubbleY + bubbleHeight > 690f)
            bubbleY = target.y - bubbleHeight - 16f;
        var bubble = new Rect(bubbleX, bubbleY, bubbleWidth, bubbleHeight);
        DrawPhoneInsetPanel(bubble, new Color(.045f, .030f, .060f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(bubble.x + 14f, bubble.y + 16f, 7f, 7f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(bubble.x + 30f, bubble.y + 8f, bubble.width - 44f, 28f),
            heading, phoneContactNameStyle);
        GUI.Label(new Rect(bubble.x + 22f, bubble.y + 36f, bubble.width - 40f, 36f),
            instruction, smallStyle);

        if (action != null)
        {
            UseHandCursor(target);
            var previousEnabled = GUI.enabled;
            GUI.enabled = true;
            if (UiButton(target, GUIContent.none, GUIStyle.none))
                action();
            GUI.enabled = previousEnabled;
        }

        var tutorialMaySkip = !isArmingRecording && !isRecording &&
                              (stage != Stage.Release ||
                               tutorialReleaseCommentsAcknowledged);
        if (tutorialMaySkip)
        {
            var skip = new Rect(968f, 704f, 184f, 34f);
            DrawSettingsChoice(skip,
                SettingsText("跳过教程", "SKIP TUTORIAL"), false, false);
            UseHandCursor(skip);
            var previousEnabled = GUI.enabled;
            GUI.enabled = true;
            if (UiButton(skip, GUIContent.none, GUIStyle.none))
                CompleteTutorialEarly();
            GUI.enabled = previousEnabled;
        }
    }

    private void CompleteTutorialEarly()
    {
        firstSongTutorialComplete = true;
        tutorialRunActive = false;
        DemoPreferences.MarkTutorialComplete();
        status = SettingsText("已跳过新手教程 · 所有操作已解锁",
            "TUTORIAL SKIPPED // ALL CONTROLS UNLOCKED");
    }

    private void DrawTutorialDimRect(Rect rect)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        GUI.color = new Color(.002f, .001f, .006f, .82f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
    }

























































































































    private void InitStyles()
    {
        // GUIStyle fields are not Unity objects, so a script hot reload can
        // clear a newly added style while keeping the generated texture alive.
        // Rebuild the style set in that case instead of silently falling back
        // to the tiny default label style.
        if (whiteTexture != null && recordCountdownStyle != null &&
            releaseCommentStyle != null && beatTrackTitleStyle != null &&
            beatSectionTitleStyle != null && beatHardwareLabelStyle != null &&
            beatHardwareSmallLabelStyle != null &&
            releaseStatIconStyle != null && phoneStatusStyle != null &&
            phoneNavStyle != null && phoneNavStyle.padding.top == 0 &&
            phoneNavStyle.padding.bottom == 0 &&
            phoneButtonLabelStyle != null &&
            phoneButtonLabelStyle.padding.top == 0 &&
            phoneButtonLabelStyle.padding.bottom == 0) return;
        whiteTexture = new Texture2D(1, 1);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();
        noiseTexture = new Texture2D(96, 96, TextureFormat.RGBA32, false);
        noiseTexture.wrapMode = TextureWrapMode.Repeat;
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(708);
        for (var y = 0; y < noiseTexture.height; y++)
        for (var x = 0; x < noiseTexture.width; x++)
        {
            var alpha = UnityEngine.Random.value > .91f ? UnityEngine.Random.Range(.10f, .28f) : 0f;
            noiseTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }
        noiseTexture.Apply();
        UnityEngine.Random.state = randomState;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 36,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
            wordWrap = true,
            richText = true
        };
        subtitleStyle = new GUIStyle(titleStyle)
        {
            fontSize = 20,
            normal = { textColor = new Color(0.80f, 1f, 0.16f) }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            normal = { textColor = new Color(0.92f, 0.92f, 0.94f) },
            wordWrap = true,
            padding = new RectOffset(8, 8, 8, 8)
        };
        smallStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            normal = { textColor = new Color(0.65f, 0.63f, 0.72f) },
            alignment = TextAnchor.MiddleLeft
        };
        phoneHeaderStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 18,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.92f, .91f, .95f) }
        };
        phoneContactNameStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 16,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.92f, .91f, .95f) }
        };
        phoneNavStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        phoneStatusStyle = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        phoneButtonLabelStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = Color.white }
        };
        beatHeaderStyle = new GUIStyle(titleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.94f, .93f, .97f) }
        };
        beatButtonLabelStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        beatSaveButtonStyle = new GUIStyle(beatButtonLabelStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        // Used only for the temporary tutorial override. Normal Beat controls
        // use captions baked directly into BeatHardwarePlateBaked.png.
        beatHardwareLabelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.88f, .82f, .76f) }
        };
        beatHardwareSmallLabelStyle = new GUIStyle(beatHardwareLabelStyle)
        {
            fontSize = 11
        };
        beatTrackTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        beatSectionTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        releaseHeaderStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(.55f, .96f, .98f) }
        };
        releaseLabelStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        releaseStatIconStyle = new GUIStyle(releaseLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        releaseSmallStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.66f, .68f, .77f) }
        };
        releaseCommentStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(.88f, .91f, .94f) }
        };
        releaseBadgeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 35,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        releaseButtonStyle = new GUIStyle(beatButtonLabelStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        lyricEditorStyle = new GUIStyle(GUI.skin.textArea)
        {
            fontSize = 18,
            fontStyle = FontStyle.Normal,
            wordWrap = false,
            richText = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 14, 4, 4),
            normal =
            {
                textColor = new Color(.94f, .90f, .82f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            hover =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            focused =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            active =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            }
        };
        lyricLineNumberStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(.42f, .48f, .58f) }
        };
        lyricBriefStyle = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            normal = { textColor = new Color(.82f, .79f, .75f) }
        };
        recordCountdownStyle = new GUIStyle(titleStyle)
        {
            fontSize = 72,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = Color.white }
        };
        liveTranscriptStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 18,
            richText = true,
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(.68f, .66f, .74f) },
            alignment = TextAnchor.MiddleLeft
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(.17f, .10f, .27f, 1f))
            },
            hover =
            {
                textColor = Color.black,
                background = MakeTexture(acid)
            },
            active =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(1f, .16f, .28f))
            },
            margin = new RectOffset(8, 8, 6, 6),
            padding = new RectOffset(20, 20, 12, 12),
            border = new RectOffset(1, 1, 1, 1)
        };
        cardStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(26, 26, 24, 24),
            margin = new RectOffset(4, 4, 4, 4),
            normal = { background = MakeTexture(new Color(0.055f, 0.045f, 0.075f, 0.97f)) },
            border = new RectOffset(2, 2, 2, 2)
        };
        sceneCardStyle = new GUIStyle(cardStyle)
        {
            normal = { background = MakeTexture(new Color(0.045f, 0.03f, 0.075f, 0.78f)) }
        };
        tagStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.black },
            clipping = TextClipping.Clip
        };
        tooltipStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Normal,
            normal =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(.055f, .035f, .085f, .98f))
            },
            padding = new RectOffset(16, 16, 12, 12),
            wordWrap = true
        };
        // The tooltip can overlap the pointer near a screen edge. Keep every
        // GUI state identical so its text never fades when that happens.
        tooltipStyle.hover.textColor = Color.white;
        tooltipStyle.hover.background = tooltipStyle.normal.background;
        tooltipStyle.active.textColor = Color.white;
        tooltipStyle.active.background = tooltipStyle.normal.background;
        tooltipStyle.focused.textColor = Color.white;
        tooltipStyle.focused.background = tooltipStyle.normal.background;
        tooltipStyle.onHover.textColor = Color.white;
        tooltipStyle.onHover.background = tooltipStyle.normal.background;
        tooltipStyle.onActive.textColor = Color.white;
        tooltipStyle.onActive.background = tooltipStyle.normal.background;
        tooltipStyle.onFocused.textColor = Color.white;
        tooltipStyle.onFocused.background = tooltipStyle.normal.background;
    }

    private void DrawTooltip()
    {
        // The DISS arena is a full-screen overlay, but the studio UI is still
        // drawn underneath it in the same IMGUI pass. Suppress tooltips here so
        // a hovered control from that hidden page cannot cover the fighter
        // names and health bars at the top of the arena.
        if (dissBattleOpen) return;

        // Standalone IMGUI can retain GUI.tooltip after the pointer leaves its
        // source control (the Editor Game view clears it for us). OnGUI seeds
        // the pass with a reset marker; a genuinely hovered control must replace
        // it before a tooltip can be drawn here.
        var contactsPage = phoneOpen &&
                           (phoneAppPage == 1 || phoneAppPage == 2);
        var tooltip = contactsPage
            ? frameTooltip
            : GUI.tooltip;
        if (string.IsNullOrEmpty(tooltip) || tooltip == TooltipResetMarker)
            return;
        const float width = 330f;
        var height = tooltipStyle.CalcHeight(new GUIContent(tooltip), width);
        var mouse = Event.current.mousePosition;
        var x = Mathf.Clamp(mouse.x + 18f, 18f, 1180f - width - 18f);
        var y = Mathf.Clamp(mouse.y + 18f, 18f, 760f - height - 18f);

        GUI.color = acid;
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, height + 6f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y, width, height), tooltip, tooltipStyle);
    }

    private static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
