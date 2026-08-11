using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    private const float KickOutputGain = 1.55f;

    private struct BeatEvent
    {
        public int track; // 0=kick 1=snare 2=hat
        public float time;
        public int absoluteStep;
    }

    private sealed class BeatboxPatternCandidate
    {
        public int barIndex;
        public int recordedSteps;
        public int supportCount;
        public float score = float.NegativeInfinity;
        public float accuracy;
        public int hitCount;
        public readonly bool[,] cells = new bool[3, 16];
    }

    private sealed class BeatAnalysisResult
    {
        public int kickCount;
        public int snareCount;
        public int hatCount;
        public float density;
        public float energy;
        public float backbeatScore;
        public float kickSyncopation;
        public bool repeatsSecondHalf;
        public string grooveStyle = "BALANCED";
        public string suggestion = "";
    }

    private sealed class BossComment
    {
        public string title = "";
        public string comment = "";
        public string advice = "";
    }

    private sealed class MelodyAnalysisResult
    {
        public int noteCount;
        public int occupiedSteps;
        public int firstStep = -1;
        public int unsupportedStarts;
        public int drumCollisions;
        public float averagePitch;
        public float brightness;
        public float density;
    }

    private bool beatboxMode;
    private bool beatWorkspaceNeedsFreshStart = true;
    private float beatPadStartTime;
    private int beatPadBpm = 90;
    private int beatPadRecordedStepCount;
    private readonly List<BeatEvent> beatEvents = new List<BeatEvent>();
    private int beatPreviewHitCount;
    private int beatBossLastTrack = -1;
    private float beatBossPocket;
    private float beatPadInputLevel;
    private float beatBossFeedbackChangedAt;
    private int arrangementEditCount;
    private int arrangementResponseDirection;
    private string arrangementResponseHeader = "BEAT ↔ MELODY";
    private string arrangementResponseDelta = "— LISTENING";
    private string arrangementResponseDetail = "EDIT EITHER SIDE";
    private string beatBossFeedback =
        "先听听这首歌要往哪里走。别急着填满，先找到节奏的重心。";

    private AudioClip _kickClip;
    private AudioClip _snareClip;
    private AudioClip _hatClip;
    private AudioClip[] directDrumPadClips;
    private AudioClip[] emergencyDrumPadClips;
    private bool emergencyDrumPadReported;
    private float nextPadPreviewSampleRetryAt;
    private int beatboxExtractedHitCount;
    private float beatboxExtractionAccuracy;
    private readonly int[] beatPadHandledFrame = { -1, -1, -1 };
    private const float BeatDrumCutInHoldSeconds = 3f;
    private const float BeatDrumCutInFadeSeconds = .36f;
    private const float BeatDrumImpactSeconds = .30f;
    private float beatDrumCutInShownAt = float.NegativeInfinity;
    private float beatDrumCutInLastHitAt = float.NegativeInfinity;
    private int beatDrumCutInLastTrack = -1;
    private readonly float[] beatDrumImpactStartedAt =
        { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };

    private void StartBeatboxRecording()
    {
        beatSource.Stop();
        beatSource.clip = null;
        // Re-record only the drums. Melody and bass must survive so the new
        // rhythm can be judged against the musical idea already on the page.
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            pattern[track, step] = false;
        RebuildBeat();

        beatPadBpm = Mathf.Clamp(beatBpms[beatIndex], 60, 200);
        beatboxMode = true;
        beatEvents.Clear();
        beatPadRecordedStepCount = 0;
        beatPadStartTime = Time.unscaledTime;
        beatBossPocket = 0f;
        beatPadInputLevel = 0f;
        beatBossLastTrack = -1;
        SetBeatBossFeedback(SettingsText(
            "行，我听着。照刚才的感觉来。",
            "I'M LISTENING. PLAY IT THE WAY YOU JUST FELT IT."));
        SetArrangementResponse("MELODY RESPONSE", "● LISTENING",
            "PLAY KICK / SNARE / HAT", 0);
        status = SettingsText(
            "● 正在录制鼓点",
            "● RECORDING DRUMS");
    }

    private void StopBeatboxRecording()
    {
        if (!beatboxMode) return;
        beatPadRecordedStepCount = Mathf.Max(beatPadRecordedStepCount,
            CurrentBeatboxAbsoluteStep() + 1);
        beatboxMode = false;
        beatPadInputLevel = 0f;

        beatBpms[beatIndex] = beatPadBpm;
        ConvertEventsToPattern();
        RebuildBeat();
        beatSource.time = 0f;
        beatSource.Play();

        var result = AnalyzeBeat();
        OnBeatPatternEdited();
        var recordedKick = CountRecordedBeatboxTrackHits(0);
        var recordedSnare = CountRecordedBeatboxTrackHits(1);
        var recordedHat = CountRecordedBeatboxTrackHits(2);
        Debug.Log($"Beat pad conversion: REC J/K/L = " +
                  $"{recordedKick}/{recordedSnare}/{recordedHat}, " +
                  $"LOOP KICK/SNARE/HAT = {result.kickCount}/" +
                  $"{result.snareCount}/{result.hatCount}");
        status = SettingsText(
            $"主循环 · REC J{recordedKick}/K{recordedSnare}/L{recordedHat} → " +
            $"LOOP K{result.kickCount}/S{result.snareCount}/H{result.hatCount} · " +
            $"{beatboxExtractedHitCount} 格 · " +
            $"稳定度 {Mathf.RoundToInt(beatboxExtractionAccuracy * 100f)}% · " +
            result.grooveStyle,
            $"REC J{recordedKick}/K{recordedSnare}/L{recordedHat} → " +
            $"LOOP K{result.kickCount}/S{result.snareCount}/H{result.hatCount} · " +
            $"{beatboxExtractedHitCount} CELLS · " +
            $"{Mathf.RoundToInt(beatboxExtractionAccuracy * 100f)}% STABLE · " +
            result.grooveStyle);
    }

    private void UpdateBeatPad()
    {
        beatPadInputLevel = Mathf.MoveTowards(beatPadInputLevel, 0f,
            Time.unscaledDeltaTime * 2.8f);
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            settingsOpen || customMelodyRecorderOpen)
            return;

        HandleBeatPadKey(KeyCode.J, 0);
        HandleBeatPadKey(KeyCode.K, 1);
        HandleBeatPadKey(KeyCode.L, 2);
        if (beatboxMode)
            beatPadRecordedStepCount = Mathf.Max(beatPadRecordedStepCount,
                CurrentBeatboxAbsoluteStep() + 1);
    }

    private void HandleBeatPadKey(KeyCode key, int track)
    {
        if (!Input.GetKeyDown(key)) return;
        TriggerBeatPad(track);
    }

    private void HandleBeatPadGuiInput()
    {
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            settingsOpen || customMelodyRecorderOpen ||
            Event.current.type != EventType.KeyDown)
            return;

        var typed = Event.current.character;
        var track = Event.current.keyCode == KeyCode.J ||
                    typed == 'j' || typed == 'J' ? 0 :
            Event.current.keyCode == KeyCode.K ||
            typed == 'k' || typed == 'K' ? 1 :
            Event.current.keyCode == KeyCode.L ||
            typed == 'l' || typed == 'L' ? 2 : -1;
        if (track < 0) return;

        TriggerBeatPad(track);
        Event.current.Use();
    }

    private void TriggerBeatPad(int track)
    {
        if (track < 0 || track >= beatPadHandledFrame.Length ||
            beatPadHandledFrame[track] == Time.frameCount)
            return;
        beatPadHandledFrame[track] = Time.frameCount;

        beatBossLastTrack = track;
        TriggerBeatDrumCutIn(track);
        PlayOneShot(track);
        UpdateLiveArrangementResponse(track);
        if (track < padFlashUntil.Length)
            padFlashUntil[track] = Time.unscaledTime + .14f;
        if (beatboxMode)
        {
            beatPadInputLevel = track == 0 ? 1f : track == 1 ? .82f : .62f;
            var absoluteStep = ResolveBeatboxRecordedStep(track,
                CurrentBeatboxAbsoluteStep());
            var time = Time.unscaledTime - beatPadStartTime;
            beatEvents.Add(new BeatEvent
            {
                track = track,
                time = time,
                absoluteStep = absoluteStep
            });
            beatPadRecordedStepCount = Mathf.Max(beatPadRecordedStepCount,
                absoluteStep + 1);
            // This is only the live recording preview. At stop, the union of
            // all played bars is replaced by the dominant repeated bar.
            pattern[track, absoluteStep % 16] = true;
            beatBossPocket = CalculateBeatPadPocket();
            var feedback = BuildLiveRecordingFeedback();
            if (!string.IsNullOrEmpty(feedback))
                SetBeatBossFeedback(feedback);
            return;
        }

        beatPreviewHitCount++;
        if (beatPreviewHitCount == 1)
            SetBeatBossFeedback(SettingsText(
                "对，先听听这三种声音怎么搭在一起。",
                "GOOD. FIRST HEAR HOW THE THREE SOUNDS FIT TOGETHER."));
        else if (beatPreviewHitCount == 4)
            SetBeatBossFeedback(SettingsText(
                "差不多了。觉得顺了，就按 RECORD DRUMS，把这段录进来。",
                "WHEN IT FEELS RIGHT, PRESS RECORD DRUMS AND CAPTURE IT."));
    }

    private int CurrentBeatboxAbsoluteStep()
    {
        var secondsPerStep = 60f / Mathf.Max(1f, beatPadBpm) / 4f;
        return Mathf.Max(0, Mathf.FloorToInt(
            (Time.unscaledTime - beatPadStartTime) / secondsPerStep));
    }

    private int ResolveBeatboxRecordedStep(int track, int requestedStep)
    {
        var resolvedStep = Mathf.Max(0, requestedStep);
        // A bool grid cannot represent two hits from the same instrument in
        // one cell. Preserve the second strike by moving only that collision
        // forward to the nearest free fixed-BPM step; other instruments may
        // still intentionally land together on the same step.
        while (BeatboxTrackAlreadyRecordedAt(track, resolvedStep))
            resolvedStep++;
        return resolvedStep;
    }

    private bool BeatboxTrackAlreadyRecordedAt(int track, int absoluteStep)
    {
        for (var index = beatEvents.Count - 1; index >= 0; index--)
        {
            var beatEvent = beatEvents[index];
            if (beatEvent.track == track &&
                beatEvent.absoluteStep == absoluteStep)
                return true;
        }
        return false;
    }

    private void TriggerBeatDrumCutIn(int track)
    {
        var now = Time.unscaledTime;
        if (now - beatDrumCutInLastHitAt >=
            BeatDrumCutInHoldSeconds + BeatDrumCutInFadeSeconds)
            beatDrumCutInShownAt = now;
        beatDrumCutInLastHitAt = now;
        beatDrumCutInLastTrack = track;
        beatDrumImpactStartedAt[track] = now;
    }

    private void UpdateLiveArrangementResponse(int track)
    {
        var melody = AnalyzeMelody();
        if (melody.noteCount == 0)
        {
            SetArrangementResponse("MELODY RESPONSE", "— WAITING",
                "ADD A MELODY NOTE", 0);
            return;
        }

        if (track == 0)
            SetArrangementResponse("MELODY RESPONSE", "↑ ENERGY",
                "MELODY FEELS STRONGER", 1);
        else if (track == 1)
            SetArrangementResponse("MELODY RESPONSE", "↑ GROOVE",
                "MELODY HAS AN ANSWER", 1);
        else
            SetArrangementResponse("MELODY RESPONSE", "↑ MOTION",
                "MELODY MOVES FORWARD", 1);
    }

    private string BuildLiveRecordingFeedback()
    {
        var kick = 0;
        var snare = 0;
        var hat = 0;
        foreach (var beatEvent in beatEvents)
        {
            if (beatEvent.track == 0) kick++;
            else if (beatEvent.track == 1) snare++;
            else hat++;
        }

        if (beatEvents.Count < 4)
            return SettingsText(
                "继续，先把一小节的骨架说完整。",
                "KEEP GOING. GIVE ME THE WHOLE BAR." );
        if (kick == 0)
            return SettingsText(
                "上面有声音，下面还没重心。补一颗 Kick。",
                "THE TOP IS MOVING, BUT IT NEEDS WEIGHT. ADD A KICK.");
        if (snare == 0)
            return SettingsText(
                "Kick 已经往前走了，再加一颗 Snare，让节奏有个回答。",
                "THE KICK IS MOVING. ADD A SNARE SO THE RHYTHM ANSWERS BACK.");
        if (hat == 0 && beatEvents.Count >= 7)
            return SettingsText(
                "骨架站住了。加一点 Hi-Hat，把速度带出来。",
                "THE FRAME IS SOLID. ADD HI-HAT TO BRING OUT THE MOTION.");
        if (beatEvents.Count >= 3)
        {
            var last = beatEvents[beatEvents.Count - 1].time;
            var previous = beatEvents[beatEvents.Count - 2].time;
            if (last - previous < .075f)
                return SettingsText(
                    "别把声音都挤在一起。留一点空，下一下才有重量。",
                    "DON'T CROWD EVERY HIT. LEAVE SPACE SO THE NEXT ONE HAS WEIGHT.");
        }
        if (beatBossPocket >= .78f)
            return SettingsText(
                "对，就在这个 Pocket 里。稳住，别突然抢拍。",
                "THAT'S THE POCKET. HOLD IT AND DON'T RUSH.");
        if (beatBossPocket >= .52f)
            return SettingsText(
                "开始像一段 Beat 了。下一下别追着上一下跑。",
                "IT'S STARTING TO FEEL LIKE A BEAT. DON'T CHASE THE LAST HIT.");
        return SettingsText(
            "我听见想法了。把每一下放得再果断一点。",
            "I HEAR THE IDEA. PLACE EACH HIT WITH MORE INTENT.");
    }

    private float CalculateBeatPadPocket()
    {
        if (beatEvents.Count < 3) return beatEvents.Count / 6f;

        var targetStep = 60f / Mathf.Max(60, beatPadBpm) / 4f;
        var quality = 0f;
        var comparisons = 0;
        for (var index = 1; index < beatEvents.Count; index++)
        {
            var interval = beatEvents[index].time - beatEvents[index - 1].time;
            if (interval <= .025f) continue;
            var steps = Mathf.Max(1, Mathf.RoundToInt(interval / targetStep));
            var snapped = steps * targetStep;
            var error = Mathf.Abs(interval - snapped) / targetStep;
            quality += 1f - Mathf.Clamp01(error / .48f);
            comparisons++;
        }
        return comparisons > 0 ? quality / comparisons : 0f;
    }

    private void PlayOneShot(int track)
    {
        if (track < 0 || track > 2) return;
        if (padSource == null)
        {
            padSource = gameObject.AddComponent<AudioSource>();
            padSource.playOnAwake = false;
            padSource.volume = .82f;
        }
        padSource.enabled = true;
        padSource.mute = false;
        padSource.spatialBlend = 0f;
        padSource.priority = 0;
        padSource.ignoreListenerPause = true;
        AudioListener.pause = false;

        // Keyboard performance should use the same current-kit previews as the
        // clickable pads. The old path only used the legacy fallback kit and
        // could silently return when those raw samples were unavailable.
        BuildPadPreviewClips();
        if (padPreviewClips != null && track < padPreviewClips.Length &&
            padPreviewClips[track] != null)
        {
            PlayDrumPadClip(padPreviewClips[track], track,
                Mathf.Clamp(trackVolumes[track], .72f, 1.15f));
            return;
        }

        // Keep the original imported AudioClips as a second path. Converting
        // them to float arrays during Awake can fail while Unity is rebuilding
        // its Resources/audio index, even though the clips themselves are
        // perfectly playable a moment later.
        EnsureDirectDrumPadClips();
        var directClip = directDrumPadClips[track];
        if (directClip != null)
        {
            if (directClip.loadState == AudioDataLoadState.Unloaded)
                directClip.LoadAudioData();
            if (directClip.loadState == AudioDataLoadState.Loaded)
            {
                PlayDrumPadClip(directClip, track,
                    Mathf.Clamp(trackVolumes[track], .72f, 1.15f));
                return;
            }
        }

        var sample = track == 0 ? kitKick : track == 1 ? kitSnare : kitHat;
        if (sample != null && sample.Length >= 32)
        {
            var clip = track == 0 ? (_kickClip ??= MakeClip(kitKick))
                     : track == 1 ? (_snareClip ??= MakeClip(kitSnare))
                                  : (_hatClip ??= MakeClip(kitHat));
            if (clip != null)
            {
                PlayDrumPadClip(clip, track, .92f);
                return;
            }
        }

        EnsureEmergencyDrumPadClips(true);
        if (emergencyDrumPadClips != null &&
            track < emergencyDrumPadClips.Length &&
            emergencyDrumPadClips[track] != null)
            padSource.PlayOneShot(emergencyDrumPadClips[track],
                DrumPadPlaybackGain(track, .92f));
    }

    private void PlayDrumPadClip(AudioClip clip, int track, float baseGain)
    {
        if (clip == null || padSource == null) return;
        padSource.PlayOneShot(clip, DrumPadPlaybackGain(track, baseGain));
        if (track != 0) return;

        // Low 808-style kicks can disappear on laptop speakers even when the
        // peak level is high. A quiet synthesized transient adds presence
        // without replacing the selected kit sound.
        EnsureEmergencyDrumPadClips(false);
        if (emergencyDrumPadClips != null && emergencyDrumPadClips.Length > 0 &&
            emergencyDrumPadClips[0] != null &&
            emergencyDrumPadClips[0] != clip)
            padSource.PlayOneShot(emergencyDrumPadClips[0], .48f);
    }

    private static float DrumPadPlaybackGain(int track, float baseGain)
    {
        return baseGain * (track == 0 ? KickOutputGain : 1f);
    }

    private void EnsureDirectDrumPadClips()
    {
        if (directDrumPadClips == null || directDrumPadClips.Length != 3)
            directDrumPadClips = new AudioClip[3];
        var paths = new[]
        {
            "Audio/Kits/CC0Indigo/Kick",
            "Audio/Kits/CC0Indigo/Snare",
            "Audio/Kits/CC0Indigo/Hat"
        };
        for (var track = 0; track < directDrumPadClips.Length; track++)
            if (directDrumPadClips[track] == null)
                directDrumPadClips[track] = LoadBundledAudioClip(paths[track]);
    }

    private void EnsureEmergencyDrumPadClips(bool reportFallback)
    {
        if (emergencyDrumPadClips != null &&
            emergencyDrumPadClips.Length == 3) return;
        emergencyDrumPadClips = new AudioClip[3];
        for (var track = 0; track < emergencyDrumPadClips.Length; track++)
            emergencyDrumPadClips[track] = BuildEmergencyDrumClip(track);
        if (reportFallback && !emergencyDrumPadReported)
        {
            emergencyDrumPadReported = true;
            Debug.LogWarning(
                "Imported drum samples were unavailable. Using generated " +
                "Kick/Snare/Hi-Hat sounds so J/K/L remain audible.");
        }
    }

    private static AudioClip BuildEmergencyDrumClip(int track)
    {
        const int rate = 44100;
        var seconds = track == 0 ? .30f : track == 1 ? .22f : .10f;
        var data = new float[Mathf.CeilToInt(rate * seconds)];
        var phase = 0f;
        var previousNoise = 0f;
        uint noiseState = 0x9E3779B9u + (uint)track * 7919u;
        for (var sample = 0; sample < data.Length; sample++)
        {
            var time = sample / (float)rate;
            noiseState = noiseState * 1664525u + 1013904223u;
            var noise = ((noiseState >> 8) / 8388607.5f) - 1f;
            if (track == 0)
            {
                var frequency = Mathf.Lerp(145f, 46f,
                    Mathf.Clamp01(time / .11f));
                phase += Mathf.PI * 2f * frequency / rate;
                var body = Mathf.Sin(phase) * Mathf.Exp(-time * 15f);
                var click = noise * Mathf.Exp(-time * 95f) * .22f;
                data[sample] = (body + click) * .82f;
            }
            else if (track == 1)
            {
                var envelope = Mathf.Exp(-time * 18f);
                var tone = Mathf.Sin(time * Mathf.PI * 2f * 185f) * .22f;
                data[sample] = (noise * .68f + tone) * envelope;
            }
            else
            {
                var brightNoise = noise - previousNoise;
                data[sample] = brightNoise * Mathf.Exp(-time * 52f) * .34f;
            }
            previousNoise = noise;
        }

        var name = track == 0 ? "Emergency Kick" :
            track == 1 ? "Emergency Snare" : "Emergency Hi-Hat";
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip MakeClip(float[] mono)
    {
        var clip = AudioClip.Create("oneshot", mono.Length, 1,
            MicrophoneSampleRate, false);
        clip.SetData(mono, 0);
        return clip;
    }

    private void ConvertEventsToPattern()
    {
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            pattern[track, step] = false;

        beatboxExtractedHitCount = 0;
        beatboxExtractionAccuracy = 0f;
        if (beatEvents.Count == 0) return;

        var bars = BuildRecordedBeatboxBars();
        if (bars.Count == 0) return;

        BeatboxPatternCandidate best = null;
        const float samePatternThreshold = .48f;
        var recordedTrackMask = RecordedBeatboxTrackMask();
        var completeTrackCandidateExists = false;
        for (var index = 0; index < bars.Count; index++)
            if ((BeatboxCandidateTrackMask(bars[index]) & recordedTrackMask) ==
                recordedTrackMask)
            {
                completeTrackCandidateExists = true;
                break;
            }

        for (var index = 0; index < bars.Count; index++)
        {
            var candidate = bars[index];
            var candidateTrackMask = BeatboxCandidateTrackMask(candidate);
            if (completeTrackCandidateExists &&
                (candidateTrackMask & recordedTrackMask) != recordedTrackMask)
                continue;
            var similarityTotal = 1f;
            candidate.supportCount = 1;
            for (var otherIndex = 0; otherIndex < bars.Count; otherIndex++)
            {
                if (otherIndex == index) continue;
                var similarity = BeatboxBarSimilarity(candidate,
                    bars[otherIndex]);
                if (similarity < samePatternThreshold) continue;
                candidate.supportCount++;
                similarityTotal += similarity;
            }

            candidate.accuracy = candidate.supportCount > 1
                ? similarityTotal / candidate.supportCount
                : bars.Count == 1 ? .65f : .35f;
            candidate.score = candidate.supportCount * 100f +
                              candidate.accuracy * 20f +
                              candidate.recordedSteps / 16f * 4f +
                              CountBeatboxTrackMask(candidateTrackMask) * 12f +
                              candidate.hitCount * .75f;
            if (best == null || candidate.score > best.score)
                best = candidate;
        }

        if (best == null || best.hitCount == 0) return;

        // Similarity selects the dominant real bar; it must not rewrite or
        // delete that bar's J/K/L sequence afterward.
        CopyBeatboxCandidateToPattern(best);
        RestoreMissingRecordedBeatboxTracks(best, bars, recordedTrackMask);
        beatboxExtractedHitCount = CountCurrentDrumPatternHits();
        beatboxExtractionAccuracy = best.accuracy;
    }

    private List<BeatboxPatternCandidate> BuildRecordedBeatboxBars()
    {
        var bars = new List<BeatboxPatternCandidate>();
        var recordedSteps = Mathf.Max(1, beatPadRecordedStepCount);
        // Always include the unfinished tail. Its completeness bonus is lower,
        // so repeated full bars still win, but late hits are never discarded
        // merely because the player pressed STOP before the next downbeat.
        var barCount = Mathf.Max(1, Mathf.CeilToInt(recordedSteps / 16f));

        for (var barIndex = 0; barIndex < barCount; barIndex++)
        {
            var candidate = new BeatboxPatternCandidate
            {
                barIndex = barIndex,
                recordedSteps = Mathf.Clamp(recordedSteps - barIndex * 16,
                    1, 16)
            };
            var firstAbsoluteStep = barIndex * 16;
            var lastAbsoluteStep = firstAbsoluteStep +
                                   candidate.recordedSteps;
            for (var eventIndex = 0; eventIndex < beatEvents.Count; eventIndex++)
            {
                var beatEvent = beatEvents[eventIndex];
                if (beatEvent.track < 0 || beatEvent.track >= 3 ||
                    beatEvent.absoluteStep < firstAbsoluteStep ||
                    beatEvent.absoluteStep >= lastAbsoluteStep)
                    continue;
                var step = beatEvent.absoluteStep - firstAbsoluteStep;
                candidate.cells[beatEvent.track, step] = true;
            }

            candidate.hitCount = CountBeatboxCandidateHits(candidate);
            if (candidate.hitCount > 0)
                bars.Add(candidate);
        }
        return bars;
    }

    private static int CountBeatboxCandidateHits(
        BeatboxPatternCandidate candidate)
    {
        var count = 0;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            if (candidate.cells[track, step]) count++;
        return count;
    }

    private int RecordedBeatboxTrackMask()
    {
        var mask = 0;
        for (var index = 0; index < beatEvents.Count; index++)
            if (beatEvents[index].track >= 0 && beatEvents[index].track < 3)
                mask |= 1 << beatEvents[index].track;
        return mask;
    }

    private static int BeatboxCandidateTrackMask(
        BeatboxPatternCandidate candidate)
    {
        var mask = 0;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            if (candidate.cells[track, step])
            {
                mask |= 1 << track;
                break;
            }
        return mask;
    }

    private static int CountBeatboxTrackMask(int mask)
    {
        var count = 0;
        for (var track = 0; track < 3; track++)
            if ((mask & (1 << track)) != 0) count++;
        return count;
    }

    private static float BeatboxBarSimilarity(
        BeatboxPatternCandidate first, BeatboxPatternCandidate second)
    {
        if (first.hitCount == 0 || second.hitCount == 0) return 0f;
        var firstCoverage = BeatboxDirectionalMatch(first, second) /
                            first.hitCount;
        var secondCoverage = BeatboxDirectionalMatch(second, first) /
                             second.hitCount;
        var densityDifference = Mathf.Abs(first.hitCount - second.hitCount) /
                                (float)Mathf.Max(first.hitCount,
                                    second.hitCount);
        return Mathf.Clamp01((firstCoverage + secondCoverage) * .5f -
                             densityDifference * .18f);
    }

    private static float BeatboxDirectionalMatch(
        BeatboxPatternCandidate source, BeatboxPatternCandidate target)
    {
        var matched = 0f;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
        {
            if (!source.cells[track, step]) continue;
            if (target.cells[track, step])
                matched += 1f;
            else if (target.cells[track, (step + 15) % 16] ||
                     target.cells[track, (step + 1) % 16])
                matched += .42f;
        }
        return matched;
    }

    private void CopyBeatboxCandidateToPattern(
        BeatboxPatternCandidate candidate)
    {
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            pattern[track, step] = candidate.cells[track, step];
    }

    private void RestoreMissingRecordedBeatboxTracks(
        BeatboxPatternCandidate representative,
        List<BeatboxPatternCandidate> bars, int recordedTrackMask)
    {
        for (var track = 0; track < 3; track++)
        {
            if ((recordedTrackMask & (1 << track)) == 0 ||
                CurrentPatternContainsTrack(track))
                continue;

            BeatboxPatternCandidate closest = null;
            var closestScore = float.NegativeInfinity;
            for (var index = 0; index < bars.Count; index++)
            {
                var candidate = bars[index];
                if ((BeatboxCandidateTrackMask(candidate) & (1 << track)) == 0)
                    continue;
                var score = BeatboxBarSimilarity(representative, candidate) *
                            10f + candidate.recordedSteps / 16f;
                if (closest == null || score > closestScore)
                {
                    closest = candidate;
                    closestScore = score;
                }
            }

            if (closest == null) continue;
            for (var step = 0; step < 16; step++)
                pattern[track, step] = closest.cells[track, step];
        }
    }

    private bool CurrentPatternContainsTrack(int track)
    {
        for (var step = 0; step < 16; step++)
            if (pattern[track, step]) return true;
        return false;
    }

    private int CountRecordedBeatboxTrackHits(int track)
    {
        var count = 0;
        for (var index = 0; index < beatEvents.Count; index++)
            if (beatEvents[index].track == track) count++;
        return count;
    }

    private int CountCurrentDrumPatternHits()
    {
        var count = 0;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            if (pattern[track, step]) count++;
        return count;
    }

    private BeatAnalysisResult AnalyzeBeat()
    {
        var result = new BeatAnalysisResult();
        var kickOffGrid = 0;
        for (var step = 0; step < 16; step++)
        {
            if (pattern[0, step])
            {
                result.kickCount++;
                if (step % 4 != 0) kickOffGrid++;
            }
            if (pattern[1, step]) result.snareCount++;
            if (pattern[2, step]) result.hatCount++;
        }

        var total = result.kickCount + result.snareCount + result.hatCount;
        result.density = total / 48f;
        var kickActivity = Mathf.Clamp01(result.kickCount / 8f);
        var snareActivity = Mathf.Clamp01(result.snareCount / 4f);
        var hatActivity = Mathf.Clamp01(result.hatCount / 16f);
        var tempoEnergy = Mathf.InverseLerp(70f, 160f, beatBpms[beatIndex]);
        result.energy = kickActivity * .35f + snareActivity * .25f +
                        hatActivity * .25f + tempoEnergy * .15f;
        result.backbeatScore = ((pattern[1, 4] ? 1f : 0f) +
                                (pattern[1, 12] ? 1f : 0f)) * .5f;
        result.kickSyncopation = result.kickCount > 0
            ? kickOffGrid / (float)result.kickCount : 0f;
        result.repeatsSecondHalf = PatternHalvesRepeat();

        if (result.backbeatScore >= .75f && beatBpms[beatIndex] <= 115)
            result.grooveStyle = "BOOM BAP";
        else if (result.hatCount >= 10 && beatBpms[beatIndex] >= 120)
            result.grooveStyle = "TRAP";
        else if (result.kickSyncopation > .5f && result.kickCount >= 3)
            result.grooveStyle = "EXPERIMENTAL";

        result.suggestion = BuildBeatSuggestion(result);
        return result;
    }

    private MelodyAnalysisResult AnalyzeMelody()
    {
        var result = new MelodyAnalysisResult();
        var pitchTotal = 0f;
        var occupied = new bool[16];
        for (var pitch = 0; pitch < 5; pitch++)
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;

            result.noteCount++;
            pitchTotal += pitch;
            if (result.firstStep < 0 || start < result.firstStep)
                result.firstStep = start;
            if (!pattern[0, start]) result.unsupportedStarts++;
            if (pattern[0, start] || pattern[1, start] || pattern[2, start])
                result.drumCollisions++;
            for (var step = start; step < Mathf.Min(16, start + length); step++)
                occupied[step] = true;
        }

        for (var step = 0; step < occupied.Length; step++)
            if (occupied[step]) result.occupiedSteps++;
        result.averagePitch = result.noteCount > 0
            ? pitchTotal / result.noteCount : 2f;
        result.brightness = Mathf.Clamp01(result.averagePitch / 4f);
        result.density = result.occupiedSteps / 16f;
        return result;
    }

    private bool MelodyStartsAtStep(int step)
    {
        if (step < 0 || step >= 16) return false;
        for (var pitch = 0; pitch < 5; pitch++)
            if (melodyLaneLengths[pitch, step] > 0) return true;
        return false;
    }

    private int FindMelodyStartWithoutKick()
    {
        for (var step = 0; step < 16; step++)
        {
            if (!MelodyStartsAtStep(step) || pattern[0, step]) continue;
            return step;
        }
        return -1;
    }

    private bool FindDrumHitToRemove(out int track, out int step)
    {
        // Thin out hats on top of melody first; they are the safest early edit.
        for (var candidate = 0; candidate < 16; candidate++)
        {
            if (!MelodyStartsAtStep(candidate) || !pattern[2, candidate]) continue;
            track = 2;
            step = candidate;
            return true;
        }
        for (var candidate = 15; candidate >= 0; candidate--)
        {
            if (pattern[2, candidate])
            {
                track = 2;
                step = candidate;
                return true;
            }
            if (pattern[0, candidate] && candidate % 4 != 0)
            {
                track = 0;
                step = candidate;
                return true;
            }
        }
        track = -1;
        step = -1;
        return false;
    }

    private string ArrangementStepLabel(int step)
    {
        step = Mathf.Clamp(step, 0, 15);
        return SettingsText($"第 {step / 4 + 1} 拍第 {step % 4 + 1} 格",
            $"BEAT {step / 4 + 1}.{step % 4 + 1}");
    }

    private static string ArrangementTrackName(int track)
    {
        return track == 0 ? "Kick" : track == 1 ? "Snare" : "Hi-Hat";
    }

    private void SetArrangementResponse(string header, string delta,
        string detail, int direction)
    {
        arrangementResponseHeader = header;
        arrangementResponseDelta = delta;
        arrangementResponseDetail = detail;
        arrangementResponseDirection = Mathf.Clamp(direction, -1, 1);
    }

    private bool PatternHalvesRepeat()
    {
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 8; step++)
            if (pattern[track, step] != pattern[track, step + 8])
                return false;
        return true;
    }

    private string BuildBeatSuggestion(BeatAnalysisResult result)
    {
        if (result.kickCount == 0)
            return SettingsText("加一颗 Kick，把重心压下来。",
                "ADD A KICK TO GIVE THE BEAT SOME WEIGHT.");
        if (result.snareCount == 0)
            return SettingsText("在第二拍或第四拍试一颗 Snare，让节奏有个回答。",
                "TRY A SNARE ON BEAT TWO OR FOUR SO THE RHYTHM ANSWERS BACK.");
        if (result.hatCount == 0)
            return SettingsText("加一点 Hi-Hat，把速度感带出来。",
                "ADD SOME HI-HAT TO BRING OUT THE MOTION.");
        if (result.density > .60f)
            return SettingsText("删掉几颗声音，给 Kick 和 Snare 留点空气。",
                "REMOVE A FEW HITS AND GIVE THE KICK AND SNARE SOME AIR.");
        if (result.repeatsSecondHalf)
            return SettingsText("后八格别完全照抄，最后四格换一颗 Kick。",
                "CHANGE ONE KICK IN THE LAST FOUR STEPS SO THE LOOP CAN TURN AROUND.");
        if (result.hatCount >= 8 && result.hatCount % 2 == 0)
            return SettingsText("Hi-Hat 很规整，可以在最后四格做一次变化。",
                "THE HI-HAT IS STEADY. TRY A SMALL CHANGE IN THE LAST FOUR STEPS.");
        return SettingsText("先别继续加。播放一遍，听听现在的留白。",
            "DON'T ADD MORE YET. PLAY IT BACK AND LISTEN TO THE SPACE.");
    }

    private BossComment BuildBossComment(BeatAnalysisResult result)
    {
        var comment = new BossComment
        {
            title = SettingsText("老板把循环听了两遍", "THE BOSS PLAYS THE LOOP TWICE")
        };

        if (result.kickCount + result.snareCount + result.hatCount == 0)
            comment.comment = SettingsText("现在还是空的，我还听不出方向。",
                "IT'S STILL EMPTY. I CAN'T HEAR A DIRECTION YET.");
        else if (result.grooveStyle == "BOOM BAP")
            comment.comment = SettingsText(
                "第二拍和第四拍的 Snare 很稳，这个鼓点有经典 Hip-Hop 的骨架。",
                "THE SNARE IS SOLID ON TWO AND FOUR. THIS HAS A CLASSIC HIP-HOP FRAME.");
        else if (result.grooveStyle == "TRAP")
            comment.comment = SettingsText(
                "高速 Hi-Hat 把速度感撑起来了，这个 Beat 已经有明显的 Trap 方向。",
                "THE FAST HI-HAT CARRIES THE MOTION. THIS BEAT IS LEANING INTO TRAP.");
        else if (result.grooveStyle == "EXPERIMENTAL")
            comment.comment = SettingsText(
                "Kick 没有走直线，这个错位挺有意思，节奏有自己的想法。",
                "THE KICK DOESN'T WALK A STRAIGHT LINE. THAT OFFSET GIVES IT A VOICE.");
        else if (result.energy < .38f)
            comment.comment = SettingsText(
                "这个鼓点留了不少空间，比较松弛，适合叙事型 Rap。",
                "THIS BEAT LEAVES ROOM. IT FEELS RELAXED AND SUITS STORYTELLING.");
        else if (result.energy >= .68f)
            comment.comment = SettingsText(
                "鼓的能量很直接，放在 Battle 或现场里会比较有冲击力。",
                "THE DRUM ENERGY IS DIRECT. THIS COULD HIT HARD IN A BATTLE OR LIVE SET.");
        else
            comment.comment = SettingsText(
                "Kick、Snare 和 Hi-Hat 各自都有位置，节奏已经站住了。",
                "KICK, SNARE, AND HI-HAT EACH HAVE A PLACE. THE GROOVE IS STANDING UP.");

        comment.advice = result.suggestion;
        return comment;
    }

    private BossComment BuildBeatToMelodyFeedback(int track, int step,
        bool added, BeatAnalysisResult beat, MelodyAnalysisResult melody)
    {
        var comment = BuildBossComment(beat);
        var early = arrangementEditCount <= 8 || tutorialRunActive;
        if (melody.noteCount == 0)
        {
            SetArrangementResponse("MELODY RESPONSE", "— WAITING",
                "ADD A MELODY NOTE", 0);
            comment.comment = SettingsText(
                "鼓点有变化，但旋律还是空的，现在还谈不上互相回应。",
                "THE DRUMS CHANGED, BUT THERE IS NO MELODY TO RESPOND YET.");
            comment.advice = SettingsText(
                "先在第 1 拍第 1 格的 STEADY 画一个 2 格长音符。",
                "DRAW ONE 2-STEP STEADY NOTE AT BEAT 1.1.");
            return comment;
        }

        var unsupportedStep = FindMelodyStartWithoutKick();
        if (track == 0 && added)
        {
            if (MelodyStartsAtStep(step))
            {
                SetArrangementResponse("MELODY RESPONSE", "↑ IMPACT",
                    "KICK LIFTS THE MELODY", 1);
                comment.comment = SettingsText(
                    $"这颗 Kick 正好顶在旋律起点，{ArrangementStepLabel(step)}更有重量了。",
                    $"THAT KICK SUPPORTS THE MELODY START AT {ArrangementStepLabel(step)}.");
            }
            else if (beat.density >= .34f && melody.brightness >= .65f)
            {
                SetArrangementResponse("MELODY RESPONSE", "↓ SPACE",
                    "BRIGHT MELODY FEELS CROWDED", -1);
                comment.comment = SettingsText(
                    "旋律已经很亮，这颗 Kick 又把空间推满了，主线开始显得拥挤。",
                    "THE MELODY IS ALREADY BRIGHT; THIS KICK MAKES THE MAIN LINE FEEL CROWDED.");
            }
            else
            {
                SetArrangementResponse("MELODY RESPONSE", "↑ ENERGY",
                    "MELODY FEELS STRONGER", 1);
                comment.comment = SettingsText(
                    "Kick 增加以后，旋律的重心更明确，听起来更有力量。",
                    "THE EXTRA KICK GIVES THE MELODY A CLEARER CENTER AND MORE ENERGY.");
            }
            comment.advice = unsupportedStep >= 0 && early
                ? SettingsText(
                    $"下一步只做一件事：在{ArrangementStepLabel(unsupportedStep)}再加 1 颗 Kick。",
                    $"NEXT, ADD EXACTLY ONE KICK AT {ArrangementStepLabel(unsupportedStep)}.")
                : SettingsText("先播放一遍，不要马上继续堆 Kick。",
                    "PLAY IT ONCE BEFORE ADDING ANOTHER KICK.");
            return comment;
        }

        if (track == 1 && added)
        {
            var clashes = MelodyStartsAtStep(step) && beat.density >= .30f;
            SetArrangementResponse("MELODY RESPONSE",
                clashes ? "↓ CLARITY" : "↑ GROOVE",
                clashes ? "SNARE COVERS THE PHRASE" : "MELODY HAS AN ANSWER",
                clashes ? -1 : 1);
            comment.comment = clashes
                ? SettingsText("Snare 和旋律同时抢这个落点，旋律的轮廓被盖住了。",
                    "THE SNARE AND MELODY FIGHT FOR THE SAME LANDING.")
                : SettingsText("这颗 Snare 给旋律一个回答，句子的前后关系更清楚了。",
                    "THIS SNARE ANSWERS THE MELODY AND CLARIFIES THE PHRASE.");
            var target = step < 8 ? 4 : 12;
            comment.advice = clashes && step != target
                ? SettingsText($"把它移到{ArrangementStepLabel(target)}，只移动这一颗。",
                    $"MOVE ONLY THIS SNARE TO {ArrangementStepLabel(target)}.")
                : unsupportedStep >= 0 && early
                    ? SettingsText($"在{ArrangementStepLabel(unsupportedStep)}加 1 颗 Kick 托住旋律。",
                        $"ADD ONE KICK AT {ArrangementStepLabel(unsupportedStep)} TO ANCHOR THE MELODY.")
                    : SettingsText("保持这个位置，先听完整的一圈。",
                        "KEEP IT THERE AND LISTEN TO A FULL LOOP.");
            return comment;
        }

        if (track == 2 && added)
        {
            var crowded = beat.density >= .38f || melody.density >= .75f;
            SetArrangementResponse("MELODY RESPONSE",
                crowded ? "↓ CLARITY" : "↑ MOTION",
                crowded ? "MELODY NEEDS MORE AIR" : "MELODY MOVES FORWARD",
                crowded ? -1 : 1);
            comment.comment = crowded
                ? SettingsText("Hi-Hat 太密，旋律的长短变化听不清了。",
                    "THE HI-HAT IS TOO DENSE TO HEAR THE MELODY SHAPE.")
                : SettingsText("Hi-Hat 把速度带起来了，旋律开始往前走。",
                    "THE HI-HAT ADDS MOTION AND PULLS THE MELODY FORWARD.");
            comment.advice = crowded
                ? SettingsText($"先删掉{ArrangementStepLabel(step)}这 1 颗 Hi-Hat。",
                    $"REMOVE ONLY THE HI-HAT AT {ArrangementStepLabel(step)}.")
                : SettingsText("先保持这个密度，再听一遍旋律是否还清楚。",
                    "KEEP THIS DENSITY AND CHECK THAT THE MELODY STAYS CLEAR.");
            return comment;
        }

        if (track >= 0 && !added)
        {
            SetArrangementResponse("MELODY RESPONSE", "↑ SPACE",
                "MELODY CAN BREATHE", 1);
            comment.comment = SettingsText(
                $"删掉{ArrangementStepLabel(step)}的 {ArrangementTrackName(track)} 后，旋律多了一点呼吸。",
                $"REMOVING THE {ArrangementTrackName(track).ToUpperInvariant()} AT {ArrangementStepLabel(step)} GIVES THE MELODY AIR.");
            comment.advice = SettingsText("先播放一圈；如果主线更清楚，就别把它补回去。",
                "PLAY ONE LOOP. IF THE MELODY IS CLEARER, LEAVE THAT SPACE OPEN.");
            return comment;
        }

        if (unsupportedStep >= 0)
        {
            SetArrangementResponse("MELODY RESPONSE", "↔ NEEDS ANCHOR",
                "ONE NOTE IS FLOATING", 0);
            comment.advice = SettingsText(
                $"在{ArrangementStepLabel(unsupportedStep)}加 1 颗 Kick，先让旋律落地。",
                $"ADD ONE KICK AT {ArrangementStepLabel(unsupportedStep)} TO ANCHOR THE MELODY.");
        }
        else
        {
            SetArrangementResponse("MELODY RESPONSE", "↑ CONNECTED",
                "RHYTHM SUPPORTS THE PHRASE", 1);
        }
        return comment;
    }

    private BossComment BuildMelodyToBeatFeedback(int step, int pitch,
        bool removed, BeatAnalysisResult beat, MelodyAnalysisResult melody)
    {
        var comment = new BossComment();
        var early = arrangementEditCount <= 8 || tutorialRunActive;
        if (melody.noteCount == 0)
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ FOCUS",
                "MELODY IS EMPTY", -1);
            comment.comment = SettingsText("旋律被删空以后，鼓点没有对象可以回应。",
                "WITH THE MELODY EMPTY, THE DRUMS HAVE NOTHING TO ANSWER.");
            comment.advice = SettingsText(
                "在第 1 拍第 1 格的 STEADY 加一个 2 格长音符。",
                "ADD ONE 2-STEP STEADY NOTE AT BEAT 1.1.");
            return comment;
        }

        if (removed)
        {
            SetArrangementResponse("BEAT RESPONSE", "↑ SPACE",
                "DRUMS BREATHE MORE", 1);
            comment.comment = SettingsText("这个音符删掉以后，鼓点和旋律之间的空隙更清楚了。",
                "REMOVING THAT NOTE MAKES THE SPACE BETWEEN DRUMS AND MELODY CLEARER.");
            comment.advice = SettingsText("先播放一圈，不要马上把空位填满。",
                "PLAY ONE LOOP BEFORE FILLING THE GAP AGAIN.");
            return comment;
        }

        if (melody.brightness >= .68f &&
            (beat.density >= .25f || beat.energy >= .58f))
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ SPACE",
                "BRIGHT MELODY NEEDS AIR", -1);
            comment.comment = SettingsText("这个旋律太亮了，鼓点可以更简单一点。",
                "THIS MELODY IS VERY BRIGHT; THE DRUMS SHOULD BE SIMPLER.");
            if (FindDrumHitToRemove(out var removeTrack, out var removeStep))
                comment.advice = SettingsText(
                    $"先删掉{ArrangementStepLabel(removeStep)}的 1 颗 {ArrangementTrackName(removeTrack)}，其他位置别动。",
                    $"REMOVE ONLY THE {ArrangementTrackName(removeTrack).ToUpperInvariant()} AT {ArrangementStepLabel(removeStep)}.");
            else
                comment.advice = SettingsText("先别加鼓，播放一圈听旋律的亮度。",
                    "DO NOT ADD DRUMS YET; PLAY ONE LOOP AND HEAR THE BRIGHTNESS.");
            return comment;
        }

        if (melody.density >= .70f)
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ CLARITY",
                "MELODY IS TOO BUSY", -1);
            comment.comment = SettingsText("旋律铺得太满，鼓点的重拍已经不明显了。",
                "THE MELODY IS SO BUSY THAT THE DRUM ACCENTS DISAPPEAR.");
            comment.advice = SettingsText(
                $"先缩短{ArrangementStepLabel(step)}这个音符 2 格，不要再加新音符。",
                $"SHORTEN THE NOTE AT {ArrangementStepLabel(step)} BY 2 STEPS; ADD NOTHING ELSE.");
            return comment;
        }

        var unsupportedStep = FindMelodyStartWithoutKick();
        if (beat.kickCount == 0 || unsupportedStep >= 0 && early)
        {
            var anchorStep = unsupportedStep >= 0 ? unsupportedStep : melody.firstStep;
            SetArrangementResponse("BEAT RESPONSE", "↔ NEEDS WEIGHT",
                "MELODY NEEDS A KICK", 0);
            comment.comment = SettingsText("旋律已经出现了，但下面还没有足够的重心。",
                "THE MELODY IS THERE, BUT IT STILL NEEDS WEIGHT UNDER IT.");
            comment.advice = SettingsText(
                $"在{ArrangementStepLabel(anchorStep)}加 1 颗 Kick，先只加这一颗。",
                $"ADD EXACTLY ONE KICK AT {ArrangementStepLabel(anchorStep)}.");
            return comment;
        }

        if (pitch <= 1 && beat.kickCount >= 6)
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ LOW END",
                "KICK AND MELODY FEEL HEAVY", -1);
            comment.comment = SettingsText("旋律压得很低，Kick 又很多，低频开始互相挡。",
                "THE MELODY IS LOW AND THE KICKS ARE DENSE; THE LOW END IS MASKING ITSELF.");
            if (FindDrumHitToRemove(out var removeTrack, out var removeStep))
                comment.advice = SettingsText(
                    $"先删掉{ArrangementStepLabel(removeStep)}的 1 颗 {ArrangementTrackName(removeTrack)}。",
                    $"REMOVE ONE {ArrangementTrackName(removeTrack).ToUpperInvariant()} AT {ArrangementStepLabel(removeStep)}.");
            return comment;
        }

        var aligned = step >= 0 && pattern[0, step];
        SetArrangementResponse("BEAT RESPONSE",
            aligned ? "↑ LOCKED" : "↑ BALANCE",
            aligned ? "KICK SUPPORTS THE NOTE" : "BEAT LEAVES ROOM",
            1);
        comment.comment = aligned
            ? SettingsText("这个音符和 Kick 落在一起，旋律有了清楚的起点。",
                "THIS NOTE LANDS WITH THE KICK, SO THE PHRASE HAS A CLEAR START.")
            : SettingsText("旋律和鼓点没有互相遮住，两个部分开始形成对话。",
                "THE MELODY AND DRUMS LEAVE ROOM FOR EACH OTHER.");
        comment.advice = SettingsText("先播放完整一圈，再决定下一处修改。",
            "PLAY A FULL LOOP BEFORE MAKING THE NEXT CHANGE.");
        return comment;
    }

    private void OnBeatPatternEdited(int track = -1, int step = -1,
        bool added = false)
    {
        if (beatboxMode) return;
        arrangementEditCount++;
        var result = AnalyzeBeat();
        var melody = AnalyzeMelody();
        var comment = BuildBeatToMelodyFeedback(track, step, added,
            result, melody);
        SetBeatBossFeedback($"{comment.comment}\n{comment.advice}");
    }

    private void OnMelodyPatternEdited(int step, int pitch, bool removed)
    {
        if (beatboxMode) return;
        arrangementEditCount++;
        var beat = AnalyzeBeat();
        var melody = AnalyzeMelody();
        var comment = BuildMelodyToBeatFeedback(step, pitch, removed,
            beat, melody);
        SetBeatBossFeedback($"{comment.comment}\n{comment.advice}");
    }

    private void SetBeatBossFeedback(string feedback)
    {
        if (string.IsNullOrWhiteSpace(feedback) || feedback == beatBossFeedback)
            return;
        beatBossFeedback = feedback;
        beatBossFeedbackChangedAt = Time.unscaledTime;
    }

    private string VisibleBeatBossFeedback()
    {
        var elapsed = Mathf.Max(0f, Time.unscaledTime - beatBossFeedbackChangedAt);
        var visibleCharacters = Mathf.Clamp(
            Mathf.FloorToInt(elapsed * 34f), 0, beatBossFeedback.Length);
        return beatBossFeedback.Substring(0, visibleCharacters);
    }

    private string BuildOpeningBeatGuidance()
    {
        if (freeSessionMode)
            return SettingsText(
                "今天没任务，先别想风格。敲一个自己会点头的循环，顺了再按 RECORD DRUMS。",
                "NO BRIEF TODAY. FIND A LOOP THAT MAKES YOU NOD, THEN PRESS RECORD DRUMS.");

        var bpm = beatBpms[Mathf.Clamp(beatIndex, 0, beatBpms.Length - 1)];
        switch (Mathf.Clamp(briefIndex, 0, briefTitles.Length - 1))
        {
            case 0:
                return SettingsText(
                    $"《Still Alive》要让人听见我们还没倒。适合 {bpm} BPM 的 Boom Bap：Kick 留空，Snare 放稳，Hi-Hat 别太满。\n" +
                    "先敲一圈找感觉，顺了再按 RECORD DRUMS。",
                    $"STILL ALIVE NEEDS GRIT, NOT NOISE. TRY {bpm} BPM BOOM BAP: SPARSE KICKS, FIRM SNARES, LIGHT HATS.\n" +
                    "PLAY A BAR; WHEN IT FEELS RIGHT, PRESS RECORD DRUMS.");
            case 1:
                return SettingsText(
                    $"这首情绪来得快，鼓别跟着乱。{bpm} BPM PluggnB：Kick 少而准，Snare 干净，Hi-Hat 留呼吸。\n" +
                    "先找到那种心跳，再录进来。",
                    $"THE FEELINGS MOVE FAST; THE DRUMS DON'T HAVE TO. {bpm} BPM PLUGGNB: SPARSE KICKS, CLEAN SNARES, AIRY HATS.\n" +
                    "FIND THE HEARTBEAT, THEN RECORD IT.");
            case 2:
                return SettingsText(
                    $"街区宣言得让三个人像一整条街。{bpm} BPM Trap：Kick 压重心，Snare 要硬，Hi-Hat 往前推。\n" +
                    "先敲出气势，再录。",
                    $"MAKE THREE PEOPLE SOUND LIKE A WHOLE BLOCK. {bpm} BPM TRAP: HEAVY KICKS, HARD SNARES, HATS PUSHING FORWARD.\n" +
                    "BUILD THE ATTITUDE, THEN RECORD.");
            case 3:
                return SettingsText(
                    $"成功宣言要往前冲，但不能站不稳。{bpm} BPM Trap：Kick 清楚，Snare 有落点，Hat 别抢拍。\n" +
                    "先敲一个能上台的循环。",
                    $"A VICTORY SPEECH SHOULD PUSH, NOT RUSH. {bpm} BPM TRAP: CLEAR KICKS, LANDED SNARES, CONTROLLED HATS.\n" +
                    "BUILD A LOOP THAT CAN HOLD A STAGE.");
            case 4:
                return SettingsText(
                    $"讲老朋友，别把回忆做成口号。{bpm} BPM Boom Bap：Kick 松一点，Snare 稳一点，给歌词留位置。\n" +
                    "敲一圈，像在讲故事了再录。",
                    $"THIS IS ABOUT AN OLD FRIEND, NOT A SLOGAN. {bpm} BPM BOOM BAP: LOOSE KICKS, STEADY SNARES, ROOM FOR WORDS.\n" +
                    "RECORD WHEN THE LOOP STARTS TELLING A STORY.");
            case 5:
                return SettingsText(
                    $"有些话不能直接跟妈妈说，鼓也别太凶。{bpm} BPM PluggnB：Kick 压低，Snare 收住，Hi-Hat 少一点。\n" +
                    "先找情绪，别急着填满。",
                    $"THESE WORDS ARE HARD TO SAY, SO KEEP THE DRUMS GENTLE. {bpm} BPM PLUGGNB: LOW KICKS, HELD SNARES, FEWER HATS.\n" +
                    "FIND THE FEELING; DON'T FILL EVERY SPACE.");
            case 6:
                return SettingsText(
                    $"题目越荒唐，Beat 越要认真。{bpm} BPM Boom Bap：Kick 简单，Snare 准，Hi-Hat 别抢台词。\n" +
                    "先敲一个一本正经的循环。",
                    $"THE WEIRDER THE BRIEF, THE STRAIGHTER THE BEAT. {bpm} BPM BOOM BAP: SIMPLE KICKS, PRECISE SNARES, QUIET HATS.\n" +
                    "BUILD A DEAD-SERIOUS LOOP.");
            case 7:
                return SettingsText(
                    $"小人物史诗别做得太满。{bpm} BPM Boom Bap 要像旧唱片一样松，Snare 一格格把画面往前推。\n" +
                    "敲出夜里的脚步，再录。",
                    $"A SMALL EPIC NEEDS SPACE. KEEP {bpm} BPM BOOM BAP LOOSE LIKE AN OLD RECORD, WITH THE SNARE MOVING EACH SCENE.\n" +
                    "FIND THE NIGHT FOOTSTEPS, THEN RECORD.");
            case 8:
                return SettingsText(
                    $"跟早晨吵架可以烦躁，但得有规律。{bpm} BPM Trap：Kick 突然，Snare 像闹钟，Hi-Hat 制造紧张。\n" +
                    "先发一次脾气，再录下来。",
                    $"A FIGHT WITH MORNING SHOULD FEEL ANGRY BUT CONTROLLED. {bpm} BPM TRAP: SUDDEN KICKS, ALARM SNARES, RESTLESS HATS.\n" +
                    "THROW THE TANTRUM, THEN RECORD.");
            default:
                return SettingsText(
                    $"预算不够，鼓点就靠自信。{bpm} BPM Trap：少几颗 Kick，Snare 做大，Hi-Hat 只留最抓耳的变化。\n" +
                    "先敲出排场，顺了再录。",
                    $"THE BUDGET IS CHEAP, SO THE DRUMS NEED CONFIDENCE. {bpm} BPM TRAP: FEWER KICKS, A BIG SNARE, ONE MEMORABLE HAT CHANGE.\n" +
                    "FIND THE FLEX, THEN RECORD.");
        }
    }

    private void DrawBeatBossHeader()
    {
        // Keep the metal header visible. The previous full-width black overlay
        // made the boss strip look pasted on top of the machine and also left
        // a large empty block whenever the intro comic portrait failed to crop.
        // The strip is intentionally taller than the first pass and gives the
        // portrait a square frame. The old 184x87 image slot stretched the
        // boss horizontally and left the actual feedback feeling cramped.
        var portrait = BeatPlateRect(86f, 96f, 148f, 134f);
        var feedback = BeatPlateRect(242f, 96f, 746f, 134f);
        var bpm = BeatPlateRect(996f, 96f, 260f, 134f);
        var patternReadout = BeatPlateRect(1264f, 96f, 308f, 134f);

        DrawBeatBossModule(portrait, beatboxMode ? beatRose : beatIce);
        DrawBeatBossModule(feedback, beatIce);
        DrawBeatBossModule(bpm, beatLavender);
        DrawBeatBossModule(patternReadout,
            producerCollabActive ? acid : beatLavender);

        var portraitSize = Mathf.Min(portrait.width - 14f,
            portrait.height - 31f);
        var portraitImage = new Rect(
            portrait.center.x - portraitSize * .5f,
            portrait.y + 24f,
            portraitSize,
            portraitSize);
        DrawBeatBossPortrait(portraitImage);
        GUI.color = beatboxMode ? beatRose : beatIce;
        GUI.Label(new Rect(portrait.x + 8f, portrait.y + 2f,
            portrait.width - 16f, 18f), "BOSS // LIVE",
            beatHardwareSmallLabelStyle);

        GUI.color = new Color(.92f, .88f, .95f);
        GUI.Label(new Rect(feedback.x + 14f, feedback.y + 7f,
            feedback.width - 150f, 20f), "UNDERGO // BEAT LAB",
            beatHardwareSmallLabelStyle);
        if (beatboxMode)
        {
            DrawBeatRecordingInput(new Rect(feedback.xMax - 178f,
                feedback.y + 4f, 166f, 22f));
        }
        else if (beatEvents.Count >= 3)
        {
            GUI.color = beatRose;
            GUI.Label(new Rect(feedback.xMax - 126f, feedback.y + 5f,
                114f, 20f), $"POCKET {Mathf.RoundToInt(beatBossPocket * 100f):00}%",
                beatHardwareSmallLabelStyle);
        }
        var feedbackStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 4, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(feedback.x + 14f, feedback.y + 31f,
            feedback.width - 28f, feedback.height - 38f),
            VisibleBeatBossFeedback(), feedbackStyle);

        DrawBeatHeaderBpmControl(bpm);

        var responseColor = arrangementResponseDirection > 0 ? acid :
            arrangementResponseDirection < 0 ? beatRose : beatLavender;
        var responseHeaderStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var responseDeltaStyle = new GUIStyle(responseHeaderStyle)
        {
            fontSize = 13
        };
        var responseDetailStyle = new GUIStyle(responseHeaderStyle)
        {
            fontSize = 9,
            wordWrap = true,
            clipping = TextClipping.Clip
        };
        DrawPinnedLabel(new Rect(patternReadout.x + 8f,
                patternReadout.y + 4f, patternReadout.width - 16f, 17f),
            arrangementResponseHeader, responseHeaderStyle,
            new Color(.72f, .72f, .80f));
        GUI.color = new Color(responseColor.r, responseColor.g,
            responseColor.b, .40f);
        GUI.DrawTexture(new Rect(patternReadout.x + 12f,
            patternReadout.y + 24f, patternReadout.width - 24f, 1f),
            whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(patternReadout.x + 8f,
                patternReadout.y + 29f, patternReadout.width - 16f, 21f),
            arrangementResponseDelta, responseDeltaStyle, responseColor);
        DrawPinnedLabel(new Rect(patternReadout.x + 10f,
                patternReadout.y + 54f, patternReadout.width - 20f,
                patternReadout.height - 59f), arrangementResponseDetail,
            responseDetailStyle, new Color(.78f, .80f, .87f));
        if (producerCollabActive)
            DrawPinnedLabel(new Rect(patternReadout.xMax - 48f,
                    patternReadout.y + 3f, 40f, 14f), "LOCK",
                responseHeaderStyle, acid);
        GUI.color = Color.white;
    }

    private void DrawBeatBossModule(Rect rect, Color accent)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.018f, .020f, .038f, .96f);
        GUI.DrawTexture(rect, whiteTexture);

        GUI.color = new Color(.30f, .24f, .38f, .82f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 1f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), whiteTexture);

        GUI.color = new Color(accent.r, accent.g, accent.b, .92f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, 2f), whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .13f);
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 8f,
            2f, rect.height - 16f), whiteTexture);

        GUI.color = new Color(1f, 1f, 1f, .025f);
        for (var y = rect.y + 24f; y < rect.yMax - 3f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 10f, y,
                rect.width - 20f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatBossPortrait(Rect destination)
    {
        // Publisher zero is the UNDERGO boss in the phone contacts. Use the
        // exact same sprite here so the mentor has one identity everywhere.
        if (contactAvatars != null)
        {
            GUI.color = new Color(.11f, .055f, .14f, 1f);
            GUI.DrawTexture(new Rect(destination.x - 2f,
                destination.y - 2f, destination.width + 4f,
                destination.height + 4f), whiteTexture);
            DrawContactAvatar(destination, 0, true);
            return;
        }

        // Keep the existing art as a migration fallback if the phone atlas is
        // still being imported by Unity.
        if (lyricPhraseRushPlateTexture != null)
        {
            DrawTopLeftTextureCrop(destination, lyricPhraseRushPlateTexture,
                new Rect(66f, 28f, 194f, 154f));
            return;
        }

        if (openingComicPanels[2] != null)
        {
            DrawTopLeftTextureCrop(destination, openingComicPanels[2],
                new Rect(92f, 138f, 650f, 500f));
            return;
        }

        GUI.color = new Color(.045f, .030f, .065f, 1f);
        GUI.DrawTexture(destination, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(destination, "BOSS", phoneNavStyle);
        GUI.color = Color.white;
    }

    private static void DrawTopLeftTextureCrop(Rect destination,
        Texture2D texture, Rect sourcePixels)
    {
        var uv = new Rect(
            sourcePixels.x / texture.width,
            1f - (sourcePixels.y + sourcePixels.height) / texture.height,
            sourcePixels.width / texture.width,
            sourcePixels.height / texture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, texture, uv, true);
    }

    private void DrawBeatRecordingInput(Rect rect)
    {
        var labelWidth = 64f;
        GUI.color = beatRose;
        GUI.Label(new Rect(rect.x, rect.y, labelWidth, rect.height),
            $"REC {beatEvents.Count:000}", beatHardwareSmallLabelStyle);

        const int segmentCount = 8;
        const float gap = 2f;
        var meterX = rect.x + labelWidth;
        var segmentWidth = (rect.xMax - meterX - gap * (segmentCount - 1)) /
                           segmentCount;
        var activeSegments = Mathf.CeilToInt(beatPadInputLevel * segmentCount);
        for (var index = 0; index < segmentCount; index++)
        {
            var active = index < activeSegments;
            GUI.color = active
                ? (index >= 6 ? beatRose : beatIce)
                : new Color(.18f, .13f, .24f, .72f);
            GUI.DrawTexture(new Rect(meterX + index * (segmentWidth + gap),
                rect.y + 6f, segmentWidth, 10f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawBeatHeaderBpmControl(Rect rect)
    {
        var minus = new Rect(rect.x + 10f, rect.y + 23f, 42f, rect.height - 46f);
        var plus = new Rect(rect.xMax - 52f, rect.y + 23f, 42f, rect.height - 46f);
        var value = new Rect(minus.xMax + 5f, rect.y + 23f,
            plus.x - minus.xMax - 10f, rect.height - 40f);
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !beatboxMode;
        if (DrawBeatHeaderStepButton(minus, "-"))
            ChangeBeatBpm(-5);
        if (DrawBeatHeaderStepButton(plus, "+"))
            ChangeBeatBpm(5);
        GUI.enabled = wasEnabled;

        GUI.color = beatLavender;
        GUI.Label(value, $"{beatBpms[beatIndex]} BPM", phoneNavStyle);
        GUI.color = Color.white;
    }

    private bool DrawBeatHeaderStepButton(Rect rect, string label)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width,
            rect.height - (pressed ? 2f : 0f));

        GUI.color = new Color(.008f, .006f, .018f, 1f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 5f,
            drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.18f, .15f, .28f, 1f)
            : new Color(.065f, .052f, .115f, 1f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = hovered ? beatIce : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f,
            drawn.width - 4f, 3f), whiteTexture);

        var glyphStyle = new GUIStyle(beatButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18
        };
        GUI.color = interactive ? Color.white : new Color(.38f, .37f, .42f);
        GUI.Label(drawn, label, glyphStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void ChangeBeatBpm(int delta)
    {
        var next = Mathf.Clamp(beatBpms[beatIndex] + delta, 60, 200);
        if (next == beatBpms[beatIndex]) return;
        beatBpms[beatIndex] = next;
        beatPadBpm = next;
        RebuildBeat();
        SetBeatBossFeedback(SettingsText(
            $"好，{next} BPM。现在听听鼓点是更从容，还是更着急。",
            $"{next} BPM. NOW LISTEN: DOES THE GROOVE BREATHE, OR DOES IT RUSH?"));
        status = $"TEMPO · {next} BPM";
    }

    private void DrawBeatPadButton()
    {
        // The physical RECORD DRUMS key is baked into BeatHardwarePlateBaked.
        // Runtime drawing is limited to interaction/recording feedback so the
        // control remains part of the machine instead of looking like an overlay.
        var rect = BeatPlateRect(208f, 784f, 156f, 138f);
        var face = BeatPlateRect(226f, 806f, 126f, 82f);
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if (studioLampGlowTexture != null && (hovered || beatboxMode))
        {
            GUI.color = new Color(1f, .08f, .20f, hovered ? .18f : .12f);
            GUI.DrawTexture(new Rect(face.x - 5f, face.y - 4f,
                face.width + 10f, face.height + 8f), studioLampGlowTexture);
        }
        if (hovered && !beatboxMode)
        {
            GUI.color = new Color(1f, .34f, .42f, .55f);
            GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f,
                face.width - 4f, 2f), whiteTexture);
        }
        if (beatboxMode)
        {
            var drawnFace = new Rect(face.x, face.y + (pressed ? 2f : 0f),
                face.width, face.height - (pressed ? 2f : 0f));
            GUI.color = new Color(.62f, .025f, .085f, .92f);
            GUI.DrawTexture(drawnFace, whiteTexture);
            var inputPulse = Mathf.Lerp(.55f, 1f, beatPadInputLevel);
            GUI.color = new Color(1f, .35f, .42f, inputPulse);
            GUI.DrawTexture(new Rect(drawnFace.x + 2f, drawnFace.y + 2f,
                drawnFace.width - 4f, 2f), whiteTexture);
            var lampSize = 8f + beatPadInputLevel * 3f;
            GUI.DrawTexture(new Rect(drawnFace.x + 10f - beatPadInputLevel * 1.5f,
                drawnFace.center.y - lampSize * .5f, lampSize, lampSize), whiteTexture);
            var recordingLabelStyle = new GUIStyle(beatButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            GUI.color = Color.white;
            GUI.Label(new Rect(drawnFace.x + 20f, drawnFace.y,
                drawnFace.width - 24f, drawnFace.height), "STOP\nDRUMS",
                recordingLabelStyle);
        }
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        if (GUI.Button(rect, new GUIContent("", SettingsText(
                beatboxMode ? "停止录制并写入 16 格" : "录制键盘鼓点并写入 16 格",
                beatboxMode ? "Stop and write to 16 steps" : "Record drums to 16 steps")),
                GUIStyle.none))
        {
            if (beatboxMode) StopBeatboxRecording();
            else StartBeatboxRecording();
        }
    }
}
