using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    // ──────────────────────────────────────────────
    //  Release sequence helpers  (lines 1047 – 1136)
    // ──────────────────────────────────────────────

    private float ReleaseSequenceElapsed()
    {
        return ReleasePresentationPolicy.VisibleElapsed(
            ReleaseSequenceRawElapsed(), releaseScoreAcknowledged,
            releaseResultAcknowledged, ReleaseScoreHoldAt,
            ReleaseResultHoldAt);
    }

    private float ReleaseSequenceRawElapsed()
    {
        return Mathf.Max(0f, Time.unscaledTime - releaseSequenceStartedAt);
    }

    private bool ReleaseSequenceComplete()
    {
        if (releaseUploadPending)
            return false;
        if (ReleaseSequenceElapsed() < ReleaseSequenceDuration)
            return false;

        // Do not let the player leave the release thread at the exact moment
        // the audience starts arriving. The old timing opened both exit buttons
        // only .23 seconds after the first comment reveal, so a normal click
        // skipped the comment section entirely. Four visible posts are enough
        // to establish the reaction without making an offline/slow AI request
        // block progression.
        var requiredVisibleComments = Mathf.Min(4, liveComments.Count);
        return releaseVisibleCommentCount >= requiredVisibleComments;
    }

    private void BeginReleaseSequence()
    {
        // The chart reveal has its own tick, reveal, reward and comment cues.
        // Do not carry the mix-room preview into this presentation: the song
        // masks those cues and incorrectly turns the released track into BGM.
        // Archive audio has already been copied before this sequence begins.
        StopReleaseSongPlayback();
        PrepareReleaseSettlementAudio();
        releaseSequenceStartedAt = Time.unscaledTime;
        releaseSequenceCueMask = 0;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = releaseSequenceStartedAt + ReleaseCommentsBeginAt;
        releaseNextCountTickAt = releaseSequenceStartedAt + .92f;
        releaseCommentPopUntil = 0f;
        releaseScoreAcknowledged = false;
        releaseResultAcknowledged = false;
        // Free releases have no task-objective banner to provide an audible
        // handoff into settlement. Give that route its own upload lock cue so
        // the first frame never feels like a silent jump to a score screen.
        if (freeSessionMode)
            PlayReleaseSfx(releaseRevealClip, .92f, .88f);
    }

    private void PrepareReleaseSettlementAudio()
    {
        // Runtime-generated clips can be absent after an Editor reload. Reuse
        // the authored synthesis instead of leaving the restored intro silent.
        if (releaseTickClip == null) releaseTickClip = BuildReleaseSfxClip(0);
        if (releaseRevealClip == null) releaseRevealClip = BuildReleaseSfxClip(1);
        if (releaseRewardClip == null) releaseRewardClip = BuildReleaseSfxClip(2);
        if (releaseCommentClip == null) releaseCommentClip = BuildReleaseSfxClip(3);
        if (releaseChartTickClip == null) releaseChartTickClip = BuildReleaseChartSfxClip(0);
        if (releaseChartLockClip == null) releaseChartLockClip = BuildReleaseChartSfxClip(1);
        if (releaseGoalClearClip == null) releaseGoalClearClip = BuildReleaseChartSfxClip(2);
        if (releaseCommentPopClip == null) releaseCommentPopClip = BuildReleaseCommentPopClip();
        if (gameObject.activeInHierarchy)
        {
            if (releaseSfxSource == null) releaseSfxSource = gameObject.AddComponent<AudioSource>();
            if (releaseCommentSfxSource == null) releaseCommentSfxSource = gameObject.AddComponent<AudioSource>();
        }
        if (releaseSfxSource != null)
        {
            releaseSfxSource.Stop();
            releaseSfxSource.enabled = true;
            releaseSfxSource.mute = false;
            releaseSfxSource.playOnAwake = false;
            releaseSfxSource.loop = false;
            releaseSfxSource.spatialBlend = 0f;
            releaseSfxSource.ignoreListenerPause = true;
            releaseSfxSource.priority = 0;
            releaseSfxSource.pitch = 1f;
            releaseSfxSource.volume = .82f;
        }
        if (releaseCommentSfxSource == null) return;
        releaseCommentSfxSource.Stop();
        releaseCommentSfxSource.enabled = true;
        releaseCommentSfxSource.mute = false;
        releaseCommentSfxSource.playOnAwake = false;
        releaseCommentSfxSource.loop = false;
        releaseCommentSfxSource.spatialBlend = 0f;
        releaseCommentSfxSource.ignoreListenerPause = true;
        releaseCommentSfxSource.priority = 0;
        releaseCommentSfxSource.pitch = 1f;
        releaseCommentSfxSource.volume = .92f;
    }

    private void SkipReleaseSequence()
    {
        // Skip only finishes the score-and-reward reveal. Ranking remains a
        // separate player-confirmed screen instead of flashing past as part of
        // the same timeline.
        releaseSequenceStartedAt = Time.unscaledTime - ReleaseScoreHoldAt;
        releaseSequenceCueMask = (1 << 8) - 1;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = releaseSequenceStartedAt +
                                     ReleaseCommentsBeginAt;
        PlayReleaseSfx(releaseCommentClip, 1f, .72f);
    }

    private void AcknowledgeReleaseScore()
    {
        if (releaseScoreAcknowledged) return;
        releaseScoreAcknowledged = true;
        // Waiting on the score screen must not advance the hidden chart clock.
        releaseSequenceStartedAt = Time.unscaledTime - ReleaseScoreHoldAt;
        releaseNextCountTickAt = releaseSequenceStartedAt + 5.48f;
    }

    private void SkipReleaseRankReveal()
    {
        releaseSequenceStartedAt = Time.unscaledTime - ReleaseResultHoldAt;
        releaseSequenceCueMask = (1 << 12) - 1;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = releaseSequenceStartedAt +
                                     ReleaseCommentsBeginAt;
        PlayReleaseSfx(releaseCommentClip, 1f, .72f);
    }

    private void AcknowledgeReleaseResult()
    {
        if (releaseResultAcknowledged) return;
        releaseResultAcknowledged = true;
        // Resume the timeline exactly from the held chart frame. Waiting ten
        // minutes must not make the comment page instantly skip its entrance.
        releaseSequenceStartedAt = Time.unscaledTime - ReleaseResultHoldAt;
        releaseNextCommentRevealAt = releaseSequenceStartedAt +
                                     ReleaseCommentsBeginAt;
        PlayReleaseSfx(releaseRevealClip, 1.08f, .58f);
    }

    private void AdvanceReleasePresentation()
    {
        switch (ReleasePresentationPolicy.AdvanceAction(
                    ReleaseSequenceRawElapsed(), releaseScoreAcknowledged,
                    releaseResultAcknowledged, ReleaseScoreHoldAt,
                    ReleaseResultHoldAt))
        {
            case ReleasePresentationAdvanceAction.FinishScoreReveal:
                SkipReleaseSequence();
                break;
            case ReleasePresentationAdvanceAction.OpenChart:
                AcknowledgeReleaseScore();
                break;
            case ReleasePresentationAdvanceAction.FinishChartReveal:
                SkipReleaseRankReveal();
                break;
            case ReleasePresentationAdvanceAction.OpenComments:
                AcknowledgeReleaseResult();
                break;
        }
    }

    private void UpdateReleaseSequence()
    {
        // Skipping early in a session may legitimately move the clock below
        // zero. Only the explicit unopened-terminal sentinel is inactive.
        if (stage != Stage.Release || releaseUploadPending || releaseSequenceStartedAt == -100f)
            return;

        UpdateReleaseDesktopIntro();
        var elapsed = ReleaseSequenceElapsed();
        PlayReleaseCue(0, .30f, elapsed, releaseChartLockClip, .82f, .92f);
        PlayReleaseCue(1, .92f, elapsed, releaseRevealClip, .94f, .78f);
        PlayReleaseCue(2, 1.84f, elapsed, releaseChartLockClip, .90f, .84f);
        PlayReleaseCue(3, 2.02f, elapsed, releaseChartTickClip, .96f, .76f);
        PlayReleaseCue(4, 2.94f, elapsed, releaseChartLockClip, .98f, .90f);
        PlayReleaseCue(5, 3.12f, elapsed, releaseRevealClip, 1.08f, .82f);
        PlayReleaseCue(6, 4.04f, elapsed, releaseChartLockClip, 1.06f, .98f);
        PlayReleaseCue(7, 4.30f, elapsed, releaseRewardClip, 1f, 1f);
        PlayReleaseCue(8, 5.42f, elapsed, releaseRevealClip, 1.16f, .86f);
        PlayReleaseCue(9, 5.50f, elapsed, releaseChartTickClip, .90f, .90f);
        PlayReleaseCue(10, 6.31f, elapsed, releaseChartLockClip, 1f, 1f);
        // Label milestones are not presented as player-facing goals on the
        // release result anymore. Do not play a goal-clear sting for a hidden
        // system; free sessions keep the brighter handoff cue of their own.
        var hasFullSettlementCue = freeSessionMode;
        PlayReleaseCue(11, 6.48f, elapsed,
            hasFullSettlementCue ? releaseGoalClearClip : releaseTickClip,
            hasFullSettlementCue ? 1f : .72f,
            hasFullSettlementCue ? 1f : .58f);

        var counting = elapsed >= .92f && elapsed <= 1.82f ||
                       elapsed >= 2.02f && elapsed <= 2.92f ||
                       elapsed >= 3.12f && elapsed <= 4.02f ||
                       elapsed >= 5.48f && elapsed <= 6.30f;
        if (counting && Time.unscaledTime >= releaseNextCountTickAt)
        {
            var localProgress = elapsed < 2f
                ? Mathf.InverseLerp(.92f, 1.82f, elapsed)
                : elapsed < 3f
                        ? Mathf.InverseLerp(2.02f, 2.92f, elapsed)
                        : elapsed < 5f
                            ? Mathf.InverseLerp(3.12f, 4.02f, elapsed)
                        : Mathf.InverseLerp(5.48f, 6.30f, elapsed);
            var chartCounting = elapsed >= 5f;
            var vocalFeaturesCounting = elapsed < 2f;
            PlayReleaseSfx(releaseChartTickClip,
                (chartCounting ? .90f : vocalFeaturesCounting ? .76f : .84f) +
                localProgress * .48f,
                chartCounting ? .72f : vocalFeaturesCounting ? .62f : .68f);
            releaseNextCountTickAt = Time.unscaledTime +
                                     (chartCounting ? .078f :
                                         vocalFeaturesCounting ? .105f : .095f);
        }

        if (elapsed >= ReleaseCommentsBeginAt &&
            releaseVisibleCommentCount < liveComments.Count &&
            Time.unscaledTime >= releaseNextCommentRevealAt)
        {
            releaseVisibleCommentCount++;
            releaseDesktopCommentAutoScrollPending = true;
            releaseCommentPopUntil = Time.unscaledTime + .24f;
            releaseNextCommentRevealAt = Time.unscaledTime + .72f;
            PlayReleaseCommentPopSfx(releaseVisibleCommentCount);
        }
    }

    private void PlayReleaseCommentPopSfx(int commentIndex)
    {
        if (releaseCommentSfxSource == null || releaseCommentPopClip == null)
            return;
        releaseCommentSfxSource.enabled = true;
        releaseCommentSfxSource.spatialBlend = 0f;
        releaseCommentSfxSource.ignoreListenerPause = true;
        releaseCommentSfxSource.panStereo = commentIndex % 2 == 0 ? -.08f : .08f;
        releaseCommentSfxSource.pitch = .94f +
            Mathf.Repeat(commentIndex * .075f, .24f);
        releaseCommentSfxSource.PlayOneShot(releaseCommentPopClip, .92f);
    }

    private void PlayReleaseCue(int cue, float cueAt, float elapsed,
        AudioClip clip, float pitch, float volume)
    {
        var mask = 1 << cue;
        if (elapsed < cueAt || (releaseSequenceCueMask & mask) != 0)
            return;
        releaseSequenceCueMask |= mask;
        PlayReleaseSfx(clip, pitch, volume);
    }

    private void PlayReleaseSfx(AudioClip clip, float pitch, float volume)
    {
        if (releaseSfxSource == null || clip == null)
            return;
        releaseSfxSource.enabled = true;
        releaseSfxSource.spatialBlend = 0f;
        releaseSfxSource.ignoreListenerPause = true;
        releaseSfxSource.pitch = pitch;
        releaseSfxSource.PlayOneShot(clip, volume);
    }

    private static AudioClip BuildReleaseChartSfxClip(int kind)
    {
        const int sampleRate = 22050;
        var duration = kind == 0 ? .075f : kind == 1 ? .36f : .48f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        var filtered = 0f;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var progress = index / (float)sampleCount;
            float signal;
            float envelope;

            if (kind == 0)
            {
                // A compact relay click with enough mid-range body to remain
                // audible while the chart number advances rapidly.
                var noise = Mathf.Sin(index * 12.9898f) * 43758.5453f;
                noise = (noise - Mathf.Floor(noise)) * 2f - 1f;
                envelope = Mathf.Clamp01(time / .0025f) *
                           Mathf.Exp(-time * 42f);
                signal = noise * .34f +
                         Mathf.Sin(time * 820f * Mathf.PI * 2f) * .66f;
            }
            else if (kind == 1)
            {
                // The rank lands with a low mechanical thump followed by a
                // short two-note terminal confirmation.
                var thumpEnvelope = Mathf.Exp(-time * 13f);
                var thump = Mathf.Sin(time * Mathf.Lerp(118f, 64f, progress) *
                                      Mathf.PI * 2f) * thumpEnvelope;
                var firstLocal = time - .09f;
                var secondLocal = time - .20f;
                var first = firstLocal >= 0f
                    ? Mathf.Sin(firstLocal * 610f * Mathf.PI * 2f) *
                      Mathf.Exp(-firstLocal * 21f) : 0f;
                var second = secondLocal >= 0f
                    ? Mathf.Sin(secondLocal * 920f * Mathf.PI * 2f) *
                      Mathf.Exp(-secondLocal * 18f) : 0f;
                envelope = Mathf.Clamp01(time / .004f) *
                           Mathf.Pow(1f - progress, .35f);
                signal = thump * .66f + first * .34f + second * .46f;
            }
            else
            {
                // Three bright cash-register relays make cleared objectives
                // and their reward read as a separate settlement beat.
                var hit = Mathf.Min(2, Mathf.FloorToInt(time / .13f));
                var local = time - hit * .13f;
                var frequency = 980f + hit * 270f;
                envelope = local >= 0f
                    ? Mathf.Clamp01(local / .003f) * Mathf.Exp(-local * 18f)
                    : 0f;
                signal = Mathf.Sin(local * frequency * Mathf.PI * 2f) * .58f +
                         Mathf.Sin(local * frequency * 1.51f * Mathf.PI * 2f) * .30f +
                         Mathf.Sin(local * frequency * 2.04f * Mathf.PI * 2f) * .12f;
            }

            filtered += (signal - filtered) * (kind == 0 ? .46f : .28f);
            samples[index] = Mathf.Clamp(filtered * envelope * .48f, -.92f, .92f);
        }

        var clip = AudioClip.Create($"Release Chart SFX {kind}",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildReleaseCommentPopClip()
    {
        const int sampleRate = 22050;
        const float duration = .22f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        var filtered = 0f;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var pulse = time < .085f ? 0 : 1;
            var local = time - pulse * .085f;
            var frequency = pulse == 0 ? 690f : 980f;
            var envelope = Mathf.Clamp01(local / .0025f) *
                           Mathf.Exp(-local * (pulse == 0 ? 31f : 24f));
            var tone = Mathf.Sin(local * frequency * Mathf.PI * 2f) * .70f +
                       Mathf.Sin(local * frequency * 1.5f * Mathf.PI * 2f) * .24f;
            var seed = Mathf.Sin((index + 41) * 12.9898f) * 43758.5453f;
            var noise = (seed - Mathf.Floor(seed)) * 2f - 1f;
            var signal = tone + noise * Mathf.Exp(-local * 65f) * .16f;
            filtered += (signal - filtered) * .35f;
            samples[index] = Mathf.Clamp(filtered * envelope * .48f,
                -.86f, .86f);
        }

        var clip = AudioClip.Create("Release Comment Double Pop",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void StopReleaseSongPlayback()
    {
        if (beatSource != null)
        {
            beatSource.Stop();
            if (beatSource.clip != null) beatSource.time = 0f;
        }
        if (vocalSource != null)
        {
            vocalSource.Stop();
            if (vocalSource.clip != null) vocalSource.time = 0f;
        }
    }

    // ──────────────────────────────────────────────
    //  Gear summary  (line 6539)
    // ──────────────────────────────────────────────

    // ──────────────────────────────────────────────
    //  Release drawing  (lines 10572 – 11146)
    // ──────────────────────────────────────────────

    private void DrawRelease()
    {
        DrawReleaseDesktop();
    }

    private void DrawEmptyReleaseTerminal()
    {
        EnsureFirstChapterMusicLibrary();
        var selectedMix = SelectedReleaseMusicFile();
        var routeChosen = releaseRouteSelection >= 0;
        var terminal = ReleasePlateRect(255f, 205f, 1060f, 480f);
        GUI.color = new Color(.003f, .006f, .013f, .985f);
        GUI.DrawTexture(terminal, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .72f);
        DrawOutline(terminal, 2f);

        GUI.color = Color.white;
        var emptyTitleStyle = new GUIStyle(releaseHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(terminal.x + 24f, terminal.y + 8f,
                terminal.width - 48f, 28f),
            SettingsText("选择发行方式", "CHOOSE A RELEASE ROUTE"),
            emptyTitleStyle);

        const float sideInset = 24f;
        const float routeGap = 12f;
        var routeWidth = (terminal.width - sideInset * 2f - routeGap) * .5f;
        var taskRoute = new Rect(terminal.x + sideInset, terminal.y + 42f,
            routeWidth, 58f);
        var freeRoute = new Rect(taskRoute.xMax + routeGap, taskRoute.y,
            routeWidth, taskRoute.height);
        DrawReleaseRouteChoice(taskRoute, 0,
            SettingsText("发行任务曲", "RELEASE TASK SONG"),
            SettingsText($"计入当前任务 · {CurrentBriefTitle()}",
                $"COUNTS FOR CURRENT TASK · {CurrentBriefTitle()}"), beatRose);
        DrawReleaseRouteChoice(freeRoute, 1,
            SettingsText("自由发行", "FREE RELEASE"),
            SettingsText("作为独立作品发行 · 不推进当前任务",
                "INDEPENDENT RELEASE · DOES NOT ADVANCE THE TASK"), beatIce);

        var picker = new Rect(terminal.x + sideInset, terminal.y + 108f,
            terminal.width - sideInset * 2f, 132f);
        GUI.color = new Color(.002f, .008f, .014f, .98f);
        GUI.DrawTexture(picker, whiteTexture);
        GUI.color = routeChosen
            ? new Color(beatIce.r, beatIce.g, beatIce.b, .45f)
            : new Color(beatLavender.r, beatLavender.g, beatLavender.b, .28f);
        DrawOutline(picker, 2f);
        GUI.color = Color.white;

        var copyStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };

        if (!routeChosen)
        {
            var promptStyle = new GUIStyle(copyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15
            };
            GUI.Label(new Rect(picker.x + 20f, picker.y + 24f,
                    picker.width - 40f, picker.height - 48f),
                SettingsText("STEP 01\n先选择“发行任务曲”或“自由发行”",
                    "STEP 01\nCHOOSE TASK RELEASE OR FREE RELEASE FIRST"),
                promptStyle);
        }
        else
        {
            DrawReleaseMixPicker(picker);
        }

        var footerY = terminal.y + 250f;
        var upload = new Rect(terminal.xMax - sideInset - 260f,
            footerY, 260f, 58f);
        var selectionSummary = new Rect(terminal.x + sideInset,
            footerY, upload.x - terminal.x - sideInset - 16f, 58f);
        // Read again after the route/picker controls, including same-frame changes.
        selectedMix = SelectedReleaseMusicFile();
        var missingTaskBeat = !MeetsProducerFeatBeatRequirement(selectedMix);
        var taskReadiness = TaskReleaseReadinessFor(selectedMix);
        var missingTaskWork = taskReadiness != TaskReleaseReadiness.Ready;
        var alreadyReleased = ReleaseMasterAlreadyPublished(selectedMix);
        var canUpload = CanPublishReleaseMaster(selectedMix);
        copyStyle.wordWrap = true;
        GUI.Label(selectionSummary,
            alreadyReleased ? ReleaseAlreadyPublishedMessage()
                : selectedMix != null && missingTaskBeat
                ? ProducerFeatMissingBeatMessage()
                : selectedMix != null && missingTaskWork
                    ? TaskReleaseRequirementMessage(taskReadiness)
                : selectedMix != null
                ? SettingsText($"已选歌曲 · {selectedMix.displayName}",
                    $"SELECTED SONG · {selectedMix.displayName}")
                : routeChosen
                    ? SettingsText("请选择一首混音成品",
                        "SELECT A MIXED MASTER")
                    : SettingsText("尚未选择发行方式",
                        "NO RELEASE ROUTE SELECTED"),
            copyStyle);

        // Do not render a disabled instruction button. The actionable release
        // button appears only after the player chooses a readable master.
        if (!canUpload)
        {
            GUI.color = Color.white;
            return;
        }

        var hovered = upload.Contains(Event.current.mousePosition);
        GUI.color = hovered ? beatIce : beatRose;
        DrawOutline(upload, 3f);
        GUI.color = new Color(.018f, .012f, .032f, .98f);
        GUI.DrawTexture(new Rect(upload.x + 4f, upload.y + 4f,
            upload.width - 8f, upload.height - 8f), whiteTexture);

        DrawProductionFlowIcon(new Rect(upload.x + 24f,
            upload.center.y - 10f, 20f, 20f), 3,
            hovered ? beatIce : beatRose);
        var uploadStyle = new GUIStyle(releaseButtonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(upload.x + 50f, upload.y + 4f,
                upload.width - 60f, upload.height - 8f),
            releaseRouteSelection == 0
                ? SettingsText("确认发行任务曲", "RELEASE TASK SONG")
                : SettingsText("确认自由发行", "CONFIRM FREE RELEASE"),
            uploadStyle);
        GUI.color = Color.white;

        UseHandCursor(upload);
        var clicked = UiButton(upload, GUIContent.none, GUIStyle.none);
        if (!clicked)
            return;

        if (!GenerateRelease()) return;
        releaseUploadPending = false;
        BeginReleaseCommentsFromCaller();
        status = SettingsText("母带已上传 · 正在生成发行结算",
            "MASTER UPLOADED · BUILDING RELEASE RESULTS");
    }

    private void DrawReleaseRouteChoice(Rect rect, int route, string title,
        string description, Color accent)
    {
        var selected = releaseRouteSelection == route;
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = selected
            ? new Color(accent.r, accent.g, accent.b, .17f)
            : new Color(.014f, .012f, .027f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected || hovered ? accent :
            new Color(.34f, .30f, .43f);
        DrawOutline(rect, selected ? 3f : 2f);
        GUI.color = Color.white;

        var titleStyle = new GUIStyle(releaseButtonStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 14f, rect.y + 4f,
            rect.width - 28f, 24f), selected ? $"✓ {title}" : title, titleStyle);
        var descriptionStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 14f, rect.y + 29f,
            rect.width - 28f, rect.height - 33f), description, descriptionStyle);
        if (hovered) UseHandCursor(rect);
        if (!UiButton(rect, GUIContent.none, GUIStyle.none)) return;

        SelectReleaseRoute(route);
        status = route == 0
            ? SettingsText("已切换为任务发布", "TASK RELEASE SELECTED")
            : SettingsText("已切换为自由发布", "FREE RELEASE SELECTED");
    }

    private void SelectReleaseRoute(int route)
    {
        // The release mode changes eligibility, not the selected master.
        // Keep the song/cover visible even when it cannot satisfy a task.
        releaseRouteSelection = route;
        freeSessionMode = route == 1;
    }

    private void DrawReleaseMixPicker(Rect rect)
    {
        var mixes = firstChapterMusicLibrary.FindAll(file =>
            file != null && file.type == MusicFileType.FullMix);
        var pickerTitleStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 14f, rect.y + 5f,
                rect.width - 28f, 20f),
            SettingsText("STEP 02 // 选择要发行的混音成品",
                "STEP 02 // SELECT A MIXED MASTER"), pickerTitleStyle);
        if (mixes.Count == 0)
        {
            var emptyStyle = new GUIStyle(releaseSmallStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14
            };
            GUI.Label(new Rect(rect.x + 20f, rect.y + 47f,
                    rect.width - 40f, 82f),
                SettingsText("作品文档里还没有混音成品\n请先回混音页面完成并保存一首曲子",
                    "NO MIXED MASTERS IN PROJECT FILES\nFINISH AND SAVE A MIX FIRST"),
                emptyStyle);
            return;
        }

        var viewport = new Rect(rect.x + 10f, rect.y + 29f,
            rect.width - 20f, 94f);
        const float cardWidth = 208f;
        const float cardGap = 10f;
        var contentWidth = Mathf.Max(viewport.width - 18f,
            mixes.Count * (cardWidth + cardGap) + 4f);
        releaseMixPickerScroll = GUI.BeginScrollView(viewport,
            releaseMixPickerScroll, new Rect(0f, 0f, contentWidth, 78f));
        var cardTitleStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var cardMetaStyle = new GUIStyle(cardTitleStyle) { fontSize = 10 };
        for (var index = 0; index < mixes.Count; index++)
        {
            var file = mixes[mixes.Count - 1 - index];
            var card = new Rect(4f + index * (cardWidth + cardGap),
                2f, cardWidth, 72f);
            var selected = selectedReleaseMusicFileId == file.id;
            GUI.color = selected
                ? new Color(acid.r, acid.g, acid.b, .14f)
                : new Color(.017f, .014f, .031f, .98f);
            GUI.DrawTexture(card, whiteTexture);
            GUI.color = selected ? acid : beatLavender;
            DrawOutline(card, selected ? 3f : 2f);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 12f, card.y + 7f,
                card.width - 24f, 22f), file.displayName, cardTitleStyle);
            GUI.Label(new Rect(card.x + 12f, card.y + 35f,
                    card.width - 24f, 25f),
                MusicFileDescriptor(file), cardMetaStyle);
            if (card.Contains(Event.current.mousePosition)) UseHandCursor(card);
            if (!UiButton(card, GUIContent.none, GUIStyle.none)) continue;
            selectedReleaseMusicFileId = selected ? "" : file.id;
            if (!selected) EnsureMusicFileClip(file);
            status = selected
                ? SettingsText("已取消选择混音成品",
                    "MIXED MASTER DESELECTED")
                : SettingsText($"已选择发行曲 · {file.displayName}",
                    $"RELEASE MASTER SELECTED · {file.displayName}");
        }
        GUI.EndScrollView();
    }

    private void DrawReleaseCinematicScores(float elapsed)
    {
        var panel = new Rect(190f, 118f, 800f, 525f);
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f, panel.width - 52f, 38f),
            "RELEASE RESULT // FINAL MASTER", releaseHeaderStyle);

        if (elapsed >= .30f)
        {
            var pulse = 1f + Mathf.Clamp01(1.02f - elapsed) * .12f;
            var gradeRect = ScaleRectAroundCenter(
                new Rect(panel.x + 170f, panel.y + 62f, panel.width - 340f, 96f), pulse);
            GUI.color = ReleaseGrade() == "S" ? acid : beatIce;
            GUI.Label(new Rect(panel.x + 70f, panel.y + 72f, 170f, 56f),
                SettingsText("综合等级", "GRADE"), releaseHeaderStyle);
            GUI.Label(gradeRect, ReleaseGrade(), releaseBadgeStyle);
            GUI.color = Color.white;
        }

        var beatProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(2.02f, 2.92f, elapsed));
        var experimentalProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(2.62f, 3.52f, elapsed));
        var totalProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(3.12f, 4.02f, elapsed));
        if (elapsed >= .92f)
            DrawReleaseRecordingDna(panel, panel.y + 166f, elapsed);
        DrawCinematicScoreRow(panel, panel.y + 306f,
            SettingsText("BEAT 评分", "BEAT SCORE"), ReleaseBeatScore(),
            beatProgress, acid, elapsed >= 2.02f);
        DrawCinematicScoreRow(panel, panel.y + 356f,
            SettingsText("实验性", "EXPERIMENTAL"), ReleaseExperimentalScore(),
            experimentalProgress, beatLavender, elapsed >= 2.62f);
        DrawCinematicScoreRow(panel, panel.y + 406f,
            SettingsText("综合评分", "OVERALL SCORE"), ReleaseOverallScore,
            totalProgress, beatRose, elapsed >= 3.12f);

        if (elapsed >= 4.30f)
        {
            var rewardProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(4.30f, 5.38f, elapsed));
            // Keep the growth strip below the OVERALL score meter. Its old
            // 54 px face began at the exact y-coordinate of that meter and
            // painted over the score during the reveal.
            DrawReleaseGrowthRewards(new Rect(panel.x + 28f,
                panel.yMax - 56f, panel.width - 56f, 42f),
                rewardProgress);
        }

        if (releaseScoreAcknowledged && elapsed >= 5.42f)
            DrawReleaseChartRankReveal(panel, elapsed);
    }

    private void DrawReleaseRecordingDna(Rect panel, float y, float elapsed)
    {
        var names = Enumerable.Range(0, 8)
            .Select(ReleaseVocalMetricLabel).ToArray();
        var values = Enumerable.Range(0, 8).Select(ReleaseDisplayedVocalScore).ToArray();
        var title = new GUIStyle(releaseSmallStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(panel.x + 30f, y - 24f, panel.width - 60f, 22f),
            SettingsText("演唱特征", "VOCAL FEATURES"), title);
        GUI.color = Color.white;
        var gap = 8f;
        var width = (panel.width - 60f - gap * 3f) / 4f;
        for (var index = 0; index < values.Length; index++)
        {
            var reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                .92f + index * .105f,
                1.06f + index * .105f, elapsed));
            if (reveal <= 0f) continue;
            var column = index % 4;
            var row = index / 4;
            var rect = new Rect(panel.x + 30f + column * (width + gap),
                y + row * 58f + (1f - reveal) * 9f, width, 49f);
            GUI.color = new Color(.025f, .045f, .065f, .94f * reveal);
            GUI.DrawTexture(rect, whiteTexture);
            var metricColor = index == 6 ? beatRose : beatIce;
            GUI.color = new Color(metricColor.r, metricColor.g,
                metricColor.b, reveal);
            DrawOutline(rect, 1f);
            var metricStyle = new GUIStyle(releaseSmallStyle)
            {
                fontSize = 14,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(7, 0, 4, 0)
            };
            var gradeStyle = new GUIStyle(releaseHeaderStyle)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleRight,
                padding = new RectOffset(0, 8, 13, 0)
            };
            GUI.Label(rect, names[index], metricStyle);
            GUI.Label(rect, values[index] < 0 ? "--" : RecordingDnaGrade(values[index]),
                gradeStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawReleaseChartRankReveal(Rect panel, float elapsed)
    {
        var reveal = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(5.42f, 5.70f, elapsed));
        GUI.color = new Color(.004f, .009f, .017f, .98f * reveal);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f * reveal);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 20f,
            panel.width - 68f, 38f), "UNDERGROUND TOP 50 // CHART UPDATE",
            releaseHeaderStyle);

        var progress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(5.48f, 6.30f, elapsed));
        var beforeText = releaseChartRankBefore > 0
            ? $"#{releaseChartRankBefore:00}"
            : SettingsText("未上榜", "UNRANKED");
        string afterText;
        if (releaseChartRankAfter <= 0)
        {
            afterText = SettingsText("未上榜", "UNRANKED");
        }
        else
        {
            var startRank = releaseChartRankBefore > 0
                ? releaseChartRankBefore : 50;
            var animatedRank = Mathf.RoundToInt(Mathf.Lerp(
                startRank, releaseChartRankAfter, progress));
            afterText = $"#{animatedRank:00}";
        }

        var rankStyle = new GUIStyle(releaseBadgeStyle)
        {
            fontSize = 62,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var beforeRect = new Rect(panel.x + 42f, panel.y + 92f,
            270f, 100f);
        var afterRect = new Rect(panel.x + panel.width - 312f,
            panel.y + 92f, 270f, 100f);
        var beforeStyle = new GUIStyle(rankStyle);
        while (beforeStyle.fontSize > 28 &&
               beforeStyle.CalcSize(new GUIContent(beforeText)).x >
               beforeRect.width - 12f)
            beforeStyle.fontSize--;
        var afterStyle = new GUIStyle(rankStyle);
        while (afterStyle.fontSize > 28 &&
               afterStyle.CalcSize(new GUIContent(afterText)).x >
               afterRect.width - 12f)
            afterStyle.fontSize--;
        GUI.color = new Color(.62f, .58f, .70f);
        GUI.Label(beforeRect, beforeText, beforeStyle);
        GUI.color = releaseChartRankAfter > 0 ? acid : beatLavender;
        GUI.Label(afterRect, afterText, afterStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(panel.center.x - 55f, panel.y + 112f,
            110f, 64f), "→", rankStyle);
        GUI.color = Color.white;

        var movement = releaseChartRankBefore <= 0 && releaseChartRankAfter > 0
            ? SettingsText("NEW ENTRY // 首次上榜", "NEW ENTRY")
            : releaseChartRankAfter <= 0
                ? SettingsText($"榜单指数 {undergroundChartScore:000} · 至少需要 040",
                    $"CHART INDEX {undergroundChartScore:000} · NEED 040")
                : releaseChartRankBefore <= 0
                    ? "NEW ENTRY"
                    : releaseChartRankAfter < releaseChartRankBefore
                        ? $"▲ UP {releaseChartRankBefore - releaseChartRankAfter}"
                        : releaseChartRankAfter > releaseChartRankBefore
                            ? $"▼ DOWN {releaseChartRankAfter - releaseChartRankBefore}"
                            : "— HOLD";
        GUI.Label(new Rect(panel.x + 80f, panel.y + 198f,
            panel.width - 160f, 34f), movement, releaseLabelStyle);
        DrawReleaseScoreMeter(new Rect(panel.x + 80f, panel.y + 240f,
            panel.width - 160f, 13f), undergroundChartScore, beatRose);

        GUI.color = Color.white;
    }

    private void DrawCinematicScoreRow(Rect panel, float y, string label,
        int target, float progress, Color accentColor, bool visible)
    {
        if (!visible) return;
        var current = target < 0 ? -1 : Mathf.RoundToInt(target * progress);
        GUI.Label(new Rect(panel.x + 58f, y, 230f, 42f), label, releaseLabelStyle);
        var numberStyle = new GUIStyle(releaseBadgeStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 30
        };
        GUI.color = accentColor;
        GUI.Label(new Rect(panel.x + panel.width - 285f, y - 4f, 220f, 44f),
            current < 0 ? "--" : $"{current:000} / 100", numberStyle);
        GUI.color = Color.white;
        DrawReleaseScoreMeter(new Rect(panel.x + 58f, y + 36f,
            panel.width - 116f, 12f), current, accentColor);
    }

    private void DrawReleaseSummaryPanel(Rect panel, float compactness)
    {
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        var font = Mathf.RoundToInt(Mathf.Lerp(23f, 15f, compactness));
        var title = new GUIStyle(releaseHeaderStyle) { fontSize = font };
        var label = new GUIStyle(releaseLabelStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(21f, 14f, compactness))
        };
        var badge = new GUIStyle(releaseBadgeStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(56f, 40f, compactness)),
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 10f, panel.width - 36f, 38f),
            "RELEASE RESULT", title);
        GUI.color = acid;
        GUI.Label(new Rect(panel.x + panel.width * .52f, panel.y + 48f,
            panel.width * .40f, 66f), ReleaseGrade(), badge);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 58f,
            panel.width * .48f, 42f), SettingsText("综合等级", "GRADE"), label);

        var rowY = panel.y + 125f;
        var rowGap = (panel.height - 260f) / 4f;
        DrawDockedRecordingDnaRow(panel, rowY, label);
        DrawDockedScoreRow(panel, rowY + rowGap, "BEAT",
            ReleaseBeatScore(), acid, label);
        DrawDockedScoreRow(panel, rowY + rowGap * 2f,
            SettingsText("实验性", "EXPERIMENTAL"), ReleaseExperimentalScore(),
            beatLavender, label);
        DrawDockedScoreRow(panel, rowY + rowGap * 3f,
            SettingsText("综合", "OVERALL"), ReleaseOverallScore, beatRose, label);

        DrawReleaseGrowthRewards(new Rect(panel.x + 18f,
            panel.yMax - 105f, panel.width - 36f, 60f), 1f);
        if (releaseChaosSpike)
        {
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 39f,
                    panel.width - 40f, 28f),
                SettingsText($"⚡ 混乱爆量 +{releaseChaosBonusPlays:N0}",
                    $"⚡ CHAOS SPIKE +{releaseChaosBonusPlays:N0}"), releaseSmallStyle);
            GUI.color = Color.white;
        }
        else if (releaseMemeViral)
        {
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 39f,
                    panel.width - 40f, 28f),
                SettingsText($"⚡ MEME +{releaseMemeBonusPlays:N0}",
                    $"⚡ MEME +{releaseMemeBonusPlays:N0}"), releaseSmallStyle);
            GUI.color = Color.white;
        }
        else if (producerCollabReleased)
        {
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 39f,
                    panel.width - 40f, 28f),
                SettingsText("制作人合作完成 +¥120",
                    "PRODUCER COLLAB COMPLETE +¥120"),
                releaseSmallStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawReleaseGrowthRewards(Rect rect, float progress)
    {
        GUI.color = new Color(.025f, .045f, .06f, .95f);
        GUI.DrawTexture(rect, whiteTexture);

        var labels = new[]
        {
            SettingsText("粉丝", "FANS"),
            SettingsText("街头声望", "STREET REP"),
            SettingsText("流量", "TRAFFIC")
        };
        var values = new[]
        {
            Mathf.RoundToInt(releaseFanGain * progress),
            Mathf.RoundToInt(releaseLabelGain * progress),
            Mathf.RoundToInt(plays * progress)
        };
        var compact = rect.width < 520f;
        var labelStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = compact ? 9 : 11,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(1, 1, 0, 0)
        };
        var valueStyle = new GUIStyle(releaseLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = compact ? 13 : 16,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(1, 1, 0, 0)
        };
        var columnWidth = rect.width / 3f;
        for (var index = 0; index < 3; index++)
        {
            var column = new Rect(rect.x + columnWidth * index, rect.y,
                columnWidth, rect.height);
            if (index > 0)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .20f);
                GUI.DrawTexture(new Rect(column.x, rect.y + 7f, 1f,
                    rect.height - 14f), whiteTexture);
            }
            GUI.color = beatLavender;
            GUI.Label(new Rect(column.x + 4f, column.y + 3f,
                column.width - 8f, 18f), labels[index], labelStyle);
            GUI.color = index == 0 ? acid : index == 1 ? beatRose : beatIce;
            GUI.Label(new Rect(column.x + 4f, column.y + 21f,
                    column.width - 8f, rect.height - 23f),
                $"+{values[index]:N0}", valueStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawDockedScoreRow(Rect panel, float y, string name,
        int score, Color accentColor, GUIStyle label)
    {
        GUI.Label(new Rect(panel.x + 20f, y, panel.width - 40f, 30f),
            $"{name}　{ReleaseScoreText(score)}", label);
        DrawReleaseScoreMeter(new Rect(panel.x + 20f, y + 31f,
            panel.width - 40f, 12f), score, accentColor);
    }

    private void DrawDockedRecordingDnaRow(Rect panel, float y, GUIStyle label)
    {
        GUI.color = beatIce;
        GUI.Label(new Rect(panel.x + 20f, y, panel.width - 40f, 26f),
            ReleaseVocalScoreHeading, label);
        GUI.color = Color.white;
        var compact = new GUIStyle(releaseSmallStyle)
        {
            fontSize = Mathf.Max(9, label.fontSize - 4),
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        var lyricGrade = ReleaseLyricScoreAvailable
            ? RecordingDnaGrade(ReleaseLyricScore)
            : "--";
        var compactSummary = ReleaseUsesAuthoredVocalScore
            ? $"RHY {RecordingDnaGrade(ReleaseDisplayedVocalScore(0))}  ·  " +
              $"FIT {RecordingDnaGrade(ReleaseDisplayedVocalScore(1))}  ·  " +
              $"TECH {RecordingDnaGrade(ReleaseDisplayedVocalScore(2))}  ·  " +
              $"VOC {RecordingDnaGrade(ReleaseDisplayedVocalScore(7))}"
            : $"TIM {(ReleaseHasMeasuredVocal ? RecordingDnaGrade(recordingTimingScore) : "--")}  ·  " +
              $"FLOW {(ReleaseHasMeasuredVocal ? RecordingDnaGrade(recordingFlowScore) : "--")}  ·  " +
              $"ENE {(ReleaseHasMeasuredVocal ? RecordingDnaGrade(recordingEnergyScore) : "--")}  ·  LYR {lyricGrade}";
        GUI.Label(new Rect(panel.x + 20f, y + 27f, panel.width - 40f, 28f),
            compactSummary, compact);
    }

    private void DrawReleaseCommentLoading()
    {
        var loading = releaseVisibleCommentCount < liveComments.Count || aiGenerating;
        var rect = ReleasePlateRect(985f, 710f, 405f, 42f);
        if (!loading)
            return;

        var frame = Mathf.FloorToInt(Time.unscaledTime * 5f) % 4;
        var dots = new string('●', frame) + new string('·', 3 - frame);
        GUI.color = beatIce;
        GUI.Label(rect, SettingsText($"评论加载中 {dots}", $"LOADING COMMENTS {dots}"),
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void DrawReleaseSkipButton()
    {
        var skip = ReleaseCinematicSkipRect();
        GUI.color = new Color(.01f, .02f, .035f, .94f);
        GUI.DrawTexture(skip, whiteTexture);
        GUI.color = Color.white;
        if (UiButton(skip, GUIContent.none, GUIStyle.none))
            AdvanceReleasePresentation();
        GUI.Label(skip, SettingsText("跳过  [空格]", "SKIP  [SPACE]"), releaseSmallStyle);
        if (skip.Contains(Event.current.mousePosition)) UseHandCursor(skip);
    }

    private void DrawReleaseResultContinueButton()
    {
        var next = ReleaseCinematicContinueRect();
        GUI.color = new Color(.008f, .026f, .038f, .98f);
        GUI.DrawTexture(new Rect(next.x + 3f, next.y + 3f,
            next.width, next.height), whiteTexture);
        GUI.color = acid;
        DrawOutline(next, 2f);
        GUI.color = Color.white;
        if (UiButton(next, GUIContent.none, GUIStyle.none))
            AcknowledgeReleaseResult();
        var style = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 13
        };
        GUI.Label(next, SettingsText("查看评论  [空格]", "VIEW COMMENTS  [SPACE]"),
            style);
        if (next.Contains(Event.current.mousePosition)) UseHandCursor(next);
        GUI.color = Color.white;
    }

    private void DrawReleaseScoreContinueButton()
    {
        var next = ReleaseCinematicContinueRect();
        GUI.color = new Color(.008f, .026f, .038f, .98f);
        GUI.DrawTexture(new Rect(next.x + 3f, next.y + 3f,
            next.width, next.height), whiteTexture);
        GUI.color = acid;
        DrawOutline(next, 2f);
        GUI.color = Color.white;
        if (UiButton(next, GUIContent.none, GUIStyle.none))
            AcknowledgeReleaseScore();
        var style = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 13
        };
        GUI.Label(next, SettingsText("查看排名  [空格]", "VIEW CHART  [SPACE]"),
            style);
        if (next.Contains(Event.current.mousePosition)) UseHandCursor(next);
        GUI.color = Color.white;
    }

    private static Rect ReleaseCinematicContinueRect()
    {
        // Keep the button and its 3 px drop shadow inside the 707 px release
        // plate. The old y=668 position extended below the visible artwork.
        return new Rect(850f, 646f, 265f, 50f);
    }

    private static Rect ReleaseCinematicSkipRect()
    {
        return new Rect(925f, 650f, 190f, 42f);
    }

    private static Rect LerpRect(Rect from, Rect to, float progress)
    {
        return new Rect(
            Mathf.Lerp(from.x, to.x, progress),
            Mathf.Lerp(from.y, to.y, progress),
            Mathf.Lerp(from.width, to.width, progress),
            Mathf.Lerp(from.height, to.height, progress));
    }

    private void DrawOutline(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), whiteTexture);
    }

    private static Rect ScaleRectAroundCenter(Rect rect, float scale)
    {
        var width = rect.width * scale;
        var height = rect.height * scale;
        return new Rect(rect.center.x - width * .5f, rect.center.y - height * .5f,
            width, height);
    }

    private void ReturnToStudioAfterRelease()
    {
        RememberVisibleLegacyRelease();
        var completedProducerFeat = producerCollabReleased;
        // Task completion is normally archived inside GenerateRelease(). Keep
        // this defensive checkpoint and announce the producer's follow-up once
        // the result screen returns to the studio.
        if (!freeSessionMode && briefIndex == 0 && releaseCount > 0)
            completedTasks[0] = true;
        ResetRun();
        if (surveyFeedbackPromptPending)
        {
            surveyFeedbackPromptPending = false;
            surveyFeedbackPromptOpen = true;
        }
        if (completedProducerFeat)
            CompleteProducerFeatCareerCheckpoint(true);
        status = Loc("release.status.returned");
        SaveCareerProgress();
    }

    private void CompleteProducerFeatCareerCheckpoint(
        bool announceProducerFollowUp = false)
    {
        // FEAT is only offered after UNKNOWN's first exchange has finished.
        // Older/hot-reloaded saves could preserve the FEAT release while
        // losing that prerequisite flag, which hid the boss's DREAM chat and
        // left the player with no available task. Restore the authored-order
        // invariant before announcing the next brief.
        storyFlags.producerContact1Complete = true;
        anonymousContactUnread = false;
        if (anonymousDialogueStep > 0 && anonymousDialogueChoice >= 0)
            anonymousResponseRevealCount = AnonymousResponseLines().Count;
        producerFeatStoryComplete = true;
        producerCollabActive = false;
        producerCollabReleased = false;
        producerCollabSucceeded = false;
        briefIndex = 2;
        lyrics = SuggestedLyrics();
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        if (announceProducerFollowUp)
        {
            producerContactUnread = true;
            ShowPhoneMessagePopup(ProducerContactIndex);
        }
        if (careerEventIndex == ProducerInviteEventIndex)
        {
            careerEventPending = false;
            careerEventResolved = true;
        }
    }

    private static Rect ReleaseHeaderCounterRect(int column)
    {
        // Match the baked separators at X 1113 and 1276, and the screen's
        // right edge at 1455. Equal insets keep each caption off the lines.
        return column == 0
            ? ReleasePlateRect(1123f, 105f, 143f, 42f)
            : ReleasePlateRect(1286f, 105f, 159f, 42f);
    }

    private static GUIStyle FitCenteredReleaseHeaderStyle(GUIStyle source,
        Rect rect, string text)
    {
        var style = new GUIStyle(source)
        {
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        var content = new GUIContent(text);
        while (style.fontSize > 9 && style.CalcSize(content).x > rect.width)
            style.fontSize--;
        return style;
    }

    private void DrawReleaseHeaderCounters(string replies, string thread)
    {
        var repliesRect = ReleaseHeaderCounterRect(0);
        var threadRect = ReleaseHeaderCounterRect(1);
        GUI.Label(repliesRect, replies,
            FitCenteredReleaseHeaderStyle(releaseSmallStyle, repliesRect, replies));
        GUI.Label(threadRect, thread,
            FitCenteredReleaseHeaderStyle(releaseSmallStyle, threadRect, thread));
    }

    private static Rect ReleasePlateLocalRect()
    {
        return new Rect(0f, 44f, 1180f, 663.4f);
    }

    private static Rect ReleasePlateRect(float x, float y, float width, float height)
    {
        var plate = ReleasePlateLocalRect();
        const float sourceWidth = 1672f;
        const float sourceHeight = 941f;
        return new Rect(
            plate.x + x / sourceWidth * plate.width,
            plate.y + y / sourceHeight * plate.height,
            width / sourceWidth * plate.width,
            height / sourceHeight * plate.height);
    }

    private string ReleaseGrade()
    {
        return ReleaseOverallGradeAvailable ? EnglishReleaseReviewPolicy.GradeForRating(rating) : "--";
    }

    private int ReleaseRecordingScore()
    {
        var kind = AnalyzeVocalTake(out _, out _);
        var saved = ReleaseEvidenceMaster != null ? PrimaryVocalTake(EnsureMusicVocalEvidence(ReleaseEvidenceMaster)) : null;
        if (ReleaseUsesAuthoredVocalScore)
            return Mathf.Clamp(ReleaseAuthoredVocalProduction.total, 0, 100);
        // Missing measurements are unavailable, not a default 50-point take.
        if (!ReleaseHasMeasuredVocal && kind != VocalTakeKind.Missing && kind != VocalTakeKind.Silent)
            return -1;
        var dnaScore = ReleaseEvidenceMaster == null ? RecordingDnaOverall()
            : saved?.measured == true ? saved.overall
            : 0;
        if (kind == VocalTakeKind.Missing || kind == VocalTakeKind.Silent)
            return Mathf.Clamp(dnaScore, 0, 24);
        if (kind == VocalTakeKind.Fragmented)
            return Mathf.Clamp(dnaScore, 8, 45);
        if (kind == VocalTakeKind.Simulated)
            return 45;
        if (kind == VocalTakeKind.Quiet)
            // Quiet mode has a lyric guide, not a performance.  Keep the
            // measured DNA score (normally D/near zero) instead of turning
            // the notebook score into a fake vocal score.
            return Mathf.Clamp(dnaScore, 0, 24);
        return Mathf.Clamp(dnaScore, 25, 100);
    }

    private int ReleaseExperimentalScore()
    {
        return ExperimentalScoringPolicy.Score(currentReleaseMixChaos);
    }

    private bool IsProducerCollabRelease()
    {
        if (freeSessionMode ||
            (!producerCollabActive && !producerCollabReleased)) return false;
        var master = SelectedReleaseMusicFile();
        return master != null
            ? MusicFileProvenancePolicy.CanSubmit(true,
                MusicFileProvenancePolicy.ProducerFeatBeatId, master, FindMusicFile)
            : producerFeatBeatClip != null && beatSource != null &&
              beatSource.clip == producerFeatBeatClip;
    }

    private bool IsPurchasedMasteredBeatRelease()
    {
        return BackboardBeatArrangementLocked;
    }

    private int ReleaseBeatScore()
    {
        // The visible BEAT score belongs to the instrumental bus. A saved
        // FullMix carries a five-part production report made only from Beat,
        // Melody, Sample and SFX ancestry; Vocal and Adlib never reach it.
        var production = EnsureBeatProductionScore(SelectedReleaseMusicFile());
        if (production != null && production.instrumentalSourceCount > 0)
            return production.total;

        // Unsaved legacy sessions still use the same decoded-audio policy.
        // Purchase status, producer provenance and step cells never add score.
        if (beatSource?.clip == null) return 0;
        var transientBeat = new MusicFileData
        {
            type = MusicFileType.Beat,
            clip = beatSource.clip,
            bpm = beatBpms[Mathf.Clamp(beatIndex, 0, beatBpms.Length - 1)],
            beatPattern = BuildCurrentBeatPatternData()
        };
        return BeatProductionScoringPolicy.Analyze(
            new[] { transientBeat }).total;
    }

    private void DrawReleaseScoreMeter(Rect rect, int score, Color accentColor)
    {
        GUI.color = new Color(.10f, .11f, .18f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .90f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            (rect.width - 4f) * Mathf.Clamp01(score / 100f), rect.height - 4f), whiteTexture);
        GUI.color = new Color(.02f, .03f, .05f, .62f);
        for (var x = rect.x + 12f; x < rect.xMax; x += 14f)
            GUI.DrawTexture(new Rect(x, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private string ReleaseBossReview()
    {
        // Hot reloads and archived release state can still contain a lyric-lab
        // reaction chosen before recording.  Never display that stale line
        // over concrete evidence that the released take has no usable vocal.
        var takeKind = AnalyzeVocalTake(out _, out _);
        var incompleteTakeReview = UsesEnglishContent()
            ? IncompleteVocalBossReviewEnglish(takeKind)
            : IncompleteVocalBossReview(takeKind);
        if (!string.IsNullOrWhiteSpace(incompleteTakeReview))
        {
            releaseBossReview = incompleteTakeReview;
            releaseBossReviewUsesAi = false;
        }
        if (string.IsNullOrWhiteSpace(releaseBossReview))
            releaseBossReview = PickBossReview();
        return releaseBossReview;
    }

    private void DrawReleaseCommentRows()
    {
        var commentPanel = ReleasePlateRect(540f, 390f, 865f, 350f);
        var visibleCount = Mathf.Min(releaseVisibleCommentCount, liveComments.Count);
        if (commentPanel.Contains(Event.current.mousePosition) &&
            Event.current.type == EventType.ScrollWheel && visibleCount > 4)
        {
            releaseCommentFirstVisible = Mathf.Clamp(
                releaseCommentFirstVisible + (Event.current.delta.y > 0f ? 1 : -1),
                0, Mathf.Max(0, visibleCount - 4));
            Event.current.Use();
        }

        var firstComment = Mathf.Clamp(releaseCommentFirstVisible,
            0, Mathf.Max(0, visibleCount - 4));
        for (var row = 0; row < 4; row++)
        {
            // The artwork uses a 90 px row pitch. The previous 87 px spacing
            // accumulated error, leaving every subsequent avatar farther above
            // its frame. Draw inside the frame so its baked border stays visible.
            var y = 399f + row * 90f;
            var commentIndex = firstComment + row;
            if (commentIndex >= visibleCount)
                continue;
            var author = commentIndex < liveCommentAuthors.Count
                ? liveCommentAuthors[commentIndex]
                : "---";
            var persona = commentIndex < liveCommentPersonas.Count
                ? liveCommentPersonas[commentIndex]
                : CommentPersona.RapHead;
            var accent = CommentPersonaAccent(persona);
            if (commentIndex == visibleCount - 1 &&
                Time.unscaledTime < releaseCommentPopUntil)
            {
                var flash = Mathf.InverseLerp(releaseCommentPopUntil,
                    releaseCommentPopUntil - .24f, Time.unscaledTime);
                GUI.color = new Color(accent.r, accent.g, accent.b, .10f * flash);
                GUI.DrawTexture(ReleasePlateRect(543f, y - 3f, 854f, 78f), whiteTexture);
            }
            DrawReleaseCommentAvatar(
                ReleasePlateRect(552f, y + 5f, 54f, 54f), author, accent);
            GUI.color = accent;
            GUI.Label(ReleasePlateRect(625f, y - 2f, 230f, 28f),
                ReleaseCommentAuthorDisplayName(author, UsesEnglishContent()),
                releaseLabelStyle);
            GUI.color = Color.white;
            GUI.Label(ReleasePlateRect(800f, y - 8f, 170f, 40f),
                LocFormat("release.comment_timestamp",
                    firstComment + row + 1), releaseSmallStyle);
            var comment = liveComments[commentIndex];
            // Comment rows have a 90 px source pitch. The old copy rect used
            // only 38 px of that space, so a wrapped third line was clipped
            // even though the card still had room below it. Use the full text
            // area and only reduce very long copy enough to keep every line
            // visible inside its own card.
            var commentRect = ReleasePlateRect(625f, y + 23f, 760f, 57f);
            var fittedCommentStyle = new GUIStyle(releaseCommentStyle);
            while (fittedCommentStyle.fontSize > 11 &&
                   fittedCommentStyle.CalcHeight(new GUIContent(comment),
                       commentRect.width) > commentRect.height)
                fittedCommentStyle.fontSize--;
            GUI.Label(commentRect, comment, fittedCommentStyle);
        }
        GUI.color = Color.white;
    }

    private static string ReleaseCommentAuthorDisplayName(string author,
        bool englishMode)
    {
        if (englishMode || string.IsNullOrWhiteSpace(author)) return author;
        switch (author.ToLowerInvariant())
        {
            case "@dayone_dre": return "@元老阿德";
            case "@basementangel": return "@地下室天使";
            case "@nightbus.mp3": return "@夜班车.mp3";
            case "@basementkid": return "@地下室小子";
            case "@scrollingpast": return "@随手划过";
            case "@busstop.wav": return "@公交站.wav";
            case "@skipbutton": return "@跳过按钮";
            case "@refundmyears": return "@耳朵退款";
            case "@wronglabel": return "@贴错标签";
            case "@barcounter_16": return "@小节计数器_16";
            case "@pocketwatcher": return "@节奏观察员";
            case "@808archive": return "@808档案";
            case "@hook_stuck": return "@副歌卡住了";
            case "@mutedagain": return "@又静音了";
            case "@finalmix7": return "@终混7";
            case "@jpegdealer": return "@图片倒爷";
            case "@listener": return "@听众";
            case "@offline_user": return "@离线网友";
            default: return author;
        }
    }

    private static string ReleaseForumBrand(bool englishMode)
    {
        return englishMode ? "UNDERGO BBS" : "UNDERGO 论坛";
    }

    private Color CommentPersonaAccent(CommentPersona persona)
    {
        switch (persona)
        {
            case CommentPersona.Fan: return acid;
            case CommentPersona.Hater: return beatRose;
            case CommentPersona.Casual: return beatLavender;
            default: return beatIce;
        }
    }

    private static int StableCommentSeed(string author)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in author ?? "")
                hash = hash * 31 + character;
            return hash;
        }
    }

    private void DrawReleaseBossAvatar(Rect rect)
    {
        DrawReleasePortraitFrame(rect, acid);
        var size = Mathf.Min(rect.width, rect.height) - 8f;
        var portrait = new Rect(rect.center.x - size * .5f,
            rect.center.y - size * .5f, size, size);
        // Publisher zero is the UNDERGO boss. Reusing the contact portrait
        // keeps his identity identical on the phone, Beat, Lyrics and Release.
        DrawContactAvatar(portrait, 0, true);
    }

    private void DrawReleaseCommentAvatar(Rect rect, string author,
        Color accentColor)
    {
        if (releaseCommentAvatarsTexture == null)
        {
            DrawReleaseAvatar(rect, StableCommentSeed(author), accentColor);
            return;
        }

        DrawReleasePortraitFrame(rect, accentColor);
        var avatarIndex = ReleaseCommentAvatarIndex(author);
        const int columns = 3;
        const int rows = 3;
        var column = avatarIndex % columns;
        var row = avatarIndex / columns;
        var uv = new Rect(column / (float)columns,
            1f - (row + 1f) / rows, 1f / columns, 1f / rows);
        var inset = new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, rect.height - 8f);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(inset, releaseCommentAvatarsTexture,
            uv, true);
        GUI.color = Color.white;
    }

    private void DrawReleasePortraitFrame(Rect rect, Color accentColor)
    {
        GUI.color = new Color(.010f, .018f, .034f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .86f);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            rect.width - 2f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.yMax - 3f,
            rect.width - 2f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private static int ReleaseCommentAvatarIndex(string author)
    {
        var index = Array.IndexOf(FanCommentIds, author);
        if (index >= 0) return index;
        index = Array.IndexOf(HaterCommentIds, author);
        if (index >= 0) return FanCommentIds.Length + index;
        index = Array.IndexOf(RapHeadCommentIds, author);
        if (index >= 0)
            return FanCommentIds.Length + HaterCommentIds.Length + index;
        index = Array.IndexOf(CasualCommentIds, author);
        if (index >= 0) return index + 1;

        // Generated comments are normally constrained to the nine known IDs.
        // A stable fallback still guarantees that an unexpected ID keeps one
        // face across redraws and releases instead of changing every frame.
        return (StableCommentSeed(author) & int.MaxValue) % 9;
    }

    private void DrawReleaseAvatar(Rect rect, int seed, Color accentColor)
    {
        GUI.color = new Color(.015f, .025f, .045f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .72f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 5f, rect.width - 6f, 2f), whiteTexture);
        var cell = Mathf.Max(3f, rect.width / 10f);
        var artTop = rect.center.y - cell * 2.5f;
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 6; x++)
        {
            if (Hash01(seed * 97 + x * 17 + y * 31) < .48f) continue;
            GUI.DrawTexture(new Rect(
                rect.center.x + (x - 3) * cell,
                artTop + y * cell,
                cell - 1f, cell - 1f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    // ──────────────────────────────────────────────
    //  Vocal take analysis  (lines 13803 – 13913)
    // ──────────────────────────────────────────────

    private VocalTakeKind AnalyzeVocalTake(out float rms, out float activeRatio)
    {
        var master = ReleaseEvidenceMaster;
        if (master != null) return SavedVocalTakeKind(EnsureMusicVocalEvidence(master), out rms, out activeRatio);
        return AnalyzeCurrentVocalTake(out rms, out activeRatio);
    }

    private VocalTakeKind AnalyzeCurrentVocalTake(out float rms, out float activeRatio)
        => AnalyzeVocalAudio(vocalClip, lyrics, quietModeTake, vocalIsFallback,
            flowDetectedVoiceSeconds, UsesFreestyleVocalCalibration(), out rms, out activeRatio);

    private static VocalTakeKind AnalyzeVocalAudio(AudioClip vocalClip, string lyrics,
        bool quietModeTake, bool vocalIsFallback, float verifiedSeconds, bool freestyle,
        out float rms, out float activeRatio)
    {
        rms = 0f;
        activeRatio = 0f;
        if (vocalClip == null) return VocalTakeKind.Missing;
        if (quietModeTake) return VocalTakeKind.Quiet;
        if (vocalIsFallback) return VocalTakeKind.Simulated;

        var sampleCount = vocalClip.samples * vocalClip.channels;
        if (sampleCount <= 0) return VocalTakeKind.Missing;
        var samples = new float[sampleCount];
        if (!vocalClip.GetData(samples, 0)) return VocalTakeKind.Missing;

        return AnalyzeVocalSamples(samples, vocalClip.samples,
            vocalClip.channels, vocalClip.frequency, vocalClip.length, lyrics,
            verifiedSeconds, freestyle, out rms, out activeRatio);
    }

    private static VocalTakeKind AnalyzeVocalSamples(float[] samples,
        int frameCount, int channels, int sampleRate, float duration,
        string lyrics, float verifiedSeconds, bool freestyle,
        out float rms, out float activeRatio)
    {
        rms = 0f;
        activeRatio = 0f;
        if (samples == null || samples.Length == 0 || frameCount <= 0 ||
            channels <= 0 || sampleRate <= 0)
            return VocalTakeKind.Missing;

        channels = Math.Max(1, channels);
        frameCount = Math.Min(frameCount, samples.Length / channels);
        var windowFrames = Math.Max(128, sampleRate / 50);
        var windowCount = (int)Math.Ceiling(frameCount /
                                            (double)windowFrames);
        var windowEnergy = new double[windowCount];
        var windowValues = new int[windowCount];
        var aboveGate = new bool[windowCount];
        var peak = 0f;
        for (var frame = 0; frame < frameCount; frame++)
        for (var channel = 0; channel < channels; channel++)
        {
            var value = samples[frame * channels + channel];
            var magnitude = Math.Abs(value);
            var window = frame / windowFrames;
            windowEnergy[window] += value * value;
            windowValues[window]++;
            if (magnitude > peak) peak = (float)magnitude;
        }
        for (var window = 0; window < windowCount; window++)
            aboveGate[window] = Math.Sqrt(windowEnergy[window] /
                Math.Max(1, windowValues[window])) > .012f;

        double sustainedEnergy = 0d;
        var sustainedValues = 0;
        var runStart = -1;
        for (var window = 0; window <= windowCount; window++)
        {
            var active = window < windowCount && aboveGate[window];
            if (active && runStart < 0) runStart = window;
            if (active || runStart < 0) continue;
            if (window - runStart >= 10)
                for (var accepted = runStart; accepted < window; accepted++)
                {
                    sustainedEnergy += windowEnergy[accepted];
                    sustainedValues += windowValues[accepted];
                }
            runStart = -1;
        }
        rms = sustainedValues > 0
            ? (float)Math.Sqrt(sustainedEnergy / sustainedValues)
            : 0f;
        activeRatio = sustainedValues / (float)Math.Max(1, samples.Length);
        if (peak < .018f || rms < .004f || activeRatio < .015f)
        {
            // A short, audible saved vocal can miss the sustained-window gate.
            // Do not call it absent/silent, but do not award a full take either.
            if (peak >= .018f && (verifiedSeconds < 0f || verifiedSeconds > .02f))
                return VocalTakeKind.Fragmented;
            return VocalTakeKind.Silent;
        }
        if (duration < 1.4f || activeRatio < .10f)
            return VocalTakeKind.Fragmented;
        var amplitudeActiveSeconds = activeRatio * duration;
        var verifiedVoiceRatio = verifiedSeconds / Math.Max(.1f,
            freestyle ? amplitudeActiveSeconds : duration);
        var minimumVerifiedRatio = freestyle ? .08f : .025f;
        // Legacy saved vocal stems predate live voice counters. A missing
        // counter is not evidence of an incomplete performance.
        if (verifiedSeconds >= 0f && verifiedVoiceRatio < minimumVerifiedRatio)
            return VocalTakeKind.Fragmented;
        if (string.IsNullOrWhiteSpace(lyrics) || lyrics.Trim().Length < 8)
            return VocalTakeKind.Unscripted;
        return VocalTakeKind.Performed;
    }

    private void FinalizeVocalPerformanceScores()
    {
        if (ReleaseEvidenceMaster != null)
        {
            ApplyReleaseVocalScores(ReleaseEvidenceMaster);
            return;
        }
        var kind = AnalyzeVocalTake(out var rms, out var activeRatio);
        FinalizeVocalPerformanceScores(kind, rms, activeRatio);
    }

    private void FinalizeVocalPerformanceScores(VocalTakeKind kind,
        float rms, float activeRatio)
    {
        if (kind == VocalTakeKind.Missing || kind == VocalTakeKind.Silent)
        {
            vocalRhythmStabilityScore = 0;
            vocalActivityScore = 0;
            vocalClarityScore = 0;
            vocalCompletenessScore = 0;
            ResetRecordingDna();
            RecalculateFlowScore();
            return;
        }

        if (kind == VocalTakeKind.Simulated)
        {
            vocalRhythmStabilityScore = 45;
            vocalActivityScore = 45;
            vocalClarityScore = 45;
            vocalCompletenessScore = 45;
            UpdateRecordingDnaLive();
            RecalculateFlowScore();
            return;
        }

        if (kind == VocalTakeKind.Quiet)
        {
            var lyricScore = CurrentLyricDraftScore();
            vocalRhythmStabilityScore = 0;
            vocalActivityScore = 0;
            vocalClarityScore = 0;
            vocalCompletenessScore = Mathf.Clamp(lyricScore, 0, 72);
            UpdateRecordingDnaLive();
            RecalculateFlowScore();
            return;
        }

        if (flowRhythmAttempts == 0)
            vocalRhythmStabilityScore = 30;

        var amplitudeActivityScore = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.InverseLerp(.05f, .38f, activeRatio) * 100f), 0, 100);
        var amplitudeActiveSeconds = activeRatio * vocalClip.length;
        var verifiedVoiceRatio = VerifiedVoiceRatioForScoring(
            vocalClip.length, amplitudeActiveSeconds);
        var verifiedActivityScore = Mathf.RoundToInt(
            Mathf.InverseLerp(UsesFreestyleVocalCalibration() ? .08f : .025f,
                UsesFreestyleVocalCalibration() ? .52f : .34f,
                verifiedVoiceRatio) * 100f);
        vocalActivityScore = Mathf.Min(amplitudeActivityScore,
            verifiedActivityScore);

        var loudnessQuality = Mathf.InverseLerp(.004f, .035f, rms);
        var signalMargin = rms / Mathf.Max(.0035f,
            recordingGateThreshold * .65f);
        var separationQuality = Mathf.InverseLerp(.70f, 3.2f, signalMargin);
        vocalClarityScore = Mathf.Clamp(Mathf.RoundToInt(
            (loudnessQuality * .45f + separationQuality * .55f) * 100f),
            0, 100);

        var audibleSeconds = activeRatio * Mathf.Max(0f, vocalClip.length);
        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
        {
            var lyricCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
            var expectedVocalSeconds = Mathf.Clamp(lyricCharacters * .12f,
                4.5f, MaximumRecordingSeconds - 2f);
            var voiceCoverage = Mathf.Clamp01(audibleSeconds /
                                               expectedVocalSeconds);
            var guideCoverage = Mathf.Max(guidedLyricProgress,
                guidedConfirmedProgress);
            vocalCompletenessScore = Mathf.RoundToInt(
                (voiceCoverage * .75f + guideCoverage * .25f) * 100f);
        }
        else
        {
            vocalCompletenessScore = Mathf.RoundToInt(
                Mathf.InverseLerp(2f, 10f, vocalClip.length) * 100f);
        }

        if (kind == VocalTakeKind.Fragmented)
        {
            vocalActivityScore = Mathf.Min(vocalActivityScore, 42);
            vocalClarityScore = Mathf.Min(vocalClarityScore, 48);
            vocalCompletenessScore = Mathf.Min(vocalCompletenessScore, 38);
        }

        AnalyzeFinishedRecordingDna();
        RecalculateFlowScore();
    }

    // ──────────────────────────────────────────────
    //  AI warmup  (lines 13391 – 13402)
    // ──────────────────────────────────────────────

    private IEnumerator WarmupLocalAi()
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (!localAiEnabled)
        {
            localAiState = LocalAiState.Disabled;
            yield break;
        }
        localAiState = LocalAiState.Starting;
        var requestData = new OllamaRequest
        {
            prompt = "/no_think 只回复OK",
            options = new OllamaOptions { temperature = .1f, num_predict = 3 }
        };
        using (var request = CreateOllamaRequest(requestData, 5))
        {
            yield return request.SendWebRequest();
            if (!localAiEnabled)
            {
                localAiState = LocalAiState.Disabled;
                yield break;
            }
            localAiState = request.result == UnityWebRequest.Result.Success
                ? LocalAiState.Online : LocalAiState.Offline;
            aiCommentStatus = localAiState == LocalAiState.Online
                ? "厂牌舆情组已上线" : "本地 AI 离线 · 使用内置判定";
        }
    }

    // ──────────────────────────────────────────────
    //  Release comment orchestration  (lines 13404 – 13801)
    // ──────────────────────────────────────────────

    private void RememberReleaseLyricMotif(string source)
    {
        currentReleaseMotif = "";
        currentReleaseMotifChinese = "";
        currentReleaseMotifEnglish = "";
        currentReleaseMotifCount = 0;
        if (string.IsNullOrWhiteSpace(source)) return;

        var keys = new[]
        {
            "fridge", "cockroach", "microwave", "toaster", "sandwich",
            "purple_chicken", "ramen", "vending_machine", "moon", "socks",
            "elevator", "lamp", "chair", "dog"
        };
        var chinese = new[]
        {
            "冰箱", "蟑螂", "微波炉", "烤面包机", "三明治",
            "紫色鸡", "泡面", "自动售货机", "月亮", "袜子",
            "电梯", "台灯", "椅子", "狗"
        };
        var english = new[]
        {
            "the fridge", "the cockroach", "the microwave", "the toaster",
            "the sandwich", "the purple chicken", "the ramen",
            "the vending machine", "the moon", "the socks", "the elevator",
            "the lamp", "the chair", "the dog"
        };
        var terms = new[]
        {
            new[] { "冰箱", "fridge", "refrigerator" },
            new[] { "蟑螂", "cockroach", "roach" },
            new[] { "微波炉", "microwave" },
            new[] { "烤面包机", "toaster" },
            new[] { "三明治", "sandwich" },
            new[] { "紫色鸡", "purple chicken" },
            new[] { "泡面", "ramen" },
            new[] { "自动售货机", "售货机", "vending machine" },
            new[] { "月亮", "moon" },
            new[] { "袜子", "socks" },
            new[] { "电梯", "elevator" },
            new[] { "台灯", "lamp" },
            new[] { "椅子", "chair" },
            new[] { "我的狗", "the dog", "my dog" }
        };

        var lower = source.ToLowerInvariant();
        var bestIndex = -1;
        var bestHistory = -1;
        var bestPosition = int.MaxValue;
        for (var index = 0; index < keys.Length; index++)
        {
            var position = int.MaxValue;
            foreach (var term in terms[index])
            {
                var found = lower.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (found >= 0) position = Mathf.Min(position, found);
            }
            if (position == int.MaxValue) continue;
            lyricMotifHistory.TryGetValue(keys[index], out var history);
            // Prefer an established running gag. For equally new motifs, use
            // the first concrete object that appears in the player's lyrics.
            if (history < bestHistory || history == bestHistory && position >= bestPosition)
                continue;
            bestIndex = index;
            bestHistory = history;
            bestPosition = position;
        }
        if (bestIndex < 0) return;

        currentReleaseMotif = keys[bestIndex];
        currentReleaseMotifChinese = chinese[bestIndex];
        currentReleaseMotifEnglish = english[bestIndex];
        currentReleaseMotifCount = bestHistory + 1;
        lyricMotifHistory[currentReleaseMotif] = currentReleaseMotifCount;
        playerStyleWeirdness = Mathf.Clamp(playerStyleWeirdness + 20, 0, 100);
    }

    private string CurrentReleaseMotifLabel()
    {
        return UsesEnglishContent()
            ? currentReleaseMotifEnglish : currentReleaseMotifChinese;
    }

    private string ReleaseMotifPromptEvidence()
    {
        if (string.IsNullOrWhiteSpace(currentReleaseMotif))
            return UsesEnglishContent()
                ? "No recurring concrete-object motif detected."
                : "本次没有检测到可复用的具体物件梗。";
        var motif = CurrentReleaseMotifLabel();
        return UsesEnglishContent()
            ? $"Recurring lyric motif: {motif}; career appearance #{currentReleaseMotifCount}; " +
              $"hidden player-style weirdness {playerStyleWeirdness}/100."
            : $"歌词内部梗：{motif}；生涯第{currentReleaseMotifCount}次出现；" +
              $"隐藏玩家风格抽象度 {playerStyleWeirdness}/100。";
    }

    // Keep a parameterless entry point for editor tooling and saved test
    // fixtures. Production UI paths use the caller-aware wrapper below.
    private void BeginReleaseComments() =>
        BeginReleaseCommentsInternal(false, "DirectCall");

    private void BeginReleaseCommentsFromCaller(
        [CallerMemberName] string lifecycleSource = "") =>
        BeginReleaseCommentsInternal(false, lifecycleSource);

    private void RebuildReleaseCommentsForLanguageChange(
        [CallerMemberName] string lifecycleSource = "") =>
        BeginReleaseCommentsInternal(true, lifecycleSource);

    private void BeginReleaseCommentsInternal(bool forceRebuild,
        string lifecycleSource)
    {
        if (lastReleaseCommentBeginFrame == Time.frameCount &&
            lastReleaseCommentBeginReleaseCount == releaseCount)
        {
            Debug.LogError("Duplicate BeginReleaseComments call blocked. " +
                           $"ReleaseCount={releaseCount} " +
                           $"Frame={Time.frameCount} " +
                           $"FirstSource={lastReleaseCommentBeginSource} " +
                           $"DuplicateSource={lifecycleSource}");
            return;
        }
        if (!forceRebuild &&
            initializedReleaseCommentReleaseCount == releaseCount)
        {
            Debug.LogError("Duplicate release-comment lifecycle blocked. " +
                           $"ReleaseCount={releaseCount} " +
                           $"ExistingPlanInstanceId={activeReleaseDiscussionPlanInstanceId} " +
                           $"FirstSource={lastReleaseCommentBeginSource} " +
                           $"DuplicateSource={lifecycleSource}");
            return;
        }
        lastReleaseCommentBeginFrame = Time.frameCount;
        lastReleaseCommentBeginReleaseCount = releaseCount;
        lastReleaseCommentBeginSource = lifecycleSource ?? "";
        initializedReleaseCommentReleaseCount = releaseCount;
        releaseGeneration++;
        releaseDiscussionPlanSequence++;
        activeReleaseDiscussionPlanInstanceId =
            $"{CurrentReleaseTraceId()}-plan-{releaseDiscussionPlanSequence:0000}";
        activeReleaseCommentLifecycleSource = lifecycleSource ?? "";
        activeReleaseDiscussionPlanBuildCount = 0;
        activeReleaseAudiencePerceptionBuildCount = 0;
        activeReleaseAudiencePerception = null;
        activeReleaseDiscussionProfile = null;
        activeReleaseDiscussionPlan.Clear();
        activeReleaseGradeOverlayPlan = null;
        releaseDiscussionReactionCursor = 0;
        pendingAiDiscussionComments.Clear();
        liveComments.Clear();
        liveCommentAuthors.Clear();
        liveCommentPersonas.Clear();
        liveCommentReplies.Clear();
        liveCommentTraces.Clear();
        occupiedDiscussionFamilies.Clear();
        releaseQuestionStyleCount = 0;
        releaseCommentFirstVisible = 0;
        releaseDesktopCommentAutoScrollPending = false;
        var takeKind = AnalyzeVocalTake(out _, out _);
        releaseCommentTarget = TargetReleaseCommentCount();
        // A published master owns one immutable internet reaction snapshot.
        // If present, use it verbatim instead of rerolling authored/AI pools.
        if (TryPopulateChaosReactionComments()) return;
        TraceReleaseCommentHeader();
        // A FEAT release should open with the collaborator's response. Adding
        // it before ordinary topic discussion keeps the final feed at the
        // requested target instead of silently appending a hidden extra post.
        if (producerCollabReleased)
        {
            AddReleaseComment("@808archive", CommentPersona.RapHead,
                ProducerFeatReleaseCommentText(),
                false, SpecialEventTrace("ProducerFeat", "feat",
                    "BeginReleaseComments"));
        }
        // Authored event reactions keep the highest priority. Ordinary posts
        // are planned later from one shared discussion profile; there is no
        // longer a Beat/Vocal/Lyrics/Fan/Hater coverage pass.
        AddMixCultureReleaseComments();
        AddReleaseSignatureComments(takeKind);
        AddReleaseHistoryComments(takeKind);
        activeReleaseAudiencePerception = BuildReleaseAudiencePerceptionOnce(
            takeKind,
            ReleaseLyricEvidenceAvailableForComments(takeKind),
            UsesEnglishContent());

        // Viral spread is an event response rather than an ordinary reaction, so
        // it stays ahead of topic-driven discussion in both AI modes.
        if (releaseMemeViral)
        {
            var firstMemeComment = UnityEngine.Random.Range(0, MemeSpreadComments.Length);
            var secondMemeComment = (firstMemeComment +
                                     UnityEngine.Random.Range(1, MemeSpreadComments.Length)) %
                                    MemeSpreadComments.Length;
            if (liveComments.Count < releaseCommentTarget)
                AddReleaseComment("@nightbus.mp3", CommentPersona.Fan,
                    UsesEnglishContent()
                        ? MemeSpreadComments[firstMemeComment]
                        : MemeSpreadCommentsChinese[firstMemeComment], false,
                    SpecialEventTrace("MemeSpread", "meme",
                        "MemeSpreadComments"));
            if (liveComments.Count < releaseCommentTarget)
                AddReleaseComment("@skipbutton", CommentPersona.Hater,
                    UsesEnglishContent()
                        ? MemeSpreadComments[secondMemeComment]
                        : MemeSpreadCommentsChinese[secondMemeComment], false,
                    SpecialEventTrace("MemeSpread", "meme",
                        "MemeSpreadComments"));
        }

        // Ordinary forum posts are complete, authored listener reactions.
        // Perception changes tag weights only; it is never rendered into an
        // explanatory sentence and ordinary posts never depend on local AI.
        releaseAiCommentSlots = 0;
        pendingAiDiscussionComments.Clear();
        AddListenerReactionComments(Mathf.Max(0,
            releaseCommentTarget - liveComments.Count));
        commentsScroll = Vector2.zero;

        if (!localAiEnabled || !releaseBossReviewUsesAi)
        {
            aiGenerating = false;
            aiCommentStatus = $"评论区已加载 {liveComments.Count} 条";
            return;
        }
        aiGenerating = true;
        aiCommentStatus = "老板正在整理反馈……";
        StartCoroutine(GenerateAiComments(releaseGeneration));
    }

    private int TargetReleaseCommentCount()
    {
        var fanBonus = fans >= 1000 ? 5 :
            fans >= 400 ? 4 :
            fans >= 150 ? 3 :
            fans >= 60 ? 3 :
            fans >= 25 ? 2 :
            fans >= 10 ? 1 : 0;
        var gradeBonus = ReleaseGrade() == "S" ? 3 :
            ReleaseGrade() == "A" ? 2 :
            ReleaseGrade() == "B" ? 1 :
            ReleaseGrade() == "D" ? -1 : 0;
        var chartBonus = undergroundChartRank > 0 && undergroundChartRank <= 10 ? 5 :
            undergroundChartRank > 0 && undergroundChartRank <= 25 ? 4 :
            undergroundChartRank > 0 && undergroundChartRank <= 40 ? 2 :
            undergroundChartRank > 0 ? 1 : 0;
        var controversyBonus = Mathf.Clamp(
            Mathf.RoundToInt(releaseControversyScore / 24f), 0, 4);
        var memeBonus = releaseMemeViral ? 2 : 0;
        return Mathf.Clamp(6 + fanBonus + gradeBonus + chartBonus +
                           controversyBonus + memeBonus +
                           UnityEngine.Random.Range(-1, 2), 6, 12);
    }

    private float ReleasePraiseChance()
    {
        var baseChance = ReleaseGrade() == "S" ? .75f :
            ReleaseGrade() == "A" ? .65f :
            ReleaseGrade() == "B" ? .45f :
            ReleaseGrade() == "C" ? .25f : .10f;
        var fanBoost = Mathf.Clamp(
            Mathf.Log10(Mathf.Max(1f, fans) / 3f) * .10f, 0f, .22f);
        return Mathf.Clamp(baseChance + fanBoost, .08f, .90f);
    }

    [Obsolete("Legacy complete-sentence pool. Ordinary release comments must use DiscussionTopic.", true)]
    private void AddOfflinePersonaComment(VocalTakeKind takeKind, int sequence)
    {
        var persona = NextOfflineCommentPersona(sequence);
        var author = PickCommentAuthor(persona, sequence);
        AddReleaseComment(author, persona,
            BuildStructuredPersonaFallback(author, persona, takeKind, sequence));
    }

    private void AddReleaseSignatureComments(VocalTakeKind takeKind)
    {
        if (IsDisastrousVocalPerformance(takeKind))
            AddDisastrousVocalComments();
        // D-grade signature lines now live in the grade overlay pool. They
        // consume that plan's roast budget instead of being three extra posts
        // inserted before the ordinary discussion.
    }

    private void AddReleaseHistoryComments(VocalTakeKind takeKind)
    {
        if (liveComments.Count >= releaseCommentTarget ||
            !ReleaseLyricEvidenceAvailableForComments(takeKind) ||
            string.IsNullOrWhiteSpace(currentReleaseMotif) ||
            currentReleaseMotifCount < 2)
            return;
        AddReleaseComment("@basementangel", CommentPersona.Fan,
            BuildRecurringMotifReaction(), false,
            SpecialEventTrace("RecurringMotif", "lyrics",
                "BuildRecurringMotifReaction"));
    }

    private DiscussionProfile activeReleaseDiscussionProfile;
    private AudiencePerception activeReleaseAudiencePerception;
    private List<CommentReaction> activeReleaseDiscussionPlan =
        new List<CommentReaction>();
    private GradeOverlayPlan activeReleaseGradeOverlayPlan;
    private List<GradeCommentEntry> releaseGradeCommentPool;
    private bool releaseGradeCommentPoolLoadAttempted;
    private readonly Queue<bool> recentMixCollisionMainTopics =
        new Queue<bool>();
    private int lastRecordedMixCollisionReleaseCount = -1;
    private int releaseDiscussionPlanSequence;
    private int lastReleaseCommentBeginFrame = -1;
    private int lastReleaseCommentBeginReleaseCount = -1;
    private int initializedReleaseCommentReleaseCount = -1;
    private string lastReleaseCommentBeginSource = "";
    private string activeReleaseDiscussionPlanInstanceId = "";
    private string activeReleaseCommentLifecycleSource = "";
    private int activeReleaseDiscussionPlanBuildCount;
    private int activeReleaseAudiencePerceptionBuildCount;
    private int releaseDiscussionReactionCursor;
    private List<PlannedAudienceComment> pendingAiDiscussionComments =
        new List<PlannedAudienceComment>();
    private List<DiscussionCommentSkeleton> discussionSkeletonCache;
    private bool discussionSkeletonLoadAttempted;
    private List<ReleaseListenerSkeleton> listenerSkeletonV2Cache;
    private bool listenerSkeletonV2LoadAttempted;
    private int releaseQuestionStyleCount;

    private AudiencePerception BuildReleaseAudiencePerceptionOnce(
        VocalTakeKind takeKind, bool lyricEvidenceAllowed, bool englishMode)
    {
        activeReleaseAudiencePerceptionBuildCount++;
        if (activeReleaseAudiencePerceptionBuildCount > 1)
        {
            Debug.LogError("Duplicate audience-perception build blocked. " +
                           $"ReleaseId={CurrentReleaseTraceId()} " +
                           $"PlanInstanceId={activeReleaseDiscussionPlanInstanceId} " +
                           $"BuildCount={activeReleaseAudiencePerceptionBuildCount}");
            return activeReleaseAudiencePerception;
        }
        return BuildAudiencePerception(takeKind, lyricEvidenceAllowed,
            englishMode);
    }

    private void PrepareReleaseDiscussion(AudiencePerception perception,
        VocalTakeKind takeKind)
    {
        activeReleaseDiscussionPlanBuildCount++;
        if (activeReleaseDiscussionPlanBuildCount > 1)
        {
            Debug.LogError("Duplicate discussion-plan build blocked. " +
                           $"ReleaseId={CurrentReleaseTraceId()} " +
                           $"PlanInstanceId={activeReleaseDiscussionPlanInstanceId} " +
                           $"BuildCount={activeReleaseDiscussionPlanBuildCount}");
            return;
        }
        pendingAiDiscussionComments.Clear();
        var lyricEvidenceAllowed =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        var lyricAnchor = lyricEvidenceAllowed
            ? SelectReleaseLyricAnchor(ReleaseLyricCommentText) : "";
        var facts = BuildAudienceCommentableFacts(takeKind,
            lyricEvidenceAllowed, ReleaseLyricCommentText,
            UsesEnglishContent());
        var context = facts.FirstOrDefault(item =>
            !item.StartsWith("一句容易记住", StringComparison.Ordinal) &&
            !item.StartsWith("One memorable line", StringComparison.Ordinal)) ?? "";
        activeReleaseDiscussionProfile = DiscussionTopicPolicy.Build(
            perception, lyricAnchor, context, lyricEvidenceAllowed);
        ApplyOccupiedDiscussionFamilies(activeReleaseDiscussionProfile);
        ApplyRecentMixCollisionPriority(activeReleaseDiscussionProfile);
        var key = activeReleaseDiscussionProfile == null
            ? "ordinary"
            : string.Join("|", activeReleaseDiscussionProfile.topics.Select(
                item => item.id + ":" + item.subject));
        var seed = releaseGeneration * 397 ^ releaseCount * 131 ^
                   briefIndex * 17 ^ StableCommentSeed(key);
        var ordinaryCommentCount = Mathf.Max(0,
            releaseCommentTarget - liveComments.Count);
        activeReleaseDiscussionPlan = DiscussionTopicPolicy.Plan(
            ordinaryCommentCount, activeReleaseDiscussionProfile, seed);
        RecordMixCollisionMainTopic(activeReleaseDiscussionProfile);
        ApplyGradeCommentOverlay(lyricEvidenceAllowed, seed);
        ValidateReleaseSentimentDistribution(lyricEvidenceAllowed, seed + 97);
        StableShuffleReleaseDiscussionPlan(seed + 193);
        foreach (var reaction in activeReleaseDiscussionPlan)
            reaction.planInstanceId = activeReleaseDiscussionPlanInstanceId;
        releaseDiscussionReactionCursor = 0;
        TraceGradeOverlayPlan();
        TraceMixCollisionDebug(null, "");
        TraceReleaseDiscussionPlan();
    }

    private void ApplyRecentMixCollisionPriority(DiscussionProfile profile)
    {
        if (profile?.topics == null || profile.topics.Count < 2 ||
            recentMixCollisionMainTopics.Count(value => value) < 2)
            return;
        var collision = profile.topics.FirstOrDefault(topic =>
            topic != null && topic.kind == DiscussionTopicKind.MixCollision);
        if (collision == null) return;
        var strongestOther = profile.topics.Where(topic => topic != null &&
                topic != collision).Select(topic => topic.importance)
            .DefaultIfEmpty(0f).Max();
        if (collision.importance >= strongestOther + .15f) return;
        collision.importance *= .55f;
        collision.salience *= .55f;
        collision.triggerReason = AppendTraceReason(collision.triggerReason,
            "Priority reduced: MixCollision was the main topic in at least two of the previous three releases and was not 0.15 stronger than another topic");
        profile.topics = profile.topics
            .OrderByDescending(topic => topic.importance).ToList();
    }

    private void RecordMixCollisionMainTopic(DiscussionProfile profile)
    {
        if (lastRecordedMixCollisionReleaseCount == releaseCount) return;
        lastRecordedMixCollisionReleaseCount = releaseCount;
        recentMixCollisionMainTopics.Enqueue(profile?.MainTopic?.kind ==
                                              DiscussionTopicKind.MixCollision);
        while (recentMixCollisionMainTopics.Count > 3)
            recentMixCollisionMainTopics.Dequeue();
    }

    private List<GradeCommentEntry> LoadReleaseGradeCommentPool()
    {
        if (releaseGradeCommentPoolLoadAttempted)
            return releaseGradeCommentPool ?? new List<GradeCommentEntry>();
        releaseGradeCommentPoolLoadAttempted = true;
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        releaseGradeCommentPool = asset == null
            ? new List<GradeCommentEntry>()
            : GradeCommentOverlayPolicy.Parse(asset.text);
        if (releaseGradeCommentPool.Count == 0)
            Debug.LogWarning("Release grade comment pool CSV is missing or empty.");
        return releaseGradeCommentPool;
    }

    private ReleaseEvidence CurrentReleaseCommentEvidence(
        bool lyricEvidenceAllowed)
    {
        return new ReleaseEvidence
        {
            hasAudibleVocal = activeReleaseDiscussionProfile
                ?.hasAudibleVocal == true,
            hasReliableLyrics = lyricEvidenceAllowed,
            hasBeat = activeReleaseDiscussionProfile?.hasBeat == true,
            hasMixCollision = activeReleaseDiscussionProfile?.topics?.Any(
                topic => topic != null &&
                         topic.kind == DiscussionTopicKind.MixCollision) == true
        };
    }

    private void ApplyGradeCommentOverlay(bool lyricEvidenceAllowed, int seed)
    {
        var grade = ReleaseGrade();
        activeReleaseGradeOverlayPlan =
            GradeCommentOverlayPolicy.BuildGradeOverlayPlan(grade,
                releaseCommentTarget, liveComments.Count,
                activeReleaseDiscussionProfile?.topics?.Count ?? 0);
        if (activeReleaseGradeOverlayPlan.targetCount <= 0 ||
            activeReleaseDiscussionPlan.Count == 0)
            return;

        var pool = LoadReleaseGradeCommentPool();
        var evidence = CurrentReleaseCommentEvidence(lyricEvidenceAllowed);
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var freeIndices = activeReleaseDiscussionPlan
            .Select((reaction, index) => new { reaction, index })
            .Where(item => item.reaction.freeListenerReaction)
            .Select(item => item.index).ToList();
        var topicIndices = activeReleaseDiscussionPlan
            .Select((reaction, index) => new { reaction, index })
            .Where(item => !item.reaction.freeListenerReaction &&
                           item.reaction.topic != null)
            .Select(item => item.index).ToList();
        // Keep one real FreeListener and two real topic slots whenever the
        // available comment count supports that composition.
        var candidates = freeIndices.Take(Math.Max(0, freeIndices.Count - 1))
            .Concat(topicIndices.Take(Math.Max(0, topicIndices.Count - 2)))
            .ToList();
        if (candidates.Count < activeReleaseGradeOverlayPlan.targetCount)
            candidates.AddRange(freeIndices.Concat(topicIndices)
                .Where(index => !candidates.Contains(index)));

        var signatureRoastsUsed = 0;
        for (var sentimentIndex = 0;
             sentimentIndex < activeReleaseGradeOverlayPlan.plannedSentiments.Count &&
             candidates.Count > 0; sentimentIndex++)
        {
            var desired = activeReleaseGradeOverlayPlan
                .plannedSentiments[sentimentIndex];
            var bestIndex = -1;
            GradeCommentEntry bestEntry = null;
            var bestCompatibility = -1;
            foreach (var candidateIndex in candidates)
            {
                var reaction = activeReleaseDiscussionPlan[candidateIndex];
                var topicKind = reaction.topic?.kind.ToString() ?? "Any";
                var sentimentPool = pool.Where(entry =>
                    entry.sentiment == desired);
                IEnumerable<GradeCommentEntry> source = sentimentPool;
                var preferredSignature = false;
                if (desired == GradeCommentSentiment.Roast &&
                    signatureRoastsUsed < activeReleaseGradeOverlayPlan
                        .signatureRoastBudget)
                {
                    var signature = source.Where(entry => entry.id != null &&
                        entry.id.StartsWith("d_signature_",
                            StringComparison.OrdinalIgnoreCase)).ToList();
                    if (signature.Count > 0)
                    {
                        source = signature;
                        preferredSignature = true;
                    }
                }
                var entry = GradeCommentOverlayPolicy.Select(source, grade,
                    desired, topicKind, reaction.identity.ToString(),
                    grade == "D" ? .82f : .55f, evidence,
                    seed + sentimentIndex * 43 + candidateIndex * 17,
                    usedIds);
                // A vocal-specific signature can be invalid for an
                // instrumental release. Keep the roast slot alive with a
                // fact-safe ordinary entry instead of silently losing it.
                if (entry == null && preferredSignature)
                    entry = GradeCommentOverlayPolicy.Select(sentimentPool,
                        grade, desired, topicKind,
                        reaction.identity.ToString(), .82f, evidence,
                        seed + sentimentIndex * 43 + candidateIndex * 17,
                        usedIds);
                if (entry == null) continue;
                var compatibility = GradeCommentOverlayPolicy
                    .TopicCompatibility(entry, topicKind) == "Exact" ? 2 :
                    reaction.freeListenerReaction ? 1 : 0;
                if (compatibility <= bestCompatibility) continue;
                bestCompatibility = compatibility;
                bestIndex = candidateIndex;
                bestEntry = entry;
            }
            if (bestIndex < 0 || bestEntry == null) continue;
            ApplyGradeEntry(activeReleaseDiscussionPlan[bestIndex], bestEntry,
                evidence);
            usedIds.Add(bestEntry.id);
            if (bestEntry.id.StartsWith("d_signature_",
                    StringComparison.OrdinalIgnoreCase))
                signatureRoastsUsed++;
            candidates.Remove(bestIndex);
        }
    }

    private static void ApplyGradeEntry(CommentReaction reaction,
        GradeCommentEntry entry, ReleaseEvidence evidence)
    {
        reaction.gradeOverlay = true;
        reaction.freeListenerReaction = false;
        reaction.gradeComment = entry;
        reaction.hasPlannedGradeSentiment = true;
        reaction.gradeSentiment = entry.sentiment;
        reaction.gradeTopicCompatibility = GradeCommentOverlayPolicy
            .TopicCompatibility(entry, reaction.topic?.kind.ToString() ?? "Any");
        reaction.gradeFactValidation = GradeCommentOverlayPolicy
            .IsGradeCommentFactuallyAllowed(entry, evidence);
        reaction.signatureRoast = entry.id != null &&
            entry.id.StartsWith("d_signature_",
                StringComparison.OrdinalIgnoreCase);
        ListenerIdentityId identity;
        if (Enum.TryParse(entry.persona, true, out identity))
        {
            reaction.identity = identity;
            reaction.personality = identity.ToString();
        }
        reaction.reactionType = GradeOverlayReactionType(entry.reactionType,
            entry.sentiment);
        reaction.perspective = GradeOverlayPerspective(entry.reactionType,
            entry.sentiment);
        reaction.style = entry.reactionType;
        reaction.metaphorAllowed = false;
    }

    private static ReactionType GradeOverlayReactionType(string reaction,
        GradeCommentSentiment sentiment)
    {
        if (string.Equals(reaction, "Confused",
                StringComparison.OrdinalIgnoreCase))
            return ReactionType.Confused;
        if (string.Equals(reaction, "Roast",
                StringComparison.OrdinalIgnoreCase))
            return ReactionType.Funny;
        if (string.Equals(reaction, "Critical",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(reaction, "Skip", StringComparison.OrdinalIgnoreCase) ||
            GradeCommentOverlayPolicy.IsNegativeLike(sentiment))
            return ReactionType.Critical;
        if (string.Equals(reaction, "Replay",
                StringComparison.OrdinalIgnoreCase))
            return ReactionType.Emotional;
        return ReactionType.Curious;
    }

    private static DiscussionStance GradeOverlayPerspective(string reaction,
        GradeCommentSentiment sentiment)
    {
        if (string.Equals(reaction, "Replay", StringComparison.OrdinalIgnoreCase))
            return DiscussionStance.Replays;
        if (string.Equals(reaction, "Defend", StringComparison.OrdinalIgnoreCase))
            return DiscussionStance.Defends;
        if (string.Equals(reaction, "Confused", StringComparison.OrdinalIgnoreCase))
            return DiscussionStance.Questions;
        if (GradeCommentOverlayPolicy.IsNegativeLike(sentiment))
            return DiscussionStance.Disagrees;
        return DiscussionStance.Observes;
    }

    private void ValidateReleaseSentimentDistribution(
        bool lyricEvidenceAllowed, int seed)
    {
        var grade = ReleaseGrade();
        if (grade != "C" && grade != "D") return;
        var budget = GradeCommentOverlayPolicy.BuildSentimentBudget(grade,
            releaseCommentTarget);
        var specialNegative = liveCommentTraces.Count(trace =>
            trace != null && (trace.eventName == "VocalDisaster" ||
                              trace.eventName == "DGradeRoast"));
        var specialPositive = liveCommentTraces.Count(trace =>
            trace != null && (trace.eventName == "ProducerFeat" ||
                              trace.eventName == "RecurringMotif"));
        var negative = specialNegative + activeReleaseDiscussionPlan.Count(
            reaction => GradeCommentOverlayPolicy.IsNegativeLike(
                GradeCommentOverlayPolicy.InferSentiment(reaction)));
        var positive = specialPositive + activeReleaseDiscussionPlan.Count(
            reaction => GradeCommentOverlayPolicy.IsPositiveLike(
                GradeCommentOverlayPolicy.InferSentiment(reaction)));

        // First retune generic FreeListener intent. Its renderer owns a
        // grade-aware text pool, so this does not overwrite a finished string.
        foreach (var reaction in activeReleaseDiscussionPlan.Where(item =>
                     item.freeListenerReaction).ToList())
        {
            if (negative >= budget.negative) break;
            reaction.hasPlannedGradeSentiment = true;
            reaction.gradeSentiment = GradeCommentSentiment.Negative;
            reaction.perspective = DiscussionStance.Disagrees;
            reaction.reactionType = ReactionType.Critical;
            negative++;
        }
        // If the total still misses its floor, use a critical perspective on
        // an existing topic. The topic object and evidence remain untouched.
        foreach (var reaction in activeReleaseDiscussionPlan.Where(item =>
                     !item.gradeOverlay && !item.freeListenerReaction &&
                     !GradeCommentOverlayPolicy.IsNegativeLike(
                         GradeCommentOverlayPolicy.InferSentiment(item))))
        {
            if (negative >= budget.negative) break;
            if (GradeCommentOverlayPolicy.IsPositiveLike(
                    GradeCommentOverlayPolicy.InferSentiment(reaction)))
                positive--;
            reaction.hasPlannedGradeSentiment = true;
            reaction.gradeSentiment = GradeCommentSentiment.Negative;
            reaction.perspective = DiscussionStance.Disagrees;
            reaction.reactionType = ReactionType.Critical;
            reaction.style = "critical response to the existing topic";
            negative++;
        }
        if (grade == "D")
        {
            foreach (var reaction in activeReleaseDiscussionPlan.Where(item =>
                         !item.gradeOverlay &&
                         GradeCommentOverlayPolicy.IsPositiveLike(
                             GradeCommentOverlayPolicy.InferSentiment(item))))
            {
                if (positive <= budget.positive) break;
                reaction.hasPlannedGradeSentiment = true;
                reaction.gradeSentiment = GradeCommentSentiment.Confused;
                reaction.perspective = DiscussionStance.Questions;
                reaction.reactionType = ReactionType.Confused;
                positive--;
            }
            // A positive SpecialEvent may already consume D's small positive
            // allowance. Retune only the excess overlay slots at plan time;
            // keep their existing topic and re-run the same fact gate.
            var evidence = CurrentReleaseCommentEvidence(lyricEvidenceAllowed);
            foreach (var reaction in activeReleaseDiscussionPlan.Where(item =>
                         item.gradeOverlay &&
                         GradeCommentOverlayPolicy.IsPositiveLike(
                             GradeCommentOverlayPolicy.InferSentiment(item))))
            {
                if (positive <= budget.positive) break;
                var replacement = GradeCommentOverlayPolicy.Select(
                    LoadReleaseGradeCommentPool().Where(entry =>
                        entry.sentiment == GradeCommentSentiment.Confused),
                    grade, GradeCommentSentiment.Confused,
                    reaction.topic?.kind.ToString() ?? "Any",
                    reaction.identity.ToString(), .72f, evidence,
                    seed + positive * 29);
                if (replacement == null) continue;
                ApplyGradeEntry(reaction, replacement, evidence);
                positive--;
            }
        }
    }

    private void StableShuffleReleaseDiscussionPlan(int seed)
    {
        var random = new System.Random(seed);
        for (var index = activeReleaseDiscussionPlan.Count - 1;
             index > 0; index--)
        {
            var swap = random.Next(index + 1);
            var temporary = activeReleaseDiscussionPlan[index];
            activeReleaseDiscussionPlan[index] =
                activeReleaseDiscussionPlan[swap];
            activeReleaseDiscussionPlan[swap] = temporary;
        }
        // Repair only three-in-a-row sentiment runs; the shuffle otherwise
        // stays stable for this release seed.
        for (var index = 2; index < activeReleaseDiscussionPlan.Count; index++)
        {
            var sentiment = GradeCommentOverlayPolicy.InferSentiment(
                activeReleaseDiscussionPlan[index]);
            if (sentiment != GradeCommentOverlayPolicy.InferSentiment(
                    activeReleaseDiscussionPlan[index - 1]) ||
                sentiment != GradeCommentOverlayPolicy.InferSentiment(
                    activeReleaseDiscussionPlan[index - 2]))
                continue;
            var replacement = activeReleaseDiscussionPlan.FindIndex(index + 1,
                item => GradeCommentOverlayPolicy.InferSentiment(item) !=
                        sentiment);
            if (replacement < 0) continue;
            var temporary = activeReleaseDiscussionPlan[index];
            activeReleaseDiscussionPlan[index] =
                activeReleaseDiscussionPlan[replacement];
            activeReleaseDiscussionPlan[replacement] = temporary;
        }
    }

    private void ApplyOccupiedDiscussionFamilies(DiscussionProfile profile)
    {
        if (profile?.topics == null || profile.topics.Count < 2 ||
            occupiedDiscussionFamilies.Count == 0)
            return;
        var strongest = profile.MainTopic;
        foreach (var topic in profile.topics)
        {
            if (topic == strongest ||
                !DiscussionFamilyIsOccupied(
                    DiscussionFamilyForTopic(topic)))
                continue;
            topic.importance *= .55f;
            topic.salience *= .55f;
        }
        profile.topics = profile.topics
            .OrderByDescending(topic => topic.importance).ToList();
    }

    private static string DiscussionFamilyForTopic(DiscussionTopic topic)
    {
        if (topic == null) return "reaction";
        switch (topic.kind)
        {
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "lyrics";
            case DiscussionTopicKind.VocalMoment: return "vocal";
            case DiscussionTopicKind.Hook: return "hook";
            case DiscussionTopicKind.BassImpact: return "bass";
            case DiscussionTopicKind.MixCollision: return "mix";
            case DiscussionTopicKind.OverCompressed: return "compression";
            case DiscussionTopicKind.Chaos: return "chaos";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment: return "weird_sound";
            case DiscussionTopicKind.Groove: return "groove";
            default: return "emotion";
        }
    }

    private bool DiscussionFamilyIsOccupied(string family) =>
        occupiedDiscussionFamilies.Contains(family) ||
        string.Equals(family, "vocal", StringComparison.OrdinalIgnoreCase) &&
        occupiedDiscussionFamilies.Contains("vocal_disaster");

    private void AddTopicDrivenOfflineComments(VocalTakeKind takeKind,
        int count)
    {
        foreach (var slot in TakeNextDiscussionComments(count))
        {
            var outcome = BuildDiscussionSkeletonFallback(slot, takeKind);
            var comment = outcome.text;
            if (slot.reactionPlan != null)
                slot.reactionPlan.text = comment;
            // Speech frames are reusable; their topic evidence is release-
            // specific. Only suppress duplicates inside the current thread.
            AddReleaseComment(slot.author, slot.persona, comment, true,
                outcome.trace);
        }
    }

    private void AddListenerReactionComments(int count)
    {
        if (count <= 0) return;
        var seed = releaseGeneration * 397 ^ releaseCount * 131 ^
                   briefIndex * 17 ^ StableCommentSeed(CurrentReleaseTraceId());
        var reactions = ListenerReactionCommentPolicy.Generate(count,
            activeReleaseAudiencePerception, ReleaseGrade(),
            UsesEnglishContent(), seed);
        var reserved = new HashSet<string>(liveCommentAuthors,
            StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < reactions.Count; index++)
        {
            var reaction = reactions[index];
            var author = PickPlannedAudienceAuthor("", reserved,
                seed + index * 31, reaction.identity,
                reaction.reactionType);
            reserved.Add(author);
            if (!TryGetCommentPersona(author, out var persona))
                persona = ListenerReactionPersona(reaction.identity);
            var sentiment = ListenerReactionCommentPolicy.IsPositiveTag(
                    reaction.listenerReactionTag)
                ? "Positive"
                : ListenerReactionCommentPolicy.IsNegativeTag(
                    reaction.listenerReactionTag)
                    ? "Negative" : "Neutral";
            var trace = new ReleaseCommentTrace
            {
                planInstanceId = activeReleaseDiscussionPlanInstanceId,
                sourceType = ReleaseCommentSourceType.ListenerReaction,
                sourceMethod = "ListenerReactionCommentPolicy.Generate",
                chosenAccount = author,
                identity = reaction.identity.ToString(),
                reactionType = reaction.reactionType.ToString(),
                reactionTag = reaction.listenerReactionTag.ToString(),
                reactionPoolId = reaction.reactionPoolId,
                reactionFamily = reaction.reactionFamily,
                reactionWeight = reaction.reactionWeight,
                contrarianReaction = reaction.contrarianReaction,
                occupiedFamily = reaction.reactionFamily,
                templateId = reaction.reactionPoolId,
                templateSource = "Data/listener_reaction_comments.csv",
                rawTemplate = reaction.text,
                filledText = reaction.text,
                gradeSentiment = sentiment,
                aiUsed = false,
                aiFailed = false
            };
            AddReleaseComment(author, persona, reaction.text, true, trace);
        }
    }

    private static CommentPersona ListenerReactionPersona(
        ListenerIdentityId identity)
    {
        switch (identity)
        {
            case ListenerIdentityId.LoyalFan:
            case ListenerIdentityId.HookLooper:
            case ListenerIdentityId.LyricResonator:
            case ListenerIdentityId.LateNightListener:
                return CommentPersona.Fan;
            case ListenerIdentityId.Skeptic:
                return CommentPersona.Hater;
            case ListenerIdentityId.Producer:
            case ListenerIdentityId.FlowWatcher:
            case ListenerIdentityId.BarReader:
                return CommentPersona.RapHead;
            default:
                return CommentPersona.Casual;
        }
    }

    private List<PlannedAudienceComment> TakeNextDiscussionComments(int count)
    {
        count = Mathf.Max(0, count);
        if (activeReleaseDiscussionPlan == null ||
            activeReleaseDiscussionPlan.Count == 0 || count == 0)
            return new List<PlannedAudienceComment>();
        var available = Mathf.Min(count,
            activeReleaseDiscussionPlan.Count - releaseDiscussionReactionCursor);
        if (available <= 0) return new List<PlannedAudienceComment>();
        var reactions = activeReleaseDiscussionPlan
            .Skip(releaseDiscussionReactionCursor).Take(available).ToList();
        var start = releaseDiscussionReactionCursor;
        releaseDiscussionReactionCursor += available;
        return BuildPlannedAudienceComments(reactions, start);
    }

    private List<DiscussionCommentSkeleton> LoadDiscussionSkeletons()
    {
        if (discussionSkeletonLoadAttempted)
            return discussionSkeletonCache ??
                   new List<DiscussionCommentSkeleton>();
        discussionSkeletonLoadAttempted = true;
        var asset = Resources.Load<TextAsset>(
            "Data/discussion_comment_skeletons");
        discussionSkeletonCache = asset == null
            ? new List<DiscussionCommentSkeleton>()
            : DiscussionCommentSkeletonPolicy.Parse(asset.text);
        if (discussionSkeletonCache.Count == 0)
            Debug.LogWarning("Discussion comment skeleton CSV is missing or empty.");
        return discussionSkeletonCache;
    }

    private List<ReleaseListenerSkeleton> LoadListenerSkeletonsV2()
    {
        if (listenerSkeletonV2LoadAttempted)
            return listenerSkeletonV2Cache ??
                   new List<ReleaseListenerSkeleton>();
        listenerSkeletonV2LoadAttempted = true;
        var asset = Resources.Load<TextAsset>(
            "Data/discussion_comment_skeletons_v2");
        listenerSkeletonV2Cache = asset == null
            ? new List<ReleaseListenerSkeleton>()
            : ReleaseListenerSkeletonPolicy.Parse(asset.text);
        if (listenerSkeletonV2Cache.Count == 0)
            Debug.LogWarning("Listener wording skeleton v2 CSV is missing or empty.");
        return listenerSkeletonV2Cache;
    }

    private sealed class DiscussionRenderOutcome
    {
        public string text;
        public ReleaseCommentTrace trace;
    }

    private DiscussionRenderOutcome BuildDiscussionSkeletonFallback(
        PlannedAudienceComment slot, VocalTakeKind takeKind,
        string fallbackReason = "")
    {
        if (!UsesEnglishContent() &&
            slot?.topic?.kind == DiscussionTopicKind.MissingVocal)
            return BuildMissingVocalReaction(slot, takeKind, fallbackReason);
        if (slot?.reactionPlan?.gradeOverlay == true)
            return BuildGradeOverlayReaction(slot, fallbackReason);
        if (slot?.reactionPlan?.freeListenerReaction == true)
            return BuildFreeListenerReaction(slot,
                releaseGeneration * 79 + StableCommentSeed(slot.id),
                fallbackReason);
        if (slot?.topic == null)
            return new DiscussionRenderOutcome
            {
                text = NaturalDiscussionFallback(null, releaseGeneration),
                trace = new ReleaseCommentTrace
                {
                    planInstanceId = activeReleaseDiscussionPlanInstanceId,
                    sourceType = ReleaseCommentSourceType.DiscussionFallback,
                    fallbackUsed = true,
                    fallbackReason = string.IsNullOrWhiteSpace(fallbackReason)
                        ? "Missing discussion topic" : fallbackReason,
                    templateSource = "NaturalDiscussionFallback",
                    fallbackSource = "NaturalDiscussionFallback"
                }
            };
        var plan = slot.reactionPlan ?? new CommentReaction
        {
            planInstanceId = slot.planInstanceId,
            topicId = slot.topic.id,
            personality = slot.identity.ToString(),
            reactionType = slot.discussionReaction,
            style = slot.commentStyle,
            topic = slot.topic,
            perspective = slot.perspective,
            identity = slot.identity,
            lengthBand = slot.lengthBand,
            observation = slot.observation
        };
        var seed = releaseGeneration * 79 + StableCommentSeed(slot.id);
        if (slot.topic.perceptionFacts != null &&
            slot.topic.perceptionFacts.Count > 0)
        {
            var layered = BuildLayeredListenerWording(slot, plan, seed,
                fallbackReason);
            if (layered != null) return layered;
        }
        var observations = slot.topic.observations ??
                           new List<HumanObservation>();
        if (UsesEnglishContent())
        {
            for (var voiceOffset = 0; voiceOffset < 8; voiceOffset++)
            {
                var observation = observations.Count == 0
                    ? plan.observation
                    : observations[(Math.Max(0,
                        observations.IndexOf(slot.observation)) + voiceOffset) %
                        observations.Count];
                if (ObservationAlreadyUsed(slot.topic.id, observation?.id))
                    continue;
                string voiceTemplateId;
                string voiceRawTemplate;
                var rendered = EnglishInternetVoicePolicy.RenderTopic(
                    slot.englishVoice ?? plan.englishVoice, slot.topic,
                    plan.perspective, observation, seed + voiceOffset * 31,
                    out voiceTemplateId, out voiceRawTemplate);
                if (string.IsNullOrWhiteSpace(rendered) ||
                    ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(
                        rendered, true) ||
                    !EnglishVoiceCandidateMatchesPlan(rendered, slot) ||
                    ReleaseCommentAlreadyUsed(rendered, true))
                    continue;
                plan.observation = observation;
                slot.observation = observation;
                slot.reactionPlan = plan;
                var trace = DiscussionTrace(slot, plan,
                    string.IsNullOrWhiteSpace(fallbackReason)
                        ? ReleaseCommentSourceType.DiscussionSkeleton
                        : ReleaseCommentSourceType.DiscussionFallback,
                    voiceTemplateId, "EnglishInternetVoiceLayer", false,
                    !string.IsNullOrWhiteSpace(fallbackReason), fallbackReason);
                trace.rawTemplate = voiceRawTemplate;
                trace.filledText = rendered;
                trace.humanObservation = observation?.observation ?? "";
                return new DiscussionRenderOutcome
                    { text = rendered, trace = trace };
            }
            // English never falls through to the neutral translated CSV
            // skeletons. If the planned internet-voice variants are exhausted,
            // keep the factual trace but use a behavior-only English fallback.
            var internetFallbackTrace = DiscussionTrace(slot, plan,
                ReleaseCommentSourceType.DiscussionFallback, "",
                "EnglishInternetVoiceLayer", false,
                !string.IsNullOrWhiteSpace(fallbackReason),
                string.IsNullOrWhiteSpace(fallbackReason)
                    ? "No unique English internet-voice rendering"
                    : fallbackReason);
            return new DiscussionRenderOutcome
            {
                text = NaturalDiscussionFallback(internetFallbackTrace,
                    seed + 251),
                trace = internetFallbackTrace
            };
        }
        // A planned perspective is immutable. Rendering may try another fact
        // or speech skeleton, but it must not manufacture stance coverage or
        // turn a casual slot into an extra analyst.
        for (var templateOffset = 0; templateOffset < 4; templateOffset++)
        {
            for (var observationOffset = 0;
                 observationOffset < Math.Max(1, observations.Count);
                 observationOffset++)
            {
                if (observations.Count > 0)
                {
                    var originalIndex = Math.Max(0,
                        observations.IndexOf(slot.observation));
                    plan.observation = observations[(originalIndex +
                        observationOffset) % observations.Count];
                }
                if (ObservationAlreadyUsed(slot.topic.id,
                        plan.observation?.id))
                    continue;
                string templateId;
                string rawTemplate;
                var rendered = DiscussionCommentSkeletonPolicy.Render(
                    LoadDiscussionSkeletons(), plan, UsesEnglishContent(),
                    seed + templateOffset * 37,
                    out templateId, out rawTemplate);
                if (string.IsNullOrWhiteSpace(rendered)) continue;
                var trace = DiscussionTrace(slot, plan,
                    string.IsNullOrWhiteSpace(fallbackReason)
                        ? ReleaseCommentSourceType.DiscussionSkeleton
                        : ReleaseCommentSourceType.DiscussionFallback,
                    templateId, "Data/discussion_comment_skeletons.csv",
                    false, !string.IsNullOrWhiteSpace(fallbackReason),
                    fallbackReason);
                trace.rawTemplate = rawTemplate;
                trace.filledText = rendered;
                trace.humanObservation = HumanObservationForTemplate(
                    trace, rawTemplate);
                if (ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(
                        rendered, UsesEnglishContent()) ||
                    ReleaseCommentAlreadyUsed(rendered, true) ||
                    HasOverlappingDiscussionFact(trace, rendered))
                    continue;
                slot.observation = plan.observation;
                slot.reactionPlan = plan;
                return new DiscussionRenderOutcome
                    { text = rendered, trace = trace };
            }
        }
        if (observations.Count > 0)
        {
            var unusedObservation = observations.FirstOrDefault(observation =>
                observation != null && !ObservationAlreadyUsed(
                    slot.topic.id, observation.id));
            if (unusedObservation != null)
                plan.observation = unusedObservation;
        }
        var fallbackTrace = DiscussionTrace(slot, plan,
            ReleaseCommentSourceType.DiscussionFallback, "",
            "NaturalDiscussionFallback", false,
            !string.IsNullOrWhiteSpace(fallbackReason),
            string.IsNullOrWhiteSpace(fallbackReason)
                ? "No compatible unique observation/skeleton combination"
                : fallbackReason);
        return new DiscussionRenderOutcome
        {
            text = NaturalDiscussionFallback(fallbackTrace, seed),
            trace = fallbackTrace
        };
    }

    private DiscussionRenderOutcome BuildMissingVocalReaction(
        PlannedAudienceComment slot, VocalTakeKind takeKind,
        string fallbackReason)
    {
        var topic = slot?.topic ?? slot?.reactionPlan?.topic;
        var state = topic?.id == AudienceTraitId.EmptyRecording
            .ToString().ToLowerInvariant()
            ? MissingVocalCommentState.EmptyRecording
            : takeKind == VocalTakeKind.Silent
                ? MissingVocalCommentState.NearSilentVocal
                : MissingVocalCommentState.MissingWithBeat;
        var excluded = new HashSet<string>(liveComments,
            StringComparer.OrdinalIgnoreCase);
        var seed = releaseGeneration * 79 + StableCommentSeed(slot?.id ?? "") +
                   liveComments.Count * 17;
        var text = MissingVocalCommentPolicy.PickChinese(state, seed, excluded);
        var plan = slot?.reactionPlan ?? new CommentReaction
        {
            planInstanceId = slot?.planInstanceId,
            topicId = topic?.id,
            topic = topic,
            personality = slot?.identity.ToString(),
            reactionType = slot?.discussionReaction ?? ReactionType.Curious,
            perspective = slot?.perspective ?? DiscussionStance.Observes,
            identity = slot?.identity ?? ListenerIdentityId.RandomScroller,
            lengthBand = slot?.lengthBand ?? ReleaseAudienceLengthBand.Short
        };
        var trace = DiscussionTrace(slot, plan,
            string.IsNullOrWhiteSpace(fallbackReason)
                ? ReleaseCommentSourceType.DiscussionSkeleton
                : ReleaseCommentSourceType.DiscussionFallback,
            "missing_vocal_" + state.ToString().ToLowerInvariant(),
            "MissingVocalCommentPolicy", false,
            !string.IsNullOrWhiteSpace(fallbackReason), fallbackReason);
        trace.sourceMethod = "BuildMissingVocalReaction";
        trace.rawTemplate = text;
        trace.filledText = text;
        return new DiscussionRenderOutcome { text = text, trace = trace };
    }

    private DiscussionRenderOutcome BuildLayeredListenerWording(
        PlannedAudienceComment slot, CommentReaction plan, int seed,
        string fallbackReason)
    {
        var english = UsesEnglishContent();
        var level = slot.wordingLevel;
        var perspective = plan.perspective;
        if (perspective == DiscussionStance.Questions &&
            releaseQuestionStyleCount >= ReleaseListenerWordingPolicy
                .QuestionStyleLimit(releaseCommentTarget))
            perspective = DiscussionStance.Observes;
        var excluded = new HashSet<string>(liveCommentTraces
            .Where(trace => trace != null)
            .Select(trace => trace.observationEntryId),
            StringComparer.OrdinalIgnoreCase);
        for (var offset = 0; offset < 18; offset++)
        {
            var observation = offset == 0 && slot.observation != null &&
                              slot.observation.wordingLevel == level
                ? slot.observation
                : ReleaseListenerWordingPolicy.PickObservation(
                    slot.topic.perceptionFacts, level, perspective, english,
                    seed + offset * 41, excluded);
            if (observation == null) continue;
            excluded.Add(observation.id);
            string templateId;
            string rawTemplate;
            var rendered = ReleaseListenerSkeletonPolicy.Render(
                LoadListenerSkeletonsV2(), observation, perspective, level,
                english, seed + offset * 17, out templateId,
                out rawTemplate);
            if (string.IsNullOrWhiteSpace(rendered)) continue;
            string validation;
            if (!ReleaseListenerWordingPolicy.ValidateTechnicalityForPersona(
                    rendered, level, english, out validation) ||
                ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(rendered,
                    english) || ReleaseCommentAlreadyUsed(rendered, true) ||
                ReleaseListenerWordingPolicy.IsQuestionStyle(rendered,
                    english) && releaseQuestionStyleCount >=
                ReleaseListenerWordingPolicy.QuestionStyleLimit(
                    releaseCommentTarget))
                continue;
            plan.observation = observation;
            plan.perspective = perspective;
            slot.observation = observation;
            slot.reactionPlan = plan;
            var trace = DiscussionTrace(slot, plan,
                string.IsNullOrWhiteSpace(fallbackReason)
                    ? ReleaseCommentSourceType.DiscussionSkeleton
                    : ReleaseCommentSourceType.DiscussionFallback,
                templateId, "Data/discussion_comment_skeletons_v2.csv",
                false, !string.IsNullOrWhiteSpace(fallbackReason),
                fallbackReason);
            trace.rawTemplate = rawTemplate;
            trace.filledText = rendered;
            trace.humanObservation = observation.observation;
            trace.technicalityValidation = validation;
            return new DiscussionRenderOutcome { text = rendered, trace = trace };
        }
        return null;
    }

    private DiscussionRenderOutcome BuildFreeListenerReaction(
        PlannedAudienceComment slot, int seed, string fallbackReason = "")
    {
        string templateId;
        var rawTemplate = "";
        var grade = ReleaseGrade();
        var gradeAware = grade == "C" || grade == "D";
        var desiredSentiment = slot?.reactionPlan?.hasPlannedGradeSentiment == true
            ? slot.reactionPlan.gradeSentiment
            : grade == "D" ? GradeCommentSentiment.Confused
                : grade == "C" ? GradeCommentSentiment.Neutral
                    : GradeCommentSentiment.Neutral;
        var selectedSentiment = desiredSentiment;
        var selected = gradeAware
            ? FreeListenerReactionPolicy.Pick(UsesEnglishContent(), seed,
                grade, desiredSentiment, out templateId,
                out selectedSentiment)
            : UsesEnglishContent()
            ? EnglishInternetVoicePolicy.RenderFreeListener(
                slot?.englishVoice ?? slot?.reactionPlan?.englishVoice,
                seed, out templateId, out rawTemplate)
            : FreeListenerReactionPolicy.Pick(false, seed, out templateId);
        if (!gradeAware) selectedSentiment = desiredSentiment;
        rawTemplate = gradeAware ? selected :
            UsesEnglishContent() ? rawTemplate : selected;
        for (var offset = 0; offset < 12; offset++)
        {
            string candidateId;
            var candidateRaw = "";
            var candidateSentiment = desiredSentiment;
            var candidate = gradeAware
                ? FreeListenerReactionPolicy.Pick(UsesEnglishContent(),
                    seed + offset, grade, desiredSentiment,
                    out candidateId, out candidateSentiment)
                : UsesEnglishContent()
                ? EnglishInternetVoicePolicy.RenderFreeListener(
                    slot?.englishVoice ?? slot?.reactionPlan?.englishVoice,
                    seed + offset, out candidateId, out candidateRaw)
                : FreeListenerReactionPolicy.Pick(false, seed + offset,
                    out candidateId);
            if (!ReleaseCommentAlreadyUsed(candidate, true) &&
                (gradeAware || !UsesEnglishContent() ||
                 EnglishVoiceCandidateMatchesPlan(candidate, slot)))
            {
                selected = candidate;
                templateId = candidateId;
                if (gradeAware) selectedSentiment = candidateSentiment;
                rawTemplate = gradeAware ? candidate :
                    UsesEnglishContent() ? candidateRaw : candidate;
                break;
            }
        }
        var plan = slot?.reactionPlan;
        var trace = new ReleaseCommentTrace
        {
            planInstanceId = plan?.planInstanceId ?? slot?.planInstanceId ??
                             activeReleaseDiscussionPlanInstanceId,
            sourceType = ReleaseCommentSourceType.FreeListenerReaction,
            specialEvent = false,
            sourceMethod = "BuildFreeListenerReaction",
            perspective = (plan?.perspective ?? slot?.perspective ??
                           DiscussionStance.Questions).ToString(),
            reactionType = (plan?.reactionType ?? slot?.discussionReaction ??
                            ReactionType.Curious).ToString(),
            identity = ListenerIdentityId.RandomScroller.ToString(),
            metaphorAllowed = false,
            professionalAnalysis = false,
            englishVoiceProfile = slot?.englishVoice?.profile.ToString() ?? "",
            englishExpressionIntent = slot?.englishVoice?.intent.ToString() ?? "",
            englishCommentShape = slot?.englishVoice?.shape.ToString() ?? "",
            englishSlangToken = slot?.englishVoice?.slangToken ?? "",
            englishEmojiCount = slot?.englishVoice?.emojiCount ?? 0,
            trustedTimestamp = slot?.englishVoice?.trustedTimestamp ?? "",
            chosenAccount = slot?.author ?? "",
            templateId = templateId,
            templateSource = UsesEnglishContent()
                ? "EnglishInternetVoiceLayer" : "FreeListenerReactionPool",
            rawTemplate = rawTemplate,
            filledText = selected,
            aiUsed = !string.IsNullOrWhiteSpace(fallbackReason),
            aiFailed = !string.IsNullOrWhiteSpace(fallbackReason),
            aiRejectedReason = fallbackReason ?? "",
            fallbackUsed = !string.IsNullOrWhiteSpace(fallbackReason),
            fallbackSource = string.IsNullOrWhiteSpace(fallbackReason)
                ? "" : "FreeListenerReactionPool",
            fallbackReason = fallbackReason ?? ""
        };
        if (gradeAware)
        {
            trace.gradeSentiment = selectedSentiment.ToString();
            trace.gradeFactValidation = true;
        }
        return new DiscussionRenderOutcome { text = selected, trace = trace };
    }

    private DiscussionRenderOutcome BuildGradeOverlayReaction(
        PlannedAudienceComment slot, string fallbackReason)
    {
        var plan = slot?.reactionPlan;
        var entry = plan?.gradeComment;
        var text = UsesEnglishContent() ? entry?.en : entry?.zh;
        text = (text ?? "").Replace("{player}", DisplayPlayerId());
        var trace = DiscussionTrace(slot, plan,
            ReleaseCommentSourceType.GradeOverlay, entry?.id ?? "",
            "Data/release_grade_comment_pool.csv", false, false,
            fallbackReason);
        trace.sourceMethod = "BuildGradeOverlayReaction";
        trace.gradePoolId = entry?.id ?? "";
        trace.gradeSentiment = (entry?.sentiment ??
            GradeCommentSentiment.Neutral).ToString();
        trace.gradeTopicCompatibility = plan?.gradeTopicCompatibility ?? "";
        trace.gradeFactValidation = plan?.gradeFactValidation == true;
        trace.rawTemplate = UsesEnglishContent() ? entry?.en ?? "" :
            entry?.zh ?? "";
        trace.filledText = text;
        return new DiscussionRenderOutcome { text = text, trace = trace };
    }

    private bool EnglishVoiceCandidateMatchesPlan(string candidate,
        PlannedAudienceComment slot)
    {
        if (string.IsNullOrWhiteSpace(candidate) ||
            ReleaseAudienceCommentPolicy
                .LooksLikeMeaninglessEnglishNounNumber(candidate))
            return false;
        var voice = slot?.englishVoice ?? slot?.reactionPlan?.englishVoice;
        var slangCount = ReleaseAudienceCommentPolicy.EnglishSlangCount(
            candidate);
        if (slangCount > 2 || voice?.allowSlang != true && slangCount > 0)
            return false;
        if (ReleaseAudienceCommentPolicy.EmojiCount(candidate) !=
            (voice?.emojiCount ?? 0))
            return false;
        if (!ReleaseAudienceCommentPolicy.UsesOnlyTrustedTimestamp(candidate,
                voice?.allowTimestamp == true ? voice.trustedTimestamp : ""))
            return false;
        if (!ReleaseAudienceCommentPolicy.FitsLengthBand(candidate,
                slot?.lengthBand ?? ReleaseAudienceLengthBand.Short, true))
            return false;
        return !ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish(candidate) ||
               EnglishGenericCommentBudgetAvailable();
    }

    private bool ObservationAlreadyUsed(string topicId, string observationId)
    {
        if (string.IsNullOrWhiteSpace(topicId) ||
            string.IsNullOrWhiteSpace(observationId))
            return false;
        return liveCommentTraces.Any(trace => trace != null &&
            !trace.specialEvent &&
            string.Equals(trace.topicId, topicId,
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(trace.observationId, observationId,
                StringComparison.OrdinalIgnoreCase));
    }

    private ReleaseCommentTrace DiscussionTrace(PlannedAudienceComment slot,
        CommentReaction plan, ReleaseCommentSourceType sourceType,
        string templateId, string templateSource, bool aiUsed,
        bool aiFailed, string fallbackReason)
    {
        var observation = plan?.observation ?? slot?.observation;
        var topic = plan?.topic ?? slot?.topic;
        return new ReleaseCommentTrace
        {
            planInstanceId = plan?.planInstanceId ??
                             slot?.planInstanceId ??
                             activeReleaseDiscussionPlanInstanceId,
            sourceType = sourceType,
            specialEvent = false,
            sourceMethod = sourceType == ReleaseCommentSourceType.DiscussionAI
                ? "GenerateAiComments" : "BuildDiscussionSkeletonFallback",
            topicId = topic?.id ?? "",
            topicKind = topic?.kind.ToString() ?? "",
            targetGene = topic?.targetGene ?? topic?.focusGene ?? "",
            importance = topic?.importance ?? 0f,
            subject = topic?.subject ?? "",
            evidence = topic?.evidence ?? "",
            context = topic?.context ?? "",
            triggerReason = topic?.triggerReason ?? "",
            perspective = (plan?.perspective ?? slot?.perspective ??
                           DiscussionStance.Observes).ToString(),
            reactionType = (plan?.reactionType ?? slot?.discussionReaction ??
                            ReactionType.Curious).ToString(),
            identity = (slot?.identity ?? plan?.identity ??
                        ListenerIdentityId.RandomScroller).ToString(),
            metaphorAllowed = plan?.metaphorAllowed ?? false,
            professionalAnalysis = (plan?.reactionType ??
                slot?.discussionReaction ?? ReactionType.Curious) ==
                ReactionType.Analytical,
            englishVoiceProfile = slot?.englishVoice?.profile.ToString() ?? "",
            englishExpressionIntent = slot?.englishVoice?.intent.ToString() ?? "",
            englishCommentShape = slot?.englishVoice?.shape.ToString() ?? "",
            englishSlangToken = slot?.englishVoice?.slangToken ?? "",
            englishEmojiCount = slot?.englishVoice?.emojiCount ?? 0,
            trustedTimestamp = slot?.englishVoice?.trustedTimestamp ?? "",
            chosenAccount = slot?.author ?? "",
            observationId = observation?.id ?? "",
            humanObservation = observation?.observation ?? "",
            observation = observation?.observation ?? "",
            counterObservation = topic?.counterExpression ?? "",
            metaphor = topic?.metaphorExpression ?? "",
            personalReaction = topic?.personalExpression ?? "",
            templateId = templateId ?? "",
            templateSource = templateSource ?? "",
            aiUsed = aiUsed,
            aiFailed = aiFailed,
            aiRejectedReason = aiFailed ? fallbackReason ?? "" : "",
            fallbackUsed = sourceType == ReleaseCommentSourceType.DiscussionFallback,
            fallbackSource = sourceType == ReleaseCommentSourceType.DiscussionFallback
                ? templateSource ?? "" : "",
            fallbackReason = fallbackReason ?? "",
            factKind = observation?.fact != null
                ? observation.factKind.ToString() : "",
            wordingLevel = observation?.fact != null
                ? observation.wordingLevel.ToString() : "",
            observationEntryId = observation?.fact != null
                ? observation.id ?? "" : "",
            technicalityValidation = observation?.fact != null
                ? "PASS" : ""
        };
    }

    private bool HasOverlappingDiscussionFact(ReleaseCommentTrace trace,
        string candidate)
    {
        if (trace == null || string.IsNullOrWhiteSpace(trace.topicId) ||
            string.IsNullOrWhiteSpace(candidate))
            return false;
        var candidateKey = ChineseContentKey(candidate);
        if (candidateKey.Length < 4) return false;
        foreach (var existing in liveCommentTraces)
        {
            if (existing == null || existing.specialEvent ||
                !string.Equals(existing.topicId, trace.topicId,
                    StringComparison.OrdinalIgnoreCase))
                continue;
            var existingKey = ChineseContentKey(existing.finalText);
            for (var start = 0; start + 4 <= existingKey.Length; start++)
            {
                var fragment = existingKey.Substring(start, 4);
                if (!candidateKey.Contains(fragment)) continue;
                if (DiscussionFactContains(existing, fragment) ||
                    DiscussionFactContains(trace, fragment))
                    return true;
            }
        }
        return false;
    }

    private static string HumanObservationForTemplate(
        ReleaseCommentTrace trace, string rawTemplate)
    {
        // HumanObservation is evidence, not stance. Countering, replaying,
        // questioning and metaphor are expression choices added by a skeleton.
        return trace?.observation ?? "";
    }

    private static string HumanObservationForTrace(ReleaseCommentTrace trace) =>
        trace == null || string.IsNullOrWhiteSpace(trace.humanObservation)
            ? HumanObservationForTemplate(trace, trace?.rawTemplate)
            : trace.humanObservation;

    private static bool LooksLikeAudienceMetaphor(string comment,
        bool englishMode) =>
        ReleaseAudienceCommentPolicy.LooksLikeObviousMetaphor(comment,
            englishMode);

    private static bool DiscussionFactContains(ReleaseCommentTrace trace,
        string fragment)
    {
        if (trace == null || string.IsNullOrWhiteSpace(fragment)) return false;
        return ChineseContentKey(trace.subject).Contains(fragment) ||
               ChineseContentKey(trace.evidence).Contains(fragment) ||
               ChineseContentKey(trace.observation).Contains(fragment);
    }

    private static string ChineseContentKey(string value)
    {
        var builder = new StringBuilder();
        foreach (var character in value ?? "")
            if (character >= 0x3400 && character <= 0x9fff)
                builder.Append(character);
        return builder.ToString();
    }

    private string NaturalDiscussionFallback(ReleaseCommentTrace trace,
        int seed)
    {
        if (UsesEnglishContent())
        {
            for (var offset = 0; offset < 24; offset++)
            {
                string templateId;
                var candidate = EnglishInternetVoicePolicy.RenderFallback(
                    seed + offset, out templateId);
                if (!ReleaseCommentAlreadyUsed(candidate, true) &&
                    !HasOverlappingDiscussionFact(trace, candidate))
                    return candidate;
            }
            return "one more listen";
        }
        var pool = new[]
        {
            "等等 我再听一次",
            "我已经倒回去一遍了",
            "这段我会再放一次",
            "第一次没听到 第二遍才发现",
            "差点划走 但还是留了下来",
            "等下 这里再来一遍",
            "第二遍听起来不一样了",
            "那一下我还在想",
            "说不上来 但我没划走",
            "再听一次我再决定",
            "第二遍这段才进来",
            "听到这里手停了一下"
        };
        var start = (seed & int.MaxValue) % pool.Length;
        for (var offset = 0; offset < pool.Length; offset++)
        {
            var candidate = pool[(start + offset) % pool.Length];
            if (!ReleaseCommentAlreadyUsed(candidate, true) &&
                !HasOverlappingDiscussionFact(trace, candidate))
                return candidate;
        }
        return "这里再来一遍";
    }

    private enum ReleaseCommentFocus
    {
        Overall,
        StrongLyrics,
        WeakLyrics,
        StrongRhyme,
        WeakRhyme,
        StrongFlow,
        WeakFlow,
        HighEmotion,
        LowEmotion,
        HighCatchy,
        HighGroove,
        WeirdLyric,
        RepetitiveLyric,
        OffTopic,
        TaskSpecific,
        DissWeaknessHit,
        DissCreativeHit
    }

    private sealed class ReleaseCommentContext
    {
        public string grade;
        public int lyrics;
        public int rhyme;
        public int flow;
        public int emotion;
        public int catchy;
        public int groove;
        public int meaning;
        public ReleaseCommentFocus strength;
        public ReleaseCommentFocus weakness;
        public ReleaseCommentFocus special;
    }

    private ReleaseCommentContext BuildReleaseCommentContext()
    {
        var writingAnalysis = ReleaseEvidenceMaster == null ? lyricBuilderAnalysis : null;
        var melody = CalculateMelodyAttributes();
        var lyricScore = Mathf.Clamp(ReleaseLyricScore, 0, 100);
        var meaning = writingAnalysis != null
            ? Mathf.RoundToInt(writingAnalysis.meaningScore) : lyricScore;
        var rhyme = Mathf.Max(flowRhymeAccuracy,
            writingAnalysis != null
                ? Mathf.RoundToInt(writingAnalysis.rhymeScore) : 0);
        var flow = Mathf.Max(recordingFlowScore,
            writingAnalysis != null
                ? Mathf.RoundToInt(writingAnalysis.flowScore * .72f) : 0);
        var emotion = Mathf.Max(recordingEmotionScore, melody.emotion);
        var strengths = new[]
        {
            (score: lyricScore, focus: ReleaseCommentFocus.StrongLyrics),
            (score: rhyme, focus: ReleaseCommentFocus.StrongRhyme),
            (score: flow, focus: ReleaseCommentFocus.StrongFlow),
            (score: emotion, focus: ReleaseCommentFocus.HighEmotion),
            (score: melody.catchy, focus: ReleaseCommentFocus.HighCatchy),
            (score: melody.groove, focus: ReleaseCommentFocus.HighGroove)
        };
        var weaknesses = new[]
        {
            (score: lyricScore, focus: ReleaseCommentFocus.WeakLyrics),
            (score: rhyme, focus: ReleaseCommentFocus.WeakRhyme),
            (score: flow, focus: ReleaseCommentFocus.WeakFlow),
            (score: emotion, focus: ReleaseCommentFocus.LowEmotion)
        };
        var strength = strengths[0];
        foreach (var candidate in strengths)
            if (candidate.score > strength.score) strength = candidate;
        var weakness = weaknesses[0];
        foreach (var candidate in weaknesses)
            if (candidate.score < weakness.score) weakness = candidate;

        var special = ReleaseCommentFocus.Overall;
        if (specialDissActive && dissLastWeakHits > 0)
            special = ReleaseCommentFocus.DissWeaknessHit;
        else if (specialDissActive && dissPreviewAnalysis != null &&
                 dissPreviewAnalysis.lines.Exists(line => line.creativeBonus))
            special = ReleaseCommentFocus.DissCreativeHit;
        else if (releaseMemeViral ||
                 writingAnalysis != null && writingAnalysis.weirdnessScore >= 72f)
            special = ReleaseCommentFocus.WeirdLyric;
        // Standard tasks already have a transcript-backed theme reaction. The
        // generic writing score is not task relevance and must not add a
        // contradictory "off topic" comment to those releases.
        else if (releaseTaskRelevanceScore < 0 && meaning <= 45)
            special = ReleaseCommentFocus.OffTopic;
        else if (!string.IsNullOrWhiteSpace(currentReleaseMotif) &&
                 currentReleaseMotifCount >= 2)
            special = ReleaseCommentFocus.RepetitiveLyric;

        // The score extrema above remain a compatibility fallback for legacy
        // files. When a song exposes notable DNA, listener perception owns
        // what the authored forum reactions notice.
        var takeKind = AnalyzeVocalTake(out _, out _);
        var perception = BuildAudiencePerception(takeKind,
            ReleaseLyricEvidenceAvailableForComments(takeKind),
            UsesEnglishContent());
        foreach (var trait in perception.traits)
        {
            switch (trait.id)
            {
                case AudienceTraitId.RawEmotion:
                    strength = (emotion, ReleaseCommentFocus.HighEmotion);
                    break;
                case AudienceTraitId.Catchy:
                case AudienceTraitId.RepetitiveHook:
                    strength = (melody.catchy, ReleaseCommentFocus.HighCatchy);
                    if (trait.id == AudienceTraitId.RepetitiveHook)
                        special = ReleaseCommentFocus.RepetitiveLyric;
                    break;
                case AudienceTraitId.StrongGroove:
                case AudienceTraitId.HeavyBass:
                    strength = (melody.groove, ReleaseCommentFocus.HighGroove);
                    break;
                case AudienceTraitId.ComplexFlow:
                    strength = (flow, ReleaseCommentFocus.StrongFlow);
                    break;
                case AudienceTraitId.ThinStory:
                    weakness = (score: lyricScore,
                        focus: ReleaseCommentFocus.WeakLyrics);
                    break;
                case AudienceTraitId.LooseFlow:
                case AudienceTraitId.VocalBuriedByBass:
                    weakness = (score: flow,
                        focus: ReleaseCommentFocus.WeakFlow);
                    break;
            }
        }

        return new ReleaseCommentContext
        {
            grade = ReleaseGrade(),
            lyrics = lyricScore,
            rhyme = rhyme,
            flow = flow,
            emotion = emotion,
            catchy = melody.catchy,
            groove = melody.groove,
            meaning = meaning,
            strength = strength.focus,
            weakness = weakness.focus,
            special = special
        };
    }

    private bool ReleaseLyricEvidenceAvailableForComments(
        VocalTakeKind takeKind)
    {
        if (!string.IsNullOrWhiteSpace(ReleaseTranscript)) return true;
        if (ReleaseUsesRecognizedLyricsOnly) return false;
        return takeKind == VocalTakeKind.Quiet ||
               takeKind == VocalTakeKind.Performed &&
               ReleaseVocalContentMode == 1;
    }

    [Obsolete("Legacy complete-sentence pool. Ordinary release comments must use DiscussionTopic.", true)]
    private void AddStructuredReleaseComments(VocalTakeKind takeKind)
    {
        var context = BuildReleaseCommentContext();
        if (IsDisastrousVocalPerformance(takeKind))
            AddDisastrousVocalComments();
        // D-grade roasts are owned by GradeCommentOverlay even if this legacy
        // method is inspected or temporarily invoked during migration.
        var lyricEvidenceAvailable =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        if (!lyricEvidenceAvailable)
        {
            // Missing audio is stronger evidence than a lyric sheet. Keep the
            // six-person composition, but make everyone react to what was
            // actually submitted.
            AddStructuredSlot(CommentPersona.Fan, ReleaseCommentFocus.Overall,
                takeKind, context, 0);
            AddStructuredSlot(CommentPersona.Hater, ReleaseCommentFocus.Overall,
                takeKind, context, 1);
            AddStructuredSlot(CommentPersona.Casual, ReleaseCommentFocus.Overall,
                takeKind, context, 2);
            AddStructuredSlot(CommentPersona.Casual, ReleaseCommentFocus.Overall,
                takeKind, context, 3);
            AddStructuredSlot(CommentPersona.RapHead, ReleaseCommentFocus.WeakFlow,
                takeKind, context, 4);
            AddStructuredSlot(CommentPersona.RapHead, ReleaseCommentFocus.HighGroove,
                takeKind, context, 5);
            return;
        }

        // Stable feed composition: two ordinary listeners, one supporter, one
        // critic, one useful specialist, and one song-specific reaction.
        AddStructuredSlot(CommentPersona.Fan, ReleaseCommentFocus.Overall,
            takeKind, context, 0);
        AddStructuredSlot(CommentPersona.Hater, context.weakness,
            takeKind, context, 1);
        var identityFocus = freeSessionMode
            ? context.lyrics >= 60
                ? ReleaseCommentFocus.StrongLyrics
                : ReleaseCommentFocus.WeakLyrics
            : ReleaseCommentFocus.TaskSpecific;
        AddStructuredSlot(CommentPersona.Casual, identityFocus,
            takeKind, context, 2);
        AddStructuredSlot(CommentPersona.Casual, context.strength,
            takeKind, context, 3);
        AddStructuredSlot(CommentPersona.RapHead, context.weakness,
            takeKind, context, 4);
        AddStructuredSlot(SpecialCommentPersona(context.special), context.special,
            takeKind, context, 5);
    }

    private bool IsDisastrousVocalPerformance(VocalTakeKind takeKind)
    {
        if (!ReleaseHasMeasuredVocal) return false;
        var realCompleteTake = takeKind == VocalTakeKind.Performed ||
                               takeKind == VocalTakeKind.Unscripted;
        return realCompleteTake && ReleaseRecordingScore() < 35;
    }

    private void AddDisastrousVocalComments()
    {
        var comments = UsesEnglishContent()
            ? new List<string>
            {
                "oh no",
                "😭😭😭",
                "mute the mic",
                "don't",
                "BRO",
                "who let him sing",
                "pitch???",
                "what key is this",
                "does he know the beat",
                "the vocal is in another key",
                "beat: C minor",
                "bro: whatever",
                "autotune fighting for its life",
                "the mic is innocent"
            }
            : new List<string>
            {
                "完了",
                "😭😭😭",
                "关麦",
                "别",
                "哥们",
                "谁让他唱的",
                "音高？？？",
                "这是什么调",
                "他跟 Beat 认识吗",
                "人声在另一个调",
                "Beat：C 小调",
                "哥们：随便吧",
                "Auto-Tune 已经拼尽全力",
                "麦克风是无辜的"
            };
        var personas = new[]
        {
            CommentPersona.Hater,
            CommentPersona.Casual,
            CommentPersona.Casual
        };
        for (var index = 0; index < personas.Length; index++)
        {
            if (liveComments.Count >= releaseCommentTarget) return;
            var choice = UnityEngine.Random.Range(0, comments.Count);
            var persona = personas[index];
            var author = PickCommentAuthor(persona, 80 + index);
            AddReleaseComment(author, persona, comments[choice], false,
                SpecialEventTrace("VocalDisaster", "vocal_disaster",
                    "AddDisastrousVocalComments"));
            comments.RemoveAt(choice);
        }
    }

    private void AddDGradeSignatureRoasts(VocalTakeKind takeKind)
    {
        var player = DisplayPlayerId();
        var noAudibleVocal = takeKind == VocalTakeKind.Missing ||
                             takeKind == VocalTakeKind.Silent;
        string[] roasts;
        if (UsesEnglishContent())
        {
            roasts = new[]
            {
                $"Every time the world starts feeling beautiful, {player} releases another song.",
                noAudibleVocal
                    ? $"Even silence heard this upload and asked not to be associated with {player}."
                    : $"{player} sounds like they're fighting their own beat, like rapping off-rhythm is the only thing keeping them alive.",
                $"Imagine a pile of shit. Now imagine that pile taking another shit. That's what {player} sounds like."
            };
        }
        else
        {
            roasts = new[]
            {
                $"当你觉得这个世界还很美好的时候，{player} 又发了一首歌。",
                noAudibleVocal
                    ? $"连安静听完这次上传，都要求别把它和 {player} 联系在一起。"
                    : $"{player} 好像在跟自己的 Beat 打架，仿佛只有不跟着节奏说唱才能活命。",
                $"想象一坨屎，然后那坨屎又拉了另一坨屎——那就是 {player} 听起来的样子。"
            };
        }

        var personas = new[]
        {
            CommentPersona.Hater,
            CommentPersona.RapHead,
            CommentPersona.Casual
        };
        for (var index = 0; index < roasts.Length; index++)
        {
            if (liveComments.Count >= releaseCommentTarget) return;
            var persona = personas[index];
            var author = PickCommentAuthor(persona, 70 + index);
            // Signature D-grade lines are allowed to return on later failed
            // releases; otherwise the global recent-history filter replaces
            // them with the milder duplicate fallback pool after one showing.
            AddReleaseComment(author, persona, roasts[index], true,
                SpecialEventTrace("DGradeRoast", "roast",
                    "AddDGradeSignatureRoasts"));
        }
    }

    private void AddStructuredSlot(CommentPersona persona, ReleaseCommentFocus focus,
        VocalTakeKind takeKind, ReleaseCommentContext context, int sequence)
    {
        if (liveComments.Count >= releaseCommentTarget) return;
        var author = StructuredCommentAuthor(persona, focus, sequence);
        var comment = BuildStructuredComment(author, persona, focus,
            takeKind, context);
        AddReleaseComment(author, persona, comment);
    }

    private CommentPersona SpecialCommentPersona(ReleaseCommentFocus focus)
    {
        if (focus == ReleaseCommentFocus.DissWeaknessHit ||
            focus == ReleaseCommentFocus.DissCreativeHit)
            return CommentPersona.Casual;
        if (focus == ReleaseCommentFocus.OffTopic)
            return CommentPersona.RapHead;
        if (focus == ReleaseCommentFocus.RepetitiveLyric ||
            focus == ReleaseCommentFocus.WeirdLyric)
            return CommentPersona.Fan;
        return CommentPersona.Casual;
    }

    private string StructuredCommentAuthor(CommentPersona persona,
        ReleaseCommentFocus focus, int sequence)
    {
        if (persona != CommentPersona.RapHead)
            return PickCommentAuthor(persona, sequence);
        if (focus == ReleaseCommentFocus.StrongLyrics ||
            focus == ReleaseCommentFocus.WeakLyrics ||
            focus == ReleaseCommentFocus.StrongRhyme ||
            focus == ReleaseCommentFocus.WeakRhyme ||
            focus == ReleaseCommentFocus.WeirdLyric ||
            focus == ReleaseCommentFocus.RepetitiveLyric)
            return "@barcounter_16";
        if (focus == ReleaseCommentFocus.StrongFlow ||
            focus == ReleaseCommentFocus.WeakFlow)
            return "@pocketwatcher";
        return "@808archive";
    }

    private CommentPersona NextOfflineCommentPersona(int sequence)
    {
        switch (sequence % 5)
        {
            case 0: return CommentPersona.Casual;
            case 1: return CommentPersona.Fan;
            case 2: return CommentPersona.Hater;
            case 3: return CommentPersona.Casual;
            default: return CommentPersona.RapHead;
        }
    }

    private string BuildStructuredPersonaFallback(string author,
        CommentPersona persona, VocalTakeKind takeKind, int sequence)
    {
        var context = BuildReleaseCommentContext();
        var focus = sequence % 3 == 0 ? context.strength :
            sequence % 3 == 1 ? context.weakness : ReleaseCommentFocus.Overall;
        return BuildStructuredComment(author, persona, focus, takeKind, context);
    }

    private string BuildStructuredComment(string author, CommentPersona persona,
        ReleaseCommentFocus focus, VocalTakeKind takeKind,
        ReleaseCommentContext context)
    {
        if (takeKind == VocalTakeKind.Unknown) return UnknownVocalComment(persona);
        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
            return BuildPersonaComment(author, persona, false, takeKind);

        var english = UsesEnglishContent();
        var grade = context.grade;
        if (focus == ReleaseCommentFocus.TaskSpecific)
            return BuildTaskSpecificIdentityComment(persona, grade);
        if (focus == ReleaseCommentFocus.DissWeaknessHit)
            return english
                ? "That second weakness hit ended the round before the health bar admitted it."
                : "第二个弱点一踩中，这局其实已经结束了，只是血条还没承认。";
        if (focus == ReleaseCommentFocus.DissCreativeHit)
            return english
                ? "You didn't repeat the dirt. You turned it into a punchline. That's the difference."
                : "这次不是复述黑料，是把黑料变成了Punchline，区别就在这里。";
        if (focus == ReleaseCommentFocus.WeirdLyric)
            return english
                ? "I don't understand the weird line. Unfortunately I now know it by heart."
                : "那句怪词我没听懂，更糟的是我已经会背了。";
        if (focus == ReleaseCommentFocus.RepetitiveLyric)
            return BuildRecurringMotifReaction();

        if (focus == ReleaseCommentFocus.OffTopic)
            return persona == CommentPersona.RapHead
                ? BuildLyricContentReaction(false)
                : english
                    ? "Confident delivery. I still have no idea what that was about."
                    : "自信是听见了，唱的什么我还在猜。";

        // A comment that claims to judge writing must show which performed
        // line it judged. Delivery and production comments intentionally stay
        // on their own evidence instead of forcing a lyric quote everywhere.
        if (focus == ReleaseCommentFocus.StrongLyrics)
            return BuildLyricContentReaction(true);
        if (focus == ReleaseCommentFocus.WeakLyrics)
            return BuildLyricContentReaction(false);
        if (persona == CommentPersona.RapHead &&
            (focus == ReleaseCommentFocus.StrongRhyme ||
             focus == ReleaseCommentFocus.WeakRhyme))
            return BuildLyricContentReaction(
                focus == ReleaseCommentFocus.StrongRhyme);

        if (persona == CommentPersona.Fan)
            return BuildRatingFanComment(author, grade, focus);
        if (persona == CommentPersona.Hater)
            return BuildRatingHaterComment(author, grade, focus);
        if (persona == CommentPersona.Casual)
            return BuildCasualFocusComment(focus, grade);
        return BuildProfessionalFocusComment(author, focus, context);
    }

    private string BuildRatingFanComment(string author, string grade,
        ReleaseCommentFocus focus)
    {
        if (grade == "S" && author == "@dayone_dre" &&
            CommenterAppearanceCount(author) >= 1)
            return producerCollabActive || producerCollabReleased
                ? UsesEnglishContent()
                    ? "The producer sent the beat. I said the vocal would make it a real feature."
                    : "制作人发来Beat的时候我就说了，这段人声会把它变成真的Feat。"
                : UsesEnglishContent()
                    ? "I said this would happen back when the basement was the whole audience."
                    : "地下室还是全部观众的时候我就说过，他会起来。";
        if (UsesEnglishContent())
        {
            if (grade == "S") return PickCommentLine(
                "I'm not defending this one. It is actually good.",
                "Finally a track I can recommend without an explanation.",
                "If this blows up later, do not delete my day-one receipts.");
            if (grade == "A") return focus == ReleaseCommentFocus.WeakFlow
                ? "The flow rushes in places, but I still ran it back three times."
                : PickCommentLine("This one works. A few corners left, but it stays on repeat.",
                    "Clearly steadier than the last release.");
            if (grade == "B") return PickCommentLine(
                "Not bad. One or two lines land, but the whole thing never fully lifts.",
                "I'm still here. I just liked the last one a little more.");
            if (grade == "C") return PickCommentLine(
                "Fan speaking first: next track will be better.",
                "Did you record this after not sleeping?");
            return PickCommentLine("I'm still supporting you. We are pretending this one never happened.",
                "Delete it. Fans are people too.");
        }
        if (grade == "S") return PickCommentLine(
            "这次不护了，是真的好听。",
            "终于等到一首能拿出去安利的了。",
            "我说真的，这首以后火了别删。");
        if (grade == "A") return focus == ReleaseCommentFocus.WeakFlow
            ? "Flow有点赶，但我还是循环了三遍。"
            : PickCommentLine("这首可以，有几个地方还能修，但我会循环。",
                "已经比上一首稳很多了。");
        if (grade == "B") return PickCommentLine(
            "不难听，就是还差一点东西。",
            "有一两句挺好，整体没完全起来。",
            "我还是喜欢上一首多一点。");
        if (grade == "C") return PickCommentLine(
            "我先说我是粉丝。然后……下次会更好。",
            "哥你是不是昨晚没睡。");
        return PickCommentLine("我会继续支持，但这首先当没发生。",
            "删了吧，我求你。",
            "粉丝也是人。");
    }

    private string BuildRatingHaterComment(string author, string grade,
        ReleaseCommentFocus focus)
    {
        if (grade == "S" && CommenterAppearanceCount(author) >= 1)
            return UsesEnglishContent()
                ? "…No comment on this one."
                : "……这首先不评价。";
        if (UsesEnglishContent())
        {
            if (grade == "S") return PickCommentLine("It's… listenable.",
                "I came to hate and couldn't find an opening. Annoying.",
                "Don't misunderstand. The replay was research.");
            if (grade == "A") return focus == ReleaseCommentFocus.HighCatchy
                ? "The hook is fine. Stop building a parade around it."
                : "A little better than the last one. That is all.";
            if (grade == "B") return PickCommentLine("Familiar level restored.",
                "Halfway through I almost thought it was getting good.",
                "Progress, technically.");
            if (grade == "C") return PickCommentLine("Thanks. My day just improved.",
                "This dropped and I immediately relaxed.");
            return PickCommentLine("Comedy release of the year.",
                "Haters have the day off. The song roasts itself.",
                "This isn't a crash. You aimed at the wall.");
        }
        if (grade == "S") return PickCommentLine("也就……能听。",
            "我本来想骂，结果没找到地方下嘴，烦。",
            "别误会，我循环是为了找问题。");
        if (grade == "A") return focus == ReleaseCommentFocus.HighCatchy
            ? "Hook还行，别的先别吹。"
            : PickCommentLine("比上一首强一点，仅此而已。",
                "你不会真以为自己要火了吧。");
        if (grade == "B") return PickCommentLine("熟悉的水平回来了。",
            "听到一半差点以为要变好。",
            "有进步，但不多。");
        if (grade == "C") return PickCommentLine("谢谢你让我今天心情变好了。",
            "这首一发，我放心了。");
        return PickCommentLine("年度喜剧。",
            "我宣布黑粉今天集体放假，这首自己会骂自己。",
            "这不是翻车，这是主动撞墙。");
    }

    private string BuildCasualFocusComment(ReleaseCommentFocus focus, string grade)
    {
        // FEAT keeps the previous authored brief index until its release has
        // finished. Do not let that stale index leak DREAM-specific copy into
        // collaboration comments.
        var dream = !producerCollabActive && !producerCollabReleased &&
                    briefIndex == 2;
        if (UsesEnglishContent())
        {
            switch (focus)
            {
                case ReleaseCommentFocus.StrongRhyme: return "That third-to-fourth line rhyme slid in clean.";
                case ReleaseCommentFocus.WeakRhyme: return "Were a couple of those endings supposed to rhyme?";
                case ReleaseCommentFocus.StrongFlow: return "This one moves like it already knows where the drums are.";
                case ReleaseCommentFocus.WeakFlow: return dream
                    ? "The lyrics reached the top floor. The flow is still waiting for the elevator."
                    : "The beat is running ahead and the vocal is calling a cab.";
                case ReleaseCommentFocus.HighCatchy: return "Why is the hook still in my head? I closed the app.";
                case ReleaseCommentFocus.HighEmotion:
                    if (freeSessionMode)
                        return BuildRecognizedLyricEmotionReaction();
                    return producerCollabActive || producerCollabReleased
                        ? PickCommentLine("Okay, who hurt this track?",
                            "That vocal brought its own weather.",
                            "This sounds like somebody finally said the quiet part out loud.")
                        : PickCommentLine("That vocal brought its own weather.",
                            "Somebody finally said the quiet part out loud.",
                            "That sounded personal in a way I was not ready for.");
                case ReleaseCommentFocus.HighGroove: return "My head started nodding before I decided whether I liked it.";
                case ReleaseCommentFocus.WeakLyrics: return "I heard the topic. Still waiting for the actual story.";
                default: return grade == "S" ? "Wait, this is actually the same label?" :
                    grade == "D" ? "I stayed to see if it would recover. It did not." :
                    "There is definitely a song in here somewhere.";
            }
        }
        switch (focus)
        {
            case ReleaseCommentFocus.StrongRhyme: return "第三句接第四句那个韵是真顺。";
            case ReleaseCommentFocus.WeakRhyme: return "是不是有几个结尾本来想押上？";
            case ReleaseCommentFocus.StrongFlow: return "这首走起来像终于知道鼓点住哪了。";
            case ReleaseCommentFocus.WeakFlow: return dream
                ? "歌词已经到最高点了，Flow还在地下室等电梯。"
                : "Beat在前面跑，人声在后面打车。";
            case ReleaseCommentFocus.HighCatchy: return "为什么Hook还在我脑子里，我都退出页面了。";
            case ReleaseCommentFocus.HighEmotion:
                if (freeSessionMode)
                    return BuildRecognizedLyricEmotionReaction();
                return producerCollabActive || producerCollabReleased
                    ? PickCommentLine("行，谁把这首歌伤成这样了？",
                        "这段人声自己带了天气。",
                        "听起来像终于把没说出口的那句说了。")
                    : PickCommentLine("这段人声自己带了天气。",
                        "像终于把没说出口的那句说了。",
                        "这情绪具体得像我不该继续听下去。");
            case ReleaseCommentFocus.HighGroove: return "我还没决定喜不喜欢，头已经先点了。";
            case ReleaseCommentFocus.WeakLyrics: return "主题我听见了，故事本人还没到。";
            default: return grade == "S" ? "等下，这真是同一个厂牌？" :
                grade == "D" ? "我留下来等它翻盘，没等到。" :
                "这里面肯定有一首歌，再找找。";
        }
    }

    private string BuildRecognizedLyricEmotionReaction()
    {
        var anchor = SelectReleaseLyricAnchor(ReleaseTranscript).Trim();
        if (string.IsNullOrWhiteSpace(anchor))
            return UsesEnglishContent()
                ? "The vocal sounds emotional, but I could not make out a line clearly."
                : "情绪听见了，但还没有一句能听清。";
        return UsesEnglishContent()
            ? $"That \"{anchor}\" line sounded like it had been waiting all night to come out."
            : $"“{anchor}”这句像憋了一整晚才终于说出来。";
    }

    private string BuildProfessionalFocusComment(string author,
        ReleaseCommentFocus focus, ReleaseCommentContext context)
    {
        if (UsesEnglishContent())
        {
            if (context.grade == "S")
                return author == "@barcounter_16"
                    ? "This is not one standout bar; the writing holds together across the full verse."
                    : author == "@pocketwatcher"
                        ? "The delivery, pocket, and emphasis finally operate as one performance."
                        : "The arrangement is clear, and no layer covers another.";
            if (context.grade == "D")
                return author == "@barcounter_16"
                    ? "This still reads like a draft; establish one concrete idea before polishing rhyme."
                    : author == "@pocketwatcher"
                        ? "Delivery and rhythm have not established a stable relationship yet."
                        : "The production needs a basic rhythmic center before style decisions matter.";
            if (context.grade == "C")
                return author == "@barcounter_16"
                    ? "The theme stays broad, so no single detail becomes the verse's center."
                    : author == "@pocketwatcher"
                        ? "The main issue is inconsistent placement, not energy."
                        : "The melody and drums are both working, but toward different focal points.";
            if (author == "@barcounter_16")
                return focus == ReleaseCommentFocus.WeakRhyme
                    ? "The theme is readable, but the endings stop building a rhyme relationship."
                    : focus == ReleaseCommentFocus.WeakLyrics
                        ? "The theme stays broad; one concrete image would give the verse a center."
                        : "The rhyme links fit the idea instead of replacing it this time.";
            if (author == "@pocketwatcher")
                return focus == ReleaseCommentFocus.WeakFlow
                    ? "The second phrase runs dense and lands behind the pocket; trim a few syllables."
                    : "The delivery sits naturally against the drums without forcing every entrance.";
            return focus == ReleaseCommentFocus.HighGroove
                ? "Kick and snare establish a usable pocket without crowding the vocal."
                : "The melody direction works, but the arrangement needs one clearer focal layer.";
        }
        if (context.grade == "S")
            return author == "@barcounter_16"
                ? "这次不是某一句亮眼，是整段歌词都成立。"
                : author == "@pocketwatcher"
                    ? "Delivery、Pocket和重音终于组成了同一场表演。"
                    : "编排层级明确，每一层都在为整首歌服务。";
        if (context.grade == "D")
            return author == "@barcounter_16"
                ? "目前更像草稿，先建立一个具体表达，再处理韵脚。"
                : author == "@pocketwatcher"
                    ? "演唱和节奏还没有建立稳定关系，先解决基础落点。"
                    : "制作还缺一个基础节奏中心，现在谈风格太早。";
        if (context.grade == "C")
            return author == "@barcounter_16"
                ? "主题表达偏泛，没有一个细节真正成为整段中心。"
                : author == "@pocketwatcher"
                    ? "主要问题不是能量，而是落点前后不一致。"
                    : "旋律和鼓都在工作，但它们强调的方向不一致。";
        if (author == "@barcounter_16")
            return focus == ReleaseCommentFocus.WeakRhyme
                ? "主题能听懂，但几个句尾没有继续建立韵脚关系。"
                : focus == ReleaseCommentFocus.WeakLyrics
                    ? "主题表达偏泛，再补一个具体物件或动作，整段会更集中。"
                : "这次韵脚贴着表达，没有为了押韵把句子挤变形。";
        if (author == "@pocketwatcher")
            return focus == ReleaseCommentFocus.WeakFlow
                ? "第二个短句字数偏密，落点明显晚于Pocket，删几个音节会稳很多。"
                : "这次Delivery贴着鼓走，没有硬抢每一个入口。";
        return focus == ReleaseCommentFocus.HighGroove
            ? "Kick和Snare拍点对，也没抢人声。"
            : "旋律方向成立，但编排还需要一个更明确的主层。";
    }

    private string BuildTaskSpecificIdentityComment(CommentPersona persona,
        string grade)
    {
        if (freeSessionMode)
            return BuildLyricContentReaction(ReleaseLyricScore >= 60);
        // FEAT is layered over the current campaign brief. Its release keeps
        // briefIndex unchanged until the result closes, so resolve the special
        // task before looking at authored brief indices.
        if (producerCollabActive || producerCollabReleased)
            return UsesEnglishContent()
                ? grade == "D"
                    ? "The producer sent a feature. The vocal sent a scheduling conflict."
                    : "This sounds like a real feature: the beat has an identity, and so does the vocal."
                : grade == "D"
                    ? "制作人发来的是Feat，人声回的是档期冲突。"
                    : "这次听得出是Feat：Beat有自己的身份，人声也没消失。";
        if (releaseTaskRelevanceScore >= 0)
        {
            var performedLyrics = !string.IsNullOrWhiteSpace(ReleaseTranscript)
                ? ReleaseTranscript : ReleaseLyricDraft ?? "";
            var evidenceComment = TaskLyricRelevancePolicy.BuildAudienceFeedback(
                briefIndex, performedLyrics, UsesEnglishContent(),
                releaseTaskRelevanceScore);
            if (!string.IsNullOrWhiteSpace(evidenceComment))
                return evidenceComment;
        }
        if (briefIndex == 0)
            return UsesEnglishContent()
                ? "The label finally has proof of life that isn't the boss saying trust me."
                : "第一首终于不是老板口头说“还活着”了，现在真的有歌了。";
        if (briefIndex == 1)
            return UsesEnglishContent()
                ? "Never saw this basement, but the track somehow made me miss it."
                : grade == "D" ? "Street Story，Story去哪了？"
                    : "我没去过这个地下室，听完居然有点怀念。";
        if (briefIndex == 2)
            return UsesEnglishContent()
                ? grade == "D" ? "Top floor later. Find the beat first."
                    : "Still in the basement, but the lyrics already bought the penthouse."
                : grade == "D" ? "最高点先缓缓，先把拍子跟上。"
                    : "人还在地下室，歌词已经买顶楼了。";
        if (briefIndex == 3)
            return UsesEnglishContent()
                ? grade == "D"
                    ? "They left. The details in this verse left with them."
                    : "The breakup isn't the story. The key by the door is."
                : grade == "D"
                    ? "人走了，这段歌词里的细节也跟着走了。"
                    : "分手不是故事，门边那把没人拿走的钥匙才是。";
        return UsesEnglishContent()
            ? $"At least {CurrentBriefTitle()} sounds like its own chapter."
            : $"至少《{CurrentBriefTitle()}》听起来像自己的章节。";
    }

    private void AddEvidenceCoverageComments(VocalTakeKind takeKind)
    {
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        var flowEvidenceAvailable = takeKind != VocalTakeKind.Missing &&
                                    takeKind != VocalTakeKind.Silent &&
                                    takeKind != VocalTakeKind.Simulated;
        if (lyricEvidenceAvailable && liveComments.Count < releaseCommentTarget)
            AddTaskThemeReleaseReaction();

        if (lyricEvidenceAvailable && !string.IsNullOrWhiteSpace(currentReleaseMotif) &&
            liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@basementangel", CommentPersona.Fan,
                BuildRecurringMotifReaction());

        if (lyricEvidenceAvailable && liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@barcounter_16", CommentPersona.RapHead,
                BuildLyricContentReaction(flowRhymeHits > 0));

        if (liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@808archive", CommentPersona.RapHead,
                BuildBeatContentReaction(beatScore >= 65));

        if (!lyricEvidenceAvailable && flowEvidenceAvailable &&
            liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@pocketwatcher", CommentPersona.RapHead,
                BuildPersonaComment("@pocketwatcher", CommentPersona.RapHead,
                    ReleaseRecordingScore() >= 65, takeKind));

        if (lyricEvidenceAvailable && releaseCount >= 3 &&
            !string.IsNullOrWhiteSpace(currentReleaseMotif) &&
            liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@dayone_dre", CommentPersona.Fan,
                BuildCareerMemoryReaction());

        if (liveComments.Count < releaseCommentTarget)
            AddSongDataReaction();
    }

    private string BuildLyricContentReaction(bool praise)
    {
        var source = ReleaseLyricCommentText;
        var separators = UsesEnglishContent()
            ? new[] { '\r', '\n', '.', '!', '?', ',' }
            : new[] { '\r', '\n', '。', '！', '？', '，' };
        var lines = source.Split(separators, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return BuildPersonaComment("@barcounter_16", CommentPersona.RapHead,
                praise, VocalTakeKind.Performed);
        var anchorIndex = -1;
        var keyword = CurrentKeyword();
        if (!string.IsNullOrWhiteSpace(keyword))
            for (var index = 0; index < lines.Length; index++)
                if (lines[index].IndexOf(keyword,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    anchorIndex = index;
                    break;
                }
        if (anchorIndex < 0)
            anchorIndex = Mathf.Abs(briefIndex + flowRhymeHits) % lines.Length;
        var anchor = lines[anchorIndex].Trim();
        var maxLength = UsesEnglishContent() ? 34 : 18;
        if (anchor.Length > maxLength) anchor = anchor.Substring(0, maxLength).Trim() + "…";
        var motif = CurrentReleaseMotifLabel();
        if (!string.IsNullOrWhiteSpace(motif))
        {
            if (UsesEnglishContent())
                return flowRhymeHits <= 0
                    ? $"\"{anchor}\" has the feeling, but its rhyme got lost before {motif} did."
                    : $"\"{anchor}\" rhymes, but why did {motif} steal the whole video?";
            return flowRhymeHits <= 0
                ? $"“{anchor}”情绪到了，但韵脚没跟上，跑得还没有{motif}快。"
                : $"“{anchor}”押韵能过，但你为什么让{motif}抢走整首歌的镜头？";
        }
        if (producerCollabActive || producerCollabReleased)
        {
            if (UsesEnglishContent())
                return praise
                    ? $"\"{anchor}\" still sounds like your line over the producer's beat."
                    : $"\"{anchor}\" entered the producer's beat, but its landing still has not caught up.";
            return praise
                ? $"“{anchor}”放在制作人的Beat上，听起来还是你自己的句子。"
                : $"“{anchor}”进了制作人的Beat，但落点还没跟它谈拢。";
        }
        if (briefIndex == 0)
        {
            if (UsesEnglishContent())
                return praise
                    ? $"\"{anchor}\" sounds like somebody switched the label sign back on."
                    : $"\"{anchor}\" wants to revive the label, but the next bar is still looking for the keys.";
            return praise
                ? $"“{anchor}”像是把厂牌门口那块坏招牌重新通上电了。"
                : $"“{anchor}”想把厂牌救活，下一句还在门口找钥匙。";
        }
        if (briefIndex == 1)
        {
            if (UsesEnglishContent())
                return praise
                    ? $"\"{anchor}\" feels scraped off an old basement-show flyer."
                    : $"\"{anchor}\" names the history, but nobody in the bar saw it happen.";
            return praise
                ? $"“{anchor}”像是从地下室旧演出海报上刮下来的一句。"
                : $"“{anchor}”说要讲往事，但这段回忆暂时还没有目击者。";
        }
        if (briefIndex == 2)
        {
            if (UsesEnglishContent())
                return praise
                    ? $"\"{anchor}\" turns refusing an ordinary life into a direction."
                    : $"\"{anchor}\" points at the future, but it still needs one real action to become a scene.";
            return praise
                ? $"“{anchor}”把不甘普通写成了一个明确方向。"
                : $"“{anchor}”指着未来，但还差一个实际动作把它变成画面。";
        }
        if (briefIndex == 3)
        {
            if (UsesEnglishContent())
                return praise
                    ? $"\"{anchor}\" hurts because it notices what stayed behind."
                    : $"\"{anchor}\" says heartbreak, but the room still has no fingerprints.";
            return praise
                ? $"“{anchor}”难受的不是人走了，是它看见了人走后留下的东西。"
                : $"“{anchor}”说的是失恋，但屋里暂时还没有留下任何指纹。";
        }
        if (UsesEnglishContent())
            return praise
                ? $"\"{anchor}\" is the line people will pretend they understood first listen."
                : $"First line: fire. Then \"{anchor}\" arrived with no explanation.";
        return praise
            ? $"“{anchor}”就是大家会假装第一遍就听懂的那句。"
            : $"第一句还在认真说话，“{anchor}”突然没打招呼就进来了。";
    }

    private void AddTaskThemeReleaseReaction()
    {
        string[] pool;
        if (UsesEnglishContent())
        {
            if (producerCollabActive || producerCollabReleased)
                pool = new[]
                {
                    "This sounds like a collaboration, not a vocal pasted onto an assignment.",
                    "The producer brought a beat with an identity, and the vocal kept one too.",
                    "Same assigned beat, but the theme still belongs to this verse."
                };
            else if (briefIndex == 0)
                pool = new[]
                {
                    "The label finally has proof of life that isn't just the boss saying trust me.",
                    "The basement sign is still broken, but the comeback notice is officially up.",
                    "This feels like somebody gave a dying label one extension cord."
                };
            else if (briefIndex == 1)
                pool = new[]
                {
                    "The second song is digging through basement history. The peeling wall wants a writing credit.",
                    "This isn't nostalgia. It's an underground-show archive nobody remembered to save.",
                    "Listening to this feels like finding an old show ticket inside the wall."
                };
            else if (briefIndex == 2)
                pool = new[]
                {
                    "Two songs about surviving the room, and now somebody finally looked past the ceiling.",
                    "The label went from proving it exists to planning where it wants to go.",
                    "The basement still leaks, but at least the lyrics have a future now."
                };
            else if (briefIndex == 3)
                pool = new[]
                {
                    "A stranger found the label and handed it a memory they couldn't carry alone.",
                    "The strongest part isn't the breakup. It's every ordinary object that stayed behind.",
                    "This sounds like deleting the photos and still knowing where each one was taken."
                };
            else
                pool = new[]
                {
                    $"This one actually belongs to the {CurrentBriefTitle()} chapter.",
                    $"New song, new problem: {CurrentBriefTitle()} finally has its own fingerprints.",
                    $"The label changed subjects without losing the room it came from."
                };
        }
        else
        {
            if (producerCollabActive || producerCollabReleased)
                pool = new[]
                {
                    "这次不是把人声贴到任务Beat上，听起来真的像合作。",
                    "制作人的Beat有自己的身份，这段人声也没把自己弄丢。",
                    "同一条任务Beat，最后听见的主题还是属于这段Verse。"
                };
            else if (briefIndex == 0)
                pool = new[]
                {
                    "第一首终于不是老板口头说“还活着”了，现在真的有歌了。",
                    "地下室招牌还没修，复活声明倒是先贴出去了。",
                    "这首像给快断电的厂牌接上了一根临时电源。"
                };
            else if (briefIndex == 1)
                pool = new[]
                {
                    "第二首开始翻地下室的旧账了，墙皮这次应该拿联合编剧。",
                    "这不是怀旧，是把没人保存的地下演出档案唱了出来。",
                    "听完像从墙缝里捡到一张旧演出的票根。"
                };
            else if (briefIndex == 2)
                pool = new[]
                {
                    "前两首还在想办法活下来，这首终于开始抬头看天花板外面。",
                    "厂牌从证明自己存在，走到了盘算以后要去哪。",
                    "地下室还在漏水，但歌词总算开始有未来了。"
                };
            else if (briefIndex == 3)
                pool = new[]
                {
                    "第一次有陌生听众把自己的回忆交给厂牌，这首不只是你自己的事了。",
                    "最难受的不是分手，是那些普通东西还留在原来的位置。",
                    "像是删完照片以后，仍然记得每一张是在哪里拍的。"
                };
            else
                pool = new[]
                {
                    $"这次终于不是上一首换个标题，《{CurrentBriefTitle()}》有自己的指纹。",
                    $"新任务换了新问题，《{CurrentBriefTitle()}》听起来不是旧评论的续集。",
                    "厂牌换了话题，但还听得出它是从哪间屋里出来的。"
                };
        }

        var start = Mathf.Abs(releaseGeneration * 3 + briefIndex + releaseCount) % pool.Length;
        var chosen = pool[start];
        for (var offset = 0; offset < pool.Length; offset++)
        {
            var candidate = pool[(start + offset) % pool.Length];
            if (ReleaseCommentAlreadyUsed(candidate)) continue;
            chosen = candidate;
            break;
        }
        AddReleaseComment("@dayone_dre", CommentPersona.Fan, chosen);
    }

    private string BuildRecurringMotifReaction()
    {
        var motif = CurrentReleaseMotifLabel();
        if (UsesEnglishContent())
        {
            if (currentReleaseMotifCount >= 10)
                return $"BREAKING: {motif} has officially joined UNDERGO. Royalty talks failed.";
            if (currentReleaseMotifCount >= 5)
                return $"{motif} again. I'm starting to think it actually owns the label.";
            if (currentReleaseMotifCount >= 2)
                return $"{motif} came back. At this point it needs a feature credit.";
            if (currentReleaseMotif == "cockroach")
                return "Somebody finally wrote the cockroach struggle anthem. The label has a new landlord.";
            if (currentReleaseMotif == "fridge")
                return "Why is the fridge in the lyrics, and why did it somehow win best verse?";
            if (currentReleaseMotif == "microwave")
                return "The microwave has a verse now. I still don't.";
            if (currentReleaseMotif == "toaster")
                return "The toaster got character development before half this label.";
            if (currentReleaseMotif == "sandwich")
                return "The sandwich entered as a prop and left as the emotional center.";
            return $"Why is {motif} in the lyrics? Worse: why is it the memorable part?";
        }

        if (currentReleaseMotifCount >= 10)
            return $"紧急通知：{motif}正式加入UNDERGO，版税谈判已经失败。";
        if (currentReleaseMotifCount >= 5)
            return $"又是{motif}。我开始怀疑这个厂牌真正的老板是它。";
        if (currentReleaseMotifCount >= 2)
            return $"{motif}又回来了。再出现一次就该给它标feat.了。";
        if (currentReleaseMotif == "cockroach")
            return "终于有人写出了蟑螂的奋斗史，厂牌产权要重新谈了。";
        if (currentReleaseMotif == "fridge")
            return "为什么歌词里有冰箱？更离谱的是，本场最佳Verse是它的。";
        if (currentReleaseMotif == "microwave")
            return "微波炉都有Verse了，我还没有。";
        if (currentReleaseMotif == "toaster")
            return "烤面包机比厂牌一半的人先拥有了人物弧光。";
        if (currentReleaseMotif == "sandwich")
            return "三明治本来只是道具，唱到最后成了情感核心。";
        return $"为什么歌词里有{motif}？更奇怪的是，我只记住了它。";
    }

    private string BuildCareerMemoryReaction()
    {
        var motif = CurrentReleaseMotifLabel();
        if (UsesEnglishContent())
            return releaseCount >= 6
                ? $"The first song wanted a dream. Now we're negotiating screen time with {motif}. Growth."
                : $"A few releases ago this was a serious label. Now {motif} has lore.";
        return releaseCount >= 6
            ? $"第一首还在认真写梦想，现在已经开始和{motif}谈戏份了。成长太快。"
            : $"几首歌以前这还是个严肃厂牌，现在{motif}已经有背景故事了。";
    }

    private void AddSongDataReaction()
    {
        var bpm = beatBpms[Mathf.Clamp(beatIndex, 0, beatBpms.Length - 1)];
        var melodyDna = CalculateMelodyAttributes();
        if (melodyDna.catchy >= 80 && melodyDna.catchy >= melodyDna.emotion &&
            melodyDna.catchy >= melodyDna.groove)
        {
            AddReleaseComment("@hook_stuck", CommentPersona.Fan,
                UsesEnglishContent()
                    ? "Why is this melody still looping in my head?"
                    : "妈的，这个旋律怎么一直在我脑子里循环。");
            return;
        }
        if (melodyDna.emotion >= 80 && melodyDna.emotion > melodyDna.catchy)
        {
            AddReleaseComment("@nightbus.mp3", CommentPersona.Fan,
                UsesEnglishContent()
                    ? "I may not loop the whole track, but that melody in the second half cuts deep."
                    : "不一定会循环听，但后半段那个旋律真有点扎。");
            return;
        }
        if (melodyDna.groove >= 80)
        {
            AddReleaseComment("@pocketwatcher", CommentPersona.RapHead,
                UsesEnglishContent()
                    ? "The beat came in and my head started nodding by itself."
                    : "这个Beat一进来，头自己开始点了。");
            return;
        }
        if (flowRhymeHits <= 0)
        {
            AddReleaseComment("@pocketwatcher", CommentPersona.RapHead,
                UsesEnglishContent()
                    ? "The emotion arrived. The rhyme missed the bus and stopped replying."
                    : "兄弟的情绪到了，韵脚没跟上，它半路迷路了。");
            return;
        }
        if (bpm <= 96)
        {
            AddReleaseComment("@nightbus.mp3", CommentPersona.Fan,
                UsesEnglishContent()
                    ? "Perfect for 2 a.m., rain, bad decisions, and repairing a laptop."
                    : "适合凌晨两点、下雨、怀疑人生，以及修电脑。");
            return;
        }
        if (bpm >= 128)
        {
            AddReleaseComment("@dayone_dre", CommentPersona.Fan,
                UsesEnglishContent()
                    ? "I don't know what happened, but my chair started moving on its own."
                    : "我不知道发生了什么，但我的椅子已经开始自己动了。");
        }
    }

    private string BuildBeatContentReaction(bool praise)
    {
        if (IsProducerCollabRelease())
            return UsesEnglishContent()
                ? praise
                    ? "The beat was ready. Your vocal followed it this time."
                    : "The beat was ready. Your vocal still showed up late."
                : praise
                    ? "这个 Beat 没问题。你的人声这次跟上了。"
                    : "这个 Beat 没问题。你的人声还是晚了。";
        var production = EnsureBeatProductionScore(
            SelectedReleaseMusicFile());
        if (production != null && production.instrumentalSourceCount > 0)
            return BuildInstrumentalProductionReaction(production, praise);
        if (IsPurchasedMasteredBeatRelease())
            return UsesEnglishContent()
                ? praise
                    ? "The purchased instrumental arrived ready. Your vocal followed it."
                    : "The instrumental arrived mastered. Your vocal still treated it like a rough demo."
                : praise
                    ? "买来的伴奏是成品。你的人声这次跟上了。"
                    : "伴奏交付时已经是成品了，你的人声还是把它唱成了草稿。";

        var kickHits = CountReleasePatternHits(0);
        var snareHits = CountReleasePatternHits(1);
        var hatHits = CountReleasePatternHits(2);
        var bassHits = bassTrackUnlocked ? CountReleasePatternHits(4) : 0;

        if (UsesEnglishContent())
        {
            if (kickHits == 0) return "This loop has no kick. Add one.";
            if (snareHits == 0) return "This loop has no snare. Add one on two or four.";
            if (hatHits == 0) return "There is no hi-hat. Add a few hits.";
            if (bassTrackUnlocked && bassHits == 0)
                return "The bass track is unlocked but empty. Add one note.";
            if (hatHits >= 12) return "The hi-hat is too dense. Remove a few hits.";
            if (kickHits >= 7) return "There are too many kicks. Remove two.";
            if (praise && kickHits >= 2 && snareHits >= 2)
                return "The kick and snare timing is right. Keep it.";
            return praise
                ? "The drums do not cover the vocal. Keep them."
                : "Every drum is present, but the timing does not match.";
        }

        if (kickHits == 0) return "这段循环没有Kick。加一颗。";
        if (snareHits == 0) return "这段循环没有Snare。二拍或四拍加一颗。";
        if (hatHits == 0) return "这段循环没有Hi-Hat。加几颗。";
        if (bassTrackUnlocked && bassHits == 0)
            return "低音轨是空的。加一个音。";
        if (hatHits >= 12) return "Hi-Hat太密。删几个。";
        if (kickHits >= 7) return "Kick太多。删两颗。";
        if (praise && kickHits >= 2 && snareHits >= 2)
            return "Kick和Snare拍点对。这个可以留。";
        return praise
            ? "这段鼓没抢人声。可以留。"
            : "鼓点都在，但拍点各走各的。";
    }

    private string BuildInstrumentalProductionReaction(
        BeatProductionScoreData production, bool praise)
    {
        var values = new[]
        {
            production.rhythm / 30f,
            production.patternStructure / 25f,
            production.arrangement / 15f,
            production.soundDesign / 15f,
            production.technical / 10f,
            production.compatibility / 5f
        };
        var selected = 0;
        for (var index = 1; index < values.Length; index++)
            if (praise ? values[index] > values[selected] :
                values[index] < values[selected]) selected = index;

        if (UsesEnglishContent())
        {
            if (praise)
            {
                if (selected == 0) return "The instrumental groove has a clear center. Keep it.";
                if (selected == 1) return "The pattern repeats with intent and changes without losing its shape.";
                if (selected == 2) return "Every non-vocal layer has a job. The arrangement reads clearly.";
                if (selected == 3) return "The sound palette has an identity without borrowing one from the vocal.";
                if (selected == 4) return "The instrumental bus is loud, clean, and still has room to move.";
                return "The instrumental layers agree on tempo instead of fighting for it.";
            }
            if (selected == 0) return "The instrumental has sounds, but no rhythmic center.";
            if (selected == 1) return "The pattern changes, but it never establishes a motif worth changing.";
            if (selected == 2) return "Too many instrumental layers are occupying the same job.";
            if (selected == 3) return "The sounds work separately, but the beat has no identity yet.";
            if (selected == 4) return "The instrumental bus is losing points to loudness, clipping, or flat dynamics.";
            return "The non-vocal layers are fighting over tempo and energy.";
        }

        if (praise)
        {
            if (selected == 0) return "伴奏的律动重心很清楚，这个可以留。";
            if (selected == 1) return "Pattern有明确母题，变化以后仍然听得出原来的形状。";
            if (selected == 2) return "每个非人声层都有自己的工作，编排很清楚。";
            if (selected == 3) return "这套音色不用靠人声，也已经有自己的辨识度。";
            if (selected == 4) return "伴奏总线够响、够干净，同时还留着动态。";
            return "非人声素材的速度和能量是对得上的。";
        }
        if (selected == 0) return "伴奏里有声音，但还没有明确的节奏重心。";
        if (selected == 1) return "Pattern一直在变，但还没先建立一个能被听懂的母题。";
        if (selected == 2) return "太多伴奏层在做同一件事，编排挤在一起了。";
        if (selected == 3) return "这些声音单独能用，但组合起来还没有身份。";
        if (selected == 4) return "伴奏总线在响度、削波或动态上丢分了。";
        return "非人声素材正在争抢速度和能量。";
    }

    private int CountReleasePatternHits(int track)
    {
        if (track < 0 || track >= pattern.GetLength(0)) return 0;
        var hits = 0;
        for (var step = 0; step < pattern.GetLength(1); step++)
            if (pattern[track, step]) hits++;
        return hits;
    }

    private string ReleaseBeatEvidenceSummary()
    {
        if (IsProducerCollabRelease())
            return UsesEnglishContent()
                ? "the final master includes the producer's task beat; remixing is allowed; evaluate the submitted production"
                : "成品包含制作人的任务 Beat；允许二次混音，按提交的实际作品评价";
        var production = EnsureBeatProductionScore(
            SelectedReleaseMusicFile());
        if (production != null && production.instrumentalSourceCount > 0)
            return UsesEnglishContent()
                ? $"instrumental-only analysis from {production.instrumentalSourceCount} non-vocal source(s): " +
                  $"groove {production.rhythm}/30, pattern structure {production.patternStructure}/25, " +
                  $"arrangement {production.arrangement}/15, sound design {production.soundDesign}/15, " +
                  $"technical {production.technical}/10, compatibility {production.compatibility}/5; " +
                  $"hidden randomness {production.randomnessScore:0.00}; BEAT total {production.total}/100; " +
                  "vocal and adlib excluded"
                : $"基于 {production.instrumentalSourceCount} 个非人声素材的独立分析：" +
                  $"律动 {production.rhythm}/30，Pattern结构 {production.patternStructure}/25，" +
                  $"编排 {production.arrangement}/15，音色 {production.soundDesign}/15，" +
                  $"技术 {production.technical}/10，兼容 {production.compatibility}/5；" +
                  $"内部随机度 {production.randomnessScore:0.00}；BEAT 总分 {production.total}/100；" +
                  "人声与 Adlib 不参与";
        if (IsPurchasedMasteredBeatRelease())
            return UsesEnglishContent()
                ? "licensed store beat; decoded audio could not be analyzed, so no purchase or mastered-status bonus was awarded"
                : "商店购买的完整成品伴奏无法完成音频分析，因此不因购买或母带状态获得额外分数";

        var kickHits = CountReleasePatternHits(0);
        var snareHits = CountReleasePatternHits(1);
        var hatHits = CountReleasePatternHits(2);
        var melodyHits = CountReleasePatternHits(3);
        var melodyDna = CalculateMelodyAttributes();
        if (UsesEnglishContent())
        {
            var bassEvidence = bassTrackUnlocked
                ? $", 808/bass {CountReleasePatternHits(4)}"
                : ", 808/bass track locked";
            return $"player-authored 16-step loop: kick {kickHits}, snare {snareHits}, " +
                   $"hi-hat {hatHits}, melody {melodyHits}{bassEvidence}; " +
                   $"melody DNA groove {melodyDna.groove}, emotion {melodyDna.emotion}, " +
                   $"catchy {melodyDna.catchy}, direction {MelodyProductionDirection()}";
        }

        var chineseBassEvidence = bassTrackUnlocked
            ? $"，808/低音 {CountReleasePatternHits(4)} 格"
            : "，808/低音轨未解锁";
        return $"玩家自制16格循环：Kick {kickHits} 格，Snare {snareHits} 格，" +
               $"Hi-Hat {hatHits} 格，旋律 {melodyHits} 格{chineseBassEvidence}；" +
               $"旋律DNA Groove {melodyDna.groove}，Emotion {melodyDna.emotion}，" +
               $"Catchy {melodyDna.catchy}，方向 {MelodyProductionDirection()}";
    }

    private string PickCommentAuthor(CommentPersona persona, int sequence)
    {
        var ids = persona == CommentPersona.Fan ? FanCommentIds :
            persona == CommentPersona.Hater ? HaterCommentIds :
            persona == CommentPersona.Casual ? CasualCommentIds : RapHeadCommentIds;
        var index = Mathf.Abs(releaseGeneration * 7 + briefIndex * 3 +
                              sequence + UnityEngine.Random.Range(0, ids.Length)) % ids.Length;
        for (var offset = 0; offset < ids.Length; offset++)
        {
            var candidateIndex = (index + offset) % ids.Length;
            if (!liveCommentAuthors.Contains(ids[candidateIndex]))
                return ids[candidateIndex];
        }
        if (liveCommentAuthors.Count > 0 && ids[index] == liveCommentAuthors[liveCommentAuthors.Count - 1])
            index = (index + 1) % ids.Length;
        return ids[index];
    }

    private string ResolveCommentAuthor(string requested, CommentPersona persona, int sequence)
    {
        if (!liveCommentAuthors.Contains(requested)) return requested;
        return PickCommentAuthor(persona, sequence);
    }

    private static string PickCommentLine(params string[] lines)
    {
        return lines[UnityEngine.Random.Range(0, lines.Length)];
    }

    private string BuildPersonaComment(string author, CommentPersona persona,
        bool praise, VocalTakeKind takeKind)
    {
        if (takeKind == VocalTakeKind.Unknown) return UnknownVocalComment(persona);
        if (!UsesEnglishContent())
            return BuildChinesePersonaComment(author, persona, praise, takeKind);

        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
        {
            if (persona == CommentPersona.Casual)
                return "Wait, was there supposed to be a vocal?";
            if (persona == CommentPersona.Fan)
            {
                if (author == "@dayone_dre")
                    return "The mic was off. I'm calling this a teaser.";
                if (author == "@basementangel")
                    return "No vocal today. I'm guarding the empty beat anyway.";
                return "I heard no voice, but I already pre-saved the comeback.";
            }
            if (persona == CommentPersona.Hater)
            {
                if (author == "@skipbutton")
                    return "The beat showed up. You didn't.";
                if (author == "@refundmyears")
                    return "There was no vocal and I still want my silence refunded.";
                return "The waveform filed a missing-person report.";
            }
            if (author == "@barcounter_16")
                return "No audible bars. The bar counter has entered sleep mode.";
            if (author == "@pocketwatcher")
                return "No delivery to judge. The pocket is still waiting outside.";
            return "No vocal take. The beat wins by default.";
        }

        if (praise && ReleaseGrade() == "S" && UnityEngine.Random.value < .28f)
            return "This better be on the GTA VI radio.";

        if (persona == CommentPersona.Fan)
        {
            if (author == "@dayone_dre")
                return praise
                    ? "Been here since the mic was still for sale."
                    : "The next one is definitely the one.";
            if (author == "@basementangel")
                return praise
                    ? "UNDERGO survived another upload. We won."
                    : "I'm defending this with my life. Don't ask why.";
            return praise
                ? "That second line had no reason to hit that hard."
                : "It's not bad. It's early.";
        }

        if (persona == CommentPersona.Hater)
        {
            var motif = CurrentReleaseMotifLabel();
            if (praise)
            {
                if (author == "@skipbutton") return "I came here to hate, but the hook filed an appeal.";
                if (author == "@refundmyears") return "I was ready to roast this. The chorus is annoyingly employed.";
                return string.IsNullOrWhiteSpace(motif)
                    ? "This account was clearly hacked by someone talented."
                    : $"I refuse to admit {motif} made the song better.";
            }
            if (author == "@skipbutton") return "Two questions: why, and why did I play it twice?";
            if (author == "@refundmyears") return "The emotion arrived. Quality said it was working from home.";
            return string.IsNullOrWhiteSpace(motif)
                ? "The confidence is loud enough to hide several crimes."
                : $"The plot lost me, but apparently {motif} has top billing now.";
        }

        if (author == "@barcounter_16")
        {
            var motif = CurrentReleaseMotifLabel();
            if (!string.IsNullOrWhiteSpace(motif))
                return praise
                    ? $"Rhyme: solid. Story: moving. {motif}: somehow the lead actor."
                    : $"The rhyme needs work, but {motif} already has a press tour.";
            return praise
                ? PickCommentLine("The third bar pulled the whole verse out of the river.",
                    "Those rhymes finally met without a mutual friend.")
                : PickCommentLine("Four bars entered. One bar made it out.",
                    "These rhymes keep saying the next bar will do the dishes.");
        }
        if (author == "@pocketwatcher")
            return praise
                ? PickCommentLine("You found the pocket. Don't tell your old songs.",
                    "The vocal and beat finally accepted each other's follow request.")
                : PickCommentLine("The beat and vocal are in different time zones.",
                    "The vocal chased the beat for two blocks and still missed it.");
        return BuildBeatContentReaction(praise);
    }

    private string BuildChinesePersonaComment(string author, CommentPersona persona,
        bool praise, VocalTakeKind takeKind)
    {
        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
        {
            if (persona == CommentPersona.Casual)
                return "等等，这里本来应该有人声吗？";
            if (persona == CommentPersona.Fan)
            {
                if (author == "@dayone_dre")
                    return "麦没开，我先把这次算作预告片。";
                if (author == "@basementangel")
                    return "今天人声没来，我先替你把空拍守住。";
                return "没听见你，但我已经提前收藏了复出现场。";
            }
            if (persona == CommentPersona.Hater)
            {
                if (author == "@skipbutton")
                    return "Beat到了，你本人还在路上。";
                if (author == "@refundmyears")
                    return PickCommentLine("人呢", "？？？？",
                        "bro forgot the vocals", "我耳机坏了？");
                return "波形图已经替你发了寻人启事。";
            }
            if (author == "@barcounter_16")
                return "没有能数的Bar，计数器先进入休眠。";
            if (author == "@pocketwatcher")
                return PickCommentLine("没唱？", "哥们开麦",
                    "vocals left the chat", "？？声音呢");
            return "没有有效人声，这轮只能判Beat单方面获胜。";
        }

        if (praise && ReleaseGrade() == "S" && UnityEngine.Random.value < .28f)
            return "这首最好赶紧出现在游戏电台里。";

        if (persona == CommentPersona.Fan)
        {
            if (author == "@dayone_dre")
                return praise ? "麦克风还在二手转卖的时候我就在了。" : "下一首肯定就是那一首。";
            if (author == "@basementangel")
                return praise ? "UNDERGO又撑过一次上传，我们赢了。" : "我用命维护这首，别问原因。";
            return praise ? "第二句没必要这么狠，真的。" : "不算难听，只能说还在发育。";
        }

        if (persona == CommentPersona.Hater)
        {
            var motif = CurrentReleaseMotifLabel();
            if (praise)
            {
                if (author == "@skipbutton") return "我是来骂的，但副歌提交了申诉。";
                if (author == "@refundmyears") return "本来想喷，结果副歌有点洗脑，先举报了。";
                return string.IsNullOrWhiteSpace(motif)
                    ? "这个账号明显被一个会唱的人盗了。"
                    : $"我拒绝承认{motif}真的让这首歌变好听了。";
            }
            if (author == "@skipbutton") return "听完有两个问题：为什么，以及为什么我又放了一遍？";
            if (author == "@refundmyears") return "情绪到了，质量说今天居家办公。";
            return string.IsNullOrWhiteSpace(motif)
                ? "自信大到足够遮住好几个事故现场。"
                : $"剧情我没看懂，但{motif}好像已经是一番了。";
        }

        if (author == "@barcounter_16")
        {
            var motif = CurrentReleaseMotifLabel();
            if (!string.IsNullOrWhiteSpace(motif))
                return praise
                    ? $"押韵能过，故事能走，{motif}莫名其妙成了主演。"
                    : $"韵脚还在迷路，{motif}已经开始跑宣传了。";
            return praise
                ? PickCommentLine("第三句把整段verse从水里捞出来了。",
                    "这次押韵不是亲戚介绍的，自己认识了。")
                : PickCommentLine("四句进去，只有一句活着出来。",
                    "这些押韵像室友轮流洗碗，谁都说下一句来。");
        }
        if (author == "@pocketwatcher")
            return praise
                ? PickCommentLine("这次找到pocket了，先别告诉以前的你。",
                    "人声终于和Beat互加好友了。")
                : PickCommentLine("Beat和人声活在两个时区。",
                    "人声追了Beat两条街，最后还是没赶上。");
        return BuildBeatContentReaction(praise);
    }

    private void AddReleaseComment(string author, CommentPersona persona,
        string comment, bool allowRecentRepeat = false,
        ReleaseCommentTrace trace = null,
        [CallerMemberName] string sourceMethod = "")
    {
        trace = trace ?? SpecialEventTrace(sourceMethod, "", sourceMethod);
        trace.planInstanceId = string.IsNullOrWhiteSpace(trace.planInstanceId)
            ? activeReleaseDiscussionPlanInstanceId : trace.planInstanceId;
        if (!string.IsNullOrWhiteSpace(activeReleaseDiscussionPlanInstanceId) &&
            !string.Equals(trace.planInstanceId,
                activeReleaseDiscussionPlanInstanceId,
                StringComparison.Ordinal))
        {
            Debug.LogError("Comment from a stale discussion plan was blocked. " +
                           $"ReleaseId={CurrentReleaseTraceId()} " +
                           $"Expected={activeReleaseDiscussionPlanInstanceId} " +
                           $"Actual={trace.planInstanceId}");
            return;
        }
        trace.sourceMethod = string.IsNullOrWhiteSpace(trace.sourceMethod)
            ? sourceMethod : trace.sourceMethod;
        trace.specialEvent =
            trace.sourceType == ReleaseCommentSourceType.SpecialEvent;
        if (string.IsNullOrWhiteSpace(trace.rawTemplate) && trace.specialEvent)
            trace.rawTemplate = comment ?? "";
        if (string.IsNullOrWhiteSpace(trace.filledText))
            trace.filledText = comment ?? "";
        if (string.IsNullOrWhiteSpace(trace.humanObservation) &&
            !trace.specialEvent)
            trace.humanObservation = HumanObservationForTemplate(
                trace, trace.rawTemplate);
        var listenerReaction =
            trace.sourceType == ReleaseCommentSourceType.ListenerReaction;
        var discussion = !trace.specialEvent && !listenerReaction;
        if (discussion)
        {
            if (ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(comment,
                    UsesEnglishContent()))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Repeated stance/replay prefix");
                trace.fallbackUsed = true;
                trace.fallbackSource = "NaturalDiscussionFallback";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count + 11);
            }
            if (!UsesEnglishContent() &&
                ReleaseAudienceCommentPolicy.IsLikelyEnglishOnly(comment))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Unexpected English in Chinese discussion");
                trace.fallbackUsed = true;
                trace.fallbackSource = "NaturalDiscussionFallback";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count);
            }
            if (ReleaseAudienceCommentPolicy.ContainsSystemLanguage(comment))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Discussion contained internal system language");
                trace.fallbackUsed = true;
                trace.fallbackSource = "NaturalDiscussionFallback";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count + 17);
            }
            if (!string.IsNullOrWhiteSpace(trace.factKind) &&
                Enum.TryParse(trace.wordingLevel, true,
                    out ListenerWordingLevel wordingLevel))
            {
                string technicalityReason;
                if (!ReleaseListenerWordingPolicy
                    .ValidateTechnicalityForPersona(comment, wordingLevel,
                        UsesEnglishContent(), out technicalityReason))
                {
                    trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                    trace.fallbackReason = AppendTraceReason(
                        trace.fallbackReason, technicalityReason);
                    trace.fallbackUsed = true;
                    trace.fallbackSource = "ReleaseListenerWordingPolicy";
                    if (Enum.TryParse(trace.factKind, true,
                            out PerceptionFactKind factKind))
                        comment = ReleaseListenerWordingPolicy.SafeFallback(
                            factKind, wordingLevel, UsesEnglishContent());
                }
                trace.technicalityValidation = technicalityReason;
            }
            if (UsesEnglishContent() &&
                (ReleaseAudienceCommentPolicy
                     .LooksLikeMeaninglessEnglishNounNumber(comment) ||
                 ReleaseAudienceCommentPolicy.EnglishSlangCount(comment) > 2 ||
                 ReleaseAudienceCommentPolicy.EmojiCount(comment) > 2 ||
                 ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish(comment) &&
                 !EnglishGenericCommentBudgetAvailable() &&
                 trace.sourceType != ReleaseCommentSourceType.GradeOverlay &&
                 string.IsNullOrWhiteSpace(trace.gradeSentiment)))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "English internet-voice validation failed");
                trace.fallbackUsed = true;
                trace.fallbackSource = "EnglishInternetVoiceLayer";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count + 23);
            }
            if (ReleaseCommentAlreadyUsed(comment, true) ||
                HasOverlappingDiscussionFact(trace, comment))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Final discussion duplicate/overlap guard");
                trace.fallbackUsed = true;
                trace.fallbackSource = "NaturalDiscussionFallback";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count + 31);
            }
            if (ReleaseListenerWordingPolicy.IsQuestionStyle(comment,
                    UsesEnglishContent()) && releaseQuestionStyleCount >=
                ReleaseListenerWordingPolicy.QuestionStyleLimit(
                    releaseCommentTarget))
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Question-style session budget exceeded");
                trace.fallbackUsed = true;
                trace.fallbackSource = "ReleaseListenerWordingPolicy";
                if (Enum.TryParse(trace.factKind, true,
                        out PerceptionFactKind factKind) &&
                    Enum.TryParse(trace.wordingLevel, true,
                        out ListenerWordingLevel questionWordingLevel))
                    comment = ReleaseListenerWordingPolicy.SafeFallback(
                        factKind, questionWordingLevel, UsesEnglishContent());
                else
                    comment = UsesEnglishContent()
                        ? "gave this another listen" : "又听了一遍才注意到这块";
            }
        }
        else if (trace.specialEvent)
        {
            comment = EnsureChineseReleaseComment(author, persona, comment);
            if (ReleaseAudienceCommentPolicy.ContainsSystemLanguage(comment))
                comment = CommunitySystemLanguageFallback(author, persona);
            comment = ResolveUniqueReleaseComment(author, persona, comment,
                allowRecentRepeat);
        }
        else
        {
            // Reaction-pool entries are already final display text. Keep only
            // language and duplicate guards here; evidence-backed discussion
            // validation would incorrectly reject valid posts such as “？”.
            comment = EnsureChineseReleaseComment(author, persona, comment);
            comment = ResolveUniqueReleaseComment(author, persona, comment,
                allowRecentRepeat);
        }
        var takeKind = AnalyzeVocalTake(out _, out _);
        var reliableAudibleVocal = takeKind == VocalTakeKind.Performed ||
                                   takeKind == VocalTakeKind.Unscripted ||
                                   takeKind == VocalTakeKind.Fragmented;
        var verifiedMissingVocalTopic =
            string.Equals(trace.topicKind,
                DiscussionTopicKind.MissingVocal.ToString(),
                StringComparison.OrdinalIgnoreCase) &&
            (takeKind == VocalTakeKind.Missing ||
             takeKind == VocalTakeKind.Silent);
        var master = SelectedReleaseMusicFile();
        var multipleAudibleElements = reliableAudibleVocal &&
                                      ReleaseHasAudibleBeat(master) ||
                                      ReleaseAudibleBeatElementCount(master) >= 2;
        if (!reliableAudibleVocal &&
            (ReleaseAudienceCommentPolicy.ClaimsUnverifiedMissingVocalCause(
                 comment) && !verifiedMissingVocalTopic ||
             ReleaseAudienceCommentPolicy.RequiresAudibleVocal(comment) &&
             !(verifiedMissingVocalTopic && takeKind == VocalTakeKind.Silent) ||
             ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(
                 comment) &&
             (!multipleAudibleElements ||
              !ReleaseAudienceCommentPolicy.DescribesBeatInternalCollision(
                  comment))))
        {
            trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
            trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                "Comment required unconfirmed audible elements");
            trace.fallbackUsed = true;
            trace.fallbackSource = "NaturalDiscussionFallback";
            comment = NaturalDiscussionFallback(null,
                StableCommentSeed(author) + liveComments.Count + 43);
        }
        if ((takeKind == VocalTakeKind.Performed || takeKind == VocalTakeKind.Unscripted ||
             takeKind == VocalTakeKind.Fragmented || takeKind == VocalTakeKind.Unknown) &&
            ReleaseAudienceCommentPolicy.ClaimsNoVocal(comment))
        {
            if (discussion)
            {
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    "Discussion contradicted audible vocal evidence");
                trace.fallbackUsed = true;
                trace.fallbackSource = "NaturalDiscussionFallback";
                comment = NaturalDiscussionFallback(trace,
                    StableCommentSeed(author) + liveComments.Count + 47);
            }
            else
                comment = ResolveUniqueReleaseComment(author, persona,
                    UnknownVocalComment(persona), allowRecentRepeat);
        }
        if (ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(comment) &&
            !HasVerifiedMixCollisionEvidence(trace))
        {
            trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
            trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                "Crowded/layer-collision language lacked a verified MixCollision topic");
            trace.fallbackUsed = true;
            trace.fallbackSource = "NaturalDiscussionFallback";
            comment = NaturalDiscussionFallback(null,
                StableCommentSeed(author) + liveComments.Count + 53);
        }
        if (discussion && !string.IsNullOrWhiteSpace(trace.factKind) &&
            Enum.TryParse(trace.factKind, true,
                out PerceptionFactKind finalFactKind) &&
            Enum.TryParse(trace.wordingLevel, true,
                out ListenerWordingLevel finalWordingLevel))
        {
            string finalTechnicalityReason;
            if (!ReleaseListenerWordingPolicy.ValidateTechnicalityForPersona(
                    comment, finalWordingLevel, UsesEnglishContent(),
                    out finalTechnicalityReason))
            {
                comment = ReleaseListenerWordingPolicy.SafeFallback(
                    finalFactKind, finalWordingLevel, UsesEnglishContent());
                trace.sourceType = ReleaseCommentSourceType.DiscussionFallback;
                trace.fallbackUsed = true;
                trace.fallbackSource = "ReleaseListenerWordingPolicy";
                trace.fallbackReason = AppendTraceReason(trace.fallbackReason,
                    finalTechnicalityReason);
            }
            trace.technicalityValidation = "PASS";
        }
        if (ReleaseListenerWordingPolicy.IsQuestionStyle(comment,
                UsesEnglishContent()))
            releaseQuestionStyleCount++;
        liveCommentAuthors.Add(author);
        liveCommentPersonas.Add(persona);
        liveComments.Add(comment);
        // Release threads use one independent audience post per row. Keep an
        // empty compatibility slot so hot-reloaded state stays index-aligned,
        // but do not generate nested replies.
        liveCommentReplies.Add("");
        trace.releaseId = CurrentReleaseTraceId();
        trace.chosenAccount = author;
        trace.fallbackUsed = trace.fallbackUsed ||
            trace.sourceType == ReleaseCommentSourceType.DiscussionFallback;
        if (trace.fallbackUsed && string.IsNullOrWhiteSpace(trace.fallbackSource))
            trace.fallbackSource = "NaturalDiscussionFallback";
        if (trace.aiUsed && trace.aiFailed &&
            string.IsNullOrWhiteSpace(trace.aiRejectedReason))
            trace.aiRejectedReason = trace.fallbackReason ?? "";
        trace.finalText = comment;
        liveCommentTraces.Add(trace);
        if (!string.IsNullOrWhiteSpace(trace.occupiedFamily))
            occupiedDiscussionFamilies.Add(trace.occupiedFamily);
        LogReleaseCommentTrace(trace, liveComments.Count - 1);
        TraceMixCollisionDebug(trace, comment);
        commenterAppearanceCounts[author] = CommenterAppearanceCount(author) + 1;
        RememberReleaseComment(comment);
        if (briefIndex >= 0 && briefIndex < completedTasks.Length &&
            completedTasks[briefIndex] &&
            string.IsNullOrWhiteSpace(completedTaskAudienceComments[briefIndex]))
            completedTaskAudienceComments[briefIndex] = author + "：" + comment;
        releaseCommentFirstVisible = Mathf.Max(0, liveComments.Count - 4);
    }

    private static string AppendTraceReason(string current, string next) =>
        string.IsNullOrWhiteSpace(current) ? next : current + "; " + next;

    private bool HasVerifiedMixCollisionEvidence(ReleaseCommentTrace trace) =>
        trace != null && string.Equals(trace.topicKind,
            DiscussionTopicKind.MixCollision.ToString(),
            StringComparison.OrdinalIgnoreCase) &&
        activeReleaseAudiencePerception?.mixCollisionTriggered == true &&
        activeReleaseDiscussionProfile?.topics?.Any(topic => topic != null &&
            topic.kind == DiscussionTopicKind.MixCollision) == true;

    private bool EnglishGenericCommentBudgetAvailable()
    {
        var maximum = Mathf.Max(1,
            Mathf.FloorToInt(releaseCommentTarget * .30f));
        var used = liveComments.Count(
            ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish);
        return used < maximum;
    }

    private ReleaseCommentTrace SpecialEventTrace(string eventName,
        string occupiedFamily, string templateSource)
    {
        return new ReleaseCommentTrace
        {
            planInstanceId = activeReleaseDiscussionPlanInstanceId,
            sourceType = ReleaseCommentSourceType.SpecialEvent,
            specialEvent = true,
            eventName = eventName ?? "SpecialEvent",
            sourceMethod = templateSource ?? "",
            occupiedFamily = occupiedFamily ?? "",
            templateSource = templateSource ?? ""
        };
    }

    private string CurrentReleaseTraceId() =>
        $"release-{releaseCount}-generation-{releaseGeneration}";

    private bool ReleaseCommentTraceActive() =>
        releaseCommentTraceEnabled && (Application.isEditor || Debug.isDebugBuild);

    private void TraceReleaseCommentHeader()
    {
        if (!ReleaseCommentTraceActive()) return;
        Debug.Log("=== RELEASE COMMENT SESSION ===\n\n" +
                  "ReleaseId:\n" + CurrentReleaseTraceId() + "\n\n" +
                  "PlanInstanceId:\n" +
                  TraceValue(activeReleaseDiscussionPlanInstanceId) + "\n\n" +
                  "LifecycleSource:\n" +
                  TraceValue(activeReleaseCommentLifecycleSource) + "\n\n" +
                  "TargetCount:\n" + releaseCommentTarget + "\n\n" +
                  "ForceDiscussionOffline:\n" +
                  TraceBool(forceDiscussionOffline));
    }

    private void TraceReleaseDiscussionPlan()
    {
        if (!ReleaseCommentTraceActive() ||
            activeReleaseDiscussionProfile?.topics == null)
            return;
        var builder = new StringBuilder("=== DISCUSSION PLAN TRACE ===\n\n");
        builder.Append("ReleaseId:\n").Append(CurrentReleaseTraceId())
            .Append("\n\nPlanInstanceId:\n")
            .Append(TraceValue(activeReleaseDiscussionPlanInstanceId))
            .Append("\n\nPlanBuildCount:\n")
            .Append(activeReleaseDiscussionPlanBuildCount)
            .Append("\n\nAudiencePerceptionBuildCount:\n")
            .Append(activeReleaseAudiencePerceptionBuildCount)
            .Append("\n\nPresenceEvidenceProvided:\n")
            .Append(TraceBool(activeReleaseDiscussionProfile
                .presenceEvidenceProvided))
            .Append("\n\nHasAudibleVocal:\n")
            .Append(TraceBool(activeReleaseDiscussionProfile.hasAudibleVocal))
            .Append("\n\nHasBeat:\n")
            .Append(TraceBool(activeReleaseDiscussionProfile.hasBeat))
            .Append("\n\nAudibleBeatElementCount:\n")
            .Append(activeReleaseDiscussionProfile.audibleBeatElementCount)
            .Append("\n\nHasMultipleAudibleElements:\n")
            .Append(TraceBool(activeReleaseDiscussionProfile
                .hasMultipleAudibleElements))
            .Append("\n\nTopicReactionCount:\n")
            .Append(activeReleaseDiscussionPlan.Count(item =>
                !item.freeListenerReaction && !item.gradeOverlay))
            .Append("\n\nGradeOverlayCount:\n")
            .Append(activeReleaseDiscussionPlan.Count(item =>
                item.gradeOverlay))
            .Append("\n\nFreeListenerCount:\n")
            .Append(activeReleaseDiscussionPlan.Count(item =>
                item.freeListenerReaction))
            .Append("\n\nLowInformationRatio:\n")
            .Append(activeReleaseDiscussionPlan.Count == 0 ? "0.00" :
                (activeReleaseDiscussionPlan.Count(item =>
                    item.freeListenerReaction) /
                 (float)activeReleaseDiscussionPlan.Count).ToString("0.00"))
            .Append("\n\nOccupiedFamilies:\n")
            .Append(occupiedDiscussionFamilies.Count == 0 ? "none" :
                string.Join(",", occupiedDiscussionFamilies))
            .Append("\n\nTopics:\n");
        for (var index = 0;
             index < activeReleaseDiscussionProfile.topics.Count; index++)
        {
            var topic = activeReleaseDiscussionProfile.topics[index];
            builder.Append('[').Append(index).Append("]\n")
                .Append("id = ").Append(topic.id).Append('\n')
                .Append("kind = ").Append(topic.kind).Append('\n')
                .Append("targetGene = ").Append(topic.targetGene).Append('\n')
                .Append("importance = ").Append(topic.importance.ToString("0.00"))
                .Append('\n').Append("subject = ").Append(topic.subject).Append('\n')
                .Append("evidence = ").Append(topic.evidence).Append('\n')
                .Append("context = ").Append(topic.context).Append('\n')
                .Append("triggerReason = ")
                .Append(TraceValue(topic.triggerReason)).Append('\n');
        }
        builder.Append("\nAllocatedReactions:\n");
        for (var index = 0; index < activeReleaseDiscussionPlan.Count; index++)
        {
            var reaction = activeReleaseDiscussionPlan[index];
            builder.Append('[').Append(index).Append("]\n")
                .Append("planInstanceId = ")
                .Append(TraceValue(reaction.planInstanceId)).Append('\n')
                .Append("sourceType = ")
                .Append(reaction.gradeOverlay
                    ? ReleaseCommentSourceType.GradeOverlay.ToString()
                    : reaction.freeListenerReaction
                    ? ReleaseCommentSourceType.FreeListenerReaction.ToString()
                    : ReleaseCommentSourceType.DiscussionSkeleton.ToString())
                .Append('\n')
                .Append("topicId = ").Append(reaction.topicId).Append('\n')
                .Append("perspective = ").Append(reaction.perspective).Append('\n')
                .Append("reactionType = ").Append(reaction.reactionType).Append('\n')
                .Append("gradePoolId = ")
                .Append(reaction.gradeComment?.id ?? "none").Append('\n')
                .Append("sentiment = ")
                .Append(GradeCommentOverlayPolicy.InferSentiment(reaction))
                .Append('\n')
                .Append("identity = ").Append(reaction.identity).Append('\n')
                .Append("metaphorAllowed = ")
                .Append(TraceBool(reaction.metaphorAllowed)).Append('\n')
                .Append("professionalAnalysis = ")
                .Append(TraceBool(reaction.reactionType ==
                    ReactionType.Analytical)).Append('\n')
                .Append("observationId = ")
                .Append(reaction.observation?.id ?? "none").Append('\n')
                .Append("observation = ")
                .Append(reaction.observation?.observation ?? "none").Append('\n');
        }
        Debug.Log(builder.ToString());
    }

    private void TraceGradeOverlayPlan()
    {
        if (!ReleaseCommentTraceActive() ||
            activeReleaseGradeOverlayPlan == null) return;
        var positive = activeReleaseDiscussionPlan.Count(item =>
            GradeCommentOverlayPolicy.IsPositiveLike(
                GradeCommentOverlayPolicy.InferSentiment(item)));
        var neutral = activeReleaseDiscussionPlan.Count(item =>
            GradeCommentOverlayPolicy.IsNeutralLike(
                GradeCommentOverlayPolicy.InferSentiment(item)));
        var negative = activeReleaseDiscussionPlan.Count(item =>
            GradeCommentOverlayPolicy.IsNegativeLike(
                GradeCommentOverlayPolicy.InferSentiment(item)));
        var selected = activeReleaseDiscussionPlan
            .Where(item => item.gradeOverlay && item.gradeComment != null)
            .Select(item => item.gradeComment.id + " " +
                            item.gradeComment.sentiment).ToArray();
        var signatureCount = activeReleaseDiscussionPlan.Count(item =>
            item.gradeOverlay && item.signatureRoast);
        Debug.Log("=== GRADE OVERLAY TRACE ===\n\n" +
                  "Grade: " + ReleaseGrade() + "\n" +
                  "TotalComments: " + releaseCommentTarget + "\n" +
                  "SpecialComments: " + liveComments.Count + "\n" +
                  "GradeBudget: " +
                  activeReleaseGradeOverlayPlan.targetCount + "\n\n" +
                  "SentimentTarget:\n" +
                  "Negative: " + activeReleaseGradeOverlayPlan.negativeTarget +
                  "\nNeutral: " + activeReleaseGradeOverlayPlan.neutralTarget +
                  "\nPositive: " + activeReleaseGradeOverlayPlan.positiveTarget +
                  "\n\nGradePool Selected:\n" +
                  (selected.Length == 0 ? "none" :
                      string.Join("\n", selected)) + "\n\n" +
                  "SignatureRoastsUsed: " + signatureCount + "\n\n" +
                  "FinalDistribution:\n" +
                  "PositiveLike: " + positive + "\n" +
                  "NeutralLike: " + neutral + "\n" +
                  "NegativeLike: " + negative);
    }

    private void TraceMixCollisionDebug(ReleaseCommentTrace trace,
        string finalText)
    {
        if (!ReleaseCommentTraceActive()) return;
        var isCollisionComment = trace != null && string.Equals(
            trace.topicKind, DiscussionTopicKind.MixCollision.ToString(),
            StringComparison.OrdinalIgnoreCase);
        var containsCollisionLanguage =
            ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(
                finalText);
        if (trace != null && !isCollisionComment &&
            !containsCollisionLanguage) return;
        var perception = activeReleaseAudiencePerception;
        var topic = activeReleaseDiscussionProfile?.topics?.FirstOrDefault(
            item => item != null &&
                    item.kind == DiscussionTopicKind.MixCollision);
        var source = trace == null ? "PlanSummary" :
            trace.sourceType == ReleaseCommentSourceType.GradeOverlay
                ? "GradeOverlay" :
            trace.sourceType == ReleaseCommentSourceType.FreeListenerReaction
                ? "FreeListener" :
            trace.sourceType == ReleaseCommentSourceType.DiscussionFallback
                ? "Fallback" :
            trace.sourceType == ReleaseCommentSourceType.SpecialEvent
                ? "SpecialEvent" : "DiscussionTopic";
        Debug.Log("=== MIX COLLISION DEBUG ===\n\n" +
                  "ReleaseId: " + CurrentReleaseTraceId() + "\n" +
                  "HasBeat: " + TraceBool(perception?.hasBeat == true) + "\n" +
                  "HasAudibleVocal: " +
                  TraceBool(perception?.hasAudibleVocal == true) + "\n" +
                  "AudibleLayerCount: " +
                  (perception?.audibleLayerCount ?? 0) + "\n\n" +
                  "Bass: " + (perception?.debugBass ?? 0f).ToString("0.0") + "\n" +
                  "Compression: " +
                  (perception?.debugCompression ?? 0f).ToString("0.0") + "\n" +
                  "Chaos: " + (perception?.debugChaos ?? 0f).ToString("0.0") + "\n" +
                  "DynamicRange: " +
                  (perception?.debugDynamicRange ?? 0f).ToString("0.0") + "\n" +
                  "VocalPresence: " +
                  (perception?.debugVocalPresence ?? 0f).ToString("0.0") + "\n" +
                  "ArrangementDensity: " +
                  (perception?.debugArrangementDensity ?? 0f).ToString("0.0") + "\n" +
                  "ActualMaskingDetected: " +
                  TraceBool(perception?.actualMaskingDetected == true) + "\n\n" +
                  "MixCollisionTriggered: " +
                  TraceBool(perception?.mixCollisionTriggered == true) + "\n" +
                  "TriggerReason: " + TraceValue(topic?.triggerReason ??
                      perception?.mixCollisionTriggerReason) + "\n\n" +
                  "TopicKind: " + TraceValue(trace?.topicKind ??
                      topic?.kind.ToString()) + "\n" +
                  "TopicImportance: " +
                  (trace?.importance ?? topic?.importance ?? 0f).ToString("0.00") + "\n\n" +
                  "ObservationId: " + TraceValue(trace?.observationId) + "\n" +
                  "ObservationText: " + TraceValue(trace?.observation) + "\n\n" +
                  "CommentSource: " + source + "\n" +
                  "TemplateId: " + TraceValue(trace?.templateId) + "\n" +
                  "FinalText: " + TraceValue(finalText));
    }

    private void LogReleaseCommentTrace(ReleaseCommentTrace trace, int index)
    {
        if (!ReleaseCommentTraceActive() || trace == null) return;
        Debug.Log(FormatReleaseCommentTrace(trace, index));
    }

    private static string FormatReleaseCommentTrace(
        ReleaseCommentTrace trace, int index)
    {
        if (trace == null) return "";
        var builder = new StringBuilder("=== COMMENT TRACE #");
        builder.Append(index + 1).Append(" ===\n\n")
            .Append("ReleaseId:\n").Append(TraceValue(trace.releaseId))
            .Append("\n\nPlanInstanceId:\n")
            .Append(TraceValue(trace.planInstanceId))
            .Append("\n\nSourceType:\n").Append(trace.sourceType)
            .Append("\n\nSpecialEvent:\n")
            .Append(trace.specialEvent ? TraceValue(trace.eventName) : "none")
            .Append("\n\nSourceMethod:\n")
            .Append(TraceValue(trace.sourceMethod))
            .Append("\n\nTopic:\n")
            .Append("id = ").Append(TraceValue(trace.topicId)).Append('\n')
            .Append("kind = ").Append(TraceValue(trace.topicKind)).Append('\n')
            .Append("targetGene = ").Append(TraceValue(trace.targetGene)).Append('\n')
            .Append("importance = ").Append(trace.importance.ToString("0.00"))
            .Append('\n').Append("subject = ").Append(TraceValue(trace.subject))
            .Append('\n').Append("evidence = ").Append(TraceValue(trace.evidence))
            .Append('\n').Append("context = ").Append(TraceValue(trace.context))
            .Append('\n').Append("triggerReason = ")
            .Append(TraceValue(trace.triggerReason))
            .Append("\n\nTopicId:\n").Append(TraceValue(trace.topicId))
            .Append("\n\nTopicKind:\n").Append(TraceValue(trace.topicKind))
            .Append("\n\nSubject:\n").Append(TraceValue(trace.subject))
            .Append("\n\nEvidence:\n").Append(TraceValue(trace.evidence))
            .Append("\n\nPerspective:\n")
            .Append(TraceValue(trace.perspective))
            .Append("\n\nReactionType:\n")
            .Append(TraceValue(trace.reactionType))
            .Append("\n\nIdentity:\n").Append(TraceValue(trace.identity))
            .Append("\n\nMetaphorAllowed:\n")
            .Append(TraceBool(trace.metaphorAllowed))
            .Append("\n\nProfessionalAnalysis:\n")
            .Append(TraceBool(trace.professionalAnalysis))
            .Append("\n\nEnglishVoiceProfile:\n")
            .Append(TraceValue(trace.englishVoiceProfile))
            .Append("\n\nEnglishExpressionIntent:\n")
            .Append(TraceValue(trace.englishExpressionIntent))
            .Append("\n\nEnglishCommentShape:\n")
            .Append(TraceValue(trace.englishCommentShape))
            .Append("\n\nEnglishSlangToken:\n")
            .Append(TraceValue(trace.englishSlangToken))
            .Append("\n\nEnglishEmojiCount:\n")
            .Append(trace.englishEmojiCount)
            .Append("\n\nTrustedTimestamp:\n")
            .Append(TraceValue(trace.trustedTimestamp))
            .Append("\n\nAccount:\n").Append(TraceValue(trace.chosenAccount))
            .Append("\n\n=== WORDING TRACE ===\n\nFactKind:\n")
            .Append(TraceValue(trace.factKind))
            .Append("\n\nWordingLevel:\n")
            .Append(TraceValue(trace.wordingLevel))
            .Append("\n\nPerspective:\n")
            .Append(TraceValue(trace.perspective))
            .Append("\n\nObservationEntryId:\n")
            .Append(TraceValue(trace.observationEntryId))
            .Append("\n\nTechnicalityValidation:\n")
            .Append(TraceValue(trace.technicalityValidation))
            .Append("\n\nHumanObservation:\n")
            .Append(TraceValue(HumanObservationForTrace(trace)))
            .Append("\n\nBaseObservation:\n")
            .Append(TraceValue(trace.observation))
            .Append("\n\nObservationId:\n")
            .Append(TraceValue(trace.observationId))
            .Append("\n\nCounterObservation:\n")
            .Append(TraceValue(trace.counterObservation))
            .Append("\n\nSkeleton:\n")
            .Append("id = ").Append(TraceValue(trace.templateId)).Append('\n')
            .Append("source = ").Append(TraceValue(trace.templateSource))
            .Append("\n\nTemplateId:\n")
            .Append(TraceValue(trace.templateId))
            .Append("\n\nSkeletonId:\n")
            .Append(TraceValue(trace.templateId))
            .Append("\n\nTemplateSource:\n")
            .Append(TraceValue(trace.templateSource))
            .Append("\n\nRawTemplate:\n")
            .Append(TraceValue(trace.rawTemplate))
            .Append("\n\nFilledText:\n")
            .Append(TraceValue(trace.filledText))
            .Append("\n\nAIUsed:\n").Append(TraceBool(trace.aiUsed))
            .Append("\n\nAIFailed:\n").Append(TraceBool(trace.aiFailed))
            .Append("\n\nAIRejectedReason:\n")
            .Append(TraceValue(trace.aiRejectedReason))
            .Append("\n\nFallbackUsed:\n")
            .Append(TraceBool(trace.fallbackUsed))
            .Append("\n\nFallbackReason:\n")
            .Append(TraceValue(trace.fallbackReason))
            .Append("\n\nFallbackSource:\n")
            .Append(TraceValue(trace.fallbackSource))
            .Append("\n\nGradePoolId:\n")
            .Append(TraceValue(trace.gradePoolId))
            .Append("\n\nSentiment:\n")
            .Append(TraceValue(trace.gradeSentiment))
            .Append("\n\nTopicCompatibility:\n")
            .Append(TraceValue(trace.gradeTopicCompatibility))
            .Append("\n\nFactValidation:\n")
            .Append(TraceBool(trace.gradeFactValidation))
            .Append("\n\n=== LISTENER REACTION TRACE ===\n\nReactionTag:\n")
            .Append(TraceValue(trace.reactionTag))
            .Append("\n\nReactionPoolId:\n")
            .Append(TraceValue(trace.reactionPoolId))
            .Append("\n\nReactionFamily:\n")
            .Append(TraceValue(trace.reactionFamily))
            .Append("\n\nReactionWeight:\n")
            .Append(trace.reactionWeight.ToString("0.000"))
            .Append("\n\nContrarianReaction:\n")
            .Append(TraceBool(trace.contrarianReaction))
            .Append("\n\nFinalText:\n").Append(TraceValue(trace.finalText));
        return builder.ToString();
    }

    private static string TraceValue(string value) =>
        string.IsNullOrWhiteSpace(value) ? "none" : value;

    private static string TraceBool(bool value) => value ? "true" : "false";

    private string CommunitySystemLanguageFallback(string author,
        CommentPersona persona)
    {
        if (UsesEnglishContent())
        {
            if (author == "@808archive") return "Kick and snare are arguing again.";
            if (author == "@pocketwatcher") return "The vocal missed the pocket and kept walking.";
            if (author == "@barcounter_16") return "That line needed one more draft.";
            if (persona == CommentPersona.Fan) return "Still here. We move.";
            if (persona == CommentPersona.Hater) return "BRO 😭";
            return "wait what was that";
        }
        if (author == "@808archive") return "Kick和Snare又吵起来了。";
        if (author == "@pocketwatcher") return "人声错过Pocket以后继续往前走了。";
        if (author == "@barcounter_16") return "这句还得再改一版。";
        if (persona == CommentPersona.Fan) return "还在支持，继续走吧。";
        if (persona == CommentPersona.Hater) return "哥们 😭";
        return "等下，刚才那是什么";
    }

    private string EnsureChineseReleaseComment(string author,
        CommentPersona persona, string comment)
    {
        if (UsesEnglishContent() ||
            !ReleaseAudienceCommentPolicy.IsLikelyEnglishOnly(comment))
            return comment;

        var pools = DuplicateCommentFallbacksChinese();
        var poolIndex = Mathf.Clamp((int)persona, 0, pools.Length - 1);
        var pool = pools[poolIndex];
        var start = (StableCommentSeed(author) + liveComments.Count & int.MaxValue) %
                    pool.Length;
        for (var offset = 0; offset < pool.Length; offset++)
        {
            var candidate = pool[(start + offset) % pool.Length];
            if (!ReleaseCommentAlreadyUsed(candidate)) return candidate;
        }
        return "这条评论正在组织语言。";
    }

    private string ResolveUniqueReleaseComment(string author,
        CommentPersona persona, string comment, bool allowRecentRepeat = false)
    {
        var cleaned = string.IsNullOrWhiteSpace(comment)
            ? SettingsText("这条评论刚打完就后悔了。",
                "This comment regretted itself before posting.")
            : comment.Trim();
        if (!ReleaseCommentAlreadyUsed(cleaned, allowRecentRepeat)) return cleaned;

        var pools = UsesEnglishContent()
            ? DuplicateCommentFallbacksEnglish()
            : DuplicateCommentFallbacksChinese();
        var preferred = Mathf.Clamp((int)persona, 0, pools.Length - 1);
        var start = (StableCommentSeed(author) & int.MaxValue) %
                    pools[preferred].Length;
        for (var offset = 0; offset < pools[preferred].Length; offset++)
        {
            var candidate = pools[preferred][(start + offset) %
                                             pools[preferred].Length];
            if (!ReleaseCommentAlreadyUsed(candidate, allowRecentRepeat))
                return candidate;
        }

        // A release shows at most 18 comments. Searching the other persona
        // pools gives 24 distinct emergency lines, so even a pathological AI
        // batch of identical strings keeps its full comment count without
        // showing duplicates.
        for (var poolIndex = 0; poolIndex < pools.Length; poolIndex++)
        {
            if (poolIndex == preferred) continue;
            foreach (var candidate in pools[poolIndex])
                if (!ReleaseCommentAlreadyUsed(candidate, allowRecentRepeat))
                    return candidate;
        }
        return cleaned;
    }

    private bool ReleaseCommentAlreadyUsed(string candidate,
        bool allowRecentRepeat = false)
    {
        var key = NormalizeAudienceCommentKey(candidate);
        if (key.Length == 0) return true;
        foreach (var existing in liveComments)
            if (NormalizeAudienceCommentKey(existing) == key)
                return true;
        if (!allowRecentRepeat)
            foreach (var existing in recentReleaseCommentHistory)
                if (NormalizeAudienceCommentKey(existing) == key)
                    return true;
        return false;
    }

    private void RememberReleaseComment(string comment)
    {
        recentReleaseCommentHistory.Add(comment);
        while (recentReleaseCommentHistory.Count > RecentReleaseCommentHistoryLimit)
            recentReleaseCommentHistory.RemoveAt(0);
    }

    private int CommenterAppearanceCount(string author)
    {
        return commenterAppearanceCounts.TryGetValue(author, out var count)
            ? count : 0;
    }

    private string RecentReleaseCommentPromptMemory()
    {
        if (recentReleaseCommentHistory.Count == 0)
            return UsesEnglishContent() ? "none" : "无";
        var start = Mathf.Max(0, recentReleaseCommentHistory.Count - 8);
        return string.Join(" / ", recentReleaseCommentHistory.GetRange(start,
            recentReleaseCommentHistory.Count - start).ToArray());
    }

    private static string NormalizeAudienceCommentKey(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return "";
        var key = new StringBuilder(comment.Length);
        foreach (var character in comment)
        {
            if (!char.IsLetterOrDigit(character)) continue;
            key.Append(char.ToLowerInvariant(character));
        }
        // Emoji-only and punctuation-only reactions are intentional audience
        // comments too. Keep their visible symbols as the fallback key while
        // still ignoring punctuation for ordinary text comments.
        if (key.Length == 0)
            foreach (var character in comment)
                if (!char.IsWhiteSpace(character)) key.Append(character);
        return key.ToString();
    }

    private static string[][] DuplicateCommentFallbacksChinese()
    {
        return new[]
        {
            new[]
            {
                "先别删，我还没想好怎么替你解释。",
                "这一版我先护着，理由以后补。",
                "再放一遍，也许刚才是我没听明白。",
                "我负责循环，你负责下一首唱完整。",
                "先收藏，等它火了我再说自己早就懂了。",
                "厂牌没倒闭，就是今天最大的好消息。",
                "我已经开始替下一首预热了。",
                "粉丝滤镜已开，暂时还能看清希望。"
            },
            new[]
            {
                "这首最稳定的部分是上传按钮。",
                "我本来想挑毛病，结果它们自己排队来了。",
                "耳机摘早了算我输，戴到最后也没赢。",
                "建议把这次事故登记成限定版。",
                "评论区比副歌更早找到了节奏。",
                "听完最大的收获，是确认暂停键还能用。",
                "这不是留白，是声音临时请假。",
                "我没有破防，我只是替音响报警。"
            },
            new[]
            {
                "结构先到了，表演还堵在路上。",
                "这段有想法，执行选择了远程办公。",
                "Beat在讲话，人声负责保持神秘。",
                "技术分析结束，结论是还得再录一次。",
                "空间留得很好，好到主角都没进来。",
                "这一版最清楚的层次，是播放和停止。",
                "节奏没有散，只是暂时不认识人声。",
                "歌还没说明白，评论区已经先开庭了。"
            },
            new[]
            {
                "等下，这段副歌有点东西。",
                "这段有点东西",
                "副歌还行",
                "怎么莫名其妙还挺上头？",
                "有一段挺顺，具体哪段我还得再放一次。",
                "没看任务说明，但大概听懂他想干什么。",
                "前半段我还在划走，后半段手停了。",
                "这首有东西，东西还没完全拆开。",
                "听完想说两句，组织了一下只剩一个问号。",
                "不知道专业上怎么样，反正我听完了。",
                "路过点开，现在开始参与厂牌经营。"
            }
        };
    }

    private static string[][] DuplicateCommentFallbacksEnglish()
    {
        return new[]
        {
            new[]
            {
                "Don't delete it yet. I still need an excuse for you.",
                "I'm defending this version. Reasons arrive next release.",
                "Playing it again in case my ears loaded the wrong file.",
                "I'll handle the loops. You finish the next vocal.",
                "Saved it now so I can pretend I always understood it.",
                "The label survived the upload. That counts as a win.",
                "I'm already warming up support for the next one.",
                "Fan filter on. Hope is still barely visible."
            },
            new[]
            {
                "The upload button gave the most consistent performance.",
                "I came to find flaws. They had already formed a line.",
                "Taking the headphones off early loses. Keeping them on also loses.",
                "Please register this accident as a limited edition.",
                "The comments found the rhythm before the hook did.",
                "My biggest takeaway is that the pause button still works.",
                "That isn't negative space. The sound called in sick.",
                "I'm not upset. I'm filing a report for the speakers."
            },
            new[]
            {
                "The structure arrived. The performance is stuck in traffic.",
                "There is an idea here. Execution chose remote work.",
                "The beat is talking. The vocal is maintaining mystery.",
                "Heard enough. Record it again.",
                "Great use of space. Even the lead performer stayed out.",
                "The clearest dynamics are play and stop.",
                "The rhythm is intact. It just hasn't met the vocal.",
                "Evidence is thin, but the comments already opened court."
            },
            new[]
            {
                "I was scrolling past. Why did the hook follow me home?",
                "One part moves clean. I need another play to find which one.",
                "No idea what this was going for, but it wanted something.",
                "I was leaving during the first half. My thumb stopped in the second.",
                "There is something here. It is still in the packaging.",
                "Finished listening and currently have one question mark.",
                "No technical opinion. I did finish the track though.",
                "Clicked by accident. Apparently I manage the label now."
            }
        };
    }

    private void FillOfflineCommentsToTarget(VocalTakeKind takeKind)
    {
        AddListenerReactionComments(
            Mathf.Max(0, releaseCommentTarget - liveComments.Count));
    }

    private static bool TryParsePersonaComment(string raw, out string author,
        out CommentPersona persona, out string comment)
    {
        author = "";
        comment = "";
        persona = CommentPersona.RapHead;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var separator = raw.IndexOfAny(new[] { '|', '｜' });
        if (separator <= 0 || separator >= raw.Length - 1) return false;
        author = raw.Substring(0, separator).Trim();
        comment = raw.Substring(separator + 1).Trim();
        if (!TryGetCommentPersona(author, out persona) || comment.Length < 2)
            return false;
        return true;
    }

    private static bool IsNaturalAudienceComment(string comment)
    {
        // Never repair an overlong model response with Substring: that leaves
        // visible half-sentences such as "This is what ha" in the thread.
        // Normal comments are kept intact; an actual ramble is rejected and
        // replaced by the existing authored fallback instead.
        if (string.IsNullOrWhiteSpace(comment) || comment.Length > 220)
            return false;
        // A literal-minded model sometimes echoes the format placeholder
        // ("@ID|Comment") instead of writing a real line. Reject the bare
        // placeholder so the authored fallback fills the reaction instead.
        var bare = comment.Trim().Trim(':', '：', '。', '.', ' ');
        if (bare.Length < 2 ||
            bare.Equals("comment", StringComparison.OrdinalIgnoreCase) ||
            bare == "评论" || bare == "回复" || bare == "留言")
            return false;
        if (ReleaseAudienceCommentPolicy.ContainsSystemLanguage(comment))
            return false;
        var lower = comment.ToLowerInvariant();
        return !lower.Contains("/100") &&
               !lower.Contains(" bpm") &&
               !lower.Contains("score") &&
               !lower.Contains("tested") &&
               !lower.Contains("detected") &&
               !lower.Contains("analysis") &&
               !comment.Contains("测试") &&
               !comment.Contains("检测") &&
               !comment.Contains("证据") &&
               !comment.Contains("命中") &&
               !comment.Contains("分，") &&
               !comment.Contains("分。") &&
               !comment.Contains("分；");
    }

    private static bool TryGetCommentPersona(string author, out CommentPersona persona)
    {
        if (string.Equals(author, "@hook_stuck",
                StringComparison.OrdinalIgnoreCase))
        {
            persona = CommentPersona.Fan;
            return true;
        }
        if (Array.IndexOf(FanCommentIds, author) >= 0)
        {
            persona = CommentPersona.Fan;
            return true;
        }
        if (Array.IndexOf(HaterCommentIds, author) >= 0)
        {
            persona = CommentPersona.Hater;
            return true;
        }
        if (Array.IndexOf(RapHeadCommentIds, author) >= 0)
        {
            persona = CommentPersona.RapHead;
            return true;
        }
        if (Array.IndexOf(CasualCommentIds, author) >= 0)
        {
            persona = CommentPersona.Casual;
            return true;
        }
        persona = CommentPersona.RapHead;
        return false;
    }

    // ──────────────────────────────────────────────
    //  Vocal take summary & take-aware comments  (lines 13915 – 14001)
    // ──────────────────────────────────────────────

    private string VocalTakeSummary(VocalTakeKind kind, float rms, float activeRatio)
    {
        if (kind == VocalTakeKind.Unknown) return SettingsText("旧成品缺少人声分轨记录：无法确认，不等于没有人声",
            "Legacy master lacks vocal provenance: unverified does not mean absent");
        if (ReleaseEvidenceMaster != null && !ReleaseHasMeasuredVocal &&
            !ReleaseUsesAuthoredVocalScore &&
            (kind == VocalTakeKind.Performed || kind == VocalTakeKind.Unscripted))
            return SettingsText("已保存的人声分轨存在，旧版未保存演唱评分；不要说没有人声",
                "Saved vocal source is present; legacy performance metrics unavailable. Do not claim there is no vocal.");
        if (UsesEnglishContent())
        {
            var evidence = $"RMS {rms:0.000}, active voice {activeRatio * 100f:0}%";
            switch (kind)
            {
                case VocalTakeKind.Missing: return $"No vocal take recorded: {evidence}";
                case VocalTakeKind.Silent: return $"Near-silent: {evidence}";
                case VocalTakeKind.Fragmented: return $"Fragmented, cannot confirm full performance: {evidence}";
                case VocalTakeKind.Unscripted: return $"Audible vocal but no lyric sheet — treated as freestyle or experimental: {evidence}";
                case VocalTakeKind.Simulated: return "System-simulated: no real microphone recording, placeholder vocal used";
                case VocalTakeKind.Quiet: return "Quiet mode: lyric sheet submitted, real vocal performance not scored";
                default: return $"Normal performance: sustained active vocal detected, lyric sheet usable as evidence; {evidence}";
            }
        }
        var cnEvidence = $"本地响度 {rms:0.000}，有效声音 {activeRatio * 100f:0}%";
        switch (kind)
        {
            case VocalTakeKind.Missing: return "没录：没有人声 Take";
            case VocalTakeKind.Silent: return $"近乎静音：{cnEvidence}";
            case VocalTakeKind.Fragmented: return $"断断续续，无法确认完整演唱：{cnEvidence}";
            case VocalTakeKind.Unscripted: return $"有明显人声但歌词本为空，视为无歌词即兴或实验演唱：{cnEvidence}";
            case VocalTakeKind.Simulated: return "系统模拟：没有真实麦克风录音，使用测试人声占位";
            case VocalTakeKind.Quiet: return "安静模式：玩家提交歌词本，不评价真实人声表现";
            default: return $"正常演唱：检测到持续有效人声，歌词本可作为评论依据；{cnEvidence}";
        }
    }

    // ──────────────────────────────────────────────
    //  Lyric generation  (lines 14003 – 14156)
    // ──────────────────────────────────────────────

    private void RequestNewLyrics()
    {
        if (lyricsAiGenerating) return;
        lyricEditorFirstLine = 0;
        var generation = ++lyricsGeneration;
        if (!localAiEnabled)
        {
            lyrics = BuildOfflineLyricVariation(generation);
            tutorialLyricsGenerated = true;
            status = SettingsText(
                "厂牌写手已下班 · 使用备用歌词版本",
                "LABEL WRITER OFFLINE · USING A VERIFIED BACKUP DRAFT");
            return;
        }
        lyricsAiGenerating = true;
        status = SettingsText(
            "厂牌写手正在根据当前任务重写歌词……",
            "LABEL WRITER IS REWORKING THE CURRENT BRIEF...");
        StartCoroutine(GenerateNewLyrics(generation));
    }

    private IEnumerator GenerateNewLyrics(int generation)
    {
        var englishMode = UsesEnglishContent();
        var previous = lyrics ?? "";
        if (previous.Length > 240) previous = previous.Substring(0, 240);
        var rhymeEndings = CurrentTaskRhymeEndings();
        var prompt = englishMode
            ? "/no_think\n" +
              "LANGUAGE RULE: Write only in English. Do not output Chinese, Japanese, or Korean characters.\n" +
              "Write four lines of original English rap lyrics for an underground rap career game.\n" +
              "Output exactly four lyric lines with no title, numbering, explanation or brackets. " +
              "Use conversational English, concrete objects or actions, and a continuous performable flow. " +
              "It may be funny, but it must still sound like lyrics. Never imitate or quote an existing song.\n" +
              $"The four lines must end respectively with these exact words: {string.Join(", ", rhymeEndings)}. " +
              "Each required word must be the final word of its line, followed only by optional punctuation.\n" +
              $"Brief: {CurrentBriefTitle()}\n" +
              $"Mood: {CurrentBriefMood()}\n" +
              $"Description: {CurrentBriefDescription()}\n" +
              $"Artist ID: {DisplayPlayerId()}\n" +
              $"Naturally include this keyword phrase once: {CurrentKeyword()}\n" +
              $"Previous draft:\n{previous}\n" +
              "Make the new version clearly different. Output exactly four lines."
            : "/no_think\n" +
              "语言规则：只使用简体中文，厂牌名和必要的说唱术语除外。不要输出完整英文句子。\n" +
              "你在为一款地下说唱生涯游戏写四句中文说唱歌词。\n" +
              "要求：只输出四行歌词，不要标题、编号、解释或括号；每行8到18个汉字；口语化；" +
              "有具体物件或动作；可以好笑但不要像段子说明；四行要能连续唱；不要模仿或引用已有歌曲。\n" +
              $"必须统一押韵：四行必须分别以“{string.Join("、", rhymeEndings)}”结尾，" +
              "这些词必须放在每行最后，不能改字、不能在后面再加语气词或标点外的文字。\n" +
              $"任务主题：{CurrentBriefTitle()}\n" +
              $"情绪：{CurrentBriefMood()}\n" +
              $"任务描述：{CurrentBriefDescription()}\n" +
              $"玩家ID：{DisplayPlayerId()}\n" +
              $"必须自然包含一次关键词：{CurrentKeyword()}\n" +
              $"上一版歌词：{previous}\n" +
              "新版本必须与上一版明显不同。只输出四行。";
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions { temperature = .96f, num_predict = 120 }
        };
        using (var request = CreateOllamaRequest(requestData, 35))
        {
            yield return request.SendWebRequest();
            if (generation != lyricsGeneration) yield break;

            var generatedLines = new List<string>();
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
                    generatedLines = CleanAiLines(response != null ? response.response : "");
                }
                catch
                {
                    generatedLines.Clear();
                }
            }

            if (generatedLines.Count >= 2)
            {
                while (generatedLines.Count < 4)
                    generatedLines.Add(BuildOfflineLyricVariation(generation + generatedLines.Count)
                        .Split('\n')[generatedLines.Count % 4]);
                if (!string.Join("", generatedLines).Contains(CurrentKeyword()))
                    generatedLines[0] = CurrentKeyword() +
                        (englishMode ? " " : "，") + generatedLines[0];
                var candidate = generatedLines.GetRange(0, 4);
                if (GeneratedLinesMatchLanguage(candidate, englishMode) &&
                    LyricsFollowRhymeScheme(candidate, rhymeEndings))
                {
                    lyrics = string.Join("\n", candidate);
                    status = SettingsText(
                        $"厂牌写手已写出统一韵脚 · {string.Join(" / ", rhymeEndings)}",
                        $"NEW DRAFT LOCKED TO RHYMES · {string.Join(" / ", rhymeEndings)}");
                }
                else
                {
                    lyrics = BuildOfflineLyricVariation(generation);
                    status = SettingsText(
                        "厂牌写手没守住句尾韵脚 · 已换成经过校验的押韵版本",
                        "WRITER MISSED THE END RHYMES · USING A VERIFIED DRAFT");
                }
            }
            else
            {
                lyrics = BuildOfflineLyricVariation(generation);
                status = request.result == UnityWebRequest.Result.Success
                    ? SettingsText(
                        "厂牌写手这次没写满四句 · 已使用备用歌词版本",
                        "WRITER RETURNED FEWER THAN FOUR LINES · USING BACKUP")
                    : SettingsText(
                        "本地写手暂未响应 · 已使用离线歌词变体",
                        "LOCAL WRITER UNAVAILABLE · USING AN OFFLINE DRAFT");
            }
        }
        lyricsAiGenerating = false;
        tutorialLyricsGenerated = true;
    }

    private string[] CurrentTaskRhymeEndings()
    {
        var index = Mathf.Clamp(briefIndex, 0,
            taskRhymeEndings.Length - 1);
        return UsesEnglishContent()
            ? taskRhymeEndingsEnglish[index]
            : taskRhymeEndings[index];
    }

    private static bool LyricsFollowRhymeScheme(IList<string> lines, IList<string> endings)
    {
        if (lines == null || endings == null || lines.Count < 4 || endings.Count < 4)
            return false;
        for (var index = 0; index < 4; index++)
        {
            var line = (lines[index] ?? "").Trim().TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (!line.EndsWith(endings[index], StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private static bool GeneratedLinesMatchLanguage(IList<string> lines,
        bool englishMode)
    {
        if (lines == null || lines.Count == 0) return false;
        return GeneratedTextMatchesLanguage(string.Join("\n", lines),
            englishMode);
    }

    private string BuildOfflineLyricVariation(int generation)
    {
        var lines = SuggestedLyrics().Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return CurrentKeyword();
        var shift = Mathf.Abs(generation) % lines.Length;
        var result = new string[Mathf.Min(4, lines.Length)];
        for (var index = 0; index < result.Length; index++)
            result[index] = lines[(index + shift) % lines.Length];
        if (!string.Join("", result).Contains(CurrentKeyword()))
            result[0] = CurrentKeyword() +
                (UsesEnglishContent() ? " " : "，") + result[0];
        return string.Join("\n", result);
    }

    // ──────────────────────────────────────────────
    //  AI comment generation  (lines 14158 – 14462)
    // ──────────────────────────────────────────────

    private sealed class PlannedAudienceComment
    {
        public string planInstanceId;
        public string id;
        public string author;
        public CommentPersona persona;
        public ReleaseAudienceCommentPurpose purpose;
        public ReleaseAudienceLengthBand lengthBand;
        public AudienceReactionType reaction;
        public AudienceCommentCategory category;
        public AudienceReactionMotivation motivation;
        public ListenerIdentityId identity;
        public ListenerWordingLevel wordingLevel;
        public string commentStyle;
        public string focusGene;
        public string perceivedFact;
        public AudienceMemorableMoment memorableMoment;
        public bool analytical;
        public DiscussionTopic topic;
        public DiscussionStance perspective;
        public ReactionType discussionReaction;
        public HumanObservation observation;
        public CommentReaction reactionPlan;
        public EnglishInternetVoicePlan englishVoice;
    }

    private IEnumerator GenerateAiComments(int generation)
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var englishMode = UsesEnglishContent();
        var transcriptAvailable = !string.IsNullOrWhiteSpace(ReleaseTranscript);
        var safeLyrics = ReleaseLyricCommentText;
        var lyricEvidenceAllowed =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        // The boss is a private professional channel. It is deliberately a
        // separate request so audience generation can never see ratings,
        // assignment wording, keyword checks, or producer diagnostics.
        if (releaseBossReviewUsesAi)
        {
            var bossRequestData = new OllamaRequest
            {
                prompt = BuildBossOnlyAiPrompt(takeKind, safeLyrics,
                    lyricEvidenceAllowed, englishMode),
                options = new OllamaOptions
                {
                    temperature = .42f,
                    num_predict = 150
                }
            };
            using (var bossRequest = CreateOllamaRequest(bossRequestData, 30))
            {
                yield return bossRequest.SendWebRequest();
                if (generation != releaseGeneration) yield break;
                if (bossRequest.result == UnityWebRequest.Result.Success)
                {
                    OllamaResponse response;
                    try
                    {
                        response = JsonUtility.FromJson<OllamaResponse>(
                            bossRequest.downloadHandler.text);
                    }
                    catch
                    {
                        response = null;
                    }
                    var lines = CleanAiLines(
                        response != null ? response.response : "", 1, 0);
                    if (lines.Count > 0)
                    {
                        var review = StripBossPrefix(lines[0]);
                        if (review.Length >= 8 && review.Length <= 180 &&
                            IsProfessionalBossReview(review) &&
                            GeneratedTextMatchesLanguage(review, englishMode) &&
                            (!(takeKind == VocalTakeKind.Performed ||
                               takeKind == VocalTakeKind.Unscripted ||
                               takeKind == VocalTakeKind.Fragmented ||
                               takeKind == VocalTakeKind.Unknown) ||
                             !ReleaseAudienceCommentPolicy.ClaimsNoVocal(review)))
                            releaseBossReview = AppendBossComedyTag(
                                PrefixChaosBossReview(review));
                    }
                }
            }
        }

        if (briefIndex >= 0 && briefIndex < completedTasks.Length &&
            completedTasks[briefIndex])
            completedTaskBossComments[briefIndex] = releaseBossReview;

        if (releaseAiCommentSlots <= 0)
        {
            aiGenerating = false;
            aiCommentStatus = SettingsText(
                $"评论区已加载 {liveComments.Count} 条",
                $"{liveComments.Count} COMMENTS LOADED");
            yield break;
        }

        var slots = pendingAiDiscussionComments.ToList();
        var audienceRequestData = new OllamaRequest
        {
            prompt = BuildAudienceOnlyAiPrompt(slots, englishMode),
            options = new OllamaOptions
            {
                temperature = .68f,
                num_predict = Mathf.Clamp(90 + slots.Count * 34, 150, 330)
            }
        };

        List<string> generatedLines = null;
        var audienceFailureReason = "";
        using (var audienceRequest = CreateOllamaRequest(
                   audienceRequestData, 30))
        {
            yield return audienceRequest.SendWebRequest();
            if (generation != releaseGeneration) yield break;
            if (audienceRequest.result == UnityWebRequest.Result.Success)
            {
                OllamaResponse response;
                try
                {
                    response = JsonUtility.FromJson<OllamaResponse>(
                        audienceRequest.downloadHandler.text);
                }
                catch
                {
                    response = null;
                }
                generatedLines = CleanAiLines(
                    response != null ? response.response : "",
                    slots.Count, 0);
            }
            else
            {
                audienceFailureReason = audienceRequest.error != null &&
                                        audienceRequest.error.Contains("timed out")
                    ? "AI request timed out" : "AI request unavailable";
                aiCommentStatus = audienceRequest.error != null &&
                                  audienceRequest.error.Contains("timed out")
                    ? SettingsText("网友还在路上 · 已使用离线评论包",
                        "AUDIENCE TIMED OUT · USING OFFLINE COMMENTS")
                    : SettingsText("本地舆情服务暂未响应 · 已使用离线评论包",
                        "LOCAL AUDIENCE UNAVAILABLE · USING OFFLINE COMMENTS");
            }
        }

        aiCommentStatus = SettingsText("评论正在涌入……",
            "COMMENTS ARE COMING IN...");
        for (var index = 0; index < slots.Count; index++)
        {
            if (generation != releaseGeneration) yield break;
            yield return new WaitForSecondsRealtime(.7f);
            var slot = slots[index];
            // AI is expression-only. Grade overlay copy is already authored,
            // fact-checked and budgeted, so an AI slot must not rewrite it.
            if (slot?.reactionPlan?.gradeOverlay == true)
            {
                var overlayOutcome = BuildGradeOverlayReaction(slot, "");
                slot.reactionPlan.text = overlayOutcome.text;
                AddReleaseComment(slot.author, slot.persona,
                    overlayOutcome.text, true, overlayOutcome.trace);
                commentsScroll.y = 100000f;
                continue;
            }
            var comment = "";
            if (generatedLines != null)
                for (var lineIndex = 0;
                     lineIndex < generatedLines.Count; lineIndex++)
                    if (TryParsePlannedAudienceComment(
                            generatedLines[lineIndex], slot, out comment))
                        break;

            var failureReason = audienceFailureReason;
            if (string.IsNullOrWhiteSpace(comment) &&
                string.IsNullOrWhiteSpace(failureReason))
                failureReason = "AI output did not match reaction id/account";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     !GeneratedAudienceTextMatchesLanguage(comment,
                         englishMode))
                failureReason = "AI output language mismatch";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     !IsNaturalAudienceComment(comment))
                failureReason = "AI output was not a natural single comment";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(
                         comment, englishMode))
                failureReason = "AI output repeated a stance/replay prefix";
            else if (englishMode && !string.IsNullOrWhiteSpace(comment) &&
                     ReleaseAudienceCommentPolicy
                         .LooksLikeMeaninglessEnglishNounNumber(comment))
                failureReason = "AI output used a meaningless noun-number phrase";
            else if (englishMode && !string.IsNullOrWhiteSpace(comment) &&
                     !ReleaseAudienceCommentPolicy.UsesOnlyTrustedTimestamp(
                         comment, slot.englishVoice?.allowTimestamp == true
                             ? slot.englishVoice.trustedTimestamp : ""))
                failureReason = "AI output invented a timestamp";
            else if (englishMode && !string.IsNullOrWhiteSpace(comment) &&
                     (ReleaseAudienceCommentPolicy.EnglishSlangCount(comment) > 2 ||
                      slot.englishVoice?.allowSlang != true &&
                      ReleaseAudienceCommentPolicy.EnglishSlangCount(comment) > 0))
                failureReason = "AI output exceeded the slang plan";
            else if (englishMode && !string.IsNullOrWhiteSpace(comment) &&
                     ReleaseAudienceCommentPolicy.EmojiCount(comment) !=
                     (slot.englishVoice?.emojiCount ?? 0))
                failureReason = "AI output exceeded the emoji plan";
            else if (englishMode && !string.IsNullOrWhiteSpace(comment) &&
                     ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish(
                         comment) && !EnglishGenericCommentBudgetAvailable())
                failureReason = "AI output exceeded the generic-comment budget";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     slot.reactionPlan != null &&
                     !slot.reactionPlan.metaphorAllowed &&
                     LooksLikeAudienceMetaphor(comment, englishMode))
                failureReason = "AI output exceeded the topic metaphor quota";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     slot.topic?.perceptionFacts?.Count > 0 &&
                     !ReleaseListenerWordingPolicy
                         .ValidateTechnicalityForPersona(comment,
                             slot.wordingLevel, englishMode,
                             out failureReason))
                failureReason = "AI wording technicality failed: " +
                                failureReason;
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     !ReleaseAudienceCommentPolicy.FitsLengthBand(
                         comment, slot.lengthBand, englishMode))
                failureReason = "AI output missed the requested length band";
            else if (!string.IsNullOrWhiteSpace(comment) &&
                     !ReleaseAudienceCommentPolicy.IsAcceptable(slot.author,
                         comment, englishMode, lyricEvidenceAllowed,
                         safeLyrics, IsProducerCollabRelease()))
                failureReason = "AI output failed grounding or account-lane validation";

            ReleaseCommentTrace trace;
            if (!string.IsNullOrWhiteSpace(failureReason) ||
                ReleaseCommentAlreadyUsed(comment, true))
            {
                if (string.IsNullOrWhiteSpace(failureReason))
                    failureReason = "AI output duplicated an existing comment";
                var outcome = BuildDiscussionSkeletonFallback(slot, takeKind,
                    failureReason);
                comment = outcome.text;
                trace = outcome.trace;
                trace.aiUsed = true;
                trace.aiFailed = true;
            }
            else
            {
                trace = DiscussionTrace(slot, slot.reactionPlan,
                    ReleaseCommentSourceType.DiscussionAI, "",
                    "LocalAudienceAI", true, false, "");
                if (HasOverlappingDiscussionFact(trace, comment))
                {
                    var outcome = BuildDiscussionSkeletonFallback(slot,
                        takeKind,
                        "AI output repeated a four-character topic fact");
                    comment = outcome.text;
                    trace = outcome.trace;
                    trace.aiUsed = true;
                    trace.aiFailed = true;
                }
            }

            if (slot.reactionPlan != null)
                slot.reactionPlan.text = comment;

            AddReleaseComment(slot.author, slot.persona, comment, true, trace);
            commentsScroll.y = 100000f;
        }

        FillOfflineCommentsToTarget(takeKind);
        aiGenerating = false;
        aiCommentStatus = SettingsText(
            $"评论区已加载 {liveComments.Count} 条 · 录音未发送",
            $"{liveComments.Count} COMMENTS LOADED · AUDIO STAYED LOCAL");
    }

    private string BuildBossOnlyAiPrompt(VocalTakeKind takeKind,
        string safeLyrics, bool lyricEvidenceAllowed, bool englishMode)
    {
        if (safeLyrics.Length > 320)
            safeLyrics = safeLyrics.Substring(0, 320);
        var themeEvidence = releaseTaskRelevanceScore >= 0
            ? TaskLyricRelevancePolicy.BuildProducerFeedback(
                briefIndex, safeLyrics, englishMode,
                releaseTaskRelevanceScore)
            : "";
        var assignment = producerCollabActive || producerCollabReleased
            ? englishMode
                ? "Producer collaboration; judge how the vocal works on the supplied beat."
                : "制作人合作；评价人声如何处理对方提供的Beat。"
            : specialDissActive
                ? englishMode
                    ? "Diss performance; judge the attack and delivery."
                    : "Diss演出；评价攻击性和演唱。"
                : freeSessionMode
                    ? englishMode
                        ? "Independent release with no assignment."
                        : "自由发布，没有创作委托。"
                : CurrentBriefDescription();
        var chaosEvidence = ChaosBossEvidence(englishMode);
        if (englishMode)
            return "/no_think\n" +
                   "Write one private label-boss note, not an audience comment. " +
                   "Use one concrete lyric observation and one actionable studio observation. " +
                   "Be direct, professional, and slightly sarcastic. Do not list numbers or categories. " +
                   "Do not invent lyrics. Output one line only, at most 180 characters.\n" +
                   $"Assignment: {assignment}\n" +
                   $"Professional writing note: {themeEvidence}\n" +
                   $"Actual performed words: {(lyricEvidenceAllowed ? safeLyrics : "unavailable")}\n" +
                   $"Vocal result: {ReleaseRecordingScore()}/100; beat result: {ReleaseBeatScore()}/100; overall: {rating}/100.\n" +
                   $"Vocal state: {takeKind}.\n" +
                   $"Mix quality context: {chaosEvidence}";
        return "/no_think\n" +
               "只写一条厂牌老板的私下反馈，不是网友评论。引用一个具体唱词观察，再给一个可执行的录音室判断。" +
               "直接、专业、略毒舌，不要逐项报分，不要编造歌词。只输出一行，最多180字。\n" +
               $"创作委托：{assignment}\n" +
               $"词作专业意见：{themeEvidence}\n" +
               $"实际演唱内容：{(lyricEvidenceAllowed ? safeLyrics : "不可用")}\n" +
               $"人声结果：{ReleaseRecordingScore()}/100；Beat结果：{ReleaseBeatScore()}/100；综合：{rating}/100。\n" +
               $"演唱状态：{takeKind}。\n" +
               $"混音质量背景：{chaosEvidence}";
    }

    private static string StripBossPrefix(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var trimmed = value.Trim();
        if (!trimmed.StartsWith("BOSS", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        var separator = trimmed.IndexOfAny(new[] { '|', '｜', ':', '：' });
        return separator >= 0 ? trimmed.Substring(separator + 1).Trim() :
            trimmed.Substring(4).Trim();
    }

    private List<PlannedAudienceComment> BuildPlannedAudienceComments(
        IList<CommentReaction> reactions, int startIndex)
    {
        var seed = releaseGeneration * 397 ^ releaseCount * 131 ^
                   briefIndex * 17;
        var reserved = new HashSet<string>(liveCommentAuthors,
            StringComparer.OrdinalIgnoreCase);
        foreach (var pending in pendingAiDiscussionComments)
            if (!string.IsNullOrWhiteSpace(pending?.author))
                reserved.Add(pending.author);
        var result = new List<PlannedAudienceComment>();
        for (var index = 0; index < reactions.Count; index++)
        {
            var plan = reactions[index];
            var purpose = PurposeForDiscussion(plan.topic, plan.perspective);
            var author = PickPlannedAudienceAuthor(
                plan.topic?.focusGene, reserved,
                seed + (startIndex + index) * 19, plan.identity,
                plan.reactionType);
            reserved.Add(author);
            if (!TryGetCommentPersona(author, out var persona))
                persona = CommentPersona.Casual;
            var identity = CommenterPreferencePolicy.IdentityFor(author,
                plan.identity);
            var wordingLevel = ReleaseListenerWordingPolicy.WordingLevelFor(
                identity);
            if (plan.topic?.perceptionFacts?.Count > 0)
            {
                var excluded = new HashSet<string>(liveCommentTraces
                    .Where(trace => trace != null)
                    .Select(trace => trace.observationEntryId),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var built in result)
                    if (!string.IsNullOrWhiteSpace(built?.observation?.id))
                        excluded.Add(built.observation.id);
                var naturalObservation = ReleaseListenerWordingPolicy
                    .PickObservation(plan.topic.perceptionFacts, wordingLevel,
                        plan.perspective, UsesEnglishContent(),
                        seed + (startIndex + index) * 43, excluded);
                if (naturalObservation != null)
                {
                    plan.observation = naturalObservation;
                    plan.identity = identity;
                }
            }
            var englishVoice = UsesEnglishContent()
                ? EnglishInternetVoicePolicy.Plan(author,
                    identity, plan.perspective, plan.topic,
                    startIndex + index, seed + (startIndex + index) * 23)
                : null;
            if (englishVoice != null)
            {
                plan.englishVoice = englishVoice;
                plan.lengthBand = EnglishInternetVoicePolicy.LengthBand(
                    englishVoice);
            }
            result.Add(new PlannedAudienceComment
            {
                planInstanceId = plan.planInstanceId,
                id = $"S{startIndex + index + 1}",
                author = author,
                persona = persona,
                purpose = purpose,
                reaction = ReactionForDiscussion(plan.perspective,
                    plan.topic?.reaction ?? AudienceReactionType.Curious),
                category = CategoryForDiscussion(plan.topic, identity),
                motivation = MotivationForDiscussion(plan.perspective),
                identity = identity,
                wordingLevel = wordingLevel,
                commentStyle = CommenterPreferencePolicy.StyleFor(author),
                focusGene = plan.topic?.focusGene,
                perceivedFact = plan.topic?.evidence,
                memorableMoment = plan.topic?.memorableMoment,
                analytical = identity == ListenerIdentityId.Producer ||
                             identity == ListenerIdentityId.FlowWatcher ||
                             identity == ListenerIdentityId.BarReader,
                lengthBand = plan.lengthBand,
                topic = plan.topic,
                perspective = plan.perspective,
                discussionReaction = plan.reactionType,
                observation = plan.observation,
                reactionPlan = plan,
                englishVoice = englishVoice
            });
        }
        return result;
    }

    private static ReleaseAudienceCommentPurpose PurposeForDiscussion(
        DiscussionTopic topic, DiscussionStance stance)
    {
        if (stance == DiscussionStance.Interprets)
            return ReleaseAudienceCommentPurpose.LyricInterpretation;
        if (stance == DiscussionStance.Defends)
            return ReleaseAudienceCommentPurpose.LoyalFan;
        if (stance == DiscussionStance.Jokes)
            return ReleaseAudienceCommentPurpose.Meme;
        if (topic == null) return ReleaseAudienceCommentPurpose.CommunityInteraction;
        switch (topic.kind)
        {
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning:
                return ReleaseAudienceCommentPurpose.LyricReaction;
            case DiscussionTopicKind.VocalMoment:
                return ReleaseAudienceCommentPurpose.VocalReaction;
            case DiscussionTopicKind.Hook:
                return ReleaseAudienceCommentPurpose.HookReaction;
            case DiscussionTopicKind.MixCollision:
            case DiscussionTopicKind.OverCompressed:
            case DiscussionTopicKind.Chaos:
                return ReleaseAudienceCommentPurpose.MixReaction;
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment:
                return ReleaseAudienceCommentPurpose.WeirdSoundReaction;
            case DiscussionTopicKind.Emotion:
                return ReleaseAudienceCommentPurpose.EmotionalReaction;
            default:
                return ReleaseAudienceCommentPurpose.BeatReaction;
        }
    }

    private static AudienceReactionType ReactionForDiscussion(
        DiscussionStance stance, AudienceReactionType fallback)
    {
        switch (stance)
        {
            case DiscussionStance.Resonates: return AudienceReactionType.Surprised;
            case DiscussionStance.Questions:
            case DiscussionStance.Interprets: return AudienceReactionType.Curious;
            case DiscussionStance.Disagrees: return AudienceReactionType.Critical;
            case DiscussionStance.Replays: return AudienceReactionType.Addicted;
            case DiscussionStance.Jokes: return AudienceReactionType.Laughing;
            case DiscussionStance.Defends: return AudienceReactionType.Defensive;
            case DiscussionStance.NoticesDelivery:
            case DiscussionStance.Observes: return AudienceReactionType.Impressed;
            default: return fallback;
        }
    }

    private static AudienceCommentCategory CategoryForDiscussion(
        DiscussionTopic topic, ListenerIdentityId identity)
    {
        if (identity == ListenerIdentityId.Producer ||
            identity == ListenerIdentityId.FlowWatcher)
            return AudienceCommentCategory.ProductionAnalysis;
        if (topic == null) return AudienceCommentCategory.CommunityInteraction;
        if (topic.kind == DiscussionTopicKind.LyricLine ||
            topic.kind == DiscussionTopicKind.LyricMeaning)
            return AudienceCommentCategory.LyricRelationship;
        if (topic.kind == DiscussionTopicKind.Emotion)
            return AudienceCommentCategory.EmotionalReaction;
        return AudienceCommentCategory.SoundMoment;
    }

    private static AudienceReactionMotivation MotivationForDiscussion(
        DiscussionStance stance)
    {
        switch (stance)
        {
            case DiscussionStance.Resonates: return AudienceReactionMotivation.ShareFeeling;
            case DiscussionStance.Interprets: return AudienceReactionMotivation.InterpretLyric;
            case DiscussionStance.Questions: return AudienceReactionMotivation.AskCommunity;
            case DiscussionStance.Disagrees: return AudienceReactionMotivation.DismissSong;
            case DiscussionStance.Replays: return AudienceReactionMotivation.ReplaySong;
            case DiscussionStance.Jokes: return AudienceReactionMotivation.MakeJoke;
            case DiscussionStance.Defends: return AudienceReactionMotivation.DefendArtist;
            case DiscussionStance.NoticesDelivery:
            case DiscussionStance.Observes: return AudienceReactionMotivation.ReplayMoment;
            default: return AudienceReactionMotivation.ShareFeeling;
        }
    }

    private string PickPlannedAudienceAuthor(
        string focusGene, HashSet<string> reserved, int seed,
        ListenerIdentityId requestedIdentity,
        ReactionType reaction = ReactionType.Curious)
    {
        var candidates = CommenterPreferencePolicy.Authors().ToArray();
        if (candidates.Length == 0)
            candidates = new[] { "@scrollingpast", "@busstop.wav" };
        var available = candidates.Where(candidate =>
                !reserved.Contains(candidate) && !liveCommentAuthors.Contains(candidate))
            .ToArray();
        if (available.Length == 0) available = candidates;
        Func<string, int> affinity = candidate =>
            CommenterPreferencePolicy.Affinity(candidate, focusGene) +
            CommenterPreferencePolicy.ReactionAffinity(candidate, reaction) +
            CommenterPreferencePolicy.IdentityAffinity(candidate,
                requestedIdentity);
        var bestAffinity = available.Select(affinity)
            .DefaultIfEmpty(-101).Max();
        var eligible = available.Where(candidate =>
            affinity(candidate) == bestAffinity).ToArray();
        if (eligible.Length == 0) eligible = candidates;
        var start = Mathf.Abs(seed) % eligible.Length;
        for (var offset = 0; offset < eligible.Length; offset++)
        {
            var candidate = eligible[(start + offset) % eligible.Length];
            if (!reserved.Contains(candidate) &&
                !liveCommentAuthors.Contains(candidate))
                return candidate;
        }
        return eligible[start];
    }

    private AudiencePerception BuildAudiencePerception(VocalTakeKind takeKind,
        bool lyricEvidenceAllowed, bool englishMode)
    {
        var master = SelectedReleaseMusicFile();
        if (master != null) MusicDNASystem.EnsureAssetDNA(master);
        var dna = master?.musicDNA;
        var tags = master?.tags ?? new List<string>();
        var melody = CalculateMelodyAttributes();
        var bassGene = master?.genes == null ? 0f : master.genes
            .Where(gene => gene != null && gene.type == GeneType.Bass)
            .Select(gene => gene.dominance).DefaultIfEmpty(0f).Max();
        var sampleGene = master?.genes == null ? 0f : master.genes
            .Where(gene => gene != null && !string.IsNullOrWhiteSpace(gene.geneId) &&
                gene.geneId.IndexOf("sample", StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(gene => gene.dominance).DefaultIfEmpty(0f).Max();
        var repetition = tags.Any(tag => !string.IsNullOrWhiteSpace(tag) &&
            (tag.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("repeat", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("stutter", StringComparison.OrdinalIgnoreCase) >= 0))
            ? 88f : Mathf.Max(0f, melody.catchy - 12f);
        var dynamicRangeEntry = dna?.values?.FirstOrDefault(value =>
            value != null && string.Equals(value.id, "dynamic_range",
                StringComparison.OrdinalIgnoreCase));
        // MusicDNA.Get returns zero for a missing key. Treating that zero as
        // measured dynamic range made almost every tagged song look 100%
        // compressed, which was the main source of repeated crowded topics.
        var dynamicRange = dynamicRangeEntry?.value ?? 65f;
        var compression = tags.Any(tag => !string.IsNullOrWhiteSpace(tag) &&
            (tag.IndexOf("compress", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("clip", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("overblown", StringComparison.OrdinalIgnoreCase) >= 0))
            ? 90f : Mathf.Max(dna?.Get("punch") ?? 0f,
                100f - dynamicRange);
        var audibleVocal = takeKind == VocalTakeKind.Performed ||
                           takeKind == VocalTakeKind.Unscripted ||
                           takeKind == VocalTakeKind.Fragmented;
        var hasBeat = ReleaseHasAudibleBeat(master);
        var audibleBeatElementCount = ReleaseAudibleBeatElementCount(master);
        var bass = currentReleaseOverblown808 ? 96f : Mathf.Max(bassGene,
            dna?.Get("bass") ?? 0f);
        var vocalPresence = audibleVocal
            ? Mathf.Max(25f, ReleaseRecordingScore()) : 0f;
        var arrangementDensity = hasBeat
            ? Mathf.Clamp01(audibleBeatElementCount / 3f) * 100f : 0f;
        var explicitMaskingTag = tags.Any(tag =>
            !string.IsNullOrWhiteSpace(tag) &&
            (tag.IndexOf("mask", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("collision", StringComparison.OrdinalIgnoreCase) >= 0 ||
             tag.IndexOf("crowded", StringComparison.OrdinalIgnoreCase) >= 0));
        var actualMaskingDetected = explicitMaskingTag ||
            audibleVocal && hasBeat && bass >= 72f && vocalPresence <= 55f;
        var perception = AudiencePerceptionPolicy.Build(new AudiencePerceptionInput
        {
            english = englishMode,
            emotion = Mathf.Max(dna?.Get("emotion") ?? 0f,
                recordingEmotionScore),
            story = releaseTaskRelevanceScore >= 0
                ? releaseTaskRelevanceScore
                : (dna?.Get("storytelling") ?? 0f) > 0f
                    ? dna.Get("storytelling") : ReleaseLyricScore,
            repetition = repetition,
            bass = bass,
            vocalPresence = vocalPresence,
            flow = Mathf.Max(dna?.Get("flow") ?? 0f, recordingFlowScore),
            pitchVariation = dna?.Get("pitch_variation") ?? 0f,
            compression = compression,
            chaos = Mathf.Max(currentReleaseMixChaos, master?.chaos ?? 0f),
            dynamicRange = dynamicRange,
            arrangementDensity = arrangementDensity,
            actualMaskingDetected = actualMaskingDetected,
            catchy = melody.catchy,
            groove = Mathf.Max(melody.groove, dna?.Get("groove") ?? 0f),
            samplePresence = tags.Any(tag => !string.IsNullOrWhiteSpace(tag) &&
                tag.IndexOf("sample", StringComparison.OrdinalIgnoreCase) >= 0)
                ? Mathf.Max(82f, sampleGene) : sampleGene,
            memeViral = releaseMemeViral,
            lyricEvidenceAllowed = lyricEvidenceAllowed && audibleVocal,
            presenceEvidenceProvided = true,
            hasAudibleVocal = audibleVocal,
            hasBeat = hasBeat,
            audibleBeatElementCount = audibleBeatElementCount
        });
        AddReleasePresetContextTags(perception, master);
        return perception;
    }

    private bool ReleaseHasAudibleBeat(MusicFileData master)
    {
        if (master == null) return false;
        if (master.type == MusicFileType.Beat ||
            master.type == MusicFileType.Instrument ||
            master.type == MusicFileType.Melody)
            return true;
        if ((master.beatProduction?.instrumentalSourceCount ?? 0) > 0)
            return true;
        if ((master.genes ?? new List<AudioGene>()).Any(gene => gene != null &&
            (gene.type == GeneType.Rhythm || gene.type == GeneType.Bass) &&
            gene.dominance > 0f))
            return true;
        return ReleaseInstrumentalSources(master).Count > 0;
    }

    private int ReleaseAudibleBeatElementCount(MusicFileData master)
    {
        if (master == null) return 0;
        var count = ReleaseInstrumentalSources(master).Count;
        count = Mathf.Max(count,
            master.beatProduction?.instrumentalSourceCount ?? 0);
        if (count == 0 && ReleaseHasAudibleBeat(master)) count = 1;
        return count;
    }

    private List<MusicFileData> ReleaseInstrumentalSources(
        MusicFileData master)
    {
        var result = new List<MusicFileData>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in (master?.sourceFileIds ?? new List<string>())
                     .Concat(master?.parentIds ?? new List<string>()))
        {
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;
            var source = FindMusicFile(id);
            if (!IsAudiencePerceptionBeatSource(source))
                continue;
            result.Add(source);
        }
        return result;
    }

    private static bool IsAudiencePerceptionBeatSource(MusicFileData source) =>
        source != null && (source.type == MusicFileType.Beat ||
            source.type == MusicFileType.Instrument ||
            source.type == MusicFileType.Melody ||
            source.type == MusicFileType.Sample);

    private void AddReleasePresetContextTags(AudiencePerception perception,
        MusicFileData master)
    {
        if (perception == null) return;
        string[] themeTags;
        switch (releaseTaskRelevanceScore >= 40 ? briefIndex : -1)
        {
            case 0:
                themeTags = new[] { "struggle", "theme_struggle", "hope",
                    "hope_theme", "underdog", "artist_story", "story_exists" };
                break;
            case 1:
                themeTags = new[] { "nostalgia", "old_feeling", "personal_theme" };
                break;
            case 2:
                themeTags = new[] { "dream", "theme_dream", "struggle",
                    "theme_struggle", "hope", "hope_theme" };
                break;
            case 3:
                themeTags = new[] { "loneliness", "sad_theme", "broken_dream",
                    "night_theme", "personal_theme" };
                break;
            case 4:
            case 5:
                themeTags = new[] { "night_theme", "loneliness", "personal_theme" };
                break;
            default:
                themeTags = new string[0];
                break;
        }
        foreach (var tag in themeTags) perception.AddContextTag(tag);
        if (master != null && master.darkness >= 65f)
            perception.AddContextTag("night_theme");
        if (master?.mixQuality >= 70f && currentReleaseMixChaos < 38f)
        {
            perception.AddContextTag("mix_good");
            perception.AddContextTag("mix_balance");
        }
        if (master?.beatProduction != null &&
            master.beatProduction.arrangement >= 11)
        {
            perception.AddContextTag("arrangement_good");
            perception.AddContextTag("arrangement");
        }
        if (recentReleaseRatings.Count > 0 &&
            rating >= recentReleaseRatings[recentReleaseRatings.Count - 1] + 8)
        {
            perception.AddContextTag("improvement");
            perception.AddContextTag("artist_growth");
        }
    }

    private List<string> BuildAudienceCommentableFacts(VocalTakeKind takeKind,
        bool lyricEvidenceAllowed, string safeLyrics, bool englishMode)
    {
        var facts = new List<string>();
        if (releaseTaskRelevanceScore >= 40)
        {
            var topicsEnglish = new[]
            {
                "The song is about keeping a struggling label alive.",
                "The song looks back on old basement days.",
                "The song is about refusing an ordinary life and chasing ambition.",
                "The song is about someone who left and the objects that remain.",
                "The song uses restraint and open space.",
                "The song hides bad news from family.",
                "The song treats a delivery dispute like a breakup.",
                "The song turns a convenience-store blackout into an epic.",
                "The song blames the morning for waking up late.",
                "The song tries to sound expensive on almost no money."
            };
            var topicsChinese = new[]
            {
                "这首歌在写一个快撑不下去但还活着的厂牌。",
                "这首歌在回望以前的地下室岁月。",
                "这首歌在写不甘普通和对未来的野心。",
                "这首歌在写有人离开后仍留在原地的物件。",
                "这首歌选择克制和留白。",
                "这首歌在写对家人隐瞒坏消息。",
                "这首歌把一次外卖纠纷写成了失恋。",
                "这首歌把便利店停电写成了一场史诗。",
                "这首歌把起床失败怪给了早晨。",
                "这首歌想用很少的钱制造昂贵感。"
            };
            if (briefIndex >= 0 && briefIndex < topicsEnglish.Length)
                facts.Add(englishMode
                    ? topicsEnglish[briefIndex] : topicsChinese[briefIndex]);
        }

        if (lyricEvidenceAllowed && !string.IsNullOrWhiteSpace(safeLyrics))
        {
            var anchor = SelectReleaseLyricAnchor(safeLyrics);
            if (!string.IsNullOrWhiteSpace(anchor))
                facts.Add(englishMode
                    ? $"One memorable line says: \"{anchor}\"."
                    : $"一句容易记住的唱词是：“{anchor}”。");
        }

        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
            facts.Add(englishMode ? "The upload has no audible vocal."
                : "成品里听不到人声。");

        // A lyric can itself contain words such as "score". Do not pass that
        // line into the forum model if it resembles internal vocabulary.
        facts.RemoveAll(ReleaseAudienceCommentPolicy.ContainsSystemLanguage);
        return facts;
    }

    private string SelectReleaseLyricAnchor(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return "";
        if (releaseTaskRelevanceScore >= 0)
        {
            var evidenceExcerpt = TaskLyricRelevancePolicy.BestEvidenceExcerpt(
                briefIndex, source, UsesEnglishContent());
            if (!string.IsNullOrWhiteSpace(evidenceExcerpt))
            {
                var completeLine = CompleteReleaseLyricLine(
                    source, evidenceExcerpt);
                if (!string.IsNullOrWhiteSpace(completeLine))
                    return completeLine;
            }
        }
        var separators = UsesEnglishContent()
            ? new[] { '\r', '\n', '.', '!', '?' }
            : new[] { '\r', '\n', '。', '！', '？' };
        var lines = source.Split(separators,
            StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return "";
        var selected = -1;
        var keyword = CurrentKeyword();
        if (!string.IsNullOrWhiteSpace(keyword))
            for (var index = 0; index < lines.Length; index++)
                if (lines[index].IndexOf(keyword,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    selected = index;
                    break;
                }
        if (selected < 0)
            selected = Mathf.Abs(briefIndex + releaseCount) % lines.Length;
        var anchor = lines[selected].Trim();
        var maximum = UsesEnglishContent() ? 72 : 28;
        return anchor.Length <= maximum ? anchor :
            anchor.Substring(0, maximum).Trim() + "…";
    }

    private string CompleteReleaseLyricLine(string source, string excerpt)
    {
        if (string.IsNullOrWhiteSpace(source) ||
            string.IsNullOrWhiteSpace(excerpt)) return "";
        var separators = UsesEnglishContent()
            ? new[] { '\r', '\n', '.', '!', '?' }
            : new[] { '\r', '\n', '。', '！', '？' };
        var target = NormalizeLyricMatch(excerpt);
        foreach (var part in source.Split(separators,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            var line = part.Trim();
            if (line.Length == 0 || NormalizeLyricMatch(line).IndexOf(
                    target, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            var maximum = UsesEnglishContent() ? 72 : 36;
            if (line.Length <= maximum) return line;
            var cut = maximum;
            for (var index = maximum - 1; index >= maximum / 2; index--)
                if (line[index] == '，' || line[index] == '；' ||
                    line[index] == ',' || line[index] == ';')
                {
                    cut = index;
                    break;
                }
            return line.Substring(0, cut).Trim() + "…";
        }
        return "";
    }

    private static string NormalizeLyricMatch(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private string BuildAudienceOnlyAiPrompt(
        List<PlannedAudienceComment> slots, bool englishMode)
    {
        var builder = new StringBuilder();
        builder.Append("/no_think\n");
        if (englishMode)
        {
            builder.Append("Write one natural music-forum post for each selected reaction. The discussion topic has already been chosen; you only give that listener a voice.\n");
            builder.Append("HARD RULES:\n");
            builder.Append("- React only to the supplied OBSERVATION, or to TOPIC and EVIDENCE when those are supplied. Do not review the whole song and do not introduce another music dimension.\n");
            builder.Append("- Several people may discuss the same topic. Let their stances differ instead of forcing topic coverage.\n");
            builder.Append("- Never mention games, players, tasks, assignments, briefs, requirements, keywords, scores, prompts, or objectives.\n");
            builder.Append("- Never invent lyrics, timestamps, people, events, or technical causes. Quote a lyric only when it appears verbatim in that reaction's TOPIC or EVIDENCE.\n");
            builder.Append("- Sound like a real reply section, not corrected classroom English: lowercase, fragments, compressed grammar, and reaction-first wording are welcome.\n");
            builder.Append("- Never output a meaningless noun plus a number such as 'music 2'. A timestamp is allowed only when TRUSTED TIMESTAMP supplies that exact value.\n");
            builder.Append("- Use at most two slang tokens. Use only: ngl, tho, fr, nah, bro, yall, kinda, lowkey, idk, rn. Obey the planned slang and emoji allowances exactly.\n");
            builder.Append("- Avoid generic filler such as 'I like this one', 'interesting', 'not really for me', or 'this is pretty good'. Prefer behavior, surprise, hesitation, or one concrete audible fact.\n");
        }
        else
        {
            builder.Append("为每个已经选好的观点写一条自然的音乐论坛留言。话题已由系统选好，你只负责让这个听众把反应说出来。\n");
            builder.Append("硬规则：\n");
            builder.Append("- 每条只回应给出的听感观察；只有提供了 TOPIC 与 EVIDENCE 时才可使用它们。不要顺手评价整首歌，也不要引入另一个音乐维度。\n");
            builder.Append("- 多个人可以讨论同一个话题；用不同立场形成讨论，不要为了覆盖面强行换话题。\n");
            builder.Append("- 禁止提到游戏、玩家、任务、创作委托、要求、关键词、匹配率、分数、prompt、brief 或 objective。\n");
            builder.Append("- 禁止编造歌词、时间点、人物、事件，或把猜测写成确定的技术原因。无声话题允许把耳机坏了之类的误解写成疑问或玩笑。只有 TOPIC 或 EVIDENCE 中逐字出现的歌词才可以引用。\n");
            builder.Append("- 像一个人随手留言，不要像乐评人在解释分类。\n");
            builder.Append("- 你不是音频分析员，只是随手留言的普通网友。不要解释检测结果，不使用前景、占比、频段、动态、可听内容、人声进入等分析术语。允许吐槽、疑问、误解、玩梗和极短评论。多数评论控制在4至15个字，不要求语法完整；不同评论不要换一种说法重复同一个事实。\n");
        }
        var promptTakeKind = AnalyzeVocalTake(out _, out _);
        builder.Append(englishMode ? "SELECTED REACTIONS:\n" : "已选反应：\n");
        foreach (var slot in slots)
        {
            var topic = slot.topic;
            if (slot.reactionPlan?.freeListenerReaction == true)
            {
                builder.Append(slot.id).Append(" | ").Append(slot.author).Append('\n')
                    .Append(englishMode ? "FREE LISTENER: " : "普通听众：")
                    .Append(englishMode
                        ? "Leave a low-information casual reaction only: keep listening, scroll away, replay, confusion, ordinary like/dislike, or a passing remark. Do not mention a topic, gene, evidence, production detail, metaphor, or cause."
                        : "只留一句低信息口语：继续听、划走、重播、困惑、普通喜欢/不喜欢或随手留言。不要提话题、基因、证据、制作细节、比喻或原因。")
                    .Append('\n');
                if (englishMode)
                    AppendEnglishInternetVoicePrompt(builder, slot);
                continue;
            }
            builder.Append(slot.id).Append(" | ").Append(slot.author)
                .Append('\n');
            var missingVocalTopic = !englishMode &&
                topic?.kind == DiscussionTopicKind.MissingVocal;
            if (missingVocalTopic)
            {
                var emptyRecording = topic.id == AudienceTraitId.EmptyRecording
                    .ToString().ToLowerInvariant();
                builder.Append("听后状态：")
                    .Append(emptyRecording
                        ? "Beat和vocal都接近没有。"
                        : promptTakeKind == VocalTakeKind.Silent
                            ? "有vocal文件，但声音非常小。"
                            : "Beat存在，但完全听不到rapper。")
                    .Append('\n');
                builder.Append("留言方式：只写普通网友听完的第一反应；可以吐槽、疑问、误解或玩梗，不要复述检测结论，不要使用分析术语。优先4至15个字。\n");
            }
            var layeredWording = topic?.perceptionFacts?.Count > 0;
            if (!layeredWording && !missingVocalTopic)
                builder.Append(englishMode ? "TOPIC: " : "TOPIC：")
                    .Append(topic?.subject ?? "").Append('\n')
                    .Append(englishMode ? "EVIDENCE: " : "EVIDENCE：")
                    .Append(topic?.evidence ?? "").Append('\n');
            if (!layeredWording && !missingVocalTopic &&
                !string.IsNullOrWhiteSpace(topic?.context))
                builder.Append(englishMode ? "CONTEXT: " : "CONTEXT：")
                    .Append(topic.context).Append('\n');
            var observation = slot.observation ?? slot.reactionPlan?.observation;
            if (observation != null && !missingVocalTopic)
            {
                builder.Append(englishMode ? "OBSERVATION: " : "观察：")
                    .Append(observation.observation).Append('\n');
            }
            builder.Append(englishMode ? "METAPHOR ALLOWED: " : "允许比喻：")
                .Append(slot.reactionPlan?.metaphorAllowed == true
                    ? (englishMode ? "yes" : "是")
                    : (englishMode ? "no" : "否")).Append('\n');
            builder.Append(englishMode ? "PERSON: " : "PERSON：")
                .Append(IdentityPrompt(slot.identity, englishMode)).Append('\n')
                .Append(englishMode ? "WORDING LEVEL: " : "表达层级：")
                .Append(slot.wordingLevel).Append('\n')
                .Append(englishMode ? "REACTION: " : "REACTION：")
                .Append(slot.discussionReaction).Append('\n')
                .Append(englishMode ? "PERSPECTIVE: " : "PERSPECTIVE：")
                .Append(DiscussionStancePrompt(slot.perspective, englishMode)).Append('\n')
                .Append(englishMode ? "VOICE: " : "VOICE：")
                .Append(slot.commentStyle).Append("; ")
                .Append(StylePrompt(slot.identity, englishMode)).Append("; ")
                .Append(LengthPrompt(slot.lengthBand, englishMode)).Append('\n');
            if (englishMode)
                AppendEnglishInternetVoicePrompt(builder, slot);
        }
        builder.Append(englishMode
            ? "Output exactly one line per reaction as <the exact reaction id>|@account|comment. Copy each listed reaction id and account exactly. No extra text."
            : "每个反应严格输出一行，格式是：<上面给出的反应ID>|@账号|评论。反应ID和账号必须逐字复制，不要输出其他内容。");
        return builder.ToString();
    }

    private static void AppendPerceptionFacet(StringBuilder builder,
        string heading, AudiencePerceptionFacet facet)
    {
        if (facet == null || facet.impressions.Count == 0) return;
        builder.Append(heading).Append(":\n");
        foreach (var impression in facet.impressions)
            builder.Append("- ").Append(impression).Append('\n');
    }

    private static void AppendMemorableMoments(StringBuilder builder,
        AudiencePerception perception, bool englishMode)
    {
        if (perception == null || perception.memorableMoments.Count == 0)
            return;
        builder.Append(englishMode ? "MEMORABLE MOMENTS:\n" : "【明显瞬间】：\n");
        foreach (var moment in perception.memorableMoments)
        {
            builder.Append("- ");
            if (!string.IsNullOrWhiteSpace(moment.timestamp))
                builder.Append(moment.timestamp).Append(' ');
            builder.Append(moment.description).Append('\n');
        }
    }

    private static string IdentityPrompt(ListenerIdentityId identity,
        bool englishMode)
    {
        if (englishMode)
            switch (identity)
            {
                case ListenerIdentityId.LyricResonator: return "a listener who relates lyrics to life";
                case ListenerIdentityId.BarReader: return "a close reader of bars";
                case ListenerIdentityId.LateNightListener: return "someone who found the song late at night";
                case ListenerIdentityId.Producer: return "a producer who notices sound choices";
                case ListenerIdentityId.FlowWatcher: return "a listener focused on pocket and delivery";
                case ListenerIdentityId.HookLooper: return "a compulsive hook replayer";
                case ListenerIdentityId.LoyalFan: return "a loyal supporter";
                case ListenerIdentityId.Skeptic: return "a blunt skeptic";
                default: return "someone who randomly scrolled into the song";
            }
        switch (identity)
        {
            case ListenerIdentityId.LyricResonator: return "容易把歌词联想到自己经历的人";
            case ListenerIdentityId.BarReader: return "会认真读唱词细节的人";
            case ListenerIdentityId.LateNightListener: return "凌晨偶然刷到这首歌的人";
            case ListenerIdentityId.Producer: return "只在听见制作细节时开口的人";
            case ListenerIdentityId.FlowWatcher: return "先注意Flow和落点的人";
            case ListenerIdentityId.HookLooper: return "会反复重播Hook的人";
            case ListenerIdentityId.LoyalFan: return "愿意维护歌手的老听众";
            case ListenerIdentityId.Skeptic: return "说话直接的怀疑者";
            default: return "随机刷到、随手留言的人";
        }
    }

    private static string DiscussionStancePrompt(DiscussionStance stance,
        bool englishMode)
    {
        if (englishMode)
            switch (stance)
            {
                case DiscussionStance.Resonates: return "it hits something personal";
                case DiscussionStance.Questions: return "genuinely asks what it means or what happened";
                case DiscussionStance.Interprets: return "offers one tentative interpretation";
                case DiscussionStance.Disagrees: return "pushes back without reviewing everything";
                case DiscussionStance.Replays: return "went back specifically for this";
                case DiscussionStance.Jokes: return "makes a short joke about this exact detail";
                case DiscussionStance.NoticesDelivery: return "notices how this moment was delivered";
                case DiscussionStance.Defends: return "defends this exact choice";
                default: return "points out this concrete detail";
            }
        switch (stance)
        {
            case DiscussionStance.Resonates: return "这件事让你联想到自己";
            case DiscussionStance.Questions: return "真心追问这件事是什么意思或发生了什么";
            case DiscussionStance.Interprets: return "给出一个不确定但具体的理解";
            case DiscussionStance.Disagrees: return "只反对这个点，不顺手评价整首歌";
            case DiscussionStance.Replays: return "专门为了这里倒回去听";
            case DiscussionStance.Jokes: return "只围绕这个细节开一个短梗";
            case DiscussionStance.NoticesDelivery: return "注意到这个瞬间是怎么唱出来的";
            case DiscussionStance.Defends: return "只维护这个具体选择";
            default: return "指出这个具体细节";
        }
    }

    private static string StylePrompt(ListenerIdentityId identity,
        bool englishMode)
    {
        if (englishMode)
            return identity == ListenerIdentityId.Producer ||
                   identity == ListenerIdentityId.FlowWatcher ||
                   identity == ListenerIdentityId.BarReader
                ? "one concrete observation, compact wording"
                : identity == ListenerIdentityId.RandomScroller ||
                  identity == ListenerIdentityId.Skeptic
                    ? "short, impulsive internet speech"
                    : "personal and conversational";
        return identity == ListenerIdentityId.Producer ||
               identity == ListenerIdentityId.FlowWatcher ||
               identity == ListenerIdentityId.BarReader
            ? "只说一个具体观察，措辞简短"
            : identity == ListenerIdentityId.RandomScroller ||
              identity == ListenerIdentityId.Skeptic
                ? "短、直接、像随手发出的网络留言"
                : "个人化、口语化，不像乐评";
    }

    private static string PurposePromptName(
        ReleaseAudienceCommentPurpose purpose)
        => purpose.ToString().ToUpperInvariant();

    private static string LengthPrompt(ReleaseAudienceLengthBand band,
        bool englishMode)
    {
        if (englishMode)
            return band == ReleaseAudienceLengthBand.Micro ? "1-4 words" :
                band == ReleaseAudienceLengthBand.Short ? "3-9 words" :
                band == ReleaseAudienceLengthBand.Medium ? "7-16 words" :
                "12-28 words";
        if (band == ReleaseAudienceLengthBand.Micro) return "1-4个字";
        return band == ReleaseAudienceLengthBand.Short ? "2-7个字" :
            band == ReleaseAudienceLengthBand.Medium ? "8-15个字" :
            "16-30个字";
    }

    private static void AppendEnglishInternetVoicePrompt(
        StringBuilder builder, PlannedAudienceComment slot)
    {
        var voice = slot?.englishVoice;
        if (voice == null) return;
        builder.Append("INTERNET VOICE: profile=").Append(voice.profile)
            .Append("; intent=").Append(voice.intent)
            .Append("; shape=").Append(voice.shape).Append('\n')
            .Append("SLANG: ")
            .Append(voice.allowSlang ? "allowed; preferred token=" +
                voice.slangToken : "none").Append('\n')
            .Append("EMOJI: exactly ").Append(voice.emojiCount)
            .Append(voice.emojiCount > 0 ? " from " + voice.emoji : "")
            .Append('\n')
            .Append("TRUSTED TIMESTAMP: ")
            .Append(voice.allowTimestamp ? voice.trustedTimestamp : "none")
            .Append('\n')
            .Append("SOCIAL AGREEMENT: ")
            .Append(voice.socialAgreement
                ? "yes; react like a brief agreement with another listener and add no new song fact"
                : "no")
            .Append('\n')
            .Append("UPPERCASE EMPHASIS: ")
            .Append(voice.uppercaseEmphasis ? "one short fragment allowed" : "none")
            .Append('\n');
    }

    private static string PurposePromptInstruction(
        ReleaseAudienceCommentPurpose purpose, bool englishMode)
    {
        if (englishMode)
            switch (purpose)
            {
                case ReleaseAudienceCommentPurpose.HaterShort:
                    return "a dismissive insult or shocked reaction; no explanation";
                case ReleaseAudienceCommentPurpose.LyricReaction:
                    return "react to the one quoted line; do not discuss anything else";
                case ReleaseAudienceCommentPurpose.LyricInterpretation:
                    return "interpret the lyric perception without quoting the supplied line";
                case ReleaseAudienceCommentPurpose.SelfProjection:
                    return "connect the feeling to your own life without quoting lyrics";
                case ReleaseAudienceCommentPurpose.MemorableMoment:
                    return "react to the supplied memorable moment; use its timestamp only if one was supplied";
                case ReleaseAudienceCommentPurpose.CommunityInteraction:
                    return "ask or address other listeners like a real reply section";
                case ReleaseAudienceCommentPurpose.ProductionInsight:
                    return "one audible production observation, no score and no review summary";
                case ReleaseAudienceCommentPurpose.Meme:
                    return "turn the strange moment into an internet reaction";
                case ReleaseAudienceCommentPurpose.LoyalFan:
                    return "defend the artist even if the song is rough";
                case ReleaseAudienceCommentPurpose.BeatReaction:
                    return "react only to the beat or drums";
                case ReleaseAudienceCommentPurpose.VocalReaction:
                    return "react only to the vocal delivery or pocket";
                case ReleaseAudienceCommentPurpose.EmotionalReaction:
                    return "give one immediate feeling, not an analysis";
                case ReleaseAudienceCommentPurpose.PreviousSongComparison:
                    return "compare the vibe with an earlier release";
                case ReleaseAudienceCommentPurpose.HookReaction:
                    return "react only to how the hook or loop stays in your head";
                case ReleaseAudienceCommentPurpose.MixReaction:
                    return "react only to the supplied mix evidence; do not turn compression or chaos into layer crowding";
                case ReleaseAudienceCommentPurpose.WeirdSoundReaction:
                    return "react to the unusual sound without inventing its source";
                default:
                    return "a harmless unrelated internet thought; invent no song facts";
            }
        switch (purpose)
        {
            case ReleaseAudienceCommentPurpose.HaterShort:
                return "一句嫌弃或震惊，不解释";
            case ReleaseAudienceCommentPurpose.LyricReaction:
                return "只回应那句被引用的唱词";
            case ReleaseAudienceCommentPurpose.LyricInterpretation:
                return "根据歌词听感做一句解读，但不要再次引用原句";
            case ReleaseAudienceCommentPurpose.SelfProjection:
                return "把感受投射到自己的经历，不引用唱词";
            case ReleaseAudienceCommentPurpose.MemorableMoment:
                return "只回应给出的明显瞬间；没有提供时间就禁止编秒数";
            case ReleaseAudienceCommentPurpose.CommunityInteraction:
                return "像真实评论区一样询问或招呼其他听众";
            case ReleaseAudienceCommentPurpose.ProductionInsight:
                return "只说一个能听见的制作观察，不报分也不总结作品";
            case ReleaseAudienceCommentPurpose.Meme:
                return "把奇怪瞬间变成网络反应";
            case ReleaseAudienceCommentPurpose.LoyalFan:
                return "即使歌很糙也替歌手说话";
            case ReleaseAudienceCommentPurpose.BeatReaction:
                return "只回应Beat或鼓";
            case ReleaseAudienceCommentPurpose.VocalReaction:
                return "只回应人声唱法或Pocket";
            case ReleaseAudienceCommentPurpose.EmotionalReaction:
                return "只说一个即时感受，不分析";
            case ReleaseAudienceCommentPurpose.PreviousSongComparison:
                return "只比较上一首的听感";
            case ReleaseAudienceCommentPurpose.HookReaction:
                return "只回应Hook、循环或洗脑感";
            case ReleaseAudienceCommentPurpose.MixReaction:
                return "只回应给出的具体混音证据；不能把压缩或混乱自动说成声部拥挤";
            case ReleaseAudienceCommentPurpose.WeirdSoundReaction:
                return "只回应那个怪声音，不编造它的来源";
            default:
                return "无害的跑题网络反应，不编造歌曲事实";
        }
    }

    private static bool TryParsePlannedAudienceComment(string raw,
        PlannedAudienceComment slot, out string comment)
    {
        comment = "";
        if (string.IsNullOrWhiteSpace(raw) || slot == null) return false;
        var first = raw.IndexOfAny(new[] { '|', '｜' });
        if (first <= 0) return false;
        var second = raw.IndexOfAny(new[] { '|', '｜' }, first + 1);
        if (second <= first + 1 || second >= raw.Length - 1) return false;
        var id = raw.Substring(0, first).Trim();
        var author = raw.Substring(first + 1, second - first - 1).Trim();
        if (!string.Equals(id, slot.id, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(author, slot.author,
                StringComparison.OrdinalIgnoreCase))
            return false;
        comment = raw.Substring(second + 1).Trim();
        return comment.Length >= 2;
    }

    [Obsolete("Legacy complete-sentence pool. Ordinary release comments must use DiscussionTopic.", true)]
    private string BuildPlannedAudienceFallback(PlannedAudienceComment slot,
        VocalTakeKind takeKind)
    {
        var english = UsesEnglishContent();
        switch (slot.purpose)
        {
            case ReleaseAudienceCommentPurpose.HaterShort:
                return english ? "you like this?" : "真觉得好听？";
            case ReleaseAudienceCommentPurpose.LyricReaction:
                return BuildPlannedLyricReactionFallback();
            case ReleaseAudienceCommentPurpose.LyricInterpretation:
                return slot.motivation == AudienceReactionMotivation.ProjectSelf
                    ? english ? "Sometimes it is not about winning, just refusing to fold"
                        : "有时候不是想赢，只是有点不想认输"
                    : english ? "Feels like he is talking about himself, not a place"
                        : "感觉他说的不是地方，是那个还不肯认输的自己";
            case ReleaseAudienceCommentPurpose.SelfProjection:
                return english ? "Sometimes it is not about winning, just refusing to fold"
                    : "有时候不是想赢，只是有点不想认输";
            case ReleaseAudienceCommentPurpose.MemorableMoment:
                return BuildMemorableMomentFallback(slot, english);
            case ReleaseAudienceCommentPurpose.CommunityInteraction:
                return english ? "Anyone else replay that part immediately?"
                    : "我一个人觉得那一下有点东西吗？";
            case ReleaseAudienceCommentPurpose.ProductionInsight:
                return BuildProductionInsightFallback(slot, english);
            case ReleaseAudienceCommentPurpose.Meme:
                return english ? "BRO 😭" : "哥们😭";
            case ReleaseAudienceCommentPurpose.LoyalFan:
                return english
                    ? "Still here, still supporting, and you all are acting like this song ruined your whole week."
                    : "还在支持，继续走，你们没必要黑成这样。";
            case ReleaseAudienceCommentPurpose.BeatReaction:
                return slot.reaction == AudienceReactionType.Critical
                    ? english ? "the drums keep fighting each other"
                        : "这个鼓怎么还在打架"
                    : english ? "that kick actually has something"
                        : "这个鼓真的有东西";
            case ReleaseAudienceCommentPurpose.VocalReaction:
                return slot.reaction == AudienceReactionType.Critical
                    ? english ? "the vocal keeps chasing the pocket"
                        : "人声一路追着拍点跑"
                    : english ? "that voice has feeling before any polish"
                        : "这嗓子不用修就有感觉";
            case ReleaseAudienceCommentPurpose.EmotionalReaction:
                return english ? "That actually hurt." : "这下真破防了";
            case ReleaseAudienceCommentPurpose.PreviousSongComparison:
                return english
                    ? "Last song felt safer; this time the mess at least sounds like you meant every second of it."
                    : "上一首更稳，这次至少真的像你自己想唱的。";
            case ReleaseAudienceCommentPurpose.HookReaction:
                return english ? "I already played that hook four times"
                    : "我已经点开第四遍了";
            case ReleaseAudienceCommentPurpose.MixReaction:
                if (slot.topic?.kind == DiscussionTopicKind.OverCompressed)
                    return english
                        ? "this part feels a little flat"
                        : "这块听着有点太平了";
                if (slot.topic?.kind == DiscussionTopicKind.Chaos)
                    return english
                        ? "the sound hierarchy changes before it settles"
                        : "声音主次还没稳定就又变了";
                if (slot.topic?.kind != DiscussionTopicKind.MixCollision)
                    return english ? "the mix needs another listen"
                        : "这个混音我得再听一次";
                return slot.reaction == AudienceReactionType.Impressed
                    ? english ? "the low end choice is actually bold"
                        : "低频处理其实挺大胆"
                    : english ? "the mix has every layer fighting for the door"
                        : "混音挤得每层都在抢门";
            case ReleaseAudienceCommentPurpose.WeirdSoundReaction:
                return slot.reaction == AudienceReactionType.Surprised
                    ? english ? "that opening sample grabbed me immediately"
                        : "开头那个Sample直接抓住我了"
                    : english ? "what is that sound at the start"
                        : "开头那个声音是什么";
            default:
                return AudienceReactionTemplateLibrary.Pick(slot.reaction,
                    english, releaseGeneration * 31 + StableCommentSeed(slot.id));
        }
    }

    private string BuildPlannedLyricReactionFallback()
    {
        var source = ReleaseLyricCommentText;
        var anchor = SelectReleaseLyricAnchor(source).Trim();
        if (UsesEnglishContent())
        {
            var words = anchor.Split(new[]
            {
                ' ', '\t', '\r', '\n', '.', ',', '!', '?', ';', ':',
                '\"', '\'', '(', ')', '[', ']'
            }, StringSplitOptions.RemoveEmptyEntries);
            var fragment = "that part";
            foreach (var word in words)
                if (word.Length >= 4 &&
                    !ReleaseAudienceCommentPolicy.ContainsSystemLanguage(word))
                {
                    fragment = word;
                    break;
                }
            return $"That \"{fragment}\" line stayed with me after the song ended";
        }

        var chineseFragment =
            AudiencePerceptionPolicy.ChineseLyricReactionExcerpt(anchor);
        return $"“{chineseFragment}”这句真的有点扎心";
    }

    private static string BuildMemorableMomentFallback(
        PlannedAudienceComment slot, bool english)
    {
        var moment = slot?.memorableMoment;
        var prefix = moment != null && !string.IsNullOrWhiteSpace(moment.timestamp)
            ? moment.timestamp + " " : "";
        var gene = slot?.focusGene ?? moment?.focusGene ?? "";
        if (gene.Contains("sample"))
            return prefix + (english ? "that opening sample grabbed me immediately"
                : "开头那个Sample一出来就抓住我了");
        if (gene.Contains("hook") || gene.Contains("catchy"))
            return prefix + (english ? "the hook came in and got me immediately"
                : "副歌一进来真的抓住我了");
        if (gene.Contains("bass") || gene.Contains("808") ||
            gene.Contains("rhythm"))
            return prefix + (english ? "that first low-end hit got me"
                : "低频第一次压进来的那一下有感觉");
        if (gene.Contains("vocal") || gene.Contains("performance"))
            return prefix + (english ? "that vocal lift actually got me"
                : "人声抬起来的那一下有点狠");
        if (gene.Contains("chaos") || gene.Contains("compression") ||
            gene.Contains("mix"))
            return prefix + (english ? "I did not get that moment so I ran it back"
                : "那一下我真没懂但又倒回去了");
        return prefix + (english ? "that moment made me run it back"
            : "那一段我又倒回去听了一遍");
    }

    private static string BuildProductionInsightFallback(
        PlannedAudienceComment slot, bool english)
    {
        var gene = slot?.focusGene ?? "";
        var critical = slot != null &&
                       slot.reaction == AudienceReactionType.Critical;
        if (gene.Contains("performance") || gene.Contains("flow"))
            return critical
                ? english ? "the vocal keeps landing beside the pocket"
                    : "人声落点一直在Pocket旁边"
                : english ? "the vocal pocket actually moves with the drums"
                    : "人声落点这次真跟着鼓走了";
        if (slot?.topic?.kind == DiscussionTopicKind.MixCollision)
            return critical
                ? english ? "the mix has every layer fighting for space"
                    : "混音里每一层都在抢空间"
                : english ? "the mix leaves the low end real space"
                    : "混音真的给低频留出了空间";
        if (slot?.topic?.kind == DiscussionTopicKind.OverCompressed ||
            gene.Contains("compression"))
            return critical
                ? english ? "the drums lost some punch"
                    : "鼓的冲击感弱了一点"
                : english ? "it stays pushed but the hits keep their shape"
                    : "一直顶着但每一下的轮廓还在";
        if (slot?.topic?.kind == DiscussionTopicKind.Chaos ||
            gene.Contains("chaos"))
            return critical
                ? english ? "the sound hierarchy changes before it can settle"
                    : "声音主次还没稳定就又变了"
                : english ? "the unstable turns give the section its identity"
                    : "几次不稳定的转向反而成了这段的性格";
        if (gene.Contains("sample"))
            return english ? "that sample choice carries the opening"
                : "开头那个Sample把气氛立住了";
        return critical
            ? english ? "the kick and bass keep fighting each other"
                : "Kick和低频一直在互相抢位置"
            : english ? "the low end choice is actually bold"
                : "低频处理其实挺大胆";
    }

    //  Ollama communication  (lines 14464 – 14534)
    // ──────────────────────────────────────────────

    private static UnityWebRequest CreateOllamaRequest(OllamaRequest data, int timeoutSeconds)
    {
        var ollamaUrl = ResolveOllamaRequestUrl();
        var request = new UnityWebRequest(ollamaUrl, "POST");
        var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
        request.uploadHandler = new UploadHandlerRaw(bytes);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = timeoutSeconds;
        return request;
    }

    private static string ResolveOllamaRequestUrl()
    {
        var ollamaUrl = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_OLLAMA_URL");
        if (string.IsNullOrWhiteSpace(ollamaUrl))
        {
            var bundledOllama = ResolveBundledOllamaExecutable();
            ollamaUrl = File.Exists(bundledOllama)
                ? "http://127.0.0.1:11435/api/generate"
                : "http://127.0.0.1:11434/api/generate";
        }
        return ollamaUrl;
    }

    private static string ResolveBundledOllamaExecutable()
    {
        var directory = Path.Combine(BundledRuntimeRoot(), "Ollama");
        var candidates = new[]
        {
            Path.Combine(directory, "ollama.exe"),
            Path.Combine(directory, "ollama")
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return candidates[0];
    }

    private static List<string> CleanAiLines(string raw, int maxLines = 4, int maxLength = 48)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(raw)) return result;
        raw = raw.Replace("<think>", "").Replace("</think>", "");
        var lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var original in lines)
        {
            var line = original.Trim().Trim('"', '“', '”', '\'', ' ');
            line = line.TrimStart('-', '•', '*', ' ');
            if (line.Length > 2 && char.IsDigit(line[0]) && (line[1] == '.' || line[1] == '、'))
                line = line.Substring(2).Trim();
            if (line.Length < 2 || line.StartsWith("Thinking", StringComparison.OrdinalIgnoreCase))
                continue;
            if (maxLength > 0 && line.Length > maxLength)
                line = line.Substring(0, maxLength);
            result.Add(line);
            if (result.Count == maxLines) break;
        }
        return result;
    }

    private static bool GeneratedTextMatchesLanguage(string value,
        bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var latinLetters = 0;
        var cjkCharacters = 0;
        foreach (var character in value)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z')
                latinLetters++;
            else if (character >= 0x3400 && character <= 0x9fff)
                cjkCharacters++;
        }

        if (englishMode)
            return cjkCharacters == 0 && latinLetters >= 8;
        // Allow English artist names and rap terms inside Chinese sentences,
        // but require real CJK content before accepting a generated result.
        return cjkCharacters >= 4;
    }

    private static bool GeneratedAudienceTextMatchesLanguage(string value,
        bool englishMode)
    {
        if (!englishMode) return GeneratedTextMatchesLanguage(value, false);
        if (string.IsNullOrWhiteSpace(value)) return false;
        var latinLetters = 0;
        foreach (var character in value)
        {
            if (character >= 0x3400 && character <= 0x9fff)
                return false;
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z')
                latinLetters++;
        }
        // Micro reactions such as "nah" and "wait", plus planned emoji-only
        // reactions, are intentional English-feed shapes.
        return latinLetters >= 2 ||
               ReleaseAudienceCommentPolicy.EmojiCount(value) > 0;
    }

    // ──────────────────────────────────────────────
    //  Release generation & scoring  (lines 14549 – 14741)
    // ──────────────────────────────────────────────

    private TaskReleaseReadiness TaskReleaseReadinessFor(MusicFileData master)
    {
        if (!IsTaskReleaseRoute()) return TaskReleaseReadiness.Ready;
        // FEAT is an assigned-beat delivery, not a lyric/performance task.
        // The selected master is validated separately by provenance below.
        if (producerCollabActive) return TaskReleaseReadiness.Ready;

        bool hasTaskLyrics;
        bool hasTaskRecording;
        if (master != null)
        {
            // A saved vocal stamps its task index and lyric draft onto every
            // descendant mix. Validate the chosen master, so an old song or
            // an instrumental cannot borrow transient work from this session.
            var matchesCurrentTask =
                ResolveMusicFileLyricTaskIndex(master) == briefIndex;
            hasTaskRecording = matchesCurrentTask;
            hasTaskLyrics = matchesCurrentTask &&
                            TaskReleaseReadinessPolicy.HasCompleteLyricDraft(
                                ResolveMusicFileLyrics(master, false));
        }
        else
        {
            // The legacy/tutorial mixer releases the current workstation
            // directly instead of choosing a library master.
            hasTaskLyrics = TaskReleaseReadinessPolicy.HasCompleteLyricDraft(
                                lyrics) &&
                            (LyricBuilderAllLinesConfirmed() ||
                             tutorialLyricsGenerated);
            hasTaskRecording = vocalClip != null &&
                               !isRecording && !isArmingRecording;
        }

        return TaskReleaseReadinessPolicy.Evaluate(true,
            hasTaskLyrics, hasTaskRecording);
    }

    private string TaskReleaseRequirementMessage(
        TaskReleaseReadiness readiness)
    {
        switch (readiness)
        {
            case TaskReleaseReadiness.MissingLyrics:
                return SettingsText(
                    "任务曲暂不能发布：请先完成当前任务的写词，再重新混音。",
                    "TASK SONG LOCKED: FINISH THE CURRENT TASK LYRICS, THEN REMIX.");
            case TaskReleaseReadiness.MissingRecording:
                return SettingsText(
                    "任务曲暂不能发布：请先完成当前任务的录音并保存 Take，再重新混音。",
                    "TASK SONG LOCKED: RECORD AND SAVE THE CURRENT TASK TAKE, THEN REMIX.");
            case TaskReleaseReadiness.MissingLyricsAndRecording:
                return SettingsText(
                    "任务曲暂不能发布：请先完成当前任务的写词和录音，再重新混音。",
                    "TASK SONG LOCKED: FINISH THE CURRENT TASK LYRICS AND RECORDING, THEN REMIX.");
            default:
                return "";
        }
    }

    private bool ReleaseMasterAlreadyPublished(MusicFileData file)
        => file != null && (file.hasBeenReleased || FindMusicFile(file.id)?.hasBeenReleased == true);

    private bool CanPublishReleaseMaster(MusicFileData file)
        => releaseRouteSelection >= 0 && file != null && file.type == MusicFileType.FullMix &&
           file.clip != null && !ReleaseMasterAlreadyPublished(file) &&
           MeetsProducerFeatBeatRequirement(file) &&
           TaskReleaseReadinessFor(file) == TaskReleaseReadiness.Ready;

    private string ReleaseAlreadyPublishedMessage() => SettingsText(
        "这个版本已经发行。请重新混音并保存新成品后再发布。",
        "ALREADY RELEASED. REMIX AND SAVE A NEW MASTER TO PUBLISH AGAIN.");

    private void RememberVisibleLegacyRelease()
    {
        // Hot reload can be displaying a release that predates this flag.
        // Only that completed result identifies a legacy master with certainty.
        if (stage != Stage.Release || releaseUploadPending || releaseCount <= 0 ||
            releaseSequenceStartedAt == -100f) return;
        var file = FindMusicFile(selectedReleaseMusicFileId);
        if (file == null || file.type != MusicFileType.FullMix || file.hasBeenReleased) return;
        file.hasBeenReleased = true;
        modularRoomController?.RecordReleasedSong(file.id);
        studioReleaseShelfOffset = 0;
        SaveFirstChapterMusicLibrary();
    }

    private bool GenerateRelease()
    {
        var alchemyMix = SelectedReleaseMusicFile();
        // Guard every caller before score, RNG, rewards, archive or story state.
        if (ReleaseMasterAlreadyPublished(alchemyMix))
        {
            status = ReleaseAlreadyPublishedMessage();
            return false;
        }
        // Authoritative guard, before any score, rewards, save or story mutation.
        // All callers (including legacy/tutorial submission) must honor failure.
        var taskReadiness = TaskReleaseReadinessFor(alchemyMix);
        if (taskReadiness != TaskReleaseReadiness.Ready)
        {
            status = TaskReleaseRequirementMessage(taskReadiness);
            return false;
        }
        if (!MeetsProducerFeatBeatRequirement(alchemyMix))
        {
            status = ProducerFeatMissingBeatMessage();
            return false;
        }
        if (producerCollabActive && IsTaskReleaseRoute() && alchemyMix?.clip == null)
        {
            status = SettingsText("无法提交：成品音频无法读取，请重新混音保存。",
                "CANNOT SUBMIT: MASTER AUDIO UNREADABLE. RENDER AND SAVE THE MIX AGAIN.");
            return false;
        }
        FinalizeVocalPerformanceScores();
        EnsureBeatProductionScore(alchemyMix);
        EnsureMusicFileAlbumCover(alchemyMix, true);
        // Uploading is non-destructive. Persist the selected master again at
        // the release boundary; ResetRun only clears transient workstation
        // selections, so the same song remains available for a later remix.
        if (alchemyMix != null)
            SaveFirstChapterMusicLibrary();
        var mixedTranscript = ResolveMusicFileLyrics(alchemyMix, true);
        var mixedDraft = ResolveMusicFileLyrics(alchemyMix, false);
        PrepareMixCultureRelease(alchemyMix);
        var releaseTranscript = !string.IsNullOrWhiteSpace(mixedTranscript)
            ? mixedTranscript : ReleaseTranscript;
        var releaseDraft = !string.IsNullOrWhiteSpace(mixedDraft)
            ? mixedDraft : ReleaseLyricDraft;
        var evaluatedLyrics = TaskLyricRelevancePolicy.ScoringText(
            releaseTranscript, releaseDraft,
            ReleaseVocalContentMode == 1 && !freeSessionMode);
        var takeKind = AnalyzeVocalTake(out _, out _);

        // --- Voice quality multiplier ---
        // Real recording with clean delivery earns full credit.
        // Mumbling, silent takes, or simulated takes are penalised.
        // Authored vocals already carry completeness and technical penalties
        // in their offline production score. Do not apply microphone-take
        // penalties a second time merely because they have no live counters.
        var qualityMultiplier = ReleaseUsesAuthoredVocalScore
            ? 1.00f
            : takeKind switch
            {
                VocalTakeKind.Performed  => 1.00f,
                VocalTakeKind.Unscripted => 0.85f,
                VocalTakeKind.Fragmented => 0.70f,
                VocalTakeKind.Quiet      => 0.65f,
                VocalTakeKind.Simulated  => 0.55f,
                VocalTakeKind.Silent     => 0.45f,
                VocalTakeKind.Unknown    => 0.85f,
                _                        => 0.35f  // Missing
            };

        // --- Vocal contribution ---
        // Delivery metrics update live. The final phonetic rhyme analysis is
        // applied only after the full local transcript is ready. Task meaning
        // is evaluated from the completed lyric draft saved with the take.
        var recordingContribution = Mathf.Max(0, ReleaseRecordingScore()) * .45f;

        // Longer lyrics still help, but the ceiling is lower and it takes
        // more text to reach it so mumbling isn't over-rewarded.
        var lyricCraft = ReleaseLyricScore * .13f;
        var beatContribution = ReleaseBeatScore() * .30f;
        // Song result = recording identity + composition identity. The final
        // number is a release outcome, never a replacement for the DNA panel.
        var raw = 9f + recordingContribution + beatContribution + lyricCraft;
        // Incomplete old records still have a distribution outcome from the
        // known beat/writing/mix terms. It is not a displayed overall grade.
        rating = Mathf.Clamp(Mathf.RoundToInt(raw *
            (ReleaseOverallGradeAvailable ? qualityMultiplier : 1f)), 20, 100);
        if (alchemyMix != null && alchemyMix.type == MusicFileType.FullMix)
            rating = Mathf.Clamp(Mathf.RoundToInt(
                rating * .42f + alchemyMix.mixQuality * .58f), 20, 100);

        // Contract fit comes from the rendered song's character, not a
        // checkbox saying that a prescribed source happened to be selected.
        var dnaTask = IsTaskReleaseRoute()
            ? ChapterOneDNATasks.ForIndex(briefIndex) : null;
        if (alchemyMix != null && dnaTask != null)
        {
            MusicDNASystem.EnsureAssetDNA(alchemyMix);
            if (briefIndex == 1)
            {
                var usedPersonalSample =
                    melodyInstrument >= CustomMelodyInstrumentStart &&
                    HasActiveMelodyStep();
                alchemyMix.musicDNA.Set("personal_sample",
                    usedPersonalSample ? 100f : 0f);
                if (usedPersonalSample)
                {
                    alchemyMix.musicDNA.Set("authenticity", Mathf.Max(80f,
                        alchemyMix.musicDNA.Get("authenticity")));
                    alchemyMix.musicDNA.Set("rawness", Mathf.Max(70f,
                        alchemyMix.musicDNA.Get("rawness")));
                }
            }
            alchemyMix.evaluationResult = SongDNAEvaluationPolicy.Evaluate(
                alchemyMix.musicDNA, alchemyMix.bpm, dnaTask);
            alchemyMix.evaluationDNA =
                alchemyMix.evaluationResult.differences.Clone();
            rating = Mathf.Clamp(Mathf.RoundToInt(rating * .40f +
                alchemyMix.evaluationResult.taskScore * .60f), 20, 100);
        }

        // Task releases must answer the contract. Apply this after the mix
        // blend so a polished master cannot wash away completely unrelated
        // lyrics. Free releases, special battles/collabs, and the Beat-only
        // task keep their existing scoring behavior.
        releaseTaskRelevanceScore = -1;
        if (ScoresStandardTaskTheme())
        {
            // Relevance is the completed lyric-writing result.  Do not let a
            // guided/quiet transcript manufacture a new score at release.
            releaseTaskRelevanceScore = ReleaseCompletedLyricRelevanceScore(
                alchemyMix, releaseDraft);
            if (releaseTaskRelevanceScore >= 0)
                rating = Mathf.Clamp(TaskLyricRelevancePolicy.ApplyToTaskRating(
                    rating, releaseTaskRelevanceScore), 20, 100);
        }

        // A low measured vocal performance must remain visible in the final
        // grade.  Beat, mix and writing can lift a song, but they cannot turn
        // an objectively D-level delivery into an A release.
        rating = ApplyVocalPerformanceCeiling(rating, ReleaseRecordingScore());

        // Chaos is a production-quality signal, not a sentiment signal. Keep
        // the audience free to call a bad master fascinating, funny, or
        // strangely addictive while the release grade still reflects that
        // the mix itself is not under control.
        rating = ReleaseChaosRatingPolicy.Apply(rating,
            currentReleaseMixChaos);

        // A new artist starts with a small discovery floor. Existing fans
        // widen that floor over time, while a high-chaos master can still
        // produce a rare, visible breakout once there is enough audience for
        // the internet to carry it.
        releaseChaosSpike = false;
        releaseChaosBonusPlays = 0;
        plays = ReleaseEconomyPolicy.BaseReleasePlays(rating, briefIndex, fans);
        plays = ApplyReleaseGearPlayBonus(plays);
        var chaosSpikeChance = ReleaseEconomyPolicy.ChaosSpikeChance(
            fans, currentReleaseMixChaos);
        if (chaosSpikeChance > 0f && UnityEngine.Random.value < chaosSpikeChance)
        {
            releaseChaosSpike = true;
            releaseChaosBonusPlays = Mathf.RoundToInt(plays *
                ReleaseEconomyPolicy.ChaosSpikeMultiplier(
                    fans, currentReleaseMixChaos));
            plays += releaseChaosBonusPlays;
        }
        EvaluateMemeSpread(evaluatedLyrics);
        RememberReleaseLyricMotif(evaluatedLyrics);
        if (releaseMemeViral)
        {
            releaseMemeBonusPlays = Mathf.RoundToInt(
                plays * UnityEngine.Random.Range(1.8f, 5.4f));
            plays += releaseMemeBonusPlays;
        }
        PrepareChaosReactionRelease(alchemyMix);
        var isFirstStillAliveSettlement = releaseRouteSelection == 0 &&
                                          !freeSessionMode && briefIndex == 0 &&
                                          !sampleSoundMachineUnlocked;
        if (isFirstStillAliveSettlement)
        {
            firstReleaseVerdictTier =
                ChapterOnePresentationPolicy.FirstReleaseVerdict(
                    alchemyMix?.evaluationResult?.taskScore ?? 0,
                    alchemyMix?.mixQuality ?? 0f,
                    ReleaseBeatScore());
            firstReleaseTaskReward =
                ChapterOnePresentationPolicy.FirstReleaseReward(
                    firstReleaseVerdictTier);
            PrepareFirstReleasePhoneReview();
        }
        releaseIncome = ReleaseEconomyPolicy.Income(plays);
        releaseIncome = ApplyReleaseGearIncomeBonus(releaseIncome);
        // Release revenue and the opening contract reward are separate money
        // events. The result screen shows only performance-derived revenue;
        // the authored contract reward is paid after the boss phone exchange.
        releaseFanGain = ReleaseEconomyPolicy.Fans(plays);
        releaseLabelGain = ReleaseEconomyPolicy.Reputation(rating);
        producerCollabReleased = producerCollabActive && IsTaskReleaseRoute();
        // The release itself is the authoritative FEAT completion point. Save
        // this before the result presentation so a quit or hot reload cannot
        // roll the story back to the collaboration offer.
        if (producerCollabReleased)
            producerFeatStoryComplete = true;
        // Submission already proves the assigned Beat is present. Lyrics,
        // recording, SFX and grade are optional for this collaboration.
        producerCollabSucceeded = producerCollabReleased;
        producerCollabUsedSfx = producerCollabReleased &&
                                MusicFileUsesSfx(alchemyMix);
        if (producerCollabReleased)
        {
            releaseFanGain += 12;
            releaseLabelGain += 3;
            releaseIncome += ProducerFeatTaskRewardCash;
            producerCollabActive = false;
            studioTaskAccepted = false;
        }
        cash += releaseIncome;
        fans += releaseFanGain;
        labelHealth = Mathf.Clamp(labelHealth + releaseLabelGain, 0, 100);
        daysLeft = Mathf.Max(0, daysLeft - 1);
        cumulativeReleaseIncome += releaseIncome;
        if (ReleaseOverallGradeAvailable)
            bestReleaseRating = Mathf.Max(bestReleaseRating, rating);
        releaseCount++;
        releaseControversyScore = CalculateReleaseControversyScore();
        UpdateUndergroundChartAfterRelease();
        if (isFirstStillAliveSettlement)
        {
            // Keep the tutorial settlement legible: the displayed $0/$200/$400
            // is the exact cash change. Career objective bonuses begin with
            // later releases and may then recognize this accumulated income.
            releaseCompletedObjectives.Clear();
            releaseObjectiveRewardCash = 0;
            releaseObjectiveRewardFans = 0;
            releaseObjectiveRewardRep = 0;
        }
        else
            EvaluateLabelObjectivesAfterRelease();
        streetReputation = Mathf.Clamp(
            streetReputation + releaseLabelGain + releaseObjectiveRewardRep,
            0, 999);
        internetTraffic = Mathf.Max(0, internetTraffic + plays);
        // Reuse the focused lyric reaction chosen when the verse was finished.
        // The release screen must not discard a noticed "55" and replace it
        // with a generic multi-category report. Songs without builder evidence
        // retain the original professional release review path.
        // A reaction to words in the lyric editor is not evidence that those
        // words made it into the released take.  Reuse it only when the final
        // recording contains a usable vocal performance; otherwise the boss
        // must react to the missing/silent/fragmented take instead.
        var hasUsableVocalPerformance =
            takeKind == VocalTakeKind.Performed ||
            takeKind == VocalTakeKind.Unscripted;
        var hasFocusedLyricReaction = ReleaseEvidenceMaster == null && hasUsableVocalPerformance &&
                                      !string.IsNullOrWhiteSpace(bossLyricResponse) &&
                                      bossLyricReaction != null;
        var focusedLyricReactionIsDirect = hasFocusedLyricReaction &&
            !ReleaseReviewVoicePolicy.TryFindAiProducerMetaphor(
                bossLyricResponse, out _);
        releaseBossReview = focusedLyricReactionIsDirect
            ? bossLyricResponse : PickBossReview();
        if (alchemyMix?.evaluationResult != null)
        {
            releaseBossReview = SongDNAEvaluationPolicy.Feedback(
                alchemyMix.evaluationResult, UsesEnglishContent());
            releaseBossReviewUsesAi = false;
        }
        if (focusedLyricReactionIsDirect)
            releaseBossReview = PrefixChaosBossReview(releaseBossReview);
        if (releaseTaskRelevanceScore >= 0 &&
            releaseTaskRelevanceScore < 60)
        {
            releaseBossReview = TaskLyricRelevancePolicy.BuildProducerFeedback(
                briefIndex, evaluatedLyrics, UsesEnglishContent(),
                releaseTaskRelevanceScore);
            if (string.IsNullOrWhiteSpace(releaseBossReview))
                releaseBossReview = SettingsText(
                    "这次成品没有留下可读的唱词证据，我不能假装听懂了任务主题。",
                    "This master has no readable lyric evidence, so I cannot pretend I heard the brief being answered.");
            releaseBossReview = PrefixChaosBossReview(releaseBossReview);
            if (alchemyMix?.evaluationResult != null)
                releaseBossReview = SongDNAEvaluationPolicy.Feedback(
                    alchemyMix.evaluationResult, UsesEnglishContent()) + "\n" +
                    releaseBossReview;
            releaseBossReviewUsesAi = false;
        }
        // The authored grade joke is part of the boss's identity, not an AI
        // fallback. Keep it on focused lyric, Song DNA and relevance reviews
        // too; a successful local-AI rewrite applies the same suffix later.
        if (hasUsableVocalPerformance)
            releaseBossReview = AppendBossComedyTag(releaseBossReview);
        releaseBossReviewUsesAi = alchemyMix?.evaluationResult == null &&
                                  hasUsableVocalPerformance &&
                                  !focusedLyricReactionIsDirect &&
                                  (releaseTaskRelevanceScore < 0 ||
                                   releaseTaskRelevanceScore >= 60) &&
                                  localAiEnabled && UnityEngine.Random.value < .5f;
        // The first-contract verdict now arrives through the boss's phone
        // thread. Do not arm the retired full-screen ending presentation.
        firstReleaseKitEventPending = false;
        if (producerCollabReleased) StoreProducerFeatArchiveSnapshot();
        StoreTaskArchiveSnapshot();
        if (alchemyMix != null)
        {
            alchemyMix.hasBeenReleased = true;
            modularRoomController?.RecordReleasedSong(alchemyMix.id);
            studioReleaseShelfOffset = 0;
            SaveFirstChapterMusicLibrary();
        }
        // The archive flag is the career checkpoint. Write it before the
        // presentation begins so closing during the result sequence cannot
        // roll an officially released song back to an unfinished contract.
        SaveCareerProgress();
        BeginReleaseSequence();
        return true;
    }

    private int ApplyReleaseGearPlayBonus(int basePlays)
    {
        return gearEquipped.Length > 0 && gearEquipped[0]
            ? Mathf.RoundToInt(basePlays * 1.08f) : basePlays;
    }

    private int ApplyReleaseGearIncomeBonus(int baseIncome)
    {
        return gearEquipped.Length > 1 && gearEquipped[1]
            ? Mathf.RoundToInt(baseIncome * 1.12f) : baseIncome;
    }

    private bool ScoresStandardTaskTheme()
    {
        return releaseRouteSelection == 0 &&
               !freeSessionMode &&
               !specialDissActive &&
               !producerCollabActive &&
               !producerCollabReleased &&
               briefIndex != 4;
    }

    private static int ApplyVocalPerformanceCeiling(int score,
        int vocalScore)
    {
        if (vocalScore < 0) return score;
        if (vocalScore < 35) return Mathf.Min(score, 57);
        if (vocalScore < 58) return Mathf.Min(score, 74);
        if (vocalScore < 75) return Mathf.Min(score, 87);
        return score;
    }

    private int CalculateReleaseControversyScore()
    {
        var score = Mathf.RoundToInt(releaseMemePotential * 58f);
        if (releaseMemeViral) score += 24;
        if (rating < 45) score += 16;
        if (specialDissActive) score += 24;
        if (producerCollabReleased && !producerCollabSucceeded) score += 9;
        return Mathf.Clamp(score, 0, 100);
    }

    private void UpdateUndergroundChartAfterRelease()
    {
        releaseChartRankBefore = undergroundChartRank;
        recentReleaseRatings.Add(rating);
        recentReleasePlays.Add(plays);
        recentReleaseControversy.Add(releaseControversyScore);
        while (recentReleaseRatings.Count > 3) recentReleaseRatings.RemoveAt(0);
        while (recentReleasePlays.Count > 3) recentReleasePlays.RemoveAt(0);
        while (recentReleaseControversy.Count > 3)
            recentReleaseControversy.RemoveAt(0);

        var averageRating = AverageIntList(recentReleaseRatings);
        var averagePlays = AverageIntList(recentReleasePlays);
        var averageControversy = AverageIntList(recentReleaseControversy);
        var playHeat = Mathf.Clamp01(Mathf.Log10(Mathf.Max(10f, averagePlays)) / 5f) * 100f;
        var fanHeat = Mathf.Clamp01(Mathf.Log10(Mathf.Max(1f, fans + 1f)) / 3.7f) * 100f;
        undergroundChartScore = Mathf.Clamp(Mathf.RoundToInt(
            averageRating * .48f + playHeat * .22f + fanHeat * .15f +
            averageControversy * .15f), 0, 100);

        var eligible = releaseCount >= 2 || releaseMemeViral ||
                       rating >= 85 && plays >= 7000;
        if (!eligible || undergroundChartScore < 40)
        {
            undergroundChartRank = 0;
        }
        else
        {
            undergroundChartRank = Mathf.Clamp(50 - Mathf.RoundToInt(
                Mathf.InverseLerp(40f, 100f, undergroundChartScore) * 49f),
                1, 50);
        }
        releaseChartRankAfter = undergroundChartRank;
    }

    private static float AverageIntList(List<int> values)
    {
        if (values == null || values.Count == 0) return 0f;
        var total = 0f;
        foreach (var value in values) total += value;
        return total / values.Count;
    }

    private void EvaluateLabelObjectivesAfterRelease()
    {
        releaseCompletedObjectives.Clear();
        releaseObjectiveRewardCash = 0;
        releaseObjectiveRewardFans = 0;
        releaseObjectiveRewardRep = 0;

        var incomeTier = labelObjectiveTiers[0];
        if (incomeTier < IncomeObjectiveTargets.Length &&
            cumulativeReleaseIncome >= IncomeObjectiveTargets[incomeTier])
        {
            releaseCompletedObjectives.Add(SettingsText(
                $"资金目标完成：累计发行收入 ¥{IncomeObjectiveTargets[incomeTier]:N0}",
                $"CASHFLOW GOAL: ¥{IncomeObjectiveTargets[incomeTier]:N0} RELEASE INCOME"));
            releaseObjectiveRewardCash += IncomeObjectiveCashRewards[incomeTier];
            labelObjectiveTiers[0]++;
        }

        var chartTier = labelObjectiveTiers[1];
        if (chartTier < ChartObjectiveTargets.Length && undergroundChartRank > 0 &&
            undergroundChartRank <= ChartObjectiveTargets[chartTier])
        {
            releaseCompletedObjectives.Add(ChartObjectiveTargets[chartTier] == 50
                ? SettingsText("榜单目标完成：首次进入地下 TOP 50",
                    "CHART GOAL: FIRST UNDERGROUND TOP 50 ENTRY")
                : SettingsText($"榜单目标完成：升至 #{ChartObjectiveTargets[chartTier]}",
                    $"CHART GOAL: REACHED #{ChartObjectiveTargets[chartTier]}"));
            releaseObjectiveRewardFans += ChartObjectiveFanRewards[chartTier];
            releaseObjectiveRewardRep += ChartObjectiveRepRewards[chartTier];
            labelObjectiveTiers[1]++;
        }

        var qualityTier = labelObjectiveTiers[2];
        if (ReleaseOverallGradeAvailable && qualityTier < QualityObjectiveTargets.Length &&
            rating >= QualityObjectiveTargets[qualityTier])
        {
            releaseCompletedObjectives.Add(SettingsText(
                $"作品目标完成：综合评分达到 {QualityObjectiveTargets[qualityTier]}",
                $"QUALITY GOAL: RELEASE SCORE {QualityObjectiveTargets[qualityTier]}+"));
            releaseObjectiveRewardCash += QualityObjectiveCashRewards[qualityTier];
            releaseObjectiveRewardRep += QualityObjectiveRepRewards[qualityTier];
            labelObjectiveTiers[2]++;
        }

        cash += releaseObjectiveRewardCash;
        fans += releaseObjectiveRewardFans;
        labelHealth = Mathf.Clamp(labelHealth + releaseObjectiveRewardRep, 0, 100);
    }

    private void StoreTaskArchiveSnapshot()
    {
        if (freeSessionMode || producerCollabActive ||
            producerCollabReleased || briefIndex < 0 ||
            briefIndex >= completedTasks.Length || briefIndex >= briefs.Length)
            return;
        var firstCompletion = !completedTasks[briefIndex];
        completedTasks[briefIndex] = true;
        studioTaskAccepted = false;
        completedTaskScores[briefIndex] = rating;
        // `plays` is the exact amount added to internetTraffic by this release.
        // Keep it per song so later UI never has to recalculate historical
        // traffic from the player's current fans or total reach.
        completedTaskInternetTraffic[briefIndex] = Mathf.Max(0, plays);
        completedTaskVocalScores[briefIndex] = ReleaseRecordingScore();
        completedTaskBeatScores[briefIndex] = ReleaseBeatScore();
        completedTaskBeatBpms[briefIndex] = beatBpms[Mathf.Clamp(beatIndex,
            0, beatBpms.Length - 1)];
        completedTaskBeatStyles[briefIndex] = beatIndex;
        completedTaskBeatPatterns[briefIndex] = EncodeCurrentBeatPattern();
        completedTaskGrades[briefIndex] = ReleaseGrade();
        completedTaskBossComments[briefIndex] = releaseBossReview;
        completedTaskAudienceComments[briefIndex] = "";
        completedTaskAttempts[briefIndex]++;
        StoreTaskArchiveAudio(briefIndex);
        if (briefIndex == 1 && firstCompletion)
        {
            // DJ Mike's verdict is authored around the submitted master. The
            // experimental route is selected from production structure and
            // chaos before ordinary score bands are considered.
            PrepareDjMikeBeatReview(SelectedReleaseMusicFile());
            // Street Story wakes up someone from the protagonist's past. The
            // anonymous exchange plays before the boss sends the DREAM brief.
            anonymousContactUnlocked = true;
            anonymousContactUnread = true;
            ResetAnonymousDialogue();
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
        }
        if (briefIndex == 2 && firstCompletion)
        {
            // The boss judges DREAM from the submitted master's actual Trap
            // DNA. Contract payment is handled by the phone review, separate
            // from this release's audience-derived income.
            PrepareDreamReview(SelectedReleaseMusicFile());
            // DREAM opens the underground arena. The HEARTBREAK listener is
            // held until the player actually finishes that Diss battle.
            dissContactNew = true;
            listenerContactNew = false;
            careerEventSeen[1] = true;
            phoneNotificationWasPending = false;
            surveyFeedbackPromptPending = true;
        }
        if (briefIndex == 3 && firstCompletion)
        {
            PrepareHeartbreakReview(SelectedReleaseMusicFile());
            QueueRecordStoreOwnerIntroduction();
            // UNKNOWN reacts to HEARTBREAK before the radio invitation. The
            // player must finish this second anonymous exchange before the
            // linear story can expose Freestyle.
            anonymousContactUnlocked = true;
            anonymousHeartbreakJokeUnlocked = true;
            anonymousContactUnread = true;
            ResetAnonymousHeartbreakDialogue();
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
        }
    }

    private string EncodeCurrentBeatPattern()
    {
        var encoded = new char[pattern.GetLength(0) * pattern.GetLength(1)];
        var index = 0;
        for (var track = 0; track < pattern.GetLength(0); track++)
        for (var step = 0; step < pattern.GetLength(1); step++)
            encoded[index++] = pattern[track, step] ? '1' : '0';
        return new string(encoded);
    }

    private void StoreProducerFeatArchiveSnapshot()
    {
        producerFeatArchiveScore = Mathf.Clamp(rating, 0, 100);
        producerFeatArchiveInternetTraffic = Mathf.Max(0, plays);
        var master = SelectedReleaseMusicFile();
        producerFeatArchiveVocalOffset = master?.clip != null ? 0f : vocalTimingOffset;
        var beat = master?.clip != null ? master.clip :
            beatSource != null && beatSource.clip != null
            ? beatSource.clip : producerFeatBeatClip;
        var vocal = master?.clip != null ? null : ActiveVocalClip();
        var beatCopy = CloneArchiveAudioClip(beat,
            "Producer FEAT Archive Beat");
        var vocalCopy = CloneArchiveAudioClip(vocal,
            "Producer FEAT Archive Vocal");
        if (producerFeatArchiveBeatClip != null)
            Destroy(producerFeatArchiveBeatClip);
        if (producerFeatArchiveVocalClip != null)
            Destroy(producerFeatArchiveVocalClip);
        producerFeatArchiveBeatClip = beatCopy;
        producerFeatArchiveVocalClip = vocalCopy;
        try
        {
            Directory.CreateDirectory(CareerArchiveAudioDirectory());
            PersistTaskArchiveStem(CareerArchiveAudioPath(
                ProducerFeatArchiveAudioId, "beat"), beatCopy);
            PersistTaskArchiveStem(CareerArchiveAudioPath(
                ProducerFeatArchiveAudioId, "vocal"), vocalCopy);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Producer FEAT archive audio could not be " +
                             "saved: " + exception.Message);
        }
    }

    private void StoreTaskArchiveAudio(int task)
    {
        if (task < 0 || task >= completedTaskBeatClips.Length) return;
        var beat = beatSource != null && beatSource.clip != null
            ? beatSource.clip
            : beatClips != null && beatIndex >= 0 && beatIndex < beatClips.Length
                ? beatClips[beatIndex] : null;
        var vocal = ActiveVocalClip();
        var beatCopy = CloneArchiveAudioClip(beat, "Archive Beat " + task);
        var vocalCopy = CloneArchiveAudioClip(vocal, "Archive Vocal " + task);
        if (completedTaskBeatClips[task] != null)
            Destroy(completedTaskBeatClips[task]);
        if (completedTaskVocalClips[task] != null)
            Destroy(completedTaskVocalClips[task]);
        completedTaskBeatClips[task] = beatCopy;
        completedTaskVocalClips[task] = vocalCopy;
        completedTaskVocalOffsets[task] = vocalTimingOffset;
        PersistTaskArchiveAudio(task, beatCopy, vocalCopy);
    }

    private static AudioClip CloneArchiveAudioClip(AudioClip source,
        string clipName)
    {
        if (source == null || source.samples <= 0 || source.channels <= 0)
            return null;
        var samples = new float[source.samples * source.channels];
        if (!source.GetData(samples, 0)) return null;
        var copy = AudioClip.Create(clipName, source.samples, source.channels,
            source.frequency, false);
        copy.SetData(samples, 0);
        return copy;
    }

    // ──────────────────────────────────────────────
    //  Meme spread evaluation  (lines 14743 – 14893)
    // ──────────────────────────────────────────────

    private void EvaluateMemeSpread(string evaluatedLyrics)
    {
        releaseMemeViral = false;
        releaseMemeBonusPlays = 0;
        releaseMemePotential = 0f;

        // Meme virality is tied to words that were actually recognized from a
        // take. A strange draft in the notebook cannot go viral by itself.
        if (string.IsNullOrWhiteSpace(ReleaseTranscript) ||
            evaluatedLyrics == null || evaluatedLyrics.Length < 18)
            return;
        var takeKind = AnalyzeVocalTake(out _, out _);
        if (takeKind == VocalTakeKind.Missing ||
            takeKind == VocalTakeKind.Silent ||
            takeKind == VocalTakeKind.Fragmented ||
            takeKind == VocalTakeKind.Simulated)
            return;

        releaseMemePotential = CalculateMemePotential(evaluatedLyrics);
        if (releaseMemePotential < .38f) return;
        var chance = Mathf.Lerp(.16f, .58f,
            Mathf.InverseLerp(.38f, .82f, releaseMemePotential));
        releaseMemeViral = UnityEngine.Random.value < chance;
    }

    private float CalculateMemePotential(string source)
    {
        var lines = source.ToLowerInvariant().Split(
            new[] { '\r', '\n', '。', '！', '？', '!', '?' },
            StringSplitOptions.RemoveEmptyEntries);
        var normalizedLines = new HashSet<string>();
        var shortLines = 0;
        foreach (var rawLine in lines)
        {
            var normalized = NormalizeLyricFragment(rawLine);
            if (normalized.Length == 0) continue;
            normalizedLines.Add(normalized);
            if (normalized.Length <= 5) shortLines++;
        }
        var duplicateLineRatio = lines.Length > 1
            ? 1f - normalizedLines.Count / (float)lines.Length
            : 0f;
        var fragmentRatio = lines.Length > 0
            ? shortLines / (float)lines.Length
            : 0f;

        var tokens = ExtractMemeTokens(source.ToLowerInvariant());
        if (tokens.Count < 4) return 0f;
        var counts = new Dictionary<string, int>();
        var fillerCount = 0;
        var strangeCount = 0;
        var fillers = new HashSet<string>
        {
            "yeah", "ayy", "ay", "uh", "huh", "skrrt", "what", "okay",
            "blah", "la", "na", "da", "yo", "啊", "哈", "啦", "呃", "哦", "哟", "嘿"
        };
        foreach (var token in tokens)
        {
            if (!counts.ContainsKey(token)) counts[token] = 0;
            counts[token]++;
            if (fillers.Contains(token)) fillerCount++;
            if (IsStrangeEnglishToken(token)) strangeCount++;
        }
        var highestRepeat = 0;
        foreach (var count in counts.Values)
            highestRepeat = Mathf.Max(highestRepeat, count);
        var repeatRatio = highestRepeat / (float)tokens.Count;
        var fillerRatio = fillerCount / (float)tokens.Count;
        var strangeRatio = strangeCount / (float)tokens.Count;
        var disconnectedBonus =
            !KeywordMatched(source, CurrentKeyword()) ? .08f : 0f;
        if (ReleaseVocalContentMode == 2 && disconnectedBonus > 0f)
            disconnectedBonus += .10f;

        return Mathf.Clamp01(
            repeatRatio * .72f +
            duplicateLineRatio * .42f +
            fragmentRatio * .20f +
            fillerRatio * .52f +
            strangeRatio * .45f +
            disconnectedBonus);
    }

    private static string NormalizeLyricFragment(string value)
    {
        var builder = new StringBuilder();
        foreach (var character in value)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private static List<string> ExtractMemeTokens(string source)
    {
        var tokens = new List<string>();
        var word = new StringBuilder();
        var cjkRun = new StringBuilder();
        Action flushWord = () =>
        {
            if (word.Length > 0)
            {
                tokens.Add(word.ToString());
                word.Length = 0;
            }
        };
        Action flushCjk = () =>
        {
            if (cjkRun.Length == 1)
                tokens.Add(cjkRun.ToString());
            else
                for (var index = 0; index < cjkRun.Length - 1; index++)
                    tokens.Add(cjkRun.ToString(index, 2));
            cjkRun.Length = 0;
        };
        foreach (var character in source)
        {
            var cjk = character >= 0x4e00 && character <= 0x9fff;
            if (cjk)
            {
                flushWord();
                cjkRun.Append(character);
            }
            else if (character <= 127 && char.IsLetterOrDigit(character))
            {
                flushCjk();
                word.Append(char.ToLowerInvariant(character));
            }
            else
            {
                flushWord();
                flushCjk();
            }
        }
        flushWord();
        flushCjk();
        return tokens;
    }

    private static bool IsStrangeEnglishToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 5) return false;
        var hasAsciiLetter = false;
        var hasVowel = false;
        foreach (var character in token)
        {
            if (character < 'a' || character > 'z') continue;
            hasAsciiLetter = true;
            if ("aeiouy".IndexOf(character) >= 0) hasVowel = true;
        }
        return hasAsciiLetter && !hasVowel || token.Length >= 16;
    }

    private string RatingName()
    {
        if (!ReleaseOverallGradeAvailable) return SettingsText("暂无法评级", "NOT RATED");
        if (rating >= 88) return Loc("release.grade.s");
        if (rating >= 75) return Loc("release.grade.a");
        if (rating >= 58) return Loc("release.grade.b");
        if (rating >= 35) return Loc("release.grade.c");
        return Loc("release.grade.d");
    }

    // ──────────────────────────────────────────────
    //  Boss review  (lines 14904 – 15151)
    // ──────────────────────────────────────────────

    private string PickBossReview()
    {
        if (AnalyzeVocalTake(out _, out _) == VocalTakeKind.Unknown)
            return SettingsText("这个旧成品缺少分轨记录，先不对人声下结论。", "This older master has no stem record, so I can't judge its vocals reliably.");
        if (ReleaseEvidenceMaster != null && !ReleaseHasMeasuredVocal &&
            !ReleaseUsesAuthoredVocalScore &&
            AnalyzeVocalTake(out _, out _) == VocalTakeKind.Performed)
            return SettingsText("人声在，词也留着；这版缺少原始演唱评分记录，先听成品。", "The vocal and lyric sheet are here; the old performance scores weren't saved, so let's hear the master.");
        return UsesEnglishContent()
            ? BuildProfessionalBossReviewEnglish()
            : BuildProfessionalBossReview();
    }

    private string BuildProfessionalBossReview()
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var incompleteTakeReview = IncompleteVocalBossReview(takeKind);
        if (!string.IsNullOrWhiteSpace(incompleteTakeReview))
            return incompleteTakeReview;
        var recordingScore = ReleaseRecordingScore();
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        string songReview;
        if (!lyricEvidenceAvailable)
            songReview = beatScore >= 70
                ? "Beat没问题，但人声像隔着一堵墙录的"
                : "人声听不清，鼓和低频也太乱";
        else if (recordingScore >= 75 && beatScore >= 75 && flowRhymeHits > 0)
            songReview = "歌词有回收，Flow也跟得上鼓";
        else if (recordingScore < 50)
            songReview = "歌词有内容，但人声一直赶拍";
        else if (beatScore < 58)
            songReview = "歌词有几个点，但鼓和低频太挤";
        else if (flowRhymeHits == 0)
            songReview = "人声跟得上Beat，但几个句尾没押上";
        else if (recordingScore >= 72)
            songReview = "押韵对，Flow也跟得上鼓，但副歌还差一句能记住的";
        else
            songReview = "歌词不是空的，但Flow没跟上Beat";
        songReview = PrefixChaosBossReview(songReview);
        var performedLyrics = ReleaseLyricCommentText;
        var themeReview = releaseTaskRelevanceScore >= 0
            ? TaskLyricRelevancePolicy.BuildProducerFeedback(
                briefIndex, performedLyrics, false,
                releaseTaskRelevanceScore) : "";
        return AppendBossComedyTag(string.IsNullOrWhiteSpace(themeReview)
            ? songReview
            : $"{themeReview}{songReview}");
    }

    private string ChaosBossEvidence(bool englishMode)
    {
        var chaos = Mathf.Clamp(currentReleaseMixChaos, 0f, 100f);
        if (chaos >= HeavyMixChaosThreshold)
            return englishMode
                ? "extremely chaotic and uncontrolled; layers collide, so judge the production as a serious weakness even if the reaction may be fascinating"
                : "混音极度混乱且失控；多个层次互相冲撞，应把制作质量视为严重问题，即使评论区可能觉得它很有意思";
        if (chaos >= MediumMixChaosThreshold)
            return englishMode
                ? "crowded and unstable; treat the production as a clear weakness while allowing the audience to be divided"
                : "混音拥挤且不稳定；制作质量是明确短板，但可以承认听众会意见分裂";
        if (chaos >= LightMixChaosThreshold)
            return englishMode
                ? "noticeably rough around the edges; mention the production flaw without assuming the audience hates it"
                : "混音有明显毛刺；指出制作问题，但不要假设听众一定讨厌它";
        return englishMode ? "controlled enough that no chaos warning is needed" : "整体可控，不需要额外强调混乱";
    }

    private string PrefixChaosBossReview(string review)
    {
        if (string.IsNullOrWhiteSpace(review)) return review;
        var chaos = Mathf.Clamp(currentReleaseMixChaos, 0f, 100f);
        if (chaos < LightMixChaosThreshold) return review;
        var prefix = chaos >= HeavyMixChaosThreshold
            ? SettingsText("混音已经失控：", "The mix is out of control: ")
            : chaos >= MediumMixChaosThreshold
                ? SettingsText("混音太拥挤：", "The mix is too crowded: ")
                : SettingsText("这版有点毛躁：", "This version is rough around the edges: ");
        return prefix + review;
    }

    private string BuildProfessionalBossReviewEnglish()
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var incompleteTakeReview = IncompleteVocalBossReviewEnglish(takeKind);
        if (!string.IsNullOrWhiteSpace(incompleteTakeReview))
            return incompleteTakeReview;
        var recordingScore = ReleaseRecordingScore();
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable =
            ReleaseLyricEvidenceAvailableForComments(takeKind);
        var songReview = EnglishReleaseReviewPolicy.ContextReview(
            lyricEvidenceAvailable, recordingScore, beatScore, flowRhymeHits);
        songReview = PrefixChaosBossReview(songReview);
        var performedLyrics = ReleaseLyricCommentText;
        var themeReview = releaseTaskRelevanceScore >= 0
            ? TaskLyricRelevancePolicy.BuildProducerFeedback(
                briefIndex, performedLyrics, true,
                releaseTaskRelevanceScore) : "";
        return AppendBossComedyTag(string.IsNullOrWhiteSpace(themeReview)
            ? songReview
            : $"{themeReview} {songReview}");
    }

    private string IncompleteVocalBossReview(VocalTakeKind takeKind)
    {
        switch (takeKind)
        {
            case VocalTakeKind.Missing:
                return "我看见歌词了。\n没听见你。";
            case VocalTakeKind.Silent:
                return "你这是录了，还是麦克风坏了？";
            case VocalTakeKind.Fragmented:
                return "歌词写完了，录音只留下几截人声。我不能靠猜把它拼成一首歌。";
            case VocalTakeKind.Simulated:
                return "歌词是你的，人声不是。测试占位音不能替你完成演唱。";
            case VocalTakeKind.Quiet:
                return "歌词本我看见了，但这次没有真实演唱。我能评作业本，不能把它当成成品。";
            default:
                return "";
        }
    }

    private string IncompleteVocalBossReviewEnglish(VocalTakeKind takeKind)
    {
        return EnglishReleaseReviewPolicy.IncompleteVocalReview(
            ToReleaseVocalEvidence(takeKind));
    }

    private static ReleaseVocalEvidence ToReleaseVocalEvidence(
        VocalTakeKind takeKind)
    {
        switch (takeKind)
        {
            case VocalTakeKind.Missing: return ReleaseVocalEvidence.Missing;
            case VocalTakeKind.Silent: return ReleaseVocalEvidence.Silent;
            case VocalTakeKind.Fragmented:
                return ReleaseVocalEvidence.Fragmented;
            case VocalTakeKind.Simulated:
                return ReleaseVocalEvidence.Simulated;
            case VocalTakeKind.Quiet: return ReleaseVocalEvidence.Quiet;
            default: return ReleaseVocalEvidence.Usable;
        }
    }

    private string BossComedyTag()
    {
        return ReleaseGradeComedyPolicy.Pick(ReleaseGrade(), false,
            releaseGeneration + briefIndex + rating);
    }

    private string BossComedyTagEnglish()
    {
        return ReleaseGradeComedyPolicy.Pick(ReleaseGrade(), true,
            releaseGeneration + briefIndex + rating);
    }

    private string AppendBossComedyTag(string review)
    {
        if (string.IsNullOrWhiteSpace(review) ||
            !ReleaseOverallGradeAvailable)
            return review;
        var tag = UsesEnglishContent()
            ? BossComedyTagEnglish() : BossComedyTag();
        if (review.IndexOf(tag, StringComparison.Ordinal) >= 0)
            return review;
        var trimmed = review.TrimEnd();
        var hasEndingPunctuation = trimmed.EndsWith("。") ||
                                   trimmed.EndsWith("！") ||
                                   trimmed.EndsWith("？") ||
                                   trimmed.EndsWith(".") ||
                                   trimmed.EndsWith("!") ||
                                   trimmed.EndsWith("?");
        return trimmed + (hasEndingPunctuation
            ? " " : UsesEnglishContent() ? ". " : "。") + tag;
    }

    private static bool IsProfessionalBossReview(string review)
    {
        if (string.IsNullOrWhiteSpace(review)) return false;
        if (ReleaseReviewVoicePolicy.TryFindAiProducerMetaphor(
                review, out _)) return false;
        var lower = review.ToLowerInvariant();
        var mentionsLyrics = lower.Contains("lyric") || lower.Contains("bar") ||
                             review.Contains("歌词") || review.Contains("押韵") ||
                             review.Contains("唱词") || review.Contains("词");
        var mentionsFlow = lower.Contains("flow") || lower.Contains("pocket") ||
                           review.Contains("踩拍") || review.Contains("节奏");
        var mentionsBeat = lower.Contains("beat") || lower.Contains("kick") ||
                           lower.Contains("808") || review.Contains("鼓") ||
                           review.Contains("低频");
        var usesReportLabel = lower.Contains("boss note") ||
                              lower.Contains("summary") ||
                              lower.Contains("extra note") ||
                              lower.Contains("advice") ||
                              review.Contains("老板补充") ||
                              review.Contains("总结") ||
                              review.Contains("额外评价") ||
                              review.Contains("建议");
        var firstSentenceBreak = review.IndexOfAny(
            new[] { '.', '!', '?', '。', '！', '？' });
        var hasNaturalComedyFollowup = firstSentenceBreak >= 0 &&
                                       firstSentenceBreak < review.Length - 4;
        var mentionedAreas = (mentionsLyrics ? 1 : 0) +
                             (mentionsFlow ? 1 : 0) +
                             (mentionsBeat ? 1 : 0);
        var readsLikeScorecard = review.Contains("歌词：") ||
                                 lower.Contains("lyrics:") ||
                                 lower.Contains("/100") ||
                                 review.Contains("分，") ||
                                 review.Contains("分；") ||
                                 CountCharacter(review, ';') +
                                 CountCharacter(review, '；') >= 2;
        return mentionedAreas >= 2 && hasNaturalComedyFollowup &&
               !usesReportLabel && !readsLikeScorecard;
    }

    private static int CountCharacter(string value, char target)
    {
        var count = 0;
        foreach (var character in value)
            if (character == target)
                count++;
        return count;
    }

    private string[] BossReviewPoolForGrade()
    {
        if (!ReleaseOverallGradeAvailable)
            return new[] { SettingsText("评分记录不全，先不评演唱等级。", "Performance scores are missing; leave the overall grade open.") };
        return ReleaseGradeComedyPolicy.Pool(ReleaseGrade(),
            UsesEnglishContent());
    }

    // ──────────────────────────────────────────────
    //  Brief / task context helpers  (lines 15153 – 15236)
    // ──────────────────────────────────────────────

    private string SuggestedLyrics()
    {
        if (specialDissActive)
            return SuggestedDissLyrics();
        return UsesEnglishContent()
            ? suggestedVersesEnglish[briefIndex]
            : suggestedVerses[briefIndex];
    }

    private string CurrentKeyword()
    {
        if (specialDissActive)
            return DissKeyword;
        if (producerCollabActive || producerCollabReleased)
        {
            var seed = ThemeContinuationSeedWord();
            return string.IsNullOrWhiteSpace(seed)
                ? SettingsText("主题词", "theme word") : seed;
        }
        return UsesEnglishContent()
            ? keywordsEnglish[briefIndex]
            : keywords[briefIndex];
    }

    private string CurrentBriefTitle()
    {
        if (producerCollabActive || producerCollabReleased)
            return "FEAT // BASEMENT CHROME";
        return specialDissActive
            ? $"DISS PROGRAM：VS. {DissOpponent}"
            : BriefTitleAt(briefIndex);
    }

    private string CurrentBriefMood()
    {
        if (producerCollabActive || producerCollabReleased)
            return SettingsText("自由制作 · 只校验指定 Beat",
                "OPEN DIRECTION · ASSIGNED BEAT ONLY");
        if (specialDissActive)
            return SettingsText("节目效果 / 有律师在场",
                "SHOW BUSINESS / LAWYER PRESENT");
        return UsesEnglishContent()
            ? briefMoodsEnglish[briefIndex]
            : briefMoods[briefIndex];
    }

    private string CurrentBriefDescription()
    {
        if (producerCollabActive || producerCollabReleased)
            return SettingsText(
                "使用指定的 Basement Chrome Beat 制作并提交成品；歌词、录音、音效和等级均不作要求。",
                "CREATE AND SUBMIT A MASTER USING THE ASSIGNED BASEMENT CHROME BEAT; LYRICS, RECORDING, SFX, AND GRADE ARE OPTIONAL.");
        if (specialDissActive)
            return SettingsText(
                $"使用节目组 Beat，根据档案回击 {DissOpponent}。",
                $"USE THE PROGRAM BEAT AND THE DOSSIER TO ANSWER {DissOpponent}.");
        return BriefDescriptionAt(briefIndex);
    }

    private string BriefTitleAt(int index)
    {
        index = Mathf.Clamp(index, 0, briefTitles.Length - 1);
        return UsesEnglishContent()
            ? briefTitlesEnglish[index]
            : briefTitles[index];
    }

    private string BriefDescriptionAt(int index)
    {
        index = Mathf.Clamp(index, 0, briefs.Length - 1);
        return UsesEnglishContent()
            ? briefsEnglish[index]
            : briefs[index];
    }

    // ──────────────────────────────────────────────
    //  Reset  (lines 15343 – 15430)
    // ──────────────────────────────────────────────

    private void ResetRun()
    {
        var completedTutorial = tutorialRunActive;
        var nextChapterOneStep = ChapterOneStoryPolicy.NextStep(
            CurrentChapterOneStoryProgress());
        var chapterOneHasNoFurtherBrief =
            nextChapterOneStep == ChapterOneStoryStep.FeyaReturn ||
            nextChapterOneStep == ChapterOneStoryStep.Complete;
        lyricsGeneration++;
        lyricsAiGenerating = false;
        if (completedTutorial)
        {
            firstSongTutorialComplete = true;
            DemoPreferences.MarkTutorialComplete();
        }
        tutorialRunActive = false;
        chapterOneFlowDirectEntry = false;
        tutorialBeatEdited = false;
        tutorialMelodyTabOpened = false;
        tutorialMelodyAdded = false;
        tutorialBeatPreviewed = false;
        tutorialLyricsGenerated = false;
        tutorialTakePreviewed = false;
        tutorialReleaseCommentsAcknowledged = false;
        beatWorkspaceNeedsFreshStart = true;
        isRecording = false;
        isArmingRecording = false;
        StopMicrophoneInput();
        CancelLiveTranscription(true);
        releaseGeneration++;
        aiGenerating = false;
        liveComments.Clear();
        liveCommentAuthors.Clear();
        liveCommentPersonas.Clear();
        liveCommentReplies.Clear();
        liveCommentTraces.Clear();
        occupiedDiscussionFamilies.Clear();
        releaseCommentFirstVisible = 0;
        releaseAiCommentSlots = 0;
        activeReleaseDiscussionProfile = null;
        activeReleaseAudiencePerception = null;
        activeReleaseDiscussionPlan.Clear();
        releaseDiscussionReactionCursor = 0;
        activeReleaseDiscussionPlanInstanceId = "";
        activeReleaseCommentLifecycleSource = "";
        activeReleaseDiscussionPlanBuildCount = 0;
        activeReleaseAudiencePerceptionBuildCount = 0;
        lastReleaseCommentBeginFrame = -1;
        lastReleaseCommentBeginReleaseCount = -1;
        initializedReleaseCommentReleaseCount = -1;
        lastReleaseCommentBeginSource = "";
        pendingAiDiscussionComments.Clear();
        releaseMemeViral = false;
        releaseMemeBonusPlays = 0;
        releaseChaosSpike = false;
        releaseChaosBonusPlays = 0;
        releaseMemePotential = 0f;
        releaseBossReview = "";
        releaseBossReviewUsesAi = false;
        releaseTaskRelevanceScore = -1;
        producerCollabReleased = false;
        producerCollabSucceeded = false;
        releaseSequenceStartedAt = -100f;
        releaseSequenceCueMask = 0;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = 0f;
        releaseNextCountTickAt = 0f;
        releaseCommentPopUntil = 0f;
        releaseScoreAcknowledged = false;
        releaseResultAcknowledged = false;
        releaseUploadPending = false;
        aiCommentStatus = localAiEnabled ? "厂牌舆情组待机" : "厂牌舆情组已下班";
        stage = Stage.Brief;
        freeSessionMode = false;
        taskUnread = true;
        contactsUnread = true;
        phoneOpen = false;
        phoneMessagePopupActive = false;
        phoneMessagePopupContact = -1;
        settingsOpen = false;
        storeOpen = false;
        // Contact conversations and side assignments do not consume a normal
        // brief slot. In particular, STREET STORY must remain selected through
        // UNKNOWN and FEAT; DREAM appears only after the FEAT checkpoint.
        briefIndex = Mathf.Clamp(
            ChapterOneStoryPolicy.BriefIndexForStep(nextChapterOneStep),
            0, briefs.Length - 1);
        lyrics = SuggestedLyrics();
        vocalClip = null;
        ResetMixAlchemySongSession();
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = 0;
        transcriptionUsesLyricGuide = true;
        isTranscribing = false;
        transcribedLyrics = "";
        liveTranscript = "";
        liveConfirmedTranscript = "";
        liveTentativeTranscript = "";
        livePreviousHypothesis = "";
        lyricEditorFirstLine = 0;
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        transcriptionStatus = SettingsText("尚未分析实际唱词",
            "VOCAL TRANSCRIPT NOT ANALYZED YET");
        autoToneClip = null;
        vocalSource.Stop();
        mixProgress = 0f;
        mixStartedAt = 0f;
        mixElapsedSeconds = 0f;
        isMixing = false;
        vocalTimingOffset = -.08f;
        SelectBeat(beatIndex, false);
        QueueCareerEvent();
        if (chapterOneHasNoFurtherBrief)
        {
            briefIndex = ChapterOneStoryPolicy.AuthoredBriefCount - 1;
            lyrics = SuggestedLyrics();
            taskUnread = AnyPhoneMessageUnread();
            contactsUnread = taskUnread;
        }
        specialDissActive = false;
        dissOpponentProfilePrepared = false;
        status = dreamReviewUnread
            ? SettingsText("手机正在震动 · 老板发来了 DREAM 结算",
                "PHONE BUZZING // DREAM REVIEW FROM THE BOSS")
            : anonymousContactUnread
            ? SettingsText("手机正在震动 · 一个陌生号码点评了你的新歌",
                "PHONE BUZZING // AN UNKNOWN NUMBER COMMENTED ON YOUR TRACK")
            : listenerContactNew
            ? SettingsText("手机正在震动 · 一位陌生听众发来了消息",
                "PHONE BUZZING // A LISTENER SENT YOU A MESSAGE")
            : dissContactNew
            ? SettingsText("手机正在震动 · 地下 DISS 战入口已开启",
                "PHONE BUZZING // UNDERGROUND DISS ENTRANCE UNLOCKED")
            : DreamMessagePending()
            ? SettingsText("手机正在震动 · 老板发来了一条新消息",
                "PHONE BUZZING // NEW MESSAGE FROM THE BOSS")
            : careerEventPending
            ? completedTutorial
                ? SettingsText("教程完成 · 一位制作人刚刚发来了合作邀请",
                    "TUTORIAL COMPLETE // A PRODUCER JUST SENT A COLLAB OFFER")
                : SettingsText("手机正在震动 · 收到新的生涯事件",
                    "PHONE BUZZING // NEW CAREER EVENT")
            : completedTutorial
                ? SettingsText("新手任务完成 · 更多联系人和委托已经开放",
                    "TUTORIAL COMPLETE // MORE CONTACTS AND JOBS UNLOCKED")
                : "新委托已送达。职业生涯暂时没有结束。";
    }
}
