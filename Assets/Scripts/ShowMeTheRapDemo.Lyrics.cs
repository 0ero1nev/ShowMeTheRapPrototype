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
    private void EnterRecordingStudio(bool useLyricGuide)
    {
        // Enter with playback stopped, then bind the current saved/purchased
        // Beat so the player can preview or change the recording backing.
        beatSource.Stop();
        if (beatSource.clip != null) beatSource.time = 0f;
        vocalSource.Stop();
        transcriptionUsesLyricGuide = useLyricGuide && !string.IsNullOrWhiteSpace(lyrics);
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        liveTranscript = "";
        liveConfirmedTranscript = "";
        liveTentativeTranscript = "";
        livePreviousHypothesis = "";
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        liveTranscriptionStatus = transcriptionUsesLyricGuide
            ? Loc("lyrics.record.guide_on")
            : Loc("lyrics.record.freestyle_on");
        stage = Stage.Record;
        PrepareRecordingBackingSelection();
        status = Loc("lyrics.record.preparing");
        StartQwenLiveServer();
        BeginMicrophoneWarmup();
    }

    private void DrawLegacyLyrics()
    {
        SyncKnownDraftToLanguage();
        var pageEnabled = GUI.enabled;
        var plate = LyricPlateLocalRect();
        if (lyricHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, lyricHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // 顶部数码屏保留生成稿的实体边框，只覆盖会随任务变化的内容。
        DrawLyricDisplay(LyricPlateRect(607f, 70f, 128f, 56f),
            $"{beatBpms[beatIndex]} BPM", beatIce);
        DrawLyricDisplay(LyricPlateRect(762f, 70f, 129f, 56f),
            $"DRAFT {Mathf.Max(1, lyricsGeneration + 1):00}", beatIce);
        DrawLyricWaveDisplay(LyricPlateRect(918f, 70f, 307f, 56f));
        var languageDisplay = LyricPlateRect(1251f, 70f, 152f, 56f);
        DrawLyricDisplay(languageDisplay,
            $"{WhisperLanguageCode().ToUpperInvariant()} / OFFLINE", beatIce);
        if (!tutorialRunActive &&
            DrawLyricHotspot(languageDisplay, Loc("lyrics.tooltip.language")))
        {
            SetGameLanguage(
                (gameLanguageIndex + 1) % gameLanguageNames.Length);
        }

        // 左侧 CRT 是真正可编辑的歌词区。覆盖生成稿中的示例句，但保留玻璃与机身。
        var editorScreen = LyricPlateRect(94f, 218f, 880f, 444f);
        GUI.color = new Color(.006f, .020f, .034f, 1f);
        GUI.DrawTexture(editorScreen, whiteTexture);
        GUI.color = new Color(.23f, .74f, .82f, .055f);
        for (var y = editorScreen.y + 3f; y < editorScreen.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(editorScreen.x + 3f, y,
                editorScreen.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;

        var lyricLines = new List<string>(SplitLyricEditorLines(lyrics));
        if (pendingLyricEditorFocusLine >= 0)
            lyricEditorFirstLine = Mathf.Max(0,
                pendingLyricEditorFocusLine - 3);
        var maximumEditorStart = Mathf.Max(0, lyricLines.Count - 4);
        lyricEditorFirstLine = Mathf.Clamp(
            lyricEditorFirstLine, 0, maximumEditorStart);
        if (editorScreen.Contains(Event.current.mousePosition) &&
            Event.current.type == EventType.ScrollWheel &&
            lyricLines.Count > 4)
        {
            lyricEditorFirstLine = Mathf.Clamp(
                lyricEditorFirstLine +
                (Event.current.delta.y > 0f ? 1 : -1),
                0, maximumEditorStart);
            Event.current.Use();
        }
        var rhymeEndings = CurrentTaskRhymeEndings();
        for (var visibleLine = 0; visibleLine < 4; visibleLine++)
        {
            var line = lyricEditorFirstLine + visibleLine;
            var numberRect = LyricPlateRect(
                108f, 257f + visibleLine * 96f, 70f, 54f);
            var lyricRow = LyricPlateRect(
                184f, 257f + visibleLine * 96f, 750f, 54f);
            GUI.Label(numberRect, $"{line + 1:00}", lyricLineNumberStyle);
            var controlName = $"LyricEditorLine{line}";
            var inputEventType = Event.current.type;
            var inputEventCharacter = Event.current.character;
            if (GUI.GetNameOfFocusedControl() == controlName &&
                Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return ||
                 Event.current.keyCode == KeyCode.KeypadEnter))
            {
                var nextLine = line + 1;
                lyricLines.Insert(nextLine, "");
                pendingLyricEditorFocusLine = nextLine;
                Event.current.Use();
            }
            GUI.SetNextControlName(controlName);
            var previousLine = lyricLines[line];
            lyricLines[line] = GUI.TextField(lyricRow, previousLine, 96,
                lyricEditorStyle);
            if (pendingLyricEditorFocusLine == line)
            {
                GUI.FocusControl(controlName);
                pendingLyricEditorFocusLine = -1;
            }

            var cleanLine = lyricLines[line].Trim()
                .TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            var rhymeIndex = rhymeEndings.Length > 0
                ? line % rhymeEndings.Length : -1;
            var rhymeMatched = rhymeIndex >= 0 &&
                               cleanLine.EndsWith(rhymeEndings[rhymeIndex],
                                   StringComparison.Ordinal);
            DrawReactiveInputFx(controlName, lyricRow, lyricEditorStyle,
                previousLine, lyricLines[line], inputEventType,
                inputEventCharacter, beatIce, rhymeMatched);
            GUI.color = rhymeMatched ? beatIce :
                new Color(beatLavender.r, beatLavender.g, beatLavender.b, .30f);
            GUI.DrawTexture(new Rect(lyricRow.xMax - 7f, lyricRow.center.y - 3f,
                5f, 5f), whiteTexture);
            GUI.color = Color.white;
        }
        var addLineRect = LyricPlateRect(790f, 621f, 144f, 34f);
        GUI.color = beatIce;
        GUI.Label(addLineRect, "+ ADD LINE", phoneNavStyle);
        GUI.color = Color.white;
        if (GUI.Button(addLineRect,
                new GUIContent("", Loc("lyrics.tooltip.add_line")),
                GUIStyle.none))
        {
            lyricLines.Add("");
            lyricEditorFirstLine = Mathf.Max(0, lyricLines.Count - 4);
            pendingLyricEditorFocusLine = lyricLines.Count - 1;
        }
        lyrics = JoinLyricEditorLines(lyricLines);
        tutorialLyricsTextRect = TutorialContentRect(editorScreen);

        // 右侧任务卡：一句话说明、当前关键词、韵脚和实时写词完成度。
        var briefScreen = LyricPlateRect(1058f, 207f, 520f, 105f);
        GUI.color = new Color(.008f, .016f, .027f, 1f);
        GUI.DrawTexture(briefScreen, whiteTexture);
        GUI.color = Color.white;
        var briefText = specialDissActive
            ? $"VS. {DissOpponent}\n{DissDossier.Replace("\n", "  ")}"
            : $"{CurrentBriefTitle()}\n{CurrentBriefDescription()}";
        GUI.Label(new Rect(briefScreen.x + 11f, briefScreen.y + 8f,
            briefScreen.width - 22f, briefScreen.height - 16f),
            briefText, lyricBriefStyle);
        if (specialDissActive)
            GUI.Label(briefScreen, new GUIContent("", DissDossier), GUIStyle.none);

        var endings = CurrentTaskRhymeEndings();
        var keywordLabels = new[]
        {
            CurrentKeyword(),
            endings.Length > 0 ? endings[0] : Loc("lyrics.rhyme"),
            endings.Length > 1 ? endings[1] : Loc("lyrics.rhyme"),
            endings.Length > 2 ? endings[2] : Loc("lyrics.rhyme")
        };
        for (var index = 0; index < keywordLabels.Length; index++)
        {
            var key = LyricPlateRect(1032f + index * 143f, 354f, 128f, 100f);
            DrawLyricKeywordKey(key, keywordLabels[index], index == 0);
        }

        var rhymeScore = CurrentLyricDraftScore();
        DrawLyricRhymeMeter(rhymeScore);
        DrawLyricTaskData(rhymeScore);

        if (specialDissActive)
        {
            var cassette = LyricPlateRect(1288f, 630f, 292f, 190f);
            if (DrawLyricHotspot(cassette,
                    beatSource.isPlaying
                        ? Loc("lyrics.tooltip.pause_beat")
                        : Loc("lyrics.tooltip.play_beat")))
            {
                if (beatSource.isPlaying) beatSource.Pause();
                else beatSource.UnPause();
                status = beatSource.isPlaying ? "DISS PROGRAM BEAT // PLAY" : "DISS PROGRAM BEAT // PAUSE";
            }
        }

        // 底部按键直接落在生成稿的实体按钮上，点击区域与视觉完全一致。
        var backRect = LyricPlateRect(38f, 710f, 176f, 178f);
        if (DrawLyricPlateButton(backRect, beatRose, Loc("lyrics.button.back")))
        {
            NavigateBack();
            return;
        }

        var newDraftRect = LyricPlateRect(238f, 710f, 224f, 178f);
        tutorialLyricsGenerateRect = TutorialContentRect(newDraftRect);
        if (DrawLyricPlateButton(newDraftRect, beatIce,
                lyricsAiGenerating
                    ? Loc("lyrics.button.writer_busy")
                    : Loc("lyrics.button.new_draft")) &&
            !lyricsAiGenerating)
            RequestNewLyrics();

        GUI.enabled = pageEnabled && !string.IsNullOrWhiteSpace(lyrics);
        var keepDraftRect = LyricPlateRect(474f, 710f, 224f, 178f);
        tutorialLyricsContinueRect = TutorialContentRect(keepDraftRect);
        if (DrawLyricPlateButton(keepDraftRect, beatLavender,
                Loc("lyrics.button.keep")))
            EnterRecordingStudio(true);
        GUI.enabled = pageEnabled;

        var freestyleRect = LyricPlateRect(704f, 710f, 304f, 178f);
        if (DrawLyricPlateButton(freestyleRect, beatRose,
                Loc("lyrics.button.freestyle")))
            EnterRecordingStudio(false);

        if (lyricsAiGenerating)
        {
            GUI.color = new Color(.006f, .014f, .025f, .78f);
            GUI.DrawTexture(LyricPlateRect(305f, 420f, 450f, 86f), whiteTexture);
            GUI.color = beatIce;
            GUI.Label(LyricPlateRect(322f, 435f, 416f, 54f),
                Loc("lyrics.writer.online"), beatButtonLabelStyle);
            GUI.color = Color.white;
        }
    }

    private static Rect LyricPlateLocalRect()
    {
        return new Rect(0f, 44f, 1180f, 664f);
    }

    private static Rect LyricPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = LyricPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private static string[] SplitLyricEditorLines(string draft)
    {
        var normalized = (draft ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        var sourceLines = normalized.Split(new[] { '\n' },
            StringSplitOptions.None);
        var result = new string[Mathf.Max(4, sourceLines.Length)];
        for (var index = 0; index < result.Length; index++)
            result[index] = index < sourceLines.Length
                ? sourceLines[index]
                : "";
        return result;
    }

    private static string JoinLyricEditorLines(IList<string> lines)
    {
        var builder = new StringBuilder();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index > 0) builder.Append('\n');
            builder.Append(lines[index] ?? "");
        }
        return builder.ToString();
    }

    private void DrawLyricDisplay(Rect rect, string value, Color accentColor)
    {
        var screen = DrawLyricScreenSurface(rect);
        GUI.color = accentColor;
        GUI.Label(new Rect(screen.x + 4f, screen.y + 2f,
            screen.width - 8f, screen.height - 4f), value, phoneButtonLabelStyle);
        GUI.color = Color.white;
    }

    private Rect DrawLyricScreenSurface(Rect rect)
    {
        // Callers pass the pixel-measured black-glass interior, not the outer
        // metal module. Repaint that exact area so live values never cover the
        // bevel or sit above the display opening.
        var screen = rect;
        GUI.color = new Color(.003f, .010f, .021f, 1f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .032f);
        for (var y = screen.y + 2f; y < screen.yMax - 1f; y += 4f)
            GUI.DrawTexture(new Rect(screen.x + 2f, y,
                screen.width - 4f, 1f), whiteTexture);
        GUI.color = new Color(.42f, .72f, .80f, .10f);
        GUI.DrawTexture(new Rect(screen.x + 2f, screen.y + 2f,
            1f, screen.height - 4f), whiteTexture);
        GUI.color = Color.white;
        return screen;
    }

    private void DrawLyricWaveDisplay(Rect rect)
    {
        var screen = DrawLyricScreenSurface(rect);
        var time = beatSource != null && beatSource.clip != null
            ? beatSource.time
            : 0f;
        var wholeSeconds = Mathf.Max(0, Mathf.FloorToInt(time));
        var minutes = wholeSeconds / 60;
        var seconds = wholeSeconds % 60;
        var frames = Mathf.Clamp(Mathf.FloorToInt((time - wholeSeconds) * 30f),
            0, 29);
        var waveform = new Rect(screen.x + 8f, screen.y + 6f,
            screen.width * .60f, screen.height - 12f);
        DrawBeatWaveform(waveform);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
        GUI.DrawTexture(new Rect(screen.x + screen.width * .65f, screen.y + 7f,
            1f, screen.height - 14f), whiteTexture);
        GUI.color = beatIce;
        GUI.Label(new Rect(screen.x + screen.width * .66f, screen.y + 2f,
                screen.width * .33f, screen.height - 4f),
            $"{minutes:00}:{seconds:00}:{frames:00}", phoneButtonLabelStyle);
        GUI.color = Color.white;
    }

    private void DrawLyricKeywordKey(Rect rect, string label, bool primary)
    {
        // 底板已经包含立体键帽、斜边和投影；这里只重铺中央文字面，
        // 避免动态内容把整颗实体按钮重新画成扁平色块。
        var face = new Rect(
            rect.x + Mathf.Max(7f, rect.width * .09f),
            rect.y + Mathf.Max(7f, rect.height * .12f),
            rect.width - Mathf.Max(14f, rect.width * .18f),
            rect.height - Mathf.Max(15f, rect.height * .24f));
        GUI.color = new Color(.035f, .029f, .055f, 1f);
        GUI.DrawTexture(face, whiteTexture);
        GUI.color = new Color(.20f, .15f, .27f, .78f);
        GUI.DrawTexture(new Rect(face.x + 1f, face.y + 1f,
            face.width - 2f, 1f), whiteTexture);
        GUI.color = new Color(.006f, .006f, .014f, .72f);
        GUI.DrawTexture(new Rect(face.x + 2f, face.yMax - 3f,
            face.width - 4f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(face.xMax - 3f, face.y + 2f,
            2f, face.height - 4f), whiteTexture);

        var indicator = new Rect(face.x + 7f, face.y + 7f, 5f, 5f);
        GUI.color = primary ? beatIce : new Color(.34f, .22f, .42f);
        GUI.DrawTexture(indicator, whiteTexture);
        GUI.color = primary
            ? new Color(.74f, .94f, .98f)
            : new Color(.82f, .76f, .87f);
        GUI.Label(new Rect(face.x + 5f, face.y + 5f,
            face.width - 10f, face.height - 10f), label, phoneNavStyle);
        GUI.color = Color.white;
    }

    private int CurrentLyricDraftScore()
    {
        if (UsesLyricPhraseBuilder())
            return CurrentPhraseBuilderScore();
        var draft = lyrics ?? "";
        var score = Mathf.Clamp(draft.Length / 2, 0, 28);
        if (KeywordMatched(draft, CurrentKeyword())) score += 24;
        var lines = draft.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        var endings = CurrentTaskRhymeEndings();
        for (var index = 0; index < lines.Length && endings.Length > 0; index++)
        {
            var line = lines[index].Trim().TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (line.EndsWith(endings[index % endings.Length], StringComparison.Ordinal))
                score += 12;
        }
        return Mathf.Clamp(score, 0, 100);
    }

    private void DrawLyricTaskData(int score)
    {
        var draftLines = SplitLyricEditorLines(lyrics);
        var writtenLines = 0;
        for (var index = 0; index < draftLines.Length; index++)
            if (!string.IsNullOrWhiteSpace(draftLines[index]))
                writtenLines++;

        var rhymeMatches = 0;
        var endings = CurrentTaskRhymeEndings();
        for (var index = 0;
             index < draftLines.Length && endings.Length > 0;
             index++)
        {
            var line = (draftLines[index] ?? "").Trim()
                .TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (!string.IsNullOrWhiteSpace(line) &&
                line.EndsWith(endings[index % endings.Length], StringComparison.Ordinal))
                rhymeMatches++;
        }

        // The new plate has a dedicated TASK DATA LCD. Repaint only its glass
        // interior so the baked example values never remain behind live data.
        var screen = LyricPlateRect(1037f, 672f, 213f, 143f);
        GUI.color = new Color(.003f, .012f, .021f, .98f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .032f);
        for (var y = screen.y + 2f; y < screen.yMax - 1f; y += 4f)
            GUI.DrawTexture(new Rect(screen.x + 2f, y,
                screen.width - 4f, 1f), whiteTexture);

        GUI.color = new Color(.63f, .87f, .91f);
        GUI.Label(new Rect(screen.x + 9f, screen.y + 7f,
                screen.width - 18f, screen.height - 14f),
            $"LINES WRITTEN  {writtenLines}\n" +
            $"KEYWORD HIT    {(KeywordMatched(lyrics ?? "", CurrentKeyword()) ? "YES" : "NO")}\n" +
            $"RHYME MATCHES  {rhymeMatches}\n" +
            $"DRAFT SCORE    {score}%",
            lyricBriefStyle);
        GUI.color = Color.white;
    }

    private void DrawLyricRhymeMeter(int score)
    {
        // Every segment is inset into a slot that already exists in the hardware
        // artwork. Painting only the slot interior keeps its bevel, gap and glass
        // reflections instead of laying a flat progress bar over the panel.
        const int segmentCount = 17;
        var litSegments = Mathf.RoundToInt(score / 100f * segmentCount);
        for (var index = 0; index < segmentCount; index++)
        {
            // Pixel-measured from the actual 1672×941 plate. Only repaint the
            // luminous inner face (x 1062..1076, y 526..556). The slot pitch is
            // 24.0625 px across the full row; rounding it to 25 or 26 caused
            // the progressively larger drift visible near STRONG.
            var sourceX = Mathf.Round(1062f + index * 24.0625f);
            var segment = LyricPlateRect(sourceX, 526f, 15f, 31f);
            var lit = index < litSegments;

            GUI.color = lit
                ? (index >= 14 ? beatRose : beatIce)
                : new Color(.024f, .032f, .064f, 1f);
            GUI.DrawTexture(segment, whiteTexture);

            var face = new Rect(segment.x + 1f, segment.y + 1f,
                Mathf.Max(1f, segment.width - 2f),
                Mathf.Max(1f, segment.height - 2f));
            GUI.color = lit
                ? (index >= 14
                    ? new Color(beatRose.r, beatRose.g, beatRose.b, .86f)
                    : new Color(beatIce.r, beatIce.g, beatIce.b, .86f))
                : new Color(.040f, .055f, .095f, 1f);
            GUI.DrawTexture(face, whiteTexture);

            GUI.color = lit
                ? new Color(1f, 1f, 1f, .34f)
                : new Color(.20f, .25f, .36f, .12f);
            GUI.DrawTexture(new Rect(face.x + 1f, face.y + 1f,
                Mathf.Max(1f, face.width - 2f), 1f), whiteTexture);
            GUI.DrawTexture(new Rect(face.x + 1f, face.y + 2f,
                1f, Mathf.Max(1f, face.height - 4f)), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .28f);
            GUI.DrawTexture(new Rect(face.x + 1f, face.yMax - 2f,
                Mathf.Max(1f, face.width - 2f), 1f), whiteTexture);
        }

        // The baked mock-up contains "78%"; cover its complete LCD cell before
        // drawing the live value so no old digit can remain at the right edge.
        var scoreWell = LyricPlateRect(1498f, 512f, 96f, 50f);
        GUI.color = new Color(.002f, .010f, .020f, 1f);
        GUI.DrawTexture(scoreWell, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(scoreWell, $"{score}%", beatButtonLabelStyle);
        GUI.color = Color.white;
        GUI.Label(LyricPlateRect(1038f, 497f, 568f, 92f), new GUIContent("",
            $"草稿完成度 {score}%\n命中任务关键词和每行韵脚会提高录音分数"),
            GUIStyle.none);
    }

    private bool DrawLyricPlateButton(Rect rect, Color accentColor, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
                pressed ? .30f : .18f);
            GUI.DrawTexture(new Rect(rect.x - 9f, rect.y - 8f + (pressed ? 2f : 0f),
                rect.width + 18f, rect.height + 16f), studioLampGlowTexture);
        }
        if (pressed)
        {
            GUI.color = new Color(.005f, .004f, .012f, .30f);
            GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 6f,
                rect.width - 10f, rect.height - 10f), whiteTexture);
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .42f);
            GUI.DrawTexture(new Rect(rect.x + 10f, rect.y + 9f,
                rect.width - 20f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawLyricHotspot(Rect rect, string tooltip)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        if (hovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            UseHandCursor(rect);
        }
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

}
