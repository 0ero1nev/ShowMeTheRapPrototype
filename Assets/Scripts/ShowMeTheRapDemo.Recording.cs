using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo
{
    private const int TranscriptViewportPageSize = 4;
    private string recordingBackingMusicFileId = "";
    private bool recordingBackingEnabled;
    private bool recordedTakeUsedBacking;

    private void ResetActiveRecordingTakeForEntry()
    {
        // The library owns saved takes. The booth fields below describe only
        // the take currently being recorded/reviewed, so a trip through the
        // lyric editor must begin a fresh session instead of resurfacing the
        // previous session's clip and transcript.
        CancelFinalTranscription();
        CancelLiveTranscription(true);
        vocalClip = null;
        autoToneClip = null;
        vocalIsFallback = false;
        quietModeTake = false;
        currentVocalMusicFileId = "";
        transcribingVocalMusicFileId = "";
        transcribedLyrics = "";
        transcriptionStatus = SettingsText("尚未分析实际唱词",
            "VOCAL TRANSCRIPT NOT ANALYZED YET");
        isTranscribing = false;
        isPreparingRecordedTake = false;
        recordingBackingEnabled = false;
        recordedTakeUsedBacking = false;
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        ResetFlowScore();
    }

    private void DrawRecord()
    {
        var pageEnabled = GUI.enabled;
        var elapsed = isRecording ? Time.time - recordStartedAt : 0f;
        var plate = RecordPlateLocalRect();
        if (recordHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, recordHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // Top rack displays.
        var boothTitleStyle = new GUIStyle(beatHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(RecordPlateRect(88f, 67f, 442f, 68f),
            "UNDERGO // VOCAL BOOTH", boothTitleStyle,
            new Color(.90f, .84f, .96f));
        GUI.color = Color.white;
        DrawRecordingBackingSelector(pageEnabled);
        DrawRecordMiniWaveform(RecordPlateRect(892f, 76f, 202f, 48f),
            isRecording ? liveInputLevel : .08f);
        GUI.Label(RecordPlateRect(1087f, 69f, 132f, 62f),
            isArmingRecording && countInBeat > 0
                ? "STANDBY"
                : FormatRecordingTime(
                    Mathf.Clamp(elapsed, 0f, MaximumRecordingSeconds)),
            phoneNavStyle);
        GUI.Label(RecordPlateRect(1232f, 69f, 190f, 62f),
            $"{(transcriptionUsesLyricGuide ? WhisperLanguageCode().ToUpperInvariant() : "AUTO")} / OFFLINE",
            phoneNavStyle);
        GUI.color = Color.white;

        var showingRecordedTranscript = !isRecording && !isArmingRecording &&
                                        vocalClip != null &&
                                        !string.IsNullOrWhiteSpace(transcribedLyrics);
        GUI.color = beatLavender;
        GUI.Label(RecordPlateRect(230f, 167f, 440f, 36f),
            !transcriptionUsesLyricGuide && ScoresStandardTaskTheme()
                ? SettingsText(
                    $"自由发挥 // 任务关键词：{CurrentKeyword()}",
                    $"FREESTYLE // TASK KEYWORD: {CurrentKeyword().ToUpperInvariant()}")
                : showingRecordedTranscript
                ? SettingsText("录制后的识别结果", "RECORDED TRANSCRIPT")
                : !isRecording && !isArmingRecording && vocalClip != null &&
                  isTranscribing
                    ? SettingsText("正在识别录音……", "ANALYZING RECORDING...")
                    : !isRecording && !isArmingRecording && vocalClip != null
                        ? SettingsText("录制后的识别结果", "RECORDED TRANSCRIPT")
                    : transcriptionUsesLyricGuide
                        ? SettingsText("歌词提示 // 按自己的方式演唱",
                            "LYRIC GUIDE // PERFORM IT YOUR WAY")
                        : "FREESTYLE // LIVE TRANSCRIPT",
            phoneNavStyle);
        GUI.Label(RecordPlateRect(925f, 167f, 190f, 36f),
            isArmingRecording
                ? "INPUT // STANDBY"
                : "INPUT // LIVE",
            phoneNavStyle);
        if (isTranscribing)
            DrawRecordTranscriptionActivity(
                RecordPlateRect(675f, 173f, 70f, 24f));
        GUI.color = Color.white;

        // The guide is a stable reading aid. Recognition replaces it only
        // after a take; no live color is used as evidence of lyric accuracy.
        var recordLyricRows = BuildRecordLyricRows();
        var wrappedLyricStyle = new GUIStyle(liveTranscriptStyle)
        {
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 4, 0, 0),
            fontSize = UsesEnglishContent() ? 16 : 18
        };
        for (var line = 0; line < recordLyricRows.Length; line++)
        {
            var rowY = 248f + line * 82f;
            var numberRect = RecordPlateRect(104f, rowY, 58f, 72f);
            var lyricRow = RecordPlateRect(166f, rowY, 562f, 72f);
            var displayLineNumber = transcriptViewportStart + line + 1;
            GUI.Label(numberRect,
                displayLineNumber <= transcriptViewportTotalRows
                    ? $"{displayLineNumber:00}" : "",
                lyricLineNumberStyle);
            var rowContent = new GUIContent(recordLyricRows[line]);
            var rowStyle = FitRecordLyricRowStyle(
                wrappedLyricStyle, rowContent, lyricRow);
            GUI.Label(lyricRow, rowContent, rowStyle);
        }
        GUI.color = new Color(.44f, .53f, .62f);
        var recordStatusText = isArmingRecording
                ? Loc("record.status.get_ready")
                : isRecording
                    ? transcriptionUsesLyricGuide
                        ? LocFormat("record.status.recording", elapsed)
                        : LocFormat("record.status.recording", elapsed)
                    : vocalClip != null
                        ? isTranscribing
                            ? LocFormat("record.status.take_analyzing", vocalClip.length)
                            : !string.IsNullOrWhiteSpace(transcribedLyrics)
                                ? LocFormat("record.status.score", flowScore,
                                      recordingTaskRelevanceScore >= 0
                                          ? recordingTaskRelevanceScore.ToString("000") : "--",
                                      flowRhymeHits,
                                      flowRhymeBonus)
                                : LocFormat("record.status.take_ready", vocalClip.length)
                        : transcriptionUsesLyricGuide
                            ? Loc("record.status.guide_idle")
                            : Loc("record.status.freestyle_idle");
        var recordStatusRect = RecordPlateRect(100f, 578f,
            transcriptViewportTotalRows > TranscriptViewportPageSize
                ? 438f : 635f, 46f);
        var recordStatusStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var recordStatusContent = new GUIContent(recordStatusText);
        while (recordStatusStyle.fontSize > 8 &&
               recordStatusStyle.CalcSize(recordStatusContent).x >
               recordStatusRect.width)
            recordStatusStyle.fontSize--;
        GUI.Label(recordStatusRect, recordStatusContent, recordStatusStyle);
        DrawRecordTranscriptPager();

        if (vocalClip == null)
        {
            var deliveryHintStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = UsesEnglishContent() ? 10 : 11,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = true,
                padding = new RectOffset(8, 8, 2, 2)
            };
            DrawPinnedLabel(RecordPlateRect(100f, 638f, 1085f, 61f),
                Loc("record.hyper_vocal_delivery_hint"), deliveryHintStyle,
                new Color(.72f, .88f, .92f));
        }

        // Live waveform, clock and input strips.
        var recordWaveformRect = RecordPlateRect(850f, 233f, 335f, 270f);
        DrawRecordWaveform(recordWaveformRect,
            isRecording ? liveInputLevel : vocalClip != null ? .12f : .035f);
        if (isArmingRecording && countInBeat > 0)
            DrawRecordCountdownOverlay(recordWaveformRect);
        GUI.color = new Color(.50f, .48f, .58f);
        GUI.Label(RecordPlateRect(858f, 490f, 320f, 28f),
            "00:00                 00:30                 01:00", phoneNavStyle);
        GUI.color = Color.white;
        DrawRecordLevelStrip(RecordPlateRect(930f, 550f, 245f, 28f),
            beatSource.isPlaying ? .68f : .12f, beatIce);
        DrawRecordLevelStrip(RecordPlateRect(930f, 606f, 245f, 28f),
            Mathf.Clamp01(liveInputLevel * 24f), beatRose);
        GUI.color = new Color(.74f, .68f, .76f);
        GUI.Label(RecordPlateRect(852f, 548f, 80f, 30f), "BEAT", phoneNavStyle);
        GUI.Label(RecordPlateRect(852f, 604f, 80f, 30f), "VOICE", phoneNavStyle);

        // Performance feedback must compete with the lyric CRT for attention.
        // Use a bright live instrument hierarchy instead of a passive text log.
        DrawProminentFlowScorePanel();
        var cassetteRect = RecordPlateRect(1430f, 38f, 190f, 118f);
        if (autoToneUnlocked &&
            DrawLyricHotspot(cassetteRect,
                autoToneEnabled ? "关闭 AUTO TUNE" : "开启 AUTO TUNE"))
            ToggleAutoTone();

        DrawRecordingControls(pageEnabled);
        DrawLowVoiceWarningOverlay();
    }

    private void DrawRecordingControls(bool pageEnabled)
    {
        // RECORD starts both the first take and subsequent takes.
        var backRect = RecordPlateRect(255f, 735f, 155f, 175f);
        var playRect = RecordPlateRect(450f, 735f, 185f, 175f);
        var recordRect = RecordPlateRect(675f, 710f, 290f, 205f);
        var quietRect = RecordPlateRect(1207f, 735f, 190f, 175f);
        var mixRect = RecordPlateRect(1418f, 735f, 182f, 175f);

        GUI.enabled = pageEnabled && !isArmingRecording;
        if (DrawRecordPlateButton(backRect, Loc("record.control.back"), beatLavender, true))
            NavigateBack();

        var previewing = vocalSource.isPlaying || beatSource.isPlaying;
        if (DrawRecordPlateButton(playRect,
                previewing ? Loc("record.control.stop") : Loc("record.control.play_beat"),
                beatIce, true))
        {
            if (previewing)
            {
                var backingWasPlaying = beatSource.isPlaying;
                StopTakePreview();
                if (backingWasPlaying) recordingBackingEnabled = false;
            }
            else if (vocalClip != null && beatSource.clip != null)
            {
                EnableSelectedBackingForRecording();
                PlayTakeTogether();
            }
            else if (vocalClip != null)
            {
                recordingBackingEnabled = false;
                PlayVocalSolo();
            }
            else if (beatSource.clip != null)
            {
                EnableSelectedBackingForRecording();
                beatSource.time = 0f;
                beatSource.Play();
            }
            else
                status = SettingsText(
                    "没有可播放的伴奏 · 仍可直接录制纯人声",
                    "NO BACKING TO PLAY · YOU CAN STILL RECORD VOCALS");
            if (tutorialRunActive && vocalClip != null)
                tutorialTakePreviewed = true;
        }
        tutorialTakePreviewRect = TutorialContentRect(playRect);

        var recordButtonLabel = isArmingRecording
            ? Loc("record.control.cancel")
            : isRecording ? Loc("record.control.stop") : Loc("record.control.record");
        if (DrawRecordPlateButton(recordRect,
                recordButtonLabel, beatRose, true, true))
        {
            if (isRecording) StopRecording();
            else StartRecording();
        }
        if (vocalClip == null)
            tutorialRecordStartRect = TutorialContentRect(recordRect);

        // Quiet Mode is not part of the current playable feature set. Keep
        // the baked hardware key visible, but render it disabled and do not
        // attach an action until the mode is actually implemented for release.
        DrawRecordPlateButton(quietRect, Loc("record.control.quiet_mode"), beatLavender,
            false, false, RecordPlateRect(1231f, 748f, 115f, 112f));
        var saveTakeLabel = isTranscribing
            ? SettingsText("转录中…\n请稍候", "TRANSCRIBING…\nPLEASE WAIT")
            : Loc("record.control.save_take");
        if (DrawRecordPlateButton(mixRect, saveTakeLabel, beatRose,
                vocalClip != null && !isRecording && !isPreparingRecordedTake &&
                !isTranscribing,
                false, RecordPlateRect(1432f, 748f, 137f, 112f)))
            SaveCurrentVocalTake();
        tutorialTakeUseRect = TutorialContentRect(mixRect);
        GUI.enabled = pageEnabled;
    }

    private void DrawRecordingBackingSelector(bool pageEnabled)
    {
        var selector = RecordPlateRect(558f, 54f, 326f, 91f);
        var previous = RecordPlateRect(568f, 62f, 66f, 75f);
        var display = RecordPlateRect(638f, 62f, 166f, 75f);
        var next = RecordPlateRect(808f, 62f, 66f, 75f);
        var file = FindFileForRecordingBacking();
        var displayName = file != null
            ? Path.GetFileNameWithoutExtension(file.displayName)
            : SettingsText("无可用伴奏", "NO BACKING AVAILABLE");
        var bpm = CurrentRecordingBackingBpm();
        var selectorEnabled = pageEnabled && !isRecording &&
                              !isArmingRecording &&
                              !dissBattleOpen && file != null;
        var previousHovered = selectorEnabled &&
                              previous.Contains(Event.current.mousePosition);
        var nextHovered = selectorEnabled &&
                          next.Contains(Event.current.mousePosition);
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 2.4f) * .12f;

        GUI.color = new Color(.008f, .018f, .028f, .98f);
        GUI.DrawTexture(selector, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            selectorEnabled ? pulse : .32f);
        DrawOutline(selector, 2f);

        GUI.color = previousHovered
            ? new Color(beatIce.r, beatIce.g, beatIce.b, .32f)
            : new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
        GUI.DrawTexture(previous, whiteTexture);
        GUI.color = nextHovered
            ? new Color(beatIce.r, beatIce.g, beatIce.b, .32f)
            : new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
        GUI.DrawTexture(next, whiteTexture);
        GUI.color = new Color(.003f, .010f, .017f, .98f);
        GUI.DrawTexture(display, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .72f);
        DrawOutline(previous, 1f);
        DrawOutline(display, 1f);
        DrawOutline(next, 1f);

        var arrowStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var headingStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(1, 1, 3, 0)
        };
        var nameStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0)
        };
        var bpmStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.LowerCenter,
            fontSize = 9,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 4)
        };

        GUI.color = selectorEnabled
            ? beatIce : new Color(.34f, .40f, .44f);
        GUI.Label(previous, "<", arrowStyle);
        GUI.Label(next, ">", arrowStyle);
        GUI.Label(new Rect(display.x, display.y, display.width,
                display.height * .30f),
            SettingsText("选择伴奏", "CHOOSE BACKING"), headingStyle);
        GUI.Label(new Rect(display.x, display.y + display.height * .23f,
                display.width, display.height * .48f),
            displayName, nameStyle);
        GUI.Label(display, bpm > 0f
            ? $"{Mathf.RoundToInt(bpm)} BPM"
            : "-- BPM", bpmStyle);
        GUI.color = Color.white;

        var previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && selectorEnabled;
        if (GUI.enabled)
        {
            UseHandCursor(previous);
            UseHandCursor(next);
        }
        if (UiButton(previous, new GUIContent("",
                SettingsText("上一首伴奏", "PREVIOUS BACKING")),
                GUIStyle.none))
            CycleRecordingBacking(-1);
        if (UiButton(next, new GUIContent("",
                SettingsText("下一首伴奏", "NEXT BACKING")),
                GUIStyle.none))
            CycleRecordingBacking(1);
        GUI.enabled = previousEnabled;
    }

    private List<MusicFileData> RecordingBackingFiles()
    {
        EnsureFirstChapterMusicLibrary();
        var files = new List<MusicFileData>();
        for (var index = 0; index < firstChapterMusicLibrary.Count; index++)
        {
            var file = firstChapterMusicLibrary[index];
            if (file == null || file.type != MusicFileType.Beat) continue;
            EnsureMusicFileClip(file);
            if (file.clip != null) files.Add(file);
        }
        return files;
    }

    private MusicFileData FindFileForRecordingBacking()
    {
        if (string.IsNullOrEmpty(recordingBackingMusicFileId)) return null;
        var file = FindMusicFile(recordingBackingMusicFileId);
        return file != null && file.type == MusicFileType.Beat ? file : null;
    }

    private void PrepareRecordingBackingSelection()
    {
        var files = RecordingBackingFiles();
        var selected = FindFileForRecordingBacking();
        if (selected == null && beatSource != null && beatSource.clip != null)
        {
            for (var index = files.Count - 1; index >= 0; index--)
            {
                if (files[index].clip != beatSource.clip) continue;
                selected = files[index];
                break;
            }
        }
        if (selected == null && files.Count > 0)
            selected = files[files.Count - 1];
        if (selected == null)
        {
            ClearRecordingBackingSelection();
            return;
        }
        ApplyRecordingBacking(selected, false);
    }

    private void CycleRecordingBacking(int direction)
    {
        var files = RecordingBackingFiles();
        if (files.Count == 0)
        {
            ClearRecordingBackingSelection();
            status = SettingsText(
                "没有可用伴奏：请先保存 Beat 或在商店购买",
                "NO BACKING AVAILABLE: SAVE OR PURCHASE A BEAT FIRST");
            return;
        }

        var current = files.FindIndex(file =>
            file.id == recordingBackingMusicFileId);
        if (current < 0) current = direction > 0 ? -1 : 0;
        var selected = files[PositiveModulo(current + direction, files.Count)];
        ApplyRecordingBacking(selected, true);
    }

    private void ApplyRecordingBacking(MusicFileData file, bool playPreview)
    {
        if (file == null || beatSource == null) return;
        EnsureMusicFileClip(file);
        if (file.clip == null) return;
        StopTakePreview();
        recordingBackingMusicFileId = file.id;
        // Browsing can preview a Beat, but only the dedicated PLAY control
        // opts that Beat into the next recording.
        recordingBackingEnabled = false;
        beatSource.clip = file.clip;
        beatSource.loop = true;
        beatSource.volume = .55f;
        beatSource.time = 0f;
        if (playPreview) beatSource.Play();
        status = SettingsText(
            $"录音伴奏：{Path.GetFileNameWithoutExtension(file.displayName)} · {Mathf.RoundToInt(file.bpm)} BPM",
            $"RECORDING BACKING: {Path.GetFileNameWithoutExtension(file.displayName)} · {Mathf.RoundToInt(file.bpm)} BPM");
    }

    private void ClearRecordingBackingSelection()
    {
        recordingBackingMusicFileId = "";
        recordingBackingEnabled = false;
        if (beatSource == null) return;
        beatSource.Stop();
        beatSource.clip = null;
    }

    private float CurrentRecordingBackingBpm()
    {
        var file = FindFileForRecordingBacking();
        return file != null && file.bpm > 0f
            ? file.bpm
            : 0f;
    }

    private static GUIStyle FitRecordLyricRowStyle(GUIStyle source,
        GUIContent content, Rect rect)
    {
        var fitted = new GUIStyle(source);
        const int minimumFontSize = 12;
        while (fitted.fontSize > minimumFontSize &&
               fitted.CalcHeight(content, rect.width) > rect.height)
            fitted.fontSize--;
        return fitted;
    }

    private static Rect RecordPlateLocalRect()
    {
        return new Rect(0f, 44f, 1180f, 664f);
    }

    private static Rect RecordPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = RecordPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private static string FormatRecordingTime(float elapsedSeconds)
    {
        var wholeSeconds = Mathf.Clamp(
            Mathf.FloorToInt(elapsedSeconds), 0,
            Mathf.RoundToInt(MaximumRecordingSeconds));
        return $"{wholeSeconds / 60:00}:{wholeSeconds % 60:00}";
    }

    private string[] BuildRecordLyricRows()
    {
        // Guided recording keeps the written verse authoritative. The hardware
        // can show four rows at once, so longer player-written verses scroll
        // through the same viewport instead of being collapsed into row four.
        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics) &&
            (isRecording || isArmingRecording || vocalClip == null))
        {
            var guideLines = SplitLyricEditorLines(lyrics);
            transcriptViewportTotalRows = guideLines.Length;
            var maximumStart = LastTranscriptPageStart(guideLines.Length);
            transcriptViewportStart = Mathf.Clamp(
                transcriptViewportStart, 0, maximumStart);
            return BuildGuidedLyricRows();
        }

        // During freestyle recording the newest low-latency hypothesis must
        // stay visible. Once recording stops, replace it with the final
        // high-accuracy local transcript when that becomes available.
        var transcript = isRecording && !string.IsNullOrWhiteSpace(liveTranscript)
            ? liveTranscript
            : !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? transcribedLyrics
                : liveTranscript;
        if (!string.IsNullOrWhiteSpace(transcript))
        {
            var allRows = SplitRecordTranscriptRows(transcript);
            transcriptViewportTotalRows = allRows.Count;
            var maximumStart = LastTranscriptPageStart(allRows.Count);
            if (transcriptViewportFollowsLatest)
                transcriptViewportStart = maximumStart;
            transcriptViewportStart = Mathf.Clamp(
                transcriptViewportStart, 0, maximumStart);
            var displayRows = new string[4];
            var transcriptSearchCursor = 0;
            for (var skipped = 0;
                 skipped < transcriptViewportStart && skipped < allRows.Count;
                 skipped++)
            {
                var skippedRow = allRows[skipped];
                var skippedStart = transcript.IndexOf(skippedRow,
                    transcriptSearchCursor, StringComparison.Ordinal);
                transcriptSearchCursor = (skippedStart < 0
                    ? transcriptSearchCursor
                    : skippedStart) + skippedRow.Length;
            }
            for (var index = 0; index < displayRows.Length; index++)
            {
                var sourceIndex = transcriptViewportStart + index;
                var row = sourceIndex < allRows.Count
                    ? allRows[sourceIndex]
                    : "";
                var rowStart = string.IsNullOrWhiteSpace(row)
                    ? transcriptSearchCursor
                    : transcript.IndexOf(row, transcriptSearchCursor,
                        StringComparison.Ordinal);
                if (rowStart < 0) rowStart = transcriptSearchCursor;
                displayRows[index] = string.IsNullOrWhiteSpace(row)
                    ? ""
                    : EscapeRichText(row);
                transcriptSearchCursor = rowStart + (row != null ? row.Length : 0);
            }
            if (isRecording)
            {
                for (var index = displayRows.Length - 1; index >= 0; index--)
                {
                    if (string.IsNullOrWhiteSpace(displayRows[index])) continue;
                    if (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0)
                        displayRows[index] += " ▋";
                    break;
                }
            }
            return displayRows;
        }

        var emptyRows = new string[4];
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        if (!transcriptionUsesLyricGuide && ScoresStandardTaskTheme() &&
            vocalClip == null && !isRecording && !isArmingRecording)
        {
            emptyRows[0] = SettingsText(
                $"任务关键词 // {CurrentKeyword()}",
                $"TASK KEYWORD // {CurrentKeyword().ToUpperInvariant()}");
            emptyRows[1] = SettingsText(
                "可以自由写词，但发布时会单独计算任务主题相关度",
                "WRITE FREELY, BUT RELEASE SCORING INCLUDES TASK RELEVANCE");
            return emptyRows;
        }
        emptyRows[0] = vocalClip != null && isTranscribing
            ? TranscriptionActivityLabel()
            : vocalClip != null
                ? SettingsText("未识别到清晰歌词 · 可按 RECORD 重录",
                    "NO CLEAR LYRICS RECOGNIZED · PRESS RECORD TO TRY AGAIN")
            : isRecording
                ? liveTranscriptionBusy
                    ? Loc("record.transcript.listening")
                    : Loc("record.transcript.waiting")
                : Loc("record.transcript.freestyle");
        return emptyRows;
    }

    private string TranscriptionActivityLabel()
    {
        var dots = new string('.',
            1 + Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 3);
        return SettingsText(
            "正在识别完整录音" + dots,
            "PROCESSING FULL TRANSCRIPT" + dots);
    }

    private void DrawRecordMiniWaveform(Rect rect, float level)
    {
        var strength = Mathf.Clamp01(level * 18f + .10f);
        var centerY = rect.center.y;
        for (var index = 0; index < 28; index++)
        {
            var phase = Time.unscaledTime * 5.2f + index * 1.13f;
            var height = 2f + (4f + 14f * Mathf.Abs(Mathf.Sin(phase))) *
                         strength * (.55f + Hash01(8100 + index) * .55f);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f + strength * .34f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / 28f,
                centerY - height * .5f, 2f, height), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordTranscriptionActivity(Rect rect)
    {
        const int segmentCount = 6;
        var active = Mathf.FloorToInt(Time.unscaledTime * 7f) % segmentCount;
        var segmentWidth = rect.width / segmentCount;
        for (var index = 0; index < segmentCount; index++)
        {
            var distance = (index - active + segmentCount) % segmentCount;
            var alpha = distance == 0
                ? 1f
                : distance == segmentCount - 1 ? .58f : .18f;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, alpha);
            GUI.DrawTexture(new Rect(
                rect.x + index * segmentWidth,
                rect.y + 5f,
                Mathf.Max(2f, segmentWidth - 3f),
                rect.height - 10f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordWaveform(Rect rect, float level)
    {
        var strength = Mathf.Clamp01(level * 20f + (vocalClip != null ? .18f : .04f));
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
        for (var column = 1; column < 6; column++)
            GUI.DrawTexture(new Rect(rect.x + rect.width * column / 6f,
                rect.y, 1f, rect.height), whiteTexture);
        for (var row = 1; row < 5; row++)
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height * row / 5f,
                rect.width, 1f), whiteTexture);

        var centerY = rect.center.y;
        for (var index = 0; index < 72; index++)
        {
            var phase = index * 1.77f + (isRecording ? Time.unscaledTime * 6f : 0f);
            var envelope = .24f + .76f * Mathf.Abs(Mathf.Sin(index * .19f + 1.3f));
            var noise = .32f + Hash01(9300 + index * 17) * .68f;
            var height = 3f + rect.height * .40f * strength * envelope * noise *
                         (.45f + .55f * Mathf.Abs(Mathf.Sin(phase)));
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .50f + noise * .38f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / 72f,
                centerY - height, 2f, height * 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordCountdownOverlay(Rect rect)
    {
        var stepProgress = Mathf.Clamp01(
            Time.unscaledTime - recordingCountdownStepStartedAt);
        var pulse = Mathf.Sin(stepProgress * Mathf.PI);

        // The countdown belongs to the input monitor, so it never covers the
        // lyrics or looks like a modal debug message.
        GUI.color = new Color(.008f, .012f, .025f, .48f + pulse * .12f);
        GUI.DrawTexture(rect, whiteTexture);

        if (recordCountdownStyle == null)
        {
            recordCountdownStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 58,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                normal = { textColor = Color.white }
            };
        }

        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .76f);
        GUI.Label(new Rect(rect.x, rect.y + rect.height * .10f,
            rect.width, rect.height * .18f), "GET READY", phoneNavStyle);

        var digitScale = Mathf.Lerp(1.08f, .92f, stepProgress);
        var digitRect = new Rect(
            rect.center.x - rect.width * .24f * digitScale,
            rect.center.y - rect.height * .30f * digitScale,
            rect.width * .48f * digitScale,
            rect.height * .60f * digitScale);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
            .82f + pulse * .18f);
        GUI.Label(digitRect, Mathf.Clamp(countInBeat, 1, 3).ToString(),
            recordCountdownStyle);

        var lampWidth = Mathf.Max(8f, rect.width * .045f);
        var lampGap = lampWidth * .62f;
        var lampsWidth = lampWidth * 3f + lampGap * 2f;
        var lampX = rect.center.x - lampsWidth * .5f;
        var lampY = rect.yMax - rect.height * .14f;
        for (var index = 0; index < 3; index++)
        {
            var active = index >= 3 - countInBeat;
            GUI.color = active
                ? new Color(beatRose.r, beatRose.g, beatRose.b, .88f)
                : new Color(beatLavender.r, beatLavender.g, beatLavender.b, .18f);
            GUI.DrawTexture(new Rect(
                lampX + index * (lampWidth + lampGap), lampY,
                lampWidth, Mathf.Max(4f, lampWidth * .28f)), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordLevelStrip(Rect rect, float level, Color accent)
    {
        const int segments = 12;
        var active = Mathf.RoundToInt(Mathf.Clamp01(level) * segments);
        for (var index = 0; index < segments; index++)
        {
            GUI.color = index < active ? accent : new Color(.075f, .085f, .14f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / segments,
                rect.y + 5f, rect.width / segments - 3f, rect.height - 10f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordVuMeter(Rect rect, float level)
    {
        const int rows = 14;
        var active = Mathf.RoundToInt(Mathf.Clamp01(level) * rows);
        for (var row = 0; row < rows; row++)
        {
            var color = row > 11 ? beatRose :
                row > 8 ? new Color(.88f, .72f, .25f) :
                new Color(.42f, .82f, .34f);
            GUI.color = row < active ? color : new Color(.08f, .07f, .09f);
            var y = rect.yMax - (row + 1) * rect.height / rows;
            GUI.DrawTexture(new Rect(rect.x + 8f, y + 2f,
                rect.width - 16f, rect.height / rows - 3f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawProminentFlowScorePanel()
    {
        var flashing = Time.unscaledTime < flowScoreFlashUntil;
        var accent = flashing ? beatRose : beatIce;

        // Every dynamic element now sits inside a window baked into the new
        // plate. Only glow, numbers and meter fills are painted at runtime.
        var scoreWindow = RecordPlateRect(1268f, 209f, 330f, 80f);
        var scoreStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        if (flashing)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .12f);
            GUI.DrawTexture(new Rect(scoreWindow.x + 3f,
                scoreWindow.y + 3f, scoreWindow.width - 6f,
                scoreWindow.height - 6f), whiteTexture);
        }
        DrawPinnedLabel(scoreWindow, $"{flowScore:000}",
            scoreStyle, accent);

        const int scoreSegments = 12;
        var litSegments = Mathf.RoundToInt(
            Mathf.Clamp01(flowScore / 100f) * scoreSegments);
        var rail = RecordPlateRect(1269f, 296f, 331f, 19f);
        var slotWidth = rail.width / scoreSegments;
        for (var index = 0; index < scoreSegments; index++)
        {
            if (index >= litSegments) continue;
            GUI.color = index >= 9 ? beatRose : beatIce;
            GUI.DrawTexture(new Rect(rail.x + index * slotWidth + 2f,
                rail.y + 3f, slotWidth - 4f, rail.height - 6f),
                whiteTexture);
        }

        DrawRecordVuMeter(RecordPlateRect(1258f, 365f, 69f, 246f),
            Mathf.Clamp01(liveInputLevel * 22f));

        DrawRecordMetricLabel(RecordPlateRect(1382f, 344f, 220f, 27f),
            SettingsText("卡拍", "TIMING"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 417f, 220f, 27f),
            SettingsText("FLOW", "FLOW"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 490f, 220f, 27f),
            SettingsText("能量", "ENERGY"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 562f, 220f, 27f),
            SettingsText("歌词准确", "LYRICS"));
        DrawBakedFlowValue(RecordPlateRect(1392f, 373f, 202f, 39f),
            recordingTimingScore, beatIce);
        DrawBakedFlowValue(RecordPlateRect(1392f, 446f, 202f, 39f),
            recordingFlowScore, acid);
        DrawBakedFlowValue(RecordPlateRect(1392f, 519f, 202f, 39f),
            recordingEnergyScore, new Color(.72f, 1f, .24f));
        DrawBakedFlowValue(RecordPlateRect(1392f, 591f, 202f, 39f),
            recordingLyricsAccuracyAvailable ? recordingLyricsAccuracyScore : -1,
            beatRose);

        var headphoneMessage = Loc("record.headphones");
        var headphoneStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(6, 3, 0, 0)
        };
        DrawPinnedLabel(RecordPlateRect(1301f, 642f, 302f, 33f),
            headphoneMessage, headphoneStyle,
            new Color(.60f, .84f, .88f));

        if (flashing)
            DrawFlowGainCue();
        GUI.color = Color.white;
    }

    private void DrawBakedFlowValue(Rect rect, int value,
        Color accent)
    {
        var active = value >= 0;
        var voiceEnergy = isRecording
            ? Mathf.Clamp01(liveInputLevel * 28f)
            : 0f;
        var powered = isRecording || isTranscribing || active;
        var glowAlpha = isRecording
            ? Mathf.Lerp(.24f, .38f, voiceEnergy)
            : active ? .18f : .04f;

        // The plate used to stay almost black while recording, making the
        // changing scores easy to miss. Give every live channel a lit LCD
        // state and let actual microphone energy gently increase the glow.
        GUI.color = new Color(accent.r, accent.g, accent.b,
            powered ? glowAlpha * .28f : .02f);
        GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f,
            rect.width + 6f, rect.height + 6f), whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, glowAlpha);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        // GUI.color also multiplies text alpha. Reset it before drawing the
        // number; leaving the LCD tint active was the reason values looked
        // almost black even when their score was high.
        GUI.color = Color.white;

        var valueStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var litText = Color.Lerp(accent, Color.white,
            isRecording ? .34f : .16f);
        DrawPinnedLabel(rect, value < 0 ? "--" : RecordingDnaGrade(value), valueStyle,
            powered ? litText : new Color(.40f, .43f, .50f));

        var lamp = new Rect(rect.x - 28f, rect.center.y - 5f, 10f, 10f);
        GUI.color = powered ? litText : new Color(.20f, .10f, .16f);
        GUI.DrawTexture(lamp, whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordMetricLabel(Rect rect, string label)
    {
        // Cover the legacy RHYTHM / CHAIN / KEYWORD / RHYME captions baked
        // into the first version of the plate without replacing the hardware.
        GUI.color = isRecording
            ? new Color(.055f, .050f, .078f, .97f)
            : new Color(.025f, .022f, .037f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(7, 2, 0, 0),
            normal = { textColor = isRecording
                ? new Color(.92f, .88f, .96f)
                : new Color(.72f, .67f, .78f) }
        };
        GUI.Label(rect, label, style);
    }

    private string VisibleFlowFeedback()
    {
        if (!UsesEnglishContent())
            return flowScoreFeedback;
        if (isArmingRecording)
            return "SCORING STARTS AFTER THE COUNT-IN";
        if (isTranscribing)
            return "CHECKING FULL-LYRIC MEANING AND END RHYMES...";
        if (flowScore <= 0)
            return isRecording
                ? "LAND A WORD ON THE BEAT TO START THE CHAIN"
                : "MIC READY";
        if (Time.unscaledTime < flowScoreFlashUntil)
            return $"SCORE UPDATED // {flowScore:000}";
        return flowRhythmChain > 1
            ? $"KEEP THE CHAIN // ×{flowRhythmChain}"
            : "KEEP RAPPING // NO PENALTY FOR MISSES";
    }

    private void DrawFlowGainCue()
    {
        // A short peripheral cue touches the lyric CRT, so players notice a
        // score event without having to abandon the line they are reading.
        var cue = RecordPlateRect(595f, 220f, 155f, 38f);
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 18f) * .18f;
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
        GUI.DrawTexture(cue, whiteTexture);
        var cueStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(3, 3, 0, 0)
        };
        DrawPinnedLabel(cue, $"FLOW +  {flowScore:000}  →",
            cueStyle, Color.white);
    }

    private void DrawLowVoiceWarningOverlay()
    {
        if (!isRecording ||
            Time.unscaledTime >= lowVoiceWarningUntil)
            return;

        var panel = RecordPlateRect(505f, 374f, 662f, 122f);
        var pulse = .82f + Mathf.Sin(Time.unscaledTime * 9f) * .10f;
        GUI.color = new Color(.005f, .008f, .018f, .93f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g,
            beatRose.b, pulse);
        GUI.DrawTexture(new Rect(panel.x, panel.y,
            panel.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 3f,
            panel.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y,
            4f, panel.height), whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4f, panel.y,
            4f, panel.height), whiteTexture);

        var titleStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(panel.x + 16f, panel.y + 18f,
                panel.width - 32f, 42f),
            SettingsText("声音太小了", "YOUR VOICE IS TOO QUIET"),
            titleStyle, Color.white);
        DrawPinnedLabel(new Rect(panel.x + 16f, panel.y + 65f,
                panel.width - 32f, 28f),
            SettingsText("靠近麦克风一点，或者提高输入音量",
                "MOVE CLOSER TO THE MIC OR RAISE THE INPUT LEVEL"),
            body, beatIce);
        GUI.color = Color.white;
    }

    private string BuildRecordEventFeed()
    {
        var builder = new StringBuilder();
        builder.Append(SettingsText("演唱指标", "VOCAL METRICS")).Append('\n');
        AppendRecordingDnaFeedMetric(builder, SettingsText("节奏", "RHYTHM"),
            recordingRhythmScore);
        AppendRecordingDnaFeedMetric(builder, "FLOW", recordingFlowScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("卡拍", "TIMING"),
            recordingTimingScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("能量", "ENERGY"),
            recordingEnergyScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("咬字", "PRONUNCIATION"),
            recordingPronunciationScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("情绪", "EMOTION"),
            recordingEmotionScore);
        builder.Append(SettingsText("歌词准确", "LYRICS ACCURACY")).Append("   ")
            .Append(recordingLyricsAccuracyAvailable
                ? RecordingDnaGrade(recordingLyricsAccuracyScore)
                : "--").Append('\n');
        AppendRecordingDnaFeedMetric(builder, SettingsText("表现", "PERFORMANCE"),
            recordingPerformanceScore);
        builder.Append('\n');
        builder.Append(SettingsText("主题相关度", "THEME RELEVANCE")).Append(' ')
            .Append(recordingTaskRelevanceScore >= 0
                ? recordingTaskRelevanceScore.ToString("000") : "--").Append("  ")
            .Append(SettingsText("押韵加成", "RHYME BONUS")).Append(" +")
            .Append(flowRhymeBonus)
            .Append('\n');
        if (flowRhymeFinalized)
            builder.Append(SettingsText("韵式", "SCHEME")).Append(' ')
                .Append(flowRhymeScheme).Append("  ")
                .Append(SettingsText("准确", "ACCURACY")).Append(' ')
                .Append(flowRhymeAccuracy).Append("  ")
                .Append(SettingsText("密度", "DENSITY")).Append(' ')
                .Append(flowRhymeDensity).Append('\n');
        else
            builder.Append(SettingsText("押韵将在录音结束后分析",
                "RHYME ANALYSIS RUNS AFTER RECORDING")).Append('\n');
        builder.Append(flowScoreFeedback);
        if (autoToneUnlocked)
            builder.Append("\n\n").Append(autoToneEngineStatus);
        return builder.ToString();
    }

    private static void AppendRecordingDnaFeedMetric(StringBuilder builder,
        string label, int score)
    {
        builder.Append(label).Append("   ").Append(RecordingDnaGrade(score))
            .Append('\n');
    }

    private bool DrawRecordPlateButton(Rect rect, string label, Color accent,
        bool enabled, bool primary = false,
        Rect labelFaceOverride = default(Rect))
    {
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && enabled;
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if ((hovered || primary && isRecording) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                pressed ? .26f : .15f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .12f,
                rect.y + rect.height * .10f + (pressed ? 2f : 0f),
                rect.width * .76f, rect.height * .78f), studioLampGlowTexture);
        }
        GUI.color = GUI.enabled
            ? new Color(accent.r, accent.g, accent.b, .98f)
            : new Color(.30f, .28f, .34f);
        // The visible glyphs in the pixel font sit below its metric centre,
        // and these hardware faces are slightly above their outer modules.
        // Use separate optical lifts for the large RECORD key and the four
        // standard keys so their captions sit in the illuminated inner faces.
        var labelLift = primary ? 8f : 17f;
        var labelRect = labelFaceOverride.width > 0f
            ? new Rect(labelFaceOverride.x,
                labelFaceOverride.y + (pressed ? 2f : 0f),
                labelFaceOverride.width, labelFaceOverride.height)
            : new Rect(rect.x + 8f,
                rect.y + 8f - labelLift + (pressed ? 2f : 0f),
                rect.width - 16f, rect.height - 16f);
        var labelStyle = new GUIStyle(
            primary ? beatButtonLabelStyle : beatSaveButtonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        GUI.Label(labelRect, label, labelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        var clicked = UiButton(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = wasEnabled;
        return clicked;
    }

    private void BeginMicrophoneWarmup()
    {
        if (microphoneInputReady || microphoneInputPreparing)
            return;
        microphoneAmbientLevel = 0f;
        microphoneInputPreparing = true;
        var generation = ++microphoneInputGeneration;
        StartCoroutine(PrepareMicrophoneInputRoutine(generation));
    }

    private bool MicrophoneInputContextActive()
    {
        return stage == Stage.Record || stage == Stage.Freestyle ||
               dissBattleOpen;
    }

    private IEnumerator PrepareMicrophoneInputRoutine(int generation)
    {
        // Let the recording page render before macOS initializes CoreAudio.
        yield return new WaitForEndOfFrame();
        yield return null;

        if (generation != microphoneInputGeneration)
        {
            microphoneInputPreparing = false;
            yield break;
        }

        string[] devices;
        try
        {
            devices = Microphone.devices;
        }
        catch (Exception exception)
        {
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            status = SettingsText($"麦克风初始化失败 · {exception.Message}",
                $"MICROPHONE INITIALIZATION FAILED · {exception.Message}");
            yield break;
        }

        if (devices == null || devices.Length == 0)
        {
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            microphoneDeviceName = "";
            status = SettingsText("没有检测到麦克风 · 仍可使用安静模式",
                "NO MICROPHONE DETECTED · QUIET MODE IS STILL AVAILABLE");
            yield break;
        }

        microphoneDeviceName = devices[0];
        status = SettingsText($"正在准备麦克风：{microphoneDeviceName}",
            $"PREPARING MICROPHONE: {microphoneDeviceName}");
        try
        {
            microphoneInputClip = Microphone.Start(
                microphoneDeviceName, true, MicrophoneBufferSeconds, MicrophoneSampleRate);
        }
        catch (Exception exception)
        {
            microphoneInputClip = null;
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            status = SettingsText($"无法打开麦克风 · {exception.Message}",
                $"COULD NOT OPEN MICROPHONE · {exception.Message}");
            yield break;
        }

        var waitStarted = Time.realtimeSinceStartup;
        while (generation == microphoneInputGeneration &&
               CurrentMicrophonePosition() <= 0 &&
               Time.realtimeSinceStartup - waitStarted < 2.5f)
            yield return null;

        if (generation != microphoneInputGeneration)
        {
            StopMicrophoneInput();
            yield break;
        }

        microphoneInputPreparing = false;
        microphoneInputReady = microphoneInputClip != null && CurrentMicrophonePosition() > 0;
        if (microphoneInputReady)
        {
            status = SettingsText(
                $"录音输入已就绪：{microphoneDeviceName} · {gameLanguageNames[gameLanguageIndex]}",
                $"RECORDING INPUT READY: {microphoneDeviceName} · {gameLanguageNames[gameLanguageIndex]}");
            liveTranscriptionStatus = transcriptionUsesLyricGuide
                ? SettingsText("歌词本辅助已开启 · 可以开始录音",
                    "LYRIC GUIDE ENABLED · READY TO RECORD")
                : SettingsText("现场发挥模式 · 可以开始录音",
                    "FREESTYLE MODE · READY TO RECORD");
        }
        else
        {
            StopMicrophoneInput();
            status = SettingsText("麦克风没有返回输入 · 仍可使用安静模式",
                "MICROPHONE RETURNED NO INPUT · QUIET MODE IS STILL AVAILABLE");
        }
    }

    private int CurrentMicrophonePosition()
    {
        if (string.IsNullOrEmpty(microphoneDeviceName) || microphoneInputClip == null)
            return 0;
        try
        {
            return Mathf.Max(0, Microphone.GetPosition(microphoneDeviceName));
        }
        catch
        {
            return 0;
        }
    }

    private void UpdateMicrophoneAmbientBaseline()
    {
        if (!MicrophoneInputContextActive() || !microphoneInputReady ||
            microphoneInputClip == null)
            return;
        if (isRecording || isArmingRecording)
            return;

        var position = CurrentMicrophonePosition();
        if (position <= 0)
            return;

        var measured = MeasureRecentInputLevel(microphoneInputClip, position);
        microphoneAmbientLevel = microphoneAmbientLevel <= 0f
            ? measured
            : Mathf.Lerp(microphoneAmbientLevel, measured, .075f);

    }

    private void StopMicrophoneInput()
    {
        microphoneInputGeneration++;
        if (!string.IsNullOrEmpty(microphoneDeviceName))
        {
            try
            {
                if (Microphone.IsRecording(microphoneDeviceName))
                    Microphone.End(microphoneDeviceName);
            }
            catch
            {
                // The device may have disappeared while the page was open.
            }
        }
        microphoneInputClip = null;
        microphoneDeviceName = "";
        microphoneInputReady = false;
        microphoneInputPreparing = false;
        microphoneAmbientLevel = 0f;
    }

    private void StartRecording()
    {
        if (isRecording || isArmingRecording)
            return;

        isPreparingRecordedTake = false;

        // Stop any preview immediately on RECORD. The chosen backing restarts
        // from bar one after the countdown while the microphone remains the
        // only source written into the vocal clip.
        if (stage == Stage.Record && !dissBattleOpen)
        {
            beatSource.Stop();
            if (beatSource.clip != null) beatSource.time = 0f;
            vocalSource.Stop();
            StopFreestyleRecordingBgm();
        }

        // Change the visible state before doing any process or audio cleanup.
        // On macOS both CoreAudio startup and terminating an ASR process can
        // briefly occupy the main thread, so the button event itself must stay light.
        isArmingRecording = true;
        // RECORD immediately restores the authored guide. Keep the old
        // transcript stored until the replacement take actually begins.
        transcriptViewportStart = 0;
        transcriptViewportFollowsLatest = true;
        recordButtonPressedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        countInBeat = 0;
        status = microphoneInputReady
            ? SettingsText("录音输入已就绪 · 准备倒数 3 秒",
                "RECORDING INPUT READY · PREPARING 3-SECOND COUNT-IN")
            : SettingsText("正在连接录音输入……",
                "CONNECTING RECORDING INPUT...");
        StartCoroutine(BeginRecordingRoutine());
    }

    private void CancelRecordingCountIn()
    {
        if (!isArmingRecording)
            return;
        isArmingRecording = false;
        countInBeat = 0;
        beatSource.Stop();
        StopFreestyleRecordingBgm();
        if (dissBattleOpen)
            StartDissBattleMusic();
        status = SettingsText("录音倒数已取消 · 准备好后再次按 RECORD",
            "COUNT-IN CANCELED · PRESS RECORD WHEN READY");
    }

    private IEnumerator BeginRecordingRoutine()
    {
        yield return null;
        LogRecordingLatency("RECORD click → next rendered frame",
            recordButtonPressedTimestamp, 45d);
        var cleanupStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        CancelLiveTranscription(true);
        CancelFinalTranscription();
        vocalSource.Stop();
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        transcribedLyrics = "";
        transcriptionStatus = SettingsText("尚未分析实际唱词",
            "VOCAL TRANSCRIPT NOT ANALYZED YET");
        ResetFlowScore();
        LogRecordingLatency("recording state cleanup",
            cleanupStartedAt, 12d);

        if (!microphoneInputReady)
        {
            BeginMicrophoneWarmup();
            var waitStarted = Time.realtimeSinceStartup;
            while (isArmingRecording &&
                   microphoneInputPreparing &&
                   Time.realtimeSinceStartup - waitStarted < 3f)
                yield return null;
        }

        if (!isArmingRecording)
            yield break;

        if (!microphoneInputReady || microphoneInputClip == null)
        {
            isArmingRecording = false;
            if (dissBattleOpen)
            {
                dissTranscriptReady = false;
                dissBattleLog = SettingsText(
                    "没有检测到麦克风。你仍可在唱词框中输入攻击词。",
                    "NO MICROPHONE DETECTED. YOU CAN STILL TYPE AN ATTACK BAR.");
                status = dissBattleLog;
                yield break;
            }
            status = SettingsText("没有检测到麦克风，已切换到安静模式",
                "NO MICROPHONE DETECTED · SWITCHED TO QUIET MODE");
            CreateQuietTake();
            yield break;
        }

        beatSource.Stop();
        autoToneClip = null;
        recordingLeakFloor = 0f;
        recordingGateThreshold = Mathf.Max(.009f, microphoneAmbientLevel * 1.8f);
        liveInputLevel = 0f;
        isRecording = false;
        countInBeat = 3;
        status = SettingsText("倒数 3 秒 · 准备开麦",
            "COUNT-IN 3 SECONDS · GET READY");
        StartCoroutine(ArmRecordingRoutine());
    }

    private static void LogRecordingLatency(string phase, long startedAt, double warningThresholdMs)
    {
        if (startedAt <= 0)
            return;
        var elapsedMs =
            (System.Diagnostics.Stopwatch.GetTimestamp() - startedAt) * 1000d /
            System.Diagnostics.Stopwatch.Frequency;
        if (elapsedMs >= warningThresholdMs)
            Debug.LogWarning($"[REC PERF] {phase}: {elapsedMs:0.0} ms");
    }

    private IEnumerator ArmRecordingRoutine()
    {
        if (!isArmingRecording || !microphoneInputReady) yield break;

        // A visible, frame-driven countdown keeps the page responsive. Unlike
        // the old count-in, this does no CoreAudio work and no room calibration.
        for (var remaining = 3; remaining >= 1; remaining--)
        {
            countInBeat = remaining;
            recordingCountdownStepStartedAt = Time.unscaledTime;
            status = SettingsText($"倒数 {remaining} 秒 · 准备开麦",
                $"COUNT-IN {remaining} SECONDS · GET READY");
            var countdownEndsAt = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < countdownEndsAt)
            {
                if (!isArmingRecording)
                    yield break;
                yield return null;
            }
        }

        recordingLeakFloor = microphoneAmbientLevel;
        recordingGateThreshold = Mathf.Max(.009f, recordingLeakFloor * 1.8f);
        beatSource.Stop();
        beatSource.time = 0f;
        const double scheduleLead = .05d;
        recordingStartSample = PositiveModulo(
            CurrentMicrophonePosition() + Mathf.RoundToInt((float)scheduleLead * MicrophoneSampleRate),
            microphoneInputClip.samples);
        var dspStart = AudioSettings.dspTime + scheduleLead;
        var recordingWithSelectedBacking = ShouldRecordWithSelectedBacking();
        recordedTakeUsedBacking = recordingWithSelectedBacking;
        if (recordingWithSelectedBacking)
            beatSource.volume = .38f;
        var freestyleBgmScheduled = ScheduleFreestyleRecordingBgm(dspStart);
        if (!freestyleBgmScheduled && beatSource.clip != null &&
            (stage != Stage.Record || dissBattleOpen ||
             recordingWithSelectedBacking))
            beatSource.PlayScheduled(dspStart);
        countInBeat = 0;
        isArmingRecording = false;
        isRecording = true;
        recordStartedAt = Time.time + (float)scheduleLead;
        liveTranscriptionStatus = SettingsText("正在检测输入音量",
            "CHECKING INPUT LEVEL");
        var liveGeneration = liveTranscriptionGeneration;
        StartCoroutine(LiveTranscriptionRoutine(liveGeneration));
        status = recordingWithSelectedBacking
            ? SettingsText("● REC　伴奏从第一拍开始 · 人声单独保存 · 可随时STOP",
                "● REC  BACKING FROM BAR ONE · VOCAL SAVED SEPARATELY · STOP ANY TIME")
            : SettingsText("● REC　无伴奏 · 纯人声单独保存 · 可随时STOP",
                "● REC  NO BACKING · VOCAL SAVED SOLO · STOP ANY TIME");
    }

    private bool ShouldRecordWithSelectedBacking()
    {
        return stage == Stage.Record && !dissBattleOpen &&
               recordingBackingEnabled && beatSource != null &&
               beatSource.clip != null;
    }

    private void EnableSelectedBackingForRecording()
    {
        recordingBackingEnabled = beatSource != null &&
                                  beatSource.clip != null;
    }

    private void StopRecording()
    {
        if (!isRecording) return;
        var position = CurrentMicrophonePosition();
        isRecording = false;
        isArmingRecording = false;
        StopFreestyleRecordingBgm();
        if (!dissBattleOpen && stage == Stage.Record)
        {
            beatSource.Stop();
            if (beatSource.clip != null) beatSource.time = 0f;
        }
        beatSource.volume = .55f;
        CancelLiveTranscription(false);
        ShowRecordedTranscriptFirstPage();
        liveInputLevel = 0f;
        var recordedSamples = CircularSampleDistance(
            recordingStartSample, position, microphoneInputClip != null ? microphoneInputClip.samples : 0);
        if (microphoneInputClip == null || recordedSamples <= 0)
        {
            if (dissBattleOpen)
            {
                vocalClip = null;
                dissTranscriptReady = false;
                dissBattleLog = SettingsText(
                    "麦克风没有返回有效声音。请重录，或直接输入攻击词。",
                    "THE MIC RETURNED NO AUDIO. RETAKE OR TYPE AN ATTACK BAR.");
                status = dissBattleLog;
                StartDissBattleMusic();
                return;
            }
            CreateFallbackVocal();
            status = SettingsText(
                "麦克风没有返回有效声音 · 可试听或保存模拟 Take，按 RECORD 重录",
                "NO VALID MIC AUDIO · PREVIEW / SAVE SIMULATED TAKE, OR PRESS RECORD AGAIN");
            return;
        }
        status = SettingsText("Take录制完成 · 正在整理录音",
            "TAKE RECORDED · PREPARING AUDIO");
        transcriptionStatus = SettingsText("正在分析完整歌词主题与押韵……",
            "ANALYZING FULL-LYRIC MEANING AND RHYMES...");
        flowScoreFeedback = SettingsText("正在本地识别歌词并计算加分……",
            "TRANSCRIBING LOCALLY AND CALCULATING BONUSES...");
        var scoreGeneration = ++transcriptionGeneration;
        isTranscribing = true;
        isPreparingRecordedTake = true;
        // The take remains local to the recording page until SAVE TAKE is
        // pressed. If it is saved while transcription is still running, the
        // save action attaches the new file id so later results can sync.
        transcribingVocalMusicFileId = "";
        StartCoroutine(FinalizeRecordedTakeRoutine(position, scoreGeneration));
    }

    private IEnumerator FinalizeRecordedTakeRoutine(int recordingEndSample,
        int generation)
    {
        // Let STOP repaint before any full-clip work. Each expensive pass gets
        // its own frame so a 60-second take cannot freeze the controls in one
        // large main-thread spike.
        yield return null;
        if (generation != transcriptionGeneration) yield break;

        var phaseStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        vocalClip = TrimCircularClipRange(microphoneInputClip,
            recordingStartSample, recordingEndSample);
        LogRecordingLatency("STOP copy microphone take", phaseStartedAt, 18d);
        if (vocalClip == null)
        {
            CreateFallbackVocal();
            status = SettingsText(
                "录音缓冲区读取失败 · 可试听或保存模拟 Take，按 RECORD 重录",
                "BUFFER READ FAILED · PREVIEW / SAVE SIMULATED TAKE, OR PRESS RECORD AGAIN");
            isTranscribing = false;
            isPreparingRecordedTake = false;
            yield break;
        }

        vocalIsFallback = false;
        quietModeTake = false;
        autoToneClip = null;

        yield return null;
        if (generation != transcriptionGeneration) yield break;
        phaseStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        float[] processedSamples;
        try
        {
            // Copy once on the Unity thread, then share this managed buffer
            // with the background filter and analyzer.
            processedSamples = WavAudioFile.CopySamples(vocalClip);
        }
        catch (Exception exception)
        {
            status = SettingsText($"录音分析失败：{exception.Message}",
                $"TAKE ANALYSIS FAILED: {exception.Message}");
            isTranscribing = false;
            isPreparingRecordedTake = false;
            yield break;
        }
        var clipFrames = vocalClip.samples;
        var clipChannels = vocalClip.channels;
        var clipSampleRate = vocalClip.frequency;
        var clipDuration = vocalClip.length;
        var verifiedVoiceSeconds = flowDetectedVoiceSeconds;
        var freestyleCalibration = UsesFreestyleVocalCalibration();
        var lyricSnapshot = lyrics;
        var takeKind = VocalTakeKind.Unknown;
        var rms = 0f;
        var activeRatio = 0f;
        Task analysisTask;
        try
        {
            var leakThreshold = recordingGateThreshold;
            analysisTask = Task.Run(() =>
            {
                SuppressRecordedBeatLeakSamples(processedSamples,
                    clipChannels, clipSampleRate, leakThreshold);
                takeKind = AnalyzeVocalSamples(processedSamples, clipFrames,
                    clipChannels, clipSampleRate, clipDuration, lyricSnapshot,
                    verifiedVoiceSeconds, freestyleCalibration,
                    out rms, out activeRatio);
            });
        }
        catch (Exception exception)
        {
            status = SettingsText($"录音分析失败：{exception.Message}",
                $"TAKE ANALYSIS FAILED: {exception.Message}");
            isTranscribing = false;
            isPreparingRecordedTake = false;
            yield break;
        }
        while (!analysisTask.IsCompleted &&
               generation == transcriptionGeneration)
            yield return null;
        if (generation != transcriptionGeneration) yield break;
        if (analysisTask.IsFaulted)
        {
            var message = analysisTask.Exception?.GetBaseException().Message ??
                          "unknown analysis error";
            status = SettingsText($"录音分析失败：{message}",
                $"TAKE ANALYSIS FAILED: {message}");
            isTranscribing = false;
            isPreparingRecordedTake = false;
            yield break;
        }
        phaseStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!vocalClip.SetData(processedSamples, 0))
        {
            status = SettingsText("无法更新录音降噪结果",
                "COULD NOT APPLY TAKE FILTERING");
            isTranscribing = false;
            isPreparingRecordedTake = false;
            yield break;
        }
        FinalizeVocalPerformanceScores(takeKind, rms, activeRatio);
        LogRecordingLatency("STOP apply analyzed vocal take",
            phaseStartedAt, 18d);
        isPreparingRecordedTake = false;
        status = SettingsText("Take录制完成 · 正在本地识别完整歌词",
            "TAKE RECORDED · TRANSCRIBING FULL LYRICS LOCALLY");

        yield return null;
        if (generation != transcriptionGeneration) yield break;
        if (dissBattleOpen && dissBattlePhase == 0)
            yield return StartCoroutine(TranscribeDissVocalRoutine(generation));
        else
            yield return StartCoroutine(TranscribeVocalRoutine(generation,
                takeKind));
    }

    private void SaveCurrentVocalTake()
    {
        if (vocalClip == null || isRecording || isArmingRecording ||
            isPreparingRecordedTake || isTranscribing) return;
        // Keep the live hypothesis as a fallback when the completed local
        // recognizer explicitly returns no useful text.
        PromoteLiveTranscriptFallback();
        CaptureCurrentVocalMusicFile();
        transcribingVocalMusicFileId = currentVocalMusicFileId;
        FinishVocalDocumentSave();
    }

    private IEnumerator LiveTranscriptionRoutine(int generation)
    {
        var nextSnapshotAt = Time.realtimeSinceStartup + 2.2f;
        var voiceSeenSinceSnapshot = false;
        var previousMonitorAt = Time.realtimeSinceStartup;
        while (isRecording && generation == liveTranscriptionGeneration)
        {
            var monitorAt = Time.realtimeSinceStartup;
            var monitorDelta = Mathf.Clamp(monitorAt - previousMonitorAt, 0f, .2f);
            previousMonitorAt = monitorAt;
            var position = CurrentMicrophonePosition();
            MeasureRecentInputFeatures(microphoneInputClip, position,
                out var rawLevel, out var crestFactor,
                out var zeroCrossingRate, out var periodicity);
            var voiceOnlyLevel = Mathf.Max(0f, rawLevel - recordingGateThreshold);
            liveInputLevel = Mathf.Lerp(liveInputLevel, voiceOnlyLevel, .42f);
            // Percussive knocks have a sharp crest and little sustained vocal
            // periodicity. Require either a voiced pitch trace or a much
            // smoother speech-like waveform before it can earn rhythm points.
            var pitchedVoice = periodicity >= .16f;
            var smoothSpeech = crestFactor <= 3.8f &&
                               zeroCrossingRate >= .012f &&
                               zeroCrossingRate <= .16f;
            liveInputLikelyVoice = crestFactor <= 5.2f &&
                                   zeroCrossingRate >= .003f &&
                                   zeroCrossingRate <= .24f &&
                                   (pitchedVoice || smoothSpeech);
            if (flowVoiceGateOpen && liveInputLevel > .014f &&
                flowDetectedVoiceSeconds >= .45f)
                voiceSeenSinceSnapshot = true;
            UpdateGuidedPerformance(monitorDelta);
            if (!liveTranscriptionBusy)
                liveTranscriptionStatus = flowVoiceGateOpen && liveInputLevel > .018f
                    ? "检测到人声 · 准备下一段识别"
                    : liveInputLevel > .018f
                        ? "检测到短促声音 · 未计入演唱"
                        : "等待人声 · 已忽略 Beat 漏音";

            if (!liveTranscriptionBusy &&
                voiceSeenSinceSnapshot &&
                Time.realtimeSinceStartup >= nextSnapshotAt &&
                CircularSampleDistance(recordingStartSample, position,
                    microphoneInputClip != null ? microphoneInputClip.samples : 0) >=
                Mathf.RoundToInt(1.8f * MicrophoneSampleRate))
            {
                var recordedSamples = CircularSampleDistance(
                    recordingStartSample, position, microphoneInputClip.samples);
                var windowSamples = Mathf.Min(recordedSamples,
                    Mathf.RoundToInt(5.5f * microphoneInputClip.frequency));
                var windowStart = PositiveModulo(position - windowSamples,
                    microphoneInputClip.samples);
                var snapshot = TrimCircularClipRange(
                    microphoneInputClip, windowStart, position);
                if (snapshot != null)
                    StartCoroutine(TranscribeAndDestroyLiveSnapshot(snapshot, generation));
                nextSnapshotAt = Time.realtimeSinceStartup + 1.6f;
                voiceSeenSinceSnapshot = false;
            }
            yield return new WaitForSecondsRealtime(.08f);
        }
    }

    private IEnumerator TranscribeAndDestroyLiveSnapshot(AudioClip snapshot, int generation)
    {
        yield return StartCoroutine(TranscribeLiveSnapshot(snapshot, generation));
        if (snapshot != null)
            Destroy(snapshot);
    }

    private static float MeasureRecentInputLevel(AudioClip clip, int position)
    {
        MeasureRecentInputFeatures(clip, position, out var rms, out _, out _,
            out _);
        return rms;
    }

    private static void MeasureRecentInputFeatures(AudioClip clip, int position,
        out float rms, out float crestFactor, out float zeroCrossingRate,
        out float periodicity)
    {
        rms = 0f;
        crestFactor = 99f;
        zeroCrossingRate = 0f;
        periodicity = 0f;
        if (clip == null || position < 0) return;
        const int window = 2048;
        var length = Mathf.Min(window, clip.samples);
        var samples = new float[length * clip.channels];
        var offset = PositiveModulo(position - length, clip.samples);
        if (offset + length <= clip.samples)
        {
            if (!clip.GetData(samples, offset)) return;
        }
        else
        {
            var tailFrames = clip.samples - offset;
            var tail = new float[tailFrames * clip.channels];
            var head = new float[(length - tailFrames) * clip.channels];
            if (!clip.GetData(tail, offset) || !clip.GetData(head, 0)) return;
            Array.Copy(tail, 0, samples, 0, tail.Length);
            Array.Copy(head, 0, samples, tail.Length, head.Length);
        }
        var sum = 0f;
        var peak = 0f;
        var crossings = 0;
        var previous = 0f;
        for (var index = 0; index < samples.Length; index++)
        {
            sum += samples[index] * samples[index];
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
            if (index > 0 && (previous <= 0f && samples[index] > 0f ||
                              previous >= 0f && samples[index] < 0f))
                crossings++;
            previous = samples[index];
        }
        rms = Mathf.Sqrt(sum / Mathf.Max(1, samples.Length));
        crestFactor = peak / Mathf.Max(.0001f, rms);
        zeroCrossingRate = crossings / (float)Mathf.Max(1, samples.Length - 1);

        // Normalized short-time autocorrelation. A human voice normally
        // leaves repeated pitch structure between roughly 80 and 400 Hz;
        // table taps and keyboard knocks mostly produce a single broadband
        // impulse and therefore a much lower peak correlation.
        if (rms > .001f)
        {
            var channels = Mathf.Max(1, clip.channels);
            var frames = samples.Length / channels;
            var minimumLag = Mathf.Max(2, clip.frequency / 400);
            var maximumLag = Mathf.Min(frames / 2, clip.frequency / 80);
            for (var lag = minimumLag; lag <= maximumLag; lag += 4)
            {
                double correlation = 0d;
                double energyA = 0d;
                double energyB = 0d;
                for (var frame = 0; frame < frames - lag; frame += 2)
                {
                    var a = samples[frame * channels];
                    var b = samples[(frame + lag) * channels];
                    correlation += a * b;
                    energyA += a * a;
                    energyB += b * b;
                }
                if (energyA <= 1e-9d || energyB <= 1e-9d) continue;
                periodicity = Mathf.Max(periodicity, (float)(correlation /
                    Math.Sqrt(energyA * energyB)));
            }
            periodicity = Mathf.Clamp01(periodicity);
        }
    }

    private static void SuppressRecordedBeatLeak(AudioClip clip, float threshold)
    {
        if (clip == null || threshold <= 0f) return;
        var channels = Mathf.Max(1, clip.channels);
        var samples = new float[clip.samples * channels];
        if (!clip.GetData(samples, 0)) return;

        SuppressRecordedBeatLeakSamples(samples, channels, clip.frequency,
            threshold);
        clip.SetData(samples, 0);
    }

    private static void SuppressRecordedBeatLeakSamples(float[] samples,
        int channels, int sampleRate, float threshold)
    {
        MicrophoneNoiseReducer.Process(samples, channels, sampleRate,
            threshold);
    }

    private static string BuildCompactInputMeterMarkup(float level)
    {
        var activeBars = Mathf.Clamp(Mathf.RoundToInt(level * 115f), 0, 14);
        var builder = new StringBuilder("<size=20>");
        for (var index = 0; index < 14; index++)
            builder.Append(index < activeBars
                ? (index > 10 ? "<color=#FF477E>▮</color>" : "<color=#BDFF14>▮</color>")
                : "<color=#292431>▯</color>");
        builder.Append("</size>　<color=#AAA6B5>");
        builder.Append(activeBars == 0 ? "还没听到人声" :
            activeBars < 4 ? "听到了，可以再靠近一点" : "人声输入正常");
        builder.Append("</color>");
        return builder.ToString();
    }

    private IEnumerator TranscribeWithPersistentQwenRoutine(
        string wavPath,
        int generation,
        bool liveRequest,
        Action<bool, string> completed)
    {
        if (aiRuntimeShuttingDown)
        {
            completed(false, "");
            yield break;
        }
        StartQwenLiveServer();
        if (qwenLiveServerProcess == null && !qwenLiveServerStarting)
        {
            completed(false, "");
            yield break;
        }
        var readyPath = Path.Combine(QwenLiveServerDirectory(), "ready.json");
        var readyStartedAt = Time.realtimeSinceStartup;
        // The server is normally warmed while the microphone is open. If it
        // still is not ready shortly after STOP, fall back instead of holding
        // the battle UI behind a long startup timeout.
        var readyTimeout = liveRequest ? 14f : 8f;
        while (!QwenLiveServerIsReady() &&
               Time.realtimeSinceStartup - readyStartedAt < readyTimeout)
        {
            if (liveRequest && generation != liveTranscriptionGeneration ||
                !liveRequest && generation != transcriptionGeneration)
            {
                completed(false, "");
                yield break;
            }
            if (qwenLiveServerProcess != null)
            {
                try
                {
                    if (qwenLiveServerProcess.HasExited)
                        break;
                }
                catch { break; }
            }
            yield return null;
        }
        if (!File.Exists(readyPath) || !QwenLiveServerIsReady())
        {
            completed(false, "");
            yield break;
        }

        var requestId = DateTime.UtcNow.Ticks + "-" +
                        UnityEngine.Random.Range(1000, 9999);
        var serverDirectory = QwenLiveServerDirectory();
        var requestPath = Path.Combine(serverDirectory,
            $"request-{requestId}.json");
        var temporaryRequestPath = requestPath + ".tmp";
        var responsePath = Path.Combine(serverDirectory,
            $"response-{requestId}.json");
        try
        {
            var requestPayload = new QwenServerRequest
            {
                audio = wavPath,
                language = QwenLanguageName(),
                prompt = BuildQwenPrompt(),
                max_new_tokens = liveRequest ? 256 : 1024
            };
            File.WriteAllText(temporaryRequestPath,
                JsonUtility.ToJson(requestPayload));
            File.Move(temporaryRequestPath, requestPath);
        }
        catch
        {
            completed(false, "");
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        // Full takes need more time than the rolling 5.5 second live windows.
        // The old eight-second limit caused a healthy recognizer to time out
        // and switch models immediately after STOP.
        var fullTakeSeconds = vocalClip != null ? vocalClip.length : 30f;
        var timeout = liveRequest
            ? 18f
            : Mathf.Clamp(10f + fullTakeSeconds * .75f, 20f, 60f);
        while (!File.Exists(responsePath) &&
               Time.realtimeSinceStartup - startedAt < timeout)
        {
            if (liveRequest && generation != liveTranscriptionGeneration ||
                !liveRequest && generation != transcriptionGeneration)
            {
                completed(false, "");
                yield break;
            }
            // A crashed server cannot create a response. Switch to the
            // one-shot recognizer immediately instead of waiting for timeout.
            if (!QwenLiveServerIsReady())
                break;
            yield return null;
        }

        var succeeded = false;
        var transcript = "";
        if (File.Exists(responsePath))
        {
            try
            {
                var payload = JsonUtility.FromJson<QwenServerResponse>(
                    File.ReadAllText(responsePath));
                succeeded = payload != null && payload.ok &&
                            IsUsefulTranscriptForCurrentTake(payload.text,
                                liveRequest);
                transcript = payload != null ? payload.text : "";
                File.Delete(responsePath);
            }
            catch { }
        }
        completed(succeeded, NormalizeRecognizedTranscript(transcript));
    }

    private IEnumerator TranscribeLiveSnapshot(AudioClip snapshot, int generation)
    {
        liveTranscriptionBusy = true;
        if (!HasVerifiedVocalEvidence(false))
        {
            liveTranscriptionStatus = SettingsText("短促噪声已忽略 · 等待连续人声",
                "SHORT NOISE IGNORED · WAITING FOR CONTINUOUS VOICE");
            liveTranscriptionBusy = false;
            yield break;
        }
        liveTranscriptionStatus = qwenLiveServerStarting
            ? "高精度识别正在启动"
            : "正在确认最近一句";
        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-whisper-live");
        Directory.CreateDirectory(workDirectory);
        var token = DateTime.UtcNow.Ticks.ToString();
        var wavPath = Path.Combine(workDirectory, $"live-{token}.wav");
        var outputPrefix = Path.Combine(workDirectory, $"live-{token}-text");
        float[] wavSamples;
        var wavChannels = snapshot.channels;
        var wavSampleRate = snapshot.frequency;
        try
        {
            // AudioClip.GetData is a Unity API and must stay on this thread.
            // Filtering, PCM conversion and disk I/O are plain managed work,
            // so keep them away from the render loop.
            wavSamples = WavAudioFile.CopySamples(snapshot);
        }
        catch (Exception exception)
        {
            liveTranscriptionStatus = SettingsText($"音频切片失败：{exception.Message}",
                $"AUDIO SLICE FAILED: {exception.Message}");
            liveTranscriptionBusy = false;
            yield break;
        }

        Task wavWriteTask;
        try
        {
            var leakThreshold = recordingGateThreshold;
            wavWriteTask = Task.Run(() =>
            {
                SuppressRecordedBeatLeakSamples(wavSamples, wavChannels,
                    wavSampleRate, leakThreshold);
                WavAudioFile.WriteSamples(wavSamples, wavChannels,
                    wavSampleRate, wavPath);
            });
        }
        catch (Exception exception)
        {
            liveTranscriptionStatus = SettingsText($"音频切片失败：{exception.Message}",
                $"AUDIO SLICE FAILED: {exception.Message}");
            liveTranscriptionBusy = false;
            yield break;
        }
        while (!wavWriteTask.IsCompleted &&
               generation == liveTranscriptionGeneration)
            yield return null;
        if (generation != liveTranscriptionGeneration)
        {
            liveTranscriptionBusy = false;
            yield break;
        }
        if (wavWriteTask.IsFaulted)
        {
            var message = wavWriteTask.Exception?.GetBaseException().Message ??
                          "unknown write error";
            liveTranscriptionStatus = SettingsText($"音频切片失败：{message}",
                $"AUDIO SLICE FAILED: {message}");
            liveTranscriptionBusy = false;
            yield break;
        }

        var qwenSucceeded = false;
        var qwenTranscript = "";
        yield return StartCoroutine(TranscribeWithPersistentQwenRoutine(
            wavPath, generation, true,
            (succeeded, transcript) =>
            {
                qwenSucceeded = succeeded;
                qwenTranscript = transcript;
            }));
        if (generation != liveTranscriptionGeneration)
        {
            liveTranscriptionBusy = false;
            yield break;
        }
        if (qwenSucceeded && HasVerifiedVocalEvidence(false))
        {
            ApplyLiveHypothesis(qwenTranscript);
            liveTranscriptionStatus =
                $"高精度临时识别 · 已确认 {liveConfirmedTranscript.Length} 字";
            liveTranscriptionBusy = false;
            yield break;
        }

        var whisperExecutable = ResolveWhisperCliPath();
        var whisperModel = ResolveLiveWhisperModel();
        if (string.IsNullOrWhiteSpace(whisperExecutable) || !File.Exists(whisperModel))
        {
            liveTranscriptionStatus = SettingsText("实时识别暂时不可用",
                "LIVE TRANSCRIPTION TEMPORARILY UNAVAILABLE");
            liveTranscriptionBusy = false;
            yield break;
        }

        liveTranscriptionStatus = SettingsText("高精度识别未就绪 · 使用兼容模式",
            "HIGH-ACCURACY TRANSCRIPTION NOT READY · USING COMPATIBILITY MODE");
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = whisperExecutable,
                Arguments = $"-ng -m {QuoteProcessArgument(whisperModel)} -f {QuoteProcessArgument(wavPath)} " +
                            $"-l {WhisperLanguageCode()} -t {OfflineRecognitionThreadCount()} " +
                            $"-bo 1 -bs 1 -sns -nth 0.45 " +
                            BuildWhisperPromptArgument(false) +
                            $"-otxt -of {QuoteProcessArgument(outputPrefix)} -np -nt",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            liveWhisperProcess = aiRuntimeProcesses.Start(startInfo,
                "Whisper");
        }
        catch (Exception exception)
        {
            liveTranscriptionStatus = SettingsText($"识别启动失败：{exception.Message}",
                $"TRANSCRIPTION START FAILED: {exception.Message}");
            liveTranscriptionBusy = false;
            yield break;
        }

        var process = liveWhisperProcess;
        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 45f &&
               generation == liveTranscriptionGeneration)
            yield return null;

        if (generation != liveTranscriptionGeneration)
        {
            TerminateProcessInBackground(process);
            liveTranscriptionBusy = false;
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            liveTranscriptionStatus = SettingsText("实时识别暂时跟不上",
                "LIVE TRANSCRIPTION IS FALLING BEHIND");
            liveTranscriptionBusy = false;
            yield break;
        }

        var transcriptPath = outputPrefix + ".txt";
        if (process.ExitCode == 0 && File.Exists(transcriptPath))
        {
            var result = CleanTranscript(File.ReadAllText(transcriptPath));
            if (IsUsefulTranscriptForCurrentTake(result, true))
            {
                ApplyLiveHypothesis(result);
            }
        }
        liveTranscriptionStatus = string.IsNullOrWhiteSpace(liveTranscript)
            ? "还没有听清"
            : $"临时识别 {liveTranscript.Length} 字";
        liveTranscriptionBusy = false;
        if (ReferenceEquals(liveWhisperProcess, process))
            liveWhisperProcess = null;
        aiRuntimeProcesses.Release(process);
    }

    private void ApplyLiveHypothesis(string incoming)
    {
        incoming = NormalizeRecognizedTranscript(incoming);
        if (!IsUsefulTranscript(incoming))
            return;

        if (string.IsNullOrWhiteSpace(livePreviousHypothesis))
        {
            liveTentativeTranscript = incoming;
        }
        else if (TryFindStableTranscriptSpan(
                     livePreviousHypothesis, incoming,
                     out var previousEnd, out var incomingEnd))
        {
            var stableChunk = livePreviousHypothesis.Substring(0, previousEnd);
            liveConfirmedTranscript = AppendTranscriptChunk(
                liveConfirmedTranscript, stableChunk);
            liveTentativeTranscript = incoming.Substring(incomingEnd).Trim();
            UpdateGuidedAlignmentFromTranscript(liveConfirmedTranscript);
            UpdateFlowScore(liveConfirmedTranscript);
        }
        else
        {
            // Do not let one unstable window rewrite text that has already been
            // confirmed by two recognitions.
            liveTentativeTranscript = incoming;
        }

        livePreviousHypothesis = incoming;
        liveTranscript = JoinTranscriptParts(
            liveConfirmedTranscript, liveTentativeTranscript);
    }

    private static bool TryFindStableTranscriptSpan(
        string previous,
        string incoming,
        out int previousEnd,
        out int incomingEnd)
    {
        previousEnd = 0;
        incomingEnd = 0;
        if (string.IsNullOrWhiteSpace(previous) ||
            string.IsNullOrWhiteSpace(incoming))
            return false;

        var bestLength = 0;
        var bestPreviousStart = 0;
        var bestIncomingStart = 0;
        for (var previousStart = 0; previousStart < previous.Length; previousStart++)
        {
            for (var incomingStart = 0; incomingStart < incoming.Length; incomingStart++)
            {
                var length = 0;
                while (previousStart + length < previous.Length &&
                       incomingStart + length < incoming.Length &&
                       char.ToLowerInvariant(previous[previousStart + length]) ==
                       char.ToLowerInvariant(incoming[incomingStart + length]))
                    length++;
                if (length <= bestLength)
                    continue;
                bestLength = length;
                bestPreviousStart = previousStart;
                bestIncomingStart = incomingStart;
            }
        }

        var containsCjk = false;
        for (var index = 0; index < bestLength; index++)
        {
            var character = previous[bestPreviousStart + index];
            if (character >= 0x4e00 && character <= 0x9fff)
            {
                containsCjk = true;
                break;
            }
        }
        var requiredLength = containsCjk ? 2 : 5;
        if (bestLength < requiredLength)
            return false;

        previousEnd = bestPreviousStart + bestLength;
        incomingEnd = bestIncomingStart + bestLength;
        return true;
    }

    private static string AppendTranscriptChunk(string existing, string chunk)
    {
        existing = CleanTranscript(existing);
        chunk = CleanTranscript(chunk);
        if (string.IsNullOrWhiteSpace(existing)) return chunk;
        if (string.IsNullOrWhiteSpace(chunk)) return existing;
        if (existing.IndexOf(chunk, StringComparison.OrdinalIgnoreCase) >= 0)
            return existing;

        var maximumOverlap = Mathf.Min(existing.Length, chunk.Length);
        for (var overlap = maximumOverlap; overlap >= 2; overlap--)
        {
            if (string.Compare(existing, existing.Length - overlap,
                    chunk, 0, overlap, StringComparison.OrdinalIgnoreCase) != 0)
                continue;
            return existing + chunk.Substring(overlap);
        }
        return JoinTranscriptParts(existing, chunk);
    }

    private static string JoinTranscriptParts(string first, string second)
    {
        first = (first ?? "").Trim();
        second = (second ?? "").Trim();
        if (first.Length == 0) return second;
        if (second.Length == 0) return first;
        var needsSpace = char.IsLetterOrDigit(first[first.Length - 1]) &&
                         char.IsLetterOrDigit(second[0]) &&
                         first[first.Length - 1] < 0x4e00 &&
                         second[0] < 0x4e00;
        return first + (needsSpace ? " " : "") + second;
    }

    private static string MergeLiveTranscript(string existing, string incoming)
    {
        existing = CleanTranscript(existing);
        incoming = CleanTranscript(incoming);
        if (string.IsNullOrWhiteSpace(existing)) return incoming;
        if (string.IsNullOrWhiteSpace(incoming)) return existing;
        if (incoming.IndexOf(existing, StringComparison.OrdinalIgnoreCase) >= 0)
            return incoming;
        if (existing.IndexOf(incoming, StringComparison.OrdinalIgnoreCase) >= 0)
            return existing;

        // Live snapshots contain the recording from its beginning up to the
        // current moment. Prefer the more complete hypothesis, but join a clear
        // suffix/prefix overlap when the recognizer changes punctuation.
        var maximumOverlap = Mathf.Min(existing.Length, incoming.Length);
        for (var overlap = maximumOverlap; overlap >= 2; overlap--)
        {
            if (string.Compare(existing, existing.Length - overlap,
                    incoming, 0, overlap, StringComparison.OrdinalIgnoreCase) == 0)
                return existing + incoming.Substring(overlap);
        }
        return incoming.Length >= existing.Length ? incoming : existing;
    }

    private void CancelLiveTranscription(bool clearText)
    {
        liveTranscriptionGeneration++;
        var process = liveWhisperProcess;
        liveWhisperProcess = null;
        TerminateProcessInBackground(process);
        liveTranscriptionBusy = false;
        liveInputLevel = 0f;
        if (clearText)
        {
            liveTranscript = "";
            liveConfirmedTranscript = "";
            liveTentativeTranscript = "";
            livePreviousHypothesis = "";
            transcriptViewportStart = 0;
            transcriptViewportTotalRows = 0;
            transcriptViewportFollowsLatest = true;
            liveTranscriptionStatus = SettingsText("等待录音", "WAITING TO RECORD");
        }
    }

    private string BuildLiveTranscriptMarkup(
        string transcript, int confirmedCharacterCount = -1)
    {
        var keyword = CurrentKeyword();
        var highlightedKeyword = MatchedKeywordToken(transcript, keyword);
        var keywordMask = new bool[transcript.Length];
        var rhymeMask = new bool[transcript.Length];
        if (!string.IsNullOrWhiteSpace(highlightedKeyword))
            MarkAllTokenMatches(transcript, highlightedKeyword, keywordMask);
        if (flowRhymeFinalized && !isRecording)
            foreach (var token in flowRhymeTokens)
                MarkLastTokenMatch(transcript, token, rhymeMask);

        var builder = new StringBuilder("<color=#AAA6B5>");
        for (var index = 0; index < transcript.Length; index++)
        {
            var tentative = confirmedCharacterCount >= 0 &&
                            index >= confirmedCharacterCount;
            var character = EscapeRichText(transcript[index].ToString());
            if (tentative)
                builder.Append("<color=#596572>").Append(character).Append("</color>");
            else if (keywordMask[index] && rhymeMask[index])
                builder.Append("<color=#FFD166><b>").Append(character)
                    .Append("</b></color>");
            else if (keywordMask[index])
                builder.Append("<color=#BDFF14><b>").Append(character)
                    .Append("</b></color>");
            else if (rhymeMask[index])
                builder.Append("<color=#C58CFF><b>").Append(character).Append("</b></color>");
            else
                builder.Append(character);
        }
        builder.Append("</color>");
        return builder.ToString();
    }

    private static void MarkAllTokenMatches(string text, string token,
        bool[] mask)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(token))
            return;
        var cursor = 0;
        while (cursor < text.Length)
        {
            var match = text.IndexOf(token, cursor,
                StringComparison.OrdinalIgnoreCase);
            if (match < 0) break;
            for (var index = match;
                 index < Mathf.Min(mask.Length, match + token.Length); index++)
                mask[index] = true;
            cursor = match + Mathf.Max(1, token.Length);
        }
    }

    private static void MarkLastTokenMatch(string text, string token,
        bool[] mask)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(token))
            return;
        var match = text.LastIndexOf(token,
            StringComparison.OrdinalIgnoreCase);
        if (match < 0) return;
        for (var index = match;
             index < Mathf.Min(mask.Length, match + token.Length); index++)
            mask[index] = true;
    }

    private void UpdateGuidedPerformance(float deltaTime)
    {
        if (!isRecording)
            return;

        UpdateLowVoiceWarning(deltaTime);
        var now = Time.time;
        var rawSoundPresent = liveInputLevel > .012f;
        var risingTransient = rawSoundPresent &&
                              (flowPreviousVoiceLevel <= .011f ||
                               liveInputLevel > flowPreviousVoiceLevel * 1.42f);
        flowPreviousVoiceLevel = liveInputLevel;
        if (rawSoundPresent && liveInputLikelyVoice)
        {
            if (!flowVoiceGateOpen && flowPendingVoiceOnsetAt < 0f &&
                (risingTransient || flowVoiceCandidateSeconds <= .001f))
                flowPendingVoiceOnsetAt = now;
            flowVoiceCandidateSeconds += Mathf.Max(0f, deltaTime);
            if (flowVoiceCandidateSeconds >= .24f)
                flowVoiceGateOpen = true;
        }
        else
        {
            flowVoiceCandidateSeconds = Mathf.Max(0f,
                flowVoiceCandidateSeconds - Mathf.Max(0f, deltaTime) * 3f);
            if (flowVoiceCandidateSeconds <= .001f)
            {
                flowVoiceGateOpen = false;
                flowPendingVoiceOnsetAt = -1f;
            }
        }
        var voicePresent = rawSoundPresent && flowVoiceGateOpen;
        if (voicePresent)
        {
            flowDetectedVoiceSeconds += Mathf.Max(0f, deltaTime);
            flowClarityTotal += Mathf.InverseLerp(.0025f, .035f,
                liveInputLevel);
            flowClaritySamples++;
        }
        if (voicePresent && transcriptionUsesLyricGuide &&
            !string.IsNullOrWhiteSpace(lyrics))
        {
            guidedVoiceSeconds += Mathf.Max(0f, deltaTime);
            var lyricCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
            var expectedVocalSeconds = Mathf.Clamp(
                lyricCharacters * .12f, 4.5f,
                MaximumRecordingSeconds - 2f);
            var voiceProgress = guidedVoiceSeconds / expectedVocalSeconds;
            var elapsedProgress = Mathf.Clamp01(
                (Time.time - recordStartedAt) /
                (MaximumRecordingSeconds - .5f));
            guidedLyricProgress = Mathf.Max(guidedLyricProgress,
                Mathf.Clamp01(Mathf.Min(voiceProgress, elapsedProgress + .16f)));
        }

        UpdateLiveVocalComponents();
        UpdateRecordingDnaLive();
        RecalculateFlowScore();

        // A candidate onset is scored only after at least 240 ms of
        // voice-like continuation. Preserve its original timestamp so the
        // validation delay does not make an on-beat syllable appear late.
        var scoredOnsetAt = -1f;
        if (voicePresent && flowPendingVoiceOnsetAt >= 0f)
        {
            scoredOnsetAt = flowPendingVoiceOnsetAt;
            flowPendingVoiceOnsetAt = -1f;
        }
        else if (voicePresent && risingTransient)
        {
            scoredOnsetAt = now;
        }
        if (scoredOnsetAt < 0f || scoredOnsetAt - flowLastOnsetAt < .16f ||
            flowRhythmAttempts >= 40)
            return;

        flowLastOnsetAt = scoredOnsetAt;
        flowRhythmAttempts++;
        var secondsPerBeat = 60f / Mathf.Max(1f, CurrentPerformanceBpm());
        var subdivision = secondsPerBeat * .5f;
        var elapsed = Mathf.Max(0f, scoredOnsetAt - recordStartedAt);
        var nearestGrid = Mathf.Round(elapsed / subdivision) * subdivision;
        var timingError = Mathf.Abs(elapsed - nearestGrid);
        var tolerance = Mathf.Clamp(subdivision * .44f, .085f, .145f);
        var maximumError = Mathf.Max(.001f, subdivision * .5f);
        flowTimingQualityTotal += Mathf.Clamp01(1f - timingError / maximumError);
        if (timingError <= tolerance)
        {
            flowRhythmHits++;
            flowRhythmChain++;
            guidedLastRhythmAwardAt = guidedVoiceSeconds;
            UpdateLiveVocalComponents();
            var gained = RecalculateFlowScore();
            if (gained > 0)
            {
                flowScoreFlashUntil = Time.unscaledTime + .90f;
                flowScoreFeedback =
                    $"+{gained}　踩中节拍 · FLOW CHAIN ×{flowRhythmChain}";
            }
        }
        else
        {
            flowRhythmChain = 0;
            UpdateLiveVocalComponents();
            RecalculateFlowScore();
            flowScoreFeedback = SettingsText("擦过拍点 · 不扣分，下一句继续",
                "GRAZED THE BEAT · NO PENALTY, KEEP GOING");
        }
    }

    private void UpdateLiveVocalComponents()
    {
        if (flowRhythmAttempts > 0)
        {
            var hitRate = flowRhythmHits / (float)flowRhythmAttempts;
            var timingQuality = flowTimingQualityTotal / flowRhythmAttempts;
            var measured = (hitRate * .65f + timingQuality * .35f) * 100f;
            var confidence = Mathf.InverseLerp(2f, 8f, flowRhythmAttempts);
            vocalRhythmStabilityScore = Mathf.Clamp(Mathf.RoundToInt(
                Mathf.Lerp(35f, measured, confidence)), 0, 100);
        }

        var elapsed = Mathf.Max(.1f, Time.time - recordStartedAt);
        var liveActivityRatio = flowDetectedVoiceSeconds / elapsed;
        vocalActivityScore = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.InverseLerp(.08f, .58f, liveActivityRatio) * 100f), 0, 100);

        if (flowClaritySamples > 0)
            vocalClarityScore = Mathf.Clamp(Mathf.RoundToInt(
                flowClarityTotal / flowClaritySamples * 100f), 0, 100);

        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
        {
            var guidedProgress = Mathf.Max(guidedLyricProgress,
                guidedConfirmedProgress);
            vocalCompletenessScore = Mathf.Clamp(
                Mathf.RoundToInt(guidedProgress * 100f), 0, 100);
        }
        else
        {
            vocalCompletenessScore = Mathf.Clamp(Mathf.RoundToInt(
                Mathf.InverseLerp(1.5f, 10f,
                    flowDetectedVoiceSeconds) * 100f), 0, 100);
        }
    }

    private void UpdateLowVoiceWarning(float deltaTime)
    {
        if (Time.time - recordStartedAt < 1.25f)
        {
            lowVoiceSeconds = 0f;
            return;
        }

        var warningThreshold = Mathf.Max(.0045f,
            recordingGateThreshold * .72f);
        if (liveInputLevel < warningThreshold)
            lowVoiceSeconds += Mathf.Max(0f, deltaTime);
        else
            lowVoiceSeconds = Mathf.Max(0f,
                lowVoiceSeconds - Mathf.Max(0f, deltaTime) * 2.4f);

        if (lowVoiceSeconds >= 1.15f)
            lowVoiceWarningUntil = Time.unscaledTime + .22f;
    }

    private void UpdateGuidedAlignmentFromTranscript(string transcript)
    {
        if (!transcriptionUsesLyricGuide || string.IsNullOrWhiteSpace(lyrics))
            return;
        var guide = CompactLyricText(lyrics);
        var heard = CompactLyricText(transcript);
        if (guide.Length == 0 || heard.Length == 0) return;

        var cursor = 0;
        var matched = 0;
        var lastMatched = -1;
        for (var index = 0; index < heard.Length; index++)
        {
            var found = guide.IndexOf(heard[index], cursor);
            if (found < 0) continue;
            matched++;
            lastMatched = found;
            cursor = found + 1;
        }

        var requiredMatches = Mathf.Clamp(Mathf.CeilToInt(heard.Length * .25f), 2, 5);
        if (matched < requiredMatches || lastMatched < 0) return;
        guidedConfirmedProgress = Mathf.Max(guidedConfirmedProgress,
            (lastMatched + 1f) / guide.Length);
        guidedLyricProgress = Mathf.Max(guidedLyricProgress, guidedConfirmedProgress);
    }

    private string[] BuildGuidedLyricRows()
    {
        var lines = SplitLyricEditorLines(lyrics);
        var rows = new string[4];
        for (var visibleLine = 0; visibleLine < rows.Length; visibleLine++)
        {
            var lineIndex = transcriptViewportStart + visibleLine;
            if (lineIndex >= lines.Length)
            {
                rows[visibleLine] = "";
                continue;
            }
            var line = lines[lineIndex] ?? "";
            rows[visibleLine] = EscapeRichText(line);
        }
        return rows;
    }


    private void HandleTranscriptViewportScroll(Rect rect)
    {
        if (transcriptViewportTotalRows <= TranscriptViewportPageSize ||
            !rect.Contains(Event.current.mousePosition) ||
            Event.current.type != EventType.ScrollWheel)
            return;

        var direction = Event.current.delta.y > 0f ? 1 : -1;
        MoveTranscriptViewportPage(direction);
        Event.current.Use();
    }

    private void DrawRecordTranscriptPager()
    {
        if (transcriptViewportTotalRows <= TranscriptViewportPageSize) return;

        var previousRect = RecordPlateRect(554f, 582f, 48f, 38f);
        var pageRect = RecordPlateRect(606f, 582f, 73f, 38f);
        var nextRect = RecordPlateRect(683f, 582f, 48f, 38f);
        var pageIndex = TranscriptViewportPageIndex();
        var pageCount = TranscriptViewportPageCount();

        if (DrawRecordTranscriptPageButton(previousRect, "<",
                pageIndex > 0,
                SettingsText("上一页", "PREVIOUS PAGE")))
            MoveTranscriptViewportPage(-1);

        GUI.color = new Color(.025f, .045f, .060f, .96f);
        GUI.DrawTexture(pageRect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f);
        DrawOutline(pageRect, 1f);
        var pageStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        GUI.Label(pageRect, $"{pageIndex + 1}/{pageCount}", pageStyle);
        GUI.color = Color.white;

        if (DrawRecordTranscriptPageButton(nextRect, ">",
                pageIndex + 1 < pageCount,
                SettingsText("下一页", "NEXT PAGE")))
            MoveTranscriptViewportPage(1);
    }

    private bool DrawRecordTranscriptPageButton(Rect rect, string glyph,
        bool enabled, string tooltip)
    {
        var wasEnabled = GUI.enabled;
        var interactive = wasEnabled && enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);

        GUI.color = interactive
            ? new Color(beatIce.r, beatIce.g, beatIce.b, hovered ? .28f : .12f)
            : new Color(.10f, .12f, .15f, .55f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = interactive
            ? new Color(beatIce.r, beatIce.g, beatIce.b, .82f)
            : new Color(.30f, .34f, .38f, .52f);
        DrawOutline(rect, 1f);
        var arrowStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 1),
            contentOffset = Vector2.zero
        };
        GUI.Label(rect, glyph, arrowStyle);
        GUI.color = Color.white;

        GUI.enabled = interactive;
        if (interactive) UseHandCursor(rect);
        var clicked = UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
        GUI.enabled = wasEnabled;
        return clicked;
    }

    private void MoveTranscriptViewportPage(int direction)
    {
        var pageCount = TranscriptViewportPageCount();
        var pageIndex = Mathf.Clamp(
            TranscriptViewportPageIndex() + direction, 0, pageCount - 1);
        transcriptViewportStart = pageIndex * TranscriptViewportPageSize;
        transcriptViewportFollowsLatest = pageIndex == pageCount - 1;
    }

    private void ShowRecordedTranscriptFirstPage()
    {
        transcriptViewportStart = 0;
        // Live recognition follows the newest row, but a completed take is a
        // document to read from the beginning. Keep it on page one until the
        // player explicitly uses the pager.
        transcriptViewportFollowsLatest = false;
    }

    private int TranscriptViewportPageIndex()
    {
        if (transcriptViewportTotalRows <= 0) return 0;
        return Mathf.Clamp(
            transcriptViewportStart / TranscriptViewportPageSize,
            0, TranscriptViewportPageCount() - 1);
    }

    private int TranscriptViewportPageCount()
    {
        return Mathf.Max(1, Mathf.CeilToInt(
            transcriptViewportTotalRows / (float)TranscriptViewportPageSize));
    }

    private static int LastTranscriptPageStart(int totalRows)
    {
        if (totalRows <= 0) return 0;
        return (totalRows - 1) / TranscriptViewportPageSize *
               TranscriptViewportPageSize;
    }

    private string TranscriptViewportRangeLabel()
    {
        if (transcriptViewportTotalRows <= 0)
            return "0 / 0";
        var first = Mathf.Clamp(transcriptViewportStart + 1,
            1, transcriptViewportTotalRows);
        var last = Mathf.Min(
            transcriptViewportStart + TranscriptViewportPageSize,
            transcriptViewportTotalRows);
        return transcriptViewportTotalRows > TranscriptViewportPageSize
            ? $"LINES {first}-{last} / {transcriptViewportTotalRows} · " +
              $"PAGE {TranscriptViewportPageIndex() + 1}/{TranscriptViewportPageCount()}"
            : $"LINES {first}-{last} / {transcriptViewportTotalRows}";
    }

    private static string CompactLyricText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private void DrawFlowScorePanel()
    {
        var flashing = Time.unscaledTime < flowScoreFlashUntil;
        GUILayout.BeginHorizontal();
        GUI.color = flashing ? acid : Color.white;
        GUILayout.Label($"FLOW SCORE　{flowScore:000}", subtitleStyle);
        GUI.color = Color.white;
        GUILayout.FlexibleSpace();
        GUILayout.Label($"节奏 {flowRhythmHits}　主题 {(recordingTaskRelevanceScore >= 0 ? recordingTaskRelevanceScore.ToString() : "录后")}　押韵 {(flowRhymeFinalized ? flowRhymeBonus.ToString() : "录后")}",
            smallStyle);
        GUILayout.EndHorizontal();
        GUILayout.Label(isArmingRecording
                ? "倒数结束后开始分析演唱"
                : isRecording && string.IsNullOrWhiteSpace(liveTranscript)
                    ? "节奏即时计分 · 整段主题与押韵等待本地识别"
                    : flowScoreFeedback,
            smallStyle, GUILayout.Height(22));
        GUILayout.Space(6);
    }

    private void ResetFlowScore()
    {
        flowScore = 0;
        flowKeywordHits = 0;
        recordingTaskRelevanceScore = -1;
        flowRhymeHits = 0;
        flowRhymeBonus = 0;
        flowRhymeAccuracy = 0;
        flowRhymeDensity = 0;
        flowRhymeChainScore = 0;
        flowRhymeComplexity = 0;
        flowRhymeScheme = "—";
        flowRhymeFinalized = false;
        flowRhymeTokens.Clear();
        flowRhythmHits = 0;
        flowRhythmAttempts = 0;
        flowTimingQualityTotal = 0f;
        flowRhythmChain = 0;
        vocalRhythmStabilityScore = 0;
        vocalActivityScore = 0;
        vocalClarityScore = 0;
        vocalCompletenessScore = 0;
        ResetRecordingDna();
        flowDetectedVoiceSeconds = 0f;
        flowClarityTotal = 0f;
        flowClaritySamples = 0;
        flowScoreFeedback = SettingsText("等待开麦", "WAITING FOR THE MIC");
        lastFlowScoredTranscript = "";
        flowScoreFlashUntil = 0f;
        flowPreviousVoiceLevel = 0f;
        flowLastOnsetAt = -10f;
        liveInputLikelyVoice = false;
        flowVoiceGateOpen = false;
        flowVoiceCandidateSeconds = 0f;
        flowPendingVoiceOnsetAt = -1f;
        lowVoiceSeconds = 0f;
        lowVoiceWarningUntil = 0f;
        guidedLyricProgress = 0f;
        guidedConfirmedProgress = 0f;
        guidedVoiceSeconds = 0f;
        guidedLastRhythmAwardAt = 0f;
    }

    private void UpdateFlowScore(string transcript, bool finalizeRhyme = false)
    {
        transcript = (transcript ?? "").Trim();
        if (string.IsNullOrWhiteSpace(transcript) ||
            !finalizeRhyme && string.Equals(transcript, lastFlowScoredTranscript,
                StringComparison.Ordinal))
            return;

        var keyword = CurrentKeyword();
        var detectedKeywordHits = KeywordMatched(transcript, keyword) ? 1 : 0;
        flowKeywordHits = Mathf.Max(flowKeywordHits, detectedKeywordHits);
        if (finalizeRhyme)
        {
            var rhyme = AnalyzeRecordedRhymes(transcript);
            flowRhymeHits = rhyme.pairCount;
            flowRhymeBonus = rhyme.bonus;
            flowRhymeAccuracy = rhyme.accuracy;
            flowRhymeDensity = rhyme.density;
            flowRhymeChainScore = rhyme.chain;
            flowRhymeComplexity = rhyme.complexity;
            flowRhymeScheme = rhyme.scheme;
            flowRhymeFinalized = true;
            flowRhymeTokens.Clear();
            foreach (var token in rhyme.matchedTokens)
                flowRhymeTokens.Add(token);
        }
        lastFlowScoredTranscript = transcript;

        var gained = RecalculateFlowScore();
        if (gained > 0)
            flowScoreFlashUntil = Time.unscaledTime + 1.1f;
        flowScoreFeedback = gained == 0
            ? finalizeRhyme
                ? flowRhymeBonus > 0
                    ? $"押韵分析完成 · {flowRhymeScheme} 韵式 · +{flowRhymeBonus}"
                    : "押韵分析完成 · 没有形成稳定韵脚，不扣分"
                : "已更新识别文字 · 停止录音后评定整段主题"
            : flowRhymeBonus > 0
                ? $"+{gained}　{flowRhymeScheme} 韵式 · 押韵 +{flowRhymeBonus}"
                : $"+{gained}　演唱表现已更新";
    }

    private int RecalculateFlowScore()
    {
        var previousScore = flowScore;
        UpdateRecordingDnaTextMetrics();
        flowScore = Mathf.Clamp(Mathf.RoundToInt(
            RecordingDnaOverall() +
            flowRhymeBonus), 0, 100);
        return Mathf.Max(0, flowScore - previousScore);
    }

    private void EvaluateRecordedTaskRelevance(string completeTranscript)
    {
        recordingTaskRelevanceScore = -1;
        if (freeSessionMode || specialDissActive || producerCollabActive ||
            briefIndex == 4 || string.IsNullOrWhiteSpace(completeTranscript))
            return;

        recordingTaskRelevanceScore = TaskLyricRelevancePolicy.Score(
            briefIndex, completeTranscript);
        flowScoreFeedback += SettingsText(
            $" · 整段主题相关度 {recordingTaskRelevanceScore}",
            $" · FULL-VERSE THEME RELEVANCE {recordingTaskRelevanceScore}");
    }

    private bool KeywordMatched(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return false;
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (UsesEnglishContent())
            return false;

        // 中文语音识别偶尔会漏掉短虚词。长任务词允许命中开头或结尾
        // 的两个核心字，让玩家确实提到主题时不会因为一个字识别错而丢分。
        if (keyword.Length >= 3)
        {
            var prefix = keyword.Substring(0, 2);
            var suffix = keyword.Substring(keyword.Length - 2, 2);
            return transcript.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   transcript.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return false;
    }

    private string MatchedKeywordToken(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return "";
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return keyword;
        if (UsesEnglishContent())
            return "";
        if (keyword.Length < 3) return "";
        var prefix = keyword.Substring(0, 2);
        if (transcript.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0)
            return prefix;
        var suffix = keyword.Substring(keyword.Length - 2, 2);
        return transcript.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0 ? suffix : "";
    }

    private static HashSet<int> FindLikelyRhymeEndings(string text)
    {
        var endings = new List<KeyValuePair<int, string>>();
        for (var index = 0; index <= text.Length; index++)
        {
            var boundary = index == text.Length ||
                           "，。！？!?；;,.、\n\r".IndexOf(text[index]) >= 0;
            if (!boundary) continue;
            var ending = index - 1;
            while (ending >= 0 && char.IsWhiteSpace(text[ending])) ending--;
            if (ending < 0) continue;
            endings.Add(new KeyValuePair<int, string>(ending, RhymeFamily(text[ending])));
        }

        var familyCounts = new Dictionary<string, int>();
        foreach (var ending in endings)
            familyCounts[ending.Value] = familyCounts.TryGetValue(ending.Value, out var count) ? count + 1 : 1;

        var result = new HashSet<int>();
        foreach (var ending in endings)
            if (familyCounts[ending.Value] >= 2)
                result.Add(ending.Key);
        return result;
    }

    private static string RhymeFamily(char character)
    {
        const string ao = "到好早老高笑掉要靠抱跑道帽少票调聊销";
        const string ang = "上想忙光场强浪样方伤当唱响张烫";
        const string ai = "来开爱在败外带海白坏台牌待徊";
        const string ou = "头口走后手楼够酒愁收";
        const string an = "难看完钱前天边脸烟年见";
        const string eng = "成生声等冷梦风疼能";
        const string ing = "命听醒情赢名星心静明";
        const string i = "你里起自己地意记离";
        const string u = "路住输苦酷书不目";
        if (ao.IndexOf(character) >= 0) return "ao";
        if (ang.IndexOf(character) >= 0) return "ang";
        if (ai.IndexOf(character) >= 0) return "ai";
        if (ou.IndexOf(character) >= 0) return "ou";
        if (an.IndexOf(character) >= 0) return "an";
        if (eng.IndexOf(character) >= 0) return "eng";
        if (ing.IndexOf(character) >= 0) return "ing";
        if (i.IndexOf(character) >= 0) return "i";
        if (u.IndexOf(character) >= 0) return "u";
        return char.ToLowerInvariant(character).ToString();
    }

    private RhymeAnalysis AnalyzeRecordedRhymes(string transcript,
        bool inferMissingLines = true)
    {
        var analysis = new RhymeAnalysis();
        var segments = SplitRhymeLines(transcript, inferMissingLines);
        var lines = new List<RhymeLine>();
        foreach (var segment in segments)
        {
            var line = BuildRhymeLine(segment);
            if (line.exactUnits.Count > 0)
                lines.Add(line);
        }
        if (lines.Count < 2)
            return analysis;

        var schemeFamilies = new Dictionary<string, char>();
        var scheme = new StringBuilder();
        var nextScheme = 'A';
        foreach (var line in lines)
        {
            var family = line.familyUnits[0];
            var familySeparator = family.IndexOf(':');
            if (familySeparator > 0)
                family = family.Substring(0, familySeparator);
            if (!schemeFamilies.TryGetValue(family, out var marker))
            {
                marker = nextScheme;
                schemeFamilies[family] = marker;
                if (nextScheme < 'Z') nextScheme++;
            }
            scheme.Append(marker);
        }
        analysis.scheme = scheme.ToString();

        var similarityTotal = 0f;
        var matchedLines = 0;
        var longestUnits = 0;
        var currentChain = 0;
        var longestChain = 0;
        for (var index = 1; index < lines.Count; index++)
        {
            var bestSimilarity = 0f;
            var bestUnits = 0;
            var bestPrevious = -1;
            var earliest = Mathf.Max(0, index - 3);
            for (var previous = index - 1; previous >= earliest; previous--)
            {
                var similarity = CompareRhymeLines(lines[index],
                    lines[previous], out var matchingUnits);
                if (similarity <= bestSimilarity) continue;
                bestSimilarity = similarity;
                bestUnits = matchingUnits;
                bestPrevious = previous;
            }

            if (bestSimilarity >= .45f)
            {
                matchedLines++;
                analysis.pairCount++;
                similarityTotal += bestSimilarity;
                longestUnits = Mathf.Max(longestUnits, bestUnits);
                if (!string.IsNullOrWhiteSpace(lines[index].highlightToken))
                    analysis.matchedTokens.Add(lines[index].highlightToken);
                if (bestPrevious >= 0 &&
                    !string.IsNullOrWhiteSpace(lines[bestPrevious].highlightToken))
                    analysis.matchedTokens.Add(lines[bestPrevious].highlightToken);
            }

            var adjacentSimilarity = CompareRhymeLines(lines[index],
                lines[index - 1], out _);
            currentChain = adjacentSimilarity >= .55f ? currentChain + 1 : 0;
            longestChain = Mathf.Max(longestChain, currentChain);
        }

        if (analysis.pairCount == 0)
            return analysis;

        analysis.accuracy = Mathf.RoundToInt(
            similarityTotal / analysis.pairCount * 100f);
        analysis.density = Mathf.RoundToInt(
            matchedLines / (float)(lines.Count - 1) * 100f);
        analysis.chain = Mathf.RoundToInt(
            longestChain / (float)Mathf.Max(1, lines.Count - 1) * 100f);
        analysis.complexity = longestUnits >= 3 ? 100 :
            longestUnits == 2 ? 75 : 35;
        // Each accepted rhyme link is worth a clear +5. Similarity, density,
        // multi-syllable matching and repeat-word penalties decide whether a
        // link is accepted; no fractional reward is hidden from the player.
        analysis.bonus = analysis.pairCount * 5;
        return analysis;
    }

    private RhymeAnalysis AnalyzeDissRhymes(string transcript)
    {
        // A typed Diss is presented as one attack sentence, while the regular
        // recording analyzer expects punctuation-delimited lyric lines. Keep
        // explicit line endings authoritative, then recognize the natural
        // contrast breaks people use when writing a punchline without commas.
        var explicitAnalysis = AnalyzeRecordedRhymes(transcript, false);
        if (explicitAnalysis.pairCount > 0)
            return explicitAnalysis;

        var clauses = SplitDissRhymeClauses(transcript);
        if (clauses.Count < 2)
        {
            var balancedAnalysis = AnalyzeBalancedDissRhyme(transcript);
            return balancedAnalysis.pairCount > explicitAnalysis.pairCount
                ? balancedAnalysis : explicitAnalysis;
        }
        return AnalyzeRecordedRhymes(string.Join("\n", clauses), false);
    }

    private RhymeAnalysis AnalyzeBalancedDissRhyme(string transcript)
    {
        var noMatch = new RhymeAnalysis();
        if (string.IsNullOrWhiteSpace(transcript) || !ContainsCjk(transcript))
            return noMatch;

        // Last-resort support for compact bars such as
        // "你说你是王我看你像只狼". Search only the balanced middle of a
        // sufficiently long CJK sentence; this recognizes an intentional
        // internal bar ending without chopping arbitrary text into four parts.
        var compact = Regex.Replace(transcript, @"[^\u3400-\u9fff]", "");
        if (compact.Length < 8) return noMatch;
        var minimumBoundary = Mathf.Max(4,
            Mathf.CeilToInt(compact.Length * .30f));
        var maximumBoundary = Mathf.Min(compact.Length - 4,
            Mathf.FloorToInt(compact.Length * .70f));
        var bestBoundary = -1;
        var bestSimilarity = 0f;
        for (var boundary = minimumBoundary;
             boundary <= maximumBoundary; boundary++)
        {
            var left = BuildRhymeLine(compact.Substring(0, boundary));
            var right = BuildRhymeLine(compact.Substring(boundary));
            var similarity = CompareRhymeLines(left, right, out _);
            if (similarity < .55f || similarity <= bestSimilarity) continue;
            bestSimilarity = similarity;
            bestBoundary = boundary;
        }
        if (bestBoundary < 0) return noMatch;
        return AnalyzeRecordedRhymes(
            compact.Substring(0, bestBoundary) + "\n" +
            compact.Substring(bestBoundary), false);
    }

    private static List<string> SplitDissRhymeClauses(string transcript)
    {
        var clauses = new List<string>();
        if (string.IsNullOrWhiteSpace(transcript)) return clauses;

        var explicitPieces = Regex.Split(transcript,
            @"[，。！？!?；;,:：/／|｜\n\r]+|\s*[—–]\s*");
        AddDissRhymeClauses(clauses, explicitPieces);
        if (clauses.Count >= 2) return clauses;

        var clean = transcript.Trim();
        clauses.Clear();
        if (ContainsCjk(clean))
        {
            // Chinese players often use a space as the visual bar break.
            // Accept it only when both sides are substantial CJK phrases so
            // mixed-language wording is not split into individual words.
            var spaced = Regex.Split(clean, @"\s+");
            var spacedClauses = new List<string>();
            AddDissRhymeClauses(spacedClauses, spaced);
            var allCjkPhrases = spacedClauses.Count >= 2;
            for (var index = 0; index < spacedClauses.Count; index++)
                if (!ContainsCjk(spacedClauses[index]))
                {
                    allCjkPhrases = false;
                    break;
                }
            if (allCjkPhrases) return spacedClauses;

            return SplitDissAtConnectors(clean,
                @"但是|可是|不过|其实|只是|结果|可惜|反而|最后|却|但");
        }

        return SplitDissAtConnectors(clean,
            @"\b(?:but|yet|while|though|instead|still|then)\b",
            RegexOptions.IgnoreCase);
    }

    private static List<string> SplitDissAtConnectors(string source,
        string pattern, RegexOptions options = RegexOptions.None)
    {
        var result = new List<string>();
        var matches = Regex.Matches(source, pattern, options);
        var start = 0;
        foreach (Match match in matches)
        {
            // Keep the connector on the following clause. A connector at the
            // beginning is not a useful line break.
            if (match.Index - start < 2) continue;
            var clause = source.Substring(start, match.Index - start).Trim();
            if (clause.Length >= 2) result.Add(clause);
            start = match.Index;
        }
        var tail = source.Substring(start).Trim();
        if (tail.Length >= 2) result.Add(tail);
        if (result.Count < 2) result.Clear();
        return result;
    }

    private static void AddDissRhymeClauses(List<string> destination,
        IEnumerable<string> pieces)
    {
        foreach (var piece in pieces)
        {
            var clean = piece.Trim();
            if (clean.Length >= 2) destination.Add(clean);
        }
    }

    private List<string> SplitRhymeLines(string transcript,
        bool inferMissingLines = true)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(transcript)) return lines;
        var pieces = transcript.Split(
            new[] { '，', '。', '！', '？', '!', '?', '；', ';', ',', '\n', '\r' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var piece in pieces)
        {
            var clean = piece.Trim();
            if (clean.Length >= 2) lines.Add(clean);
        }
        if (lines.Count >= 2 || !inferMissingLines) return lines;

        // Some ASR results contain no punctuation. Estimate bar-sized lyric
        // lines from recording length instead of treating the whole take as
        // one sentence and losing every rhyme.
        lines.Clear();
        var secondsPerBar = 60f / Mathf.Max(1f, CurrentPerformanceBpm()) * 4f;
        var estimatedLines = vocalClip == null ? 4 : Mathf.Clamp(
            Mathf.RoundToInt(vocalClip.length / secondsPerBar), 2, 12);
        var hasCjk = ContainsCjk(transcript);
        if (hasCjk)
        {
            var compact = Regex.Replace(transcript, @"\s+", "");
            var size = Mathf.Clamp(Mathf.CeilToInt(
                compact.Length / (float)estimatedLines), 5, 16);
            for (var offset = 0; offset < compact.Length; offset += size)
                lines.Add(compact.Substring(offset,
                    Mathf.Min(size, compact.Length - offset)));
        }
        else
        {
            var words = Regex.Matches(transcript.ToLowerInvariant(),
                @"[a-z][a-z']*");
            var size = Mathf.Clamp(Mathf.CeilToInt(
                words.Count / (float)estimatedLines), 3, 10);
            for (var offset = 0; offset < words.Count; offset += size)
            {
                var builder = new StringBuilder();
                for (var index = offset;
                     index < Mathf.Min(words.Count, offset + size); index++)
                {
                    if (builder.Length > 0) builder.Append(' ');
                    builder.Append(words[index].Value);
                }
                if (builder.Length > 0) lines.Add(builder.ToString());
            }
        }
        return lines;
    }

    private RhymeLine BuildRhymeLine(string segment)
    {
        var line = new RhymeLine();
        if (string.IsNullOrWhiteSpace(segment)) return line;

        var endingIndex = segment.Length - 1;
        while (endingIndex >= 0 && !char.IsLetterOrDigit(segment[endingIndex]))
            endingIndex--;
        const string particles = "的了啊呀吧吗呢嘛呐哦噢哟啦着过么哈诶欸喽";
        while (endingIndex >= 0 && particles.IndexOf(segment[endingIndex]) >= 0)
            endingIndex--;
        if (endingIndex < 0) return line;

        // Mixed-language lyrics are common (for example a Chinese sentence
        // ending in "Verse" or an English word followed by 啊). Rhyme data
        // must follow the actual final pronounceable token, not whether any
        // CJK character exists somewhere earlier in the full line.
        var endingIsCjk = segment[endingIndex] >= 0x3400 &&
                          segment[endingIndex] <= 0x9fff;
        EnsureRhymeDataLoaded(endingIsCjk);

        if (endingIsCjk)
        {
            line.lastToken = segment[endingIndex].ToString();
            var display = new StringBuilder();
            for (var index = endingIndex;
                 index >= 0 && line.exactUnits.Count < 3; index--)
            {
                var character = segment[index];
                if (character < 0x3400 || character > 0x9fff) continue;
                display.Insert(0, character);
                var exact = mandarinRhymeReadings != null &&
                            mandarinRhymeReadings.TryGetValue(character, out var reading)
                    ? reading : "char:" + character;
                line.exactUnits.Add(exact);
                line.familyUnits.Add(ChineseRhymeFamily(exact));
            }
            line.ending = display.ToString();
            line.highlightToken = line.ending.Length > 2
                ? line.ending.Substring(line.ending.Length - 2)
                : line.ending;
            return line;
        }

        var matches = Regex.Matches(segment.ToLowerInvariant(), @"[a-z][a-z']*");
        var endingWords = new List<string>();
        if (matches.Count > 0)
            line.lastToken = matches[matches.Count - 1].Value;
        for (var index = matches.Count - 1;
             index >= 0 && line.exactUnits.Count < 3; index--)
        {
            var word = matches[index].Value;
            if (englishRhymeReadings == null ||
                !englishRhymeReadings.TryGetValue(word, out var pronunciation))
                pronunciation = EnglishSpellingRhyme(word);
            if (string.IsNullOrWhiteSpace(pronunciation)) continue;
            endingWords.Insert(0, word);
            line.exactUnits.Add(pronunciation);
            line.familyUnits.Add(EnglishRhymeFamily(pronunciation));
        }
        line.ending = string.Join(" ", endingWords);
        line.highlightToken = line.lastToken;
        return line;
    }

    private static float CompareRhymeLines(RhymeLine left, RhymeLine right,
        out int matchingUnits, bool penalizeRepeatedToken = true)
    {
        matchingUnits = 0;
        var count = Mathf.Min(left.exactUnits.Count, right.exactUnits.Count);
        if (count == 0) return 0f;
        var first = UnitRhymeSimilarity(left.exactUnits[0], left.familyUnits[0],
            right.exactUnits[0], right.familyUnits[0]);
        if (first < .40f) return first;
        matchingUnits = Mathf.Max(1, RhymeSyllableCount(left.exactUnits[0]));
        var total = first;
        var comparedUnits = 1;
        for (var index = 1; index < count; index++)
        {
            var similarity = UnitRhymeSimilarity(left.exactUnits[index],
                left.familyUnits[index], right.exactUnits[index],
                right.familyUnits[index]);
            if (similarity < .55f) break;
            matchingUnits += Mathf.Max(1,
                RhymeSyllableCount(left.exactUnits[index]));
            comparedUnits++;
            total += similarity;
        }
        var score = total / comparedUnits + Mathf.Min(.16f,
            (matchingUnits - 1) * .08f);
        if (penalizeRepeatedToken &&
            string.Equals(left.lastToken, right.lastToken,
                StringComparison.OrdinalIgnoreCase))
            score *= .30f;
        return Mathf.Clamp01(score);
    }

    private static int RhymeSyllableCount(string exact)
    {
        if (string.IsNullOrWhiteSpace(exact) || exact.StartsWith("SPELL:"))
            return 1;
        if (exact.IndexOf(' ') < 0) return 1;
        var count = 0;
        foreach (var phone in exact.Split(' '))
            if (EnglishVowelFamily(phone) != phone)
                count++;
        return Mathf.Max(1, count);
    }

    private static float UnitRhymeSimilarity(string leftExact,
        string leftFamily, string rightExact, string rightFamily)
    {
        if (leftExact == rightExact) return 1f;
        if (leftFamily.StartsWith("char:") || rightFamily.StartsWith("char:"))
            return 0f;
        if (CrossLanguageRhymeMatcher.KeysMatch(leftExact, rightExact))
            return .68f;
        if (EnglishBackVowelSlantRhymeMatch(leftExact, rightExact))
            return .58f;
        if (EnglishAssonanceRhymeMatch(leftExact, rightExact)) return .58f;
        if (MandarinSlantRhymeMatch(leftExact, rightExact)) return .58f;
        if (leftFamily == rightFamily) return .68f;
        var leftVowel = leftFamily.Split(':')[0];
        var rightVowel = rightFamily.Split(':')[0];
        return leftVowel == rightVowel ? .48f : 0f;
    }

    private static string ChineseRhymeFamily(string final)
    {
        if (final.StartsWith("char:")) return final;
        switch (final)
        {
            case "a": case "ia": case "ua": return "A";
            case "o": case "e": case "uo": return "O";
            case "ie": case "ve": return "IE";
            case "i": case "v": case "er": return "I";
            case "ir": return "IR";
            case "iz": return "IZ";
            case "u": return "U";
            case "ai": case "uai": return "AI";
            case "ei": case "uei": return "EI";
            case "ao": case "iao": return "AO";
            case "ou": case "iou": return "OU";
            case "an": case "ian": case "uan": case "van": return "AN";
            case "en": case "in": case "uen": case "vn": return "EN";
            case "ang": case "iang": case "uang": return "ANG";
            case "eng": case "ueng": return "ENG";
            case "ing": return "ING";
            case "ong": case "iong": return "ONG";
            default: return final.ToUpperInvariant();
        }
    }

    private static string EnglishRhymeFamily(string pronunciation)
    {
        var phones = pronunciation.Split(new[] { ' ' },
            StringSplitOptions.RemoveEmptyEntries);
        if (phones.Length == 0) return pronunciation;
        var vowel = EnglishVowelFamily(phones[0]);
        var last = phones[phones.Length - 1];
        var coda = EnglishVowelFamily(last) != last ? "_" :
            EnglishCodaFamily(last);
        return vowel + ":" + coda;
    }

    private static string EnglishVowelFamily(string phone)
    {
        switch (phone)
        {
            case "IY": case "IH": return "I";
            case "EH": case "AE": return "E";
            case "AH": case "AA": return "A";
            case "AO": case "OW": return "O";
            case "UH": case "UW": return "U";
            case "ER": return "ER";
            case "AY": return "AI";
            case "EY": return "EI";
            case "AW": return "AU";
            case "OY": return "OI";
            default: return phone;
        }
    }

    private static string EnglishCodaFamily(string phone)
    {
        switch (phone)
        {
            case "P": case "B": return "P";
            case "T": case "D": return "T";
            case "K": case "G": return "K";
            case "F": case "V": return "F";
            case "S": case "Z": return "S";
            case "SH": case "ZH": case "CH": case "JH": return "SH";
            default: return phone;
        }
    }

    private static string EnglishSpellingRhyme(string word)
    {
        if (string.IsNullOrWhiteSpace(word)) return "";
        var match = Regex.Match(word, @"[aeiouy][a-z]*$");
        return match.Success ? "SPELL:" + match.Value : "";
    }

    private void EnsureRhymeDataLoaded(bool mandarin)
    {
        if (mandarin && mandarinRhymeReadings == null)
        {
            mandarinRhymeReadings = new Dictionary<char, string>();
            var asset = Resources.Load<TextAsset>("RhymeData/MandarinRhymeMap");
            if (asset != null)
            {
                foreach (var line in asset.text.Split('\n'))
                {
                    if (line.Length < 3 || line[1] != '\t') continue;
                    mandarinRhymeReadings[line[0]] = line.Substring(2).Trim();
                }
            }
        }
        if (!mandarin && englishRhymeReadings == null)
        {
            englishRhymeReadings = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            var asset = Resources.Load<TextAsset>("RhymeData/EnglishRhymeMap");
            if (asset != null)
            {
                foreach (var line in asset.text.Split('\n'))
                {
                    var separator = line.IndexOf('\t');
                    if (separator <= 0) continue;
                    englishRhymeReadings[line.Substring(0, separator)] =
                        line.Substring(separator + 1).Trim();
                }
            }
        }
    }

    private static bool ContainsCjk(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (var character in value)
            if (character >= 0x3400 && character <= 0x9fff)
                return true;
        return false;
    }

    private static string EscapeRichText(string value)
    {
        return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private IEnumerator TranscribeVocalRoutine(int generation)
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        yield return StartCoroutine(TranscribeVocalRoutine(generation,
            takeKind));
    }

    private IEnumerator TranscribeVocalRoutine(int generation,
        VocalTakeKind takeKind)
    {
        isTranscribing = true;
        if (!quietModeTake && !vocalIsFallback &&
            !HasVerifiedVocalEvidence(false))
        {
            transcribedLyrics = "";
            transcriptionStatus = SettingsText(
                "没有检测到连续人声 · 已忽略敲击与环境噪声",
                "NO CONTINUOUS VOICE DETECTED · TAPS AND AMBIENT NOISE IGNORED");
            flowScoreFeedback = SettingsText(
                "本次只有短促噪声，不进行歌词识别和歌词加分",
                "ONLY SHORT NOISE DETECTED · NO LYRIC TRANSCRIPTION OR BONUS");
            isTranscribing = false;
            yield break;
        }
        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent ||
            takeKind == VocalTakeKind.Simulated || takeKind == VocalTakeKind.Quiet)
        {
            transcriptionStatus = takeKind == VocalTakeKind.Quiet
                ? SettingsText("安静模式 · 已使用歌词本内容",
                    "QUIET MODE · LYRIC GUIDE CONTENT USED")
                : takeKind == VocalTakeKind.Silent
                    ? SettingsText("本地识别：没有检测到足够清晰的人声",
                        "LOCAL TRANSCRIPTION: NO CLEAR VOICE DETECTED")
                    : SettingsText("本地识别：本次没有真实可转写的人声",
                        "LOCAL TRANSCRIPTION: NO REAL VOICE AVAILABLE");
            flowScoreFeedback = takeKind == VocalTakeKind.Quiet
                ? SettingsText("歌词主题与押韵按歌词本计算 · 人声表现不计分",
                    "LYRIC THEME AND RHYMES SCORED FROM THE LYRIC GUIDE · VOCAL PERFORMANCE NOT SCORED")
                : takeKind == VocalTakeKind.Silent
                    ? SettingsText("没有听到清晰人声，靠近麦克风重录会更容易得分",
                        "NO CLEAR VOICE HEARD · MOVE CLOSER TO THE MIC AND RETAKE")
                    : SettingsText("本次 Take 不计分，但仍然可以发行",
                        "THIS TAKE IS UNSCORED BUT CAN STILL BE RELEASED");
            isTranscribing = false;
            yield break;
        }

        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-transcription");
        Directory.CreateDirectory(workDirectory);
        var token = DateTime.UtcNow.Ticks.ToString();
        var wavPath = Path.Combine(workDirectory, $"take-{token}.wav");
        var outputPrefix = Path.Combine(workDirectory, $"take-{token}-transcript");
        float[] wavSamples;
        var wavChannels = vocalClip.channels;
        var wavSampleRate = vocalClip.frequency;
        try
        {
            wavSamples = WavAudioFile.CopySamples(vocalClip);
        }
        catch (Exception exception)
        {
            transcriptionStatus = SettingsText($"人声导出失败：{exception.Message}",
                $"VOCAL EXPORT FAILED: {exception.Message}");
            flowScoreFeedback = RecognitionFallbackFeedback("人声分析失败",
                "VOCAL ANALYSIS FAILED");
            isTranscribing = false;
            yield break;
        }

        // PCM conversion plus disk I/O are plain managed work and can run off
        // the render thread. Only AudioClip.GetData above touches Unity.
        Task wavWriteTask;
        try
        {
            wavWriteTask = Task.Run(() => WavAudioFile.WriteSamples(wavSamples,
                wavChannels, wavSampleRate, wavPath));
        }
        catch (Exception exception)
        {
            transcriptionStatus = SettingsText($"人声导出失败：{exception.Message}",
                $"VOCAL EXPORT FAILED: {exception.Message}");
            flowScoreFeedback = RecognitionFallbackFeedback("人声分析失败",
                "VOCAL ANALYSIS FAILED");
            isTranscribing = false;
            yield break;
        }
        while (!wavWriteTask.IsCompleted && generation == transcriptionGeneration)
            yield return null;
        if (generation != transcriptionGeneration)
        {
            isTranscribing = false;
            yield break;
        }
        if (wavWriteTask.IsFaulted)
        {
            var message = wavWriteTask.Exception?.GetBaseException().Message ??
                          "unknown write error";
            transcriptionStatus = SettingsText($"人声导出失败：{message}",
                $"VOCAL EXPORT FAILED: {message}");
            flowScoreFeedback = RecognitionFallbackFeedback("人声分析失败",
                "VOCAL ANALYSIS FAILED");
            isTranscribing = false;
            yield break;
        }

        var highAccuracySucceeded = false;
        var highAccuracyTranscript = "";
        // STOP can arrive while the last live window is still finishing. Give
        // it a short drain period so the full take keeps using the warmed
        // high-accuracy recognizer instead of racing into Whisper.
        StartQwenLiveServer();
        var qwenDrainDeadline = Time.realtimeSinceStartup + 8f;
        while ((qwenLiveServerProcess != null || qwenLiveServerStarting) &&
               !QwenLiveServerCanAcceptFinalRequest() &&
               Time.realtimeSinceStartup < qwenDrainDeadline &&
               generation == transcriptionGeneration)
            yield return null;

        if (QwenLiveServerCanAcceptFinalRequest())
        {
            yield return StartCoroutine(TranscribeWithPersistentQwenRoutine(
                wavPath,
                generation,
                false,
                (succeeded, transcript) =>
                {
                    highAccuracySucceeded = succeeded;
                    highAccuracyTranscript = transcript;
                }));
        }
        if (generation != transcriptionGeneration)
        {
            isTranscribing = false;
            yield break;
        }
        if (highAccuracySucceeded &&
            IsUsefulTranscriptForCurrentTake(highAccuracyTranscript, false))
            transcribedLyrics = SelectHighAccuracyTakeTranscript(
                highAccuracyTranscript, liveTranscript);

        var whisperExecutable = ResolveWhisperCliPath();
        var whisperModel = ResolveFinalWhisperModel();
        var canUseCompatibilityRecognition =
            !string.IsNullOrWhiteSpace(whisperExecutable) && File.Exists(whisperModel);
        if (string.IsNullOrWhiteSpace(transcribedLyrics) &&
            !canUseCompatibilityRecognition &&
            generation == transcriptionGeneration)
        {
            // Machines without whisper still get the older one-shot Qwen
            // fallback. Do not cold-start it before a ready lightweight model.
            yield return StartCoroutine(TranscribeWithQwenRoutine(
                wavPath, outputPrefix + "-qwen.json", generation,
                (succeeded, transcript) =>
                {
                    highAccuracySucceeded = succeeded;
                    highAccuracyTranscript = transcript;
                }));
            if (highAccuracySucceeded &&
                IsUsefulTranscriptForCurrentTake(highAccuracyTranscript, false))
                transcribedLyrics = SelectHighAccuracyTakeTranscript(
                    highAccuracyTranscript, liveTranscript);
        }
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && !canUseCompatibilityRecognition)
        {
            if (!string.IsNullOrWhiteSpace(liveTranscript))
                transcribedLyrics = liveTranscript;
            transcriptionStatus = string.IsNullOrWhiteSpace(transcribedLyrics)
                ? SettingsText("本地识别未能启动 · 本次不扣分",
                    "LOCAL TRANSCRIPTION COULD NOT START · NO PENALTY")
                : SettingsText(
                    $"本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传",
                    $"LOCAL TRANSCRIPT COMPLETE · {transcribedLyrics.Length} CHARACTERS · AUDIO NOT UPLOADED");
            if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            {
                UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
                UpdateFlowScore(transcribedLyrics, true);
                EvaluateRecordedTaskRelevance(transcribedLyrics);
            }
            else
                flowScoreFeedback = RecognitionFallbackFeedback(
                    "未找到可用的本地识别组件",
                    "NO LOCAL TRANSCRIPTION COMPONENT AVAILABLE");
            SyncTranscriptToCapturedVocalFile();
            isTranscribing = false;
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            transcriptionStatus = SettingsText(
                $"高精度本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传",
                $"HIGH-ACCURACY LOCAL TRANSCRIPT COMPLETE · {transcribedLyrics.Length} CHARACTERS · AUDIO NOT UPLOADED");
            UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
            UpdateFlowScore(transcribedLyrics, true);
            EvaluateRecordedTaskRelevance(transcribedLyrics);
            SyncTranscriptToCapturedVocalFile();
            isTranscribing = false;
            yield break;
        }

        var usingTurbo = whisperModel.IndexOf("large-v3-turbo", StringComparison.OrdinalIgnoreCase) >= 0;
        transcriptionStatus = usingTurbo
            ? SettingsText("正在使用兼容模式分析完整 Take……",
                "ANALYZING FULL TAKE IN COMPATIBILITY MODE...")
            : SettingsText("正在使用轻量兼容模式分析完整 Take……",
                "ANALYZING FULL TAKE IN LIGHT COMPATIBILITY MODE...");
        System.Diagnostics.Process process = null;
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = whisperExecutable,
                Arguments = $"-ng -m {QuoteProcessArgument(whisperModel)} -f {QuoteProcessArgument(wavPath)} " +
                            $"-l {WhisperLanguageCode()} -t {OfflineRecognitionThreadCount()} " +
                            $"-bo 2 -bs 2 -sns -nth 0.45 " +
                            BuildWhisperPromptArgument(true) +
                            $"-otxt -of {QuoteProcessArgument(outputPrefix)} -np -nt",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            process = aiRuntimeProcesses.Start(startInfo, "Whisper");
            finalWhisperProcess = process;
        }
        catch (Exception exception)
        {
            transcriptionStatus = SettingsText($"本地识别启动失败：{exception.Message}",
                $"LOCAL TRANSCRIPTION START FAILED: {exception.Message}");
            flowScoreFeedback = RecognitionFallbackFeedback("识别没有启动",
                "TRANSCRIPTION DID NOT START");
            isTranscribing = false;
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 60f &&
               generation == transcriptionGeneration)
            yield return null;

        if (generation != transcriptionGeneration)
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            transcriptionStatus = SettingsText("本地识别超时，评论不会擅自引用歌词",
                "LOCAL TRANSCRIPTION TIMED OUT · COMMENTS WILL NOT INVENT LYRICS");
            flowScoreFeedback = RecognitionFallbackFeedback("识别超时",
                "TRANSCRIPTION TIMED OUT");
            isTranscribing = false;
            finalWhisperProcess = null;
            yield break;
        }

        var transcriptPath = outputPrefix + ".txt";
        if (process.ExitCode == 0 && File.Exists(transcriptPath))
        {
            var finalResult = CleanTranscript(File.ReadAllText(transcriptPath));
            if (IsUsefulTranscriptForCurrentTake(finalResult, false))
                transcribedLyrics = SelectMostCompleteTakeTranscript(
                    finalResult, liveTranscript);
        }
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && !string.IsNullOrWhiteSpace(liveTranscript))
            transcribedLyrics = liveTranscript;

        transcriptionStatus = string.IsNullOrWhiteSpace(transcribedLyrics)
            ? SettingsText("本地识别没有听清实际唱词，评论不会套用任务歌词",
                "LOCAL TRANSCRIPTION COULD NOT HEAR THE PERFORMANCE · COMMENTS WILL NOT USE THE JOB LYRICS")
            : SettingsText(
                $"本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传",
                $"LOCAL TRANSCRIPT COMPLETE · {transcribedLyrics.Length} CHARACTERS · AUDIO NOT UPLOADED");
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
            UpdateFlowScore(transcribedLyrics, true);
            EvaluateRecordedTaskRelevance(transcribedLyrics);
        }
        else
            flowScoreFeedback = RecognitionFallbackFeedback("没有听清实际唱词",
                "COULD NOT HEAR THE ACTUAL PERFORMANCE");
        SyncTranscriptToCapturedVocalFile();
        isTranscribing = false;
        aiRuntimeProcesses.Release(process);
        if (finalWhisperProcess == process) finalWhisperProcess = null;
    }

    private static int OfflineRecognitionThreadCount()
    {
        return Mathf.Clamp(SystemInfo.processorCount / 2, 2, 4);
    }

    private IEnumerator TranscribeWithQwenRoutine(
        string wavPath,
        string outputPath,
        int generation,
        Action<bool, string> completed)
    {
        if (aiRuntimeShuttingDown)
        {
            completed(false, "");
            yield break;
        }
        var pythonExecutable = ResolveQwenPythonExecutable();
        var scriptPath = ResolveQwenExperimentScript();
        if (string.IsNullOrWhiteSpace(pythonExecutable) || !File.Exists(scriptPath))
        {
            completed(false, "");
            yield break;
        }

        try
        {
            if (File.Exists(outputPath))
                File.Delete(outputPath);
        }
        catch { }

        transcriptionStatus = SettingsText("高精度本地识别正在分析完整 Take……",
            "HIGH-ACCURACY LOCAL TRANSCRIPTION IS ANALYZING THE FULL TAKE...");
        System.Diagnostics.Process process = null;
        try
        {
            var model = ResolveBundledQwenModel();
            var qwenPrompt = BuildQwenPrompt();
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = pythonExecutable,
                Arguments = $"-u {QuoteProcessArgument(scriptPath)} " +
                            $"{QuoteProcessArgument(wavPath)} --language {QwenLanguageName()} " +
                            (string.IsNullOrWhiteSpace(qwenPrompt)
                                ? ""
                                : $"--prompt {QuoteProcessArgument(qwenPrompt)} ") +
                            $"--output {QuoteProcessArgument(outputPath)} --max-new-tokens 1024" +
                            (string.IsNullOrWhiteSpace(model)
                                ? "" : $" --model {QuoteProcessArgument(model)}"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            ConfigureQwenProcessEnvironment(startInfo);
            process = aiRuntimeProcesses.Start(startInfo, "Qwen ASR");
            finalWhisperProcess = process;
        }
        catch
        {
            completed(false, "");
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 90f &&
               generation == transcriptionGeneration)
            yield return null;

        if (generation != transcriptionGeneration)
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            completed(false, "");
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            completed(false, "");
            yield break;
        }

        var transcript = "";
        if (process.ExitCode == 0 && File.Exists(outputPath))
        {
            try
            {
                var payload = JsonUtility.FromJson<LocalTranscriptPayload>(
                    File.ReadAllText(outputPath));
                transcript = NormalizeRecognizedTranscript(
                    payload?.text ?? "");
            }
            catch { }
        }
        aiRuntimeProcesses.Release(process);
        if (finalWhisperProcess == process) finalWhisperProcess = null;
        completed(IsUsefulTranscriptForCurrentTake(transcript, false),
            transcript);
    }

    private string RecognitionFallbackFeedback(string chineseReason,
        string englishReason)
    {
        return flowScore > 0
            ? SettingsText($"{chineseReason} · 已保留即时节奏分 {flowScore}",
                $"{englishReason} · LIVE RHYTHM SCORE {flowScore} KEPT")
            : SettingsText($"{chineseReason} · 本次不扣分，仍然可以发行",
                $"{englishReason} · NO PENALTY, RELEASE STILL AVAILABLE");
    }

    private void CancelFinalTranscription()
    {
        // Navigation, a new take, or shutdown may interrupt final ASR after
        // SAVE TAKE has already created the vocal document. Never leave that
        // document blank when live ASR produced usable words.
        PromoteLiveTranscriptFallback();
        if (!string.IsNullOrWhiteSpace(transcribingVocalMusicFileId) &&
            !string.IsNullOrWhiteSpace(transcribedLyrics))
            SyncTranscriptToCapturedVocalFile();
        transcriptionGeneration++;
        var process = finalWhisperProcess;
        finalWhisperProcess = null;
        TerminateProcessInBackground(process);
        isTranscribing = false;
        isPreparingRecordedTake = false;
    }

    private void PromoteLiveTranscriptFallback()
    {
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            return;
        if (string.IsNullOrWhiteSpace(liveTranscript) ||
            !IsUsefulTranscriptForCurrentTake(liveTranscript, false))
            return;
        transcribedLyrics = NormalizeRecognizedTranscript(liveTranscript);
    }

    private string SelectHighAccuracyTakeTranscript(
        string finalTranscript, string liveFallback)
    {
        finalTranscript = NormalizeRecognizedTranscript(finalTranscript);
        liveFallback = NormalizeRecognizedTranscript(liveFallback);
        if (string.IsNullOrWhiteSpace(finalTranscript)) return liveFallback;
        if (string.IsNullOrWhiteSpace(liveFallback)) return finalTranscript;

        // Prefer the full-take Qwen result. Retain live text only when the
        // supposedly final response is clearly a truncated suffix.
        return MeaningfulTranscriptLength(finalTranscript) * 2 <
               MeaningfulTranscriptLength(liveFallback)
            ? liveFallback
            : finalTranscript;
    }

    private string SelectMostCompleteTakeTranscript(
        string finalTranscript, string liveFallback)
    {
        finalTranscript = NormalizeRecognizedTranscript(finalTranscript);
        liveFallback = NormalizeRecognizedTranscript(liveFallback);
        if (string.IsNullOrWhiteSpace(finalTranscript)) return liveFallback;
        if (string.IsNullOrWhiteSpace(liveFallback)) return finalTranscript;

        // A recognizer can return a valid but truncated suffix. Treat the live
        // session as a completeness fallback and keep whichever hypothesis
        // contains more of the performance. Do not let a lower-quality
        // compatibility result replace a substantial live Qwen transcript
        // merely because it contains a few more characters.
        var finalLength = MeaningfulTranscriptLength(finalTranscript);
        var liveLength = MeaningfulTranscriptLength(liveFallback);
        if (liveLength >= 8 && liveLength * 2 >= finalLength)
            return liveFallback;
        return MergeLiveTranscript(liveFallback, finalTranscript);
    }

    private static int MeaningfulTranscriptLength(string transcript)
    {
        var length = 0;
        foreach (var character in transcript ?? "")
            if (char.IsLetterOrDigit(character)) length++;
        return length;
    }

    private void TerminateProcessInBackground(System.Diagnostics.Process process)
    {
        // Runtime cancellation stays off the rendered frame. Application
        // shutdown uses the registry's synchronous ShutdownAll path so Steam
        // cannot observe a helper after the game process exits.
        aiRuntimeProcesses.TerminateInBackground(process);
    }

    private static bool ProcessIsRunning(System.Diagnostics.Process process)
    {
        if (process == null)
            return false;
        try { return !process.HasExited; }
        catch { return false; }
    }

    private static List<string> SplitRecordTranscriptRows(string transcript)
    {
        var rows = new List<string>();
        if (string.IsNullOrWhiteSpace(transcript))
            return rows;

        var normalized = transcript.Replace("\r\n", "\n").Replace('\r', '\n');
        var builder = new StringBuilder();
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            if (character != '\n')
                builder.Append(character);

            var punctuationBoundary =
                "，。！？!?；;\n".IndexOf(character) >= 0;
            var longBoundary = builder.Length >= 28 &&
                               (char.IsWhiteSpace(character) ||
                                "、,.".IndexOf(character) >= 0 ||
                                character >= 0x4e00 && character <= 0x9fff);
            if (!punctuationBoundary && !longBoundary)
                continue;

            var completedRow = builder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(completedRow))
                rows.Add(completedRow);
            builder.Length = 0;
        }

        if (builder.Length > 0)
        {
            var finalRow = builder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(finalRow))
                rows.Add(finalRow);
        }
        return rows;
    }

    private static string QuoteProcessArgument(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private static string CleanTranscript(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var cleaned = raw.Replace("\r", " ").Replace("\n", " ").Trim();
        while (cleaned.Contains("  ")) cleaned = cleaned.Replace("  ", " ");
        return cleaned;
    }

    private string NormalizeRecognizedTranscript(string raw)
    {
        var cleaned = CleanTranscript(raw);
        var language = WhisperLanguageCode();
        if (language != "zh" &&
            (language != "auto" || CurrentUiLanguage() != GameUiLanguage.Chinese))
            return cleaned;
        if (string.IsNullOrEmpty(cleaned)) return cleaned;

        var characters = cleaned.ToCharArray();
        for (var index = 0; index < characters.Length; index++)
            if (TraditionalTranscriptCharacters.TryGetValue(
                    characters[index], out var simplified))
                characters[index] = simplified;
        return new string(characters);
    }

    // Conversational characters commonly emitted by local ASR. Keeping this
    // deterministic avoids a platform-specific OpenCC runtime dependency and
    // prevents different recognition windows from switching scripts.
    private static readonly Dictionary<char, char>
        TraditionalTranscriptCharacters = new Dictionary<char, char>
        {
            ['愛'] = '爱', ['礙'] = '碍', ['辦'] = '办', ['幫'] = '帮',
            ['寶'] = '宝', ['報'] = '报', ['備'] = '备', ['邊'] = '边',
            ['變'] = '变', ['別'] = '别', ['並'] = '并', ['補'] = '补',
            ['參'] = '参', ['倉'] = '仓', ['產'] = '产', ['長'] = '长',
            ['場'] = '场', ['車'] = '车', ['稱'] = '称', ['誠'] = '诚',
            ['處'] = '处', ['傳'] = '传', ['創'] = '创', ['錯'] = '错',
            ['達'] = '达', ['帶'] = '带', ['擔'] = '担', ['單'] = '单',
            ['當'] = '当', ['點'] = '点', ['電'] = '电', ['東'] = '东',
            ['動'] = '动', ['斷'] = '断', ['對'] = '对', ['發'] = '发',
            ['飛'] = '飞', ['風'] = '风', ['該'] = '该', ['趕'] = '赶',
            ['個'] = '个', ['給'] = '给', ['關'] = '关', ['觀'] = '观',
            ['國'] = '国', ['過'] = '过', ['還'] = '还', ['學'] = '学',
            ['號'] = '号', ['後'] = '后', ['話'] = '话', ['壞'] = '坏',
            ['機'] = '机', ['積'] = '积', ['極'] = '极', ['價'] = '价',
            ['間'] = '间', ['將'] = '将', ['覺'] = '觉', ['開'] = '开',
            ['顆'] = '颗', ['庫'] = '库', ['來'] = '来', ['裡'] = '里',
            ['離'] = '离', ['禮'] = '礼', ['連'] = '连', ['練'] = '练',
            ['兩'] = '两', ['領'] = '领', ['留'] = '留', ['亂'] = '乱',
            ['淚'] = '泪', ['馬'] = '马', ['買'] = '买', ['們'] = '们',
            ['夢'] = '梦', ['麽'] = '么', ['麼'] = '么', ['難'] = '难',
            ['腦'] = '脑', ['盤'] = '盘', ['賠'] = '赔', ['氣'] = '气',
            ['錢'] = '钱', ['強'] = '强', ['輕'] = '轻', ['讓'] = '让',
            ['認'] = '认', ['傷'] = '伤', ['聲'] = '声', ['實'] = '实',
            ['時'] = '时', ['識'] = '识', ['視'] = '视', ['術'] = '术',
            ['書'] = '书', ['說'] = '说', ['雖'] = '虽', ['隨'] = '随',
            ['歲'] = '岁', ['聽'] = '听', ['體'] = '体', ['條'] = '条',
            ['頭'] = '头', ['圖'] = '图', ['團'] = '团', ['為'] = '为',
            ['問'] = '问', ['無'] = '无', ['與'] = '与', ['語'] = '语',
            ['運'] = '运', ['張'] = '张', ['著'] = '着', ['這'] = '这',
            ['陣'] = '阵', ['隻'] = '只', ['種'] = '种', ['專'] = '专',
            ['裝'] = '装', ['準'] = '准', ['總'] = '总', ['會'] = '会',
            ['特'] = '特', ['應'] = '应', ['沒'] = '没', ['蘿'] = '萝'
        };

    private static bool IsUsefulTranscript(string transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript)) return false;
        var lower = transcript.ToLowerInvariant();
        if (lower.Contains("(cough") || lower.Contains("[cough") ||
            lower.Contains("(music") || lower.Contains("[music") ||
            lower.Contains("字幕") || lower.Contains("subtitles"))
            return false;

        var meaningful = 0;
        var cjk = 0;
        foreach (var character in transcript)
        {
            if (!char.IsLetterOrDigit(character)) continue;
            meaningful++;
            if (character >= 0x4e00 && character <= 0x9fff) cjk++;
        }
        if (cjk >= 1) return true;
        if (meaningful < 4) return false;

        // 过滤短音名序列，例如自动语言检测错误产生的 “E, E, D, D”。
        var tokens = transcript.Split(new[] { ' ', ',', '，', '.', '。', '、' },
            StringSplitOptions.RemoveEmptyEntries);
        var singleLetterTokens = 0;
        foreach (var token in tokens)
            if (token.Trim().Length == 1 && char.IsLetter(token.Trim()[0]))
                singleLetterTokens++;
        return singleLetterTokens < Mathf.Max(2, tokens.Length - 1);
    }

    private bool HasVerifiedVocalEvidence(bool liveRequest)
    {
        var duration = isRecording
            ? Mathf.Max(.1f, Time.time - recordStartedAt)
            : vocalClip != null ? Mathf.Max(.1f, vocalClip.length) : .1f;
        var minimumSeconds = liveRequest ? .55f : .45f;
        var minimumRatio = liveRequest ? .045f : .018f;
        return flowDetectedVoiceSeconds >= minimumSeconds &&
               flowDetectedVoiceSeconds / duration >= minimumRatio;
    }

    private bool IsUsefulTranscriptForCurrentTake(string transcript,
        bool liveRequest)
    {
        if (!HasVerifiedVocalEvidence(liveRequest) ||
            !IsUsefulTranscript(transcript))
            return false;
        if (transcriptionUsesLyricGuide)
            return true;

        // Freestyle has no reference text to constrain hallucinations. Demand
        // a short phrase instead of accepting the single CJK character that
        // the generic compatibility filter permits.
        var meaningful = 0;
        var cjk = 0;
        foreach (var character in transcript)
        {
            if (!char.IsLetterOrDigit(character)) continue;
            meaningful++;
            if (character >= 0x4e00 && character <= 0x9fff) cjk++;
        }
        return cjk >= 3 || cjk == 0 && meaningful >= 5;
    }

}
