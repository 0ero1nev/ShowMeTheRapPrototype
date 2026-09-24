using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    private const float KickOutputGain = 1.55f;

    private struct BeatEvent
    {
        public int track; // 0=kick 1=snare 2=hat
        public float time;
        public int absoluteStep;
    }

    private struct MelodyPadEvent
    {
        public int pitch; // 0=deep ... 4=airy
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

    private sealed class BossBeatReactionRequest
    {
        public string source = "";
        public string action = "";
        public string primaryFeature = "";
        public string category = "";
        public string focus = "";
        public string facts = "";
        public string reason = "";
        public string fallback = "";
        public string jokeKey = "";
        public string requiredTerm = "";
        public string requiredTerm2 = "";
        public bool counterpartRequired = true;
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
    private bool beatBossMelodyWaitMentioned;
    private int arrangementResponseDirection;
    private string arrangementResponseHeader = "BEAT ↔ MELODY";
    private string arrangementResponseDelta = "— LISTENING";
    private string arrangementResponseDetail = "EDIT EITHER SIDE";
    private string beatBossFeedback =
        "先听听这首歌要往哪里走。别急着填满，先找到节奏的重心。";
    private int beatBossReactionGeneration;
    private UnityWebRequest beatBossActiveRequest;
    private string beatBossAiTrace = "BOSS // IDLE";
    private readonly Queue<string> recentBeatBossResponses =
        new Queue<string>();
    private readonly Queue<string> recentBeatBossJokeKeys =
        new Queue<string>();
    private string beatHeaderBpmInput = "";
    private int beatHeaderBpmInputBeatIndex = -1;
    private bool beatHeaderBpmInputFocused;
    private const int RecentBeatBossResponseLimit = 5;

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
    private bool melodyPadMode;
    private float melodyPadStartTime;
    private int melodyPadBpm = 90;
    private int melodyPadRecordedStepCount;
    private readonly List<MelodyPadEvent> melodyPadEvents =
        new List<MelodyPadEvent>();
    private readonly int[] melodyPadHandledFrame = { -1, -1, -1, -1, -1 };
    private bool beatVolumeInputFocused;
    private AudioClip[] melodyPadPreviewClips;
    private int melodyPadPreviewStyle = -1;
    private int melodyPadPreviewInstrument = -1;
    private float melodyPadInputLevel;
    private int melodyPadPreviewHitCount;
    private const float BeatDrumCutInHoldSeconds = 3f;
    private const float BeatDrumCutInFadeSeconds = .36f;
    private const float BeatDrumImpactSeconds = .30f;
    private float beatDrumCutInShownAt = float.NegativeInfinity;
    private float beatDrumCutInLastHitAt = float.NegativeInfinity;
    private int beatDrumCutInLastTrack = -1;
    private readonly float[] beatDrumImpactStartedAt =
        { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
    private const float BeatMelodyCutInHoldSeconds = 2.4f;
    private const float BeatMelodyCutInFadeSeconds = .32f;
    private const float BeatMelodyImpactSeconds = .34f;
    private float beatMelodyCutInShownAt = float.NegativeInfinity;
    private float beatMelodyCutInLastHitAt = float.NegativeInfinity;
    private int beatMelodyCutInLastPitch = -1;
    private readonly float[] beatMelodyImpactStartedAt =
    {
        float.NegativeInfinity, float.NegativeInfinity,
        float.NegativeInfinity, float.NegativeInfinity,
        float.NegativeInfinity
    };

    private void StartBeatboxRecording()
    {
        if (BackboardBeatArrangementLocked) return;
        if (melodyPadMode) StopMelodyPadRecording();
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
        CompleteBeatRecordingGuide();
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
        SyncMelodyAttributeScores();
        beatSource.time = 0f;
        beatSource.Play();

        var result = AnalyzeBeat();
        RequestBeatBossPatternReaction(-1, -1, true,
            "RECORDED 16-STEP LOOP");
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
        CompleteBeatStopRecordingGuide();
    }

    private void UpdateBeatPad()
    {
        beatPadInputLevel = Mathf.MoveTowards(beatPadInputLevel, 0f,
            Time.unscaledDeltaTime * 2.8f);
        melodyPadInputLevel = Mathf.MoveTowards(melodyPadInputLevel, 0f,
            Time.unscaledDeltaTime * 3.2f);
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            BackboardBeatArrangementLocked ||
            settingsOpen || customMelodyRecorderOpen)
            return;
        HandleBeatPadKey(KeyCode.J, 0);
        HandleBeatPadKey(KeyCode.K, 1);
        HandleBeatPadKey(KeyCode.L, 2);
        // Buttons and knob controls can leave an IMGUI keyboard-control id
        // behind after the player clicks them. That focus is not text entry
        // and must not silence the performance keys. Reserve 1-5 while the
        // player is editing either a track volume or the header BPM value.
        if (!BeatNumberInputFocused())
        {
            HandleMelodyPadKey(KeyCode.Alpha1, KeyCode.Keypad1, 0);
            HandleMelodyPadKey(KeyCode.Alpha2, KeyCode.Keypad2, 1);
            HandleMelodyPadKey(KeyCode.Alpha3, KeyCode.Keypad3, 2);
            HandleMelodyPadKey(KeyCode.Alpha4, KeyCode.Keypad4, 3);
            HandleMelodyPadKey(KeyCode.Alpha5, KeyCode.Keypad5, 4);
        }
        if (beatboxMode)
            beatPadRecordedStepCount = Mathf.Max(beatPadRecordedStepCount,
                CurrentBeatboxAbsoluteStep() + 1);
        if (melodyPadMode)
            melodyPadRecordedStepCount = Mathf.Max(melodyPadRecordedStepCount,
                CurrentMelodyPadAbsoluteStep() + 1);
    }

    private void HandleBeatPadKey(KeyCode key, int track)
    {
        if (!Input.GetKeyDown(key)) return;
        TriggerBeatPad(track);
    }

    private void HandleMelodyPadKey(KeyCode mainKey, KeyCode keypadKey,
        int pitch)
    {
        if (!Input.GetKeyDown(mainKey) && !Input.GetKeyDown(keypadKey)) return;
        TriggerMelodyPad(pitch);
    }

    private void HandleBeatPadGuiInput()
    {
        // GUI.GetNameOfFocusedControl may only be queried during OnGUI. Cache
        // it here for UpdateBeatPad, which runs before the next IMGUI pass.
        var focusedControl = GUI.GetNameOfFocusedControl();
        beatVolumeInputFocused = !string.IsNullOrEmpty(focusedControl) &&
                                 focusedControl.StartsWith(
                                     "TrackVolumeInput",
                                     StringComparison.Ordinal);
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            BackboardBeatArrangementLocked ||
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
        var pitch = Event.current.keyCode == KeyCode.Alpha1 ||
                    Event.current.keyCode == KeyCode.Keypad1 || typed == '1' ? 0 :
            Event.current.keyCode == KeyCode.Alpha2 ||
            Event.current.keyCode == KeyCode.Keypad2 || typed == '2' ? 1 :
            Event.current.keyCode == KeyCode.Alpha3 ||
            Event.current.keyCode == KeyCode.Keypad3 || typed == '3' ? 2 :
            Event.current.keyCode == KeyCode.Alpha4 ||
            Event.current.keyCode == KeyCode.Keypad4 || typed == '4' ? 3 :
            Event.current.keyCode == KeyCode.Alpha5 ||
            Event.current.keyCode == KeyCode.Keypad5 || typed == '5' ? 4 : -1;
        if (track < 0 && pitch < 0) return;
        if (track >= 0)
            TriggerBeatPad(track);
        else if (!BeatNumberInputFocused())
            TriggerMelodyPad(pitch);
        else
            return;

        // Input.GetKeyDown is normally the first path.  This IMGUI fallback is
        // required for number-row input on some macOS keyboard/IME layouts.
        // TriggerBeatPad/TriggerMelodyPad de-duplicate the two callbacks in the
        // same frame, so a physical press still produces exactly one note.
        Event.current.Use();
    }

    private bool BeatVolumeInputFocused()
    {
        return beatVolumeInputFocused;
    }

    private bool BeatNumberInputFocused()
    {
        return BeatVolumeInputFocused() || beatHeaderBpmInputFocused;
    }

    private void StartMelodyPadRecording()
    {
        if (BackboardBeatArrangementLocked) return;
        if (beatboxMode) StopBeatboxRecording();
        beatSource.Stop();
        beatSource.clip = null;
        committedChordModeData = null;
        ClearRecordedMelodyTrack();
        RebuildBeat();

        melodyPadBpm = Mathf.Clamp(beatBpms[beatIndex], 60, 200);
        melodyPadMode = true;
        melodyPadEvents.Clear();
        melodyPadRecordedStepCount = 0;
        melodyPadInputLevel = 0f;
        melodyPadStartTime = Time.unscaledTime;
        beatSource.time = 0f;
        beatSource.Play();
        SetBeatBossFeedback(SettingsText(
            "鼓点在走。用 1 到 5 弹几个音，别急着填满。",
            "THE DRUMS ARE ROLLING. PLAY NOTES 1 THROUGH 5 AND LEAVE SOME SPACE."));
        SetArrangementResponse("MELODY RECORDING", "● LISTENING",
            "1 DEEP  →  5 AIRY", 0);
        status = SettingsText("● 正在录制旋律", "● RECORDING MELODY");
        CompleteBeatMelodyRecordingGuide();
    }

    private void StopMelodyPadRecording()
    {
        if (!melodyPadMode) return;
        melodyPadRecordedStepCount = Mathf.Max(melodyPadRecordedStepCount,
            CurrentMelodyPadAbsoluteStep() + 1);
        melodyPadMode = false;
        melodyPadInputLevel = 0f;
        beatSource.Stop();

        ConvertMelodyPadEventsToPattern();
        RebuildBeat();
        SyncMelodyAttributeScores();
        beatSource.time = 0f;
        beatSource.Play();

        var firstStep = -1;
        var firstPitch = -1;
        for (var step = 0; step < 16 && firstStep < 0; step++)
        for (var pitch = 0; pitch < 5; pitch++)
        {
            if (melodyLaneLengths[pitch, step] <= 0) continue;
            firstStep = step;
            firstPitch = pitch;
            break;
        }

        if (firstStep >= 0)
        {
            ApplyMelodyAttributeEditFeedback(firstStep, firstPitch);
            RequestBeatBossMelodyReaction(firstStep, firstPitch, false);
        }
        else
        {
            SetBeatBossFeedback(SettingsText(
                "我没听见能留下来的音。再录一次，至少给我一个开头。",
                "NOTHING LANDED IN THE LOOP. RECORD AGAIN AND GIVE ME AT LEAST AN OPENING NOTE."));
            SetArrangementResponse("MELODY RECORDING", "— EMPTY",
                "TRY 1 THROUGH 5 AGAIN", -1);
        }

        status = SettingsText(
            $"旋律已写入 16 格 · 录到 {melodyPadEvents.Count} 个音",
            $"MELODY WRITTEN TO 16 STEPS · {melodyPadEvents.Count} NOTES RECORDED");
        CompleteBeatMelodyStopRecordingGuide();
    }

    private void ClearRecordedMelodyTrack()
    {
        for (var step = 0; step < 16; step++)
        {
            pattern[3, step] = false;
            melodyPitches[step] = -1;
            melodyLengths[step] = 0;
            melodyOctaveOffsets[step] = 0;
            melodyVelocities[step] = 1f;
            for (var pitch = 0; pitch < 5; pitch++)
                melodyLaneLengths[pitch, step] = 0;
        }
    }

    private int CurrentMelodyPadAbsoluteStep()
    {
        var secondsPerStep = 60f / Mathf.Max(1f, melodyPadBpm) / 4f;
        return Mathf.Max(0, Mathf.RoundToInt(
            (Time.unscaledTime - melodyPadStartTime) / secondsPerStep));
    }

    private void TriggerMelodyPad(int pitch)
    {
        if (pitch < 0 || pitch >= melodyPadHandledFrame.Length ||
            melodyPadHandledFrame[pitch] == Time.frameCount)
            return;
        melodyPadHandledFrame[pitch] = Time.frameCount;

        AcknowledgeBeatKeyboardGuide();
        TriggerBeatMelodyCutIn(pitch);
        PlayMelodyPadOneShot(pitch);
        CompleteBeatMelodyGuide();
        melodyFeedbackPitch = pitch;
        melodyNoteFlashUntil = Time.unscaledTime + .16f;
        melodyPadInputLevel = .42f + pitch * .13f;

        if (!melodyPadMode)
        {
            melodyPadPreviewHitCount++;
            if (melodyPadPreviewHitCount == 1)
                SetBeatBossFeedback(SettingsText(
                    "对。1 最低，5 最高。先找几个顺耳的音。",
                    "RIGHT. 1 IS THE LOWEST AND 5 IS THE HIGHEST. FIND A FEW NOTES THAT FEEL GOOD."));
            else if (melodyPadPreviewHitCount == 4)
                SetBeatBossFeedback(SettingsText(
                    "有方向了就按 RECORD MELODY，我会把你弹的整理进 16 格。",
                    "WHEN YOU HAVE A DIRECTION, PRESS RECORD MELODY. I'LL FIT YOUR PERFORMANCE INTO 16 STEPS."));
            return;
        }

        var absoluteStep = ResolveMelodyPadRecordedStep(pitch,
            CurrentMelodyPadAbsoluteStep());
        melodyPadEvents.Add(new MelodyPadEvent
        {
            pitch = pitch,
            time = Time.unscaledTime - melodyPadStartTime,
            absoluteStep = absoluteStep
        });
        melodyPadRecordedStepCount = Mathf.Max(melodyPadRecordedStepCount,
            absoluteStep + 1);
        var previewStep = absoluteStep % 16;
        melodyLaneLengths[pitch, previewStep] = RecordedMelodyLengthSteps();
        RefreshPrimaryMelodyNote(previewStep, pitch);
        melodyFeedbackStep = previewStep;
        tutorialMelodyAdded = true;
    }

    private void TriggerBeatMelodyCutIn(int pitch)
    {
        var now = Time.unscaledTime;
        if (now - beatMelodyCutInLastHitAt >=
            BeatMelodyCutInHoldSeconds + BeatMelodyCutInFadeSeconds)
            beatMelodyCutInShownAt = now;
        beatMelodyCutInLastHitAt = now;
        beatMelodyCutInLastPitch = Mathf.Clamp(pitch, 0, 4);
        beatMelodyImpactStartedAt[beatMelodyCutInLastPitch] = now;
    }

    private int ResolveMelodyPadRecordedStep(int pitch, int requestedStep)
    {
        var resolved = Mathf.Max(0, requestedStep);
        while (MelodyPadPitchAlreadyRecordedAt(pitch, resolved)) resolved++;
        return resolved;
    }

    private bool MelodyPadPitchAlreadyRecordedAt(int pitch, int absoluteStep)
    {
        for (var index = melodyPadEvents.Count - 1; index >= 0; index--)
        {
            var note = melodyPadEvents[index];
            if (note.pitch == pitch && note.absoluteStep == absoluteStep)
                return true;
        }
        return false;
    }

    private void ConvertMelodyPadEventsToPattern()
    {
        ClearRecordedMelodyTrack();
        if (melodyPadEvents.Count == 0) return;

        var barCount = Mathf.Max(1,
            Mathf.CeilToInt(Mathf.Max(1, melodyPadRecordedStepCount) / 16f));
        var selectedBar = 0;
        var selectedScore = float.NegativeInfinity;
        for (var bar = 0; bar < barCount; bar++)
        {
            var count = 0;
            var support = 0;
            foreach (var note in melodyPadEvents)
            {
                if (note.absoluteStep / 16 != bar) continue;
                count++;
                var localStep = note.absoluteStep % 16;
                foreach (var other in melodyPadEvents)
                {
                    if (other.absoluteStep / 16 == bar ||
                        other.pitch != note.pitch) continue;
                    var otherStep = other.absoluteStep % 16;
                    if (Mathf.Abs(otherStep - localStep) <= 1)
                    {
                        support++;
                        break;
                    }
                }
            }
            if (count == 0) continue;
            var score = count * 10f + support * 3f + bar * .01f;
            if (score <= selectedScore) continue;
            selectedScore = score;
            selectedBar = bar;
        }

        var firstRecordedStep = 16;
        foreach (var note in melodyPadEvents)
        {
            if (note.absoluteStep / 16 != selectedBar) continue;
            firstRecordedStep = Mathf.Min(firstRecordedStep,
                note.absoluteStep % 16);
        }
        if (firstRecordedStep >= 16) return;

        foreach (var note in melodyPadEvents)
        {
            if (note.absoluteStep / 16 != selectedBar) continue;
            // Align the first performed note to the loop downbeat while
            // preserving every following interval from the performance.
            var step = note.absoluteStep % 16 - firstRecordedStep;
            var pitch = Mathf.Clamp(note.pitch, 0, 4);
            melodyLaneLengths[pitch, step] = Mathf.Max(
                melodyLaneLengths[pitch, step], RecordedMelodyLengthSteps());
        }
        for (var step = 0; step < 16; step++)
            RefreshPrimaryMelodyNote(step);
    }

    private int RecordedMelodyLengthSteps()
    {
        // Keyboard preview clips have a natural tail of roughly half a second.
        // One grid cell is only 0.1-0.17s at the available tempos, so a single
        // cell made the converted performance sound clipped. Airy/sample-based
        // instruments need one extra cell to preserve their slower release.
        return melodyInstrument == 2 || melodyInstrument == 4 ||
               melodyInstrument == OiiaCatMelodyInstrument ||
               melodyInstrument == TinyBellMelodyInstrument ||
               melodyInstrument == CutestBellMelodyInstrument ||
               melodyInstrument == Startup1995BellMelodyInstrument ||
               melodyInstrument == FahMelodyInstrument ||
               IsCustomMelodyInstrument(melodyInstrument)
            ? 4
            : 3;
    }

    private void PlayMelodyPadOneShot(int pitch)
    {
        if (melodyPadSource == null)
        {
            melodyPadSource = CreatePillMusicAudioSource(
                "Music · Melody Preview", PillAudioRole.Instrument);
            melodyPadSource.playOnAwake = false;
        }
        melodyPadSource.enabled = true;
        melodyPadSource.mute = false;
        melodyPadSource.loop = false;
        melodyPadSource.pitch = 1f;
        // Match the rendered loop's output level. The preview clip already
        // contains the same melody-bus gain and soft clipping as CreateBeat.
        melodyPadSource.volume = beatSource != null ? beatSource.volume : .55f;
        melodyPadSource.spatialBlend = 0f;
        melodyPadSource.priority = 0;
        melodyPadSource.ignoreListenerPause = true;
        AudioListener.pause = false;
        BuildMelodyPadPreviewClips();
        if (melodyPadPreviewClips == null ||
            pitch >= melodyPadPreviewClips.Length ||
            melodyPadPreviewClips[pitch] == null) return;
        melodyPadSource.PlayOneShot(melodyPadPreviewClips[pitch], 1f);
    }

    private void BuildMelodyPadPreviewClips()
    {
        if (MelodyPadPreviewClipsReady() &&
            melodyPadPreviewStyle == beatIndex &&
            melodyPadPreviewInstrument == melodyInstrument) return;
        DisposeMelodyPadPreviewClips();
        melodyPadPreviewClips = new AudioClip[5];
        for (var pitch = 0; pitch < melodyPadPreviewClips.Length; pitch++)
            melodyPadPreviewClips[pitch] = CreateInstrumentPreviewClip(pitch);
        melodyPadPreviewStyle = beatIndex;
        melodyPadPreviewInstrument = melodyInstrument;
    }

    private bool MelodyPadPreviewClipsReady()
    {
        if (melodyPadPreviewClips == null ||
            melodyPadPreviewClips.Length != 5)
            return false;
        for (var pitch = 0; pitch < melodyPadPreviewClips.Length; pitch++)
        {
            var clip = melodyPadPreviewClips[pitch];
            // Runtime-created clips can become destroyed Unity references after
            // a script hot reload while their containing array survives.
            if (clip == null || clip.samples <= 0 || clip.channels <= 0)
                return false;
        }
        return true;
    }

    private void DisposeMelodyPadPreviewClips()
    {
        if (melodyPadPreviewClips != null)
            foreach (var clip in melodyPadPreviewClips)
                if (clip != null) Destroy(clip);
        melodyPadPreviewClips = null;
        melodyPadPreviewStyle = -1;
        melodyPadPreviewInstrument = -1;
    }

    private void TriggerBeatPad(int track)
    {
        if (track < 0 || track >= beatPadHandledFrame.Length ||
            beatPadHandledFrame[track] == Time.frameCount)
            return;
        beatPadHandledFrame[track] = Time.frameCount;

        AcknowledgeBeatKeyboardGuide();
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
                "对，就是这个声音。继续用 J / K / L 随手组合几下，找一个你会点头的顺序。",
                "THAT'S IT. KEEP COMBINING J / K / L UNTIL YOU FIND A PATTERN THAT MAKES YOU NOD."));
        else if (beatPreviewHitCount == 4)
            SetBeatBossFeedback(SettingsText(
                "差不多了。觉得顺了，就按 RECORD DRUMS，把这段录进来。",
                "WHEN IT FEELS RIGHT, PRESS RECORD DRUMS AND CAPTURE IT."));
    }

    private int CurrentBeatboxAbsoluteStep()
    {
        var secondsPerStep = 60f / Mathf.Max(1f, beatPadBpm) / 4f;
        // Quantize to the nearest sixteenth instead of always dragging a hit
        // backward to the previous cell.
        return Mathf.Max(0, Mathf.RoundToInt(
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
                "继续。先打一小节。",
                "KEEP GOING. PLAY THE WHOLE BAR." );
        if (kick == 0)
            return SettingsText(
                "少 Kick。补一颗。",
                "NO KICK YET. ADD ONE.");
        if (snare == 0)
            return SettingsText(
                "少 Snare。补一颗，别跟 Kick 同时下。",
                "NO SNARE YET. ADD ONE AWAY FROM THE KICK.");
        if (hat == 0 && beatEvents.Count >= 7)
            return SettingsText(
                "鼓够了。加一点 Hi-Hat。",
                "THE DRUMS WORK. ADD A LITTLE HI-HAT.");
        if (beatEvents.Count >= 3)
        {
            var last = beatEvents[beatEvents.Count - 1].time;
            var previous = beatEvents[beatEvents.Count - 2].time;
            if (last - previous < .075f)
                return SettingsText(
                    "太挤。下一下晚一点。",
                    "TOO CROWDED. PLAY THE NEXT HIT LATER.");
        }
        if (beatBossPocket >= .78f)
            return SettingsText(
                "这个拍子准。别抢。",
                "THE TIMING IS RIGHT. DON'T RUSH.");
        if (beatBossPocket >= .52f)
            return SettingsText(
                "比刚才好。下一下别追上一下。",
                "BETTER. DON'T CHASE THE PREVIOUS HIT.");
        return SettingsText(
            "拍点还偏。每一下打准。",
            "THE TIMING IS STILL OFF. PLACE EACH HIT CLEANLY.");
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
            padSource = CreatePillMusicAudioSource("Music · Pad Preview",
                PillAudioRole.Instrument);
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
        AlignRecordedDrumsToFirstHit();
        beatboxExtractedHitCount = CountCurrentDrumPatternHits();
        beatboxExtractionAccuracy = best.accuracy;
    }

    private void AlignRecordedDrumsToFirstHit()
    {
        // Button reaction time before the first strike is not musical silence.
        // Match the Melody recorder: put the first performed event on step 1
        // while preserving all following timing intervals and track choices.
        var firstStep = 16;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            if (pattern[track, step])
                firstStep = Mathf.Min(firstStep, step);
        if (firstStep <= 0 || firstStep >= 16) return;

        for (var track = 0; track < 3; track++)
        {
            for (var step = 0; step < 16 - firstStep; step++)
                pattern[track, step] = pattern[track, step + firstStep];
            for (var step = 16 - firstStep; step < 16; step++)
                pattern[track, step] = false;
        }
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

    private MelodyAttributes CalculateMelodyAttributes()
    {
        var noteCount = 0;
        var occupied = new bool[16];
        var pitchCounts = new int[5];
        var minPitch = 4;
        var maxPitch = 0;
        var alignmentTotal = 0f;
        var firstHalfNotes = 0;
        var mirroredHalfNotes = 0;
        var drumEvidence = CollectDrumEvidence();
        for (var pitch = 0; pitch < 5; pitch++)
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;
            noteCount++;
            pitchCounts[pitch]++;
            minPitch = Mathf.Min(minPitch, pitch);
            maxPitch = Mathf.Max(maxPitch, pitch);
            for (var step = start; step < Mathf.Min(16, start + length); step++)
                occupied[step] = true;

            var exactDrum = false;
            var nearbyDrum = false;
            for (var drum = 0; drum < 3; drum++)
            {
                exactDrum |= pattern[drum, start];
                if (start > 0) nearbyDrum |= pattern[drum, start - 1];
                if (start < 15) nearbyDrum |= pattern[drum, start + 1];
            }
            alignmentTotal += exactDrum ? 1f : nearbyDrum ? .35f : 0f;

            if (start < 8)
            {
                firstHalfNotes++;
                if (melodyLaneLengths[pitch, start + 8] == length)
                    mirroredHalfNotes++;
            }
        }

        var occupiedSteps = 0;
        for (var step = 0; step < occupied.Length; step++)
            if (occupied[step]) occupiedSteps++;
        var shares = new float[5];
        for (var pitch = 0; pitch < shares.Length; pitch++)
            shares[pitch] = noteCount > 0
                ? pitchCounts[pitch] / (float)noteCount : 0f;
        var mostUsedPitch = pitchCounts.Length > 0 ? pitchCounts.Max() : 0;
        var repeatedPitchScore = noteCount > 1
            ? (mostUsedPitch - 1f) / (noteCount - 1f) : 0f;
        var mirroredScore = firstHalfNotes > 0
            ? mirroredHalfNotes / (float)firstHalfNotes : 0f;

        return MelodyAttributePolicy.Evaluate(new MelodyAttributeInput
        {
            noteCount = noteCount,
            occupiedSteps = occupiedSteps,
            drumAlignment = noteCount > 0 ? alignmentTotal / noteCount : 0f,
            repetition = Mathf.Max(repeatedPitchScore * .72f, mirroredScore),
            pitchRange = noteCount > 1 ? (maxPitch - minPitch) / 4f : 0f,
            pitchShares = shares,
            hasTimbreAttributes = true,
            timbreAttributes = ActiveMelodyTimbreAttributes(),
            kickHits = drumEvidence.kick,
            snareHits = drumEvidence.snare,
            hatHits = drumEvidence.hat,
            backbeatZonesCovered = drumEvidence.zones,
            dominantTrackShare = drumEvidence.dominantShare,
            snareSpacingStability = drumEvidence.snareStability
        });
    }

    private (int kick, int snare, int hat, int zones, float dominantShare,
        int activeSteps, float snareStability) CollectDrumEvidence()
    {
        int kick = 0, snare = 0, hat = 0, zones = 0, active = 0;
        var zone1 = false;
        var zone2 = false;
        var trackHits = new int[3];
        var snareSteps = new List<int>();
        for (var step = 0; step < 16; step++)
        {
            var anyHit = false;
            for (var track = 0; track < 3; track++)
            {
                if (!pattern[track, step]) continue;
                anyHit = true;
                trackHits[track]++;
                if (track == 0) kick++;
                else if (track == 1)
                {
                    snare++;
                    snareSteps.Add(step);
                    // Backbeat zones: steps 5-8 and 13-16 in UI numbering.
                    if (step >= 4 && step <= 7) zone1 = true;
                    if (step >= 12) zone2 = true;
                }
                else hat++;
            }
            if (anyHit) active++;
        }
        zones = (zone1 ? 1 : 0) + (zone2 ? 1 : 0);
        var total = kick + snare + hat;
        var share = total > 0 ? trackHits.Max() / (float)total : 0f;
        // Snare spacing regularity: the share of consecutive snare gaps
        // sharing the most common interval. A single snare cannot be
        // irregular, so it counts as stable.
        float stability = 1f;
        if (snareSteps.Count > 1)
        {
            var buckets = new Dictionary<int, int>();
            for (var index = 1; index < snareSteps.Count; index++)
            {
                var gap = snareSteps[index] - snareSteps[index - 1];
                buckets.TryGetValue(gap, out var count);
                buckets[gap] = count + 1;
            }
            var mostCommon = buckets.Values.Max();
            stability = mostCommon / (float)(snareSteps.Count - 1);
        }
        return (kick, snare, hat, zones, share, active, stability);
    }

    private SoundTimbreAttributes ActiveMelodyTimbreAttributes()
    {
        var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
        if (customSlot >= 0 && customSlot < customMelodySampleTimbres.Length)
            return customMelodySampleTimbres[customSlot];
        if (melodyInstrument >= 0 &&
            melodyInstrument < melodyInstrumentTimbres.Length)
            return melodyInstrumentTimbres[melodyInstrument];
        return new SoundTimbreAttributes(50, 50, 50, 0);
    }

    private void SyncMelodyAttributeScores()
    {
        var current = CalculateMelodyAttributes();
        melodyGrooveScore = current.groove;
        melodyEmotionScore = current.emotion;
        melodyCatchyScore = current.catchy;
        SyncMelodyCraftScore(current);
        SyncMelodyMaterialVibe(current);
    }

    // Fuse the active timbre's hidden vibe with the live DNA expression
    // gates. This is the editor-side preview of the evidence the saved beat
    // will contribute to BeatVibeResolver.
    private void SyncMelodyMaterialVibe(MelodyAttributes direction)
    {
        var timbre = ActiveMelodyTimbreAttributes();
        melodyMaterialVibeResult = MelodyTimbreVibePolicy.Evaluate(
            timbre.timbreVibe, direction.groove, direction.emotion,
            direction.catchy);
        if (MelodyTimbreVibePolicy.DebugLoggingEnabled)
            Debug.Log(MelodyTimbreVibePolicy.BuildDebugReport(
                timbre.grade, timbre.timbreVibe, direction.groove,
                direction.emotion, direction.catchy,
                melodyMaterialVibeResult, null));
    }

    // Craft shares the grid evidence CalculateMelodyAttributes already
    // walks, but judges completion (how controlled the attempt is) instead
    // of direction (what the melody is). It is editor feedback only: the
    // result never touches musicDNA, ratings, vibes or task gates.
    private void SyncMelodyCraftScore(MelodyAttributes direction)
    {
        var input = CalculateMelodyCraftInput(direction);
        var craft = MelodyCraftPolicy.Evaluate(input);
        melodyCraftResult = craft;
        melodyCraftScore = craft.score;
        if (MelodyCraftPolicy.DebugLoggingEnabled)
            Debug.Log(MelodyCraftPolicy.BuildDebugReport(input, craft,
                direction.groove, direction.emotion, direction.catchy));
    }

    private MelodyCraftInput CalculateMelodyCraftInput(
        MelodyAttributes direction)
    {
        var input = new MelodyCraftInput
        {
            directionGroove = direction.groove,
            directionEmotion = direction.emotion,
            directionCatchy = direction.catchy,
            timbreQuality = ActiveMelodyTimbreAttributes().timbreQuality
        };
        var drumEvidence = CollectDrumEvidence();
        input.kickHits = drumEvidence.kick;
        input.snareHits = drumEvidence.snare;
        input.hatHits = drumEvidence.hat;
        input.backbeatZonesCovered = drumEvidence.zones;
        input.dominantTrackShare = drumEvidence.dominantShare;
        input.drumActiveSteps = drumEvidence.activeSteps;
        input.snareSpacingStability = drumEvidence.snareStability;
        var pitchCounts = new int[5];
        var occupied = new bool[16];
        var minPitch = 4;
        var maxPitch = 0;
        var exactHits = 0;
        var nearHits = 0;
        var offBeats = 0;
        var offBeatOffsetBuckets = new int[16];
        var firstHalfNotes = 0;
        var mirroredHalfNotes = 0;
        var secondHalfNotes = 0;
        var secondHalfMirrored = 0;

        for (var pitch = 0; pitch < 5; pitch++)
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;
            input.noteCount++;
            pitchCounts[pitch]++;
            minPitch = Mathf.Min(minPitch, pitch);
            maxPitch = Mathf.Max(maxPitch, pitch);
            for (var step = start;
                 step < Mathf.Min(16, start + length); step++)
                occupied[step] = true;

            var exact = false;
            var near = false;
            for (var drum = 0; drum < 3; drum++)
            {
                exact |= pattern[drum, start];
                if (start > 0) near |= pattern[drum, start - 1];
                if (start < 15) near |= pattern[drum, start + 1];
            }
            if (exact) exactHits++;
            else if (near) nearHits++;
            else
            {
                offBeats++;
                var nearest = 16;
                for (var step = 0; step < 16; step++)
                {
                    var drumHit = pattern[0, step] || pattern[1, step] ||
                                  pattern[2, step];
                    if (!drumHit) continue;
                    nearest = Mathf.Min(nearest, Mathf.Abs(start - step));
                }
                if (nearest > 0 && nearest < 16)
                    offBeatOffsetBuckets[nearest]++;
            }

            if (start < 8)
            {
                firstHalfNotes++;
                if (melodyLaneLengths[pitch, start + 8] == length)
                    mirroredHalfNotes++;
            }
            else if (start < 16)
            {
                secondHalfNotes++;
                if (melodyLaneLengths[pitch, start - 8] == length)
                    secondHalfMirrored++;
            }
        }

        input.occupiedSteps = 0;
        for (var step = 0; step < occupied.Length; step++)
            if (occupied[step]) input.occupiedSteps++;
        for (var pitch = 0; pitch < 5; pitch++)
            if (pitchCounts[pitch] > 0) input.uniquePitchCount++;
        input.exactHitNotes = exactHits;
        input.nearHitNotes = nearHits;
        input.offBeatNotes = offBeats;
        if (offBeats > 0)
        {
            var mostCommonOffset = 0;
            for (var bucket = 1; bucket < offBeatOffsetBuckets.Length;
                 bucket++)
                mostCommonOffset = Mathf.Max(mostCommonOffset,
                    offBeatOffsetBuckets[bucket]);
            input.offBeatStability = mostCommonOffset / (float)offBeats;
        }
        input.repeatedPitchScore = input.noteCount > 1
            ? (pitchCounts.Max() - 1f) / (input.noteCount - 1f) : 0f;
        input.mirroredScore = firstHalfNotes > 0
            ? mirroredHalfNotes / (float)firstHalfNotes : 0f;
        input.pitchSpan = input.noteCount > 1 ? (maxPitch - minPitch) / 4f
            : 0f;
        input.pitchShares = new float[5];
        for (var pitch = 0; pitch < 5; pitch++)
            input.pitchShares[pitch] = pitchCounts[pitch] /
                (float)Mathf.Max(1, input.noteCount);
        return input;
    }

    private bool ApplyMelodyAttributeEditFeedback(int step, int pitch)
    {
        var beforeGroove = melodyGrooveScore;
        var beforeEmotion = melodyEmotionScore;
        var beforeCatchy = melodyCatchyScore;
        var beforeCraft = melodyCraftScore;
        var current = CalculateMelodyAttributes();
        melodyGrooveScore = current.groove;
        melodyEmotionScore = current.emotion;
        melodyCatchyScore = current.catchy;
        SyncMelodyCraftScore(current);
        melodyGrooveDelta = current.groove - beforeGroove;
        melodyEmotionDelta = current.emotion - beforeEmotion;
        melodyCatchyDelta = current.catchy - beforeCatchy;
        melodyFeedbackStep = Mathf.Clamp(step, 0, 15);
        melodyFeedbackPitch = Mathf.Clamp(pitch, 0, 4);
        melodyAttributeFeedbackUntil = Time.unscaledTime + 1.35f;
        melodyNoteFlashUntil = Time.unscaledTime + .42f;

        var milestone = false;
        var bossLine = "";
        if (!melodyCatchyMilestoneFound && beforeCatchy < 80 &&
            current.catchy >= 80)
        {
            melodyCatchyMilestoneFound = true;
            melodyMilestoneTitle = "HOOK FOUND";
            bossLine = SettingsText("这段开始赖在脑子里了。Hook留住。",
                "THAT PHRASE IS STICKING. KEEP THE HOOK.");
            milestone = true;
        }
        else if (!melodyEmotionMilestoneFound && beforeEmotion < 80 &&
                 current.emotion >= 80)
        {
            melodyEmotionMilestoneFound = true;
            melodyMilestoneTitle = "FEELING FOUND";
            bossLine = SettingsText("这次旋律终于有脾气了。",
                "NOW THE MELODY HAS A TEMPER.");
            milestone = true;
        }
        else if (!melodyGrooveMilestoneFound && beforeGroove < 80 &&
                 current.groove >= 80)
        {
            melodyGrooveMilestoneFound = true;
            melodyMilestoneTitle = "POCKET LOCKED";
            bossLine = SettingsText("这个位置卡得舒服。",
                "THAT NOTE SITS RIGHT IN THE POCKET.");
            milestone = true;
        }
        else
        {
            // Edit-result feedback: react to what this edit changed (craft
            // and direction deltas). Milestones outrank it; at craft 80+
            // the boss speaks half as often and only on bigger moves.
            var feedback = MelodyEditFeedbackPolicy.Evaluate(
                beforeCraft, melodyCraftScore,
                beforeGroove, beforeEmotion, beforeCatchy,
                current.groove, current.emotion, current.catchy);
            if (feedback.speak)
            {
                var highCraft = melodyCraftScore >=
                                MelodyEditFeedbackPolicy.HighCraftThreshold;
                var allowed = !highCraft || !melodyEditFeedbackSkipToggle;
                melodyEditFeedbackSkipToggle =
                    highCraft && !melodyEditFeedbackSkipToggle;
                if (allowed)
                {
                    bossLine = MelodyEditFeedbackLine(feedback);
                    if (!string.IsNullOrEmpty(bossLine))
                        SetBeatBossFeedback(bossLine);
                }
            }

            // Melody coach: pick ONE concrete grid target matching the
            // current weakness and mark it visually. The coach copy replaces
            // the delta line — a specific move outranks a stat comment. The
            // hint never edits anything; the player still makes the change.
            ScanMelodyCoachGrid(out var longestStart, out var longestPitch,
                out var longestLength, out var latestStart,
                out var latestPitch, out var noteCount,
                out var uniquePitchCount, out var firstFreeStep);
            var crowded = melodyCraftResult.evaluated &&
                          melodyCraftResult.tooDense;
            var sparse = melodyCraftResult.evaluated && !crowded &&
                         melodyCraftResult.tooSparse;
            var flat = melodyCraftResult.evaluated && !crowded && !sparse &&
                       uniquePitchCount == 1 && noteCount >= 6;
            var hint = MelodyCoachPolicy.Suggest(crowded, sparse, flat,
                longestStart, longestPitch, longestLength,
                latestStart, latestPitch, firstFreeStep);
            melodyCoachHint = hint;
            melodyCoachHintUntil = hint == null
                ? 0f
                : Time.unscaledTime +
                  MelodyCoachPolicy.CoachHintDurationSeconds;

            // V3 boss behavior: below 80 the boss names the current
            // bottleneck (falling back to the grid-target copy); at 80+ he
            // stops giving answers and only reacts to big deltas.
            if (melodyCraftScore < MelodyEditFeedbackPolicy
                    .HighCraftThreshold)
            {
                var bottleneckLine = MelodyBottleneckCopy(
                    melodyCraftResult.primaryBottleneck);
                if (!string.IsNullOrEmpty(bottleneckLine))
                {
                    bossLine = bottleneckLine;
                    SetBeatBossFeedback(bottleneckLine);
                }
                else if (hint != null)
                {
                    bossLine = MelodyCoachCopy(hint);
                    SetBeatBossFeedback(bossLine);
                }
            }
            else if (hint != null)
            {
                // 80+: still mark the target visually, but keep the boss
                // quiet about solutions.
                bossLine = "";
            }
        }

        if (milestone)
        {
            melodyMilestoneUntil = Time.unscaledTime + 2.25f;
            SetBeatBossFeedback(bossLine);
            SetArrangementResponse("MELODY DNA", melodyMilestoneTitle,
                MelodyMilestoneScoreText(), 1);
        }
        else
        {
            var primaryDelta = LargestMelodyAttributeDelta();
            SetArrangementResponse("MELODY DNA", primaryDelta,
                SecondaryMelodyAttributeDeltas(),
                LargestMelodyDeltaValue() >= 0 ? 1 : -1);
        }
        return milestone;
    }

    // Grid scan for the melody coach: the longest note (shorten target),
    // the latest note (move-pitch target), totals, and the first free step
    // (add target).
    private void ScanMelodyCoachGrid(out int longestStart,
        out int longestPitch, out int longestLength, out int latestStart,
        out int latestPitch, out int noteCount, out int uniquePitchCount,
        out int firstFreeStep)
    {
        longestStart = -1;
        longestPitch = -1;
        longestLength = 0;
        latestStart = -1;
        latestPitch = -1;
        noteCount = 0;
        firstFreeStep = -1;
        var latestEnd = -1;
        var laneUsed = new bool[5];
        for (var pitch = 0; pitch < 5; pitch++)
        for (var step = 0; step < 16; step++)
        {
            var length = melodyLaneLengths[pitch, step];
            if (length <= 0) continue;
            noteCount++;
            laneUsed[pitch] = true;
            if (length > longestLength)
            {
                longestLength = length;
                longestStart = step;
                longestPitch = pitch;
            }
            if (step + length - 1 > latestEnd)
            {
                latestEnd = step + length - 1;
                latestStart = step;
                latestPitch = pitch;
            }
        }
        uniquePitchCount = laneUsed.Count(used => used);
        for (var step = 0; step < 16 && firstFreeStep < 0; step++)
            if (!MelodyStartsAtStep(step)) firstFreeStep = step;
    }

    // V3: translate the current craft bottleneck into one short, concrete
    // production note. No formulas, no grid coordinates the player cannot
    // see — just what sounds wrong and the direction to try.
    private string MelodyBottleneckCopy(CraftBottleneck bottleneck)
    {
        switch (bottleneck)
        {
            case CraftBottleneck.HatTooDense:
                return SettingsText("踩镲有点太满了，后半段删一两颗试试。",
                    "The hats are a little too full. Try dropping one or " +
                    "two from the second half.");
            case CraftBottleneck.KickTooDense:
                return SettingsText("Kick 有点挤，先空出几个位置。",
                    "The kicks are crowded. Free up a few spots first.");
            case CraftBottleneck.RhythmTooRigid:
                return SettingsText(
                    "现在旋律几乎全跟着鼓走。错开一两颗，可能会更活。",
                    "Almost every note locks to the drums. Push one or " +
                    "two off the grid — it might breathe more.");
            case CraftBottleneck.DrumMelodyCrowded:
                return SettingsText("鼓和旋律都在抢位置。先让其中一边空一点。",
                    "The drums and melody are fighting for space. Clear " +
                    "one of them out first.");
            case CraftBottleneck.DevelopmentWeak:
                return SettingsText("前后有点太像了，后半段改一两颗试试。",
                    "Both halves sound too similar. Change a note or two " +
                    "in the second half.");
            case CraftBottleneck.SnareSupportWeak:
                return SettingsText("军鼓的支撑有点散，试着让落点更有规律。",
                    "The snare support feels scattered. Try to land it " +
                    "with a steadier pattern.");
            case CraftBottleneck.MelodyStructure:
                return SettingsText("主题还不明显，试着重复一个短句。",
                    "The theme isn't clear yet. Try repeating a short phrase.");
            case CraftBottleneck.TooSparse:
                return SettingsText("旋律有点空，可以再补几个音。",
                    "A little empty. Try adding a few more notes.");
            case CraftBottleneck.TooRepetitive:
                return SettingsText("重复有点太机械，试着改几个音。",
                    "A bit too mechanical. Try changing a few notes.");
            default:
                return "";
        }
    }

    private string MelodyCoachCopy(MelodyCoachHint hint)
    {
        // Melody coordinates always pair the step with the pitch-lane name
        // (matching the grid's left labels 5高/4次高/3标准/2次低/1低), so
        // the player can locate the cell in the 2D grid immediately.
        var stepText = $"第 {hint.step + 1} 格";
        var stepEn = $"step {hint.step + 1}";
        var lane = MelodyCoachLaneName(hint.pitch);
        switch (hint.action)
        {
            case MelodyCoachAction.Shorten:
                return SettingsText(
                    $"这里有点挤。{stepText}的{lane}这颗收短两格，听听看。",
                    $"It's getting crowded here. Trim the {lane} on " +
                    $"{stepEn} by two steps and hear what happens.");
            case MelodyCoachAction.Add:
                return SettingsText(
                    $"这里还有空间。{stepText}的{lane}可以补一个两格长音。",
                    $"There's room here. Add a 2-step {lane} on {stepEn}.");
            case MelodyCoachAction.MovePitch:
                var target = MelodyCoachLaneName(hint.pitch);
                var source = MelodyCoachLaneName(hint.fromPitch);
                return SettingsText(
                    $"旋律有点平。把{stepText}的{source}移到{target}，听听差别。",
                    $"The melody is flat. Move the {source} on {stepEn} " +
                    $"over to {target} and hear the difference.");
            case MelodyCoachAction.Remove:
                return SettingsText(
                    $"{stepText}的{lane}这颗可以删。",
                    $"The {lane} on {stepEn} can go. Remove it.");
            default:
                return SettingsText(
                    $"{stepText}的{lane}这颗再拉长一格。",
                    $"The {lane} on {stepEn} could hold one more step.");
        }
    }

    private string MelodyCoachLaneName(int pitch)
    {
        if (UsesEnglishContent())
        {
            var english = new[] { "DEEP", "DARK", "STEADY", "BRIGHT", "AIRY" };
            return english[Mathf.Clamp(pitch, 0, english.Length - 1)];
        }
        var names = new[] { "低音", "次低音", "标准音", "次高音", "高音" };
        return names[Mathf.Clamp(pitch, 0, names.Length - 1)];
    }

    // Direction names for feedback copy. A falling axis is never framed as
    // a mistake — falling while another rises is a direction shift.
    private string MelodyEditFeedbackLine(
        MelodyEditFeedbackPolicy.Result feedback)
    {
        var axis = feedback.directionAxis switch
        {
            0 => SettingsText("律动", "groove"),
            1 => SettingsText("情绪", "emotion"),
            _ => SettingsText("记忆点", "memorability")
        };
        if (feedback.craftChanged && feedback.directionChanged)
        {
            if (feedback.craftImproved && feedback.directionRising)
                return SettingsText(
                    $"这一下顺多了，而且{axis}明显出来了。想往{axis}型做，可以继续这个方向。",
                    $"That works better, and the {axis} really comes through. " +
                    $"If you're going for {axis}, keep this up.");
            if (!feedback.craftImproved && feedback.directionRising)
                return SettingsText(
                    $"{axis}是出来了，不过结构散了一点。" +
                    $"想走{axis}型的话方向没错，再收一下。",
                    $"The {axis} is there, but it's looser now. Right idea " +
                    $"for a {axis} feel — just tighten it.");
            if (feedback.craftImproved)
                return SettingsText(
                    $"更完整了，{axis}倒是淡了一些。",
                    $"Tighter overall, though the {axis} faded a little.");
            return SettingsText(
                $"有点散了，{axis}也淡了一些。",
                $"It's looser now, and the {axis} faded too.");
        }
        if (feedback.craftChanged)
            return feedback.craftImproved
                ? SettingsText("这次修改让旋律更完整了。",
                    "That edit made it more complete.")
                : SettingsText("这次修改让旋律有点散了。",
                    "That edit loosened it up a bit.");
        if (feedback.directionRising)
            return SettingsText(
                $"这次修改让旋律更偏{axis}了。想往{axis}做，可以继续这种处理。",
                $"This pushes it toward {axis}. If that's the direction " +
                "you want, keep going like this.");
        return SettingsText(
            $"这次修改让旋律离{axis}远了一些。",
            $"This one moves it away from {axis} a little.");
    }

    private string MelodyMilestoneScoreText()
    {
        if (melodyMilestoneTitle == "HOOK FOUND")
            return $"CATCHY {melodyCatchyScore:00}";
        if (melodyMilestoneTitle == "FEELING FOUND")
            return $"EMOTION {melodyEmotionScore:00}";
        return $"GROOVE {melodyGrooveScore:00}";
    }

    private int LargestMelodyDeltaValue()
    {
        var index = LargestMelodyDeltaIndex();
        return index == 2 ? melodyCatchyDelta :
            index == 1 ? melodyEmotionDelta : melodyGrooveDelta;
    }

    private int LargestMelodyDeltaIndex()
    {
        var index = 0;
        var magnitude = Mathf.Abs(melodyGrooveDelta);
        if (Mathf.Abs(melodyEmotionDelta) > magnitude)
        {
            index = 1;
            magnitude = Mathf.Abs(melodyEmotionDelta);
        }
        if (Mathf.Abs(melodyCatchyDelta) > magnitude)
            index = 2;
        return index;
    }

    private string LargestMelodyAttributeDelta()
    {
        var value = LargestMelodyDeltaValue();
        var index = LargestMelodyDeltaIndex();
        if (index == 2)
            return $"CATCHY  {melodyCatchyScore - value:00} → " +
                   $"{melodyCatchyScore:00}  {SignedMelodyDelta(value)}";
        if (index == 1)
            return $"EMOTION  {melodyEmotionScore - value:00} → " +
                   $"{melodyEmotionScore:00}  {SignedMelodyDelta(value)}";
        return $"GROOVE  {melodyGrooveScore - value:00} → " +
               $"{melodyGrooveScore:00}  {SignedMelodyDelta(value)}";
    }

    private string SecondaryMelodyAttributeDeltas()
    {
        return $"G {melodyGrooveScore - melodyGrooveDelta:00}→{melodyGrooveScore:00}  ·  " +
               $"E {melodyEmotionScore - melodyEmotionDelta:00}→{melodyEmotionScore:00}  ·  " +
               $"C {melodyCatchyScore - melodyCatchyDelta:00}→{melodyCatchyScore:00}";
    }

    private static string SignedMelodyDelta(int value)
    {
        if (value > 0) return $"+{value} ↑";
        if (value < 0) return $"{value} ↓";
        return "±0";
    }

    private void ResetMelodyDnaState()
    {
        melodyGrooveScore = 0;
        melodyEmotionScore = 0;
        melodyCatchyScore = 0;
        melodyCraftScore = -1;
        melodyCraftResult = default;
        melodyGrooveDelta = 0;
        melodyEmotionDelta = 0;
        melodyCatchyDelta = 0;
        melodyFeedbackStep = -1;
        melodyFeedbackPitch = -1;
        melodyAttributeFeedbackUntil = 0f;
        melodyNoteFlashUntil = 0f;
        melodyGrooveMilestoneFound = false;
        melodyEmotionMilestoneFound = false;
        melodyCatchyMilestoneFound = false;
        melodyMilestoneTitle = "";
        melodyMilestoneUntil = 0f;
    }

    private string MelodyProductionDirection()
    {
        if (briefIndex <= 2) return "STREET";
        if (briefIndex >= 7) return "VIRAL";
        return "EMOTIONAL";
    }

    private int MelodyDirectionPriority(int attribute)
    {
        switch (MelodyProductionDirection())
        {
            case "STREET": return attribute == 0 ? 3 : attribute == 1 ? 2 : 1;
            case "EMOTIONAL": return attribute == 0 ? 1 : attribute == 1 ? 3 : 2;
            default: return attribute == 0 ? 2 : attribute == 1 ? 1 : 3;
        }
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
        // The editor grid shows steps 1-16; never describe positions in
        // beats, the player UI has no beat numbering.
        return SettingsText($"第 {step + 1} 格", $"STEP {step + 1}");
    }

    // Concrete drum suggestions mark the target pad on the drum grid so the
    // player can find the cell without hunting for it.
    private void SetDrumCoachHighlight(int track, int step)
    {
        if (track < 0 || track > 2 || step < 0 || step > 15) return;
        drumCoachTrack = track;
        drumCoachStep = step;
        drumCoachHintUntil = Time.unscaledTime +
            MelodyCoachPolicy.CoachHintDurationSeconds;
    }

    /// <summary>
    /// Previews how one drum hit (added or removed) moves the craft score's
    /// drum side. The boss must never recommend a drum edit that the craft
    /// curve will immediately punish — that contradiction ("do this" then
    /// the bar drops) is exactly what destroys trust in the coach.
    /// </summary>
    private float PreviewDrumEditCraftDelta(int track, bool add)
    {
        var evidence = CollectDrumEvidence();
        return PreviewDrumEditCraftDelta(track, add, evidence.kick,
            evidence.snare, evidence.hat, evidence.zones,
            evidence.activeSteps);
    }

    private static float DrumSideCraftScore(int kick, int snare, int hat,
        int zones, int activeSteps, float snareStability, int melodyOccupied,
        bool grooveLed)
    {
        var total = kick + snare + hat;
        var share = total > 0
            ? Mathf.Max(kick, Mathf.Max(snare, hat)) / (float)total : 0f;
        var components = MelodyAttributePolicy.DrumGrooveComponents(
            kick, snare, hat, zones, share, snareStability);
        var pattern = 100f * (.30f * components.kick +
                               .30f * components.backbeat +
                               .25f * components.hatMotion +
                               .15f * components.balance);
        var crowdingSum = activeSteps / 16f + melodyOccupied / 16f -
                          (grooveLed ? .12f : 0f);
        var crowding = MelodyAttributePolicy.AnchorCurve(crowdingSum,
            new[] { new Vector2(0f, 0f), new Vector2(.95f, 0f),
                new Vector2(1.25f, .12f), new Vector2(1.50f, .35f),
                new Vector2(2f, .70f) });
        return pattern * .22f + (1f - crowding) * .18f * .45f * 100f;
    }

    private static float PreviewDrumEditCraftDelta(int track, bool add,
        int kick, int snare, int hat, int zones, int activeSteps)
    {
        // Melody occupancy and snare spacing stay constant; zones are
        // conservative (an added snare may not land in a backbeat zone).
        var stability = .9f;
        var occupied = 8; // representative mid melody; crowding slope only
        var before = DrumSideCraftScore(kick, snare, hat, zones,
            activeSteps, stability, occupied, false);
        if (track == 0) kick += add ? 1 : -1;
        else if (track == 1) snare += add ? 1 : -1;
        else hat += add ? 1 : -1;
        activeSteps = Mathf.Clamp(activeSteps + (add ? 1 : -1), 0, 16);
        var after = DrumSideCraftScore(kick, snare, hat, zones,
            activeSteps, stability, occupied, false);
        return after - before;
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
            return SettingsText("少 Kick。先加一颗。",
                "NO KICK. ADD ONE.");
        if (result.snareCount == 0)
            return SettingsText("少 Snare。试试在第 5 格或第 13 格加一颗。",
                "NO SNARE. TRY ADDING ONE ON STEP 5 OR 13.");
        if (result.hatCount == 0)
            return SettingsText("少 Hi-Hat。先加两颗。",
                "NO HI-HAT. ADD TWO HITS.");
        if (result.density > .60f)
            return SettingsText("太密。删两颗 Hi-Hat。",
                "TOO DENSE. REMOVE TWO HI-HATS.");
        if (result.repeatsSecondHalf)
            return SettingsText("太像复制。最后四格换一颗 Kick。",
                "TOO REPETITIVE. MOVE ONE KICK IN THE LAST FOUR STEPS.");
        if (result.hatCount >= 8 && result.hatCount % 2 == 0)
            return SettingsText("Hi-Hat 太规律。最后四格改一颗。",
                "THE HI-HAT IS TOO REGULAR. CHANGE ONE HIT IN THE LAST FOUR STEPS.");
        return SettingsText("够了。先听一圈。",
            "THAT'S ENOUGH. PLAY ONE LOOP.");
    }

    private BossComment BuildBossComment(BeatAnalysisResult result)
    {
        var comment = new BossComment
        {
            title = SettingsText("老板把循环听了两遍", "THE BOSS PLAYS THE LOOP TWICE")
        };

        if (result.kickCount + result.snareCount + result.hatCount == 0)
            comment.comment = SettingsText("还是空的。先打一颗 Kick。",
                "STILL EMPTY. START WITH ONE KICK.");
        else if (result.grooveStyle == "BOOM BAP")
            comment.comment = SettingsText(
                "Snare 落在第 5 格和第 13 格。这个可以留。",
                "THE SNARE LANDS ON STEPS 5 AND 13. KEEP IT.");
        else if (result.grooveStyle == "TRAP")
            comment.comment = SettingsText(
                "Hi-Hat 够快，Trap 方向对。先别加。",
                "THE HI-HAT IS FAST ENOUGH FOR TRAP. DON'T ADD MORE.");
        else if (result.grooveStyle == "EXPERIMENTAL")
            comment.comment = SettingsText(
                "Kick 没走直线。这个错位可以留。",
                "THE KICK IS OFF THE GRID. KEEP THAT OFFSET.");
        else if (result.energy < .38f)
            comment.comment = SettingsText(
                "鼓比较松，适合叙事。先这样。",
                "THE DRUMS ARE LOOSE ENOUGH FOR STORYTELLING. LEAVE THEM.");
        else if (result.energy >= .68f)
            comment.comment = SettingsText(
                "鼓够硬，适合 Battle。别再加了。",
                "THE DRUMS HIT HARD ENOUGH FOR A BATTLE. DON'T ADD MORE.");
        else
            comment.comment = SettingsText(
                "Kick、Snare、Hi-Hat 分得开。这个可以。",
                "KICK, SNARE, AND HI-HAT ARE DISTINCT. THIS WORKS.");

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
            if (track >= 0 && step >= 0)
            {
                var trackName = ArrangementTrackName(track);
                var stepLabel = ArrangementStepLabel(step);
                var waitingZh = beatBossMelodyWaitMentioned
                    ? "" : " Melody 还没录，先听鼓。";
                var waitingEn = beatBossMelodyWaitMentioned
                    ? "" : " THE MELODY ISN'T RECORDED YET. JUDGE THE DRUMS.";
                beatBossMelodyWaitMentioned = true;
                if (!added)
                    comment.comment = SettingsText(
                        $"{stepLabel}的 {trackName} 删得对。{waitingZh}",
                        $"REMOVING THE {trackName.ToUpperInvariant()} AT {stepLabel} WORKS.{waitingEn}");
                else if (track == 0)
                    comment.comment = SettingsText(
                        $"{stepLabel}的 Kick 位置对。{waitingZh}",
                        $"THE KICK AT {stepLabel} IS IN THE RIGHT PLACE.{waitingEn}");
                else if (track == 1 && (step == 4 || step == 12))
                    comment.comment = SettingsText(
                        $"{stepLabel}的 Snare 准。{waitingZh}",
                        $"THE SNARE AT {stepLabel} IS RIGHT.{waitingEn}");
                else if (track == 1)
                    comment.comment = SettingsText(
                        $"{stepLabel}的 Snare 偏了。听一圈再定。{waitingZh}",
                        $"THE SNARE AT {stepLabel} IS OFF THE BACKBEAT. PLAY THE LOOP.{waitingEn}");
                else
                    comment.comment = SettingsText(
                        $"{stepLabel}的 Hi-Hat 可以留。{waitingZh}",
                        $"KEEP THE HI-HAT AT {stepLabel}.{waitingEn}");
                // The right-hand response panel already says that Melody is
                // waiting. A second instruction here only repeats the same
                // instrument and step, so keep the boss reaction to one idea.
                comment.advice = "";
            }
            else
            {
                comment.comment = SettingsText(
                    "鼓已经录了，Melody 还是空的。",
                    "THE DRUM LOOP IS RECORDED. THE MELODY IS EMPTY.");
                comment.advice = SettingsText(
                    "先在第 1 格的 STEADY 画一个 2 格长音符。",
                    "DRAW ONE 2-STEP STEADY NOTE AT STEP 1.");
                melodyCoachHint = new MelodyCoachHint
                {
                    action = MelodyCoachAction.Add,
                    pitch = 2,
                    step = 0,
                    length = 2
                };
                melodyCoachHintUntil = Time.unscaledTime +
                    MelodyCoachPolicy.CoachHintDurationSeconds;
            }
            return comment;
        }

        var unsupportedStep = FindMelodyStartWithoutKick();
        if (track == 0 && added)
        {
            if (MelodyStartsAtStep(step))
            {
                SetArrangementResponse("MELODY RESPONSE", "↑ IMPACT",
                    "KICK AND NOTE MATCH", 1);
                comment.comment = SettingsText(
                    $"这颗 Kick 和旋律同时下。{ArrangementStepLabel(step)}可以留。",
                    $"THE KICK AND MELODY HIT TOGETHER AT {ArrangementStepLabel(step)}. KEEP IT.");
            }
            else if (beat.density >= .34f && melody.brightness >= .65f)
            {
                SetArrangementResponse("MELODY RESPONSE", "↓ CLARITY",
                    "BRIGHT MELODY FEELS CROWDED", -1);
                comment.comment = SettingsText(
                    "Kick 抢旋律了。",
                    "THE KICK COVERS THE MELODY.");
            }
            else
            {
                SetArrangementResponse("MELODY RESPONSE", "↑ ENERGY",
                    "MELODY FEELS STRONGER", 1);
                comment.comment = SettingsText(
                    "这颗 Kick 可以留。",
                    "KEEP THIS KICK.");
            }
            comment.advice = beat.density >= .34f && melody.brightness >= .65f &&
                             !MelodyStartsAtStep(step)
                ? SettingsText("把这颗 Kick 移一格。",
                    "MOVE THIS KICK BY ONE STEP.")
                : unsupportedStep >= 0 && early
                ? SettingsText(
                    $"节奏还缺点锚。在{ArrangementStepLabel(unsupportedStep)}再加一颗 Kick。",
                    $"NEXT, ADD EXACTLY ONE KICK AT {ArrangementStepLabel(unsupportedStep)}.")
                : "";
            if (!string.IsNullOrEmpty(comment.advice) &&
                unsupportedStep >= 0 && early && beat.density < .34f &&
                PreviewDrumEditCraftDelta(0, true) >= 0f)
                SetDrumCoachHighlight(0, unsupportedStep);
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
                ? SettingsText("Snare 和旋律撞了。",
                    "THE SNARE AND MELODY COLLIDE.")
                : SettingsText("这颗 Snare 正好接在旋律后面。可以留。",
                    "THIS SNARE FOLLOWS THE MELODY. KEEP IT.");
            var target = step < 8 ? 4 : 12;
            if (clashes && step != target)
            {
                comment.advice = SettingsText(
                    $"把它移到{ArrangementStepLabel(target)}，只移动这一颗。",
                    $"MOVE ONLY THIS SNARE TO {ArrangementStepLabel(target)}.");
                SetDrumCoachHighlight(1, target);
            }
            else if (unsupportedStep >= 0 && early)
            {
                comment.advice = SettingsText(
                    $"在{ArrangementStepLabel(unsupportedStep)}加 1 颗 Kick。",
                    $"ADD ONE KICK AT {ArrangementStepLabel(unsupportedStep)}.");
                SetDrumCoachHighlight(0, unsupportedStep);
            }
            else comment.advice = "";
            return comment;
        }

        if (track == 2 && added)
        {
            var crowded = beat.density >= .38f || melody.density >= .75f;
            SetArrangementResponse("MELODY RESPONSE",
                crowded ? "↓ CLARITY" : "↑ MOTION",
                crowded ? "MELODY IS HARD TO HEAR" : "HI-HAT TIMING WORKS",
                crowded ? -1 : 1);
            comment.comment = crowded
                ? SettingsText("Hi-Hat 太密，旋律的长短变化听不清了。",
                    "THE HI-HAT IS TOO DENSE TO HEAR THE MELODY SHAPE.")
                : SettingsText("这颗 Hi-Hat 可以留。",
                    "KEEP THIS HI-HAT.");
            if (crowded && PreviewDrumEditCraftDelta(2, false) >= 0f)
            {
                comment.advice = SettingsText(
                    $"先删掉{ArrangementStepLabel(step)}这 1 颗 Hi-Hat。",
                    $"REMOVE ONLY THE HI-HAT AT {ArrangementStepLabel(step)}.");
                SetDrumCoachHighlight(2, step);
            }
            else comment.advice = "";
            return comment;
        }

        if (track >= 0 && !added)
        {
            SetArrangementResponse("MELODY RESPONSE", "↑ CLARITY",
                "MELODY IS CLEARER", 1);
            comment.comment = SettingsText(
                $"删掉{ArrangementStepLabel(step)}的 {ArrangementTrackName(track)} 后，旋律更清楚。",
                $"THE MELODY IS CLEARER WITHOUT THE {ArrangementTrackName(track).ToUpperInvariant()} AT {ArrangementStepLabel(step)}.");
            SetDrumCoachHighlight(track, step);
            // A prohibition alone leaves the player without a next move;
            // append the current best concrete suggestion.
            comment.advice = SettingsText("别补回去。", "DON'T PUT IT BACK.") +
                " " + BuildBeatSuggestion(beat);
            return comment;
        }

        if (unsupportedStep >= 0)
        {
            SetArrangementResponse("MELODY RESPONSE", "↔ NEEDS ANCHOR",
                "ADD ONE KICK", 0);
            if (PreviewDrumEditCraftDelta(0, true) >= 0f)
            {
                comment.advice = SettingsText(
                    $"{ArrangementStepLabel(unsupportedStep)}少一颗 Kick。加上。",
                    $"ADD ONE KICK AT {ArrangementStepLabel(unsupportedStep)}.");
                SetDrumCoachHighlight(0, unsupportedStep);
            }
            else comment.advice = "";
        }
        else
        {
            SetArrangementResponse("MELODY RESPONSE", "↑ CONNECTED",
                "RHYTHM MATCHES THE PHRASE", 1);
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
            comment.comment = SettingsText("Melody 删空了。",
                "THE MELODY IS EMPTY.");
            comment.advice = SettingsText(
                "在第 1 格的 STEADY 加一个 2 格长音符。",
                "ADD ONE 2-STEP STEADY NOTE AT STEP 1.");
            melodyCoachHint = new MelodyCoachHint
            {
                action = MelodyCoachAction.Add,
                pitch = 2,
                step = 0,
                length = 2
            };
            melodyCoachHintUntil = Time.unscaledTime +
                MelodyCoachPolicy.CoachHintDurationSeconds;
            return comment;
        }

        if (removed)
        {
            SetArrangementResponse("BEAT RESPONSE", "↑ CLARITY",
                "DRUMS ARE CLEARER", 1);
            comment.comment = SettingsText("这颗音删得对。",
                "REMOVING THIS NOTE WORKS.");
            // Point at the next free step so "don't re-add" comes with a
            // clear alternative instead of a dead end.
            var freeStep = -1;
            for (var s = 0; s < 16; s++)
            {
                if (s == step || MelodyStartsAtStep(s)) continue;
                freeStep = s;
                break;
            }
            comment.advice = SettingsText("别补回去。", "DON'T PUT IT BACK.");
            if (freeStep >= 0)
            {
                // Coordinates carry the pitch-lane name and the ghost cell
                // is highlighted on the grid, so the suggestion is directly
                // locatable in the 2D melody grid.
                var fillLane = MelodyCoachLaneName(2);
                comment.advice += " " + SettingsText(
                    $"想让旋律更满，第 {freeStep + 1} 格的{fillLane}可以补一个两格长音。",
                    $"Want it fuller? ADD ONE 2-STEP {fillLane.ToUpperInvariant()} AT STEP {freeStep + 1}.");
                melodyCoachHint = new MelodyCoachHint
                {
                    action = MelodyCoachAction.Add,
                    pitch = 2,
                    step = freeStep,
                    length = 2
                };
                melodyCoachHintUntil = Time.unscaledTime +
                    MelodyCoachPolicy.CoachHintDurationSeconds;
            }
            else
            {
                comment.advice += " " + SettingsText("16 格已经排满，别再加了。",
                    "THE GRID IS FULL. DON'T ADD MORE.");
            }
            return comment;
        }

        if (melody.brightness >= .68f &&
            (beat.density >= .25f || beat.energy >= .58f))
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ CLARITY",
                "DRUMS ARE TOO BUSY", -1);
            comment.comment = SettingsText("旋律太亮，鼓也太满。",
                "THE MELODY IS BRIGHT AND THE DRUMS ARE TOO BUSY.");
            if (FindDrumHitToRemove(out var removeTrack, out var removeStep) &&
                PreviewDrumEditCraftDelta(removeTrack, false) >= 0f)
            {
                comment.advice = SettingsText(
                    $"先删掉{ArrangementStepLabel(removeStep)}的 1 颗 {ArrangementTrackName(removeTrack)}，其他位置别动。",
                    $"REMOVE ONLY THE {ArrangementTrackName(removeTrack).ToUpperInvariant()} AT {ArrangementStepLabel(removeStep)}.");
                SetDrumCoachHighlight(removeTrack, removeStep);
            }
            else
                comment.advice = SettingsText("先别加鼓，播放一圈听旋律的亮度。",
                    "DO NOT ADD DRUMS YET; PLAY ONE LOOP AND HEAR THE BRIGHTNESS.");
            return comment;
        }

        if (melody.density >= .70f)
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ CLARITY",
                "MELODY IS TOO BUSY", -1);
            comment.comment = SettingsText("旋律太满，鼓点听不清。",
                "THE MELODY IS TOO BUSY. THE DRUM HITS ARE HARD TO HEAR.");
            // Shorten the LONGEST note (the one crowding the grid most),
            // named by pitch lane and highlighted on the grid.
            ScanMelodyCoachGrid(out var longestStart, out var longestPitch,
                out var longestLength, out _, out _, out _, out _, out _);
            if (longestStart >= 0 && longestLength >= 3)
            {
                var lane = MelodyCoachLaneName(longestPitch);
                comment.advice = SettingsText(
                    $"旋律太满。第 {longestStart + 1} 格的{lane}这颗收短两格，先别再加新音符。",
                    $"THE MELODY IS TOO BUSY. TRIM THE {lane.ToUpperInvariant()} ON " +
                    $"STEP {longestStart + 1} BY 2 STEPS AND ADD NOTHING ELSE.");
                melodyCoachHint = new MelodyCoachHint
                {
                    action = MelodyCoachAction.Shorten,
                    pitch = longestPitch,
                    step = longestStart,
                    length = Mathf.Max(1, longestLength - 2)
                };
                melodyCoachHintUntil = Time.unscaledTime +
                    MelodyCoachPolicy.CoachHintDurationSeconds;
            }
            else
                comment.advice = SettingsText("旋律太满，先别再加新音符。",
                    "THE MELODY IS TOO BUSY. ADD NOTHING ELSE.");
            return comment;
        }

        var unsupportedStep = FindMelodyStartWithoutKick();
        if (beat.kickCount == 0 || unsupportedStep >= 0 && early)
        {
            var anchorStep = unsupportedStep >= 0 ? unsupportedStep : melody.firstStep;
            SetArrangementResponse("BEAT RESPONSE", "↔ NEEDS WEIGHT",
                "KICK IS MISSING", 0);
            comment.comment = SettingsText("这颗音下面没有 Kick。",
                "THERE IS NO KICK UNDER THIS NOTE.");
            comment.advice = SettingsText(
                $"在{ArrangementStepLabel(anchorStep)}加 1 颗 Kick，先只加这一颗。",
                $"ADD EXACTLY ONE KICK AT {ArrangementStepLabel(anchorStep)}.");
            return comment;
        }

        if (pitch <= 1 && beat.kickCount >= 6)
        {
            SetArrangementResponse("BEAT RESPONSE", "↓ LOW END",
                "KICK AND MELODY FEEL HEAVY", -1);
            comment.comment = SettingsText("下面糊了。",
                "THE LOW END IS MUDDY.");
            if (FindDrumHitToRemove(out var removeTrack, out var removeStep) &&
                PreviewDrumEditCraftDelta(removeTrack, false) >= 0f)
            {
                comment.advice = SettingsText(
                    $"先删掉{ArrangementStepLabel(removeStep)}的 1 颗 {ArrangementTrackName(removeTrack)}。",
                    $"REMOVE ONE {ArrangementTrackName(removeTrack).ToUpperInvariant()} AT {ArrangementStepLabel(removeStep)}.");
                SetDrumCoachHighlight(removeTrack, removeStep);
            }
            return comment;
        }

        var aligned = step >= 0 && pattern[0, step];
        SetArrangementResponse("BEAT RESPONSE",
            aligned ? "↑ MATCHED" : "↑ CLEAR",
            aligned ? "KICK AND NOTE MATCH" : "NOTE DOESN'T COVER DRUMS",
            1);
        comment.comment = aligned
            ? SettingsText("这颗音和 Kick 同时下。这个可以。",
                "THIS NOTE HITS WITH THE KICK. KEEP IT.")
            : SettingsText("这个音没抢鼓。可以留。",
                "THIS NOTE DOESN'T COVER THE DRUMS. KEEP IT.");
        comment.advice = "";
        return comment;
    }

    private void OnBeatPatternEdited(int track = -1, int step = -1,
        bool added = false)
    {
        if (beatboxMode || melodyPadMode) return;
        arrangementEditCount++;
        // Any drum edit supersedes the current drum coaching highlight.
        drumCoachTrack = -1;
        drumCoachStep = -1;
        drumCoachHintUntil = 0f;
        // Drum edits can change how tightly existing melody starts lock to
        // the pocket, so keep Melody Groove evidence current as well.
        SyncMelodyAttributeScores();
        RequestBeatBossPatternReaction(track, step, added,
            track >= 0
                ? (added ? "ADDED " : "REMOVED ") +
                  ArrangementTrackName(track).ToUpperInvariant() + " AT " +
                  ArrangementStepLabel(step)
                : "EDITED DRUM LOOP");
    }

    private void OnMelodyPatternEdited(int step, int pitch, bool removed)
    {
        if (beatboxMode || melodyPadMode) return;
        arrangementEditCount++;
        // Any melody edit supersedes the current coaching target; the
        // feedback pass below either marks a new one or leaves it cleared.
        melodyCoachHint = null;
        melodyCoachHintUntil = 0f;
        var milestone = ApplyMelodyAttributeEditFeedback(step, pitch);
        var melody = AnalyzeMelody();
        // Attribute feedback is immediate on every edit. The boss speaks only
        // on milestones, an empty melody, or every third edit so he does not
        // narrate every mouse movement.
        if (milestone) return;
        if (melody.noteCount == 0 || arrangementEditCount % 3 == 0)
            RequestBeatBossMelodyReaction(step, pitch, removed);
    }

    private void RequestBeatBossPatternReaction(int track, int step,
        bool added, string action)
    {
        var beat = AnalyzeBeat();
        var melody = AnalyzeMelody();
        BossComment deterministic;
        if (track >= 0)
            deterministic = BuildBeatToMelodyFeedback(track, step, added,
                beat, melody);
        else
        {
            deterministic = BuildBossComment(beat);
            // The side panel still needs to explain what this whole loop does
            // to the melody, while the boss focuses on the drum pattern itself.
            BuildBeatToMelodyFeedback(track, step, added, beat, melody);
        }
        var request = AnalyzeBeatPatternReaction(track, step, added, action,
            beat, melody, deterministic);
        QueueBeatBossReaction(request);
    }

    private BossBeatReactionRequest AnalyzeBeatPatternReaction(int track,
        int step, bool added, string action, BeatAnalysisResult beat,
        MelodyAnalysisResult melody, BossComment deterministic)
    {
        var request = NewBeatReaction("DRUM", action, deterministic, beat,
            melody);
        var stepLabel = step >= 0 ? ArrangementStepLabel(step) : "16-STEP LOOP";
        var trackName = track >= 0 ? ArrangementTrackName(track) : "LOOP";
        request.focus = track >= 0 ? trackName + " @ " + stepLabel :
            $"Kick {beat.kickCount} / Snare {beat.snareCount} / Hi-Hat {beat.hatCount}";
        request.requiredTerm = track >= 0 ? trackName : "";
        request.requiredTerm2 = track >= 0 ? stepLabel : "";

        if (track < 0)
        {
            var loopFeature = BossBeatReactionPolicy.AnalyzeLoop(
                beat.kickCount, beat.snareCount, beat.hatCount, beat.density,
                beat.backbeatScore, beat.kickSyncopation);
            if (loopFeature == BossBeatFeature.EmptyBeat)
                SetBeatReactionFeature(request, loopFeature.ToString(), "CallOutEmptyBeat",
                    "空白 16-step loop", SettingsText("空白", "EMPTY"),
                    "converted loop contains zero drum hits", "empty_beat");
            else if (loopFeature == BossBeatFeature.MissingKick)
                SetBeatReactionFeature(request, loopFeature.ToString(), "RequestOneConcreteFix",
                    request.focus, "Kick", "loop has no kick", "missing_kick");
            else if (loopFeature == BossBeatFeature.MissingSnare)
                SetBeatReactionFeature(request, loopFeature.ToString(), "RequestOneConcreteFix",
                    request.focus, "Snare", "loop has no snare", "missing_snare");
            else if (loopFeature == BossBeatFeature.MissingHat)
                SetBeatReactionFeature(request, loopFeature.ToString(), "RequestOneConcreteFix",
                    request.focus, "Hi-Hat", "loop has no hi-hat", "missing_hat");
            else if (loopFeature == BossBeatFeature.DenseBeat)
                SetBeatReactionFeature(request, loopFeature.ToString(), "CallOutCrowding",
                    request.focus, "Hi-Hat", "more than 60% of drum cells are active",
                    "dense_loop");
            else if (loopFeature == BossBeatFeature.StrongBackbeat)
                SetBeatReactionFeature(request, loopFeature.ToString(), "PraiseSpecificPocket",
                    SettingsText("第 5 格和第 13 格的 Snare",
                        "SNARE ON STEPS 5 AND 13"), "Snare",
                    "snare lands on both backbeats", "backbeat");
            else if (loopFeature == BossBeatFeature.SyncopatedKick)
                SetBeatReactionFeature(request, loopFeature.ToString(), "NoticeSpecificRhythm",
                    request.focus, "Kick", "most kicks land away from quarter-note starts",
                    "syncopated_kick");
            else
                SetBeatReactionFeature(request, loopFeature.ToString(), "ReactToPattern",
                    request.focus, "Kick", "recorded loop retained a playable main pattern",
                    "balanced_loop");
            return request;
        }

        if (melody.noteCount == 0)
        {
            // With no melody to compare against, analyze the actual drum edit
            // instead of returning the same MelodyMissing reaction every time.
            request.counterpartRequired = false;
            if (!added)
                SetBeatReactionFeature(request, "DrumHitRemoved", "NoticeRemovedHit",
                    request.focus, trackName, "removing this hit opens the drum loop",
                    "pre_melody_remove_" + track);
            else if (track == 0)
                SetBeatReactionFeature(request, "KickEstablishesWeight", "NoticeEnergyChange",
                    request.focus, "Kick", "kick establishes the loop's low-end center",
                    "pre_melody_kick");
            else if (track == 1 && (step == 4 || step == 12))
                SetBeatReactionFeature(request, "SnareDefinesBackbeat", "PraiseSpecificPocket",
                    request.focus, "Snare", "snare lands on a standard backbeat",
                    "pre_melody_backbeat");
            else if (track == 1)
                SetBeatReactionFeature(request, "SnareOffsetsBackbeat", "NoticeSpecificRhythm",
                    request.focus, "Snare", "snare lands away from the standard backbeat",
                    "pre_melody_snare_offset");
            else
                SetBeatReactionFeature(request, "HatAddsMotion", "NoticeMotionChange",
                    request.focus, "Hi-Hat", "hi-hat pushes the drum loop forward",
                    "pre_melody_hat");
        }
        else if (!added)
            SetBeatReactionFeature(request, "RemovedHitCreatesSpace", "NoticeRemovedHit",
                request.focus, trackName, "a drum hit was removed",
                "removed_drum_" + track);
        else if (track == 0 && MelodyStartsAtStep(step))
            SetBeatReactionFeature(request, "KickSupportsMelody", "PraiseSpecificLock",
                request.focus, "Kick", "kick lands exactly on a melody start",
                "kick_lock");
        else if (track == 0 && beat.density >= .34f && melody.brightness >= .65f)
            SetBeatReactionFeature(request, "KickCrowdsBrightMelody", "CallOutCrowding",
                request.focus, "Kick", "bright melody plus dense drums crowds the phrase",
                "kick_crowds");
        else if (track == 0)
            SetBeatReactionFeature(request, "KickAddsWeight", "NoticeEnergyChange",
                request.focus, "Kick", "kick adds low-end weight under the melody",
                "kick_weight");
        else if (track == 1 && MelodyStartsAtStep(step) && beat.density >= .30f)
            SetBeatReactionFeature(request, "SnareClashesMelody", "CallOutCollision",
                request.focus, "Snare", "snare and melody fight for the same landing",
                "snare_clash");
        else if (track == 1)
            SetBeatReactionFeature(request, "SnareAnswersMelody", "NoticeCallAndResponse",
                request.focus, "Snare", "snare creates a reply to the melody",
                "snare_answer");
        else if (track == 2 && (beat.density >= .38f || melody.density >= .75f))
            SetBeatReactionFeature(request, "HatCrowdsMelody", "CallOutCrowding",
                request.focus, "Hi-Hat", "hat density hides the melody shape",
                "hat_crowds");
        else
            SetBeatReactionFeature(request, "HatAddsMotion", "NoticeMotionChange",
                request.focus, "Hi-Hat", "hi-hat pushes the melody forward",
                "hat_motion");
        return request;
    }

    private void RequestBeatBossMelodyReaction(int step, int pitch,
        bool removed)
    {
        var beat = AnalyzeBeat();
        var melody = AnalyzeMelody();
        if (melody.noteCount == 0)
            beatBossMelodyWaitMentioned = false;
        var deterministic = BuildMelodyToBeatFeedback(step, pitch, removed,
            beat, melody);
        var pitchName = BeatMelodyPitchName(pitch);
        var stepLabel = ArrangementStepLabel(step);
        var action = (removed ? "REMOVED " : "ADDED/EDITED ") +
                     pitchName + " MELODY NOTE AT " + stepLabel;
        var request = NewBeatReaction("MELODY", action, deterministic, beat,
            melody);
        request.focus = pitchName + " @ " + stepLabel;
        request.requiredTerm = stepLabel;
        request.requiredTerm2 = pitchName;

        if (melody.noteCount == 0)
            SetBeatReactionFeature(request, "EmptyMelody", "CallOutEmptyMelody",
                request.focus + SettingsText("（最后一个音符）", " (LAST NOTE)"),
                stepLabel, "last melody note was removed",
                "empty_melody");
        else if (removed)
            SetBeatReactionFeature(request, "RemovedNoteCreatesSpace", "NoticeRemovedNote",
                request.focus, stepLabel, "removing this note makes the drums clearer",
                "removed_note");
        else if (melodyGrooveScore >= 70 && melodyEmotionScore < 50)
        {
            SetBeatReactionFeature(request, "GrooveWithoutEmotion",
                "ConnectBeatAndMelody", request.focus, stepLabel,
                "melody hits the drum timing but has little pitch expression",
                "groove_without_emotion");
            // The just-edited note is the concrete target: name it and mark
            // the destination lane on the grid.
            var moveTarget = MelodyCoachPolicy.NeighbourLane(pitch);
            request.fallback = SettingsText(
                $"鼓和旋律拍点对，但旋律太平。把第 {step + 1} 格的{BeatMelodyPitchName(pitch)}移到{MelodyCoachLaneName(moveTarget)}。",
                $"THE DRUM AND MELODY TIMING MATCH, BUT THE MELODY IS FLAT. " +
                $"MOVE THE {BeatMelodyPitchName(pitch).ToUpperInvariant()} ON STEP {step + 1} " +
                $"OVER TO {MelodyCoachLaneName(moveTarget).ToUpperInvariant()}.");
            melodyCoachHint = new MelodyCoachHint
            {
                action = MelodyCoachAction.MovePitch,
                pitch = moveTarget,
                fromPitch = pitch,
                step = step,
                length = Mathf.Max(1, melodyLaneLengths[pitch, step])
            };
            melodyCoachHintUntil = Time.unscaledTime +
                MelodyCoachPolicy.CoachHintDurationSeconds;
        }
        else if (melodyEmotionScore >= 75 && melodyGrooveScore < 55)
        {
            SetBeatReactionFeature(request, "EmotionWithoutPocket",
                "ConnectBeatAndMelody", request.focus, stepLabel,
                "pitch movement is expressive but note starts miss drum support",
                "emotion_without_pocket");
            // Name the nearest Kick column so "move it" has a destination.
            var nearestKick = -1;
            var nearestDistance = 16;
            for (var kickStep = 0; kickStep < 16; kickStep++)
            {
                if (!pattern[0, kickStep]) continue;
                var distance = Mathf.Abs(kickStep - step);
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                nearestKick = kickStep;
            }
            request.fallback = nearestKick >= 0
                ? SettingsText(
                    $"旋律变化可以，拍点偏了。把第 {step + 1} 格的{BeatMelodyPitchName(pitch)}挪到第 {nearestKick + 1} 格，正对 Kick。",
                    $"THE MELODY CHANGES WORK, BUT THE TIMING IS OFF. MOVE THE " +
                    $"{BeatMelodyPitchName(pitch).ToUpperInvariant()} ON STEP {step + 1} TO STEP {nearestKick + 1}, RIGHT ON THE KICK.")
                : SettingsText(
                    "旋律变化可以，拍点偏了。把音符挪到 Kick 上。",
                    "THE MELODY CHANGES WORK, BUT THE TIMING IS OFF. MOVE A NOTE ONTO A KICK.");
        }
        else if (melodyCatchyScore >= 80)
        {
            SetBeatReactionFeature(request, "HookTakesShape",
                "PraiseSpecificHook", request.focus, stepLabel,
                "the repeated phrase is easy to remember",
                "hook_shape");
            request.fallback = SettingsText(
                "这个 Hook 记得住。别再加音。",
                "THIS HOOK IS MEMORABLE. DON'T ADD MORE NOTES.");
        }
        else if (melody.brightness >= .68f &&
                 (beat.density >= .25f || beat.energy >= .58f))
            SetBeatReactionFeature(request, "BrightMelodyNeedsSpace", "ConnectBeatAndMelody",
                request.focus, stepLabel, "bright melody conflicts with an energetic beat",
                "bright_needs_space");
        else if (melody.density >= .70f)
            SetBeatReactionFeature(request, "BusyMelodyHidesBeat", "CallOutCrowding",
                request.focus, stepLabel, "melody occupies at least 70% of the loop",
                "busy_melody");
        else if (beat.kickCount == 0 || FindMelodyStartWithoutKick() >= 0)
            SetBeatReactionFeature(request, "MelodyNeedsKick", "RequestOneConcreteFix",
                request.focus, stepLabel, "a melody start has no kick underneath",
                "melody_needs_kick");
        else if (pitch <= 1 && beat.kickCount >= 6)
            SetBeatReactionFeature(request, "LowMelodyKickMasking", "CallOutLowEndMasking",
                request.focus, stepLabel, "low melody plus six or more kicks masks low end",
                "low_end_masking");
        else if (step >= 0 && pattern[0, step])
            SetBeatReactionFeature(request, "MelodyLocksToKick", "PraiseSpecificLock",
                request.focus, stepLabel, "melody note starts exactly with a kick",
                "melody_kick_lock");
        else
            SetBeatReactionFeature(request, "MelodyLeavesRoom", "NoticeBalance",
                request.focus, stepLabel, "melody and drums occupy separate landings",
                "melody_space");
        QueueBeatBossReaction(request);
    }

    private BossBeatReactionRequest NewBeatReaction(string source,
        string action, BossComment deterministic, BeatAnalysisResult beat,
        MelodyAnalysisResult melody)
    {
        return new BossBeatReactionRequest
        {
            source = source,
            action = action,
            fallback = deterministic.comment +
                       (string.IsNullOrWhiteSpace(deterministic.advice)
                           ? "" : "\n" + deterministic.advice),
            facts = $"BPM={beatBpms[beatIndex]}; Kick={beat.kickCount}; " +
                    $"Snare={beat.snareCount}; HiHat={beat.hatCount}; " +
                    $"DrumDensity={beat.density:0.00}; DrumEnergy={beat.energy:0.00}; " +
                    $"Backbeat={beat.backbeatScore:0.00}; KickSyncopation={beat.kickSyncopation:0.00}; " +
                    $"MelodyNotes={melody.noteCount}; MelodyDensity={melody.density:0.00}; " +
                    $"MelodyBrightness={melody.brightness:0.00}; " +
                    $"MelodyGroove={melodyGrooveScore}; " +
                    $"MelodyEmotion={melodyEmotionScore}; " +
                    $"MelodyCatchy={melodyCatchyScore}; " +
                    $"MelodyDirection={MelodyProductionDirection()}; " +
                    $"UnsupportedMelodyStarts={melody.unsupportedStarts}; " +
                    $"DrumMelodyCollisions={melody.drumCollisions}"
        };
    }

    private static void SetBeatReactionFeature(BossBeatReactionRequest request,
        string feature, string category, string focus, string requiredTerm,
        string reason, string jokeKey)
    {
        request.primaryFeature = feature;
        request.category = category;
        request.focus = focus;
        request.requiredTerm = requiredTerm;
        request.jokeKey = jokeKey;
        request.reason = reason;
        request.facts += "; PrimaryReason=" + reason;
    }

    private static string BeatMelodyPitchName(int pitch)
    {
        var names = new[] { "DEEP", "DARK", "STEADY", "BRIGHT", "AIRY" };
        return names[Mathf.Clamp(pitch, 0, names.Length - 1)];
    }

    private void QueueBeatBossReaction(BossBeatReactionRequest reaction)
    {
        if (reaction == null || string.IsNullOrWhiteSpace(reaction.fallback))
            return;
        SetBeatBossFeedback(reaction.fallback);
        if (beatBossActiveRequest != null)
        {
            beatBossActiveRequest.Abort();
            beatBossActiveRequest = null;
        }
        Debug.Log($"[BEAT BOSS ANALYSIS]\nSource: {reaction.source}" +
                  $"\nAction: {reaction.action}" +
                  $"\nPrimary: {reaction.primaryFeature}" +
                  $"\nCategory: {reaction.category}" +
                  $"\nFocus: {reaction.focus}" +
                  $"\nFacts: {reaction.facts}");

        var generation = ++beatBossReactionGeneration;
        if (!localAiEnabled)
        {
            beatBossAiTrace = "BOSS // LOCAL RESPONSE";
            RememberBeatBossResponse(reaction.fallback, reaction.jokeKey);
            LogBeatBossResponse("Template", false, "dynamic response disabled",
                reaction.fallback);
            return;
        }
        beatBossAiTrace = "BOSS // QUEUED // " + reaction.source;
        StartCoroutine(GenerateBeatBossReaction(generation, reaction));
    }

    private IEnumerator GenerateBeatBossReaction(int generation,
        BossBeatReactionRequest reaction)
    {
        // Editing a sequencer often means several rapid clicks. Debounce them
        // so the boss reacts to the last deliberate state instead of talking
        // over every intermediate cell.
        yield return new WaitForSecondsRealtime(.38f);
        if (generation != beatBossReactionGeneration) yield break;

        beatBossAiTrace = "BOSS // LISTENING // " + reaction.source;
        Debug.Log($"[BEAT BOSS DYNAMIC REQUEST]\nEndpoint: " +
                  $"{ResolveOllamaRequestUrl()}\nPrimary: {reaction.primaryFeature}" +
                  $"\nFocus: {reaction.focus}");
        var requestData = new OllamaRequest
        {
            prompt = BuildBeatBossReactionPrompt(reaction),
            options = new OllamaOptions
            {
                temperature = .55f,
                num_predict = UsesEnglishContent() ? 72 : 48
            }
        };
        using (var request = CreateOllamaRequest(requestData, 8))
        {
            beatBossActiveRequest = request;
            yield return request.SendWebRequest();
            if (beatBossActiveRequest == request) beatBossActiveRequest = null;
            if (generation != beatBossReactionGeneration) yield break;
            var candidate = "";
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(
                        request.downloadHandler.text);
                    candidate = CleanBossLyricResponse(
                        response != null ? response.response : "");
                }
                catch
                {
                    candidate = "";
                }
                Debug.Log($"[BEAT BOSS DYNAMIC CANDIDATE]\nPrimary: " +
                          $"{reaction.primaryFeature}\n“{candidate}”");
            }

            if (ValidateBeatBossResponse(candidate, reaction,
                    out var rejectReason))
            {
                beatBossAiTrace = "BOSS // FRESH RESPONSE // " + reaction.source;
                SetBeatBossFeedback(candidate);
                RememberBeatBossResponse(candidate, reaction.jokeKey);
                LogBeatBossResponse("Ollama", true, "", candidate);
            }
            else
            {
                beatBossAiTrace = request.result == UnityWebRequest.Result.Success
                    ? "BOSS // CURATED FALLBACK"
                    : "BOSS // LOCAL FALLBACK";
                SetBeatBossFeedback(reaction.fallback);
                RememberBeatBossResponse(reaction.fallback, reaction.jokeKey);
                if (request.result != UnityWebRequest.Result.Success)
                    rejectReason = "Dynamic response request failed: " + request.error;
                LogBeatBossResponse("Template", false, rejectReason,
                    reaction.fallback);
            }
        }
    }

    private string BuildBeatBossReactionPrompt(BossBeatReactionRequest reaction)
    {
        var recent = recentBeatBossResponses.Count == 0
            ? "none" : string.Join("\n", recentBeatBossResponses.ToArray());
        var recentKeys = recentBeatBossJokeKeys.Count == 0
            ? "none" : string.Join(", ", recentBeatBossJokeKeys.ToArray());
        var requiredOpening = BeatBossRequiredOpening(reaction,
            UsesEnglishContent());
        var categoryInstruction = BeatBossCategoryInstruction(
            reaction.category, UsesEnglishContent());
        var relationshipInstruction = reaction.counterpartRequired
            ? (UsesEnglishContent()
                ? "Connect this edit to its audible effect on the other side: Beat or Melody."
                : "必须说清这次修改对另一侧（Beat 或 Melody）的听感影响。")
            : (UsesEnglishContent()
                ? "The melody is empty. Judge this drum edit itself; do not invent a melody response."
                : "旋律当前为空，只评价这次鼓点修改本身，不要编造 Melody 的听感。");
        if (UsesEnglishContent())
            return "/no_think\n" +
                "You are the blunt, funny owner of an underground rap label. " +
                "React like a producer listening in the room, never like a customer-service assistant or score report.\n" +
                $"EDIT SOURCE: {reaction.source}\n" +
                $"PLAYER ACTION: {reaction.action}\n" +
                $"PRIMARY FEATURE: {reaction.primaryFeature}\n" +
                $"REACTION CATEGORY: {reaction.category}\n" +
                $"FOCUS: {reaction.focus}\n" +
                $"AUDIBLE CAUSE CHOSEN BY THE GAME: {reaction.reason}\n" +
                $"REQUIRED EXACT TERM: {reaction.requiredTerm}\n" +
                $"SECOND REQUIRED EXACT TERM: {reaction.requiredTerm2}\n" +
                $"REQUIRED REACTION BEHAVIOR: {categoryInstruction}\n" +
                $"RELATIONSHIP RULE: {relationshipInstruction}\n" +
                "The first sentence MUST begin with this exact text, unchanged:\n" +
                $"{requiredOpening}\n" +
                $"RECENT RESPONSES TO AVOID:\n{recent}\n" +
                $"RECENT JOKE KEYS TO AVOID: {recentKeys}\n" +
                "Write 1-2 short spoken sentences. React only to PRIMARY FEATURE. " +
                "Keep the required opening exactly as written. Prove you noticed the exact edited instrument, " +
                "step, or melody register. Use plain studio verbs: keep, remove, move, add, early, late, " +
                "covers, collides, or misses. One judgment may name at most one music concept and one next action. " +
                "Do not use producer metaphors about standing, breathing, space, floors, floating, locking, " +
                "supporting, carrying, lifting, or finding a voice. Do not explain the task, praise the player, " +
                "list scores, or sound like a report. " +
                "Never say good feeling, nice energy, keep trying, lots of potential, amazing, talent, " +
                "overall, designed, perfectly, suggestion, or recommendation. " +
                "Tone sample only: The kick covers the melody. Move it one step later. " +
                "Output only the boss response.";
        return "/no_think\n" +
            "你是地下说唱厂牌老板，就坐在玩家旁边听 Beat。像真人制作人随口点评：短、狠、" +
            "自然，偶尔嘴损。不要像客服助手、老师或评分报告。\n" +
            $"修改来源：{reaction.source}\n" +
            $"玩家刚做的动作：{reaction.action}\n" +
            $"唯一主要特征：{reaction.primaryFeature}\n" +
            $"反应类别：{reaction.category}\n" +
            $"必须关注：{reaction.focus}\n" +
            $"程序已经选定的听感因果：{reaction.reason}\n" +
            $"回复必须原样包含这个词：{reaction.requiredTerm}\n" +
            $"回复还必须原样包含这个词：{reaction.requiredTerm2}\n" +
                $"本次反应必须做到：{categoryInstruction}\n" +
                $"联动规则：{relationshipInstruction}\n" +
            "第一句话必须用下面这段原文开头，一个字都不能改：\n" +
            $"{requiredOpening}\n" +
            $"最近回复，禁止重复句式：\n{recent}\n" +
            $"最近笑点Key，禁止复用：{recentKeys}\n" +
            "只写1到2句口语短句，每句尽量不超过20个汉字，只回应唯一主要特征。保留指定开头，" +
            "必须证明你听到了具体乐器、拍位或旋律高低。语言像录音棚里直接改 Beat：判断短，动作明确。" +
            "动作词优先：留、删、移、换、加、别加、往前、往后、早了、晚了、撞了、抢了、糊了。" +
            "一句评价最多一个音乐概念和一个动作。不要用拟人、空间或支撑类比喻。" +
            "不要复述数据，不要解释原理，不要表扬玩家，不要写成制作报告。不要说“旋律音符”，" +
            "改说“这颗音”或“这下”。禁止使用：支撑点、起始鼓点、使得、更加、原本、从而、" +
            "呈现出、形成了、互相连接、节奏感、饱满和有力、很有感觉、" +
            "能量不错、继续努力、很有潜力、整体、可以加强节奏、太棒、真有天赋、这是基于、" +
            "设计者、创意结果、完美、建议、听感上、给住了、站住了、站稳了、撑起来、托住、" +
            "顶住、呼吸、喘口气、有空间、留空间、锁住了、开始说话、情绪出来了、律动出来了。" +
            "口吻示例只用于学习语气，禁止照抄：Kick 和 Melody 撞了。往后一格。只输出老板台词。";
    }

    private static string BeatBossRequiredOpening(
        BossBeatReactionRequest reaction, bool english)
    {
        if (string.IsNullOrWhiteSpace(reaction.requiredTerm))
            return english ? "LISTEN—" : "听着——";
        if (string.IsNullOrWhiteSpace(reaction.requiredTerm2))
            return reaction.requiredTerm + (english ? "—" : "——");
        if (reaction.source == "MELODY")
            return english
                ? reaction.requiredTerm2 + " AT " + reaction.requiredTerm + "—"
                : reaction.requiredTerm + "的 " + reaction.requiredTerm2 + "——";
        return english
            ? reaction.requiredTerm + " AT " + reaction.requiredTerm2 + "—"
            : reaction.requiredTerm2 + "的 " + reaction.requiredTerm + "——";
    }

    private static string BeatBossCategoryInstruction(string category,
        bool english)
    {
        if (category == "CallOutEmptyBeat" || category == "CallOutEmptyMelody")
            return english
                ? "Say plainly that it is empty and request exactly one first move."
                : "直接指出这里是空的，只要求玩家做一个起手动作。";
        if (category == "CallOutCrowding" || category == "CallOutCollision" ||
            category == "CallOutLowEndMasking")
            return english
                ? "Name what is being covered, crowded, or masked and request one removal."
                : "说清是谁挡住、挤住了谁，并且只要求删掉一处。";
        if (category == "PraiseSpecificLock" ||
            category == "PraiseSpecificPocket")
            return english
                ? "Name the exact matching hit, say it is right, and tell the player to keep it."
                : "点名对上的具体落点，直接说“对”或“准”，再让玩家保留。";
        if (category == "RequestOneConcreteFix")
            return english
                ? "Request exactly one instrument at one concrete step."
                : "只要求增加一种乐器，并给出一个具体拍位。";
        if (category == "NoticeRemovedHit" ||
            category == "NoticeRemovedNote")
            return english
                ? "Explain what became clearer after this exact removal."
                : "说清删掉这一处之后，鼓或旋律具体哪里变清楚了。";
        if (category == "ConnectBeatAndMelody")
            return english
                ? "Explain one direct cause-and-effect link between the beat and melody."
                : "只讲一个 Beat 与 Melody 之间的直接因果关系。";
        return english
            ? "Describe one audible consequence of this exact edit."
            : "只描述这次具体修改造成的一个听感后果。";
    }

    private bool ValidateBeatBossResponse(string response,
        BossBeatReactionRequest reaction, out string rejectReason)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            rejectReason = "empty response";
            return false;
        }
        var requiredOpening = BeatBossRequiredOpening(reaction,
            UsesEnglishContent());
        if (!response.StartsWith(requiredOpening,
                StringComparison.OrdinalIgnoreCase))
        {
            rejectReason = "response missed required concrete opening: " +
                           requiredOpening;
            return false;
        }
        if (!string.IsNullOrWhiteSpace(reaction.requiredTerm) &&
            response.IndexOf(reaction.requiredTerm,
                StringComparison.OrdinalIgnoreCase) < 0)
        {
            rejectReason = "response missed required term: " +
                           reaction.requiredTerm;
            return false;
        }
        if (!string.IsNullOrWhiteSpace(reaction.requiredTerm2) &&
            response.IndexOf(reaction.requiredTerm2,
                StringComparison.OrdinalIgnoreCase) < 0)
        {
            rejectReason = "response missed second required term: " +
                           reaction.requiredTerm2;
            return false;
        }
        if (!GeneratedTextMatchesLanguage(response, UsesEnglishContent()))
        {
            rejectReason = "response language did not match game language";
            return false;
        }
        if (BossSentenceCount(response) > 2)
        {
            rejectReason = "more than two sentences";
            return false;
        }
        var maxLength = UsesEnglishContent() ? 260 : 88;
        if (response.Length > maxLength)
        {
            rejectReason = "response was too long for an in-room reaction";
            return false;
        }
        if (reaction.counterpartRequired &&
            !BeatBossMentionsCounterpart(response, reaction.source))
        {
            rejectReason = "response did not connect Beat and Melody";
            return false;
        }
        if (!BeatBossResponseMatchesCategory(response, reaction.category))
        {
            rejectReason = "response did not behave like " + reaction.category;
            return false;
        }
        if (BossBeatVoicePolicy.TryFindAiMetaphor(response,
                out var aiMetaphor))
        {
            rejectReason = "generic producer metaphor: " + aiMetaphor;
            return false;
        }
        var banned = new[]
        {
            "很有感觉", "能量不错", "继续努力", "很有潜力", "整体来说",
            "可以加强节奏", "太棒", "真有天赋", "good feeling", "nice energy",
            "这是基于", "设计者", "创意结果", "完美", "建议：", "听感上",
            "旋律音符", "支撑点", "起始鼓点", "使得", "更加", "原本",
            "从而", "呈现出", "形成了", "互相连接", "节奏感", "饱满和有力",
            "keep trying", "lots of potential", "amazing", "talent", "overall",
            "designed", "perfectly", "suggestion:", "recommendation"
        };
        for (var index = 0; index < banned.Length; index++)
            if (response.IndexOf(banned[index],
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                rejectReason = "generic banned phrase: " + banned[index];
                return false;
            }
        foreach (var recent in recentBeatBossResponses)
            if (BossResponseSimilarity(response, recent) >= .72f)
            {
                rejectReason = "too similar to a recent beat response";
                return false;
            }
        rejectReason = "";
        return true;
    }

    private static bool BeatBossMentionsCounterpart(string response,
        string source)
    {
        var mentionsBeat = ContainsBossCue(response, "Beat", "鼓", "Kick",
            "Snare", "Hi-Hat", "rhythm", "groove");
        var mentionsMelody = ContainsBossCue(response, "Melody", "旋律",
            "主线", "音符", "phrase", "note");
        if (source == "DRUM") return mentionsMelody;
        if (source == "MELODY") return mentionsBeat;
        if (source == "TEMPO") return mentionsBeat && mentionsMelody;
        return true;
    }

    private static bool BeatBossResponseMatchesCategory(string response,
        string category)
    {
        if (category == "CallOutEmptyBeat" || category == "CallOutEmptyMelody")
            return ContainsBossCue(response, "空", "没有", "empty", "nothing");
        if (category == "CallOutCrowding" || category == "CallOutCollision" ||
            category == "CallOutLowEndMasking")
            return ContainsBossCue(response, "挤", "满", "密", "挡", "抢", "盖",
                "crowd", "dense", "mask", "fight", "cover");
        if (category == "PraiseSpecificLock" || category == "PraiseSpecificPocket")
            return ContainsBossCue(response, "一起", "对上", "同时", "准", "位置对",
                "可以留", "right", "same hit", "together", "keep it");
        if (category == "RequestOneConcreteFix")
            return ContainsBossCue(response, "一颗", "一个", "加", "放", "one",
                "add", "place");
        if (category == "NoticeRemovedHit" || category == "NoticeRemovedNote")
            return ContainsBossCue(response, "删", "拿掉", "少了", "清楚", "remove",
                "without", "clear");
        if (category == "ConnectBeatAndMelody")
            return ContainsBossCue(response, "因为", "所以", "跟着", "同时", "撞",
                "抢", "挡", "赶", "拖", "跟不上", "because", "so", "with",
                "collide", "cover", "rush", "drag");
        return true;
    }

    private void RememberBeatBossResponse(string response, string jokeKey)
    {
        if (!string.IsNullOrWhiteSpace(response))
        {
            recentBeatBossResponses.Enqueue(response);
            while (recentBeatBossResponses.Count > RecentBeatBossResponseLimit)
                recentBeatBossResponses.Dequeue();
        }
        if (!string.IsNullOrWhiteSpace(jokeKey))
        {
            recentBeatBossJokeKeys.Enqueue(jokeKey);
            while (recentBeatBossJokeKeys.Count > RecentBeatBossResponseLimit)
                recentBeatBossJokeKeys.Dequeue();
        }
        DemoPreferences.SaveBeatBossResponseMemory(
            recentBeatBossResponses.ToArray(),
            recentBeatBossJokeKeys.ToArray());
    }

    private void LoadBeatBossReactionMemory()
    {
        DemoPreferences.LoadBeatBossResponseMemory(out var responses,
            out var jokeKeys);
        recentBeatBossResponses.Clear();
        recentBeatBossJokeKeys.Clear();
        var responseStart = Mathf.Max(0,
            responses.Length - RecentBeatBossResponseLimit);
        for (var index = responseStart; index < responses.Length; index++)
            if (!string.IsNullOrWhiteSpace(responses[index]))
                recentBeatBossResponses.Enqueue(responses[index]);
        var jokeStart = Mathf.Max(0,
            jokeKeys.Length - RecentBeatBossResponseLimit);
        for (var index = jokeStart; index < jokeKeys.Length; index++)
            if (!string.IsNullOrWhiteSpace(jokeKeys[index]))
                recentBeatBossJokeKeys.Enqueue(jokeKeys[index]);
    }

    private static void LogBeatBossResponse(string source, bool accepted,
        string rejectReason, string response)
    {
        Debug.Log($"[BEAT BOSS RESPONSE]\nSource: {source}" +
                  $"\nAccepted: {accepted}" +
                  (string.IsNullOrWhiteSpace(rejectReason)
                      ? "" : $"\nRejectReason: {rejectReason}") +
                  $"\n“{response}”");
    }

    private void ResetBeatBossReactionState()
    {
        if (beatBossActiveRequest != null)
        {
            beatBossActiveRequest.Abort();
            beatBossActiveRequest = null;
        }
        beatBossReactionGeneration++;
        beatBossAiTrace = "BOSS // IDLE";
        beatBossMelodyWaitMentioned = false;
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
        if (EmoRapBeatTaskActive)
            return "EMO RAP // " + EmoRapBrief;
        return Loc("beat.boss.opening_guidance");
    }

    private bool ShouldShowMelodyKeyboardReminder()
    {
        if (stage != Stage.Beat || melodyPadMode ||
            melodyPadPreviewHitCount > 0)
            return false;
        if (AnalyzeMelody().noteCount > 0)
            return false;
        return beatPreviewHitCount > 0 || beatboxMode || beatEvents.Count > 0;
    }

    private void DrawBeatBossHeader()
    {
        // Keep the metal header visible. The previous full-width black overlay
        // made the boss strip look pasted on top of the machine and also left
        // a large empty block whenever the intro comic portrait failed to crop.
        // The strip is intentionally taller than the first pass and gives the
        // portrait a square frame. The old 184x87 image slot stretched the
        // boss horizontally and left the actual feedback feeling cramped.
        var portrait = BeatPlateRect(49f, 123f, 146f, 148f);
        var feedback = BeatPlateRect(207f, 123f, 625f, 148f);
        var bpm = BeatPlateRect(851f, 123f, 333f, 148f);
        // Keep all four header instruments on the same top and bottom rails.
        // The DNA content uses a compact four-row layout inside this chassis.
        var patternReadout = BeatPlateRect(1209f, 123f, 406f, 148f);

        var recordingActive = beatboxMode || melodyPadMode;
        DrawBeatBossModule(portrait, recordingActive ? beatRose : beatIce);
        DrawBeatBossModule(feedback, beatIce);
        DrawBeatBossModule(bpm, beatLavender);
        // The rightmost header screen is the dedicated Melody DNA instrument.
        // Keeping it here prevents the score overlay from covering the bottom
        // SAVE BEAT / RECORD hardware button.
        DrawMelodyDnaPanel(patternReadout);

        var portraitSize = Mathf.Min(portrait.width - 14f,
            portrait.height - 31f);
        var portraitImage = new Rect(
            portrait.center.x - portraitSize * .5f,
            portrait.y + 24f,
            portraitSize,
            portraitSize);
        DrawBeatBossPortrait(portraitImage);
        GUI.color = recordingActive ? beatRose : beatIce;
        GUI.Label(new Rect(portrait.x + 8f, portrait.y + 2f,
            portrait.width - 16f, 18f), SettingsText("老板 // 在线", "BOSS // LIVE"),
            beatHardwareSmallLabelStyle);

        GUI.color = new Color(.92f, .88f, .95f);
        GUI.Label(new Rect(feedback.x + 14f, feedback.y + 7f,
            feedback.width - 150f, 20f), "UNDERGO // BEAT LAB",
            beatHardwareSmallLabelStyle);
        if (recordingActive)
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
        var openingGuidance = beatBossFeedback == BuildOpeningBeatGuidance();
        var showMelodyReminder = ShouldShowMelodyKeyboardReminder();
        var feedbackStyle = new GUIStyle(smallStyle)
        {
            fontSize = openingGuidance ? 11 : 13,
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = openingGuidance
                ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 4, 0, 0)
        };
        var feedbackTextRect = new Rect(feedback.x + 14f,
            feedback.y + (openingGuidance ? 27f : 31f),
            feedback.width - 28f,
            feedback.height - (openingGuidance ? 30f :
                showMelodyReminder ? 64f : 38f));
        if (openingGuidance)
        {
            var fullGuidance = new GUIContent(beatBossFeedback);
            while (feedbackStyle.fontSize > 8 &&
                   feedbackStyle.CalcHeight(fullGuidance,
                       feedbackTextRect.width) > feedbackTextRect.height)
                feedbackStyle.fontSize--;
        }
        GUI.color = Color.white;
        GUI.Label(feedbackTextRect, VisibleBeatBossFeedback(), feedbackStyle);
        if (showMelodyReminder)
        {
            var reminder = new Rect(feedback.x + 13f,
                feedback.yMax - 31f, feedback.width - 26f, 22f);
            GUI.color = new Color(.005f, .008f, .016f, .92f);
            GUI.DrawTexture(reminder, whiteTexture);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .36f);
            DrawOutline(reminder, 1f);
            var reminderStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(4, 4, 0, 0)
            };
            GUI.color = beatIce;
            GUI.Label(reminder, Loc("beat.boss.melody_keys_reminder"),
                reminderStyle);
            GUI.color = Color.white;
        }
        if (Debug.isDebugBuild && !showMelodyReminder)
        {
            var traceStyle = new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.LowerRight,
                fontSize = 7
            };
            GUI.color = beatBossAiTrace.Contains("FRESH RESPONSE") ? acid :
                beatBossAiTrace.Contains("LISTENING") ||
                beatBossAiTrace.Contains("QUEUED") ? beatIce : beatRose;
            GUI.Label(new Rect(feedback.x + 14f, feedback.yMax - 17f,
                feedback.width - 28f, 13f), beatBossAiTrace, traceStyle);
            GUI.color = Color.white;
        }

        DrawBeatHeaderBpmControl(bpm);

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
        GUI.Label(destination, SettingsText("老板", "BOSS"), phoneNavStyle);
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
        var labelWidth = 72f;
        GUI.color = beatRose;
        GUI.Label(new Rect(rect.x, rect.y, labelWidth, rect.height),
            melodyPadMode ? $"MELODY {melodyPadEvents.Count:00}" :
            $"DRUMS {beatEvents.Count:00}", beatHardwareSmallLabelStyle);

        const int segmentCount = 8;
        const float gap = 2f;
        var meterX = rect.x + labelWidth;
        var segmentWidth = (rect.xMax - meterX - gap * (segmentCount - 1)) /
                           segmentCount;
        var inputLevel = melodyPadMode ? melodyPadInputLevel : beatPadInputLevel;
        var activeSegments = Mathf.CeilToInt(inputLevel * segmentCount);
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
        const string inputControlName = "BeatHeaderBpmInput";
        var title = new Rect(rect.x + 15f, rect.y + 8f,
            rect.width - 30f, 17f);
        const float buttonSize = 54f;
        var controlY = rect.y + 43f;
        var minus = new Rect(rect.x + 15f, controlY, buttonSize, buttonSize);
        var plus = new Rect(rect.xMax - 15f - buttonSize, controlY,
            buttonSize, buttonSize);
        // Keep the emphasized readout taller than the step buttons without
        // letting its lower edge hang beneath the surrounding control row.
        var value = new Rect(minus.xMax + 10f, rect.y + 34f,
            plus.x - minus.xMax - 20f, 76f);
        var wasEnabled = GUI.enabled;
        var interactive = wasEnabled && !beatboxMode && !melodyPadMode &&
                          !BackboardBeatArrangementLocked;

        GUI.color = beatLavender;
        var titleStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        GUI.Label(title, SettingsText("速度 // BPM", "TEMPO // BPM"),
            titleStyle);

        GUI.enabled = interactive;
        if (DrawBeatHeaderStepButton(minus, "-"))
            ChangeBeatBpm(-5);
        if (DrawBeatHeaderStepButton(plus, "+"))
            ChangeBeatBpm(5);

        var focused = GUI.GetNameOfFocusedControl() == inputControlName;
        if (!focused && (!beatHeaderBpmInputFocused ||
                         beatHeaderBpmInputBeatIndex != beatIndex))
        {
            beatHeaderBpmInput = beatBpms[beatIndex].ToString();
            beatHeaderBpmInputBeatIndex = beatIndex;
        }

        GUI.color = new Color(.008f, .012f, .025f, .96f);
        GUI.DrawTexture(value, whiteTexture);
        GUI.color = focused ? beatIce : new Color(beatLavender.r,
            beatLavender.g, beatLavender.b, .62f);
        DrawOutline(value, focused ? 2f : 1f);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            focused ? .08f : .025f);
        GUI.DrawTexture(new Rect(value.x + 4f, value.y + 4f,
            value.width - 8f, value.height - 8f), whiteTexture);

        var inputRect = new Rect(value.x + 7f, value.y + 6f,
            value.width - 14f, 45f);
        var suffixRect = new Rect(value.x + 7f, value.y + 49f,
            value.width - 14f, 20f);
        var inputStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 27,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        inputStyle.normal.background = null;
        inputStyle.hover.background = null;
        inputStyle.focused.background = null;
        inputStyle.active.background = null;
        inputStyle.normal.textColor = beatLavender;
        inputStyle.hover.textColor = beatIce;
        inputStyle.focused.textColor = beatIce;

        GUI.color = Color.white;
        GUI.SetNextControlName(inputControlName);
        var edited = GUI.TextField(inputRect, beatHeaderBpmInput, 3,
            inputStyle);
        var digits = "";
        for (var i = 0; i < edited.Length; i++)
            if (char.IsDigit(edited[i])) digits += edited[i];
        beatHeaderBpmInput = digits;
        GUI.color = focused ? beatIce : beatLavender;
        GUI.Label(suffixRect, "BPM", new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        });

        focused = GUI.GetNameOfFocusedControl() == inputControlName;
        if (int.TryParse(digits, out var enteredBpm) && enteredBpm >= 60 &&
            enteredBpm <= 200 && enteredBpm != beatBpms[beatIndex])
            SetBeatBpm(enteredBpm);

        if (focused && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitBeatHeaderBpmInput();
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            Event.current.Use();
            focused = false;
        }
        else if (beatHeaderBpmInputFocused && !focused)
        {
            CommitBeatHeaderBpmInput();
        }
        beatHeaderBpmInputFocused = focused;
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

    private void CommitBeatHeaderBpmInput()
    {
        if (int.TryParse(beatHeaderBpmInput, out var enteredBpm))
            SetBeatBpm(Mathf.Clamp(enteredBpm, 60, 200));
        beatHeaderBpmInput = beatBpms[beatIndex].ToString();
        beatHeaderBpmInputBeatIndex = beatIndex;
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
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void ChangeBeatBpm(int delta)
    {
        if (BackboardBeatArrangementLocked) return;
        SetBeatBpm(Mathf.Clamp(beatBpms[beatIndex] + delta, 60, 200));
    }

    private void SetBeatBpm(int next)
    {
        if (BackboardBeatArrangementLocked) return;
        var previous = beatBpms[beatIndex];
        if (next == previous) return;
        beatBpms[beatIndex] = next;
        beatPadBpm = next;
        RebuildBeat();
        RequestBeatBossTempoReaction(previous, next);
        status = $"TEMPO · {next} BPM";
    }

    private void RequestBeatBossTempoReaction(int previous, int next)
    {
        var beat = AnalyzeBeat();
        var melody = AnalyzeMelody();
        var raised = next > previous;
        var fallback = new BossComment
        {
            comment = raised
                ? SettingsText(
                    $"{next} BPM 快了，鼓在赶旋律。",
                    $"AT {next} BPM, THE DRUMS RUSH THE MELODY.")
                : SettingsText(
                    $"{next} BPM 慢了，旋律尾音有点拖。",
                    $"AT {next} BPM, THE MELODY TAIL DRAGS BEHIND THE DRUMS."),
            advice = raised
                ? SettingsText("先别加音符，播放一圈听旋律有没有开始赶。",
                    "DON'T ADD NOTES YET; PLAY ONE LOOP AND CHECK WHETHER THE MELODY RUSHES.")
                : SettingsText("先听一圈；如果主线拖拍，再缩短一个长音。",
                    "PLAY ONE LOOP; IF THE PHRASE DRAGS, SHORTEN ONE LONG NOTE.")
        };
        SetArrangementResponse("MELODY RESPONSE",
            raised ? "↑ RUSHING" : "↓ DRAGGING",
            raised ? "DRUMS RUSH MELODY" : "MELODY TAIL DRAGS",
            raised ? -1 : 1);
        var request = NewBeatReaction("TEMPO",
            $"CHANGED TEMPO FROM {previous} BPM TO {next} BPM", fallback,
            beat, melody);
        request.primaryFeature = raised ? "TempoRaised" : "TempoLowered";
        request.category = "ConnectBeatAndMelody";
        request.focus = $"{previous} → {next} BPM";
        request.requiredTerm = $"{next} BPM";
        request.jokeKey = raised ? "tempo_pressure" : "tempo_space";
        request.reason = raised
            ? "faster playhead makes the drums rush the melody"
            : "slower playhead makes the melody tail drag";
        request.facts += raised
            ? "; PrimaryReason=faster playhead makes the drums rush the melody"
            : "; PrimaryReason=slower playhead makes the melody tail drag";
        QueueBeatBossReaction(request);
    }

    private static Rect BeatDrumRecordButtonRect()
        => BeatPlateRect(206f, 780f, 168f, 116f);

    private void DrawBeatPadButton()
    {
        // The physical RECORD DRUMS key is baked into BeatHardwarePlateBaked.
        // Runtime drawing is limited to interaction/recording feedback so the
        // control remains part of the machine instead of looking like an overlay.
        var rect = BeatDrumRecordButtonRect();
        var face = BeatPlateRect(218f, 790f, 144f, 94f);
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
                drawnFace.width - 24f, drawnFace.height),
                Loc("beat.control.stop_drums"),
                recordingLabelStyle);
        }
        else
        {
            DrawBeatLocalizedHardwareCaption(
                BeatPlateRect(260f, 798f, 94f, 66f),
                Loc("beat.control.record_drums"), beatRose, 12);
        }
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, new GUIContent("", SettingsText(
                beatboxMode ? "停止录制并写入 16 格" : "录制键盘鼓点并写入 16 格",
                beatboxMode ? "Stop and write to 16 steps" : "Record drums to 16 steps")),
                GUIStyle.none))
        {
            if (beatboxMode) StopBeatboxRecording();
            else StartBeatboxRecording();
        }
    }
}
