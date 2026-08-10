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
    private void DrawMix()
    {
        var pageEnabled = GUI.enabled;
        var working = isMixing || isTranscribing;
        var plate = MixPlateLocalRect();
        if (mixHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, mixHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // The generated plate owns the metal, labels and physical depth.
        // Code only updates the CRT feed and the lights that can actually change.
        var engineerScreen = MixPlateRect(93f, 214f, 908f, 496f);
        if (working)
            DrawMixEngineerAnimation(engineerScreen, true);
        else
            DrawMixTranscriptResult(engineerScreen);
        DrawMixHeaderDisplays(working);
        DrawMixChainLights();
        DrawMixProgressMeter();

        var backRect = MixPlateRect(535f, 785f, 238f, 125f);
        var previewRect = MixPlateRect(801f, 781f, 263f, 136f);
        var submitRect = MixPlateRect(1117f, 783f, 432f, 132f);

        GUI.enabled = pageEnabled;
        if (DrawMixPlateButton(backRect,
                new Rect(535f, 785f, 238f, 125f), beatLavender, true))
            NavigateBack();

        if (DrawMixPlateButton(previewRect,
                new Rect(801f, 781f, 263f, 136f), beatIce, true))
            ToggleMixPreview();

        GUI.enabled = pageEnabled && !working;
        if (DrawMixPlateButton(submitRect,
                new Rect(1117f, 783f, 432f, 132f), beatRose, !working))
        {
            GenerateRelease();
            stage = Stage.Release;
            status = "虚拟发行完成：没有任何录音离开你的电脑";
            BeginReleaseComments();
        }
        if (tutorialRunActive)
            tutorialMixSubmitRect = TutorialContentRect(submitRect);
        GUI.enabled = pageEnabled;
    }

    private static Rect MixPlateLocalRect()
    {
        return new Rect(0f, 44f, 1180f, 664f);
    }

    private static Rect MixPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = MixPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private void DrawMixHeaderDisplays(bool working)
    {
        DrawMixDigitalOverlay(MixPlateRect(465f, 47f, 132f, 62f),
            $"{beatBpms[beatIndex]} BPM");
        DrawMixDigitalOverlay(MixPlateRect(617f, 47f, 157f, 62f),
            working ? "MIXING" : "MASTER 01");

        var waveRect = MixPlateRect(794f, 48f, 347f, 60f);
        GUI.color = new Color(.006f, .016f, .026f, .96f);
        GUI.DrawTexture(waveRect, whiteTexture);
        DrawBeatWaveform(new Rect(waveRect.x + 8f, waveRect.y + 9f,
            waveRect.width * .66f, waveRect.height - 18f));
        GUI.color = beatIce;
        var elapsed = working
            ? Mathf.Max(0f, Time.realtimeSinceStartup - mixStartedAt)
            : mixElapsedSeconds;
        GUI.Label(new Rect(waveRect.x + waveRect.width * .70f, waveRect.y + 4f,
                waveRect.width * .28f, waveRect.height - 8f),
            $"00:{elapsed:00.00}", phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawMixDigitalOverlay(Rect rect, string value)
    {
        GUI.color = new Color(.006f, .016f, .026f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(rect, value, phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawMixChainLights()
    {
        var thresholds = new[] { .25f, .52f, .78f, 1f };
        var sourceYs = new[] { 241f, 326f, 412f, 499f };
        for (var row = 0; row < thresholds.Length; row++)
        {
            var complete = mixProgress >= thresholds[row] &&
                           (row < 3 || !isTranscribing);
            for (var segment = 0; segment < 6; segment++)
            {
                // Align to the illuminated inner faces, not the black bezels.
                // The six physical slots use a 26.5 px pitch on the source art.
                var lamp = MixPlateRect(1278f + segment * 26.5f,
                    sourceYs[row], 19f, 14f);
                GUI.color = complete && segment < 4
                    ? beatIce
                    : new Color(.055f, .065f, .105f, .96f);
                GUI.DrawTexture(lamp, whiteTexture);
            }
            var stateLamp = MixPlateRect(1550f, sourceYs[row], 15f, 13f);
            GUI.color = complete ? beatRose : new Color(.15f, .08f, .13f, .92f);
            GUI.DrawTexture(stateLamp, whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMixProgressMeter()
    {
        // Match the 13 physical cells baked into the progress-meter frame.
        // Their inner faces begin at source (1346, 655); the old overlay began
        // 14 px too far left and 10 px too low, so it spilled across the bezel.
        const int segments = 13;
        var active = Mathf.RoundToInt(Mathf.Clamp01(mixProgress) * segments);
        for (var index = 0; index < segments; index++)
        {
            var segment = MixPlateRect(1346f + index * 19f, 655f, 14f, 27f);
            GUI.color = index < active
                ? (index >= segments - 2 ? beatRose : beatIce)
                : new Color(.055f, .065f, .105f, .96f);
            GUI.DrawTexture(segment, whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMixEngineerAnimation(Rect rect, bool working)
    {
        if (mixEngineerFramesTexture == null)
        {
            GUI.color = new Color(.008f, .018f, .032f, .94f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = beatLavender;
            GUI.Label(rect, working ? "ENGINEER AT WORK" : "MASTER READY",
                beatButtonLabelStyle);
            GUI.color = Color.white;
            return;
        }

        var frame = working
            ? Mathf.FloorToInt(Time.unscaledTime * 5f) % 8
            : 0;
        const int columns = 4;
        const int rows = 2;
        var frameWidth = mixEngineerFramesTexture.width / (float)columns;
        var frameHeight = mixEngineerFramesTexture.height / (float)rows;
        const float inset = 3f;
        var column = frame % columns;
        var row = frame / columns;
        var sourceX = column * frameWidth + inset;
        var sourceY = row * frameHeight + inset;
        var sourceWidth = frameWidth - inset * 2f;
        var sourceHeight = frameHeight - inset * 2f;
        var uv = new Rect(
            sourceX / mixEngineerFramesTexture.width,
            1f - (sourceY + sourceHeight) / mixEngineerFramesTexture.height,
            sourceWidth / mixEngineerFramesTexture.width,
            sourceHeight / mixEngineerFramesTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, mixEngineerFramesTexture, uv, true);

        GUI.color = new Color(0f, 0f, 0f, .10f);
        for (var y = rect.y + 2f; y < rect.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 2f, y, rect.width - 4f, 1f),
                whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawMixTranscriptResult(Rect rect)
    {
        // Once both mastering and local ASR are complete, the engineer feed is
        // replaced entirely by the words that were actually recognized from
        // this take. Never fall back to the lyric guide here: the screen is
        // evidence of what the microphone heard.
        GUI.color = new Color(.003f, .010f, .019f, .985f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .045f);
        GUI.DrawTextureWithTexCoords(rect, noiseTexture,
            new Rect(Time.unscaledTime * .12f, 0f, 10f, 6f));
        for (var y = rect.y + 3f; y < rect.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 2f, y,
                rect.width - 4f, 1f), whiteTexture);

        var inset = Mathf.Max(16f, rect.width * .035f);
        var headerHeight = Mathf.Max(34f, rect.height * .11f);
        GUI.color = beatIce;
        GUI.Label(new Rect(rect.x + inset, rect.y + 8f,
                rect.width * .58f, headerHeight),
            "AI VOCAL TRANSCRIPT // LOCAL", releaseHeaderStyle);
        GUI.color = new Color(.54f, .57f, .67f);
        GUI.Label(new Rect(rect.x + rect.width * .62f, rect.y + 8f,
                rect.width * .34f - inset, headerHeight),
            $"{WhisperLanguageCode().ToUpperInvariant()} / OFFLINE",
            releaseSmallStyle);

        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .32f);
        GUI.DrawTexture(new Rect(rect.x + inset,
            rect.y + headerHeight + 5f,
            rect.width - inset * 2f, 1f), whiteTexture);

        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            var rows = SplitRecordTranscriptRows(transcribedLyrics);
            transcriptViewportTotalRows = rows.Count;
            var maximumStart = Mathf.Max(0, rows.Count - 4);
            if (transcriptViewportFollowsLatest)
                transcriptViewportStart = maximumStart;
            transcriptViewportStart = Mathf.Clamp(
                transcriptViewportStart, 0, maximumStart);
            HandleTranscriptViewportScroll(rect);
            var rowsTop = rect.y + headerHeight + 18f;
            var footerHeight = Mathf.Max(28f, rect.height * .10f);
            var rowHeight = (rect.yMax - footerHeight - rowsTop - 8f) / 4f;
            for (var index = 0; index < 4; index++)
            {
                var sourceIndex = transcriptViewportStart + index;
                var row = sourceIndex < rows.Count ? rows[sourceIndex] : "";
                var rowRect = new Rect(rect.x + inset, rowsTop + index * rowHeight,
                    rect.width - inset * 2f, rowHeight);
                GUI.color = new Color(.40f, .45f, .54f);
                GUI.Label(new Rect(rowRect.x, rowRect.y, 38f, rowRect.height),
                    $"{sourceIndex + 1:00}", lyricLineNumberStyle);
                GUI.color = Color.white;
                GUI.Label(new Rect(rowRect.x + 42f, rowRect.y,
                        rowRect.width - 42f, rowRect.height),
                    string.IsNullOrWhiteSpace(row)
                        ? "<color=#343B48>· · ·</color>"
                        : BuildLiveTranscriptMarkup(row),
                    liveTranscriptStyle);
                if (index < 3)
                {
                    GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .065f);
                    GUI.DrawTexture(new Rect(rowRect.x, rowRect.yMax - 1f,
                        rowRect.width, 1f), whiteTexture);
                }
            }
        }
        else
        {
            GUI.color = new Color(.66f, .63f, .72f);
            GUI.Label(new Rect(rect.x + inset, rect.y + headerHeight + 38f,
                    rect.width - inset * 2f, rect.height * .42f),
                "没有识别出清晰唱词\n\n" + transcriptionStatus,
                releaseCommentStyle);
        }

        GUI.color = new Color(.48f, .52f, .61f);
        GUI.Label(new Rect(rect.x + inset, rect.yMax - rect.height * .10f,
                rect.width - inset * 2f, rect.height * .08f),
            !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? $"TRANSCRIPT SAVED // {transcribedLyrics.Length} 字 // " +
                  $"{TranscriptViewportRangeLabel()} // 录音未上传"
                : $"TRANSCRIPT EMPTY // {transcriptionStatus}",
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private bool DrawMixPlateButton(Rect rect, Rect sourcePixels,
        Color accentColor, bool enabled)
    {
        var interactive = GUI.enabled && enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var face = new Rect(rect.x + rect.width * .08f,
            rect.y + rect.height * .12f, rect.width * .84f, rect.height * .72f);

        if (!enabled)
        {
            GUI.color = new Color(.01f, .01f, .02f, .42f);
            GUI.DrawTexture(face, whiteTexture);
        }
        else if (hovered)
        {
            GUI.color = new Color(accentColor.r, accentColor.g,
                accentColor.b, pressed ? .20f : .10f);
            GUI.DrawTexture(face, whiteTexture);
        }

        if (pressed && mixHardwarePlateTexture != null)
        {
            GUI.color = new Color(.005f, .005f, .012f, .72f);
            GUI.DrawTexture(face, whiteTexture);
            var innerSource = new Rect(
                sourcePixels.x + sourcePixels.width * .08f,
                sourcePixels.y + sourcePixels.height * .12f,
                sourcePixels.width * .84f,
                sourcePixels.height * .72f);
            var uv = new Rect(
                innerSource.x / mixHardwarePlateTexture.width,
                1f - (innerSource.y + innerSource.height) /
                mixHardwarePlateTexture.height,
                innerSource.width / mixHardwarePlateTexture.width,
                innerSource.height / mixHardwarePlateTexture.height);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(face.x, face.y + 2f,
                face.width, face.height), mixHardwarePlateTexture, uv, true);
        }

        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return interactive &&
               GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void ToggleMixPreview()
    {
        if (beatSource == null || vocalSource == null) return;
        if (beatSource.isPlaying || vocalSource.isPlaying)
        {
            beatSource.Pause();
            vocalSource.Pause();
            status = "PREVIEW PAUSED // 混音师终于可以喘口气";
            return;
        }
        beatSource.UnPause();
        vocalSource.UnPause();
        status = "PREVIEW // 正在监听混音结果";
    }
























    private void StartMix()
    {
        if (isRecording) StopRecording();
        StopMicrophoneInput();
        stage = Stage.Mix;
        isMixing = true;
        mixProgress = 0f;
        mixStartedAt = Time.realtimeSinceStartup;
        mixElapsedSeconds = 0f;
        if (!isTranscribing && string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            transcriptionStatus = "正在准备本地语音识别……";
            var currentTranscriptionGeneration = ++transcriptionGeneration;
            StartCoroutine(TranscribeVocalRoutine(currentTranscriptionGeneration));
        }
        status = "本地处理：对齐句子、压缩、EQ、制造一点奇迹";
        StartCoroutine(MixRoutine());
    }

    private IEnumerator MixRoutine()
    {
        // Progress is milestone-driven. There is deliberately no minimum
        // presentation delay: a take with no pending DSP or transcription can
        // finish almost immediately, while a real ASR/DSP job takes as long as
        // the machine actually needs.
        mixProgress = .08f;
        beatSource.Stop();
        vocalSource.Stop();
        yield return null;

        mixProgress = .22f;
        beatSource.volume = 0.42f;
        var requiresAutoToneRender = autoToneUnlocked && autoToneEnabled &&
                                     vocalClip != null && autoToneClip == null;
        if (requiresAutoToneRender)
            status = "正在生成 AUTO TUNE 人声……";
        vocalSource.clip = ActiveVocalClip();
        mixProgress = requiresAutoToneRender ? .68f : .58f;
        vocalSource.volume = 0.92f;
        vocalSource.pitch = 1f;
        beatSource.time = 0f;
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .12d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));

        mixProgress = isTranscribing ? .78f : .92f;
        while (isMixing && isTranscribing)
        {
            // ASR does not expose reliable fractional progress, so stay on its
            // real milestone instead of inventing a time-based percentage.
            mixElapsedSeconds = Mathf.Max(0f,
                Time.realtimeSinceStartup - mixStartedAt);
            yield return null;
        }
        if (!isMixing) yield break;
        mixProgress = 1f;
        mixElapsedSeconds = Mathf.Max(0f,
            Time.realtimeSinceStartup - mixStartedAt);
        isMixing = false;
        status = $"后期完成 · 实际处理 {mixElapsedSeconds:0.00} 秒";
    }

    private void PlayTakeTogether()
    {
        if (vocalClip == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.volume = .55f;
        vocalSource.volume = 1f;
        beatSource.time = 0f;
        vocalSource.clip = ActiveVocalClip();
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .1d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));
        status = $"对齐试听 · 人声偏移 {vocalTimingOffset * 1000f:+0;-0;0}ms";
    }

    private void PlayVocalSolo()
    {
        if (vocalClip == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        vocalSource.clip = ActiveVocalClip();
        vocalSource.volume = 1f;
        vocalSource.time = 0f;
        vocalSource.Play();
        status = $"正在单独试听人声 Take · {vocalClip.length:0.0} 秒";
    }

    private void StopTakePreview()
    {
        beatSource.Stop();
        vocalSource.Stop();
        status = "试听已停止 · 可以重录或使用这个 Take";
    }



































    private string MixStatus()
    {
        if (mixProgress < .22f) return "正在准备音频缓冲区……";
        if (mixProgress < .58f) return "正在建立 Beat 与人声同步预览……";
        if (mixProgress < .78f) return autoToneEnabled && autoToneUnlocked
            ? "正在生成 AUTO TUNE 人声……"
            : "正在载入原始人声……";
        if (isTranscribing) return string.IsNullOrWhiteSpace(transcriptionStatus)
            ? "正在进行本地歌词识别……"
            : transcriptionStatus;
        if (mixProgress < 1f) return "正在提交最后的处理结果……";
        return autoToneEnabled && autoToneUnlocked
            ? $"处理完成 ✓　AUTO TUNE ✓　{mixElapsedSeconds:0.00} SEC"
            : $"处理完成 ✓　原始人声保留 ✓　{mixElapsedSeconds:0.00} SEC";
    }






















    private void SyncKnownDraftToLanguage()
    {
        if (string.IsNullOrWhiteSpace(lyrics) || specialDissActive)
            return;
        for (var index = 0; index < suggestedVerses.Length; index++)
        {
            if (UsesEnglishContent() &&
                string.Equals(lyrics, suggestedVerses[index],
                    StringComparison.Ordinal))
            {
                lyrics = suggestedVersesEnglish[index];
                return;
            }
            if (!UsesEnglishContent() &&
                string.Equals(lyrics, suggestedVersesEnglish[index],
                    StringComparison.Ordinal))
            {
                lyrics = suggestedVerses[index];
                return;
            }
        }
    }







}
