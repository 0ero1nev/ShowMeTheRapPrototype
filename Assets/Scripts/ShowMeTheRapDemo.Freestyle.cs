using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string FreestyleRadioBgmResource =
        "Audio/Freestyle/UndergroundRadio";

    private enum FreestylePhase
    {
        Intro,
        Writing,
        Feedback,
        BarsLocked,
        OneTake,
        Result
    }

    private enum FreestyleHostReaction
    {
        GoodHit,
        FireBar,
        WeakBar,
        MissedWord,
        TimeUp
    }

    private readonly FreestyleScoreConfig freestyleScoreConfig =
        new FreestyleScoreConfig();
    private List<FreestyleWord> freestyleWords = new List<FreestyleWord>();
    private readonly List<FreestyleBarAnalysis> freestyleAnalyses =
        new List<FreestyleBarAnalysis>();
    private readonly string[] freestyleBars = new string[4];
    private readonly List<string> freestyleCrowdReactions =
        new List<string>();
    private FreestylePhase freestylePhase = FreestylePhase.Intro;
    private FreestyleHostReaction freestyleHostReaction =
        FreestyleHostReaction.GoodHit;
    private int freestyleRound;
    private string freestyleInput = "";
    private bool freestyleSkipAvailable = true;
    private bool freestyleSkipUsed;
    private int freestyleCombo;
    private int freestyleBestCombo;
    private float freestyleRoundEndsAt;
    private float freestyleFeedbackStartedAt;
    private float freestyleIntroStartedAt;
    private int freestyleHostLastVisibleCount;
    private float freestyleResultStartedAt;
    private string freestyleFeedbackHeadline = "";
    private string freestyleFeedbackDetail = "";
    private bool freestyleInputFocusPending;
    private int freestyleRetryRemaining = 1;
    private bool freestyleTakeStallDetected;
    private bool freestyleTakeRecovered;
    private bool freestyleTakeVoiceSeen;
    private float freestyleTakeLastVoiceAt;
    private float freestyleTakeRecoveryVoiceSeconds;
    private int freestyleWordCraftScore;
    private int freestyleRhymeScore;
    private int freestyleFlowResult;
    private int freestyleDeliveryResult;
    private int freestyleFinalScore;
    private string freestyleGrade = "D";
    private Texture2D freestyleHostReactionsTexture;
    private AudioClip freestyleRadioBgmClip;
    private AudioSource freestyleRadioBgmSource;
    private AudioSource freestyleTypingSfxSource;
    private AudioClip freestyleTypingBlipClip;
    private AudioSource freestyleReactionSfxSource;
    private AudioClip freestyleSuccessSparkClip;
    private AudioClip freestyleSuccessFireClip;
    private AudioClip freestyleSuccessCrowdClip;
    private AudioClip freestyleFailWeakClip;
    private AudioClip freestyleFailMissedClip;
    private AudioClip freestyleFailTimeUpClip;
    private GUIStyle freestyleHeaderStyle;
    private GUIStyle freestyleWordStyle;
    private GUIStyle freestylePanelTitleStyle;
    private GUIStyle freestyleBodyStyle;
    private GUIStyle freestyleButtonStyle;
    private GUIStyle freestyleInputStyle;
    private GUIStyle freestyleRuleTitleStyle;
    private GUIStyle freestyleRuleDetailStyle;
    private GUIStyle freestyleActionMetaStyle;
    private GUIStyle freestyleActionLabelStyle;

    private void StartFreestyleInvite()
    {
        CancelRecordingForNavigation();
        careerEventPending = false;
        careerEventResolved = false;
        phoneOpen = false;
        selectedPublisher = -1;
        stage = Stage.Freestyle;
        freestylePhase = FreestylePhase.Intro;
        freestyleIntroStartedAt = Time.unscaledTime;
        freestyleHostLastVisibleCount = 0;
        freestyleWords = FreestyleWordCatalog.BuildRound(Environment.TickCount);
        freestyleAnalyses.Clear();
        freestyleCrowdReactions.Clear();
        for (var index = 0; index < freestyleBars.Length; index++)
            freestyleBars[index] = "";
        freestyleRound = 0;
        freestyleInput = "";
        freestyleSkipAvailable = true;
        freestyleSkipUsed = false;
        freestyleCombo = 0;
        freestyleBestCombo = 0;
        freestyleRetryRemaining = 1;
        freestyleTakeRecovered = false;
        freestyleTakeStallDetected = false;
        freestyleTakeVoiceSeen = false;
        freestyleFeedbackHeadline = "";
        freestyleFeedbackDetail = "";
        freestyleFinalScore = 0;
        beatIndex = 1;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Stop();
        EnsureFreestyleTypingAudio();
        PlayFreestyleRadioBgm(true);
        status = Loc("freestyle.status.invite");
    }

    private void StartFreestyleWriting()
    {
        freestylePhase = FreestylePhase.Writing;
        freestyleRound = 0;
        BeginFreestyleRound();
    }

    private void BeginFreestyleRound()
    {
        freestyleInput = "";
        freestyleRoundEndsAt = Time.unscaledTime +
                               freestyleScoreConfig.secondsPerBar;
        freestyleInputFocusPending = true;
        freestyleHostReaction = FreestyleHostReaction.GoodHit;
        status = LocFormat("freestyle.status.round", freestyleRound + 1,
            freestyleScoreConfig.barsPerSession,
            freestyleScoreConfig.secondsPerBar);
    }

    private void UpdateFreestyle()
    {
        if (stage != Stage.Freestyle)
        {
            StopFreestyleRadioBgm();
            return;
        }

        if (freestylePhase == FreestylePhase.Writing &&
            Time.unscaledTime >= freestyleRoundEndsAt)
        {
            LockFreestyleBar(true);
            return;
        }

        if (freestylePhase == FreestylePhase.Feedback &&
            Time.unscaledTime - freestyleFeedbackStartedAt >= 2.35f)
        {
            AdvanceFreestyleAfterFeedback();
            return;
        }

        if (freestylePhase != FreestylePhase.OneTake || !isRecording)
            return;

        if (Time.time - recordStartedAt >= 32f)
        {
            StopRecording();
            return;
        }

        var voiced = flowVoiceGateOpen && liveInputLikelyVoice &&
                     liveInputLevel > .014f;
        if (voiced)
        {
            if (!freestyleTakeVoiceSeen)
            {
                freestyleTakeVoiceSeen = true;
                freestyleTakeLastVoiceAt = Time.unscaledTime;
            }
            if (freestyleTakeStallDetected && !freestyleTakeRecovered)
            {
                freestyleTakeRecoveryVoiceSeconds += Time.unscaledDeltaTime;
                if (freestyleTakeRecoveryVoiceSeconds >= 1.25f)
                    freestyleTakeRecovered = true;
            }
            freestyleTakeLastVoiceAt = Time.unscaledTime;
        }
        else if (freestyleTakeVoiceSeen && !freestyleTakeStallDetected &&
                 Time.unscaledTime - freestyleTakeLastVoiceAt >= 1.15f)
        {
            freestyleTakeStallDetected = true;
            freestyleTakeRecoveryVoiceSeconds = 0f;
        }
    }

    private void LockFreestyleBar(bool timedOut)
    {
        if (freestylePhase != FreestylePhase.Writing ||
            freestyleRound < 0 || freestyleRound >= freestyleWords.Count)
            return;

        var word = freestyleWords[freestyleRound];
        var line = (freestyleInput ?? "").Trim();
        var analysis = FreestyleBarAnalyzer.Analyze(word, line,
            freestyleScoreConfig);
        analysis.timedOut = timedOut;
        if (freestyleRound > 0 && !string.IsNullOrWhiteSpace(line) &&
            !string.IsNullOrWhiteSpace(freestyleBars[freestyleRound - 1]))
        {
            analysis.rhymeBonus = FreestyleLinesRhyme(
                freestyleBars[freestyleRound - 1], line)
                ? freestyleScoreConfig.maximumRhymeBonus : 0f;
            FreestyleBarAnalyzer.RecalculateTotal(analysis, word,
                freestyleScoreConfig);
        }

        freestyleBars[freestyleRound] = line;
        freestyleAnalyses.Add(analysis);
        if (analysis.wordPresent && analysis.meaningfulUse)
        {
            freestyleCombo++;
            freestyleBestCombo = Mathf.Max(freestyleBestCombo,
                freestyleCombo);
        }
        else
        {
            freestyleCombo = 0;
        }

        ConfigureFreestyleFeedback(analysis, timedOut);
        LogFreestyleBarAnalysis(analysis, word);
        freestylePhase = FreestylePhase.Feedback;
        freestyleFeedbackStartedAt = Time.unscaledTime;
    }

    private void ConfigureFreestyleFeedback(FreestyleBarAnalysis analysis,
        bool timedOut)
    {
        if (timedOut && string.IsNullOrWhiteSpace(analysis.playerLine))
        {
            freestyleHostReaction = FreestyleHostReaction.TimeUp;
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = Loc("freestyle.feedback.time_up");
            freestyleFeedbackDetail = Loc(
                "freestyle.feedback.time_up_detail");
            return;
        }

        if (!analysis.wordPresent)
        {
            freestyleHostReaction = FreestyleHostReaction.MissedWord;
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = Loc("freestyle.feedback.word_missed");
            freestyleFeedbackDetail = FreestyleFeedbackWithRhyme(
                Loc("freestyle.feedback.word_missed_detail"), analysis);
            return;
        }

        if (!analysis.meaningfulUse)
        {
            freestyleHostReaction = FreestyleHostReaction.MissedWord;
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = Loc("freestyle.feedback.no_bar");
            freestyleFeedbackDetail = FreestyleFeedbackWithRhyme(
                analysis.repetitiveSpam
                ? Loc("freestyle.feedback.spam")
                : Loc("freestyle.feedback.incoherent"), analysis);
            return;
        }

        if (analysis.creativeUse)
        {
            freestyleHostReaction = FreestyleHostReaction.FireBar;
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = LocFormat("freestyle.feedback.fire",
                Mathf.RoundToInt(analysis.wordplayScore));
            freestyleFeedbackDetail = analysis.rhymeBonus > 0f
                ? LocFormat("freestyle.feedback.fire_rhyme",
                    Mathf.RoundToInt(analysis.rhymeBonus), freestyleCombo)
                : LocFormat("freestyle.feedback.fire_combo", freestyleCombo);
            return;
        }

        freestyleHostReaction = analysis.barQualityScore >= 11f
            ? FreestyleHostReaction.GoodHit
            : FreestyleHostReaction.WeakBar;
        PlayFreestyleReactionSfx(freestyleHostReaction);
        freestyleFeedbackHeadline = Loc("freestyle.feedback.word_hit");
        freestyleFeedbackDetail = analysis.rhymeBonus > 0f
            ? LocFormat("freestyle.feedback.rhyme_combo",
                Mathf.RoundToInt(analysis.rhymeBonus), freestyleCombo)
            : LocFormat("freestyle.feedback.coherent", freestyleCombo);
    }

    private void AdvanceFreestyleAfterFeedback()
    {
        if (freestyleRound + 1 >= freestyleScoreConfig.barsPerSession)
        {
            freestylePhase = FreestylePhase.BarsLocked;
            lyrics = string.Join("\n", freestyleBars);
            status = Loc("freestyle.status.bars_locked");
            return;
        }

        freestyleRound++;
        freestylePhase = FreestylePhase.Writing;
        BeginFreestyleRound();
    }

    private void SkipFreestyleWord()
    {
        if (freestylePhase != FreestylePhase.Writing ||
            !freestyleSkipAvailable) return;
        var used = new HashSet<string>();
        foreach (var word in freestyleWords) used.Add(word.id);
        var current = freestyleWords[freestyleRound];
        var replacement = FreestyleWordCatalog.ReplacementFor(current, used,
            Environment.TickCount ^ freestyleRound * 7919);
        freestyleWords[freestyleRound] = replacement;
        freestyleSkipAvailable = false;
        freestyleSkipUsed = true;
        freestyleCombo = 0;
        freestyleInput = "";
        freestyleRoundEndsAt = Time.unscaledTime +
                               freestyleScoreConfig.secondsPerBar;
        freestyleHostReaction = FreestyleHostReaction.MissedWord;
        freestyleInputFocusPending = true;
        status = LocFormat("freestyle.status.skip_used",
            UsesEnglishContent() ? replacement.wordEN : replacement.wordCN);
    }

    private void PrepareFreestyleOneTake()
    {
        if (freestylePhase != FreestylePhase.BarsLocked) return;
        StopFreestyleRadioBgm();
        freestylePhase = FreestylePhase.OneTake;
        freestyleRetryRemaining = 1;
        freestyleTakeRecovered = false;
        freestyleTakeStallDetected = false;
        freestyleTakeVoiceSeen = false;
        freestyleTakeRecoveryVoiceSeconds = 0f;
        transcriptionUsesLyricGuide = true;
        vocalContentMode = 1;
        liveTranscript = "";
        liveConfirmedTranscript = "";
        liveTentativeTranscript = "";
        livePreviousHypothesis = "";
        transcribedLyrics = "";
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        beatIndex = 1;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Stop();
        StartQwenLiveServer();
        BeginMicrophoneWarmup();
        status = Loc("freestyle.status.one_take");
    }

    private void StartFreestyleTake(bool retry)
    {
        if (freestylePhase != FreestylePhase.OneTake || isRecording ||
            isArmingRecording) return;
        if (retry)
        {
            if (freestyleRetryRemaining <= 0) return;
            freestyleRetryRemaining--;
        }
        freestyleTakeRecovered = false;
        freestyleTakeStallDetected = false;
        freestyleTakeVoiceSeen = false;
        freestyleTakeRecoveryVoiceSeconds = 0f;
        freestyleTakeLastVoiceAt = Time.unscaledTime;
        StartRecording();
    }

    private void FinalizeFreestyleResult()
    {
        if (isRecording || isArmingRecording || isTranscribing ||
            vocalClip == null) return;
        FinalizeVocalPerformanceScores();

        var craftTotal = 0f;
        var rhymeTotal = 0f;
        foreach (var analysis in freestyleAnalyses)
        {
            craftTotal += analysis.wordUseScore + analysis.barQualityScore +
                          analysis.wordplayScore;
            rhymeTotal += analysis.rhymeBonus;
        }
        var barCount = Mathf.Max(1, freestyleAnalyses.Count);
        freestyleWordCraftScore = Mathf.Clamp(Mathf.RoundToInt(
            craftTotal / (barCount * 50f) * 100f), 0, 100);
        freestyleRhymeScore = Mathf.Clamp(Mathf.RoundToInt(
            rhymeTotal / (Mathf.Max(1, barCount - 1) *
                          freestyleScoreConfig.maximumRhymeBonus) * 100f), 0, 100);
        // A four-bar one-take may contain smooth phrases with too few sharp
        // onsets for the generic timing detector. Keep timing meaningful, but
        // do not let a missing onset sample cut an otherwise valid Flow in half.
        var timingEvidence = flowRhythmAttempts > 0
            ? recordingTimingScore : recordingRhythmScore;
        freestyleFlowResult = Mathf.Clamp(Mathf.RoundToInt(
            recordingFlowScore * .55f + recordingRhythmScore * .25f +
            timingEvidence * .20f), 0, 100);
        freestyleDeliveryResult = Mathf.Clamp(recordingPerformanceScore, 0, 100);

        var weighted = freestyleWordCraftScore *
                           freestyleScoreConfig.wordCraftWeight +
                       freestyleRhymeScore * freestyleScoreConfig.rhymeWeight +
                       freestyleFlowResult * freestyleScoreConfig.flowWeight +
                       freestyleDeliveryResult *
                           freestyleScoreConfig.deliveryWeight;
        if (freestyleTakeRecovered)
            weighted += freestyleScoreConfig.recoveryBonus;
        freestyleFinalScore = Mathf.Clamp(Mathf.RoundToInt(weighted), 0, 100);
        freestyleGrade = freestyleFinalScore >= 90 ? "S" :
            freestyleFinalScore >= 78 ? "A" :
            freestyleFinalScore >= 64 ? "B" :
            freestyleFinalScore >= 48 ? "C" : "D";
        BuildFreestyleCrowdReactions();
        freestylePhase = FreestylePhase.Result;
        freestyleResultStartedAt = Time.unscaledTime;
        beatSource.Stop();
        PlayFreestyleRadioBgm(true);
        PlayFreestyleResultSfx();
        status = LocFormat("freestyle.status.result", freestyleFinalScore,
            freestyleGrade);
        Debug.Log($"[FREESTYLE RESULT] Score={freestyleFinalScore} Grade={freestyleGrade} " +
                  $"WordCraft={freestyleWordCraftScore} Rhyme={freestyleRhymeScore} " +
                  $"Flow={freestyleFlowResult} Delivery={freestyleDeliveryResult} " +
                  $"Voice={flowDetectedVoiceSeconds:0.00}s/{vocalClip.length:0.00}s " +
                  $"RhythmAttempts={flowRhythmAttempts} Recovery={freestyleTakeRecovered}");
    }

    private void BuildFreestyleCrowdReactions()
    {
        freestyleCrowdReactions.Clear();
        if (freestyleFinalScore >= 78)
        {
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.high.0"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.high.1"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.high.2"));
        }
        else if (freestyleFinalScore >= 55)
        {
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.mid.0"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.mid.1"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.mid.2"));
        }
        else
        {
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.low.0"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.low.1"));
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.low.2"));
        }

        var weirdHit = false;
        var spam = false;
        for (var index = 0; index < freestyleAnalyses.Count; index++)
        {
            var analysis = freestyleAnalyses[index];
            spam |= analysis.repetitiveSpam;
            if (index < freestyleWords.Count &&
                freestyleWords[index].difficulty == FreestyleWordDifficulty.Weird &&
                analysis.wordplayScore >= 12f)
                weirdHit = true;
        }
        if (weirdHit)
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.weird"));
        if (spam)
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.spam"));
        if (freestyleTakeRecovered)
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.recovery"));
        if (!freestyleSkipUsed && freestyleAnalyses.Count == 4 &&
            freestyleAnalyses.TrueForAll(value => value.meaningfulUse))
            freestyleCrowdReactions.Add(Loc("freestyle.crowd.all_four"));
        while (freestyleCrowdReactions.Count > 6)
            freestyleCrowdReactions.RemoveAt(
                freestyleCrowdReactions.Count - 1);
    }

    private void FinishFreestyleChallenge()
    {
        StopFreestyleRadioBgm();
        var fanReward = 7 + Mathf.Max(0, (freestyleFinalScore - 50) / 5);
        cash += 80;
        fans += fanReward;
        labelHealth = Mathf.Clamp(labelHealth +
            (freestyleFinalScore >= 64 ? 4 : 1), 0, 100);
        careerEventPending = false;
        careerEventResolved = false;
        careerEventResult = "";
        stage = Stage.Brief;
        phoneOpen = false;
        taskUnread = true;
        contactsUnread = true;
        StopMicrophoneInput();
        status = LocFormat("freestyle.status.complete", fanReward);
    }

    private void ExitFreestyleToStudio()
    {
        if (freestylePhase != FreestylePhase.Intro &&
            freestylePhase != FreestylePhase.Result)
        {
            status = Loc("freestyle.status.in_progress");
            return;
        }
        StopFreestyleRadioBgm();
        CancelRecordingForNavigation();
        stage = Stage.Brief;
        phoneOpen = false;
        status = Loc("freestyle.status.back");
    }

    private void PlayFreestyleRadioBgm(bool restart)
    {
        if (freestyleRadioBgmSource == null)
        {
            freestyleRadioBgmSource = gameObject.AddComponent<AudioSource>();
            freestyleRadioBgmSource.playOnAwake = false;
            freestyleRadioBgmSource.loop = true;
            freestyleRadioBgmSource.spatialBlend = 0f;
            freestyleRadioBgmSource.volume = .24f;
        }
        if (freestyleRadioBgmClip == null)
            freestyleRadioBgmClip = Resources.Load<AudioClip>(
                FreestyleRadioBgmResource);
        if (freestyleRadioBgmClip == null)
        {
            Debug.LogWarning("[FREESTYLE] Radio BGM resource was not found: " +
                             FreestyleRadioBgmResource);
            return;
        }

        if (freestyleRadioBgmSource.clip != freestyleRadioBgmClip)
            freestyleRadioBgmSource.clip = freestyleRadioBgmClip;
        if (restart)
            freestyleRadioBgmSource.time = 0f;
        if (!freestyleRadioBgmSource.isPlaying)
            freestyleRadioBgmSource.Play();
    }

    private void StopFreestyleRadioBgm()
    {
        if (freestyleRadioBgmSource == null ||
            !freestyleRadioBgmSource.isPlaying) return;
        freestyleRadioBgmSource.Stop();
        freestyleRadioBgmSource.time = 0f;
    }

    private void EnsureFreestyleReactionAudio()
    {
        if (freestyleReactionSfxSource == null)
        {
            freestyleReactionSfxSource = gameObject.AddComponent<AudioSource>();
            freestyleReactionSfxSource.playOnAwake = false;
            freestyleReactionSfxSource.loop = false;
            freestyleReactionSfxSource.spatialBlend = 0f;
            // These are short UI-like radio stingers. Keep them in front of
            // the continuous radio bed and let them survive a paused listener.
            freestyleReactionSfxSource.volume = 1f;
            freestyleReactionSfxSource.pitch = 1f;
            freestyleReactionSfxSource.priority = 16;
            freestyleReactionSfxSource.ignoreListenerPause = true;
            freestyleReactionSfxSource.mute = false;
        }
        if (freestyleSuccessSparkClip == null)
            freestyleSuccessSparkClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/success_radio_spark");
        if (freestyleSuccessFireClip == null)
            freestyleSuccessFireClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/success_fire_bar");
        if (freestyleSuccessCrowdClip == null)
            freestyleSuccessCrowdClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/success_crowd_hit");
        if (freestyleFailWeakClip == null)
            freestyleFailWeakClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/fail_vinyl_drop");
        if (freestyleFailMissedClip == null)
            freestyleFailMissedClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/fail_missed_word");
        if (freestyleFailTimeUpClip == null)
            freestyleFailTimeUpClip = Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/fail_time_up");
    }

    private void PlayFreestyleReactionSfx(FreestyleHostReaction reaction)
    {
        EnsureFreestyleReactionAudio();
        AudioClip clip;
        switch (reaction)
        {
            case FreestyleHostReaction.FireBar:
                clip = freestyleSuccessFireClip;
                break;
            case FreestyleHostReaction.GoodHit:
                clip = freestyleSuccessSparkClip;
                break;
            case FreestyleHostReaction.WeakBar:
                clip = freestyleFailWeakClip;
                break;
            case FreestyleHostReaction.TimeUp:
                clip = freestyleFailTimeUpClip;
                break;
            default:
                clip = freestyleFailMissedClip;
                break;
        }
        if (clip == null)
        {
            Debug.LogWarning("[FREESTYLE] Reaction SFX was not loaded for " +
                             reaction + ".");
            return;
        }

        freestyleReactionSfxSource.PlayOneShot(clip, 1f);
    }

    private void PlayFreestyleResultSfx()
    {
        EnsureFreestyleReactionAudio();
        var clip = freestyleFinalScore >= 78
            ? freestyleSuccessCrowdClip
            : freestyleFinalScore >= 55
                ? freestyleSuccessSparkClip
                : freestyleFailWeakClip;
        if (clip == null)
        {
            Debug.LogWarning("[FREESTYLE] Result reaction SFX was not loaded.");
            return;
        }

        freestyleReactionSfxSource.PlayOneShot(clip, 1f);
    }

    private void DrawFreestyle()
    {
        EnsureFreestyleVisuals();
        DrawFreestyleBackdrop();
        switch (freestylePhase)
        {
            case FreestylePhase.Intro: DrawFreestyleIntro(); break;
            case FreestylePhase.Writing:
            case FreestylePhase.Feedback:
                DrawFreestyleWriting(); break;
            case FreestylePhase.BarsLocked: DrawFreestyleBarsLocked(); break;
            case FreestylePhase.OneTake: DrawFreestyleOneTake(); break;
            case FreestylePhase.Result: DrawFreestyleResult(); break;
        }
    }

    private void EnsureFreestyleVisuals()
    {
        if (freestyleHostReactionsTexture == null)
            freestyleHostReactionsTexture = Resources.Load<Texture2D>(
                "Freestyle/RadioHostReactions");
        if (freestyleHeaderStyle != null) return;
        freestyleHeaderStyle = new GUIStyle(titleStyle)
        {
            fontSize = 24,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleWordStyle = new GUIStyle(titleStyle)
        {
            fontSize = 34,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestylePanelTitleStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleBodyStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleButtonStyle = new GUIStyle(buttonStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(8, 8, 4, 4)
        };
        freestyleInputStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(18, 18, 10, 10),
            normal = { textColor = new Color(.88f, .94f, .94f) },
            focused = { textColor = Color.white }
        };
        freestyleRuleTitleStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleRuleDetailStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleActionMetaStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleActionLabelStyle = new GUIStyle(titleStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
    }

    private void DrawFreestyleBackdrop()
    {
        GUI.color = new Color(.025f, .018f, .032f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 708f), whiteTexture);
        GUI.color = new Color(.12f, .09f, .15f, .52f);
        for (var y = 0f; y < 708f; y += 6f)
            GUI.DrawTexture(new Rect(0f, y, 1180f, 1f), whiteTexture);
        GUI.color = Color.white;

        DrawFreestyleMetalPanel(new Rect(8f, 8f, 1164f, 52f), beatRose,
            false);
        GUI.color = beatRose;
        GUI.Label(new Rect(28f, 15f, 300f, 36f),
            Loc("freestyle.ui.on_air"),
            freestyleHeaderStyle);
        GUI.color = beatIce;
        GUI.Label(new Rect(660f, 15f, 480f, 36f),
            Loc("freestyle.ui.title"), freestyleHeaderStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleIntro()
    {
        var host = new Rect(18f, 72f, 708f, 464f);
        DrawFreestyleMetalPanel(host, beatRose, true);
        var introElapsed = Mathf.Max(0f,
            Time.unscaledTime - freestyleIntroStartedAt);
        var welcomeFrame = Mathf.Clamp(Mathf.FloorToInt(introElapsed * 2.4f),
            0, 2);
        DrawFreestyleHostFrame(new Rect(host.x + 8f, host.y + 8f,
            host.width - 16f, host.height - 16f),
            FreestyleHostReaction.GoodHit, welcomeFrame);
        DrawFreestyleHostWelcome(host, introElapsed);

        var rules = new Rect(738f, 72f, 424f, 464f);
        DrawFreestyleMetalPanel(rules, beatIce, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(rules.x + 22f, rules.y + 18f,
            rules.width - 48f, 28f), Loc("freestyle.ui.invite_title"),
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        var headingStyle = new GUIStyle(freestyleHeaderStyle)
        {
            fontSize = 20,
            wordWrap = true
        };
        GUI.Label(new Rect(rules.x + 22f, rules.y + 50f,
                rules.width - 44f, 40f),
            LocFormat("freestyle.ui.rules_heading",
                freestyleScoreConfig.secondsPerBar), headingStyle);

        DrawFreestyleIntroRule(new Rect(rules.x + 18f, rules.y + 98f,
                rules.width - 36f, 62f), "01",
            Loc("freestyle.ui.rule.word.title"),
            Loc("freestyle.ui.rule.word.detail"), beatRose);
        DrawFreestyleIntroRule(new Rect(rules.x + 18f, rules.y + 166f,
                rules.width - 36f, 62f), "02",
            Loc("freestyle.ui.rule.rhyme.title"),
            Loc("freestyle.ui.rule.rhyme.detail"), beatIce);
        DrawFreestyleIntroRule(new Rect(rules.x + 18f, rules.y + 234f,
                rules.width - 36f, 62f), "03",
            Loc("freestyle.ui.rule.flow.title"),
            Loc("freestyle.ui.rule.flow.detail"), beatLavender);
        DrawFreestyleIntroRule(new Rect(rules.x + 18f, rules.y + 302f,
                rules.width - 36f, 62f), "04",
            Loc("freestyle.ui.rule.lock.title"),
            LocFormat("freestyle.ui.rule.lock.detail",
                freestyleScoreConfig.secondsPerBar), beatRose);

        GUI.color = new Color(.76f, .69f, .82f);
        GUI.Label(new Rect(rules.x + 22f, rules.y + 382f,
                rules.width - 44f, 54f),
            Loc("freestyle.ui.score_weights"), freestyleRuleDetailStyle);
        GUI.color = Color.white;

        var actionBar = new Rect(18f, 548f, 1144f, 140f);
        DrawFreestyleMetalPanel(actionBar, beatLavender, false);
        var back = new Rect(34f, 568f, 212f, 92f);
        if (DrawFreestyleIntroButton(back,
                Loc("freestyle.ui.back_meta"), Loc("freestyle.ui.back"),
                beatLavender, false, false))
            ExitFreestyleToStudio();

        GUI.color = new Color(.62f, .56f, .68f);
        GUI.Label(new Rect(278f, 574f, 390f, 28f),
            Loc("freestyle.ui.ready_label"), freestyleActionMetaStyle);
        for (var index = 0; index < 4; index++)
        {
            var pip = new Rect(278f + index * 46f, 618f, 34f, 8f);
            GUI.color = index == 0 ? beatRose :
                index == 1 ? beatIce : beatLavender;
            GUI.DrawTexture(pip, whiteTexture);
        }
        GUI.color = new Color(.38f, .33f, .42f);
        GUI.DrawTexture(new Rect(278f, 640f, 390f, 1f), whiteTexture);
        GUI.color = Color.white;

        var accept = new Rect(760f, 560f, 386f, 108f);
        if (DrawFreestyleIntroButton(accept,
                Loc("freestyle.ui.accept_meta"),
                Loc("freestyle.ui.accept"), beatIce, true, true))
            StartFreestyleWriting();
    }

    private void DrawFreestyleHostWelcome(Rect host, float introElapsed)
    {
        var speech = new Rect(host.x + 24f, host.yMax - 108f,
            host.width - 48f, 84f);
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(speech.x + 4f, speech.y + 5f,
            speech.width, speech.height), whiteTexture);
        GUI.color = new Color(.018f, .012f, .026f, .94f);
        GUI.DrawTexture(speech, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(speech.x, speech.y, 5f, speech.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(speech.x, speech.y, speech.width, 2f),
            whiteTexture);

        GUI.color = beatIce;
        GUI.Label(new Rect(speech.x + 18f, speech.y + 8f,
                speech.width - 36f, 18f),
            Loc("freestyle.ui.host_name"), freestyleActionMetaStyle);

        var fullWelcome = LocFormat("freestyle.ui.host_welcome",
            DisplayPlayerId());
        var visibleCharacters = Mathf.Clamp(
            Mathf.FloorToInt(introElapsed * 28f), 0, fullWelcome.Length);
        UpdatePixelDialogueBlip(fullWelcome, visibleCharacters,
            ref freestyleHostLastVisibleCount);
        var visibleWelcome = fullWelcome.Substring(0, visibleCharacters);
        if (visibleCharacters < fullWelcome.Length &&
            Mathf.FloorToInt(introElapsed * 4f) % 2 == 0)
            visibleWelcome += "_";
        var welcomeStyle = new GUIStyle(freestyleBodyStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip
        };
        GUI.color = new Color(.94f, .91f, .95f);
        GUI.Label(new Rect(speech.x + 18f, speech.y + 29f,
                speech.width - 36f, 48f), visibleWelcome, welcomeStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleIntroRule(Rect rect, string number,
        string title, string detail, Color accentColor)
    {
        DrawFreestyleInset(rect, accentColor);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            .18f);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, 48f,
            rect.height - 3f), whiteTexture);
        GUI.color = accentColor;
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, 30f,
            rect.height - 20f), number, freestylePanelTitleStyle);
        GUI.Label(new Rect(rect.x + 62f, rect.y + 7f,
            rect.width - 76f, 22f), title, freestyleRuleTitleStyle);
        GUI.color = new Color(.75f, .70f, .78f);
        GUI.Label(new Rect(rect.x + 62f, rect.y + 29f,
            rect.width - 76f, 27f), detail, freestyleRuleDetailStyle);
        GUI.color = Color.white;
    }

    private bool DrawFreestyleIntroButton(Rect rect, string meta,
        string label, Color accentColor, bool primary, bool arrowRight)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        if (hovered) UseHandCursor(rect);

        GUI.color = new Color(0f, 0f, 0f, .56f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = primary
            ? new Color(.055f, .105f, .125f)
            : new Color(.055f, .040f, .065f);
        GUI.DrawTexture(rect, whiteTexture);

        GUI.color = GUI.enabled
            ? hovered ? Color.white : accentColor
            : new Color(.28f, .25f, .30f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f,
            rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 5f, rect.height), whiteTexture);
        if (primary)
            GUI.DrawTexture(new Rect(rect.xMax - 7f, rect.y,
                7f, rect.height), whiteTexture);

        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            hovered ? .24f : .12f);
        GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 12f,
            rect.width - 26f, rect.height - 24f), whiteTexture);

        GUI.color = accentColor;
        GUI.Label(new Rect(rect.x + 24f, rect.y + 17f,
            rect.width - 64f, 20f), meta, freestyleActionMetaStyle);
        GUI.color = GUI.enabled
            ? new Color(.94f, .91f, .95f)
            : new Color(.40f, .37f, .42f);
        if (arrowRight)
            GUI.Label(new Rect(rect.x + 24f, rect.y + 39f,
                rect.width - 72f, 38f), label, freestyleActionLabelStyle);

        GUI.color = GUI.enabled ? accentColor : new Color(.30f, .28f, .32f);
        var arrowX = arrowRight ? rect.xMax - 40f : rect.x + 24f;
        var arrow = arrowRight ? "▶" : "◀";
        var arrowStyle = new GUIStyle(freestyleActionLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14
        };
        if (!arrowRight)
        {
            GUI.Label(new Rect(arrowX, rect.y + 38f, 20f, 36f), arrow,
                arrowStyle);
            GUI.Label(new Rect(rect.x + 50f, rect.y + 39f,
                rect.width - 72f, 38f), label, freestyleActionLabelStyle);
        }
        else
        {
            GUI.Label(new Rect(arrowX, rect.y + 38f, 20f, 36f), arrow,
                arrowStyle);
        }
        GUI.color = Color.white;
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawFreestyleWriting()
    {
        var currentRhymeHit = FreestyleCurrentBarRhymes();
        var host = new Rect(18f, 72f, 716f, 326f);
        DrawFreestyleMetalPanel(host, beatRose, true);
        var reactionFrame = freestylePhase == FreestylePhase.Feedback
            ? Mathf.Clamp(Mathf.FloorToInt(
                (Time.unscaledTime - freestyleFeedbackStartedAt) * 3.4f), 0, 2)
            : 0;
        DrawFreestyleHostFrame(new Rect(host.x + 8f, host.y + 8f,
                host.width - 16f, host.height - 16f),
            freestylePhase == FreestylePhase.Feedback
                ? freestyleHostReaction
                : FreestyleHostReaction.GoodHit,
            reactionFrame);

        if (freestylePhase == FreestylePhase.Feedback)
        {
            var feedback = new Rect(host.x + 28f, host.yMax - 92f,
                host.width - 56f, 66f);
            GUI.color = new Color(.025f, .012f, .032f, .96f);
            GUI.DrawTexture(feedback, whiteTexture);
            GUI.color = freestyleHostReaction == FreestyleHostReaction.MissedWord ||
                        freestyleHostReaction == FreestyleHostReaction.TimeUp
                ? new Color(1f, .32f, .44f) : beatIce;
            GUI.DrawTexture(new Rect(feedback.x, feedback.y, 5f,
                feedback.height), whiteTexture);
            GUI.Label(new Rect(feedback.x + 18f, feedback.y + 7f,
                feedback.width - 30f, 24f), freestyleFeedbackHeadline,
                freestylePanelTitleStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(feedback.x + 18f, feedback.y + 33f,
                feedback.width - 30f, 24f), freestyleFeedbackDetail,
                freestyleBodyStyle);
        }

        var wordPanel = new Rect(746f, 72f, 416f, 326f);
        DrawFreestyleMetalPanel(wordPanel, beatIce, true);
        var word = freestyleWords[Mathf.Clamp(freestyleRound, 0,
            freestyleWords.Count - 1)];
        GUI.color = beatIce;
        GUI.Label(new Rect(wordPanel.x + 24f, wordPanel.y + 20f,
            220f, 24f), Loc("freestyle.ui.random_word"),
            freestylePanelTitleStyle);
        GUI.color = new Color(.92f, .84f, .37f);
        var remaining = freestylePhase == FreestylePhase.Writing
            ? Mathf.Max(0, Mathf.CeilToInt(freestyleRoundEndsAt -
                                          Time.unscaledTime)) : 0;
        GUI.Label(new Rect(wordPanel.xMax - 92f, wordPanel.y + 16f,
            64f, 42f), remaining.ToString("00"), freestyleHeaderStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(wordPanel.x + 24f, wordPanel.y + 76f,
            wordPanel.width - 48f, 54f), word.wordEN, freestyleWordStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(wordPanel.x + 24f, wordPanel.y + 136f,
            wordPanel.width - 48f, 40f), word.wordCN, freestyleWordStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(wordPanel.x + 24f, wordPanel.y + 194f,
                wordPanel.width - 48f, 58f),
            $"{FreestyleDifficultyLabel(word.difficulty)}  ×{word.scoreMultiplier:0.0}\n" +
            Loc("freestyle.ui.word_prompt"),
            freestyleBodyStyle);
        DrawFreestylePreviousEnding(wordPanel, currentRhymeHit);
        GUI.color = Color.white;

        DrawFreestyleCueSlots(new Rect(18f, 410f, 1144f, 78f));
        DrawFreestyleMetalPanel(new Rect(18f, 500f, 1144f, 188f),
            beatLavender, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(40f, 512f, 360f, 24f),
            LocFormat("freestyle.ui.input_header", freestyleRound + 1),
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        var inputRect = new Rect(40f, 544f, 770f, 116f);
        DrawFreestyleInset(inputRect, currentRhymeHit ? beatRose : beatIce);
        if (freestylePhase == FreestylePhase.Writing)
        {
            GUI.SetNextControlName("FreestyleBarInput");
            var inputEventType = Event.current.type;
            var inputEventCharacter = Event.current.character;
            var previousInput = freestyleInput;
            var liveInputStyle = currentRhymeHit
                ? FreestyleRhymeInputStyle() : freestyleInputStyle;
            freestyleInput = GUI.TextArea(new Rect(inputRect.x + 6f,
                inputRect.y + 6f, inputRect.width - 12f,
                inputRect.height - 12f), freestyleInput, 120,
                liveInputStyle);
            PlayFreestyleInputCharacter(previousInput, freestyleInput,
                inputEventType, inputEventCharacter);
            if (freestyleInputFocusPending && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("FreestyleBarInput");
                freestyleInputFocusPending = false;
            }
        }
        else
        {
            var lockedStyle = new GUIStyle(freestyleInputStyle);
            if (currentRhymeHit)
            {
                lockedStyle.normal.textColor = beatRose;
                lockedStyle.hover.textColor = beatRose;
                lockedStyle.active.textColor = beatRose;
                lockedStyle.focused.textColor = beatRose;
            }
            GUI.Label(new Rect(inputRect.x + 18f, inputRect.y + 10f,
                inputRect.width - 36f, inputRect.height - 20f),
                freestyleBars[freestyleRound], lockedStyle);
        }

        GUI.enabled = freestylePhase == FreestylePhase.Writing &&
                      freestyleSkipAvailable;
        if (DrawFreestyleButton(new Rect(826f, 544f, 138f, 116f),
                freestyleSkipAvailable
                    ? Loc("freestyle.ui.skip")
                    : Loc("freestyle.ui.used"), beatRose, false))
            SkipFreestyleWord();
        GUI.enabled = freestylePhase == FreestylePhase.Writing;
        if (DrawFreestyleButton(new Rect(978f, 544f, 162f, 116f),
                Loc("freestyle.ui.lock_bar"), beatIce, true))
            LockFreestyleBar(false);
        GUI.enabled = true;
    }

    private void DrawFreestylePreviousEnding(Rect wordPanel, bool rhymeHit)
    {
        if (freestyleRound <= 0) return;
        var previousBar = freestyleBars[freestyleRound - 1];
        var endingLine = BuildRhymeLine(previousBar);
        var ending = string.IsNullOrWhiteSpace(endingLine.highlightToken)
            ? "—" : endingLine.highlightToken;
        var panel = new Rect(wordPanel.x + 22f, wordPanel.y + 264f,
            wordPanel.width - 44f, 42f);
        var accent = rhymeHit ? beatRose : beatLavender;
        DrawFreestyleInset(panel, accent);
        GUI.color = accent;
        GUI.Label(new Rect(panel.x + 12f, panel.y + 7f, 138f,
                panel.height - 14f),
            SettingsText("上一句末尾", "LAST ENDING"),
            freestyleActionMetaStyle);
        var endingStyle = new GUIStyle(freestylePanelTitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(panel.x + 150f, panel.y + 4f,
            rhymeHit ? 96f : panel.width - 162f, panel.height - 8f),
            ending, endingStyle);
        if (rhymeHit)
        {
            var hitStyle = new GUIStyle(freestyleActionMetaStyle)
            {
                alignment = TextAnchor.MiddleRight,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(panel.x + 244f, panel.y + 6f,
                    panel.width - 256f, panel.height - 12f),
                SettingsText("押韵命中", "RHYME LINK"), hitStyle);
        }
        GUI.color = Color.white;
    }

    private bool FreestyleCurrentBarRhymes()
    {
        if (freestyleRound <= 0) return false;
        if (freestylePhase == FreestylePhase.Feedback)
            return freestyleRound < freestyleAnalyses.Count &&
                   freestyleAnalyses[freestyleRound].rhymeBonus > 0f;
        return freestylePhase == FreestylePhase.Writing &&
               FreestyleLinesRhyme(freestyleBars[freestyleRound - 1],
                   freestyleInput);
    }

    private bool FreestyleLinesRhyme(string previousLine, string currentLine)
    {
        if (string.IsNullOrWhiteSpace(previousLine) ||
            string.IsNullOrWhiteSpace(currentLine)) return false;
        var previous = BuildRhymeLine(previousLine);
        var current = BuildRhymeLine(currentLine);
        if (previous.exactUnits.Count == 0 || current.exactUnits.Count == 0)
            return false;
        return CompareRhymeLines(previous, current, out _) >= .45f;
    }

    private GUIStyle FreestyleRhymeInputStyle()
    {
        var style = new GUIStyle(freestyleInputStyle);
        style.normal.textColor = beatRose;
        style.hover.textColor = beatRose;
        style.active.textColor = beatRose;
        style.focused.textColor = beatRose;
        return style;
    }

    private string FreestyleFeedbackWithRhyme(string detail,
        FreestyleBarAnalysis analysis)
    {
        if (analysis == null || analysis.rhymeBonus <= 0f) return detail;
        return detail + "\n" + SettingsText(
            $"押韵命中  +{Mathf.RoundToInt(analysis.rhymeBonus)}",
            $"RHYME LINK  +{Mathf.RoundToInt(analysis.rhymeBonus)}");
    }

    private void EnsureFreestyleTypingAudio()
    {
        if (freestyleTypingSfxSource == null)
        {
            freestyleTypingSfxSource = gameObject.AddComponent<AudioSource>();
            freestyleTypingSfxSource.playOnAwake = false;
            freestyleTypingSfxSource.loop = false;
            freestyleTypingSfxSource.spatialBlend = 0f;
            freestyleTypingSfxSource.volume = .9f;
            freestyleTypingSfxSource.pitch = 1f;
            freestyleTypingSfxSource.priority = 8;
            freestyleTypingSfxSource.ignoreListenerPause = true;
            freestyleTypingSfxSource.mute = false;
        }

        if (freestyleTypingBlipClip == null)
            freestyleTypingBlipClip = BuildFreestyleTypingBlipClip();
    }

    private static AudioClip BuildFreestyleTypingBlipClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .038f);
        var samples = new float[sampleCount];
        var held = 0f;
        for (var sample = 0; sample < sampleCount; sample++)
        {
            if (sample % 2 == 0)
            {
                var phase = sample * 940f / sampleRate;
                var overtonePhase = sample * 1410f / sampleRate;
                var square = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f
                    ? 1f : -1f;
                var overtone = Mathf.Sin(overtonePhase * Mathf.PI * 2f) >= 0f
                    ? 1f : -1f;
                held = square * .72f + overtone * .28f;
            }

            var progress = sample / (float)sampleCount;
            var attack = Mathf.Clamp01(progress / .055f);
            var decay = Mathf.Pow(1f - progress, 2.8f);
            samples[sample] = held * attack * decay * .38f;
        }

        var clip = AudioClip.Create("Freestyle Pixel Key Blip",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayFreestyleInputCharacter(string previousValue,
        string currentValue, EventType inputEventType, char inputEventCharacter)
    {
        previousValue = previousValue ?? "";
        currentValue = currentValue ?? "";
        var textChanged = !string.Equals(previousValue, currentValue,
            StringComparison.Ordinal);
        var insertedText = currentValue.Length > previousValue.Length;
        var typedPrintableKey = inputEventType == EventType.KeyDown &&
                                inputEventCharacter != '\0' &&
                                !char.IsControl(inputEventCharacter);
        if (!insertedText && !(textChanged && typedPrintableKey))
            return;

        EnsureFreestyleTypingAudio();
        var character = inputEventCharacter;
        if (character == '\0' || char.IsControl(character))
        {
            var changedAt = 0;
            var shared = Mathf.Min(previousValue.Length, currentValue.Length);
            while (changedAt < shared &&
                   previousValue[changedAt] == currentValue[changedAt])
                changedAt++;
            character = currentValue[Mathf.Clamp(changedAt, 0,
                currentValue.Length - 1)];
        }

        // A dedicated, brighter channel keeps key presses clear over the
        // continuous radio bed and avoids dialogue playback muting them.
        freestyleTypingSfxSource.pitch = .98f + character % 7 * .025f;
        freestyleTypingSfxSource.PlayOneShot(freestyleTypingBlipClip, .82f);
    }

    private void DrawFreestyleCueSlots(Rect rect)
    {
        DrawFreestyleMetalPanel(rect, beatLavender, false);
        const float gap = 8f;
        var width = (rect.width - 24f - gap * 3f) / 4f;
        for (var index = 0; index < 4; index++)
        {
            var slot = new Rect(rect.x + 12f + index * (width + gap),
                rect.y + 11f, width, rect.height - 22f);
            var active = index == freestyleRound;
            DrawFreestyleInset(slot, active ? beatIce : beatLavender);
            GUI.color = active ? beatIce : index < freestyleRound
                ? new Color(.72f, .67f, .76f) : new Color(.34f, .31f, .38f);
            var label = index < freestyleWords.Count
                ? index <= freestyleRound
                    ? $"{index + 1:00}  " + (UsesEnglishContent()
                        ? freestyleWords[index].wordEN
                        : freestyleWords[index].wordCN)
                    : $"{index + 1:00}  ???"
                : $"{index + 1:00}  ???";
            GUI.Label(new Rect(slot.x + 12f, slot.y + 10f,
                slot.width - 24f, slot.height - 20f), label,
                freestylePanelTitleStyle);
        }
        GUI.color = Color.white;
    }

    private string FreestyleDifficultyLabel(
        FreestyleWordDifficulty difficulty)
    {
        switch (difficulty)
        {
            case FreestyleWordDifficulty.Easy:
                return Loc("freestyle.difficulty.easy");
            case FreestyleWordDifficulty.Medium:
                return Loc("freestyle.difficulty.medium");
            default:
                return Loc("freestyle.difficulty.weird");
        }
    }

    private void DrawFreestyleBarsLocked()
    {
        var panel = new Rect(18f, 76f, 1144f, 464f);
        DrawFreestyleMetalPanel(panel, beatRose, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(44f, 94f, 420f, 36f),
            Loc("freestyle.ui.bars_locked_title"),
            freestyleHeaderStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(44f, 132f, 620f, 24f),
            Loc("freestyle.ui.bars_locked_note"),
            freestyleBodyStyle);
        GUI.color = Color.white;
        for (var index = 0; index < 4; index++)
        {
            var row = new Rect(44f, 178f + index * 78f, 1092f, 64f);
            var analysis = index < freestyleAnalyses.Count
                ? freestyleAnalyses[index] : null;
            var validBar = analysis != null && analysis.wordPresent &&
                           analysis.meaningfulUse;
            var rowAccent = validBar ? beatIce : warning;
            DrawFreestyleInset(row, rowAccent);
            GUI.color = validBar ? acid : warning;
            GUI.Label(new Rect(row.x + 14f, row.y + 12f, 44f, 38f),
                (index + 1).ToString("00"), freestylePanelTitleStyle);
            GUI.color = validBar ? Color.white :
                new Color(1f, .62f, .68f);
            GUI.Label(new Rect(row.x + 68f, row.y + 10f,
                row.width - 84f, 42f),
                string.IsNullOrWhiteSpace(freestyleBars[index])
                    ? Loc("freestyle.ui.empty_bar")
                    : freestyleBars[index], freestyleBodyStyle);
        }

        if (DrawFreestyleButton(new Rect(730f, 558f, 432f, 130f),
                Loc("freestyle.ui.enter_one_take"),
                beatIce, true))
            PrepareFreestyleOneTake();
        DrawFreestyleMetalPanel(new Rect(18f, 558f, 690f, 130f),
            beatLavender, true);
        GUI.color = beatLavender;
        GUI.Label(new Rect(42f, 574f, 640f, 88f),
            LocFormat(freestyleSkipUsed
                    ? "freestyle.ui.summary_used"
                    : "freestyle.ui.summary_saved",
                freestyleBestCombo),
            freestyleBodyStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleOneTake()
    {
        var host = new Rect(18f, 72f, 664f, 356f);
        DrawFreestyleMetalPanel(host, beatRose, true);
        DrawFreestyleHostFrame(new Rect(host.x + 8f, host.y + 8f,
            host.width - 16f, host.height - 16f),
            isRecording ? FreestyleHostReaction.FireBar :
                FreestyleHostReaction.GoodHit,
            isRecording ? Mathf.FloorToInt(Time.unscaledTime * 4f) % 3 : 0);

        var bars = new Rect(694f, 72f, 468f, 356f);
        DrawFreestyleMetalPanel(bars, beatIce, true);
        GUI.color = beatIce;
        GUI.Label(new Rect(bars.x + 20f, bars.y + 16f, 300f, 28f),
            Loc("freestyle.ui.one_take_title"), freestylePanelTitleStyle);
        GUI.color = Color.white;
        for (var index = 0; index < 4; index++)
        {
            var row = new Rect(bars.x + 18f, bars.y + 56f + index * 68f,
                bars.width - 36f, 56f);
            DrawFreestyleInset(row, index == 0 ? beatRose : beatLavender);
            GUI.Label(new Rect(row.x + 12f, row.y + 7f,
                row.width - 24f, row.height - 14f),
                $"{index + 1:00}  {freestyleBars[index]}",
                freestyleBodyStyle);
        }

        var control = new Rect(18f, 442f, 1144f, 246f);
        DrawFreestyleMetalPanel(control, beatLavender, true);
        var elapsed = isRecording ? Mathf.Max(0f, Time.time - recordStartedAt) : 0f;
        GUI.color = isRecording ? new Color(1f, .30f, .42f) : beatIce;
        GUI.Label(new Rect(44f, 462f, 330f, 40f),
            isArmingRecording ? LocFormat("freestyle.ui.count_in",
                Mathf.Max(1, countInBeat)) :
            isRecording ? LocFormat("freestyle.ui.recording", elapsed) :
            isTranscribing ? Loc("freestyle.ui.transcribing") :
            vocalClip != null ? Loc("freestyle.ui.take_saved") :
            Loc("freestyle.ui.mic_ready"),
            freestyleHeaderStyle);
        GUI.color = Color.white;
        DrawFreestyleLevelMeter(new Rect(44f, 516f, 620f, 28f),
            isRecording ? liveInputLevel : 0f);
        GUI.color = beatLavender;
        GUI.Label(new Rect(44f, 558f, 620f, 76f),
            freestyleTakeRecovered
                ? Loc("freestyle.ui.recovery")
                : isTranscribing
                    ? Loc("freestyle.ui.analyzing_help")
                    : Loc("freestyle.ui.one_take_help"),
            freestyleBodyStyle);
        GUI.color = Color.white;

        if (!isRecording && !isArmingRecording && vocalClip == null)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    Loc("freestyle.ui.start_take"), beatRose, true))
                StartFreestyleTake(false);
        }
        else if (isRecording)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    Loc("freestyle.ui.stop_take"), beatRose, true))
                StopRecording();
        }
        else if (isArmingRecording)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    Loc("freestyle.ui.cancel_count_in"),
                    beatLavender, false))
                CancelRecordingCountIn();
        }
        else if (isTranscribing)
        {
            GUI.enabled = false;
            DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                Loc("freestyle.ui.analyzing"), beatLavender,
                false);
            GUI.enabled = true;
        }
        else
        {
            GUI.enabled = freestyleRetryRemaining > 0;
            if (DrawFreestyleButton(new Rect(712f, 486f, 174f, 154f),
                    LocFormat("freestyle.ui.retry", freestyleRetryRemaining),
                    beatRose, false))
                StartFreestyleTake(true);
            GUI.enabled = true;
            if (DrawFreestyleButton(new Rect(900f, 486f, 242f, 154f),
                    Loc("freestyle.ui.view_score"),
                    beatIce, true))
                FinalizeFreestyleResult();
        }
    }

    private void DrawFreestyleResult()
    {
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - freestyleResultStartedAt);
        var panel = new Rect(190f, 84f, 800f, 492f);

        // Match the established recording-result card instead of presenting
        // Freestyle as a separate dashboard UI.
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f,
                panel.width - 52f, 36f),
            Loc("freestyle.ui.result_title"), releaseHeaderStyle);

        if (elapsed >= .18f)
        {
            GUI.color = beatIce;
            GUI.Label(new Rect(panel.x + 70f, panel.y + 62f,
                    190f, 54f),
                Loc("freestyle.ui.result_grade"), releaseHeaderStyle);
            var gradeStyle = new GUIStyle(releaseBadgeStyle)
            {
                fontSize = 62,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = freestyleGrade == "S" ? acid : beatIce;
            GUI.Label(new Rect(panel.x + 270f, panel.y + 48f,
                    panel.width - 340f, 86f),
                freestyleGrade, gradeStyle);
            GUI.color = Color.white;
        }

        if (elapsed >= .48f)
        {
            GUI.color = beatIce;
            GUI.Label(new Rect(panel.x + 30f, panel.y + 136f,
                    panel.width - 60f, 24f),
                Loc("freestyle.ui.performance"), releaseSmallStyle);
            GUI.color = Color.white;

            const float gap = 8f;
            var metricWidth = (panel.width - 60f - gap * 3f) / 4f;
            DrawFreestyleResultMetric(new Rect(panel.x + 30f,
                    panel.y + 164f, metricWidth, 62f),
                Loc("freestyle.ui.metric.wordplay"),
                freestyleWordCraftScore, beatRose, elapsed >= .48f);
            DrawFreestyleResultMetric(new Rect(panel.x + 30f +
                    (metricWidth + gap), panel.y + 164f, metricWidth, 62f),
                Loc("freestyle.ui.metric.rhyme"),
                freestyleRhymeScore, beatIce, elapsed >= .63f);
            DrawFreestyleResultMetric(new Rect(panel.x + 30f +
                    (metricWidth + gap) * 2f, panel.y + 164f,
                    metricWidth, 62f),
                Loc("freestyle.ui.metric.flow"),
                freestyleFlowResult, acid, elapsed >= .78f);
            DrawFreestyleResultMetric(new Rect(panel.x + 30f +
                    (metricWidth + gap) * 3f, panel.y + 164f,
                    metricWidth, 62f),
                Loc("freestyle.ui.metric.delivery"),
                freestyleDeliveryResult, beatLavender, elapsed >= .93f);
        }

        if (elapsed >= 1.08f)
        {
            var progress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(1.08f, 1.86f, elapsed));
            var currentScore = Mathf.RoundToInt(freestyleFinalScore * progress);
            GUI.Label(new Rect(panel.x + 58f, panel.y + 246f,
                    260f, 42f),
                Loc("freestyle.ui.overall"), releaseLabelStyle);
            var numberStyle = new GUIStyle(releaseBadgeStyle)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 34
            };
            GUI.color = beatRose;
            GUI.Label(new Rect(panel.x + panel.width - 285f,
                    panel.y + 238f, 220f, 56f),
                $"{currentScore:000} / 100", numberStyle);
            GUI.color = Color.white;
            DrawReleaseScoreMeter(new Rect(panel.x + 58f,
                panel.y + 294f, panel.width - 116f, 15f),
                currentScore, beatRose);
        }

        if (elapsed >= 1.94f)
        {
            GUI.color = beatIce;
            GUI.Label(new Rect(panel.x + 30f, panel.y + 326f,
                    panel.width - 60f, 24f),
                Loc("freestyle.ui.live_feedback"), releaseSmallStyle);
            GUI.color = new Color(.025f, .045f, .06f, .95f);
            var feedbackRect = new Rect(panel.x + 30f, panel.y + 354f,
                panel.width - 60f, 52f);
            GUI.DrawTexture(feedbackRect, whiteTexture);
            GUI.color = beatIce;
            DrawOutline(feedbackRect, 1f);
            GUI.color = Color.white;
            var feedback = freestyleCrowdReactions.Count > 0
                ? freestyleCrowdReactions[0]
                : Loc("freestyle.ui.crowd_title");
            GUI.Label(new Rect(feedbackRect.x + 16f, feedbackRect.y + 8f,
                    feedbackRect.width - 32f, feedbackRect.height - 16f),
                feedback, releaseCommentStyle);
        }

        if (elapsed >= 2.18f)
        {
            var rewardRect = new Rect(panel.x + 30f, panel.yMax - 64f,
                panel.width - 60f, 44f);
            GUI.color = new Color(.025f, .045f, .06f, .95f);
            GUI.DrawTexture(rewardRect, whiteTexture);
            GUI.color = acid;
            GUI.Label(new Rect(rewardRect.x + 18f, rewardRect.y + 4f,
                    rewardRect.width - 36f, rewardRect.height - 8f),
                Loc("freestyle.ui.reward") +
                (freestyleTakeRecovered
                    ? "  ·  " + Loc("freestyle.ui.recovery_bonus")
                    : ""), releaseLabelStyle);
            GUI.color = Color.white;
        }

        GUI.enabled = elapsed >= 2.18f;
        if (DrawFreestyleButton(new Rect(760f, 596f, 402f, 92f),
                Loc("freestyle.ui.claim"),
                beatIce, true))
            FinishFreestyleChallenge();
        GUI.enabled = true;
    }

    private void DrawFreestyleResultMetric(Rect rect, string label,
        int value, Color accentColor, bool visible)
    {
        if (!visible) return;
        GUI.color = new Color(.025f, .045f, .065f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        DrawOutline(rect, 1f);

        var labelStyle = new GUIStyle(releaseSmallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(7, 0, 4, 0)
        };
        var gradeStyle = new GUIStyle(releaseHeaderStyle)
        {
            fontSize = 21,
            alignment = TextAnchor.MiddleRight,
            padding = new RectOffset(0, 9, 13, 0)
        };
        GUI.Label(rect, label, labelStyle);
        GUI.Label(rect, RecordingDnaGrade(value), gradeStyle);
        GUI.color = new Color(.66f, .68f, .77f);
        GUI.Label(new Rect(rect.x + 7f, rect.y + 35f,
            rect.width - 58f, 20f), value.ToString("000"),
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleMetric(Rect panel, float localY, string label,
        int value, Color accentColor)
    {
        var y = panel.y + localY - 76f;
        GUI.color = accentColor;
        GUI.Label(new Rect(panel.x + 24f, y, 130f, 24f), label,
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        var bar = new Rect(panel.x + 142f, y + 4f, 128f, 14f);
        DrawFreestyleInset(bar, accentColor);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(bar.x + 3f, bar.y + 3f,
            (bar.width - 6f) * Mathf.Clamp01(value / 100f),
            bar.height - 6f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 274f, y - 2f, 42f, 24f),
            value.ToString("00"), freestylePanelTitleStyle);
    }

    private void DrawFreestyleLevelMeter(Rect rect, float level)
    {
        DrawFreestyleInset(rect, beatIce);
        const int segments = 20;
        var lit = Mathf.RoundToInt(Mathf.Clamp01(level * 16f) * segments);
        var gap = 3f;
        var width = (rect.width - 12f - gap * (segments - 1)) / segments;
        for (var index = 0; index < segments; index++)
        {
            GUI.color = index < lit
                ? index > 15 ? beatRose : beatIce
                : new Color(.10f, .13f, .16f);
            GUI.DrawTexture(new Rect(rect.x + 6f + index * (width + gap),
                rect.y + 6f, width, rect.height - 12f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawFreestyleHostFrame(Rect rect,
        FreestyleHostReaction reaction, int frame)
    {
        DrawFreestyleInset(rect, beatRose);
        if (freestyleHostReactionsTexture == null) return;
        frame = Mathf.Clamp(frame, 0, 2);
        var row = Mathf.Clamp((int)reaction, 0, 4);
        const float textureWidth = 1672f;
        const float textureHeight = 941f;
        const float sourceX = 184f;
        const float framePitch = 500f;
        const float sourceWidth = 480f;
        const float rowPitch = 188f;
        const float sourceTopPadding = 6f;
        const float sourceHeight = 176f;
        var contentRect = new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, rect.height - 8f);
        var sampledWidth = sourceWidth;
        var sampledHeight = sourceHeight;
        var sampledX = sourceX + frame * framePitch;
        var sampledTop = row * rowPitch + sourceTopPadding;
        var targetAspect = contentRect.width / Mathf.Max(1f,
            contentRect.height);
        var sourceAspect = sampledWidth / sampledHeight;
        if (targetAspect < sourceAspect)
        {
            var croppedWidth = sampledHeight * targetAspect;
            sampledX += (sampledWidth - croppedWidth) * .5f;
            sampledWidth = croppedWidth;
        }
        else if (targetAspect > sourceAspect)
        {
            var croppedHeight = sampledWidth / targetAspect;
            sampledTop += (sampledHeight - croppedHeight) * .5f;
            sampledHeight = croppedHeight;
        }
        var texCoords = new Rect(sampledX / textureWidth,
            1f - (sampledTop + sampledHeight) / textureHeight,
            sampledWidth / textureWidth, sampledHeight / textureHeight);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(contentRect, freestyleHostReactionsTexture,
            texCoords, true);
        GUI.color = new Color(0f, 0f, 0f, .12f);
        for (var y = rect.y + 4f; y < rect.yMax - 4f; y += 5f)
            GUI.DrawTexture(new Rect(rect.x + 4f, y,
                rect.width - 8f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFreestyleMetalPanel(Rect rect, Color accentColor,
        bool inset)
    {
        GUI.color = new Color(.045f, .036f, .052f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.30f, .25f, .32f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = new Color(.015f, .012f, .020f);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 3f, rect.y, 3f, rect.height),
            whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            inset ? .42f : .24f);
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 7f,
            rect.width - 14f, 1f), whiteTexture);
        GUI.color = new Color(.32f, .28f, .35f);
        GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 8f, 4f, 4f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 12f, rect.y + 8f, 4f, 4f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFreestyleInset(Rect rect, Color accentColor)
    {
        GUI.color = new Color(.012f, .014f, .022f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            .58f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = new Color(.18f, .15f, .20f);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private bool DrawFreestyleButton(Rect rect, string label,
        Color accentColor, bool primary)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        if (hovered) UseHandCursor(rect);
        GUI.color = primary
            ? new Color(accentColor.r * .34f, accentColor.g * .34f,
                accentColor.b * .34f)
            : new Color(.075f, .050f, .082f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = GUI.enabled
            ? hovered ? Color.white : accentColor
            : new Color(.25f, .23f, .28f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f),
            whiteTexture);
        GUI.color = GUI.enabled
            ? hovered ? Color.white : new Color(.90f, .83f, .88f)
            : new Color(.34f, .31f, .36f);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 6f,
            rect.width - 16f, rect.height - 12f), label,
            freestyleButtonStyle);
        GUI.color = Color.white;
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void LogFreestyleBarAnalysis(FreestyleBarAnalysis analysis,
        FreestyleWord word)
    {
        var builder = new StringBuilder();
        builder.AppendLine("[FREESTYLE BAR ANALYSIS]")
            .Append("Round: ").Append(freestyleRound + 1).Append(" / 4\n")
            .Append("Target: ").Append(word.wordEN).Append(" / ")
            .Append(word.wordCN).Append('\n')
            .Append("Difficulty: ").Append(word.difficulty.ToString().ToUpperInvariant()).Append('\n')
            .Append("Player: ").AppendLine(analysis.playerLine)
            .Append("Word Present: ").AppendLine(analysis.wordPresent.ToString().ToUpperInvariant())
            .Append("Meaningful Use: ").AppendLine(analysis.meaningfulUse.ToString().ToUpperInvariant())
            .Append("Bar Quality: ").AppendLine(analysis.barQualityScore.ToString("0.0"))
            .Append("Wordplay: ").AppendLine(analysis.wordplayScore.ToString("0.0"))
            .Append("Creative: ").AppendLine(analysis.creativeUse.ToString().ToUpperInvariant())
            .Append("Gibberish: ").AppendLine(analysis.gibberish.ToString().ToUpperInvariant())
            .Append("Spam: ").AppendLine(analysis.repetitiveSpam.ToString().ToUpperInvariant())
            .Append("Rhyme: ").AppendLine(analysis.rhymeBonus.ToString("0.0"))
            .Append("Score: ").AppendLine(analysis.totalScore.ToString("0.0"))
            .Append("Reason: ").Append(analysis.reason);
        Debug.Log(builder.ToString());
    }
}
