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
    private static Rect BeatKitSoundControlRect()
        => BeatPlateRect(976f, 766f, 195f, 145f);

    private static Rect BeatMelodySoundControlRect()
        => BeatPlateRect(1173f, 766f, 195f, 145f);

    private static Rect BeatSampleSoundButtonRect()
        // The top hardware rail is intentionally empty here. Keeping the
        // sampler launcher outside the Melody module prevents it from covering
        // the Melody / Chord Mode tabs at every aspect ratio.
        => BeatPlateRect(1140f, 42f, 194f, 38f);

    private bool CanUseSampleSoundMachine()
    {
        return sampleSoundMachineUnlocked && completedTasks != null &&
               completedTasks.Length > 0 && completedTasks[0];
    }

    private void DrawBeat()
    {
        HandleBeatPadGuiInput();
        var arrangementLocked = BackboardBeatArrangementLocked;
        if (melodyDragStart < 0) SyncMelodyAttributeScores();
        var plate = BeatPlateLocalRect();
        if (beatHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(plate, beatHardwarePlateTexture,
                BeatPlateTextureUvRect(), true);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        DrawBeatBossHeader();

        tutorialMelodyTabRect = TutorialContentRect(
            BeatPlateRect(1026f, 294f, 632f, 456f));
        var controlsWereEnabled = GUI.enabled;
        GUI.enabled = controlsWereEnabled && !arrangementLocked;
        DrawBeatDrumRack(BeatPlateRect(14f, 294f, 999f, 456f));
        DrawBeatDrumCutIn();
        DrawMelodyModule(BeatPlateRect(1026f, 294f, 632f, 456f));
        DrawBeatMelodyCutIn();
        DrawBeatPerformanceKeyHints();
        GUI.enabled = controlsWereEnabled;
        if (!arrangementLocked)
        {
            // The V4 layout removed the old sampler button while the recorder
            // itself remained intact. Keep its launcher on the top hardware
            // rail so recording stays discoverable without covering mode tabs.
            var sampleButton = BeatSampleSoundButtonRect();
            var samplerAvailable = CanUseSampleSoundMachine();
            var samplerWasEnabled = GUI.enabled;
            GUI.enabled = samplerWasEnabled && samplerAvailable;
            var samplerPressed = DrawCustomSamplerLauncher(sampleButton);
            GUI.enabled = samplerWasEnabled;
            if (samplerPressed)
                OpenCustomMelodyRecorder();
            if (!samplerAvailable)
            {
                GUI.color = new Color(.005f, .007f, .012f, .72f);
                GUI.DrawTexture(sampleButton, whiteTexture);
                var lockedStyle = new GUIStyle(phoneNavStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 9,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                GUI.color = new Color(.46f, .44f, .52f);
                GUI.Label(sampleButton,
                    SettingsText("采样声音 // 未启用", "SAMPLE SOUND // OFFLINE"),
                    lockedStyle);
                GUI.Label(sampleButton, new GUIContent("",
                    SettingsText("完成 STILL ALIVE 并找到旧采样机后才能使用。",
                        "FINISH STILL ALIVE AND FIND THE OLD SAMPLER BEFORE USING IT.")),
                    GUIStyle.none);
                GUI.color = Color.white;
            }
        }

        GUI.enabled = controlsWereEnabled && !arrangementLocked;
        DrawBeatPadButton();
        GUI.enabled = controlsWereEnabled;

        var playRect = BeatPlateRect(386f, 780f, 158f, 116f);
        if (tutorialRunActive)
            tutorialBeatPlayRect = TutorialContentRect(playRect);
        if (DrawPlateTransportControl(playRect, beatSource.isPlaying, beatIce))
        {
            status = ResumeOrStartBeatPlayback()
                ? Loc("beat.status.play")
                : SettingsText("Beat 音频加载失败 · 请重新选择鼓组",
                    "BEAT AUDIO FAILED TO LOAD · SELECT THE KIT AGAIN");
        }
        DrawBeatLocalizedHardwareCaption(
            BeatPlateRect(438f, 816f, 92f, 38f),
            Loc("beat.control.play"), beatIce, 13);
        if (tutorialRunActive)
        {
            GUI.Label(BeatPlateRect(670f, 805f, 540f, 90f),
                tutorialMelodyAdded
                    ? "PLAY THE LOOP, THEN SAVE YOUR FIRST BEAT."
                    : "FOLLOW THE HIGHLIGHT. THE REST UNLOCKS AFTER TUTORIAL.",
                smallStyle);
            return;
        }
        var pauseRect = BeatPlateRect(554f, 780f, 158f, 116f);
        if (DrawPlateTransportControl(pauseRect, !beatSource.isPlaying, beatLavender))
        {
            beatSource.Pause();
            status = Loc("beat.status.pause");
        }
        DrawBeatLocalizedHardwareCaption(
            BeatPlateRect(606f, 816f, 95f, 38f),
            Loc("beat.control.pause"), beatLavender, 13);

        GUI.enabled = controlsWereEnabled && !arrangementLocked;
        DrawMelodyPadRecordControl();
        GUI.enabled = controlsWereEnabled;
        var kitTooltip = BackboardBeatOwned
            ? SettingsText(
                $"KIT // 当前：{ActiveDrumKitName()}\n点击轮换 BOOM BAP / OLD SCHOOL / BACKBOARD BEAT。\nBACKBOARD BEAT 是固定伴奏，不能编辑鼓点或 Melody。",
                $"KIT // CURRENT: {ActiveDrumKitName()}\nCycle BOOM BAP / OLD SCHOOL / BACKBOARD BEAT.\nBACKBOARD BEAT IS A FIXED INSTRUMENTAL.")
            : oldSchoolDrumKitUnlocked
            ? SettingsText(
                $"KIT // 鼓组音色\n当前：{ActiveDrumKitName()}\n点击切换 BOOM BAP KIT / OLD SCHOOL KIT。Pattern 不会改变。",
                $"KIT // DRUM SOUND\nCURRENT: {ActiveDrumKitName()}\nClick to switch BOOM BAP KIT / OLD SCHOOL KIT. The pattern stays unchanged.")
            : SettingsText(
                "KIT // 鼓组音色\n当前：BOOM BAP 鼓组",
                "KIT // DRUM SOUND\nCURRENT: BOOM BAP KIT");
        if (DrawPlateKnobControl(BeatKitSoundControlRect(),
                arrangementLocked || oldSchoolDrumKitEquipped ? beatRose : beatIce, kitTooltip))
        {
            AcknowledgeBeatSoundGuide();
            CycleDrumKit();
        }
        DrawBeatLocalizedHardwareCaption(
            BeatPlateRect(1039f, 774f, 78f, 27f),
            Loc("beat.control.kit"), Color.white, 12);
        var timbre = ActiveMelodyTimbreAttributes();
        var melodyTooltip = SettingsText(
            $"MELODY // 旋律音色\n当前：{melodyInstrumentNames[melodyInstrument]} · " +
            $"{MelodyTimbreGradeLabel(timbre.grade)}\n" +
            "点击只更换演奏旋律的乐器，不会改变你已经放好的音符。",
            $"MELODY // Instrument sound\nCurrent: {MelodyInstrumentPanelName()} · " +
            $"{MelodyTimbreGradeLabel(timbre.grade)}\n" +
            "Click to change the instrument playing your melody. Your placed notes stay where they are.");
        GUI.enabled = controlsWereEnabled && !arrangementLocked;
        if (DrawPlateKnobControl(BeatMelodySoundControlRect(),
                beatIce, melodyTooltip))
        {
            AcknowledgeBeatSoundGuide();
            CycleMelodyInstrument();
            if (chordModeOpen && IsChordModeUnlocked())
            {
                status = SettingsText(
                    $"和弦模式 · {melodyInstrumentNames[melodyInstrument]} · 点击播放试听",
                    $"CHORD MODE · {MelodyInstrumentPanelName()} · PRESS PREVIEW");
            }
            else
            {
                status = $"MELODY · {MelodyInstrumentPanelName()} · SOLO PREVIEW";
            }
        }
        DrawBeatLocalizedHardwareCaption(
            BeatPlateRect(1210f, 774f, 118f, 27f),
            Loc("beat.control.melody"), Color.white, 12);
        GUI.enabled = controlsWereEnabled;

        if (arrangementLocked)
            DrawBackboardArrangementLock();
    }

    private void DrawBackboardArrangementLock()
    {
        var drum = BeatPlateRect(14f, 294f, 999f, 456f);
        var melody = BeatPlateRect(1026f, 294f, 632f, 456f);
        DrawBackboardArrangementLockPanel(drum, "DRUMS // LOCKED");
        DrawBackboardArrangementLockPanel(melody, "MELODY // LOCKED");
    }

    private void DrawBackboardArrangementLockPanel(Rect rect, string title)
    {
        GUI.color = new Color(.005f, .007f, .014f, .82f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .92f);
        DrawOutline(new Rect(rect.x + 5f, rect.y + 5f,
            rect.width - 10f, rect.height - 10f), 2f);
        var titleStyle = new GUIStyle(beatButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            fontStyle = FontStyle.Bold
        };
        var copyStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            wordWrap = true
        };
        GUI.Label(new Rect(rect.x + 20f, rect.center.y - 42f,
            rect.width - 40f, 28f), title, titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 28f, rect.center.y - 10f,
                rect.width - 56f, 54f),
            SettingsText(
                "BACKBOARD BEAT 是完整伴奏\n从 KIT 切回其他鼓组后恢复编排",
                "BACKBOARD BEAT IS A COMPLETE INSTRUMENTAL\nSWITCH KIT TO RESTORE EDITING"),
            copyStyle);
        GUI.color = Color.white;
    }

    private void DrawBeatSelectorReadouts()
    {
        DrawBeatSelectorReadout(934f, ActiveDrumKitName());
        DrawBeatSelectorReadout(1092f, MelodyInstrumentPanelName());
    }

    private void DrawBeatPerformanceKeyHints()
    {
        var drumHint = BeatPlateRect(434f, 752f, 350f, 25f);
        var melodyHint = BeatPlateRect(804f, 752f, 374f, 25f);
        var hintStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };

        // A one-pixel shadow keeps the persistent shortcuts legible on the
        // open black rail without turning the hint into another UI panel.
        DrawPinnedLabel(new Rect(drumHint.x + 1f, drumHint.y + 1f,
                drumHint.width, drumHint.height),
            Loc("beat.hint.drum_keys"), hintStyle,
            new Color(0f, 0f, 0f, .92f));
        DrawPinnedLabel(drumHint, Loc("beat.hint.drum_keys"), hintStyle,
            new Color(beatRose.r, beatRose.g, beatRose.b, .94f));
        DrawPinnedLabel(new Rect(melodyHint.x + 1f, melodyHint.y + 1f,
                melodyHint.width, melodyHint.height),
            Loc("beat.hint.melody_keys"), hintStyle,
            new Color(0f, 0f, 0f, .92f));
        DrawPinnedLabel(melodyHint, Loc("beat.hint.melody_keys"), hintStyle,
            new Color(beatIce.r, beatIce.g, beatIce.b, .94f));
        GUI.color = Color.white;
    }

    private static Rect BeatMelodyRecordButtonRect()
        => BeatPlateRect(716f, 780f, 246f, 116f);

    private void DrawMelodyPadRecordControl()
    {
        var rect = BeatMelodyRecordButtonRect();
        var tooltip = SettingsText(
            melodyPadMode
                ? "停止录制，并把数字键演奏写入 16 格旋律面板。"
                : "录制旋律：1 是最低音，5 是最高音。录制时鼓点会同步播放。",
            melodyPadMode
                ? "Stop recording and write the number-key performance to the 16-step melody panel."
                : "Record melody: 1 is the lowest note and 5 is the highest. The drum loop plays while recording.");
        if (DrawPlateTransportControl(rect, melodyPadMode,
                melodyPadMode ? beatRose : beatIce, tooltip))
        {
            GUIUtility.keyboardControl = 0;
            if (melodyPadMode) StopMelodyPadRecording();
            else StartMelodyPadRecording();
        }

        DrawBeatLocalizedHardwareCaption(
            BeatPlateRect(774f, 807f, 170f, 54f),
            Loc(melodyPadMode
                ? "beat.control.stop_melody"
                : "beat.control.record_melody"),
            beatRose, 12);

        if (melodyPadMode)
        {
            var pulse = .55f + Mathf.Sin(Time.unscaledTime * 8f) * .25f;
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .12f,
                rect.y + rect.height * .10f, rect.width * .76f, 2f),
                whiteTexture);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .12f,
                rect.yMax - rect.height * .10f, rect.width * .76f, 2f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawDisabledPlateKnobControl(Rect rect, string tooltip)
    {
        GUI.color = new Color(.004f, .006f, .012f, .34f);
        GUI.DrawTexture(rect, whiteTexture);

        var disabledStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(rect.x + 22f, rect.yMax - 21f,
                rect.width - 44f, 16f), SettingsText("手敲", "MANUAL"),
            disabledStyle, new Color(.43f, .45f, .52f));
        GUI.Label(rect, new GUIContent("", tooltip), GUIStyle.none);
        GUI.color = Color.white;
    }

    private void DrawBeatSelectorReadout(float sourceX, string value)
    {
        var readout = BeatPlateRect(sourceX, 899f, 134f, 18f);
        value = $"● {value}";

        // Small illuminated stencils keep each selector state visible
        // without adding another box on top of the painted hardware panel.
        GUI.color = new Color(0f, 0f, 0f, .86f);
        GUI.Label(new Rect(readout.x + 1f, readout.y + 1f,
            readout.width, readout.height), value, beatHardwareSmallLabelStyle);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .96f);
        GUI.Label(readout, value, beatHardwareSmallLabelStyle);
        GUI.color = Color.white;
    }

    private string KitPanelName()
    {
        return ActiveDrumKitName();
    }

    private void DrawMelodyVolumeControl()
    {
        DrawBakedVolumeInputControl(
            BeatPlateRect(1386f, 252f, 190f, 55f),
            BeatPlateRect(1400f, 270f, 72f, 29f),
            BeatPlateRect(1483f, 264f, 40f, 36f),
            BeatPlateRect(1528f, 264f, 40f, 36f),
            3);
    }

    private void DrawMelodyDnaPanel(Rect rect)
    {
        GUI.color = new Color(0f, 0f, 0f, .70f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.014f, .019f, .034f, .97f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .82f);
        DrawOutline(rect, 1f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, 2f), whiteTexture);

        var headerStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var directionStyle = new GUIStyle(headerStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 8,
            clipping = TextClipping.Clip
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(rect.x + 11f, rect.y + 4f,
                rect.width - 22f, 13f),
            Loc("beat.melody_dna.title"), headerStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(rect.x + 11f, rect.y + 17f,
                rect.width - 22f, 11f),
            MelodyDirectionHeader(), directionStyle);
        GUI.color = Color.white;

        DrawMelodyDnaRow(rect, 0, Loc("beat.melody_dna.groove"), melodyGrooveScore,
            melodyGrooveDelta, beatIce);
        DrawMelodyDnaRow(rect, 1, Loc("beat.melody_dna.emotion"), melodyEmotionScore,
            melodyEmotionDelta, beatRose);
        DrawMelodyDnaRow(rect, 2, Loc("beat.melody_dna.catchy"), melodyCatchyScore,
            melodyCatchyDelta, acid);
        // Light divider: rows 0-2 describe the DIRECTION, the craft row
        // below describes how complete the attempt is. Same visual language,
        // one quiet gap so the two ideas do not blur together.
        GUI.color = new Color(.55f, .58f, .68f, .28f);
        GUI.DrawTexture(new Rect(rect.x + 11f,
            rect.y + 30f + 3f * 19f - 2f, rect.width - 22f, 1f), whiteTexture);
        GUI.color = Color.white;
        DrawMelodyDnaRow(rect, 3, Loc("beat.melody_dna.craft"), melodyCraftScore,
            0, new Color(.72f, .62f, .90f),
            melodyCraftScore < 0 ? "--" : null);
        var craftHint = MelodyCraftHintText();
        var tooltip = Loc("beat.melody_dna.tooltip");
        if (!string.IsNullOrEmpty(craftHint))
            tooltip += "\n" + craftHint;
        GUI.Label(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    // One short, producer-voiced note under the craft row. Priority: an
    // explicit problem flag first, then the weakest component, then plain
    // positive feedback at high craft. No hype wording.
    private string MelodyCraftHintText()
    {
        if (melodyCraftScore < 0)
            return SettingsText("正在形成…", "Taking shape...");
        var r = melodyCraftResult;
        if (!r.evaluated) return "";
        if (r.overRepeated)
            return SettingsText("重复有点太机械，试着改几个音",
                "A bit too mechanical. Try changing a few notes.");
        if (r.tooDense)
            return SettingsText("旋律有点挤，试着留一点空间",
                "A bit cramped. Try leaving some space.");
        if (r.tooSparse)
            return SettingsText("旋律有点空，可以再补几个音",
                "A little empty. Try adding a few more notes.");
        if (r.poorAlignment)
            return SettingsText("节奏有点散，试着让几个音靠近鼓点",
                "Rhythm feels loose. Move a few notes closer to the drums.");
        if (r.noDevelopment)
            return SettingsText("后半段完全照抄前半段，试着改几个音",
                "The second half copies the first. Vary a few notes.");
        if (melodyCraftScore >= 85)
            return SettingsText("这条旋律已经很完整了",
                "This one is fully worked out.");
        if (melodyCraftScore >= 70)
            return SettingsText("结构已经比较完整",
                "Fairly complete already.");
        var lowest = Mathf.Min(r.structure,
            Mathf.Min(r.rhythmControl,
                Mathf.Min(r.development, r.spaceControl)));
        if (r.development == lowest)
            return SettingsText("前后变化有点少，试着改一下后半段",
                "Not much development. Vary the second half.");
        if (r.structure == lowest)
            return SettingsText("主题还不明显，试着重复一个短句",
                "The theme isn't clear yet. Try repeating a short phrase.");
        if (r.rhythmControl == lowest)
            return SettingsText("节奏有点散，试着让几个音靠近鼓点",
                "Rhythm feels loose. Move a few notes closer to the drums.");
        if (r.spaceControl == lowest)
            return SettingsText("旋律有点空，可以再补几个音",
                "A little empty. Try adding a few more notes.");
        return "";
    }

    private string MelodyDirectionHeader()
    {
        return $"{MelodyProductionDirectionLabel()}  " +
               $"{Loc("beat.melody_dna.short.groove")}{MelodyStars(MelodyDirectionPriority(0))} " +
               $"{Loc("beat.melody_dna.short.emotion")}{MelodyStars(MelodyDirectionPriority(1))} " +
               $"{Loc("beat.melody_dna.short.catchy")}{MelodyStars(MelodyDirectionPriority(2))}";
    }

    private string MelodyProductionDirectionLabel()
    {
        switch (MelodyProductionDirection())
        {
            case "STREET": return Loc("beat.melody_dna.direction.street");
            case "EMOTIONAL": return Loc("beat.melody_dna.direction.emotional");
            default: return Loc("beat.melody_dna.direction.viral");
        }
    }

    private static string MelodyStars(int count)
    {
        return count >= 3 ? "★★★" : count == 2 ? "★★" : "★";
    }

    private void DrawMelodyDnaRow(Rect panel, int row, string label,
        int score, int delta, Color accentColor, string scoreOverride = null)
    {
        var y = panel.y + 30f + row * 19f + (row >= 3 ? 2f : 0f);
        var flashing = Time.unscaledTime < melodyAttributeFeedbackUntil &&
                       delta != 0;
        var labelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var scoreStyle = new GUIStyle(labelStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 11
        };
        GUI.color = flashing
            ? (delta > 0 ? acid : beatRose)
            : new Color(.78f, .80f, .88f);
        var labelWidth = Mathf.Clamp(panel.width * .23f, 52f, 71f);
        var valueWidth = Mathf.Clamp(panel.width * .18f, 39f, 60f);
        var barX = panel.x + 11f + labelWidth;
        var barWidth = Mathf.Max(54f,
            panel.width - 22f - labelWidth - valueWidth - 7f);
        GUI.Label(new Rect(panel.x + 11f, y, labelWidth, 18f), label,
            labelStyle);

        var bar = new Rect(barX, y + 5f, barWidth, 8f);
        GUI.color = new Color(.05f, .055f, .09f, .98f);
        GUI.DrawTexture(bar, whiteTexture);
        for (var segment = 0; segment < 10; segment++)
        {
            var segmentRect = new Rect(bar.x + segment * (bar.width / 10f) + 1f,
                bar.y + 1f, bar.width / 10f - 2f, bar.height - 2f);
            var active = score >= (segment + 1) * 10;
            GUI.color = active
                ? new Color(accentColor.r, accentColor.g, accentColor.b,
                    flashing ? .98f : .78f)
                : new Color(.18f, .17f, .25f, .42f);
            GUI.DrawTexture(segmentRect, whiteTexture);
        }

        GUI.color = flashing
            ? (delta > 0 ? acid : beatRose)
            : Color.white;
        var value = scoreOverride ?? (flashing
            ? $"{score:00}  {SignedMelodyDelta(delta)}"
            : $"{score:00}");
        GUI.Label(new Rect(bar.xMax + 7f, y, valueWidth, 18f), value,
            scoreStyle);
        GUI.color = Color.white;
    }

    private bool DrawCustomSamplerLauncher(Rect rect)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1.5f : 0f),
            rect.width, rect.height);
        if (customMelodySamplerPlateTexture != null)
        {
            // Reuse the physical RECORD key from the sampler artwork so the
            // launcher and the modal are visibly the same piece of hardware.
            var sourceUv = new Rect(
                160f / 1440f,
                1f - (881f + 142f) / 1080f,
                438f / 1440f,
                142f / 1080f);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(drawn,
                customMelodySamplerPlateTexture, sourceUv, true);
        }
        else
        {
            return DrawBeatHardwareButton(drawn,
                SettingsText("采样声音", "SAMPLE SOUND"), false);
        }
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .18f);
            GUI.DrawTexture(new Rect(drawn.x - 5f, drawn.y - 4f,
                drawn.width + 10f, drawn.height + 8f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .12f);
            GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f,
                drawn.width - 8f, drawn.height - 8f), whiteTexture);
            UseHandCursor(rect);
        }
        DrawCustomSamplerRecordLabel(drawn,
            SettingsText("采样声音", "SAMPLE SOUND"));
        GUI.color = Color.white;
        return UiButton(rect, new GUIContent("",
            SettingsText(
                "录制一个声音，自动生成 5 个旋律音高。",
                "Record one sound and map it across 5 melody pitches.")),
            GUIStyle.none);
    }

    private void OpenCustomMelodyRecorder()
    {
        if (!CanUseSampleSoundMachine())
        {
            status = SettingsText("完成第一个任务后才能使用采样声音。",
                "FINISH THE FIRST JOB BEFORE USING SAMPLE SOUND.");
            return;
        }
        AcknowledgeBeatSampleGuide();
        customMelodyRecorderOpen = true;
        customMelodyRecorderError = false;
        customMelodyRecorderStatus = SettingsText(
            "录下哼唱、敲击或任何短声音，系统会自动生成 5 个音高。",
            "RECORD A HUM, HIT, OR ANY SHORT SOUND. IT WILL BE MAPPED ACROSS 5 PITCHES.");
        customMelodySlot = 0;
        if (beatSource != null) beatSource.Pause();
        if (padSource != null) padSource.Stop();
    }

    private void CloseCustomMelodyRecorder()
    {
        if (CustomMelodySampleNamingOpen()) return;
        StopCustomMelodyCapture(true);
        customMelodyRecorderOpen = false;
        if (stage == Stage.Beat)
            RestartBeatFromDownbeat();
        status = SettingsText(
            "采样器已关闭 · 自录音色已经保留",
            "SAMPLER CLOSED · YOUR RECORDED SOUNDS ARE SAVED");
    }

    private void DrawCustomMelodyRecorder()
    {
        GUI.enabled = true;
        GUI.color = new Color(0f, 0f, 0f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 664f), whiteTexture);
        GUI.color = Color.white;
        var plate = new Rect(150f, 2f, 880f, 660f);
        if (customMelodySamplerPlateTexture != null)
            GUI.DrawTexture(plate, customMelodySamplerPlateTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            DrawBeatChassisPanel(plate, true);
            GUI.Label(new Rect(plate.x + 34f, plate.y + 24f,
                    plate.width - 68f, 40f),
                "MELODY // CUSTOM SAMPLER", beatHeaderStyle);
        }

        var selectedHasSample = customMelodySamples[0] != null &&
                                customMelodySamples[0].Length > 1;
        var elapsed = customMelodyRecording
            ? Mathf.Clamp(Time.unscaledTime - customMelodyRecordingStartedAt,
                0f, CustomMelodySampleMaxSeconds)
            : 0f;
        var inputLevel = 0f;
        if (customMelodyRecording && customMelodyCaptureClip != null)
        {
            var position = CurrentCustomMelodyCapturePosition();
            if (position > 0)
                inputLevel = Mathf.Clamp01(
                    MeasureRecentInputLevel(customMelodyCaptureClip, position) * 18f);
        }

        DrawCustomSamplerWaveform(
            CustomSamplerRect(plate, 158f, 174f, 575f, 160f),
            inputLevel, selectedHasSample);
        var counter = CustomSamplerRect(plate, 274f, 342f, 324f, 42f);
        GUI.color = new Color(.004f, .020f, .026f, .96f);
        GUI.DrawTexture(counter, whiteTexture);
        DrawPinnedLabel(counter,
            $"{elapsed:00.0} / {CustomMelodySampleMaxSeconds:00.0} SEC",
            beatHardwareLabelStyle, beatIce);

        DrawCustomSamplerInputMeter(
            CustomSamplerRect(plate, 963f, 303f, 270f, 78f), inputLevel);
        var stateRect = CustomSamplerRect(plate, 157f, 558f, 174f, 58f);
        GUI.color = new Color(.012f, .018f, .024f, .96f);
        GUI.DrawTexture(stateRect, whiteTexture);
        DrawPinnedLabel(stateRect,
            customMelodyRecording ? "SAMPLING" : customMelodyRecorderError ? "ERROR" :
                selectedHasSample ? "READY" : "EMPTY",
            beatHardwareSmallLabelStyle,
            customMelodyRecording || customMelodyRecorderError ? beatRose :
                selectedHasSample ? acid : beatLavender);
        GUI.Label(stateRect, new GUIContent("", customMelodyRecorderStatus),
            GUIStyle.none);

        if (selectedHasSample || customMelodyRecording)
        {
            var pitchXs = new[] { 408f, 579f, 748f, 915f, 1081f };
            for (var pitch = 0; pitch < pitchXs.Length; pitch++)
            {
                var pitchScreen = CustomSamplerRect(plate,
                    pitchXs[pitch], 690f, 91f, 130f);
                var pulse = customMelodyRecording
                    ? .06f + inputLevel * .14f
                    : .055f + .025f * Mathf.Sin(Time.unscaledTime * 2.2f + pitch);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, pulse);
                GUI.DrawTexture(pitchScreen, whiteTexture);
            }
        }

        var controlsEnabled = !CustomMelodySampleNamingOpen();
        var recordRect = CustomSamplerRect(plate, 160f, 881f, 438f, 142f);
        var previewRect = CustomSamplerRect(plate, 640f, 881f, 342f, 142f);
        var closeRect = CustomSamplerRect(plate, 1010f, 881f, 310f, 142f);
        var recordLabel = customMelodyRecording
            ? SettingsText("停止并保存", "STOP & SAVE")
            : SettingsText("采样声音", "SAMPLE SOUND");
        GUI.enabled = controlsEnabled;
        if (DrawCustomSamplerHotspot(recordRect, customMelodyRecording,
                beatRose, recordLabel, true))
        {
            if (customMelodyRecording) FinishCustomMelodyRecording();
            else StartCustomMelodyRecording();
        }
        GUI.enabled = controlsEnabled && !customMelodyRecording && selectedHasSample;
        if (DrawCustomSamplerHotspot(previewRect, false, beatIce, "PREVIEW"))
        {
            melodyInstrument = CustomMelodyInstrumentStart;
            SyncMelodyAttributeScores();
            padPreviewStyle = -1;
            PreviewSelectedMelodyInstrument();
        }
        GUI.enabled = controlsEnabled;
        if (DrawCustomSamplerHotspot(closeRect, false, beatLavender, "CLOSE"))
            CloseCustomMelodyRecorder();
        GUI.enabled = true;
        GUI.color = Color.white;
    }

    private bool CustomMelodySampleNamingOpen()
    {
        return customMelodySampleNamingOpen &&
               customMelodySampleNamingSlot >= 0 &&
               customMelodySampleNamingSlot < CustomMelodySlotCount;
    }

    private void BeginCustomMelodySampleNaming(int slot)
    {
        if (slot < 0 || slot >= CustomMelodySlotCount) return;
        customMelodySampleNamingSlot = slot;
        var instrument = CustomMelodyInstrumentStart + slot;
        customMelodySampleNameInput = NormalizeCustomMelodySampleName(
            melodyInstrumentNames[instrument]);
        if (string.IsNullOrWhiteSpace(customMelodySampleNameInput))
            customMelodySampleNameInput = "MY SAMPLE";
        customMelodySampleNameFocus = true;
        customMelodySampleNamingOpen = true;
        customMelodyRecorderStatus = SettingsText(
            "采样完成 · 请为这个音色命名。",
            "SAMPLE COMPLETE · NAME THIS SOUND.");
        status = SettingsText("采样完成 · 请命名音色",
            "SAMPLE COMPLETE · NAME YOUR SOUND");
    }

    private void DrawCustomMelodySampleNamingModal()
    {
        if (!CustomMelodySampleNamingOpen()) return;
        GUI.enabled = true;
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 708f), whiteTexture);

        var panel = new Rect(255f, 188f, 670f, 310f);
        DrawBeatChassisPanel(panel, true);
        GUI.color = new Color(.006f, .008f, .017f, .99f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 12f,
            panel.width - 24f, panel.height - 24f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 38f, panel.y + 30f,
                panel.width - 76f, 38f),
            SettingsText("命名 // 采样音色", "NAME // SAMPLED SOUND"),
            beatHeaderStyle);
        GUI.Label(new Rect(panel.x + 40f, panel.y + 75f,
                panel.width - 80f, 25f),
            SettingsText("这个名称会显示在 MELODY 音色切换中",
                "THIS NAME WILL APPEAR IN THE MELODY SOUND SELECTOR"),
            phoneNavStyle);

        var field = new Rect(panel.x + 40f, panel.y + 113f,
            panel.width - 80f, 58f);
        GUI.color = new Color(.002f, .009f, .015f, .99f);
        GUI.DrawTexture(field, whiteTexture);
        GUI.color = beatIce;
        DrawOutline(field, 2f);
        GUI.color = Color.white;
        var inputStyle = new GUIStyle(GUI.skin.textField)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(16, 16, 9, 9),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        inputStyle.normal.background = null;
        inputStyle.hover.background = null;
        inputStyle.active.background = null;
        inputStyle.focused.background = null;
        inputStyle.normal.textColor = Color.white;
        inputStyle.hover.textColor = Color.white;
        inputStyle.active.textColor = Color.white;
        inputStyle.focused.textColor = Color.white;
        GUI.SetNextControlName("CustomMelodySampleNameField");
        customMelodySampleNameInput = GUI.TextField(field,
            customMelodySampleNameInput ?? "", 18, inputStyle);
        if (customMelodySampleNameFocus)
        {
            GUI.FocusControl("CustomMelodySampleNameField");
            customMelodySampleNameFocus = false;
        }

        var cancel = new Rect(panel.x + 40f, panel.y + 207f, 260f, 55f);
        var confirm = new Rect(panel.xMax - 300f, panel.y + 207f, 260f, 55f);
        var cancelLabel = SettingsText("取消", "CANCEL");
        var confirmLabel = SettingsText("确认名称", "CONFIRM NAME");
        if (UiButton(cancel, cancelLabel,
                MusicFileNamingButtonStyle(cancel, cancelLabel)))
            CancelCustomMelodySampleNaming();
        if (UiButton(confirm, confirmLabel,
                MusicFileNamingButtonStyle(confirm, confirmLabel)))
            CommitCustomMelodySampleName(false);

        if (CustomMelodySampleNamingOpen() &&
            Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitCustomMelodySampleName(false);
            Event.current.Use();
        }
        GUI.color = Color.white;
    }

    private void CancelCustomMelodySampleNaming()
    {
        if (!CustomMelodySampleNamingOpen()) return;
        customMelodySampleNamingOpen = false;
        customMelodySampleNamingSlot = -1;
        customMelodySampleNameInput = "";
        customMelodySampleNameFocus = false;
        GUI.FocusControl("");
        customMelodyRecorderError = false;
        customMelodyRecorderStatus = SettingsText(
            "已返回采样页面 · 录音已经保留。",
            "BACK TO SAMPLER · RECORDING KEPT.");
        status = SettingsText("已取消命名 · 返回采样页面",
            "NAMING CANCELED · BACK TO SAMPLER");
    }

    private void CommitCustomMelodySampleName(bool useDefault)
    {
        if (!CustomMelodySampleNamingOpen()) return;
        var slot = customMelodySampleNamingSlot;
        var requested = useDefault ? "MY SAMPLE" :
            NormalizeCustomMelodySampleName(customMelodySampleNameInput);
        if (string.IsNullOrWhiteSpace(requested)) requested = "MY SAMPLE";
        var instrument = CustomMelodyInstrumentStart + slot;
        melodyInstrumentNames[instrument] = requested;
        SaveCustomMelodySample(slot);

        customMelodySampleNamingOpen = false;
        customMelodySampleNamingSlot = -1;
        customMelodySampleNameInput = "";
        customMelodySampleNameFocus = false;
        GUI.FocusControl("");
        customMelodyRecorderError = false;
        customMelodyRecorderStatus = SettingsText(
            $"{requested} 已保存 · {CustomMelodyTimbreSummary(slot)}",
            $"{requested} SAVED · {CustomMelodyTimbreSummary(slot)}");
        status = SettingsText(
            $"MELODY · {requested} · 可通过旋律音色切换",
            $"MELODY · {requested} · AVAILABLE IN SOUND SELECTOR");
    }

    private static string NormalizeCustomMelodySampleName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var normalized = Regex.Replace(value.Trim(), @"\s+", " ");
        var clean = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (char.IsControl(character)) continue;
            clean.Append(character);
            if (clean.Length >= 18) break;
        }
        return clean.ToString().Trim();
    }

    private static Rect CustomSamplerRect(Rect plate, float sourceX,
        float sourceY, float sourceWidth, float sourceHeight)
    {
        const float sourceCanvasWidth = 1440f;
        const float sourceCanvasHeight = 1080f;
        return new Rect(
            plate.x + sourceX / sourceCanvasWidth * plate.width,
            plate.y + sourceY / sourceCanvasHeight * plate.height,
            sourceWidth / sourceCanvasWidth * plate.width,
            sourceHeight / sourceCanvasHeight * plate.height);
    }

    private void DrawCustomSamplerWaveform(Rect rect, float inputLevel,
        bool hasSample)
    {
        GUI.color = new Color(.002f, .018f, .023f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        const int bars = 88;
        for (var bar = 0; bar < bars; bar++)
        {
            var normalized = bar / (float)(bars - 1);
            float amplitude;
            if (customMelodyRecording)
            {
                var carrier = .25f + .75f * Mathf.Abs(Mathf.Sin(
                    normalized * 29f + Time.unscaledTime * 5.4f));
                amplitude = inputLevel * carrier;
            }
            else if (hasSample)
            {
                var sample = customMelodySamples[0];
                var index = Mathf.Clamp(Mathf.RoundToInt(normalized *
                    (sample.Length - 1)), 0, sample.Length - 1);
                var radius = Mathf.Max(1, sample.Length / bars / 2);
                amplitude = 0f;
                for (var offset = -radius; offset <= radius; offset +=
                         Mathf.Max(1, radius / 5))
                    amplitude = Mathf.Max(amplitude,
                        Mathf.Abs(sample[Mathf.Clamp(index + offset,
                            0, sample.Length - 1)]));
                amplitude = Mathf.Clamp01(amplitude);
            }
            else
            {
                amplitude = .03f + Hash01(bar * 37 + 5) * .025f;
            }
            var height = Mathf.Max(1f, amplitude * rect.height * .88f);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                hasSample || customMelodyRecording ? .92f : .20f);
            GUI.DrawTexture(new Rect(rect.x + bar * rect.width / bars,
                rect.center.y - height * .5f,
                Mathf.Max(1f, rect.width / bars * .56f), height), whiteTexture);
        }
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
        GUI.DrawTexture(new Rect(rect.x, rect.center.y, rect.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawCustomSamplerInputMeter(Rect rect, float level)
    {
        GUI.color = new Color(.006f, .012f, .018f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        const int segments = 18;
        for (var row = 0; row < 2; row++)
        for (var segment = 0; segment < segments; segment++)
        {
            var active = segment / (float)segments <= level;
            GUI.color = !active ? new Color(.055f, .075f, .065f) :
                segment > 15 ? beatRose : segment > 12 ? new Color(.92f, .72f, .18f) : acid;
            GUI.DrawTexture(new Rect(
                rect.x + rect.width * .08f + segment * rect.width * .049f,
                rect.y + rect.height * (.26f + row * .42f),
                rect.width * .035f, rect.height * .18f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private bool DrawCustomSamplerHotspot(Rect rect, bool active,
        Color accent, string label, bool drawRuntimeLabel = false)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        if ((active || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                active ? .20f + .08f * Mathf.Sin(Time.unscaledTime * 7f) : .14f);
            GUI.DrawTexture(new Rect(rect.x - 8f, rect.y - 7f,
                rect.width + 16f, rect.height + 14f), studioLampGlowTexture);
        }
        if (active || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                hovered ? .20f : .12f);
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 6f,
                rect.width - 12f, rect.height - 12f), whiteTexture);
        }
        if (drawRuntimeLabel)
            DrawCustomSamplerRecordLabel(rect, label);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, new GUIContent("", label), GUIStyle.none);
    }

    private void DrawCustomSamplerRecordLabel(Rect rect, string label)
    {
        var labelRect = CustomSamplerRecordLabelRect(rect);
        var labelStyle = CustomSamplerRecordLabelStyle(rect, label);
        GUI.color = Color.white;
        GUI.Label(labelRect, label, labelStyle);
    }

    private static Rect CustomSamplerRecordLabelRect(Rect rect)
    {
        // Keep the lettering between the record lamp and the raised right rim.
        return new Rect(rect.x + rect.width * .30f,
            rect.y + rect.height * .18f, rect.width * .60f,
            rect.height * .64f);
    }

    private GUIStyle CustomSamplerRecordLabelStyle(Rect rect, string label)
    {
        var labelStyle = new GUIStyle(beatButtonLabelStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Clamp(rect.height * .23f,
                12f, 18f)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(.16f, .025f, .055f, .98f) }
        };
        var labelRect = CustomSamplerRecordLabelRect(rect);
        var content = new GUIContent(label);
        // This key is also reused by the much smaller Beat-page launcher.
        // Fit the complete localized caption instead of relying on clipping.
        while (labelStyle.fontSize > 8 &&
               (labelStyle.CalcSize(content).x > labelRect.width ||
                labelStyle.CalcSize(content).y > labelRect.height))
            labelStyle.fontSize--;
        return labelStyle;
    }

    private void StartCustomMelodyRecording()
    {
        if (customMelodyRecording) return;
        string[] devices;
        try
        {
            devices = Microphone.devices;
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                $"麦克风无法启动：{exception.Message}",
                $"MICROPHONE ERROR: {exception.Message}");
            return;
        }
        if (devices == null || devices.Length == 0)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有检测到麦克风。", "NO MICROPHONE DETECTED.");
            return;
        }

        StopCustomMelodyCapture(true);
        customMelodyDeviceName = devices[0];
        try
        {
            customMelodyCaptureClip = Microphone.Start(customMelodyDeviceName,
                false, Mathf.CeilToInt(CustomMelodySampleMaxSeconds) + 1,
                MicrophoneSampleRate);
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyCaptureClip = null;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                $"无法打开麦克风：{exception.Message}",
                $"COULD NOT OPEN MIC: {exception.Message}");
            return;
        }
        customMelodyRecording = customMelodyCaptureClip != null;
        if (!customMelodyRecording)
        {
            customMelodyRecorderError = true;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                "麦克风没有返回录音缓冲区。",
                "THE MICROPHONE DID NOT RETURN A RECORDING BUFFER.");
            return;
        }
        customMelodyRecorderError = false;
        customMelodyRecordingStartedAt = Time.unscaledTime;
        customMelodyRecorderStatus = SettingsText(
            "正在录入 MY SAMPLE · 发出一个短声音",
            "RECORDING MY SAMPLE · MAKE ONE SHORT SOUND");
    }

    private int CurrentCustomMelodyCapturePosition()
    {
        if (string.IsNullOrEmpty(customMelodyDeviceName) ||
            customMelodyCaptureClip == null) return 0;
        try
        {
            return Mathf.Max(0, Microphone.GetPosition(customMelodyDeviceName));
        }
        catch
        {
            return 0;
        }
    }

    private void FinishCustomMelodyRecording()
    {
        if (!customMelodyRecording || customMelodyCaptureClip == null) return;
        var clip = customMelodyCaptureClip;
        var frames = Mathf.Clamp(CurrentCustomMelodyCapturePosition(), 0, clip.samples);
        var channels = Mathf.Max(1, clip.channels);
        var interleaved = frames > 0 ? new float[frames * channels] : null;
        var read = interleaved != null && clip.GetData(interleaved, 0);
        StopCustomMelodyCapture(false);
        if (!read || frames < Mathf.RoundToInt(MicrophoneSampleRate * .08f))
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有录到足够的声音，请重试。",
                "NOT ENOUGH AUDIO WAS CAPTURED. TRY AGAIN.");
            Destroy(clip);
            return;
        }

        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
                sum += interleaved[frame * channels + channel];
            mono[frame] = sum / channels;
        }
        var processed = PrepareCustomMelodySample(mono);
        Destroy(clip);
        if (processed == null || processed.Length < 2)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "声音太小了 · 靠近麦克风再录一次。",
                "TOO QUIET · MOVE CLOSER TO THE MICROPHONE.");
            return;
        }

        customMelodySamples[customMelodySlot] = processed;
        customMelodyRecorderError = false;
        customMelodySampleRoots[customMelodySlot] =
            EstimateCustomSampleRoot(processed);
        customMelodySampleTimbres[customMelodySlot] =
            AnalyzeCustomSampleTimbre(processed);
        var instrument = CustomMelodyInstrumentStart + customMelodySlot;
        melodyInstrumentUnlocked[instrument] = true;
        melodyInstrument = instrument;
        SaveCustomMelodySample(customMelodySlot);
        SyncMelodyAttributeScores();
        padPreviewStyle = -1;
        RebuildBeat();
        if (beatSource != null) beatSource.Pause();
        PreviewSelectedMelodyInstrument();
        BeginCustomMelodySampleNaming(customMelodySlot);
    }

    private void StopCustomMelodyCapture(bool destroyClip)
    {
        if (!string.IsNullOrEmpty(customMelodyDeviceName))
        {
            try
            {
                if (Microphone.IsRecording(customMelodyDeviceName))
                    Microphone.End(customMelodyDeviceName);
            }
            catch
            {
                // The device may disappear while the sampler is open.
            }
        }
        customMelodyRecording = false;
        customMelodyDeviceName = "";
        if (destroyClip && customMelodyCaptureClip != null)
            Destroy(customMelodyCaptureClip);
        customMelodyCaptureClip = null;
    }

    private static float[] PrepareCustomMelodySample(float[] source)
    {
        if (source == null || source.Length < 2) return null;
        var mean = 0f;
        var peak = 0f;
        for (var i = 0; i < source.Length; i++) mean += source[i];
        mean /= source.Length;
        for (var i = 0; i < source.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(source[i] - mean));
        if (peak < .008f) return null;

        // Only remove true room silence. A recorded hum or spoken texture often
        // has a quiet tail that is part of the timbre and must not be discarded.
        var threshold = Mathf.Max(.004f, peak * .025f);
        var first = 0;
        while (first < source.Length &&
               Mathf.Abs(source[first] - mean) < threshold) first++;
        var last = source.Length - 1;
        while (last > first && Mathf.Abs(source[last] - mean) < threshold) last--;
        var padding = Mathf.RoundToInt(MicrophoneSampleRate * .030f);
        first = Mathf.Max(0, first - padding);
        last = Mathf.Min(source.Length - 1, last + padding);
        if (last - first < Mathf.RoundToInt(MicrophoneSampleRate * .06f)) return null;

        var result = new float[last - first + 1];
        var gain = .88f / peak;
        for (var i = 0; i < result.Length; i++)
            result[i] = Mathf.Clamp((source[first + i] - mean) * gain, -.96f, .96f);
        var fade = Mathf.Min(Mathf.RoundToInt(MicrophoneSampleRate * .008f),
            result.Length / 3);
        for (var i = 0; i < fade; i++)
        {
            var amount = i / (float)Mathf.Max(1, fade);
            result[i] *= amount;
            result[result.Length - 1 - i] *= amount;
        }
        return result;
    }

    private static float EstimateCustomSampleRoot(float[] sample)
    {
        if (sample == null || sample.Length < 1024) return 220f;
        var window = Mathf.Min(4096, sample.Length);
        var start = Mathf.Max(0, (sample.Length - window) / 3);
        var minimumLag = Mathf.RoundToInt(MicrophoneSampleRate / 700f);
        var maximumLag = Mathf.Min(window / 2,
            Mathf.RoundToInt(MicrophoneSampleRate / 70f));
        var bestLag = 0;
        var bestCorrelation = 0f;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            var correlation = 0f;
            for (var i = 0; i < window - lag; i++)
                correlation += sample[start + i] * sample[start + i + lag];
            if (correlation <= bestCorrelation) continue;
            bestCorrelation = correlation;
            bestLag = lag;
        }
        if (bestLag <= 0) return 220f;
        return Mathf.Clamp(MicrophoneSampleRate / (float)bestLag, 70f, 700f);
    }

    private static SoundTimbreAttributes AnalyzeCustomSampleTimbre(float[] sample)
    {
        if (sample == null || sample.Length < 2)
            return new SoundTimbreAttributes(50, 50, 50, 0);

        var zeroCrossings = 0;
        for (var i = 1; i < sample.Length; i++)
            if ((sample[i - 1] < 0f) != (sample[i] < 0f)) zeroCrossings++;
        var crossingRate = zeroCrossings / (float)(sample.Length - 1);

        const int frameSize = 256;
        var frameCount = Mathf.Max(1, Mathf.CeilToInt(sample.Length /
            (float)frameSize));
        var previousRms = 0f;
        var rmsTotal = 0f;
        var maximumRms = 0f;
        var transients = 0;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var start = frame * frameSize;
            var end = Mathf.Min(sample.Length, start + frameSize);
            var energy = 0f;
            for (var i = start; i < end; i++) energy += sample[i] * sample[i];
            var rms = Mathf.Sqrt(energy / Mathf.Max(1, end - start));
            rmsTotal += rms;
            maximumRms = Mathf.Max(maximumRms, rms);
            if (frame > 0 && rms - previousRms > .055f &&
                rms > previousRms * 1.45f) transients++;
            previousRms = rms;
        }

        var averageRms = rmsTotal / frameCount;
        var duration = sample.Length / (float)MicrophoneSampleRate;
        var evidence = new SampleTimbreEvidence
        {
            duration = duration,
            transientDensity = Mathf.Clamp01(transients /
                Mathf.Max(1f, duration * 5f)),
            tonalConfidence = EstimateCustomSampleTonality(sample),
            zeroCrossingComplexity = Mathf.Clamp01(crossingRate / .25f),
            dynamicContrast = maximumRms > .0001f
                ? Mathf.Clamp01((maximumRms - averageRms) / maximumRms)
                : 0f
        };
        return SoundTimbreAttributePolicy.Evaluate(evidence);
    }

    private static float EstimateCustomSampleTonality(float[] sample)
    {
        if (sample == null || sample.Length < 512) return 0f;
        var window = Mathf.Min(4096, sample.Length);
        var start = Mathf.Max(0, (sample.Length - window) / 3);
        var minimumLag = Mathf.RoundToInt(MicrophoneSampleRate / 700f);
        var maximumLag = Mathf.Min(window / 2,
            Mathf.RoundToInt(MicrophoneSampleRate / 70f));
        var bestNormalized = 0f;
        for (var lag = minimumLag; lag <= maximumLag; lag += 2)
        {
            var correlation = 0f;
            var energyA = 0f;
            var energyB = 0f;
            for (var i = 0; i < window - lag; i += 2)
            {
                var a = sample[start + i];
                var b = sample[start + i + lag];
                correlation += a * b;
                energyA += a * a;
                energyB += b * b;
            }
            var normalized = correlation /
                             Mathf.Sqrt(Mathf.Max(.000001f, energyA * energyB));
            bestNormalized = Mathf.Max(bestNormalized, normalized);
        }
        return Mathf.Clamp01((bestNormalized - .15f) / .75f);
    }

    private string ActiveMelodyTimbreSummary()
    {
        var attributes = ActiveMelodyTimbreAttributes();
        return TimbreSummary(attributes);
    }

    private string CustomMelodyTimbreSummary(int slot)
    {
        if (slot < 0 || slot >= customMelodySampleTimbres.Length) return "";
        return TimbreSummary(customMelodySampleTimbres[slot]);
    }

    private string TimbreSummary(SoundTimbreAttributes attributes)
    {
        var grade = MelodyTimbreGradeLabel(attributes.grade);
        return SettingsText(
            $"{grade} · 律动 {attributes.rhythm} · 情绪 {attributes.emotion} · " +
            $"记忆 {attributes.memorability} · MEME {attributes.meme}",
            $"{grade} · RHYTHM {attributes.rhythm} · EMOTION {attributes.emotion} · " +
            $"MEMORY {attributes.memorability} · MEME {attributes.meme}");
    }

    private string MelodyTimbreGradeLabel(MelodyTimbreGrade value)
    {
        switch (value)
        {
            case MelodyTimbreGrade.Premium:
                return SettingsText("高级", "PREMIUM");
            case MelodyTimbreGrade.Quality:
                return SettingsText("不错", "QUALITY");
            default:
                return SettingsText("普通", "STANDARD");
        }
    }

    private static string CustomMelodySamplePath(int slot)
    {
        return Path.Combine(Application.persistentDataPath,
            $"custom_melody_{slot + 1}.sample");
    }

    private void SaveCustomMelodySample(int slot)
    {
        if (suppressCareerSaveForTitleReload || slot < 0 || slot >= CustomMelodySlotCount ||
            customMelodySamples[slot] == null) return;
        try
        {
            using (var writer = new BinaryWriter(File.Open(
                       CustomMelodySamplePath(slot), FileMode.Create)))
            {
                writer.Write(0x524F4453); // RODS / RapOrDie sample
                writer.Write(3);
                writer.Write(customMelodySampleRoots[slot]);
                var timbre = customMelodySampleTimbres[slot];
                writer.Write(timbre.rhythm);
                writer.Write(timbre.emotion);
                writer.Write(timbre.memorability);
                writer.Write(timbre.meme);
                writer.Write(melodyInstrumentNames[
                    CustomMelodyInstrumentStart + slot] ?? "MY SAMPLE");
                writer.Write(customMelodySamples[slot].Length);
                foreach (var value in customMelodySamples[slot])
                    writer.Write(value);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Could not save custom melody slot {slot + 1}: {exception.Message}");
        }
    }

    private void LoadCustomMelodySamples()
    {
        for (var slot = 0; slot < CustomMelodySlotCount; slot++)
        {
            var path = CustomMelodySamplePath(slot);
            if (!File.Exists(path)) continue;
            try
            {
                var migrateLegacyAttributes = false;
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadInt32() != 0x524F4453) continue;
                    var version = reader.ReadInt32();
                    if (version != 1 && version != 2 && version != 3)
                        continue;
                    var root = reader.ReadSingle();
                    SoundTimbreAttributes storedTimbre = default;
                    if (version >= 2)
                        storedTimbre = new SoundTimbreAttributes(
                            reader.ReadInt32(), reader.ReadInt32(),
                            reader.ReadInt32(), reader.ReadInt32());
                    var storedName = version >= 3
                        ? NormalizeCustomMelodySampleName(reader.ReadString())
                        : "MY SAMPLE";
                    var length = reader.ReadInt32();
                    if (length < 2 || length > MicrophoneSampleRate * 4) continue;
                    var sample = new float[length];
                    for (var i = 0; i < length; i++) sample[i] = reader.ReadSingle();
                    customMelodySamples[slot] = sample;
                    customMelodySampleRoots[slot] = Mathf.Clamp(root, 70f, 700f);
                    customMelodySampleTimbres[slot] = version >= 2
                        ? storedTimbre : AnalyzeCustomSampleTimbre(sample);
                    migrateLegacyAttributes = version < 3;
                    var instrument = CustomMelodyInstrumentStart + slot;
                    melodyInstrumentNames[instrument] =
                        string.IsNullOrWhiteSpace(storedName) ? "MY SAMPLE" : storedName;
                    melodyInstrumentUnlocked[instrument] = true;
                }
                if (migrateLegacyAttributes) SaveCustomMelodySample(slot);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load custom melody slot {slot + 1}: {exception.Message}");
            }
        }
    }

    private void DrawBakedVolumeInputControl(Rect moduleRect, Rect fieldRect,
        Rect minusRect, Rect plusRect, int track)
    {
        var controlName = $"TrackVolumeInput{track}";
        var focused = GUI.GetNameOfFocusedControl() == controlName;
        if (!focused)
            trackVolumeInput[track] =
                Mathf.RoundToInt(trackVolumes[track] * 100f).ToString();

        var hovered = GUI.enabled &&
            moduleRect.Contains(Event.current.mousePosition);
        if (DrawBakedVolumeStepButton(minusRect, "降低音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) - 10);
        if (DrawBakedVolumeStepButton(plusRect, "提高音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) + 10);

        // V3's concept art includes example values. Clear the LCD face before
        // drawing the actual track volume so stale baked digits never show
        // through after the player changes it.
        GUI.color = new Color(.003f, .009f, .014f, .96f);
        GUI.DrawTexture(new Rect(fieldRect.x + 3f, fieldRect.y + 3f,
            fieldRect.width - 6f, fieldRect.height - 6f), whiteTexture);
        if (focused || fieldRect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                focused ? .18f : .08f);
            GUI.DrawTexture(new Rect(fieldRect.x + 3f, fieldRect.y + 3f,
                fieldRect.width - 6f, fieldRect.height - 6f), whiteTexture);
        }

        // Keep the real text field invisible and paint its value separately.
        // The shared phone style inherits eight-pixel padding from bodyStyle;
        // Unity's TextField applies that padding differently from GUI.Label,
        // which pulled the digits above the baked display window.
        var inputStyle = new GUIStyle(GUIStyle.none)
        {
            font = phoneNavStyle.font,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 11,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        inputStyle.normal.textColor = Color.clear;
        inputStyle.hover.textColor = Color.clear;
        inputStyle.focused.textColor = Color.clear;
        inputStyle.active.textColor = Color.clear;
        inputStyle.onNormal.textColor = Color.clear;
        inputStyle.onHover.textColor = Color.clear;
        inputStyle.onFocused.textColor = Color.clear;
        inputStyle.onActive.textColor = Color.clear;

        GUI.color = Color.white;
        GUI.SetNextControlName(controlName);
        var inputEventType = Event.current.type;
        var inputEventCharacter = Event.current.character;
        var previousInput = trackVolumeInput[track];
        var edited = GUI.TextField(fieldRect, previousInput, 3,
            inputStyle);
        var digits = "";
        for (var i = 0; i < edited.Length; i++)
            if (char.IsDigit(edited[i])) digits += edited[i];
        trackVolumeInput[track] = digits;
        DrawReactiveInputFx(controlName, fieldRect, inputStyle,
            previousInput, digits, inputEventType, inputEventCharacter,
            beatIce);
        if (int.TryParse(digits, out var percent))
            SetTrackVolumePercent(track, percent, false);

        focused = GUI.GetNameOfFocusedControl() == controlName;
        var displayStyle = new GUIStyle(GUI.skin.label)
        {
            font = phoneNavStyle.font,
            fontSize = 11,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(fieldRect, trackVolumeInput[track], displayStyle,
            focused ? beatIce : Color.white);

        if (focused && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitTrackVolumeInput(track);
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            Event.current.Use();
        }
        else if (!focused && string.IsNullOrEmpty(trackVolumeInput[track]))
        {
            CommitTrackVolumeInput(track);
        }

        GUI.Label(moduleRect, new GUIContent("",
            $"{trackNames[track]} 音量：{Mathf.RoundToInt(trackVolumes[track] * 100f)}%\n点击 ± 每次调整 10%，也可以直接输入 0–180。"),
            GUIStyle.none);
        if (hovered) UseHandCursor(moduleRect);
        GUI.color = Color.white;
    }

    private bool DrawBakedVolumeStepButton(Rect rect, string tooltip)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var clicked = UiButton(rect, new GUIContent("", tooltip),
            GUIStyle.none);
        if (hovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .12f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                rect.width - 4f, rect.height - 4f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return clicked;
    }

    private void SetTrackVolumePercent(int track, int percent,
        bool updateInput = true)
    {
        percent = Mathf.Clamp(percent, 0, 180);
        var next = percent / 100f;
        if (!Mathf.Approximately(trackVolumes[track], next))
        {
            trackVolumes[track] = next;
            trackMixDirty = true;
            status = SettingsText($"{trackNames[track]} 音量 · {percent}%",
                $"{trackNames[track]} VOLUME · {percent}%");
        }
        if (updateInput) trackVolumeInput[track] = percent.ToString();
    }

    private void CommitTrackVolumeInput(int track)
    {
        if (!int.TryParse(trackVolumeInput[track], out var percent))
            percent = Mathf.RoundToInt(trackVolumes[track] * 100f);
        SetTrackVolumePercent(track, percent);
    }

    private void DrawBeatSectionTitle(float lampX, float labelX, float railY,
        string title, string subtitle)
    {
        var lamp = BeatPlateRect(lampX, railY - 8f, 13f, 13f);
        GUI.color = new Color(.19f, .12f, .25f);
        GUI.DrawTexture(lamp, whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(lamp.x + 2f, lamp.y + 2f,
            lamp.width - 4f, lamp.height - 4f), whiteTexture);

        if (!string.IsNullOrEmpty(title))
        {
            GUI.color = beatLavender;
            GUI.Label(BeatPlateRect(labelX, railY - 22f,
                string.IsNullOrEmpty(subtitle) ? 140f : 180f, 30f),
                title, beatSectionTitleStyle);
        }
        if (!string.IsNullOrEmpty(subtitle))
        {
            GUI.color = new Color(.66f, .57f, .75f);
            GUI.Label(BeatPlateRect(labelX, railY + 7f, 250f, 24f),
                subtitle, releaseSmallStyle);
        }
        GUI.color = Color.white;
    }

    private string MelodyInstrumentPanelName()
    {
        switch (melodyInstrument)
        {
            case 0: return "JAZZ PIANO";
            case 1: return "E-PIANO";
            case 2: return "HULUSI";
            case 3: return "E-GUITAR";
            case 4: return "NEON DUST";
            case OiiaCatMelodyInstrument: return "OIIA CAT";
            case CustomMelodyInstrumentStart:
                return melodyInstrumentNames[CustomMelodyInstrumentStart];
            case TinyBellMelodyInstrument: return "TINY BELL";
            case CutestBellMelodyInstrument: return "CUTEST BELL";
            case Startup1995BellMelodyInstrument: return "1995 STARTUP";
            case FahMelodyInstrument: return "fah";
            default: return "JAZZ PIANO";
        }
    }

    private static bool IsCustomMelodyInstrument(int instrument)
    {
        return instrument >= CustomMelodyInstrumentStart &&
               instrument < CustomMelodyInstrumentStart +
               CustomMelodySlotCount;
    }

    private static Rect BeatPlateLocalRect()
    {
        // V3 includes an empty top rack for the localized runtime progress
        // rail, so the artwork now owns the complete production canvas.
        return new Rect(0f, 0f, 1180f, 708f);
    }

    // Unlike the lyric and vocal plates, the generated beat plate contains
    // extra room/background above and to the left of the metal chassis.
    // Crop to the physical device bounds so all three screens have the same
    // apparent size, then use the same crop for every dynamic/control rect.
    private const float BeatPlateSourceWidth = 1672f;
    private const float BeatPlateSourceHeight = 941f;
    private const float BeatPlateCropX = 0f;
    private const float BeatPlateCropY = 0f;
    private const float BeatPlateCropWidth = 1672f;
    private const float BeatPlateCropHeight = 941f;

    private static Rect BeatPlateTextureUvRect()
    {
        return new Rect(
            BeatPlateCropX / BeatPlateSourceWidth,
            1f - (BeatPlateCropY + BeatPlateCropHeight) /
            BeatPlateSourceHeight,
            BeatPlateCropWidth / BeatPlateSourceWidth,
            BeatPlateCropHeight / BeatPlateSourceHeight);
    }

    private static Rect BeatPlateRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        var plate = BeatPlateLocalRect();
        return new Rect(
            plate.x + (sourceX - BeatPlateCropX) /
            BeatPlateCropWidth * plate.width,
            plate.y + (sourceY - BeatPlateCropY) /
            BeatPlateCropHeight * plate.height,
            sourceWidth / BeatPlateCropWidth * plate.width,
            sourceHeight / BeatPlateCropHeight * plate.height);
    }

    private static Rect BeatPlateScreenRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        return BeatPlateRect(sourceX, sourceY, sourceWidth, sourceHeight);
    }

    private static string MoodEnglishName(int mood)
    {
        switch (mood)
        {
            case 1: return "SPACE";
            case 2: return "PRESSURE";
            case 3: return "DREAM";
            case 4: return "RADIO";
            default: return "RAW";
        }
    }

    private void DrawBeatChassisPanel(Rect rect, bool screws)
    {
        GUI.color = new Color(.008f, .006f, .018f, .82f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 7f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatMetal;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .39f, .68f, .42f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = new Color(.05f, .025f, .075f, .55f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 7f, rect.width - 10f, 2f), whiteTexture);
        if (screws)
        {
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.yMax - 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.yMax - 11f));
        }
        GUI.color = Color.white;
    }

    private void DrawBeatScreenPanel(Rect rect)
    {
        GUI.color = new Color(.18f, .12f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.010f, .012f, .025f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .42f, .68f, .22f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatModulePanel(Rect rect, string title)
    {
        GUI.color = new Color(.16f, .105f, .23f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.035f, .040f, .080f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.42f, .28f, .52f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 17f, 8f, 8f), whiteTexture);
        GUI.color = new Color(.88f, .82f, .94f);
        GUI.Label(new Rect(rect.x + 30f, rect.y + 9f, 180f, 26f), title, phoneContactNameStyle);
        GUI.color = new Color(.45f, .30f, .54f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 105f, rect.y + 22f, rect.width - 122f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatScrew(Vector2 center)
    {
        GUI.color = new Color(.02f, .015f, .035f);
        GUI.DrawTexture(new Rect(center.x - 5f, center.y - 5f, 10f, 10f), whiteTexture);
        GUI.color = new Color(.48f, .40f, .56f);
        GUI.DrawTexture(new Rect(center.x - 3f, center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = new Color(.10f, .07f, .14f);
        GUI.DrawTexture(new Rect(center.x - 2f, center.y, 4f, 1f), whiteTexture);
    }

    private void DrawBeatWaveform(Rect rect)
    {
        var centerY = rect.center.y;
        var movement = beatSource != null && beatSource.isPlaying ? Time.unscaledTime * 4.2f : 0f;
        for (var index = 0; index < 34; index++)
        {
            var x = rect.x + 10f + index * (rect.width - 20f) / 34f;
            var wave = .5f + .5f * Mathf.Sin(index * 1.37f + movement);
            var noise = .35f + .65f * Hash01(index * 83 + beatIndex * 19);
            var height = 4f + wave * noise * 24f;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .46f + wave * .42f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(centerY - height * .5f), 3f,
                Mathf.Round(height)), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMiniStereoMeter(Rect rect)
    {
        for (var row = 0; row < 2; row++)
        {
            var energy = beatSource != null && beatSource.isPlaying
                ? .48f + .38f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * (4.1f + row) + row))
                : .18f;
            for (var segment = 0; segment < 10; segment++)
            {
                GUI.color = segment / 10f < energy
                    ? (segment > 7 ? beatRose : beatIce)
                    : new Color(.10f, .10f, .18f);
                GUI.DrawTexture(new Rect(rect.x + segment * 6f, rect.y + row * 14f, 4f, 7f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawBeatAdvanceButton()
    {
        var back = BeatPlateScreenRect(44f, 778f, 146f, 120f);
        if (DrawPlateTransportControl(back, false, beatRose))
        {
            beatSource.Stop();
            freeSessionMode = false;
            NavigateBack();
            return;
        }
        DrawBeatLocalizedHardwareCaption(
            BeatPlateScreenRect(73f, 816f, 90f, 38f),
            Loc("beat.control.back"),
            new Color(.88f, .84f, .78f), 12);

        // Match the actual generated metal frame instead of the wider placeholder
        // bounds. The face is centered around source X=1337, so both caption lines
        // share that same optical center.
        var advance = BeatPlateScreenRect(1391f, 778f, 235f, 120f);
        if (tutorialRunActive)
            tutorialBeatSaveRect = advance;
        var wasEnabled = GUI.enabled;
        if (tutorialRunActive && (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed))
            GUI.enabled = false;
        var tutorialLocked = tutorialRunActive &&
                             (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed);
        var saveLineOne = tutorialLocked ? Loc("beat.control.finish") :
            Loc("beat.control.save_beat");
        var saveLineTwo = tutorialLocked ? Loc("beat.control.tutorial") :
            Loc("beat.control.record");
        if (DrawPlateCaptionControl(advance,
                BeatPlateScreenRect(1411f, 806f, 194f, 30f), saveLineOne,
                BeatPlateScreenRect(1411f, 839f, 194f, 30f), saveLineTwo,
                true, beatRose))
        {
            if (beatboxMode) StopBeatboxRecording();
            if (melodyPadMode) StopMelodyPadRecording();
            beatSource.Stop();
            beatSource.time = 0f;
            CaptureCurrentBeatMusicFile();
            FinishBeatDocumentSave();
        }
        GUI.enabled = wasEnabled;
    }

    private bool DrawPlateTransportControl(Rect rect, bool selected,
        Color accent, string tooltip = null)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var face = new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .12f + (pressed ? 2f : 0f),
            rect.width * .76f, rect.height * .73f);

        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .22f : .12f);
            GUI.DrawTexture(new Rect(face.x - face.width * .12f, face.y - face.height * .18f,
                face.width * 1.24f, face.height * 1.36f), studioLampGlowTexture);
        }
        if (selected || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .78f : .52f);
            GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f, face.width - 4f, 1f), whiteTexture);
        }

        // Transport glyphs remain in the hardware art; captions are localized
        // at runtime over the language-neutral plate.
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect,
            string.IsNullOrEmpty(tooltip)
                ? GUIContent.none
                : new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawPlateCaptionControl(Rect rect, Rect firstLineRect, string firstLine,
        Rect secondLineRect, string secondLine, bool selected, Color accent)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .20f : .11f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
                rect.width * .80f, rect.height * .82f), studioLampGlowTexture);
        }
        GUI.color = interactive
            ? new Color(accent.r, accent.g, accent.b, .96f)
            : new Color(.36f, .34f, .40f);
        GUI.Label(new Rect(firstLineRect.x, firstLineRect.y + (pressed ? 2f : 0f),
            firstLineRect.width, firstLineRect.height), firstLine, beatHardwareSmallLabelStyle);
        GUI.Label(new Rect(secondLineRect.x, secondLineRect.y + (pressed ? 2f : 0f),
            secondLineRect.width, secondLineRect.height), secondLine, beatHardwareSmallLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawBeatLocalizedHardwareCaption(Rect rect, string label,
        Color textColor, int fontSize)
    {
        var captionStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = fontSize,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = textColor }
        };
        GUI.color = textColor;
        GUI.Label(rect, label, captionStyle);
        GUI.color = Color.white;
    }

    private void DrawPixelTransportGlyph(Rect rect, int glyph)
    {
        var unit = Mathf.Max(2f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 9f));
        var center = rect.center;
        if (glyph == 2)
        {
            GUI.DrawTexture(new Rect(center.x - unit * 2f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            GUI.DrawTexture(new Rect(center.x + unit * .75f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            return;
        }

        var pointsRight = glyph == 1;
        for (var column = 0; column < 5; column++)
        {
            // A triangle is tallest at its base and shortest at its tip.
            // PLAY points right; BACK points left.
            var logicalColumn = pointsRight ? 4 - column : column;
            var height = unit * (1f + logicalColumn);
            var x = center.x + (column - 2f) * unit;
            GUI.DrawTexture(new Rect(x, center.y - height * .5f, unit, height), whiteTexture);
        }
    }

    private bool DrawPlateKnobControl(Rect rect, Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .12f);
            GUI.DrawTexture(new Rect(rect.center.x - rect.width * .30f,
                rect.center.y - rect.width * .30f + (pressed ? 2f : 0f),
                rect.width * .60f, rect.width * .60f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = accent;
            GUI.DrawTexture(new Rect(rect.xMax - 13f, rect.y + 8f, 5f, 5f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawBeatModeTab(Rect rect, string label, bool selected)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.038f, .030f, .050f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.31f, .18f, .38f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(drawn.x + 16f, drawn.center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.66f, .63f, .71f);
        GUI.Label(new Rect(drawn.x + 28f, drawn.y + 6f, drawn.width - 42f, drawn.height - 12f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private bool DrawBeatHardwareButton(Rect rect, string label, bool selected)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));
        GUI.color = new Color(.012f, .008f, .025f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 5f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.18f, .16f, .29f)
            : selected ? new Color(.08f, .18f, .24f) : new Color(.070f, .060f, .125f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = selected ? beatIce : new Color(.40f, .29f, .50f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, 3f), whiteTexture);
        GUI.color = new Color(.65f, .53f, .72f, .45f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 6f, 2f, drawn.height - 10f), whiteTexture);
        GUI.color = selected ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 10f, drawn.y + 11f, 6f, 6f), whiteTexture);
        GUI.color = interactive ? new Color(.93f, .90f, .96f) : new Color(.38f, .37f, .42f);
        GUI.Label(new Rect(drawn.x + 20f, drawn.y + 7f, drawn.width - 30f, drawn.height - 14f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private string BeatDrumDisplayName(int track)
    {
        return Loc(track == 0 ? "beat.drum.kick" :
            track == 1 ? "beat.drum.snare" : "beat.drum.hihat");
    }

    private void DrawBeatDrumHeaderLabels()
    {
        var labelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Normal,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = Color.white }
        };
        for (var track = 0; track < 3; track++)
        {
            var x = track == 0 ? 104f : track == 1 ? 310f : 530f;
            var label = BeatPlateRect(x, 317f, 110f, 34f);
            // Cover only the baked English letters with an unlettered piece
            // of the same rail. Preserve the drum icons and border artwork.
            DrawBeatPlateCrop(label, new Rect(700f, 317f, 110f, 34f));
            GUI.color = Color.white;
            GUI.Label(label, BeatDrumDisplayName(track), labelStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawBeatDrumRack(Rect rack)
    {
        DrawBeatDrumHeaderLabels();
        var visibleTracks = new[] { 0, 1, 2 };
        const float padStartSourceX = 99f;
        const float padPitchSource = 52.8f;
        const float padWidthSource = 44f;
        const float padHeightSource = 61f;
        var gridX = BeatPlateRect(padStartSourceX, 0f, 0f, 0f).x;
        var stepPitch = BeatPlateRect(0f, 0f, padPitchSource, 0f).width;
        var stepWidth = BeatPlateRect(0f, 0f, padWidthSource, 0f).width;
        var rowCenters = new[] { 451f, 562f, 675f };

        // The approved concept contains a sample pattern. Repaint every pad
        // from one inactive key before applying the real runtime state so the
        // background can never imply a note the player did not place.
        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var rowCenterSource = rowCenters[shownRow];

            // The baked active keys cast colored light several pixels outside
            // their own key faces. Clear the complete row first; repainting
            // only each 44 px key left purple/cyan remnants in the gaps.
            var rowBand = BeatPlateRect(
                padStartSourceX - 5f,
                rowCenterSource - padHeightSource * .5f - 6f,
                padPitchSource * 15f + padWidthSource + 10f,
                padHeightSource + 12f);
            GUI.color = new Color(.006f, .010f, .016f, .99f);
            GUI.DrawTexture(rowBand, whiteTexture);
            GUI.color = Color.white;
        }

        // Draw one continuous transport cursor behind the physical keys. It
        // remains visible in the row gaps, while the keys themselves mask it
        // so cyan never appears to bleed through active notes.
        var playheadX = gridX + currentBeatStep * stepPitch + stepWidth * .5f;
        var playheadTop = BeatPlateRect(0f,
            rowCenters[0] - padHeightSource * .5f - 12f, 0f, 0f).y;
        var playheadBottom = BeatPlateRect(0f,
            rowCenters[2] + padHeightSource * .5f + 12f, 0f, 0f).y;
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .66f);
        GUI.DrawTexture(new Rect(Mathf.Round(playheadX) - 1f, playheadTop,
            2f, playheadBottom - playheadTop), whiteTexture);
        GUI.DrawTexture(new Rect(Mathf.Round(playheadX) - 5f,
            playheadTop - 2f, 10f, 3f), whiteTexture);
        GUI.color = Color.white;

        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var rowCenterSource = rowCenters[shownRow];
            for (var step = 0; step < 16; step++)
            {
                var physicalPad = BeatPlateRect(
                    padStartSourceX + step * padPitchSource,
                    rowCenterSource - padHeightSource * .5f,
                    padWidthSource, padHeightSource);
                DrawBeatPlateCrop(physicalPad,
                    new Rect(153f, 421f, 44f, 61f));
            }
        }

        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var track = visibleTracks[shownRow];
            var accent = track == 2 ? beatIce : beatRose;

            for (var step = 0; step < 16; step++)
            {
                var cell = new Rect(gridX + step * stepPitch,
                    BeatPlateRect(0f, rowCenters[shownRow] - padHeightSource * .5f, 0f, 0f).y,
                    stepWidth, BeatPlateRect(0f, 0f, 0f, padHeightSource).height);
                if (tutorialRunActive && track == 0 && step == 1)
                    tutorialBeatKickRect = TutorialContentRect(cell);
                if (!DrawPlateStepButton(cell, pattern[track, step],
                        step == currentBeatStep, accent,
                        $"{trackNames[track]} · 第 {step + 1} 格"))
                {
                    // Drum coach: pulse-ring the cell the boss is pointing
                    // at so suggestions are immediately locatable.
                    if (track == drumCoachTrack && step == drumCoachStep &&
                        Time.unscaledTime < drumCoachHintUntil)
                    {
                        var pulse = .55f + .45f * Mathf.Abs(
                            Mathf.Sin(Time.unscaledTime * 4.5f));
                        GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
                        DrawOutline(new Rect(cell.x - 2f, cell.y - 2f,
                            cell.width + 4f, cell.height + 4f), 2f);
                        GUI.color = Color.white;
                    }
                    continue;
                }
                pattern[track, step] = !pattern[track, step];
                if (tutorialRunActive)
                    tutorialBeatEdited = true;
                padFlashUntil[track] = Time.unscaledTime + .28f;
                var editAction = pattern[track, step]
                    ? SettingsText("已添加", "ADDED")
                    : SettingsText("已移除", "REMOVED");
                RebuildBeat(step);
                OnBeatPatternEdited(track, step, pattern[track, step]);
                status = SettingsText(
                    $"{trackNames[track]} {editAction}：第 {step + 1} 格",
                    $"{trackNames[track]} {editAction}: STEP {step + 1}");
            }
            DrawPlateVolumeControl(shownRow, track);
        }
    }

    private void DrawBeatKeyboardLegend()
    {
        var bar = BeatPlateRect(132f, 268f, 900f, 38f);
        GUI.color = new Color(.004f, .006f, .014f, .72f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .28f);
        GUI.DrawTexture(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f),
            whiteTexture);

        var keys = new[] { "J", "K", "L" };
        var colors = new[] { beatRose, beatLavender, beatIce };
        for (var index = 0; index < keys.Length; index++)
        {
            var item = BeatPlateRect(151f + index * 287f, 271f, 245f, 31f);
            var key = new Rect(item.x, item.y, item.height, item.height);
            GUI.color = new Color(.040f, .032f, .070f, .96f);
            GUI.DrawTexture(key, whiteTexture);
            GUI.color = colors[index];
            GUI.DrawTexture(new Rect(key.x + 2f, key.y + 2f,
                key.width - 4f, 2f), whiteTexture);
            GUI.DrawTexture(new Rect(key.x + 2f, key.y + 2f,
                2f, key.height - 4f), whiteTexture);

            var keyStyle = new GUIStyle(beatButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = Color.white;
            GUI.Label(key, keys[index], keyStyle);

            var soundStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(key.xMax + 9f, item.y,
                item.width - key.width - 9f, item.height),
                BeatDrumDisplayName(index), soundStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawBeatDrumCutIn()
    {
        // Asset imports can finish after Play Mode has already initialized.
        // Retry here so a temporarily missing Resources entry cannot disable
        // J/K/L cut-ins for the remainder of the session.
        if (beatDrumCutInTexture == null)
        {
            beatDrumCutInTexture = LoadBundledTexture("UI/BeatDrumCutIn");
            if (beatDrumCutInTexture != null)
                ConfigureBundledTexture(beatDrumCutInTexture);
        }
        if (beatDrumCutInTexture == null ||
            float.IsNegativeInfinity(beatDrumCutInLastHitAt))
            return;

        var now = Time.unscaledTime;
        var idleAge = now - beatDrumCutInLastHitAt;
        if (idleAge >= BeatDrumCutInHoldSeconds + BeatDrumCutInFadeSeconds)
            return;

        var fadeIn = Mathf.Clamp01((now - beatDrumCutInShownAt) / .12f);
        var fadeOut = idleAge <= BeatDrumCutInHoldSeconds
            ? 1f
            : 1f - Mathf.Clamp01((idleAge - BeatDrumCutInHoldSeconds) /
                                 BeatDrumCutInFadeSeconds);
        var visibility = Mathf.SmoothStep(0f, 1f, fadeIn) *
                         Mathf.SmoothStep(0f, 1f, fadeOut);
        if (visibility <= .001f) return;

        // Keep the temporary drum rack below the boss feedback strip and above
        // the transport row. The previous 980x602 panel started at y=176 and
        // covered most of the boss dialogue whenever J/K/L was pressed.
        var panel = BeatPlateRect(110f, 278f, 800f, 492f);
        var entrance = 1f - Mathf.SmoothStep(0f, 1f, fadeIn);
        panel.x -= entrance * 24f;

        var lastImpactAge = beatDrumCutInLastTrack >= 0
            ? now - beatDrumImpactStartedAt[beatDrumCutInLastTrack]
            : BeatDrumImpactSeconds;
        if (lastImpactAge >= 0f && lastImpactAge < BeatDrumImpactSeconds)
        {
            var shake = 1f - lastImpactAge / BeatDrumImpactSeconds;
            panel.x += Mathf.Sin(lastImpactAge * 104f +
                                 beatDrumCutInLastTrack * 1.7f) * 2.2f * shake;
            panel.y += Mathf.Cos(lastImpactAge * 86f +
                                 beatDrumCutInLastTrack * 2.1f) * 1.35f * shake;
        }

        GUI.color = new Color(1f, 1f, 1f, visibility);
        GUI.DrawTexture(panel, beatDrumCutInTexture,
            ScaleMode.StretchToFill, true);

        for (var track = 0; track < 3; track++)
            DrawBeatDrumPadImpact(panel, track, visibility, now);

        DrawBeatDrumCutInMeters(panel, visibility, now);
        GUI.color = Color.white;
    }

    private void DrawBeatDrumPadImpact(Rect panel, int track,
        float visibility, float now)
    {
        var age = now - beatDrumImpactStartedAt[track];
        if (age < 0f || age >= BeatDrumImpactSeconds) return;

        var progress = Mathf.Clamp01(age / BeatDrumImpactSeconds);
        var strength = 1f - progress;
        var press = Mathf.Sin(progress * Mathf.PI);
        var source = BeatDrumPadSourceRect(track);
        var destination = BeatDrumSourceToPanelRect(panel, source);
        var pressed = new Rect(
            destination.x - destination.width * .008f * press,
            destination.y + destination.height * .030f * press,
            destination.width * (1f + .016f * press),
            destination.height * (1f - .045f * press));
        var uv = BeatDrumSourceUv(source);

        GUI.color = new Color(1f, 1f, 1f, visibility);
        GUI.DrawTextureWithTexCoords(pressed, beatDrumCutInTexture, uv, true);

        var color = track == 0 ? beatRose : track == 1 ? beatIce : acid;
        if (studioLampGlowTexture != null)
        {
            var glow = new Rect(
                pressed.x + pressed.width * .12f,
                pressed.y + pressed.height * .16f,
                pressed.width * .76f,
                pressed.height * .68f);
            GUI.color = new Color(color.r, color.g, color.b,
                visibility * strength * .28f);
            GUI.DrawTexture(glow, studioLampGlowTexture,
                ScaleMode.StretchToFill, true);
        }

        DrawBeatDrumImpactRing(pressed, color, progress,
            visibility * strength);
    }

    private static Rect BeatDrumPadSourceRect(int track)
    {
        // BeatDrumCutInV2 uses a flatter, front-facing pixel hardware layout.
        // Keep each crop around its complete physical pad so the impact press
        // reads as a mechanical hit without moving neighboring controls.
        if (track == 1) return new Rect(188f, 205f, 430f, 350f);
        if (track == 2) return new Rect(1080f, 245f, 305f, 430f);
        return new Rect(480f, 385f, 600f, 525f);
    }

    private Rect BeatDrumSourceToPanelRect(Rect panel, Rect source)
    {
        return new Rect(
            panel.x + source.x / beatDrumCutInTexture.width * panel.width,
            panel.y + source.y / beatDrumCutInTexture.height * panel.height,
            source.width / beatDrumCutInTexture.width * panel.width,
            source.height / beatDrumCutInTexture.height * panel.height);
    }

    private Rect BeatDrumSourceUv(Rect source)
    {
        return new Rect(
            source.x / beatDrumCutInTexture.width,
            1f - (source.y + source.height) / beatDrumCutInTexture.height,
            source.width / beatDrumCutInTexture.width,
            source.height / beatDrumCutInTexture.height);
    }

    private void DrawBeatDrumImpactRing(Rect pad, Color color,
        float progress, float alpha)
    {
        const int segmentCount = 18;
        var center = new Vector2(pad.center.x,
            pad.y + pad.height * (progress < .45f ? .53f : .50f));
        var expansion = Mathf.Lerp(.34f, .58f, progress);
        var radiusX = pad.width * expansion;
        var radiusY = pad.height * expansion * .62f;
        var segmentLength = Mathf.Max(4f, pad.width * .055f);
        var savedMatrix = GUI.matrix;
        GUI.color = new Color(color.r, color.g, color.b,
            alpha * (1f - progress) * .80f);
        for (var segment = 0; segment < segmentCount; segment++)
        {
            var angle = segment / (float)segmentCount * Mathf.PI * 2f;
            var point = new Vector2(
                center.x + Mathf.Cos(angle) * radiusX,
                center.y + Mathf.Sin(angle) * radiusY);
            GUI.matrix = savedMatrix;
            GUIUtility.RotateAroundPivot(angle * Mathf.Rad2Deg + 90f, point);
            GUI.DrawTexture(new Rect(point.x - segmentLength * .5f,
                point.y - 1f, segmentLength, 2f), whiteTexture);
        }
        GUI.matrix = savedMatrix;
    }

    private void DrawBeatDrumCutInMeters(Rect panel, float visibility,
        float now)
    {
        if (beatDrumCutInLastTrack < 0) return;
        var age = now - beatDrumImpactStartedAt[beatDrumCutInLastTrack];
        var strength = age >= 0f && age < BeatDrumImpactSeconds
            ? 1f - age / BeatDrumImpactSeconds
            : 0f;

        // Give the live level display its own recessed hardware module. The
        // previous loose LED strips read like a decal pasted onto a drum pad.
        var module = new Rect(panel.x + panel.width * .448f,
            panel.y + panel.height * .142f,
            panel.width * .079f, panel.height * .213f);
        GUI.color = new Color(0f, 0f, 0f, visibility * .72f);
        GUI.DrawTexture(new Rect(module.x + 3f, module.y + 4f,
            module.width, module.height), whiteTexture);
        GUI.color = new Color(.075f, .065f, .115f, visibility);
        GUI.DrawTexture(module, whiteTexture);
        GUI.color = new Color(.010f, .014f, .026f, visibility);
        GUI.DrawTexture(new Rect(module.x + 3f, module.y + 3f,
            module.width - 6f, module.height - 6f), whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, visibility * .56f);
        DrawOutline(module, 1f);

        var screwSize = Mathf.Max(2f, panel.width * .003f);
        GUI.color = new Color(.30f, .27f, .38f, visibility);
        GUI.DrawTexture(new Rect(module.x + 4f, module.y + 4f,
            screwSize, screwSize), whiteTexture);
        GUI.DrawTexture(new Rect(module.xMax - 4f - screwSize,
            module.y + 4f, screwSize, screwSize), whiteTexture);
        GUI.DrawTexture(new Rect(module.x + 4f,
            module.yMax - 4f - screwSize, screwSize, screwSize), whiteTexture);
        GUI.DrawTexture(new Rect(module.xMax - 4f - screwSize,
            module.yMax - 4f - screwSize, screwSize, screwSize), whiteTexture);

        var meterTitleStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 7,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        GUI.color = new Color(.66f, .84f, .90f, visibility * .78f);
        GUI.Label(new Rect(module.x + 5f, module.y + 5f,
            module.width - 10f, 13f), "LEVEL", meterTitleStyle);

        var meterArea = new Rect(module.x + module.width * .22f,
            module.y + module.height * .25f,
            module.width * .56f, module.height * .60f);
        var columns = 2;
        var segments = 7;
        var gap = Mathf.Max(1f, meterArea.height * .018f);
        var segmentHeight = (meterArea.height - gap * (segments - 1)) / segments;
        var columnWidth = meterArea.width * .32f;
        for (var column = 0; column < columns; column++)
        {
            var lit = strength > 0f
                ? Mathf.Clamp(Mathf.CeilToInt(
                    (strength * .76f + .14f + column * .06f) * segments),
                    1, segments)
                : 0;
            for (var segment = 0; segment < segments; segment++)
            {
                var segmentRect = new Rect(
                    meterArea.x + column * meterArea.width * .56f,
                    meterArea.yMax - (segment + 1) * segmentHeight - segment * gap,
                    columnWidth, segmentHeight);
                GUI.color = segment < lit
                    ? new Color(
                        segment >= 5 ? beatRose.r : segment >= 3 ? acid.r : beatIce.r,
                        segment >= 5 ? beatRose.g : segment >= 3 ? acid.g : beatIce.g,
                        segment >= 5 ? beatRose.b : segment >= 3 ? acid.b : beatIce.b,
                        visibility * (.42f + strength * .52f))
                    : new Color(.11f, .10f, .17f, visibility * .72f);
                GUI.DrawTexture(segmentRect, whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawBeatMelodyCutIn()
    {
        if (beatMelodyCutInTexture == null)
        {
            beatMelodyCutInTexture = LoadBundledTexture("UI/BeatMelodyCutIn");
            if (beatMelodyCutInTexture != null)
                ConfigureBundledTexture(beatMelodyCutInTexture);
        }
        if (beatMelodyCutInTexture == null ||
            float.IsNegativeInfinity(beatMelodyCutInLastHitAt))
            return;

        var now = Time.unscaledTime;
        var idleAge = now - beatMelodyCutInLastHitAt;
        if (idleAge >= BeatMelodyCutInHoldSeconds +
            BeatMelodyCutInFadeSeconds)
            return;

        var fadeIn = Mathf.Clamp01((now - beatMelodyCutInShownAt) / .11f);
        var fadeOut = idleAge <= BeatMelodyCutInHoldSeconds
            ? 1f
            : 1f - Mathf.Clamp01((idleAge - BeatMelodyCutInHoldSeconds) /
                                 BeatMelodyCutInFadeSeconds);
        var visibility = Mathf.SmoothStep(0f, 1f, fadeIn) *
                         Mathf.SmoothStep(0f, 1f, fadeOut);
        if (visibility <= .001f) return;

        var panel = BeatPlateRect(1015f, 360f, 640f, 366f);
        var entrance = 1f - Mathf.SmoothStep(0f, 1f, fadeIn);
        panel.x += entrance * 24f;
        var lastAge = beatMelodyCutInLastPitch >= 0
            ? now - beatMelodyImpactStartedAt[beatMelodyCutInLastPitch]
            : BeatMelodyImpactSeconds;
        if (lastAge >= 0f && lastAge < BeatMelodyImpactSeconds)
        {
            var shake = 1f - lastAge / BeatMelodyImpactSeconds;
            panel.x += Mathf.Sin(lastAge * 92f) * 1.25f * shake;
            panel.y += Mathf.Cos(lastAge * 79f) * .8f * shake;
        }

        GUI.color = new Color(1f, 1f, 1f, visibility);
        GUI.DrawTexture(panel, beatMelodyCutInTexture,
            ScaleMode.StretchToFill, true);

        for (var pitch = 0; pitch < 5; pitch++)
            DrawBeatMelodyPadImpact(panel, pitch, visibility, now);
        DrawBeatMelodyCutInDisplay(panel, visibility, now);
        GUI.color = Color.white;
    }

    private void DrawBeatMelodyPadImpact(Rect panel, int pitch,
        float visibility, float now)
    {
        var age = now - beatMelodyImpactStartedAt[pitch];
        if (age < 0f || age >= BeatMelodyImpactSeconds) return;

        var progress = Mathf.Clamp01(age / BeatMelodyImpactSeconds);
        var press = Mathf.Sin(progress * Mathf.PI);
        var strength = 1f - progress;
        var source = BeatMelodyPadSourceRect(pitch);
        var destination = BeatMelodySourceToPanelRect(panel, source);
        var pressed = new Rect(
            destination.x + destination.width * .012f * press,
            destination.y + destination.height * .032f * press,
            destination.width * (1f - .024f * press),
            destination.height * (1f - .048f * press));
        var uv = BeatMelodySourceUv(source);

        GUI.color = new Color(1f, 1f, 1f, visibility);
        GUI.DrawTextureWithTexCoords(pressed, beatMelodyCutInTexture, uv, true);

        var color = BeatMelodyPadAccent(pitch);
        if (studioLampGlowTexture != null)
        {
            GUI.color = new Color(color.r, color.g, color.b,
                visibility * strength * .30f);
            GUI.DrawTexture(new Rect(
                    pressed.x + pressed.width * .10f,
                    pressed.y + pressed.height * .10f,
                    pressed.width * .80f, pressed.height * .80f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }
        GUI.color = new Color(color.r, color.g, color.b,
            visibility * (.45f + strength * .42f));
        GUI.DrawTexture(new Rect(pressed.x + pressed.width * .16f,
            pressed.y + pressed.height * .16f,
            pressed.width * .68f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(pressed.x + pressed.width * .16f,
            pressed.yMax - pressed.height * .15f,
            pressed.width * .68f, 2f), whiteTexture);
    }

    private static Rect BeatMelodyPadSourceRect(int pitch)
    {
        return new Rect(164f + Mathf.Clamp(pitch, 0, 4) * 266f,
            524f, 260f, 270f);
    }

    private Rect BeatMelodySourceToPanelRect(Rect panel, Rect source)
    {
        return new Rect(
            panel.x + source.x / beatMelodyCutInTexture.width * panel.width,
            panel.y + source.y / beatMelodyCutInTexture.height * panel.height,
            source.width / beatMelodyCutInTexture.width * panel.width,
            source.height / beatMelodyCutInTexture.height * panel.height);
    }

    private Rect BeatMelodySourceUv(Rect source)
    {
        return new Rect(
            source.x / beatMelodyCutInTexture.width,
            1f - (source.y + source.height) / beatMelodyCutInTexture.height,
            source.width / beatMelodyCutInTexture.width,
            source.height / beatMelodyCutInTexture.height);
    }

    private Color BeatMelodyPadAccent(int pitch)
    {
        switch (Mathf.Clamp(pitch, 0, 4))
        {
            case 0: return new Color(.68f, .18f, .92f);
            case 1: return beatLavender;
            case 2: return beatRose;
            case 3: return new Color(.28f, .62f, 1f);
            default: return beatIce;
        }
    }

    private void DrawBeatMelodyCutInDisplay(Rect panel, float visibility,
        float now)
    {
        var screen = BeatMelodySourceToPanelRect(panel,
            new Rect(585f, 132f, 485f, 258f));
        var face = new Rect(screen.x + screen.width * .08f,
            screen.y + screen.height * .12f,
            screen.width * .84f, screen.height * .76f);
        GUI.color = new Color(.003f, .008f, .014f, visibility * .88f);
        GUI.DrawTexture(face, whiteTexture);

        var headerStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 8,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero,
            clipping = TextClipping.Clip
        };
        var instrumentStyle = new GUIStyle(headerStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        var padStyle = new GUIStyle(headerStyle)
        {
            alignment = TextAnchor.MiddleRight
        };
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            visibility * .84f);
        GUI.Label(new Rect(face.x + 8f, face.y + 3f,
            face.width * .48f, 15f), "MELODY // LIVE", headerStyle);
        GUI.Label(new Rect(face.x + face.width * .45f, face.y + 3f,
            face.width * .55f - 8f, 15f),
            $"PAD {beatMelodyCutInLastPitch + 1} // " +
            BeatMelodyPitchName(beatMelodyCutInLastPitch), padStyle);
        GUI.color = new Color(.93f, .88f, .97f, visibility);
        GUI.Label(new Rect(face.x + 8f, face.y + 18f,
            face.width - 16f, 22f), MelodyInstrumentPanelName(),
            instrumentStyle);

        var waveform = new Rect(face.x + 10f, face.yMax - 22f,
            face.width - 20f, 13f);
        var bars = 19;
        var barWidth = Mathf.Max(1f, waveform.width / bars - 2f);
        var color = BeatMelodyPadAccent(
            Mathf.Clamp(beatMelodyCutInLastPitch, 0, 4));
        for (var bar = 0; bar < bars; bar++)
        {
            var wave = .24f + .76f * Mathf.Abs(Mathf.Sin(
                now * 9f + bar * .72f + beatMelodyCutInLastPitch));
            var height = Mathf.Max(1f, waveform.height * wave *
                Mathf.Clamp01(.28f + melodyPadInputLevel));
            GUI.color = new Color(color.r, color.g, color.b,
                visibility * (.38f + wave * .48f));
            GUI.DrawTexture(new Rect(waveform.x + bar * waveform.width / bars,
                waveform.center.y - height * .5f, barWidth, height),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawBeatTrackIcon(Rect destination, int iconIndex)
    {
        if (beatTrackIconsTexture == null) return;
        var clamped = Mathf.Clamp(iconIndex, 0, 2);
        Rect sourcePixels;
        switch (clamped)
        {
            case 1:
                sourcePixels = new Rect(801f, 207f, 430f, 352f);
                break;
            case 2:
                sourcePixels = new Rect(1417f, 195f, 430f, 371f);
                break;
            default:
                sourcePixels = new Rect(193f, 206f, 369f, 349f);
                break;
        }
        var uv = new Rect(
            sourcePixels.x / beatTrackIconsTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatTrackIconsTexture.height,
            sourcePixels.width / beatTrackIconsTexture.width,
            sourcePixels.height / beatTrackIconsTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatTrackIconsTexture, uv, true);
    }

    private void DrawBeatPlateCrop(Rect destination, Rect sourcePixels)
    {
        if (beatHardwarePlateTexture == null) return;
        var uv = new Rect(
            sourcePixels.x / beatHardwarePlateTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatHardwarePlateTexture.height,
            sourcePixels.width / beatHardwarePlateTexture.width,
            sourcePixels.height / beatHardwarePlateTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatHardwarePlateTexture, uv, true);
    }

    private bool DrawPlateStepButton(Rect rect, bool active, bool playhead,
        Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var inset = new Rect(rect.x + 5f, rect.y + 6f + (pressed ? 2f : 0f),
            rect.width - 10f, rect.height - 13f);

        if (hovered && !active)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .14f);
            GUI.DrawTexture(inset, whiteTexture);
        }
        if (active)
        {
            if (studioLampGlowTexture != null)
            {
                GUI.color = new Color(accent.r, accent.g, accent.b, .34f);
                GUI.DrawTexture(new Rect(inset.center.x - rect.width * .66f,
                    inset.center.y - rect.width * .66f, rect.width * 1.32f, rect.width * 1.32f),
                    studioLampGlowTexture);
            }
            GUI.color = new Color(accent.r, accent.g, accent.b, .10f);
            GUI.DrawTexture(new Rect(inset.x + 2f, inset.y + 2f, inset.width - 4f, inset.height - 4f),
                whiteTexture);
            GUI.color = new Color(accent.r, accent.g, accent.b, .70f);
            GUI.DrawTexture(new Rect(inset.center.x - 5f, inset.center.y - 7f, 10f, 14f), whiteTexture);
            GUI.color = Color.Lerp(accent, Color.white, .72f);
            GUI.DrawTexture(new Rect(inset.center.x - 2f, inset.center.y - 5f, 4f, 8f), whiteTexture);
        }
        if (playhead)
        {
            // Keep the playback cursor contained inside the physical key.
            // A full-height line read as cyan leaking through the chassis and
            // continued across the gaps between drum rows.
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .78f);
            GUI.DrawTexture(new Rect(inset.center.x - 5f, inset.yMax - 2f,
                10f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawPlateVolumeControl(int shownRow, int track)
    {
        // These three generated modules are not spaced at the old drum-row
        // pitch. Address every LCD and button by its measured source pixels;
        // deriving them from the former knob centers caused a different
        // vertical error on every row.
        var moduleY = new[] { 379f, 496f, 613f };
        var fieldY = new[] { 407f, 524f, 641f };
        var buttonY = new[] { 448f, 565f, 682f };
        shownRow = Mathf.Clamp(shownRow, 0, 2);
        DrawBakedVolumeInputControl(
            BeatPlateRect(925f, moduleY[shownRow], 78f, 105f),
            BeatPlateRect(934f, fieldY[shownRow], 61f, 38f),
            BeatPlateRect(928f, buttonY[shownRow], 33f, 31f),
            BeatPlateRect(970f, buttonY[shownRow], 33f, 31f),
            track);
    }

    private static float VolumeKnobAngle(float normalized)
    {
        // Standard 270° knob path: lower-left -> top -> lower-right.
        return Mathf.Lerp(2.35f, 7.07f, Mathf.Clamp01(normalized));
    }

    private static string BeatTrackRole(int track)
    {
        switch (track)
        {
            case 0: return "PUNCH";
            case 1: return "BACKBEAT";
            case 2: return "MOTION";
            case 4: return "LOW END";
            default: return "TONE";
        }
    }

    private bool DrawBeatStepButton(Rect rect, bool active, bool playhead, bool downbeat, string tooltip)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));

        GUI.color = new Color(.006f, .005f, .015f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 4f, drawn.width, drawn.height), whiteTexture);
        GUI.color = playhead ? beatIceSoft :
            downbeat ? new Color(.31f, .22f, .39f) : new Color(.18f, .14f, .25f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = active
            ? new Color(.095f, .25f, .31f)
            : hovered ? new Color(.13f, .11f, .20f) : new Color(.040f, .042f, .080f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f,
            drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = active ? new Color(beatIce.r, beatIce.g, beatIce.b, .22f) :
            new Color(.58f, .45f, .68f, .20f);
        GUI.DrawTexture(new Rect(drawn.x + 5f, drawn.y + 5f,
            drawn.width - 10f, 2f), whiteTexture);
        if (active)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
            GUI.DrawTexture(new Rect(drawn.center.x - 9f, drawn.center.y - 9f, 18f, 18f), whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.center.x - 5f, drawn.center.y - 5f, 10f, 10f), whiteTexture);
            GUI.color = new Color(.92f, 1f, 1f);
            GUI.DrawTexture(new Rect(drawn.center.x - 2f, drawn.center.y - 3f, 4f, 4f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y, drawn.width - 4f, 2f), whiteTexture);
            GUI.DrawTexture(new Rect(drawn.x, drawn.y + 2f, 2f, drawn.height - 4f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawBeatVolumeKnob(Rect rect, int track)
    {
        var input = Event.current;
        if (GUI.enabled && rect.Contains(input.mousePosition) &&
            (input.type == EventType.MouseDown || input.type == EventType.MouseDrag) &&
            input.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01(1f - (input.mousePosition.y - rect.y) / rect.height) * 1.8f;
            trackMixDirty = true;
            input.Use();
        }
        if (GUI.enabled && rect.Contains(input.mousePosition)) UseHandCursor(rect);

        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var size = Mathf.Min(28f, rect.height - 16f);
        var knob = new Rect(rect.center.x - size * .5f, rect.y + 1f, size, size);
        GUI.color = new Color(.015f, .012f, .030f);
        GUI.DrawTexture(new Rect(knob.x - 4f, knob.y - 4f, knob.width + 8f, knob.height + 8f), whiteTexture);
        GUI.color = new Color(.31f, .22f, .39f);
        GUI.DrawTexture(new Rect(knob.x - 2f, knob.y - 2f, knob.width + 4f, knob.height + 4f), whiteTexture);
        GUI.color = new Color(.055f, .055f, .11f);
        GUI.DrawTexture(knob, whiteTexture);
        var angle = VolumeKnobAngle(normalized);
        var markerX = knob.center.x + Mathf.Cos(angle) * (knob.width * .34f);
        var markerY = knob.center.y + Mathf.Sin(angle) * (knob.height * .34f);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(Mathf.Round(markerX) - 2f, Mathf.Round(markerY) - 2f, 4f, 4f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x, rect.yMax - 16f, rect.width, 16f),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatVolumeSlider(Rect rect, int track)
    {
        var rail = new Rect(rect.x, rect.center.y - 3f, rect.width - 38f, 6f);
        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var currentEvent = Event.current;
        if (rect.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag) &&
            currentEvent.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01((currentEvent.mousePosition.x - rail.x) / rail.width) * 1.8f;
            normalized = trackVolumes[track] / 1.8f;
            trackMixDirty = true;
            currentEvent.Use();
        }
        if (rect.Contains(currentEvent.mousePosition)) UseHandCursor(rect);

        GUI.color = new Color(.015f, .012f, .020f);
        GUI.DrawTexture(new Rect(rail.x - 2f, rail.y - 2f, rail.width + 4f, rail.height + 4f), whiteTexture);
        GUI.color = new Color(.20f, .11f, .25f);
        GUI.DrawTexture(rail, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rail.x, rail.y, rail.width * normalized, rail.height), whiteTexture);
        var knobX = rail.x + rail.width * normalized - 5f;
        GUI.color = new Color(.48f, .31f, .55f);
        GUI.DrawTexture(new Rect(knobX, rail.y - 6f, 10f, 18f), whiteTexture);
        GUI.color = new Color(.91f, .87f, .94f);
        GUI.DrawTexture(new Rect(knobX + 2f, rail.y - 4f, 6f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rail.xMax + 7f, rect.y, 35f, rect.height),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatPlayhead()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(Loc("beat.timeline.time"), smallStyle,
            GUILayout.Width(112), GUILayout.Height(24));
        for (var step = 0; step < 16; step++)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = step == currentBeatStep
                ? beatColors[beatIndex]
                : (step % 4 == 0 ? new Color(.38f, .30f, .48f) : new Color(.13f, .12f, .17f));
            var marker = step % 4 == 0 ? LocFormat("beat.timeline.beat", step + 1) :
                step % 4 == 2 ? "&" : "·";
            GUILayout.Label(new GUIContent(step == currentBeatStep ? "▼" : marker,
                    LocFormat("beat.timeline.marker", step + 1)),
                tagStyle, GUILayout.Width(42), GUILayout.Height(24));
            GUI.backgroundColor = old;
        }
        GUILayout.Label(Loc("beat.timeline.volume"), smallStyle,
            GUILayout.Width(120), GUILayout.Height(24));
        GUILayout.EndHorizontal();
        GUILayout.Space(5);
    }

    private string MelodyPitchRowLabel(int row)
    {
        switch (row)
        {
            case 0: return Loc("beat.pitch.airy.label");
            case 1: return Loc("beat.pitch.bright.label");
            case 2: return Loc("beat.pitch.steady.label");
            case 3: return Loc("beat.pitch.dark.label");
            default: return Loc("beat.pitch.deep.label");
        }
    }

    // Coach overlay: marks the ONE grid target the boss is talking about.
    // Visual only — the player still makes the edit themselves. Cleared on
    // any melody edit or when the hint times out.
    private void DrawMelodyCoachOverlay(Rect grid, float cellWidth,
        float rowHeight)
    {
        var hint = melodyCoachHint;
        if (hint == null || Time.unscaledTime >= melodyCoachHintUntil) return;

        Rect NoteRect(int pitch, int step, int length) => new Rect(
            grid.x + step * cellWidth + 2f,
            grid.y + (4 - pitch) * rowHeight + rowHeight * .34f,
            Mathf.Max(5f, Mathf.Min(length, 16 - step) * cellWidth - 4f),
            Mathf.Max(7f, rowHeight * .32f));

        var centerStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var pulse = .55f + .45f * Mathf.Abs(
            Mathf.Sin(Time.unscaledTime * 4.5f));

        switch (hint.action)
        {
            case MelodyCoachAction.Remove:
            {
                var target = NoteRect(hint.pitch, hint.step, hint.length);
                GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
                    pulse);
                DrawOutline(target, 2f);
                GUI.Label(target, "×", centerStyle);
                break;
            }
            case MelodyCoachAction.Add:
            {
                var ghost = NoteRect(hint.pitch, hint.step, hint.length);
                GUI.color = new Color(acid.r, acid.g, acid.b,
                    .22f + .12f * pulse);
                GUI.DrawTexture(ghost, whiteTexture);
                GUI.color = new Color(acid.r, acid.g, acid.b, .75f);
                DrawOutline(ghost, 1f);
                GUI.Label(ghost, "+", centerStyle);
                break;
            }
            case MelodyCoachAction.MovePitch:
            {
                var fromLength = Mathf.Max(1,
                    melodyLaneLengths[hint.fromPitch, hint.step]);
                var source = NoteRect(hint.fromPitch, hint.step, fromLength);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, pulse);
                DrawOutline(source, 2f);
                var ghost = NoteRect(hint.pitch, hint.step, fromLength);
                GUI.color = new Color(acid.r, acid.g, acid.b,
                    .20f + .12f * pulse);
                GUI.DrawTexture(ghost, whiteTexture);
                GUI.color = new Color(acid.r, acid.g, acid.b, .75f);
                DrawOutline(ghost, 1f);
                GUI.Label(ghost, hint.pitch > hint.fromPitch ? "↑" : "↓",
                    centerStyle);
                break;
            }
            case MelodyCoachAction.Shorten:
            {
                var full = NoteRect(hint.pitch, hint.step,
                    melodyLaneLengths[hint.pitch, hint.step]);
                GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
                    pulse);
                DrawOutline(full, 2f);
                var edge = new Rect(full.xMax - 2f, full.y - 13f, 44f, 13f);
                GUI.Label(edge, $"← {melodyLaneLengths[hint.pitch, hint.step] - hint.length}",
                    centerStyle);
                break;
            }
            case MelodyCoachAction.Extend:
            {
                var full = NoteRect(hint.pitch, hint.step,
                    melodyLaneLengths[hint.pitch, hint.step]);
                GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
                DrawOutline(full, 2f);
                var edge = new Rect(full.xMax - 2f, full.y - 13f, 26f, 13f);
                GUI.Label(edge, "→", centerStyle);
                break;
            }
        }
        GUI.color = Color.white;
    }

    private void DrawMelodyRoll(Rect panel)    {
        var grid = BeatPlateRect(1128f, 343f, 499f, 367f);
        if (tutorialRunActive)
            tutorialMelodyGridRect = TutorialContentRect(grid);

        var cellWidth = grid.width / 16f;
        var rowHeight = grid.height / 5f;
        // The label column occupies the narrow framed strip immediately left of
        // the note grid (source X 1098..1166). Keep the label bounds identical
        // to that strip so longer words such as BRIGHT stay inside the frame.
        var labelColumn = BeatPlateRect(1040f, 343f, 88f, 367f);
        var pitchLabelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };

        // The generated concept contains a purple example note in the first
        // melody cell. Clear the baked demo state before drawing the runtime
        // grid so only notes actually entered by the player are visible.
        GUI.color = new Color(.004f, .010f, .016f, .98f);
        GUI.DrawTexture(grid, whiteTexture);
        GUI.color = Color.white;

        for (var row = 0; row < 5; row++)
        {
            var rowRect = new Rect(labelColumn.x, labelColumn.y + row * rowHeight,
                grid.xMax - labelColumn.x, rowHeight);
            var labelRect = new Rect(labelColumn.x + 2f,
                labelColumn.y + row * rowHeight + 2f,
                labelColumn.width - 4f, rowHeight - 4f);

            // V4's baked concept omitted the 4 and 3 on two pitch labels.
            // Clear only the label face and redraw all five rows from runtime
            // data so the numbering can never be clipped or inconsistent.
            GUI.color = new Color(.012f, .014f, .026f, .98f);
            GUI.DrawTexture(labelRect, whiteTexture);
            GUI.color = new Color(.78f, .56f, .92f, .96f);
            GUI.Label(labelRect, MelodyPitchRowLabel(row), pitchLabelStyle);
            var hovered = rowRect.Contains(Event.current.mousePosition);
            if (hovered)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .075f);
                GUI.DrawTexture(rowRect, whiteTexture);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.y, rowRect.width, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.yMax - 1f, rowRect.width, 1f), whiteTexture);
            }
            GUI.color = Color.white;
        }

        // The concept background groups the melody cells broadly. Paint the
        // real 16-step timing grid on top so note placement and hit testing
        // stay as precise as the drum sequencer.
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .20f);
        for (var step = 0; step <= 16; step++)
        {
            var x = Mathf.Round(grid.x + step * cellWidth);
            GUI.DrawTexture(new Rect(x, grid.y, 1f, grid.height),
                whiteTexture);
        }
        for (var row = 0; row <= 5; row++)
        {
            var y = Mathf.Round(grid.y + row * rowHeight);
            GUI.DrawTexture(new Rect(grid.x, y, grid.width, 1f),
                whiteTexture);
        }
        GUI.color = Color.white;

        DrawMelodyComputerNoise(grid, false);

        for (var pitch = 0; pitch < 5; pitch++)
        {
            for (var step = 0; step < 16; step++)
            {
                var noteLength = melodyLaneLengths[pitch, step];
                if (noteLength <= 0) continue;
                var row = 4 - pitch;
                var note = new Rect(
                    grid.x + step * cellWidth + 2f,
                    grid.y + row * rowHeight + rowHeight * .34f,
                    Mathf.Max(5f, Mathf.Min(noteLength, 16 - step) * cellWidth - 4f),
                    Mathf.Max(7f, rowHeight * .32f));
                GUI.color = new Color(0f, 0f, 0f, .62f);
                GUI.DrawTexture(new Rect(note.x + 2f, note.y + 3f,
                    note.width, note.height), whiteTexture);
                if (studioLampGlowTexture != null)
                {
                    GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .27f);
                    GUI.DrawTexture(new Rect(note.x - 8f, note.y - note.height,
                        note.width + 16f, note.height * 3f), studioLampGlowTexture);
                }
                GUI.color = new Color(.12f, .42f, .53f, .92f);
                GUI.DrawTexture(new Rect(note.x - 1f, note.y - 1f,
                    note.width + 2f, note.height + 2f), whiteTexture);
                var noteFlashing = Time.unscaledTime < melodyNoteFlashUntil &&
                                   step == melodyFeedbackStep &&
                                   pitch == melodyFeedbackPitch;
                GUI.color = noteFlashing
                    ? Color.white
                    : step == melodyDragStart && pitch == melodyDragPitch
                        ? new Color(.77f, 1f, 1f)
                        : new Color(.33f, .80f, .90f);
                GUI.DrawTexture(note, whiteTexture);
                GUI.color = new Color(.88f, 1f, 1f, .68f);
                GUI.DrawTexture(new Rect(note.x + 3f, note.y + 2f,
                    Mathf.Max(1f, note.width - 6f), 1f), whiteTexture);
            }
        }

        DrawMelodyCoachOverlay(grid, cellWidth, rowHeight);

        if (currentBeatStep >= 0)
        {
            var playheadX = grid.x + currentBeatStep * cellWidth;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .08f);
            GUI.DrawTexture(new Rect(playheadX - 3f, grid.y - 5f, 7f, grid.height + 10f), whiteTexture);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .70f);
            GUI.DrawTexture(new Rect(playheadX, grid.y - 5f, 1f, grid.height + 10f), whiteTexture);
        }
        DrawMelodyComputerNoise(grid, true);
        // Attribute deltas are shown exclusively in the header's Melody DNA
        // panel. Grid-local score banners blocked the cells the player was
        // trying to edit, especially when placing several notes quickly.
        GUI.color = Color.white;

        var currentEvent = Event.current;
        if (GUI.enabled && !melodyPadMode &&
            grid.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag))
        {
            var pointedStep = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.x - grid.x) / cellWidth), 0, 15);
            var pointedRow = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.y - grid.y) / rowHeight), 0, 4);
            var pointedPitch = 4 - pointedRow;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 1)
            {
                var existing = FindMelodyNoteAt(pointedStep, pointedPitch);
                if (existing >= 0)
                {
                    melodyLaneLengths[pointedPitch, existing] = 0;
                    RefreshPrimaryMelodyNote(existing);
                    RebuildBeat(existing);
                    OnMelodyPatternEdited(existing, pointedPitch, true);
                    status = SettingsText($"已删除第 {existing + 1} 格的旋律音符",
                        $"REMOVED MELODY NOTE ON STEP {existing + 1}");
                }
                currentEvent.Use();
            }
            else if (currentEvent.button == 0)
            {
                if (currentEvent.type == EventType.MouseDown)
                {
                    var existing = FindMelodyNoteAt(pointedStep, pointedPitch);
                    melodyDraggingExistingNote = existing >= 0;
                    if (melodyDraggingExistingNote)
                    {
                        melodyDragStart = existing;
                        melodyDragPitch = pointedPitch;
                        melodyDragPointerOffset = pointedStep - existing;
                        melodyDragFixedLength = Mathf.Max(1,
                            melodyLaneLengths[pointedPitch, existing]);
                    }
                    else
                    {
                        melodyDragStart = pointedStep;
                        melodyDragPitch = pointedPitch;
                        melodyDragPointerOffset = 0;
                        melodyDragFixedLength = 1;
                        melodyLaneLengths[pointedPitch, melodyDragStart] = 1;
                    }
                }
                if (melodyDragStart >= 0)
                {
                    if (melodyDraggingExistingNote)
                    {
                        var targetStart = Mathf.Clamp(
                            pointedStep - melodyDragPointerOffset,
                            0, 16 - melodyDragFixedLength);
                        var sameCell = targetStart == melodyDragStart &&
                                       pointedPitch == melodyDragPitch;
                        var targetFree = sameCell ||
                            melodyLaneLengths[pointedPitch, targetStart] <= 0;
                        if (!sameCell && targetFree)
                        {
                            var previousStart = melodyDragStart;
                            var previousPitch = melodyDragPitch;
                            melodyLaneLengths[previousPitch, previousStart] = 0;
                            RefreshPrimaryMelodyNote(previousStart);
                            melodyLaneLengths[pointedPitch, targetStart] =
                                melodyDragFixedLength;
                            melodyDragStart = targetStart;
                            melodyDragPitch = pointedPitch;
                            RefreshPrimaryMelodyNote(targetStart, pointedPitch);
                        }
                    }
                    else
                    {
                        if (melodyDragPitch != pointedPitch)
                        {
                            var previousLength =
                                melodyLaneLengths[melodyDragPitch, melodyDragStart];
                            melodyLaneLengths[melodyDragPitch, melodyDragStart] = 0;
                            melodyLaneLengths[pointedPitch, melodyDragStart] =
                                Mathf.Max(1, previousLength);
                            melodyDragPitch = pointedPitch;
                        }
                        melodyLaneLengths[melodyDragPitch, melodyDragStart] =
                            Mathf.Clamp(pointedStep - melodyDragStart + 1,
                                1, 16 - melodyDragStart);
                        RefreshPrimaryMelodyNote(melodyDragStart, melodyDragPitch);
                    }
                }
                currentEvent.Use();
            }
        }
        if (GUI.enabled && grid.Contains(currentEvent.mousePosition))
            UseHandCursor(grid);
        if (GUI.enabled && currentEvent.type == EventType.MouseUp && melodyDragStart >= 0)
        {
            var completedStep = melodyDragStart;
            var completedPitch = melodyDragPitch;
            var movedExisting = melodyDraggingExistingNote;
            melodyDragStart = -1;
            melodyDragPitch = -1;
            melodyDraggingExistingNote = false;
            melodyDragPointerOffset = 0;
            RebuildBeat(completedStep);
            OnMelodyPatternEdited(completedStep, completedPitch, false);
            var savedLength = melodyLaneLengths[
                Mathf.Clamp(completedPitch, 0, 4), completedStep];
            status = SettingsText(
                movedExisting
                    ? $"旋律音符已移动：第 {completedStep + 1} 格 · {BeatMelodyPitchName(completedPitch)}"
                    : $"旋律音符已保存：第 {completedStep + 1} 格开始，长度 {savedLength} 格",
                movedExisting
                    ? $"MELODY NOTE MOVED: STEP {completedStep + 1} · {BeatMelodyPitchName(completedPitch)}"
                    : $"MELODY NOTE SAVED: STARTS ON STEP {completedStep + 1}, LENGTH {savedLength} STEPS");
            currentEvent.Use();
        }
    }

    private void DrawMelodyAttributeBurst(Rect grid, float cellWidth,
        float rowHeight)
    {
        if (Time.unscaledTime < melodyAttributeFeedbackUntil &&
            melodyFeedbackStep >= 0)
        {
            var anchorX = grid.x + (melodyFeedbackStep + .5f) * cellWidth;
            var anchorY = grid.y + (4 - melodyFeedbackPitch + .5f) * rowHeight;
            var width = 300f;
            var burst = new Rect(
                Mathf.Clamp(anchorX - width * .5f, grid.x + 5f,
                    grid.xMax - width - 5f),
                Mathf.Clamp(anchorY - 65f, grid.y + 5f, grid.yMax - 61f),
                width, 56f);
            var primaryDelta = LargestMelodyDeltaValue();
            GUI.color = new Color(0f, 0f, 0f, .88f);
            GUI.DrawTexture(new Rect(burst.x + 3f, burst.y + 3f,
                burst.width, burst.height), whiteTexture);
            GUI.color = new Color(.018f, .026f, .044f, .97f);
            GUI.DrawTexture(burst, whiteTexture);
            GUI.color = primaryDelta >= 0 ? acid : beatRose;
            DrawOutline(burst, 1f);
            var largeStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            var smallDeltaStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9
            };
            GUI.Label(new Rect(burst.x + 6f, burst.y + 5f,
                burst.width - 12f, 25f), LargestMelodyAttributeDelta(),
                largeStyle);
            GUI.color = new Color(.78f, .80f, .87f);
            GUI.Label(new Rect(burst.x + 6f, burst.y + 31f,
                burst.width - 12f, 18f), SecondaryMelodyAttributeDeltas(),
                smallDeltaStyle);
        }

        if (Time.unscaledTime < melodyMilestoneUntil &&
            !string.IsNullOrWhiteSpace(melodyMilestoneTitle))
        {
            var banner = new Rect(grid.center.x - 148f, grid.center.y - 39f,
                296f, 78f);
            GUI.color = new Color(0f, 0f, 0f, .91f);
            GUI.DrawTexture(new Rect(banner.x + 4f, banner.y + 5f,
                banner.width, banner.height), whiteTexture);
            GUI.color = new Color(.018f, .035f, .048f, .98f);
            GUI.DrawTexture(banner, whiteTexture);
            GUI.color = acid;
            DrawOutline(banner, 2f);
            var titleStyle = new GUIStyle(beatHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22
            };
            var valueStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(banner.x + 8f, banner.y + 8f,
                banner.width - 16f, 35f), melodyMilestoneTitle, titleStyle);
            GUI.Label(new Rect(banner.x + 8f, banner.y + 45f,
                banner.width - 16f, 22f), MelodyMilestoneScoreText(),
                valueStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawMelodyComputerNoise(Rect screen, bool foreground)
    {
        if (!foreground)
        {
            GUI.color = new Color(0f, 0f, 0f, .08f);
            for (var y = screen.y + 2f; y < screen.yMax; y += 4f)
                GUI.DrawTexture(new Rect(screen.x, y, screen.width, 1f), whiteTexture);
        }

        var frame = Mathf.FloorToInt(Time.unscaledTime * (foreground ? 13f : 7f));
        var count = foreground ? 13 : 20;
        for (var index = 0; index < count; index++)
        {
            var seed = frame * 97 + index * 173 + (foreground ? 619 : 0);
            var x = screen.x + Hash01(seed) * screen.width;
            var y = screen.y + Hash01(seed + 41) * screen.height;
            var width = foreground && index % 5 == 0 ? 5f + Hash01(seed + 7) * 16f : 1f + Hash01(seed + 11) * 3f;
            GUI.color = foreground
                ? new Color(.55f, .88f, 1f, .07f + Hash01(seed + 19) * .08f)
                : new Color(.76f, .58f, .92f, .035f + Hash01(seed + 23) * .06f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), 1f), whiteTexture);
        }

        if (foreground && Mathf.Sin(Time.unscaledTime * 2.63f) > .91f)
        {
            var bandY = screen.y + Hash01(frame * 29) * screen.height;
            GUI.color = new Color(.48f, .83f, 1f, .075f);
            GUI.DrawTexture(new Rect(screen.x, Mathf.Round(bandY), screen.width, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private int FindMelodyNoteAt(int step, int pitch)
    {
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;
            if (step >= start && step < start + length)
                return start;
        }
        return -1;
    }

    private void UpdateBeatGame()
    {
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen)
        {
            currentBeatStep = -1;
            return;
        }

        if (beatboxMode)
        {
            currentBeatStep = CurrentBeatboxAbsoluteStep() % 16;
            return;
        }

        if (beatSource == null || beatSource.clip == null ||
            !beatSource.isPlaying)
        {
            currentBeatStep = -1;
            return;
        }

        var secondsPerBeat = 60f / beatBpms[beatIndex];
        var stepPosition = beatSource.time / secondsPerBeat * 4f;
        currentBeatStep = Mathf.FloorToInt(stepPosition) % 16;
    }

    private void HitLivePad(int track, float stepPosition)
    {
        var nearestAbsoluteStep = Mathf.RoundToInt(stepPosition);
        var targetStep = ((nearestAbsoluteStep % 16) + 16) % 16;
        var secondsPerStep = 60f / beatBpms[beatIndex] / 4f;
        var timingError = Mathf.Abs(stepPosition - nearestAbsoluteStep) * secondsPerStep;

        pattern[track, targetStep] = true;
        if (padPreviewClips != null && track < padPreviewClips.Length && padPreviewClips[track] != null)
            PlayDrumPadClip(padPreviewClips[track], track,
                trackVolumes[track]);
        padFlashUntil[track] = Time.unscaledTime + .14f;
        rhythmHits++;
        if (timingError <= .025f)
        {
            rhythmJudgement = "PERFECT";
            rhythmCombo++;
            rhythmScore += 100 + Mathf.Min(rhythmCombo, 20) * 3;
        }
        else if (timingError <= .055f)
        {
            rhythmJudgement = "GOOD";
            rhythmCombo++;
            rhythmScore += 60 + Mathf.Min(rhythmCombo, 20);
        }
        else
        {
            rhythmJudgement = stepPosition < nearestAbsoluteStep ? "EARLY" : "LATE";
            rhythmCombo = 0;
            rhythmScore += 15;
        }
        rhythmBestCombo = Mathf.Max(rhythmBestCombo, rhythmCombo);
        rhythmJudgementUntil = Time.unscaledTime + .55f;
        RebuildBeat();
        status = SettingsText(
            $"{trackNames[track]} 落在第 {targetStep + 1} 格 · {rhythmJudgement} · BEST {rhythmBestCombo}",
            $"{trackNames[track]} LANDED ON STEP {targetStep + 1} · {rhythmJudgement} · BEST {rhythmBestCombo}");
    }

    private float RhythmGroove()
    {
        if (rhythmHits == 0) return 0f;
        return Mathf.Clamp(rhythmScore / (rhythmHits * 100f) * 100f, 0f, 100f);
    }

    private void BuildPadPreviewClips()
    {
        if (padPreviewClips != null && padPreviewStyle == beatIndex &&
            PadDrumPreviewsReady()) return;
        var previewKick = ActiveKickSample(beatIndex);
        var previewSnare = ActiveSnareSample(beatIndex);
        var previewHat = ActiveHatSample(beatIndex);
        if ((previewKick == null || previewSnare == null || previewHat == null) &&
            Time.unscaledTime >= nextPadPreviewSampleRetryAt)
        {
            nextPadPreviewSampleRetryAt = Time.unscaledTime + .75f;
            LoadRealDrumKit();
            previewKick = ActiveKickSample(beatIndex);
            previewSnare = ActiveSnareSample(beatIndex);
            previewHat = ActiveHatSample(beatIndex);
        }
        var previewBass = StyleSample(styleBassSamples, beatIndex, kit808);
        // Preview the actual selected instrument. The old synth previously
        // fell back to a style accent sample which may be absent or inaudible.
        var melodyClip = CreateInstrumentPreviewClip();
        padPreviewClips = new[]
        {
            CreatePreviewClip("Pad Kick", previewKick, 44100),
            CreatePreviewClip("Pad Snare", previewSnare, 44100),
            CreatePreviewClip("Pad Hat", previewHat, 22050),
            melodyClip,
            CreatePreviewClip("Pad 808", previewBass, 44100)
        };
        padPreviewStyle = PadDrumPreviewsReady() ? beatIndex : -1;
    }

    private bool PadDrumPreviewsReady()
    {
        return padPreviewClips != null && padPreviewClips.Length >= 3 &&
               padPreviewClips[0] != null && padPreviewClips[1] != null &&
               padPreviewClips[2] != null;
    }

    private AudioClip CreateInstrumentPreviewClip()
    {
        return CreateInstrumentPreviewClip(0);
    }

    private AudioClip CreateInstrumentPreviewClip(int pitchLane)
    {
        const int rate = 44100;
        pitchLane = Mathf.Clamp(pitchLane, 0, safeMelodyDegrees.Length - 1);
        var style = beatIndex;
        var secondsPerStep = 60f / Mathf.Max(1f, beatBpms[style]) / 4f;
        var noteLengthSteps = RecordedMelodyLengthSteps();

        var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
        if (customSlot >= 0 && customSlot < CustomMelodySlotCount &&
            customMelodySamples[customSlot] != null &&
            customMelodySamples[customSlot].Length > 1)
        {
            var semitones = safeMelodyDegrees[pitchLane];
            var targetFrequency = melodyRoots[style] *
                                  Mathf.Pow(2f, semitones / 12f) * 2f;
            var playbackRate = targetFrequency /
                               Mathf.Max(20f, customMelodySampleRoots[customSlot]);
            var sampleSeconds = customMelodySamples[customSlot].Length /
                                (MicrophoneSampleRate *
                                 Mathf.Max(.08f, playbackRate));
            noteLengthSteps = Mathf.Max(noteLengthSteps,
                Mathf.CeilToInt(sampleSeconds / Mathf.Max(.01f, secondsPerStep)));
        }
        else if (melodyInstrument == OiiaCatMelodyInstrument)
        {
            if (oiiaCatWave == null || oiiaCatWave.Length < 2)
                oiiaCatWave = BuildOiiaCatVocalChop();
            var semitones = safeMelodyDegrees[pitchLane];
            var targetFrequency = melodyRoots[style] *
                                  Mathf.Pow(2f, semitones / 12f) * 2f;
            var playbackRate = targetFrequency / OiiaCatSampleRoot;
            var sampleSeconds = oiiaCatWave.Length /
                                (MicrophoneSampleRate *
                                 Mathf.Max(.08f, playbackRate));
            noteLengthSteps = Mathf.Max(noteLengthSteps,
                Mathf.CeilToInt(sampleSeconds / Mathf.Max(.01f, secondsPerStep)));
        }
        else if (melodyInstrument == TinyBellMelodyInstrument &&
                 tinyBellWave != null && tinyBellWave.Length > 1)
        {
            var semitones = safeMelodyDegrees[pitchLane];
            var targetFrequency = melodyRoots[style] *
                                  Mathf.Pow(2f, semitones / 12f) * 8f;
            var playbackRate = targetFrequency / TinyBellSampleRoot;
            var sampleSeconds = tinyBellWave.Length /
                                (MicrophoneSampleRate *
                                 Mathf.Max(.08f, playbackRate));
            noteLengthSteps = Mathf.Max(noteLengthSteps,
                Mathf.CeilToInt(sampleSeconds /
                                Mathf.Max(.01f, secondsPerStep)));
        }
        else if (melodyInstrument == FahMelodyInstrument &&
                 fahWave != null && fahWave.Length > 1)
        {
            var semitones = safeMelodyDegrees[pitchLane];
            var targetFrequency = melodyRoots[style] *
                                  Mathf.Pow(2f, semitones / 12f) * 2f;
            var playbackRate = targetFrequency / FahSampleRoot;
            var sampleSeconds = fahWave.Length /
                                (MicrophoneSampleRate *
                                 Mathf.Max(.08f, playbackRate));
            noteLengthSteps = Mathf.Max(noteLengthSteps,
                Mathf.CeilToInt(sampleSeconds /
                                Mathf.Max(.01f, secondsPerStep)));
        }
        else if (melodyInstrument == 0 || melodyInstrument == 1)
        {
            var pianoSample = melodyInstrument == 0
                ? jazzPianoWave
                : electricPianoWave;
            if (pianoSample != null && pianoSample.Length > 1)
            {
                var semitones = safeMelodyDegrees[pitchLane];
                var targetFrequency = melodyRoots[style] *
                                      Mathf.Pow(2f, semitones / 12f);
                if (targetFrequency < 130f) targetFrequency *= 2f;
                var playbackRate = targetFrequency / IrisKeysSampleRoot;
                var sampleSeconds = pianoSample.Length /
                                    (MicrophoneSampleRate *
                                     Mathf.Max(.08f, playbackRate));
                noteLengthSteps = Mathf.Max(noteLengthSteps,
                    Mathf.CeilToInt(sampleSeconds /
                                    Mathf.Max(.01f, secondsPerStep)));
            }
        }

        var length = Mathf.Max(1,
            Mathf.CeilToInt(noteLengthSteps * secondsPerStep * rate));
        var data = new float[length];
        for (var sample = 0; sample < length; sample++)
        {
            var melodyAgeSeconds = sample / (float)rate;
            var melodyAgeSteps = melodyAgeSeconds / secondsPerStep;
            var voice = RenderPrimaryMelodySample(style, pitchLane,
                melodyAgeSteps, noteLengthSteps, melodyAgeSeconds);
            var melodyBus = voice * trackVolumes[3] * 3.2f;
            data[sample] = melodyBus / (1f + Mathf.Abs(melodyBus) * .48f);
        }

        var clip = AudioClip.Create(
            $"Pad {melodyInstrumentNames[melodyInstrument]} {pitchLane + 1}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float ReadPitchedCustomMelodySample(float[] sample,
        float rootFrequency, float targetFrequency, float ageSeconds)
    {
        if (sample == null || sample.Length < 2) return 0f;
        var playbackRate = Mathf.Max(.08f, targetFrequency /
            Mathf.Max(20f, rootFrequency));
        var position = ageSeconds * MicrophoneSampleRate * playbackRate;
        var first = Mathf.FloorToInt(position);
        if (first < 0 || first >= sample.Length - 1) return 0f;
        return Mathf.Lerp(sample[first], sample[first + 1], position - first);
    }

    private static AudioClip CreatePreviewClip(string clipName, float[] source, int maximumSamples)
    {
        if (source == null || source.Length == 0) return null;
        var length = Mathf.Min(source.Length, maximumSamples);
        var preview = new float[length];
        Array.Copy(source, preview, length);
        var fadeSamples = Mathf.Min(2205, length);
        for (var i = 0; i < fadeSamples; i++)
            preview[length - 1 - i] *= i / (float)fadeSamples;
        var clip = AudioClip.Create(clipName, length, 1, 44100, false);
        clip.SetData(preview, 0);
        return clip;
    }

    private void ResetRhythmSession()
    {
        beatboxMode = false;
        melodyPadMode = false;
        beatEvents.Clear();
        melodyPadEvents.Clear();
        beatPadInputLevel = 0f;
        melodyPadInputLevel = 0f;
        currentBeatStep = -1;
        rhythmCombo = 0;
        rhythmBestCombo = 0;
        rhythmScore = 0;
        rhythmHits = 0;
        rhythmJudgement = "READY";
        rhythmJudgementUntil = 0f;
        Array.Clear(padFlashUntil, 0, padFlashUntil.Length);
        beatDrumCutInShownAt = float.NegativeInfinity;
        beatDrumCutInLastHitAt = float.NegativeInfinity;
        beatDrumCutInLastTrack = -1;
        for (var track = 0; track < beatDrumImpactStartedAt.Length; track++)
            beatDrumImpactStartedAt[track] = float.NegativeInfinity;
        beatMelodyCutInShownAt = float.NegativeInfinity;
        beatMelodyCutInLastHitAt = float.NegativeInfinity;
        beatMelodyCutInLastPitch = -1;
        for (var pitch = 0; pitch < beatMelodyImpactStartedAt.Length; pitch++)
            beatMelodyImpactStartedAt[pitch] = float.NegativeInfinity;
        arrangementEditCount = 0;
        SetArrangementResponse("BEAT ↔ MELODY", "— LISTENING",
            "EDIT EITHER SIDE", 0);
    }

}
