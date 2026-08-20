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
        // Mastering and vocal transcription are independent jobs.  The local
        // recognizer may need to load a model or analyze a long take, but that
        // must not keep the mix room in its blocking "working" state.
        var working = isMixing;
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
                new Rect(801f, 781f, 263f, 136f), beatIce, true,
                new Rect(845f, 795f, 210f, 74f)))
            ToggleMixPreview();

        GUI.enabled = pageEnabled && !working;
        if (DrawMixPlateButton(submitRect,
                new Rect(1117f, 783f, 432f, 132f), beatRose, !working))
        {
            GenerateRelease();
            stage = Stage.Release;
            status = Loc("mix.status.released");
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
        // These coordinates follow the illuminated inner faces baked into
        // MixHardwarePlateV2. The four rack rows are not spaced uniformly,
        // so deriving them from a single pitch makes the lower rows drift.
        var sourceYs = new[] { 240f, 328f, 416f, 504f };
        for (var row = 0; row < thresholds.Length; row++)
        {
            var complete = mixProgress >= thresholds[row];
            for (var segment = 0; segment < 6; segment++)
            {
                // Align to the illuminated inner faces, not the black bezels.
                // Each physical slot is 16 x 13 px on a 26 px pitch.
                var lamp = MixPlateRect(1275f + segment * 26f,
                    sourceYs[row], 16f, 13f);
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
        // Pixel inspection of MixHardwarePlateV2 puts the illuminated inner
        // faces at (1343, 662), with a 19 px pitch and a 12 x 24 px face.
        // Drawing larger cells crossed the separators and leaked above the
        // recessed meter window.
        const int segments = 13;
        var active = Mathf.RoundToInt(Mathf.Clamp01(mixProgress) * segments);
        for (var index = 0; index < segments; index++)
        {
            var segment = MixPlateRect(1343f + index * 19f, 662f, 12f, 24f);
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
        // Mastering can finish before local ASR. The same feed then shows the
        // transcript as soon as it arrives, without blocking the mix controls.
        // Never fall back to the lyric guide here: this screen is evidence of
        // what the microphone actually heard.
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
        else if (isTranscribing)
        {
            GUI.color = new Color(.66f, .63f, .72f);
            GUI.Label(new Rect(rect.x + inset, rect.y + headerHeight + 38f,
                    rect.width - inset * 2f, rect.height * .42f),
                SettingsText(
                    "混音已完成\n\n歌词正在后台识别，不影响试听或继续提交",
                    "MIX COMPLETE\n\nTRANSCRIBING IN THE BACKGROUND · PREVIEW OR SUBMIT ANY TIME"),
                releaseCommentStyle);
        }
        else
        {
            GUI.color = new Color(.66f, .63f, .72f);
            GUI.Label(new Rect(rect.x + inset, rect.y + headerHeight + 38f,
                    rect.width - inset * 2f, rect.height * .42f),
                LocFormat("mix.transcript.empty", transcriptionStatus),
                releaseCommentStyle);
        }

        GUI.color = new Color(.48f, .52f, .61f);
        GUI.Label(new Rect(rect.x + inset, rect.yMax - rect.height * .10f,
                rect.width - inset * 2f, rect.height * .08f),
            !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? LocFormat("mix.transcript.saved", transcribedLyrics.Length,
                    TranscriptViewportRangeLabel())
                : isTranscribing
                    ? SettingsText(
                        "BACKGROUND TRANSCRIPT // 识别完成后自动更新 // 录音未上传",
                        "BACKGROUND TRANSCRIPT // UPDATES WHEN READY // AUDIO NOT UPLOADED")
                : $"TRANSCRIPT EMPTY // {transcriptionStatus}",
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private bool DrawMixPlateButton(Rect rect, Rect sourcePixels,
        Color accentColor, bool enabled,
        Rect faceSourceOverride = default(Rect))
    {
        var interactive = GUI.enabled && enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var faceSource = faceSourceOverride.width > 0f
            ? faceSourceOverride
            : new Rect(
                sourcePixels.x + sourcePixels.width * .08f,
                sourcePixels.y + sourcePixels.height * .12f,
                sourcePixels.width * .84f,
                sourcePixels.height * .72f);
        var face = MixPlateRect(faceSource.x, faceSource.y,
            faceSource.width, faceSource.height);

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
            var uv = new Rect(
                faceSource.x / mixHardwarePlateTexture.width,
                1f - (faceSource.y + faceSource.height) /
                mixHardwarePlateTexture.height,
                faceSource.width / mixHardwarePlateTexture.width,
                faceSource.height / mixHardwarePlateTexture.height);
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
            status = SettingsText("PREVIEW PAUSED // 混音师终于可以喘口气",
                "PREVIEW PAUSED // THE ENGINEER CAN FINALLY BREATHE");
            return;
        }
        beatSource.UnPause();
        vocalSource.UnPause();
        status = SettingsText("PREVIEW // 正在监听混音结果",
            "PREVIEW // LISTENING TO THE MIX");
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
        // StopRecording owns the single final-transcription request for a take.
        // Do not start it again here when an earlier attempt produced no text.
        status = SettingsText("本地处理：对齐句子、压缩、EQ、制造一点奇迹",
            "LOCAL PROCESSING: ALIGNMENT, COMPRESSION, EQ, AND A SMALL MIRACLE");
        StartCoroutine(MixRoutine());
    }

    private IEnumerator MixRoutine()
    {
        // Progress is milestone-driven with no artificial presentation delay.
        // Only mix-related audio setup belongs here; ASR has its own background
        // lifecycle and must never extend this routine.
        mixProgress = .08f;
        beatSource.Stop();
        vocalSource.Stop();
        yield return null;

        mixProgress = .22f;
        beatSource.volume = 0.42f;
        var requiresAutoToneRender = autoToneUnlocked && autoToneEnabled &&
                                     vocalClip != null && autoToneClip == null;
        if (requiresAutoToneRender)
            status = Loc("mix.progress.autotune");
        vocalSource.clip = ActiveVocalClip();
        mixProgress = requiresAutoToneRender ? .68f : .58f;
        vocalSource.volume = 0.92f;
        vocalSource.pitch = 1f;
        beatSource.time = 0f;
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .12d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));

        // Audio setup is complete. Transcription continues in the background
        // and updates the transcript panel whenever its result arrives.
        mixProgress = .92f;
        yield return null;
        if (!isMixing) yield break;
        mixProgress = 1f;
        mixElapsedSeconds = Mathf.Max(0f,
            Time.realtimeSinceStartup - mixStartedAt);
        isMixing = false;
        status = SettingsText($"后期完成 · 实际处理 {mixElapsedSeconds:0.00} 秒",
            $"MIX COMPLETE · PROCESSED IN {mixElapsedSeconds:0.00} SECONDS");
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
        status = SettingsText(
            $"对齐试听 · 人声偏移 {vocalTimingOffset * 1000f:+0;-0;0}ms",
            $"SYNC PREVIEW · VOCAL OFFSET {vocalTimingOffset * 1000f:+0;-0;0}ms");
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
        status = SettingsText($"正在单独试听人声 Take · {vocalClip.length:0.0} 秒",
            $"PREVIEWING VOCAL TAKE · {vocalClip.length:0.0} SECONDS");
    }

    private void StopTakePreview()
    {
        beatSource.Stop();
        vocalSource.Stop();
        status = SettingsText("试听已停止 · 可以重录或使用这个 Take",
            "PREVIEW STOPPED · RETAKE OR USE THIS TAKE");
    }



































    private string MixStatus()
    {
        if (mixProgress < .22f) return Loc("mix.progress.buffer");
        if (mixProgress < .58f) return Loc("mix.progress.sync");
        if (mixProgress < .78f) return autoToneEnabled && autoToneUnlocked
            ? Loc("mix.progress.autotune")
            : Loc("mix.progress.raw");
        if (mixProgress < 1f) return Loc("mix.progress.final");
        return autoToneEnabled && autoToneUnlocked
            ? LocFormat("mix.progress.done_tuned", mixElapsedSeconds)
            : LocFormat("mix.progress.done_raw", mixElapsedSeconds);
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
