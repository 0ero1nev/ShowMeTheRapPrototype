using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly ChordId[] DefaultChordModeProgression =
        { ChordId.Am, ChordId.Dm, ChordId.F, ChordId.E };

    private static readonly ChordId[][] ChordModeStyleProgressions =
    {
        new[] { ChordId.Am, ChordId.Dm, ChordId.F, ChordId.E },
        new[] { ChordId.C, ChordId.F, ChordId.G, ChordId.C },
        new[] { ChordId.Cmaj7, ChordId.Am7, ChordId.Fmaj7, ChordId.Em7 },
        new[] { ChordId.Em, ChordId.D, ChordId.C, ChordId.B7 }
    };

    private static readonly string[] ChordModePresetNames =
        { "SAD", "HAPPY", "DREAMY", "HYPE" };
    private static readonly string[] ChordModePresetNamesChinese =
        { "悲伤", "快乐", "梦幻", "热血" };
    private static readonly string[] ChordModeStyleTraits =
        { "SLOW / FALLING", "BRIGHT / BOUNCY", "HIGH / FLOATING", "FAST / RISING" };
    private static readonly string[] ChordModeStyleTraitsChinese =
        { "舒缓 / 下行", "明亮 / 跳跃", "高音 / 漂浮", "快速 / 上行" };

    private readonly ChordMelodyGenerator chordMelodyGenerator =
        new ChordMelodyGenerator();
    private ChordId[] chordModeProgression =
        (ChordId[])DefaultChordModeProgression.Clone();
    private GeneratedMelody chordModeGeneratedMelody;
    private ChordModeData committedChordModeData;
    private AudioClip chordModePreviewClip;
    private AudioClip chordModePadPreviewClip;
    private bool chordModeStyleRenderActive;
    private bool chordModeBeatNeedsRestore;
    private bool chordModeOpen;
    private bool chordModeUnlocked;
    private bool chordModeReplaceConfirmationOpen;
    private bool chordModeTutorialSeen;
    private int chordModeTutorialStep = -1;
    private MelodyStyleId chordModeStyle = MelodyStyleId.Sad;
    private int chordModePatternIndex;
    private int chordModeVariationSeed = 1708;

    private bool IsChordModeUnlocked()
    {
        // The explicit flag supports future equipment rewards. The chapter-two
        // story checkpoint also migrates older saves without changing schema.
        return chordModeUnlocked || IsInternetDistrictUnlocked();
    }

    private void UnlockChordMode()
    {
        chordModeUnlocked = true;
    }

    private void RestoreChordModeSessionData(ChordModeData data,
        bool unlocked, bool tutorialSeen)
    {
        chordModeUnlocked = unlocked;
        chordModeTutorialSeen = tutorialSeen;
        committedChordModeData = data?.Clone();
        if (data == null || data.progression == null ||
            data.progression.Length != 4) return;
        chordModeStyle = (MelodyStyleId)Mathf.Clamp((int)data.style, 0,
            ChordModeStyleProgressions.Length - 1);
        ApplyFixedChordModeProgression();
        committedChordModeData.style = chordModeStyle;
        committedChordModeData.progression =
            (ChordId[])chordModeProgression.Clone();
        chordModeVariationSeed = data.variationSeed;
        var stylePatterns = ChordMelodyGenerator.GetPatterns(chordModeStyle);
        for (var index = 0; index < stylePatterns.Count; index++)
        {
            if (!string.Equals(stylePatterns[index].id,
                    data.patternId, StringComparison.Ordinal)) continue;
            chordModePatternIndex = index;
            break;
        }
        chordModeGeneratedMelody = null;
    }

    private void DrawMelodyModule(Rect panel)
    {
        DrawMelodyModeTabs(panel);
        if (chordModeOpen && IsChordModeUnlocked())
            DrawChordModeEditor(panel);
        else
            DrawMelodyRoll(panel);
    }

    private void DrawMelodyModeTabs(Rect panel)
    {
        var gap = 6f;
        var tabWidth = (panel.width - 22f - gap) * .5f;
        var melodyTab = new Rect(panel.x + 11f, panel.y + 6f,
            tabWidth, 32f);
        var chordTab = new Rect(melodyTab.xMax + gap, melodyTab.y,
            tabWidth, melodyTab.height);

        if (DrawChordModeButton(melodyTab,
                SettingsText("旋律", "MELODY"), !chordModeOpen,
                beatIce))
            CloseChordMode();

        var unlocked = IsChordModeUnlocked();
        var chordLabel = unlocked
            ? SettingsText("和弦模式", "CHORD MODE")
            : SettingsText("和弦模式 · 未解锁", "CHORD MODE · LOCKED");
        if (DrawChordModeButton(chordTab, chordLabel, chordModeOpen,
                beatLavender))
        {
            if (unlocked)
                OpenChordMode();
            else
                status = SettingsText(
                    "升级 Beat Lab 后解锁 Chord Mode。",
                    "UPGRADE YOUR BEAT LAB TO UNLOCK CHORD MODE.");
        }
        if (!unlocked)
            GUI.Label(chordTab, new GUIContent("", SettingsText(
                    "升级 Beat Lab 后解锁。",
                    "Upgrade your Beat Lab to unlock.")),
                GUIStyle.none);
    }

    private void OpenChordMode()
    {
        if (!IsChordModeUnlocked()) return;
        chordModeOpen = true;
        ApplyFixedChordModeProgression();
        chordModeGeneratedMelody = null;
        EnsureChordModeMelody();
        if (beatSource != null) beatSource.Stop();
        if (!chordModeTutorialSeen)
            chordModeTutorialStep = 0;
        status = SettingsText(
            "和弦模式 · 选择情绪，可点 Pad 单独试听，或播放整段。",
            "CHORD MODE · PICK A MOOD, AUDITION PADS, OR PLAY THE FULL PREVIEW.");
    }

    private void CloseChordMode()
    {
        if (!chordModeOpen) return;
        chordModeOpen = false;
        chordModeReplaceConfirmationOpen = false;
        chordModeTutorialStep = -1;
        ReleaseChordModePadPreviewClip();
        RestoreCommittedBeatAfterChordPreview(false);
    }

    private void DrawChordModeEditor(Rect panel)
    {
        var content = new Rect(panel.x + 11f, panel.y + 44f,
            panel.width - 22f, panel.height - 52f);
        GUI.color = new Color(.010f, .014f, .028f, .98f);
        GUI.DrawTexture(content, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .82f);
        DrawOutline(content, 1f);
        GUI.color = Color.white;

        if (chordModeTutorialStep >= 0)
        {
            DrawChordModeTutorial(content);
            return;
        }

        var sectionStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(7, 0, 0, 0),
            normal = { textColor = Color.white }
        };
        DrawChordModeSectionHeader(content, content.y + 8f,
            SettingsText("1. 旋律风格", "1. MELODY STYLE"),
            beatLavender, sectionStyle);
        DrawChordModePresetRow(content, content.y + 31f);

        DrawChordModeSectionHeader(content, content.y + 99f, SettingsText(
                "2. 和弦 PAD（点击单独试听）",
                "2. CHORD PADS (CLICK TO AUDITION)"),
            beatIce, sectionStyle);
        DrawChordModeProgressionRow(content, content.y + 122f);

        DrawChordModeSectionHeader(content, content.y + 187f, SettingsText(
                $"3. 音色：{melodyInstrumentNames[melodyInstrument]} · 用下方 MELODY 旋钮切换",
                $"3. TIMBRE: {MelodyInstrumentPanelName()} · USE THE MELODY KNOB BELOW"),
            beatLavender, sectionStyle);

        var actionsY = content.y + 210f;
        var actionWidth = (content.width - 22f) * .5f;
        if (DrawChordModeButton(new Rect(content.x + 8f, actionsY,
                actionWidth, 38f), SettingsText("播放试听", "PLAY PREVIEW"),
                false, beatIce))
            PreviewChordModeMelody();
        if (DrawChordModeButton(new Rect(content.x + 14f + actionWidth,
                actionsY, actionWidth, 38f),
                SettingsText("换一种", "VARIATION"), false, beatLavender))
            PreviewNextChordModeVariation();

        // Keep the primary action below the preview row even when the Beat
        // panel is vertically compressed by a short or wide game window.
        var useY = Mathf.Max(content.yMax - 48f, actionsY + 44f);
        var useRect = new Rect(content.x + 8f,
            useY, content.width - 16f, 39f);
        if (DrawChordModeButton(useRect,
                SettingsText("使用旋律", "USE MELODY"), true, acid))
            TryCommitChordModeMelody();

        if (chordModeReplaceConfirmationOpen)
            DrawChordModeReplaceConfirmation(content);
    }

    private void DrawChordModePresetRow(Rect content, float y)
    {
        const float gap = 5f;
        var width = (content.width - 16f - gap * 3f) / 4f;
        for (var index = 0; index < ChordModePresetNames.Length; index++)
        {
            var rect = new Rect(content.x + 8f + index * (width + gap), y,
                width, 57f);
            var label = SettingsText(
                $"{ChordModePresetNamesChinese[index]}\n{ChordModeStyleTraitsChinese[index]}",
                $"{ChordModePresetNames[index]}\n{ChordModeStyleTraits[index]}");
            if (!DrawChordModeButton(rect, label,
                    chordModeStyle == (MelodyStyleId)index,
                    beatLavender)) continue;
            SelectChordModeStyle(index);
        }
    }

    private void SelectChordModeStyle(int index)
    {
        index = Mathf.Clamp(index, 0, ChordModeStyleProgressions.Length - 1);
        chordModeStyle = (MelodyStyleId)index;
        ApplyFixedChordModeProgression();
        chordModePatternIndex = PositiveChordModeModulo(
            chordModeVariationSeed,
            ChordMelodyGenerator.GetPatterns(chordModeStyle).Count);
        RegenerateChordModeWithoutPreview();
    }

    private void DrawChordModeProgressionRow(Rect content, float y)
    {
        const float gap = 5f;
        var width = (content.width - 16f - gap * 3f) / 4f;
        for (var bar = 0; bar < 4; bar++)
        {
            var rect = new Rect(content.x + 8f + bar * (width + gap), y,
                width, 43f);
            if (DrawChordModeButton(rect,
                    ChordModePadLabel(chordModeProgression[bar]), false,
                    beatIce))
                PreviewChordModePad(bar);

            var barStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = Color.white }
            };
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .90f);
            GUI.Label(new Rect(rect.x, rect.yMax + 4f, rect.width, 15f),
                SettingsText($"第 {bar + 1} 小节", $"BAR {bar + 1}"),
                barStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawChordModeSectionHeader(Rect content, float y,
        string label, Color accent, GUIStyle style)
    {
        var rect = new Rect(content.x + 8f, y, content.width - 16f, 18f);
        GUI.color = new Color(accent.r, accent.g, accent.b, .10f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .95f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height),
            whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .40f);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
            whiteTexture);
        GUI.color = accent;
        GUI.Label(rect, label, style);
        GUI.color = Color.white;
    }

    private void ApplyFixedChordModeProgression()
    {
        var index = Mathf.Clamp((int)chordModeStyle, 0,
            ChordModeStyleProgressions.Length - 1);
        chordModeProgression = (ChordId[])
            ChordModeStyleProgressions[index].Clone();
    }

    private string ChordModePadLabel(ChordId chord)
    {
        var chinese = chord == ChordId.Am ? "A 小调" :
            chord == ChordId.Dm ? "D 小调" :
            chord == ChordId.Em ? "E 小调" :
            chord == ChordId.Cmaj7 ? "C 大七" :
            chord == ChordId.Fmaj7 ? "F 大七" :
            chord == ChordId.Am7 ? "A 小七" :
            chord == ChordId.Em7 ? "E 小七" :
            chord == ChordId.B7 ? "B 属七" :
            $"{chord} 大调";
        return SettingsText($"{chord}\n{chinese}", chord.ToString());
    }

    private void PreviewChordModePad(int bar)
    {
        if (bar < 0 || bar >= chordModeProgression.Length ||
            padSource == null) return;
        if (beatSource != null) beatSource.Stop();
        ReleaseChordModePadPreviewClip();
        chordModePadPreviewClip = CreateChordModePadPreviewClip(
            chordModeProgression[bar], chordModeStyle);
        if (chordModePadPreviewClip == null) return;
        padSource.Stop();
        padSource.PlayOneShot(chordModePadPreviewClip, .92f);
        status = SettingsText(
            $"正在试听第 {bar + 1} 小节 · {chordModeProgression[bar]}",
            $"AUDITIONING BAR {bar + 1} · {chordModeProgression[bar]}");
    }

    private AudioClip CreateChordModePadPreviewClip(ChordId chord,
        MelodyStyleId styleId)
    {
        const int rate = 44100;
        var duration = styleId == MelodyStyleId.Sad ? 1.45f :
            styleId == MelodyStyleId.Happy ? .72f :
            styleId == MelodyStyleId.Dreamy ? 1.85f : .58f;
        var length = Mathf.CeilToInt(duration * rate);
        var data = new float[length];
        var intervals = ChordModePadIntervals(chord);
        var rootMidi = ChordModePadRootMidi(chord);
        for (var sample = 0; sample < length; sample++)
        {
            var time = sample / (float)rate;
            var normalized = time / duration;
            var envelope = ChordModePadEnvelope(styleId, time, normalized);
            var mixed = 0f;
            var voices = styleId == MelodyStyleId.Dreamy
                ? Mathf.Min(4, intervals.Length)
                : Mathf.Min(3, intervals.Length);
            for (var voice = 0; voice < voices; voice++)
            {
                var semitones = intervals[voice] +
                    ChordModePadVoicingOffset(styleId, voice);
                var frequency = 440f * Mathf.Pow(2f,
                    (rootMidi + semitones - 69f) / 12f);
                mixed += ChordModePadOscillator(styleId, frequency, time,
                    voice);
            }
            mixed /= Mathf.Sqrt(Mathf.Max(1, voices));
            var gain = styleId == MelodyStyleId.Sad ? .40f :
                styleId == MelodyStyleId.Happy ? .46f :
                styleId == MelodyStyleId.Dreamy ? .34f : .58f;
            data[sample] = (float)Math.Tanh(mixed * envelope * gain);
        }
        var clip = AudioClip.Create($"{styleId} Chord Pad {chord}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int[] ChordModePadIntervals(ChordId chord)
    {
        if (chord == ChordId.Cmaj7 || chord == ChordId.Fmaj7)
            return new[] { 0, 4, 7, 11 };
        if (chord == ChordId.Am7 || chord == ChordId.Em7)
            return new[] { 0, 3, 7, 10 };
        if (chord == ChordId.B7)
            return new[] { 0, 4, 7, 10 };
        if (chord == ChordId.Am || chord == ChordId.Dm ||
            chord == ChordId.Em)
            return new[] { 0, 3, 7 };
        return new[] { 0, 4, 7 };
    }

    private static int ChordModePadRootMidi(ChordId chord)
    {
        if (chord == ChordId.C || chord == ChordId.Cmaj7) return 60;
        if (chord == ChordId.D || chord == ChordId.Dm) return 62;
        if (chord == ChordId.E || chord == ChordId.Em ||
            chord == ChordId.Em7) return 64;
        if (chord == ChordId.F || chord == ChordId.Fmaj7) return 65;
        if (chord == ChordId.G) return 67;
        if (chord == ChordId.B7) return 59;
        return 57; // A / Am / Am7
    }

    private static int ChordModePadVoicingOffset(MelodyStyleId styleId,
        int voice)
    {
        if (styleId == MelodyStyleId.Sad) return voice == 0 ? -12 : 0;
        if (styleId == MelodyStyleId.Happy) return voice == 2 ? 12 : 0;
        if (styleId == MelodyStyleId.Dreamy) return voice == 0 ? -12 : 12;
        return voice == 0 ? -12 : voice == 2 ? 12 : 0;
    }

    private static float ChordModePadEnvelope(MelodyStyleId styleId,
        float time, float normalized)
    {
        var release = Mathf.SmoothStep(1f, 0f,
            Mathf.InverseLerp(.68f, 1f, normalized));
        if (styleId == MelodyStyleId.Sad)
            return Mathf.Clamp01(time * 13f) * Mathf.Exp(-time * .62f) * release;
        if (styleId == MelodyStyleId.Happy)
            return Mathf.Clamp01(time * 90f) * Mathf.Exp(-time * 3.8f) * release;
        if (styleId == MelodyStyleId.Dreamy)
            return Mathf.Clamp01(time * 22f) * Mathf.Exp(-time * .42f) * release;
        return Mathf.Clamp01(time * 150f) * Mathf.Exp(-time * 5.5f) * release;
    }

    private static float ChordModePadOscillator(MelodyStyleId styleId,
        float frequency, float time, int voice)
    {
        var phase = 2f * Mathf.PI * frequency * time;
        if (styleId == MelodyStyleId.Sad)
            return Mathf.Sin(phase) * .82f +
                   Mathf.Sin(phase * .5f) * .18f;
        if (styleId == MelodyStyleId.Happy)
            return Mathf.Sin(phase) * .62f +
                   Mathf.Sin(phase * 2.01f) * .27f +
                   Mathf.Sin(phase * 3.99f) * .11f;
        if (styleId == MelodyStyleId.Dreamy)
            return Mathf.Sin(phase) * .48f +
                   Mathf.Sin(phase * 2.003f) * .31f +
                   Mathf.Sin(phase * 3.997f) * .15f +
                   Mathf.Sin(phase * .501f + voice) * .10f;
        var aggressive = Mathf.Sin(phase) +
                         Mathf.Sin(phase * 2f) * .48f +
                         Mathf.Sin(phase * 3f) * .22f;
        return (float)Math.Tanh(aggressive * 2.4f);
    }

    private void DrawChordModeTutorial(Rect content)
    {
        var card = new Rect(content.x + 28f, content.y + 48f,
            content.width - 56f, content.height - 96f);
        GUI.color = new Color(.010f, .014f, .030f, .99f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = chordModeTutorialStep == 1 ? beatLavender : beatIce;
        DrawOutline(card, 2f);
        GUI.color = Color.white;
        var heading = chordModeTutorialStep == 0
            ? SettingsText("1  选择风格", "1  PICK A STYLE")
            : chordModeTutorialStep == 1
                ? SettingsText("2  试听和弦", "2  AUDITION THE CHORDS")
                : SettingsText("3  选择音色", "3  PICK A TIMBRE");
        var body = chordModeTutorialStep == 0
            ? SettingsText("风格决定旋律如何运动，选好后点击试听。",
                "Style controls how the melody moves. Then press PREVIEW.")
            : chordModeTutorialStep == 1
                ? SettingsText("点击四个和弦 Pad，逐个听它们的声音。",
                    "Click each chord pad to hear it on its own.")
                : SettingsText("用下方 Melody 旋钮换音色，再试听整段旋律。",
                    "Use the Melody knob below, then preview the full phrase.");
        var headingStyle = new GUIStyle(beatButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };
        var bodyStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            wordWrap = true
        };
        GUI.Label(new Rect(card.x + 14f, card.y + 18f,
            card.width - 28f, 30f), heading, headingStyle);
        GUI.color = new Color(.82f, .84f, .92f);
        GUI.Label(new Rect(card.x + 24f, card.y + 55f,
            card.width - 48f, 52f), body, bodyStyle);
        GUI.color = Color.white;
        var nextLabel = chordModeTutorialStep < 2
            ? SettingsText("下一步", "NEXT")
            : SettingsText("开始", "START");
        if (!DrawChordModeButton(new Rect(card.center.x - 65f,
                card.yMax - 42f, 130f, 27f), nextLabel, true, acid)) return;
        if (chordModeTutorialStep < 2)
            chordModeTutorialStep++;
        else
        {
            chordModeTutorialStep = -1;
            chordModeTutorialSeen = true;
        }
    }

    private void DrawChordModeReplaceConfirmation(Rect content)
    {
        GUI.color = new Color(0f, 0f, 0f, .88f);
        GUI.DrawTexture(content, whiteTexture);
        var card = new Rect(content.x + 38f, content.y + 58f,
            content.width - 76f, content.height - 116f);
        GUI.color = new Color(.018f, .012f, .034f, .99f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = beatRose;
        DrawOutline(card, 2f);
        GUI.color = Color.white;
        var titleStyle = new GUIStyle(beatButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
            fontStyle = FontStyle.Bold
        };
        var bodyStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            wordWrap = true
        };
        GUI.Label(new Rect(card.x + 12f, card.y + 16f,
            card.width - 24f, 28f), SettingsText(
            "替换当前旋律？", "REPLACE CURRENT MELODY?"), titleStyle);
        GUI.color = new Color(.82f, .80f, .88f);
        GUI.Label(new Rect(card.x + 18f, card.y + 48f,
            card.width - 36f, 38f), SettingsText(
            "和弦模式会替换当前旋律。",
            "Chord Mode will replace your current melody."), bodyStyle);
        GUI.color = Color.white;
        var buttonWidth = (card.width - 38f) * .5f;
        if (DrawChordModeButton(new Rect(card.x + 12f, card.yMax - 42f,
                buttonWidth, 28f), SettingsText("取消", "CANCEL"), false,
                beatLavender))
            chordModeReplaceConfirmationOpen = false;
        if (DrawChordModeButton(new Rect(card.x + 26f + buttonWidth,
                card.yMax - 42f, buttonWidth, 28f),
                SettingsText("替换", "REPLACE"), true, beatRose))
            CommitChordModeMelody();
    }

    private bool DrawChordModeButton(Rect rect, string label, bool selected,
        Color edge)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        GUI.color = selected
            ? new Color(edge.r * .22f, edge.g * .22f, edge.b * .22f, .98f)
            : hovered
                ? new Color(edge.r * .105f, edge.g * .105f,
                    edge.b * .105f, .98f)
                : new Color(.030f, .036f, .060f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected || hovered
            ? edge
            : new Color(edge.r, edge.g, edge.b, .68f);
        DrawOutline(rect, selected ? 2f : 1f);
        if (selected)
        {
            GUI.color = edge;
            GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 4f,
                rect.width - 6f, 2f), whiteTexture);
        }
        var style = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = rect.height >= 50f ? 13 : 12,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 1, 1),
            normal = { textColor = Color.white }
        };
        if (rect.width > 250f && rect.height >= 40f)
            style.fontSize = 14;
        if (rect.width < 75f) style.fontSize--;
        GUI.color = GUI.enabled
            ? new Color(.97f, .98f, 1f)
            : new Color(.48f, .50f, .56f);
        GUI.Label(rect, label, style);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void EnsureChordModeMelody()
    {
        if (chordModeProgression == null || chordModeProgression.Length != 4)
            chordModeProgression =
                (ChordId[])DefaultChordModeProgression.Clone();
        if (chordModeGeneratedMelody == null)
            GenerateChordModeMelody();
    }

    private void GenerateChordModeMelody()
    {
        if (chordModeProgression == null || chordModeProgression.Length != 4)
            chordModeProgression =
                (ChordId[])DefaultChordModeProgression.Clone();
        var stylePatterns = ChordMelodyGenerator.GetPatterns(chordModeStyle);
        chordModePatternIndex = PositiveChordModeModulo(chordModePatternIndex,
            stylePatterns.Count);
        chordModeGeneratedMelody = chordMelodyGenerator.Generate(
            chordModeProgression, chordModeStyle,
            stylePatterns[chordModePatternIndex],
            chordModeVariationSeed);
    }

    private void AdvanceChordModePattern()
    {
        var stylePatterns = ChordMelodyGenerator.GetPatterns(chordModeStyle);
        if (stylePatterns.Count < 2) return;
        var current = stylePatterns[PositiveChordModeModulo(
            chordModePatternIndex, stylePatterns.Count)];
        for (var offset = 1; offset < stylePatterns.Count; offset++)
        {
            var candidateIndex = PositiveChordModeModulo(
                chordModePatternIndex + offset, stylePatterns.Count);
            var candidate = stylePatterns[candidateIndex];
            if (string.Equals(candidate.id, current.id,
                    StringComparison.Ordinal)) continue;
            if (string.Equals(candidate.family, current.family,
                    StringComparison.Ordinal) && offset < stylePatterns.Count - 1)
                continue;
            chordModePatternIndex = candidateIndex;
            return;
        }
        chordModePatternIndex = PositiveChordModeModulo(
            chordModePatternIndex + 1, stylePatterns.Count);
    }

    private void RegenerateChordModeWithoutPreview()
    {
        StopChordModePlaybackForSelection(false);
        GenerateChordModeMelody();
        status = SettingsText(
            "旋律草稿已更新 · 点击“播放试听”收听",
            "MELODY DRAFT UPDATED · PRESS PREVIEW TO LISTEN");
    }

    private void PreviewNextChordModeVariation()
    {
        chordModeVariationSeed++;
        AdvanceChordModePattern();
        RegenerateChordModeWithoutPreview();
        PreviewChordModeMelody();
    }

    private void StopChordModePlaybackForSelection(bool beatNeedsRebuild)
    {
        if (beatSource != null) beatSource.Stop();
        if (chordModePreviewClip != null || beatNeedsRebuild)
            chordModeBeatNeedsRestore = true;
        ReleaseChordModePadPreviewClip();
        ReleaseChordModePreviewClip();
    }

    private void PreviewChordModeMelody()
    {
        if (!IsChordModeUnlocked() || BackboardBeatArrangementLocked ||
            beatSource == null) return;
        EnsureChordModeMelody();

        var row = new bool[16];
        var pitches = (int[])melodyPitches.Clone();
        var lengths = (int[])melodyLengths.Clone();
        var octaves = (int[])melodyOctaveOffsets.Clone();
        var velocities = (float[])melodyVelocities.Clone();
        var lanes = new int[5, 16];
        for (var step = 0; step < 16; step++)
        {
            row[step] = pattern[3, step];
            for (var pitch = 0; pitch < 5; pitch++)
                lanes[pitch, step] = melodyLaneLengths[pitch, step];
        }

        ReleaseChordModePadPreviewClip();
        ApplyGeneratedChordMelodyToGrid();
        AudioClip preview;
        chordModeStyleRenderActive = true;
        try
        {
            preview = LoadBeatClip(beatIndex, true);
        }
        finally
        {
            chordModeStyleRenderActive = false;
        }

        for (var step = 0; step < 16; step++)
        {
            pattern[3, step] = row[step];
            melodyPitches[step] = pitches[step];
            melodyLengths[step] = lengths[step];
            melodyOctaveOffsets[step] = octaves[step];
            melodyVelocities[step] = velocities[step];
            for (var pitch = 0; pitch < 5; pitch++)
                melodyLaneLengths[pitch, step] = lanes[pitch, step];
        }

        ReleaseChordModePreviewClip();
        chordModePreviewClip = preview;
        chordModeBeatNeedsRestore = true;
        beatSource.Stop();
        beatSource.clip = chordModePreviewClip;
        beatSource.loop = true;
        beatSource.time = 0f;
        beatSource.Play();
        status = SettingsText(
            $"和弦模式试听 · 变化 {chordModeVariationSeed}",
            $"CHORD MODE PREVIEW · VARIATION {chordModeVariationSeed}");
    }

    private void TryCommitChordModeMelody()
    {
        EnsureChordModeMelody();
        if (HasCommittedMelody())
        {
            chordModeReplaceConfirmationOpen = true;
            return;
        }
        CommitChordModeMelody();
    }

    private void CommitChordModeMelody()
    {
        EnsureChordModeMelody();
        ReleaseChordModePadPreviewClip();
        ReleaseChordModePreviewClip();
        ApplyGeneratedChordMelodyToGrid();
        committedChordModeData = new ChordModeData
        {
            usedChordMode = true,
            instrumentId = melodyInstrument >= 0 &&
                           melodyInstrument < melodyInstrumentNames.Length
                ? melodyInstrumentNames[melodyInstrument]
                : "",
            style = chordModeStyle,
            progression = (ChordId[])chordModeProgression.Clone(),
            patternFamily = chordModeGeneratedMelody.patternFamily,
            patternId = chordModeGeneratedMelody.patternId,
            variationSeed = chordModeVariationSeed
        };
        chordModeReplaceConfirmationOpen = false;
        chordModeOpen = false;
        chordModeTutorialStep = -1;
        chordModeTutorialSeen = true;
        RebuildBeat();
        chordModeBeatNeedsRestore = false;
        SyncMelodyAttributeScores();
        status = SettingsText(
            "和弦旋律已写入 5×16 旋律网格 · 仍可手动修改",
            "CHORD MELODY WRITTEN TO THE 5×16 GRID · KEEP EDITING IF YOU WANT");
    }

    private void ApplyGeneratedChordMelodyToGrid()
    {
        ClearRecordedMelodyTrack();
        if (chordModeGeneratedMelody == null) return;
        foreach (var note in chordModeGeneratedMelody.events)
        {
            if (note.step < 0 || note.step >= 16 ||
                note.noteIndex < 0 || note.noteIndex >= 5) continue;
            var duration = Mathf.Clamp(note.duration, 1, 16 - note.step);
            pattern[3, note.step] = true;
            melodyPitches[note.step] = note.noteIndex;
            melodyLengths[note.step] = duration;
            melodyOctaveOffsets[note.step] = Mathf.Clamp(
                note.octaveOffset, -1, 1);
            melodyVelocities[note.step] = Mathf.Clamp(
                note.velocity, .1f, 1f);
            melodyLaneLengths[note.noteIndex, note.step] = duration;
        }
    }

    private bool HasCommittedMelody()
    {
        for (var step = 0; step < 16; step++)
        for (var pitch = 0; pitch < 5; pitch++)
            if (melodyLaneLengths[pitch, step] > 0) return true;
        return false;
    }

    private void RestoreCommittedBeatAfterChordPreview(bool playImmediately)
    {
        if (!chordModeBeatNeedsRestore || beatSource == null) return;
        ReleaseChordModePreviewClip();
        RebuildBeat(playImmediately: playImmediately);
        chordModeBeatNeedsRestore = false;
    }

    private void ReleaseChordModePreviewClip()
    {
        if (chordModePreviewClip == null) return;
        if (beatSource != null && beatSource.clip == chordModePreviewClip)
        {
            beatSource.Stop();
            beatSource.clip = null;
        }
        Destroy(chordModePreviewClip);
        chordModePreviewClip = null;
    }

    private void ReleaseChordModePadPreviewClip()
    {
        if (chordModePadPreviewClip == null) return;
        if (padSource != null) padSource.Stop();
        Destroy(chordModePadPreviewClip);
        chordModePadPreviewClip = null;
    }

    private float ApplyChordModeStyleTimbre(float sample, float note,
        float noteTime, float ageSteps)
    {
        MelodyStyleId renderStyle;
        if (chordModeStyleRenderActive)
            renderStyle = chordModeStyle;
        else if (committedChordModeData != null &&
                 committedChordModeData.usedChordMode)
            renderStyle = committedChordModeData.style;
        else
            return sample;

        var phase = 2f * Mathf.PI * note * noteTime;
        float shaped;
        if (renderStyle == MelodyStyleId.Sad)
        {
            var softSub = Mathf.Sin(phase * .5f) *
                          Mathf.Exp(-ageSteps * .13f) * .006f;
            shaped = sample * .78f + softSub;
        }
        else if (renderStyle == MelodyStyleId.Happy)
        {
            var brightPick = Mathf.Sin(phase * 2.01f) *
                             Mathf.Exp(-ageSteps * 1.45f) * .018f;
            shaped = sample * .92f + brightPick;
        }
        else if (renderStyle == MelodyStyleId.Dreamy)
        {
            var shimmer = (Mathf.Sin(phase * 2.003f) +
                           Mathf.Sin(phase * .501f + .8f)) *
                          Mathf.Exp(-ageSteps * .10f) * .009f;
            shaped = sample * .70f + shimmer;
        }
        else
        {
            shaped = (float)Math.Tanh(sample * 8.2f) * .18f;
        }
        return Mathf.Clamp(shaped, -.96f, .96f);
    }

    private static int PositiveChordModeModulo(int value, int length)
    {
        var result = value % length;
        return result < 0 ? result + length : result;
    }
}
