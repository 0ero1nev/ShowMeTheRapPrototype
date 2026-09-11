using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly ChordId[] DefaultChordModeProgression =
        { ChordId.Am, ChordId.F, ChordId.C, ChordId.G };

    private static readonly ChordId[][] ChordModeStyleProgressions =
    {
        new[] { ChordId.Am, ChordId.F, ChordId.C, ChordId.G },
        new[] { ChordId.Am, ChordId.Dm, ChordId.Am, ChordId.Em },
        new[] { ChordId.C, ChordId.G, ChordId.Am, ChordId.F },
        new[] { ChordId.C, ChordId.G, ChordId.F, ChordId.G }
    };

    private static readonly string[] ChordModePresetNames =
        { "SAD", "DARK", "DREAMY", "HYPE" };
    private static readonly string[] ChordModePresetNamesChinese =
        { "悲伤", "阴暗", "梦幻", "热血" };
    private static readonly string[] ChordModeStyleTraits =
        { "SLOW / FALLING", "LOW / TENSE", "HIGH / FLOATING", "FAST / RISING" };

    private readonly ChordMelodyGenerator chordMelodyGenerator =
        new ChordMelodyGenerator();
    private ChordId[] chordModeProgression =
        (ChordId[])DefaultChordModeProgression.Clone();
    private GeneratedMelody chordModeGeneratedMelody;
    private ChordModeData committedChordModeData;
    private AudioClip chordModePreviewClip;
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
        chordModeProgression = (ChordId[])data.progression.Clone();
        chordModeStyle = data.style;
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
        var gap = 5f;
        var tabWidth = (panel.width - 22f - gap) * .5f;
        var melodyTab = new Rect(panel.x + 11f, panel.y + 6f,
            tabWidth, 28f);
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
        EnsureChordModeMelody();
        if (beatSource != null) beatSource.Stop();
        if (!chordModeTutorialSeen)
            chordModeTutorialStep = 0;
        status = SettingsText(
            "和弦模式 · 选好预设与和弦后，点击试听。",
            "CHORD MODE · CHOOSE A PRESET AND CHORDS, THEN PRESS PREVIEW.");
    }

    private void CloseChordMode()
    {
        if (!chordModeOpen) return;
        chordModeOpen = false;
        chordModeReplaceConfirmationOpen = false;
        chordModeTutorialStep = -1;
        RestoreCommittedBeatAfterChordPreview(false);
    }

    private void DrawChordModeEditor(Rect panel)
    {
        var content = new Rect(panel.x + 11f, panel.y + 40f,
            panel.width - 22f, panel.height - 48f);
        GUI.color = new Color(.006f, .010f, .020f, .97f);
        GUI.DrawTexture(content, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .72f);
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
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = beatLavender;
        GUI.Label(new Rect(content.x + 8f, content.y + 9f,
            content.width - 16f, 14f),
            SettingsText("1. 旋律风格", "1. MELODY STYLE"), sectionStyle);
        GUI.color = Color.white;
        DrawChordModePresetRow(content, content.y + 28f);

        GUI.color = beatIce;
        GUI.Label(new Rect(content.x + 8f, content.y + 94f,
            content.width - 16f, 14f), SettingsText(
                "2. 和弦进行（4 小节）",
                "2. CHORD PROGRESSION (4 BARS)"), sectionStyle);
        GUI.color = Color.white;
        DrawChordModeProgressionRow(content, content.y + 113f);

        var actionsY = content.y + 190f;
        var actionWidth = (content.width - 22f) * .5f;
        if (DrawChordModeButton(new Rect(content.x + 8f, actionsY,
                actionWidth, 37f), SettingsText("播放试听", "PLAY PREVIEW"),
                false, beatIce))
            PreviewChordModeMelody();
        if (DrawChordModeButton(new Rect(content.x + 14f + actionWidth,
                actionsY, actionWidth, 37f),
                SettingsText("换一种", "VARIATION"), false, beatLavender))
        {
            chordModeVariationSeed++;
            AdvanceChordModePattern();
            RegenerateChordModeWithoutPreview();
        }

        var useRect = new Rect(content.x + 8f,
            content.yMax - 49f, content.width - 16f, 40f);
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
                width, 52f);
            var label = SettingsText(
                $"{ChordModePresetNamesChinese[index]}\n{ChordModeStyleTraits[index]}",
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
        chordModeProgression = (ChordId[])
            ChordModeStyleProgressions[index].Clone();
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
                width, 40f);
            if (DrawChordModeButton(rect,
                    $"{chordModeProgression[bar]}  >", false, beatIce))
            {
                chordModeProgression[bar] = (ChordId)(
                    ((int)chordModeProgression[bar] + 1) %
                    Enum.GetValues(typeof(ChordId)).Length);
                RegenerateChordModeWithoutPreview();
            }

            var barStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 8,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .68f);
            GUI.Label(new Rect(rect.x, rect.yMax + 3f, rect.width, 14f),
                SettingsText($"第 {bar + 1} 小节", $"BAR {bar + 1}"),
                barStyle);
            GUI.color = Color.white;
        }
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
                ? SettingsText("2  选择和弦", "2  PICK YOUR CHORDS")
                : SettingsText("3  生成旋律", "3  GENERATE");
        var body = chordModeTutorialStep == 0
            ? SettingsText("风格决定旋律如何运动，选好后点击试听。",
                "Style controls how the melody moves. Then press PREVIEW.")
            : chordModeTutorialStep == 1
                ? SettingsText("不懂乐理也没关系，选听起来顺耳的就好。",
                    "No music theory needed. Choose what sounds good.")
                : SettingsText("试听不同变化，满意后把它用作 Melody。",
                    "Preview variations, then use one as your melody.");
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
            ? new Color(edge.r * .20f, edge.g * .20f, edge.b * .20f, .98f)
            : new Color(.018f, .024f, .041f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected || hovered
            ? edge
            : new Color(edge.r, edge.g, edge.b, .48f);
        DrawOutline(rect, selected ? 2f : 1f);
        var style = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = rect.width < 75f ? 8 : 9,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(2, 2, 0, 0)
        };
        GUI.color = GUI.enabled ? Color.white : new Color(.42f, .44f, .50f);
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

    private void StopChordModePlaybackForSelection(bool beatNeedsRebuild)
    {
        if (beatSource != null) beatSource.Stop();
        if (chordModePreviewClip != null || beatNeedsRebuild)
            chordModeBeatNeedsRestore = true;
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

        ApplyGeneratedChordMelodyToGrid();
        var preview = LoadBeatClip(beatIndex, true);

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

    private static int PositiveChordModeModulo(int value, int length)
    {
        var result = value % length;
        return result < 0 ? result + length : result;
    }
}
