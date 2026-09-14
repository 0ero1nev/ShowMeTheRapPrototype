using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string FreestyleRadioBgmResource =
        "Audio/Freestyle/UndergroundRadio";
    private const string FreestyleRecordingBgmResource =
        "Audio/Freestyle/FreestyleRecordingLoop";

    private enum FreestylePhase
    {
        Intro,
        Writing,
        Feedback,
        BarsLocked,
        OneTake,
        Result
    }

    private readonly FreestyleScoreConfig freestyleScoreConfig =
        new FreestyleScoreConfig();
    private List<FreestyleWord> freestyleWords = new List<FreestyleWord>();
    private readonly List<FreestyleBarAnalysis> freestyleAnalyses =
        new List<FreestyleBarAnalysis>();
    private readonly string[] freestyleBars = new string[4];
    private readonly List<string> freestyleCrowdReactions =
        new List<string>();
    private readonly List<string> freestyleComments = new List<string>();
    private readonly List<string> freestyleCommentAuthors =
        new List<string>();
    private readonly List<CommentPersona> freestyleCommentPersonas =
        new List<CommentPersona>();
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
    private bool freestyleResultAcknowledged;
    private float freestyleThreadStartedAt;
    private int freestyleVisibleCommentCount;
    private int freestyleCommentFirstVisible;
    private float freestyleNextCommentRevealAt;
    private string freestyleFeedbackHeadline = "";
    private string freestyleFeedbackDetail = "";
    private bool freestyleInputFocusPending;
    private int freestyleRetryRemaining = 1;
    private bool freestyleTakeStallDetected;
    private bool freestyleTakeRecovered;
    private bool freestyleTakeVoiceSeen;
    private bool freestyleResultHasAudibleVoice;
    private float freestyleTakeLastVoiceAt;
    private float freestyleTakeRecoveryVoiceSeconds;
    private int freestyleWordCraftScore;
    private int freestyleRhymeScore;
    private int freestyleFlowResult;
    private int freestyleDeliveryResult;
    private int freestyleFinalScore;
    private string freestyleGrade = "D";
    private const int FreestyleCommentTarget = 8;
    private const int FreestyleCommentViewportRows = 4;
    private Texture2D freestyleHostReactionsTexture;
    private AudioClip freestyleRadioBgmClip;
    private AudioSource freestyleRadioBgmSource;
    private AudioClip freestyleRecordingBgmClip;
    private AudioSource freestyleRecordingBgmSource;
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

    private void StartFreestyleInvite(bool saveImmediately = true)
    {
        if (!FreestyleStoryPrerequisitesComplete())
        {
            ClearPrematureFreestyleInvite();
            status = SettingsText(
                "Freestyle 尚未解锁 · 先完成当前剧情任务",
                "FREESTYLE LOCKED // COMPLETE THE CURRENT STORY FIRST");
            return;
        }
        CancelRecordingForNavigation();
        resumeFreestyleAfterCareerLoad = false;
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
        freestyleResultHasAudibleVoice = false;
        freestyleFeedbackHeadline = "";
        freestyleFeedbackDetail = "";
        freestyleFinalScore = 0;
        freestyleCommentFirstVisible = 0;
        beatIndex = 1;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Stop();
        EnsureFreestyleTypingAudio();
        PlayFreestyleRadioBgm(true);
        status = Loc("freestyle.status.invite");
        if (saveImmediately)
            SaveCareerProgress();
    }

    private void ResumeFreestyleAfterCareerLoadIfReady()
    {
        // Initial loading happens behind the title screen. Wait until CONTINUE
        // is chosen so the radio music and intro do not run under the menu.
        if (!resumeFreestyleAfterCareerLoad || titleScreenOpen) return;
        StartFreestyleInvite(false);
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
            StopFreestyleRecordingBgm();
            return;
        }

        if (freestylePhase == FreestylePhase.Result &&
            freestyleResultAcknowledged)
            UpdateFreestyleCommentReveal();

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
        if (freestyleRound > 0 && !string.IsNullOrWhiteSpace(line))
        {
            analysis.rhymeBonus = TryFindFreestyleRhymeMatch(line,
                freestyleRound, out _, out _)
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
        freestyleHostReaction = FreestyleFeedbackPolicy.SelectHostReaction(
            analysis, timedOut);
        var nearRhyme = analysis != null && analysis.rhymeBonus > 0f &&
                        FreestyleLineUsesNearRhyme(analysis.playerLine,
                            freestyleRound);
        if (timedOut && string.IsNullOrWhiteSpace(analysis.playerLine))
        {
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = Loc("freestyle.feedback.time_up");
            freestyleFeedbackDetail = Loc(
                "freestyle.feedback.time_up_detail");
            return;
        }

        if (!analysis.wordPresent)
        {
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = Loc("freestyle.feedback.word_missed");
            freestyleFeedbackDetail = FreestyleFeedbackWithRhyme(
                Loc("freestyle.feedback.word_missed_detail"), analysis);
            return;
        }

        if (!analysis.meaningfulUse)
        {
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
            PlayFreestyleReactionSfx(freestyleHostReaction);
            freestyleFeedbackHeadline = LocFormat("freestyle.feedback.fire",
                Mathf.RoundToInt(analysis.wordplayScore));
            freestyleFeedbackDetail = analysis.rhymeBonus > 0f
                ? LocFormat(nearRhyme
                        ? "freestyle.feedback.fire_near_rhyme"
                        : "freestyle.feedback.fire_rhyme",
                    Mathf.RoundToInt(analysis.rhymeBonus), freestyleCombo)
                : LocFormat("freestyle.feedback.fire_combo", freestyleCombo);
            return;
        }

        PlayFreestyleReactionSfx(freestyleHostReaction);
        freestyleFeedbackHeadline = Loc("freestyle.feedback.word_hit");
        freestyleFeedbackDetail = analysis.rhymeBonus > 0f
            ? LocFormat(nearRhyme
                    ? "freestyle.feedback.near_rhyme_combo"
                    : "freestyle.feedback.rhyme_combo",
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
            replacement.DisplayText(UsesEnglishContent()));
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
        var takeKind = AnalyzeVocalTake(out _, out _);
        freestyleResultHasAudibleVoice =
            takeKind == VocalTakeKind.Performed ||
            takeKind == VocalTakeKind.Unscripted ||
            takeKind == VocalTakeKind.Fragmented &&
            (freestyleTakeVoiceSeen || flowDetectedVoiceSeconds >= .45f);
        FinalizeVocalPerformanceScores();

        var executionTotal = 0f;
        var qualityTotal = 0f;
        var wordplayTotal = 0f;
        var rhymeTotal = 0f;
        foreach (var analysis in freestyleAnalyses)
        {
            executionTotal += analysis.meaningfulUse
                ? 100f : analysis.wordPresent ? 45f : 0f;
            qualityTotal += analysis.barQualityScore /
                            Mathf.Max(1f, freestyleScoreConfig.maximumBarQuality) *
                            100f;
            wordplayTotal += analysis.wordplayScore /
                             Mathf.Max(1f, freestyleScoreConfig.maximumWordplay) *
                             100f;
            rhymeTotal += analysis.rhymeBonus;
        }
        var barCount = Mathf.Max(1, freestyleAnalyses.Count);
        freestyleWordCraftScore = Mathf.Clamp(Mathf.RoundToInt(
            executionTotal / barCount * .60f +
            qualityTotal / barCount * .25f +
            wordplayTotal / barCount * .15f), 0, 100);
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
        freestyleResultAcknowledged = false;
        freestyleThreadStartedAt = -1f;
        freestyleVisibleCommentCount = 0;
        freestyleCommentFirstVisible = 0;
        freestyleNextCommentRevealAt = float.MaxValue;
        beatSource.Stop();
        PlayFreestyleRadioBgm(true);
        PlayFreestyleResultSfx();
        status = LocFormat("freestyle.status.result", freestyleFinalScore,
            freestyleGrade);
        Debug.Log($"[FREESTYLE RESULT] Score={freestyleFinalScore} Grade={freestyleGrade} " +
                  $"WordCraft={freestyleWordCraftScore} Rhyme={freestyleRhymeScore} " +
                  $"Flow={freestyleFlowResult} Delivery={freestyleDeliveryResult} " +
                  $"AudibleTake={freestyleResultHasAudibleVoice} " +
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
        BuildFreestyleCommentFeed();
    }

    private void BuildFreestyleCommentFeed()
    {
        freestyleComments.Clear();
        freestyleCommentAuthors.Clear();
        freestyleCommentPersonas.Clear();
        freestyleCommentFirstVisible = 0;
        var analyzedBarCount = 0;
        var promptHitCount = 0;
        var meaningfulHitCount = 0;
        foreach (var analysis in freestyleAnalyses)
        {
            if (analysis == null) continue;
            analyzedBarCount++;
            if (analysis.wordPresent) promptHitCount++;
            if (analysis.meaningfulUse) meaningfulHitCount++;
        }
        var missedPromptCount = Mathf.Max(0,
            analyzedBarCount - promptHitCount);
        var strongestLine = FreestyleStrongestCommentLine();
        var wordComment = analyzedBarCount > 0 && promptHitCount == 0
            ? SettingsText(
                $"{analyzedBarCount} 个指定词，一个都没写进去。你不是没接住题，你是把题目拉黑了。",
                $"{analyzedBarCount} PROMPTS, ZERO USED. YOU DIDN'T MISS THE ASSIGNMENT — YOU BLOCKED IT.")
            : missedPromptCount > 0
                ? SettingsText(
                    $"{analyzedBarCount} 个指定词漏了 {missedPromptCount} 个。这个命中率不像 Freestyle，像闭着眼删题。",
                    $"MISSED {missedPromptCount} OF {analyzedBarCount} PROMPTS. THAT'S NOT FREESTYLE ACCURACY; THAT'S DELETING THE TEST BLINDFOLDED.")
            : meaningfulHitCount == 0
                ? SettingsText(
                    "字面上碰到了词，句子却当场死亡。把答案贴上去不等于写出一条 Bar。",
                    "THE WORDS APPEARED AND THE BARS DIED ON CONTACT. PASTING ANSWERS ISN'T WRITING.")
            : freestyleWordCraftScore >= 78
            ? SettingsText($"本来等着抓你硬塞词，“{strongestLine}”这句倒真挑不出缝。",
                $"I WAS WAITING TO CATCH A FORCED WORD, BUT “{strongestLine}” LEFT NO SEAM TO PICK AT.")
            : freestyleWordCraftScore >= 55
                ? SettingsText("词是接住了，Punchline 却没来。像接到快递以后只留下纸箱。",
                    "YOU CAUGHT THE WORDS AND LOST THE PUNCHLINES. LIKE KEEPING THE BOX AND THROWING OUT THE DELIVERY.")
                : SettingsText("指定词都在，能打的句子不在。四张答题卡拼不成一段 Verse。",
                    "THE PROMPTS ARE HERE; THE BARS AREN'T. FOUR ANSWER CARDS DON'T MAKE A VERSE.");
        AddFreestyleComment("@barcounter_16", CommentPersona.RapHead,
            wordComment);

        TryGetFreestyleCommentRhymePair(out var previousEnding,
            out var currentEnding);
        var rhymeComment = freestyleRhymeScore >= 67
            ? SettingsText($"“{previousEnding} / {currentEnding}”这组算你押中了，至少没让耳朵白等。",
                $"“{previousEnding} / {currentEnding}” ACTUALLY LANDED. AT LEAST OUR EARS DIDN'T WAIT FOR NOTHING.")
            : freestyleRhymeScore > 0
                ? SettingsText("押中一次就急着收工？那不叫押韵，叫车祸现场两块零件刚好对上。",
                    "ONE RHYME AND YOU CLOCKED OUT? THAT'S TWO PIECES OF A CAR CRASH HAPPENING TO MATCH.")
                : SettingsText("四句各走各的，韵脚连失踪人口登记都懒得给你填。",
                    "FOUR BARS WENT FOUR DIRECTIONS. EVEN THE MISSING-PERSONS DESK GAVE UP ON YOUR RHYMES.");
        AddFreestyleComment("@scrollingpast", CommentPersona.Casual,
            rhymeComment);

        var voiceComment = !freestyleResultHasAudibleVoice
            ? SettingsText(
                "麦克风录到的唯一完整表演是空气。你交了四行字，然后让静音负责 One Take。",
                "THE ONLY COMPLETE PERFORMANCE ON THE MIC WAS AIR. YOU SUBMITTED FOUR LINES AND LET SILENCE HANDLE THE ONE TAKE.")
            : freestyleFlowResult >= 70
            ? SettingsText("嘴没掉出拍子，今天这条确实没什么好喷。",
                "YOU STAYED IN THE POCKET. ANNOYINGLY, THERE'S NOT MUCH TO ROAST HERE.")
            : freestyleFlowResult >= 48
                ? SettingsText("偶尔踩中一拍不叫 Flow，那叫运气。后半段 Beat 都在等你。",
                    "HITTING A BEAT BY ACCIDENT ISN'T FLOW. THE SECOND HALF WAS WAITING FOR YOU.")
                : SettingsText("Beat 在往前跑，你在后面追鞋带。One Take 被你唱成了掉队实录。",
                    "THE BEAT RAN AHEAD WHILE YOU TRIPPED OVER YOUR LACES. THAT ONE TAKE WAS A MISSING-PERSON REPORT.");
        AddFreestyleComment("@pocketwatcher", CommentPersona.RapHead,
            voiceComment);

        var overall = !freestyleResultHasAudibleVoice && promptHitCount == 0
            ? SettingsText(
                "指定词没来，声音也没来。这场 Freestyle 最有存在感的是提交按钮。",
                "NO PROMPTS, NO VOICE. THE SUBMIT BUTTON HAD THE STRONGEST PRESENCE IN THIS FREESTYLE.")
            : !freestyleResultHasAudibleVoice
                ? SettingsText(
                    "这是歌词草稿，不是 One Take。评论区被迫给一段静音评 Flow。",
                    "THIS IS A LYRIC DRAFT, NOT A ONE TAKE. THE COMMENTS GOT ASKED TO REVIEW THE FLOW OF SILENCE.")
                : promptHitCount == 0
                    ? SettingsText(
                        "你绕开四个指定词的技术，比你押韵的技术稳定多了。",
                        "YOUR SKILL AT DODGING FOUR PROMPTS WAS FAR MORE CONSISTENT THAN YOUR RHYMING.")
                    : freestyleCrowdReactions.Count > 0
                        ? freestyleCrowdReactions[0]
                        : Loc("freestyle.ui.crowd_title");
        AddFreestyleComment("@basementangel",
            freestyleFinalScore >= 55 ? CommentPersona.Fan : CommentPersona.Hater,
            overall);

        AddFreestyleComment("@busstop.wav", CommentPersona.Casual,
            FreestyleCasualResultComment());
        AddFreestyleComment("@skipbutton", CommentPersona.Hater,
            FreestyleHaterResultComment());
        AddFreestyleComment("@dayone_dre", CommentPersona.Fan,
            FreestyleFanResultComment());
        AddFreestyleComment("@basementkid", CommentPersona.Casual,
            FreestylePromptResultComment(analyzedBarCount, promptHitCount,
                meaningfulHitCount));

        // Keep the thread at a stable length even if localization or a future
        // content edit accidentally duplicates one of the authored comments.
        var fallbackIndex = 0;
        while (freestyleComments.Count < FreestyleCommentTarget)
        {
            var fallback = freestyleCrowdReactions.Count > 0
                ? freestyleCrowdReactions[fallbackIndex %
                    freestyleCrowdReactions.Count]
                : SettingsText(
                    $"第 {fallbackIndex + 1} 排听完了，意见暂时比这条 Bar 完整。",
                    $"ROW {fallbackIndex + 1} FINISHED LISTENING. THE OPINION IS CURRENTLY MORE COMPLETE THAN THE BAR.");
            AddFreestyleComment(
                fallbackIndex % 2 == 0 ? "@scrollingpast" : "@nightbus.mp3",
                fallbackIndex % 2 == 0
                    ? CommentPersona.Casual : CommentPersona.Fan,
                fallback);
            fallbackIndex++;
            if (fallbackIndex > 12)
            {
                // The indexed suffix guarantees progress without ever showing
                // a blank thread if every crowd line happens to be identical.
                AddFreestyleComment("@scrollingpast", CommentPersona.Casual,
                    SettingsText($"现场补评 #{fallbackIndex:00}：这轮我听完了。",
                        $"LIVE NOTE #{fallbackIndex:00}: I FINISHED THE ROUND."));
            }
        }
    }

    private string FreestyleCasualResultComment()
    {
        if (freestyleFinalScore >= 78)
            return SettingsText(
                "第三个词落下来的时候，我旁边那桌终于不聊天了。",
                "WORD THREE LANDED AND THE TABLE NEXT TO ME FINALLY STOPPED TALKING.");
        if (freestyleFinalScore >= 55)
            return SettingsText(
                "有两句我会倒回去听，另外两句建议留在现场。",
                "I'D REWIND TWO OF THOSE BARS. THE OTHER TWO CAN STAY IN THE ROOM.");
        return SettingsText(
            "我留下来等它翻盘，结果只等到主持人宣布结束。",
            "I STAYED FOR THE COMEBACK AND ONLY HEARD THE HOST CALL TIME.");
    }

    private string FreestyleHaterResultComment()
    {
        if (freestyleFinalScore >= 78)
            return SettingsText(
                "本来等你翻车，结果只等到我自己闭嘴。",
                "I WAITED FOR THE CRASH AND ONLY GOT MYSELF TO SHUT UP.");
        if (freestyleFinalScore >= 55)
            return SettingsText(
                "别急着庆祝，Beat 只是这次没把你甩下去。",
                "DON'T CELEBRATE. THE BEAT JUST DIDN'T LEAVE YOU THIS TIME.");
        return SettingsText(
            "One Take 不是让每个错误只犯一次。",
            "ONE TAKE DOESN'T MEAN MAKING EACH MISTAKE EXACTLY ONCE.");
    }

    private string FreestyleFanResultComment()
    {
        if (freestyleFinalScore >= 78)
            return SettingsText(
                "这轮我能护，而且不需要先声明自己是粉丝。",
                "I CAN DEFEND THIS ROUND WITHOUT ANNOUNCING I'M A FAN FIRST.");
        if (freestyleFinalScore >= 55)
            return SettingsText(
                "中间那两句真站住了，剩下的下次一起带回来。",
                "THE MIDDLE TWO BARS STOOD UP. BRING THE REST BACK NEXT ROUND.");
        return SettingsText(
            "我还在，但这次先假装电台信号不好。",
            "I'M STILL HERE. FOR THIS ROUND I'M BLAMING THE RADIO SIGNAL.");
    }

    private string FreestylePromptResultComment(int analyzedBarCount,
        int promptHitCount, int meaningfulHitCount)
    {
        if (analyzedBarCount > 0 && meaningfulHitCount == analyzedBarCount)
            return SettingsText(
                "四个词都不是来点名的，确实被你写进句子里了。",
                "ALL FOUR PROMPTS BECAME BARS INSTEAD OF JUST ANSWERING ROLL CALL.");
        if (promptHitCount == 0)
            return SettingsText(
                "主持人递了四个词，你用四句证明自己已读不回。",
                "THE HOST SENT FOUR WORDS. YOU ANSWERED WITH FOUR READ RECEIPTS.");
        return SettingsText(
            $"{analyzedBarCount} 个词接住 {promptHitCount} 个，剩下的还在台边等上场。",
            $"CAUGHT {promptHitCount} OF {analyzedBarCount} PROMPTS. THE REST ARE STILL WAITING OFFSTAGE.");
    }

    private string FreestyleStrongestCommentLine()
    {
        var bestIndex = -1;
        var bestScore = float.MinValue;
        for (var index = 0; index < freestyleAnalyses.Count; index++)
        {
            var analysis = freestyleAnalyses[index];
            if (analysis == null || string.IsNullOrWhiteSpace(analysis.playerLine) ||
                analysis.totalScore <= bestScore) continue;
            bestScore = analysis.totalScore;
            bestIndex = index;
        }
        if (bestIndex < 0) return SettingsText("这一句", "THIS BAR");
        var line = freestyleAnalyses[bestIndex].playerLine.Trim();
        const int maximumLength = 20;
        return line.Length <= maximumLength
            ? line : line.Substring(0, maximumLength - 1) + "…";
    }

    private bool TryGetFreestyleCommentRhymePair(out string previousEnding,
        out string currentEnding)
    {
        previousEnding = SettingsText("上一句", "LAST BAR");
        currentEnding = SettingsText("这一句", "THIS BAR");
        for (var index = 1; index < freestyleAnalyses.Count; index++)
        {
            if (freestyleAnalyses[index].rhymeBonus <= 0f) continue;
            if (!TryFindFreestyleRhymeMatchDetails(
                    freestyleAnalyses[index].playerLine, index,
                    out var matchedLine, out _, out var matchingUnits,
                    out _)) continue;
            var previous = FreestyleRhymeHighlightToken(matchedLine,
                matchingUnits);
            var current = FreestyleRhymeHighlightToken(
                freestyleAnalyses[index].playerLine, matchingUnits);
            previousEnding = string.IsNullOrWhiteSpace(previous)
                ? previousEnding : previous;
            currentEnding = string.IsNullOrWhiteSpace(current)
                ? currentEnding : current;
            return true;
        }
        return false;
    }

    private void AddFreestyleComment(string author, CommentPersona persona,
        string comment)
    {
        if (string.IsNullOrWhiteSpace(comment) ||
            freestyleComments.Contains(comment)) return;
        freestyleComments.Add(comment);
        freestyleCommentAuthors.Add(author);
        freestyleCommentPersonas.Add(persona);
    }

    private void UpdateFreestyleCommentReveal()
    {
        if (freestyleVisibleCommentCount >= freestyleComments.Count ||
            Time.unscaledTime < freestyleNextCommentRevealAt) return;
        freestyleVisibleCommentCount++;
        freestyleCommentFirstVisible = Mathf.Max(0,
            freestyleVisibleCommentCount - FreestyleCommentViewportRows);
        freestyleNextCommentRevealAt = Time.unscaledTime + .62f;
        if (releaseSfxSource != null && releaseCommentClip != null)
            releaseSfxSource.PlayOneShot(releaseCommentClip, .58f);
    }

    private void AcknowledgeFreestyleResult()
    {
        if (freestyleResultAcknowledged) return;
        freestyleResultAcknowledged = true;
        freestyleThreadStartedAt = Time.unscaledTime;
        freestyleVisibleCommentCount = 0;
        freestyleCommentFirstVisible = 0;
        freestyleNextCommentRevealAt = Time.unscaledTime + 1.15f;
        PlayReleaseSfx(releaseRevealClip, 1.08f, .58f);
    }

    private void FinishFreestyleChallenge()
    {
        // Result actions and Escape can be received in adjacent IMGUI events.
        // Completion must be idempotent or the reward can be granted twice.
        if (freestyleStoryComplete) return;

        StopFreestyleRadioBgm();
        var fanReward = 7 + Mathf.Max(0, (freestyleFinalScore - 50) / 5);
        cash += 80;
        fans += fanReward;
        labelHealth = Mathf.Clamp(labelHealth +
            (freestyleFinalScore >= 64 ? 4 : 1), 0, 100);
        careerEventPending = false;
        careerEventResolved = false;
        careerEventResult = "";
        // The radio appearance follows UNKNOWN's second conversation. Once it
        // is complete, UNKNOWN can send the third message containing TRACK 05.
        freestyleStoryComplete = true;
        anonymousContactUnlocked = true;
        track05InvitePending = true;
        phoneNotificationWasPending = false;
        stage = Stage.Brief;
        phoneOpen = false;
        taskUnread = true;
        contactsUnread = true;
        StopMicrophoneInput();

        // Activate UNKNOWN now, while this result is being committed. The old
        // flow only left a pending bit for a later studio OnGUI pass; returning
        // through Escape or a hot reload could therefore strand the story
        // between Freestyle and TRACK 05 without ever showing the message.
        ActivateTrack05Invite(false);
        status = LocFormat("freestyle.status.complete", fanReward);
        SaveCareerProgress();
    }

    private void ExitFreestyleToStudio()
    {
        if (freestylePhase == FreestylePhase.Result)
        {
            // Once the one-take has produced a result, Back/Escape is another
            // way of leaving the result screen, not a cancellation. Commit the
            // same reward and next-story message as CLAIM & RETURN.
            FinishFreestyleChallenge();
            return;
        }

        if (freestylePhase != FreestylePhase.Intro)
        {
            status = Loc("freestyle.status.in_progress");
            return;
        }
        StopFreestyleRadioBgm();
        StopFreestyleRecordingBgm();
        CancelRecordingForNavigation();
        stage = Stage.Brief;
        phoneOpen = false;
        status = Loc("freestyle.status.back");
        SaveCareerProgress();
    }

    private void PlayFreestyleRadioBgm(bool restart)
    {
        if (freestyleRadioBgmSource == null)
        {
            freestyleRadioBgmSource = CreatePillMusicAudioSource(
                "Music · Freestyle Radio", PillAudioRole.Music);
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

    private bool ScheduleFreestyleRecordingBgm(double dspStart)
    {
        if (stage != Stage.Freestyle ||
            freestylePhase != FreestylePhase.OneTake)
            return false;

        if (freestyleRecordingBgmSource == null)
        {
            freestyleRecordingBgmSource = CreatePillMusicAudioSource(
                "Music · Freestyle Recording Beat", PillAudioRole.Beat);
            freestyleRecordingBgmSource.playOnAwake = false;
            freestyleRecordingBgmSource.loop = true;
            freestyleRecordingBgmSource.spatialBlend = 0f;
            // Leave enough headroom for the player's live vocal.
            freestyleRecordingBgmSource.volume = .28f;
        }
        if (freestyleRecordingBgmClip == null)
            freestyleRecordingBgmClip = Resources.Load<AudioClip>(
                FreestyleRecordingBgmResource);
        if (freestyleRecordingBgmClip == null)
        {
            Debug.LogWarning("[FREESTYLE] Recording BGM resource was not found: " +
                             FreestyleRecordingBgmResource);
            return false;
        }

        freestyleRecordingBgmSource.Stop();
        freestyleRecordingBgmSource.clip = freestyleRecordingBgmClip;
        freestyleRecordingBgmSource.time = 0f;
        freestyleRecordingBgmSource.PlayScheduled(dspStart);
        return true;
    }

    private void StopFreestyleRecordingBgm()
    {
        if (freestyleRecordingBgmSource == null) return;
        freestyleRecordingBgmSource.Stop();
        freestyleRecordingBgmSource.time = 0f;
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
        // IMGUI color state survives across controls and can also be restored
        // from a Play Mode hot reload. Freestyle relies on GUI.color to tint
        // white label styles, so a stale black content color makes every rule
        // and host line render almost black even though the panels are valid.
        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUI.backgroundColor = Color.white;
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
        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUI.backgroundColor = Color.white;
    }

    private void EnsureFreestyleVisuals()
    {
        if (freestyleHostReactionsTexture == null)
            freestyleHostReactionsTexture = Resources.Load<Texture2D>(
                "Freestyle/RadioHostReactionsV2");
        var stylesReady = freestyleHeaderStyle != null &&
                          freestyleWordStyle != null &&
                          freestylePanelTitleStyle != null &&
                          freestyleBodyStyle != null &&
                          freestyleButtonStyle != null &&
                          freestyleInputStyle != null &&
                          freestyleRuleTitleStyle != null &&
                          freestyleRuleDetailStyle != null &&
                          freestyleActionMetaStyle != null &&
                          freestyleActionLabelStyle != null;
        if (stylesReady)
        {
            RestoreFreestyleStyleColors();
            return;
        }
        freestyleHeaderStyle = new GUIStyle(titleStyle)
        {
            fontSize = 24,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        freestyleWordStyle = new GUIStyle(titleStyle)
        {
            fontSize = 42,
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
        RestoreFreestyleStyleColors();
    }

    private void RestoreFreestyleStyleColors()
    {
        // GUIStyle instances can remain non-null after a script reload while
        // their state colors fall back to black. All page accents are applied
        // through GUI.color, so label states need a neutral white base.
        SetFreestyleStyleTextColor(freestyleHeaderStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleWordStyle, Color.white);
        SetFreestyleStyleTextColor(freestylePanelTitleStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleBodyStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleButtonStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleRuleTitleStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleRuleDetailStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleActionMetaStyle, Color.white);
        SetFreestyleStyleTextColor(freestyleActionLabelStyle, Color.white);
        if (freestyleInputStyle == null) return;
        var inputColor = new Color(.88f, .94f, .94f);
        freestyleInputStyle.normal.textColor = inputColor;
        freestyleInputStyle.hover.textColor = inputColor;
        freestyleInputStyle.active.textColor = Color.white;
        freestyleInputStyle.focused.textColor = Color.white;
    }

    private static void SetFreestyleStyleTextColor(GUIStyle style,
        Color color)
    {
        if (style == null) return;
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.active.textColor = color;
        style.focused.textColor = color;
        style.onNormal.textColor = color;
        style.onHover.textColor = color;
        style.onActive.textColor = color;
        style.onFocused.textColor = color;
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
        return UiButton(rect, GUIContent.none, GUIStyle.none);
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
        GUI.Label(new Rect(wordPanel.x + 24f, wordPanel.y + 82f,
                wordPanel.width - 48f, 84f),
            word.DisplayText(UsesEnglishContent()), freestyleWordStyle);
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
        // Keep the editor neutral. A live rhyme is only a preview and tinting
        // the TextArea changes every character, which made the whole bar look
        // like a confirmed rhyme. Confirmed rhyme tokens are highlighted by
        // the read-only labels below instead.
        DrawFreestyleInset(inputRect, beatIce);
        if (freestylePhase == FreestylePhase.Writing)
        {
            var inputEventType = Event.current.type;
            var inputEventCharacter = Event.current.character;
            var previousInput = freestyleInput;
            var editableRect = new Rect(inputRect.x + 6f,
                inputRect.y + 6f, inputRect.width - 12f,
                inputRect.height - 12f);
            // Draw text through the real editor. Keeping its glyphs
            // transparent breaks IME composition: the candidate text has not
            // entered freestyleInput yet, so the rich label underneath is
            // empty while the active composition is also invisible.
            var editingStyle = new GUIStyle(freestyleInputStyle)
            {
                richText = false
            };
            var inputTextColor = new Color(.88f, .94f, .94f);
            SetFreestyleStyleTextColor(editingStyle, inputTextColor);
            editingStyle.active.textColor = Color.white;
            editingStyle.focused.textColor = Color.white;
            editingStyle.onActive.textColor = Color.white;
            editingStyle.onFocused.textColor = Color.white;
            var savedGuiColor = GUI.color;
            var savedContentColor = GUI.contentColor;
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
            GUI.SetNextControlName("FreestyleBarInput");
            freestyleInput = GUI.TextArea(editableRect, freestyleInput, 120,
                editingStyle);
            GUI.contentColor = savedContentColor;
            GUI.color = savedGuiColor;
            DrawReactiveInputFx("FreestyleBarInput", editableRect,
                editingStyle, previousInput, freestyleInput,
                inputEventType, inputEventCharacter, beatIce,
                currentRhymeHit);
            if (freestyleInputFocusPending && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("FreestyleBarInput");
                freestyleInputFocusPending = false;
            }
        }
        else
        {
            var lockedStyle = new GUIStyle(freestyleInputStyle);
            lockedStyle.richText = true;
            GUI.Label(new Rect(inputRect.x + 18f, inputRect.y + 10f,
                inputRect.width - 36f, inputRect.height - 20f),
                HighlightFreestyleRhymeTokenWithUnits(
                    freestyleBars[freestyleRound], currentRhymeHit,
                    FreestyleBarRhymeMatchingUnits(freestyleRound)),
                lockedStyle);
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
        var matchedLine = "";
        var matchingUnits = 0;
        var similarity = 0f;
        var matched = rhymeHit && TryFindFreestyleRhymeMatchDetails(
            freestyleInput, freestyleRound, out matchedLine, out _,
            out matchingUnits, out similarity);
        var ending = matched
            ? FreestyleRhymeHighlightToken(matchedLine, matchingUnits)
            : FreestylePriorEndingsLabel();
        if (string.IsNullOrWhiteSpace(ending))
            ending = SettingsText("未填写", "EMPTY");
        var panel = new Rect(wordPanel.x + 22f, wordPanel.y + 264f,
            wordPanel.width - 44f, 42f);
        var accent = rhymeHit ? beatRose : beatLavender;
        DrawFreestyleInset(panel, accent);
        GUI.color = accent;
        GUI.Label(new Rect(panel.x + 12f, panel.y + 7f, 138f,
                panel.height - 14f),
            matched
                ? SettingsText("押中末尾", "MATCHED END")
                : SettingsText("已有末尾", "EARLIER ENDS"),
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
                matched && similarity < .68f
                    ? SettingsText("近押命中", "NEAR RHYME")
                    : SettingsText("押韵命中", "RHYME LINK"), hitStyle);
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
               TryFindFreestyleRhymeMatch(freestyleInput, freestyleRound,
                   out _, out _);
    }

    private bool TryFindFreestyleRhymeMatch(string currentLine,
        int priorLineCount, out string matchedLine, out int matchedIndex)
    {
        return TryFindFreestyleRhymeMatchDetails(currentLine, priorLineCount,
            out matchedLine, out matchedIndex, out _, out _);
    }

    private bool TryFindFreestyleRhymeMatchDetails(string currentLine,
        int priorLineCount, out string matchedLine, out int matchedIndex,
        out int matchingUnits, out float similarity)
    {
        matchedLine = "";
        matchedIndex = -1;
        matchingUnits = 0;
        similarity = 0f;
        if (string.IsNullOrWhiteSpace(currentLine)) return false;
        var lastPrior = Mathf.Min(priorLineCount, freestyleAnalyses.Count) - 1;
        for (var index = lastPrior; index >= 0; index--)
        {
            var analysis = freestyleAnalyses[index];
            if (analysis == null || string.IsNullOrWhiteSpace(analysis.playerLine) ||
                !TryCompareFreestyleRhyme(analysis.playerLine, currentLine,
                    out matchingUnits, out similarity)) continue;
            matchedLine = analysis.playerLine.Trim();
            matchedIndex = index;
            return true;
        }
        return false;
    }

    private string FreestylePriorEndingsLabel()
    {
        var endings = new List<string>();
        var priorCount = Mathf.Min(freestyleRound, freestyleAnalyses.Count);
        for (var index = 0; index < priorCount; index++)
        {
            var analysis = freestyleAnalyses[index];
            if (analysis == null || string.IsNullOrWhiteSpace(analysis.playerLine))
                continue;
            var ending = BuildRhymeLine(analysis.playerLine).highlightToken;
            if (!string.IsNullOrWhiteSpace(ending) && !endings.Contains(ending))
                endings.Add(ending);
        }
        return endings.Count == 0
            ? SettingsText("未填写", "EMPTY") : string.Join(" / ", endings);
    }

    private bool FreestyleLinesRhyme(string previousLine, string currentLine)
    {
        return TryCompareFreestyleRhyme(previousLine, currentLine,
            out _, out _);
    }

    private bool TryCompareFreestyleRhyme(string previousLine,
        string currentLine, out int matchingUnits, out float similarity)
    {
        matchingUnits = 0;
        similarity = 0f;
        if (string.IsNullOrWhiteSpace(previousLine) ||
            string.IsNullOrWhiteSpace(currentLine)) return false;
        var previous = BuildRhymeLine(previousLine);
        var current = BuildRhymeLine(currentLine);
        if (previous.exactUnits.Count == 0 || current.exactUnits.Count == 0)
            return false;
        // .48 is the broad "same vowel family" fallback used by the shared
        // analyser. It is useful for scoring near-rhymes, but too permissive
        // for a binary UI badge (for example 个 could be linked to "flow").
        // Only show/award the Freestyle rhyme link for a family match or
        // stronger result.
        // Repeating an ending is still a rhyme in the Freestyle rules. Keep
        // the pronunciation score intact instead of applying the recording
        // analyser's repeated-token penalty.
        similarity = CompareRhymeLines(previous, current, out matchingUnits,
            false);
        if (similarity >= .55f) return true;
        matchingUnits = 0;
        return false;
    }

    private string HighlightFreestyleRhymeToken(string line, bool rhymeHit)
    {
        return HighlightFreestyleRhymeTokenWithUnits(line, rhymeHit, 1);
    }

    private string HighlightFreestyleRhymeTokenWithUnits(string line,
        bool rhymeHit, int matchingUnits)
    {
        if (string.IsNullOrEmpty(line)) return "";
        if (!rhymeHit) return EscapeRichText(line);

        var token = FreestyleRhymeHighlightToken(line, matchingUnits);
        if (string.IsNullOrWhiteSpace(token)) return EscapeRichText(line);
        var position = line.LastIndexOf(token,
            StringComparison.OrdinalIgnoreCase);
        if (position < 0) return EscapeRichText(line);
        return EscapeRichText(line.Substring(0, position)) +
               "<b><color=#FF4FAE>" +
               EscapeRichText(line.Substring(position, token.Length)) +
               "</color></b>" +
               EscapeRichText(line.Substring(position + token.Length));
    }

    private string FreestyleRhymeHighlightToken(string line,
        int matchingUnits)
    {
        var rhymeLine = BuildRhymeLine(line);
        if (string.IsNullOrWhiteSpace(rhymeLine.highlightToken)) return "";
        if (rhymeLine.lastToken.Length != 1 ||
            rhymeLine.lastToken[0] < 0x3400 || rhymeLine.lastToken[0] > 0x9fff)
            return rhymeLine.highlightToken;
        var length = Mathf.Clamp(matchingUnits, 1, rhymeLine.ending.Length);
        return rhymeLine.ending.Substring(rhymeLine.ending.Length - length);
    }

    private bool FreestyleLineUsesNearRhyme(string line, int priorLineCount)
    {
        return TryFindFreestyleRhymeMatchDetails(line, priorLineCount,
                   out _, out _, out _, out var similarity) &&
               similarity < .68f;
    }

    private int FreestyleBarRhymeMatchingUnits(int barIndex)
    {
        if (barIndex < 0 || barIndex >= freestyleAnalyses.Count ||
            freestyleAnalyses[barIndex] == null)
            return 0;
        var best = 0;
        var current = freestyleAnalyses[barIndex];
        if (current.rhymeBonus > 0f &&
            TryFindFreestyleRhymeMatchDetails(current.playerLine, barIndex,
                out _, out _, out var ownUnits, out _))
            best = Mathf.Max(best, ownUnits);

        for (var index = barIndex + 1; index < freestyleAnalyses.Count; index++)
        {
            var analysis = freestyleAnalyses[index];
            if (analysis == null || analysis.rhymeBonus <= 0f ||
                string.IsNullOrWhiteSpace(analysis.playerLine)) continue;
            if (TryFindFreestyleRhymeMatchDetails(analysis.playerLine, index,
                    out _, out var matchedIndex, out var laterUnits, out _) &&
                matchedIndex == barIndex)
                best = Mathf.Max(best, laterUnits);
        }
        return best;
    }

    private bool FreestyleBarParticipatesInRhyme(int barIndex)
    {
        if (barIndex < 0 || barIndex >= freestyleAnalyses.Count ||
            freestyleAnalyses[barIndex] == null)
            return false;
        if (freestyleAnalyses[barIndex].rhymeBonus > 0f) return true;

        for (var index = barIndex + 1; index < freestyleAnalyses.Count; index++)
        {
            var analysis = freestyleAnalyses[index];
            if (analysis == null || analysis.rhymeBonus <= 0f ||
                string.IsNullOrWhiteSpace(analysis.playerLine)) continue;
            if (TryFindFreestyleRhymeMatch(analysis.playerLine, index,
                    out _, out var matchedIndex) && matchedIndex == barIndex)
                return true;
        }
        return false;
    }

    private string FreestyleFeedbackWithRhyme(string detail,
        FreestyleBarAnalysis analysis)
    {
        if (analysis == null || analysis.rhymeBonus <= 0f) return detail;
        var nearRhyme = FreestyleLineUsesNearRhyme(analysis.playerLine,
            freestyleRound);
        return detail + "\n" + SettingsText(
            $"{(nearRhyme ? "近押命中" : "押韵命中")}  +{Mathf.RoundToInt(analysis.rhymeBonus)}",
            $"{(nearRhyme ? "NEAR RHYME" : "RHYME LINK")}  +{Mathf.RoundToInt(analysis.rhymeBonus)}");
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
        var removedText = currentValue.Length < previousValue.Length;
        var typedPrintableKey = inputEventType == EventType.KeyDown &&
                                inputEventCharacter != '\0' &&
                                !char.IsControl(inputEventCharacter);
        if (!insertedText && !removedText &&
            !(textChanged && typedPrintableKey))
            return;

        EnsureFreestyleTypingAudio();
        var character = inputEventCharacter;
        if (removedText)
        {
            var removedAt = 0;
            var shared = Mathf.Min(previousValue.Length, currentValue.Length);
            while (removedAt < shared &&
                   previousValue[removedAt] == currentValue[removedAt])
                removedAt++;
            character = previousValue[Mathf.Clamp(removedAt, 0,
                previousValue.Length - 1)];
            // Deleting uses a lower, softer key-release tone so the player can
            // distinguish correction from adding a new attack word.
            freestyleTypingSfxSource.pitch = .70f + character % 5 * .018f;
            freestyleTypingSfxSource.PlayOneShot(freestyleTypingBlipClip, .62f);
            return;
        }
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
        var headerStyle = new GUIStyle(freestyleActionMetaStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        var sentenceStyle = new GUIStyle(freestyleBodyStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 12,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            richText = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var resultStyle = new GUIStyle(freestyleActionMetaStyle)
        {
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var liveMatchedIndex = -1;
        var liveMatchingUnits = 0;
        var liveRhyme = freestylePhase == FreestylePhase.Writing &&
                        TryFindFreestyleRhymeMatchDetails(freestyleInput,
                            freestyleRound, out _, out liveMatchedIndex,
                            out liveMatchingUnits, out _);
        for (var index = 0; index < 4; index++)
        {
            var slot = new Rect(rect.x + 12f + index * (width + gap),
                rect.y + 11f, width, rect.height - 22f);
            var analysis = index < freestyleAnalyses.Count
                ? freestyleAnalyses[index] : null;
            var submitted = analysis != null;
            var active = index == freestyleRound && !submitted;
            var successful = submitted &&
                             FreestyleFeedbackPolicy.IsSuccessfulHit(analysis);
            var submittedLine = submitted ? analysis.playerLine : "";
            var matched = submitted &&
                          (FreestyleBarParticipatesInRhyme(index) ||
                           liveRhyme && liveMatchedIndex == index);
            var activeRhyme = active && liveRhyme;
            var matchingUnits = submitted
                ? FreestyleBarRhymeMatchingUnits(index) : 0;
            if (liveRhyme && liveMatchedIndex == index)
                matchingUnits = Mathf.Max(matchingUnits, liveMatchingUnits);
            if (activeRhyme) matchingUnits = liveMatchingUnits;
            var accent = successful ? acid : submitted ? warning :
                active ? beatIce : beatLavender;
            DrawFreestyleInset(slot, accent);
            if (submitted)
            {
                GUI.color = new Color(accent.r, accent.g, accent.b, .09f);
                GUI.DrawTexture(new Rect(slot.x + 2f, slot.y + 2f,
                    slot.width - 4f, slot.height - 4f), whiteTexture);
                GUI.color = new Color(accent.r, accent.g, accent.b, .90f);
                GUI.DrawTexture(new Rect(slot.x, slot.yMax - 2f,
                    slot.width, 2f), whiteTexture);
                GUI.DrawTexture(new Rect(slot.xMax - 2f, slot.y, 2f,
                    slot.height), whiteTexture);
            }

            var target = index < freestyleWords.Count && index <= freestyleRound
                ? freestyleWords[index].DisplayText(UsesEnglishContent())
                : "???";
            GUI.color = successful ? acid : submitted ? warning :
                active ? beatIce : new Color(.34f, .31f, .38f);
            var headerWidth = submitted ? slot.width - 128f : slot.width - 20f;
            GUI.Label(new Rect(slot.x + 10f, slot.y + 2f,
                headerWidth, 17f), $"{index + 1:00}  {target}",
                headerStyle);
            if (submitted)
            {
                var resultLabel = successful
                    ? Loc("freestyle.feedback.word_hit")
                    : analysis.timedOut &&
                      string.IsNullOrWhiteSpace(analysis.playerLine)
                        ? Loc("freestyle.feedback.time_up")
                        : !analysis.wordPresent
                            ? Loc("freestyle.feedback.word_missed")
                            : Loc("freestyle.feedback.no_bar");
                GUI.Label(new Rect(slot.xMax - 116f, slot.y + 2f,
                    106f, 17f), resultLabel, resultStyle);
            }

            var sentence = submitted
                ? string.IsNullOrWhiteSpace(submittedLine)
                    ? SettingsText("未填写", "EMPTY") : submittedLine.Trim()
                : active
                    ? string.IsNullOrWhiteSpace(freestyleInput)
                        ? SettingsText("正在输入……", "WRITING…") : freestyleInput
                    : SettingsText("等待本轮", "WAITING");
            if (matched || activeRhyme)
                sentence = HighlightFreestyleRhymeTokenWithUnits(sentence,
                    true, matchingUnits);
            else
                sentence = EscapeRichText(sentence);
            GUI.color = successful ? Color.white : submitted
                ? new Color(1f, .72f, .76f) : active ? Color.white :
                new Color(.30f, .28f, .34f);
            GUI.Label(new Rect(slot.x + 10f, slot.y + 20f,
                slot.width - 20f, slot.height - 23f), sentence,
                sentenceStyle);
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
        var lockedLineStyle = new GUIStyle(freestyleBodyStyle)
        {
            richText = true
        };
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
                    : HighlightFreestyleRhymeTokenWithUnits(
                        freestyleBars[index],
                        FreestyleBarParticipatesInRhyme(index),
                        FreestyleBarRhymeMatchingUnits(index)), lockedLineStyle);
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
        var oneTakeLineStyle = new GUIStyle(freestyleBodyStyle)
        {
            richText = true
        };
        for (var index = 0; index < 4; index++)
        {
            var row = new Rect(bars.x + 18f, bars.y + 56f + index * 68f,
                bars.width - 36f, 56f);
            DrawFreestyleInset(row, index == 0 ? beatRose : beatLavender);
            GUI.Label(new Rect(row.x + 12f, row.y + 7f,
                row.width - 24f, row.height - 14f),
                $"{index + 1:00}  " +
                HighlightFreestyleRhymeTokenWithUnits(freestyleBars[index],
                    FreestyleBarParticipatesInRhyme(index),
                    FreestyleBarRhymeMatchingUnits(index)),
                oneTakeLineStyle);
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
        DrawFreestyleReleaseForumPlate();
        if (!freestyleResultAcknowledged)
        {
            DrawFreestyleCinematicResult();
            return;
        }

        DrawFreestyleReleaseThread();
    }

    private void DrawFreestyleReleaseForumPlate()
    {
        var plate = ReleasePlateLocalRect();
        GUI.color = Color.white;
        if (releaseForumPlateTexture != null)
            GUI.DrawTexture(plate, releaseForumPlateTexture,
                ScaleMode.StretchToFill);
        else
        {
            GUI.color = new Color(.012f, .014f, .026f);
            GUI.DrawTexture(plate, whiteTexture);
        }

        var screen = ReleasePlateRect(125f, 92f, 1320f, 742f);
        GUI.color = new Color(1f, 1f, 1f, .035f);
        GUI.DrawTextureWithTexCoords(screen, noiseTexture,
            new Rect(Time.unscaledTime * .31f,
                Time.unscaledTime * .07f, 14f, 8f));
        GUI.color = Color.white;

        GUI.Label(ReleasePlateRect(165f, 104f, 560f, 45f),
            ReleaseForumBrand(UsesEnglishContent()) +
            SettingsText(" // 即兴讨论帖", " // FREESTYLE THREAD"),
            releaseHeaderStyle);
        GUI.Label(ReleasePlateRect(785f, 105f, 168f, 42f),
            "● LOCAL / OFFLINE", releaseSmallStyle);
        GUI.Label(ReleasePlateRect(970f, 105f, 112f, 42f),
            SettingsText("在线 34", "ONLINE 34"), releaseSmallStyle);
        DrawReleaseHeaderCounters(
            SettingsText($"回复 {freestyleVisibleCommentCount:00}",
                $"REPLIES {freestyleVisibleCommentCount:00}"),
            "THREAD // ONE TAKE");
    }

    private void DrawFreestyleCinematicResult()
    {
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - freestyleResultStartedAt);
        var panel = new Rect(190f, 118f, 800f, 525f);
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f,
                panel.width - 52f, 38f),
            "FREESTYLE RESULT // ONE TAKE", releaseHeaderStyle);

        if (elapsed >= .30f)
        {
            GUI.color = beatIce;
            GUI.Label(new Rect(panel.x + 70f, panel.y + 72f,
                    170f, 56f),
                SettingsText("综合等级", "GRADE"), releaseHeaderStyle);
            GUI.color = freestyleGrade == "S" ? acid : beatIce;
            GUI.Label(new Rect(panel.x + 170f, panel.y + 62f,
                    panel.width - 340f, 96f),
                freestyleGrade, releaseBadgeStyle);
            GUI.color = Color.white;
        }

        if (elapsed >= .92f)
            DrawFreestyleResultMetrics(panel, panel.y + 166f, elapsed);

        var totalProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(1.62f, 2.52f, elapsed));
        DrawCinematicScoreRow(panel, panel.y + 282f,
            SettingsText("综合评分", "OVERALL SCORE"),
            freestyleFinalScore, totalProgress, beatRose,
            elapsed >= 1.62f);

        if (elapsed >= 2.82f)
        {
            var rewardProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(2.82f, 3.62f, elapsed));
            var fanReward = 7 + Mathf.Max(0,
                (freestyleFinalScore - 50) / 5);
            GUI.color = new Color(.025f, .045f, .06f, .95f);
            GUI.DrawTexture(new Rect(panel.x + 28f, panel.yMax - 76f,
                panel.width - 56f, 54f), whiteTexture);
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 48f, panel.yMax - 70f,
                    panel.width - 96f, 42f),
                $"¥ {Mathf.RoundToInt(80f * rewardProgress):N0}　" +
                $"{SettingsText("粉丝", "FANS")} +" +
                $"{Mathf.RoundToInt(fanReward * rewardProgress)}　" +
                $"{SettingsText("声望", "REP")} +" +
                $"{Mathf.RoundToInt((freestyleFinalScore >= 64 ? 4f : 1f) * rewardProgress)}",
                releaseLabelStyle);
            GUI.color = Color.white;
        }

        if (elapsed < 3.72f) return;
        var next = new Rect(850f, 668f, 265f, 50f);
        GUI.color = new Color(.008f, .026f, .038f, .98f);
        GUI.DrawTexture(new Rect(next.x + 3f, next.y + 3f,
            next.width, next.height), whiteTexture);
        GUI.color = acid;
        DrawOutline(next, 2f);
        GUI.color = Color.white;
        if (UiButton(next, GUIContent.none, GUIStyle.none))
            AcknowledgeFreestyleResult();
        var style = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 13
        };
        GUI.Label(next, SettingsText("查看评论  >", "VIEW COMMENTS  >"),
            style);
        if (next.Contains(Event.current.mousePosition)) UseHandCursor(next);
        GUI.color = Color.white;
    }

    private void DrawFreestyleResultMetrics(Rect panel, float y, float elapsed)
    {
        GUI.color = beatIce;
        GUI.Label(new Rect(panel.x + 30f, y - 24f,
                panel.width - 60f, 22f),
            SettingsText("即兴表现", "FREESTYLE PERFORMANCE"),
            releaseSmallStyle);
        GUI.color = Color.white;
        const float gap = 8f;
        var width = (panel.width - 60f - gap * 3f) / 4f;
        DrawFreestyleResultMetric(new Rect(panel.x + 30f, y,
                width, 72f),
            Loc("freestyle.ui.metric.wordplay"),
            freestyleWordCraftScore, beatRose, elapsed >= .92f);
        DrawFreestyleResultMetric(new Rect(panel.x + 30f + width + gap,
                y, width, 72f),
            Loc("freestyle.ui.metric.rhyme"),
            freestyleRhymeScore, beatIce, elapsed >= 1.06f);
        DrawFreestyleResultMetric(new Rect(panel.x + 30f +
                (width + gap) * 2f, y, width, 72f),
            Loc("freestyle.ui.metric.flow"),
            freestyleFlowResult, acid, elapsed >= 1.20f);
        DrawFreestyleResultMetric(new Rect(panel.x + 30f +
                (width + gap) * 3f, y, width, 72f),
            Loc("freestyle.ui.metric.delivery"),
            freestyleDeliveryResult, beatLavender, elapsed >= 1.34f);
    }

    private void DrawFreestyleReleaseThread()
    {
        // Repair an already-open result after a script hot reload. Older
        // sessions persisted the original four-item feed, so waiting for the
        // next challenge was otherwise the only way to see the expanded list.
        if (freestyleComments.Count < FreestyleCommentTarget &&
            freestyleAnalyses.Count > 0)
            BuildFreestyleCommentFeed();

        var threadElapsed = Mathf.Max(0f,
            Time.unscaledTime - freestyleThreadStartedAt);
        var slide = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(0f, .77f, threadElapsed));
        var centered = new Rect(190f, 118f, 800f, 525f);
        var docked = ReleasePlateRect(145f, 174f, 370f, 588f);
        var summaryRect = LerpRect(centered, docked, slide);
        DrawFreestyleThreadSummary(summaryRect, slide);
        if (slide < .999f) return;

        GUI.Label(ReleasePlateRect(555f, 178f, 430f, 34f),
            SettingsText("置顶评价 // 负一层电台",
                "PINNED REVIEW // B1MENT RADIO"), releaseHeaderStyle);
        DrawFreestyleHostFrame(ReleasePlateRect(559f, 232f, 73f, 82f),
            freestyleHostReaction, 0);
        GUI.Label(ReleasePlateRect(652f, 220f, 720f, 88f),
            FreestyleHostResultReview(), releaseCommentStyle);
        GUI.Label(ReleasePlateRect(652f, 301f, 360f, 28f),
            SettingsText($"刚刚 · 综合 {freestyleFinalScore:000}",
                $"JUST NOW · SCORE {freestyleFinalScore:000}"),
            releaseSmallStyle);

        GUI.Label(ReleasePlateRect(548f, 355f, 300f, 34f),
            SettingsText("现场评论", "LIVE COMMENTS"), releaseHeaderStyle);
        DrawFreestyleThreadCommentRows();

        var requiredComments = freestyleComments.Count;
        if (freestyleVisibleCommentCount < requiredComments)
        {
            var frame = Mathf.FloorToInt(Time.unscaledTime * 5f) % 4;
            var dots = new string('●', frame) + new string('·', 3 - frame);
            GUI.color = beatIce;
            GUI.Label(ReleasePlateRect(985f, 710f, 405f, 42f),
                SettingsText($"评论加载中 {dots}",
                    $"LOADING COMMENTS {dots}"), releaseSmallStyle);
            GUI.color = Color.white;
            return;
        }

        var claim = ReleasePlateRect(1015f, 772f, 386f, 52f);
        if (UiButton(claim, GUIContent.none, GUIStyle.none))
            FinishFreestyleChallenge();
        GUI.Label(claim,
            SettingsText("领取奖励并返回  >", "CLAIM & RETURN  >"),
            releaseButtonStyle);
        if (claim.Contains(Event.current.mousePosition)) UseHandCursor(claim);
    }

    private void DrawFreestyleThreadSummary(Rect panel, float compactness)
    {
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        var title = new GUIStyle(releaseHeaderStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(23f, 15f, compactness))
        };
        var label = new GUIStyle(releaseLabelStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(21f, 14f, compactness))
        };
        var badge = new GUIStyle(releaseBadgeStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(56f, 40f, compactness)),
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 10f,
            panel.width - 36f, 38f), "FREESTYLE RESULT", title);
        GUI.color = freestyleGrade == "S" ? acid : beatIce;
        GUI.Label(new Rect(panel.x + panel.width * .52f, panel.y + 48f,
            panel.width * .40f, 66f), freestyleGrade, badge);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 58f,
            panel.width * .48f, 42f), SettingsText("综合等级", "GRADE"), label);

        var rowY = panel.y + 134f;
        var rowGap = Mathf.Max(54f, (panel.height - 250f) / 4f);
        DrawDockedScoreRow(panel, rowY,
            SettingsText("用词", "WORDS"), freestyleWordCraftScore,
            beatRose, label);
        DrawDockedScoreRow(panel, rowY + rowGap,
            SettingsText("押韵", "RHYME"), freestyleRhymeScore,
            beatIce, label);
        DrawDockedScoreRow(panel, rowY + rowGap * 2f,
            SettingsText("节奏", "FLOW"), freestyleFlowResult,
            acid, label);
        DrawDockedScoreRow(panel, rowY + rowGap * 3f,
            SettingsText("演绎", "DELIVERY"), freestyleDeliveryResult,
            beatLavender, label);

        GUI.color = acid;
        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 68f,
                panel.width - 40f, 34f),
            $"{SettingsText("综合", "OVERALL")} {freestyleFinalScore:000}　" +
            $"¥80", label);
        GUI.color = Color.white;
    }

    private string FreestyleHostResultReview()
    {
        var promptHitCount = 0;
        foreach (var analysis in freestyleAnalyses)
            if (analysis != null && analysis.wordPresent) promptHitCount++;
        if (!freestyleResultHasAudibleVoice && promptHitCount == 0)
            return SettingsText(
                "四个指定词全躲开了，麦克风也一秒没听见你。这不是试麦，是交白卷时顺手把声音关了。",
                "YOU DODGED ALL FOUR PROMPTS AND THE MIC NEVER HEARD YOU. THAT'S NOT A MIC CHECK; THAT'S A BLANK TEST WITH SOUND OFF.");
        if (!freestyleResultHasAudibleVoice)
            return SettingsText(
                "你写了词，但没有完成 One Take。没有声音，就没有 Flow 和演绎可以讨论。",
                "YOU WROTE LINES, BUT YOU DIDN'T PERFORM THE ONE TAKE. NO VOICE MEANS NO FLOW OR DELIVERY TO REVIEW.");
        if (promptHitCount == 0)
            return SettingsText(
                "声音是录了，四个指定词也确实一个没来。你对题目的闪避比对 Beat 的追赶更准。",
                "YOU RECORDED A VOICE AND MISSED EVERY PROMPT. YOUR DODGING WAS TIGHTER THAN YOUR POCKET.");
        if (freestyleFinalScore >= 82)
            return SettingsText("这一 Take 真站住了。词、拍子和演绎都在往同一个方向走。",
                "That take held together. Words, pocket, and delivery all moved as one.");
        if (freestyleFinalScore >= 64)
            return SettingsText("有几句已经像正式 Verse 了。把松掉的拍子收紧，还能再上一级。",
                "A few bars already sound release-ready. Tighten the loose pockets and it climbs.");
        if (freestyleFinalScore >= 48)
            return SettingsText("能听出你想往哪走，但用词和节奏还没完全接上。",
                "I hear the direction, but the words and rhythm have not fully connected yet.");
        return SettingsText("这次先算试麦。别只追指定词，先让每一句真的落在 Beat 上。",
            "Call this a mic check. Stop chasing prompts and make every bar land on the beat.");
    }

    private void DrawFreestyleThreadCommentRows()
    {
        var visible = Mathf.Min(freestyleVisibleCommentCount,
            freestyleComments.Count);
        var commentPanel = ReleasePlateRect(548f, 399f, 865f, 350f);
        if (commentPanel.Contains(Event.current.mousePosition) &&
            Event.current.type == EventType.ScrollWheel &&
            visible > FreestyleCommentViewportRows)
        {
            freestyleCommentFirstVisible = Mathf.Clamp(
                freestyleCommentFirstVisible +
                (Event.current.delta.y > 0f ? 1 : -1),
                0, Mathf.Max(0, visible - FreestyleCommentViewportRows));
            Event.current.Use();
        }

        var firstComment = Mathf.Clamp(freestyleCommentFirstVisible,
            0, Mathf.Max(0, visible - FreestyleCommentViewportRows));
        DrawFreestyleCommentScrollControls(visible, firstComment);
        for (var rowIndex = 0;
             rowIndex < FreestyleCommentViewportRows; rowIndex++)
        {
            var commentIndex = firstComment + rowIndex;
            if (commentIndex >= visible) continue;
            var sourceY = 399f + rowIndex * 90f;
            var row = ReleasePlateRect(548f, sourceY, 842f, 78f);
            var persona = commentIndex < freestyleCommentPersonas.Count
                ? freestyleCommentPersonas[commentIndex] : CommentPersona.Casual;
            var author = commentIndex < freestyleCommentAuthors.Count
                ? freestyleCommentAuthors[commentIndex] : "@listener";
            var accent = CommentPersonaAccent(persona);
            GUI.color = new Color(.025f, .045f, .06f, .95f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = new Color(accent.r, accent.g, accent.b, .86f);
            GUI.DrawTexture(new Rect(row.x, row.y, 2f, row.height), whiteTexture);
            DrawReleaseCommentAvatar(ReleasePlateRect(552f,
                sourceY + 5f, 54f, 54f), author, accent);

            var authorStyle = new GUIStyle(releaseSmallStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            GUI.color = accent;
            GUI.Label(ReleasePlateRect(625f, sourceY - 2f,
                230f, 28f),
                ReleaseCommentAuthorDisplayName(author, UsesEnglishContent()),
                authorStyle);
            GUI.color = new Color(.52f, .50f, .60f);
            GUI.Label(ReleasePlateRect(800f, sourceY - 2f,
                    170f, 28f),
                SettingsText($"刚刚 · #{commentIndex + 1:00}",
                    $"NOW · #{commentIndex + 1:00}"), releaseSmallStyle);

            var commentStyle = new GUIStyle(releaseCommentStyle)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                clipping = TextClipping.Clip
            };
            GUI.color = Color.white;
            GUI.Label(ReleasePlateRect(625f, sourceY + 23f,
                    760f, 57f),
                freestyleComments[commentIndex], commentStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawFreestyleCommentScrollControls(int visible,
        int firstComment)
    {
        if (visible <= FreestyleCommentViewportRows) return;
        var maximumFirst = visible - FreestyleCommentViewportRows;
        var up = ReleasePlateRect(1391f, 390f, 22f, 25f);
        var down = ReleasePlateRect(1391f, 724f, 22f, 25f);
        if (UiButton(up, GUIContent.none, GUIStyle.none))
            freestyleCommentFirstVisible = Mathf.Max(0, firstComment - 1);
        if (UiButton(down, GUIContent.none, GUIStyle.none))
            freestyleCommentFirstVisible = Mathf.Min(maximumFirst,
                firstComment + 1);
        if (up.Contains(Event.current.mousePosition)) UseHandCursor(up);
        if (down.Contains(Event.current.mousePosition)) UseHandCursor(down);

        var rail = ReleasePlateRect(1397f, 418f, 8f, 301f);
        var thumbHeight = Mathf.Max(42f,
            rail.height * FreestyleCommentViewportRows / visible);
        var thumbY = rail.y + (rail.height - thumbHeight) *
            (firstComment / (float)Mathf.Max(1, maximumFirst));
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .88f);
        GUI.DrawTexture(new Rect(rail.x, thumbY, rail.width, thumbHeight),
            whiteTexture);
        GUI.color = Color.white;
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
        if (reaction == FreestyleHostReaction.MissedWord)
            DrawFreestyleMissedWordMonitor(contentRect, sampledX, sampledTop,
                sampledWidth, sampledHeight, frame);
        GUI.color = new Color(0f, 0f, 0f, .12f);
        for (var y = rect.y + 4f; y < rect.yMax - 4f; y += 5f)
            GUI.DrawTexture(new Rect(rect.x + 4f, y,
                rect.width - 8f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFreestyleMissedWordMonitor(Rect contentRect,
        float sampledX, float sampledTop, float sampledWidth,
        float sampledHeight, int frame)
    {
        // The authored reaction sheet contains "MICROWAVE" as placeholder
        // art. Cover only the monitor glass and redraw it from the actual word
        // for this round so every missed-word frame stays truthful.
        const float sourceX = 184f;
        const float framePitch = 500f;
        const float rowPitch = 188f;
        // The monitor moves left in authored frames 2 and 3. A single X
        // coordinate only covered the right edge, leaving the baked-in
        // MICROWAVE prompt visible behind the live prompt.
        var sourceScreen = FreestyleMissedWordMonitorLocalRect(frame);
        sourceScreen.x += sourceX + frame * framePitch;
        sourceScreen.y +=
            (int)FreestyleHostReaction.MissedWord * rowPitch + 6f;
        var clippedXMin = Mathf.Max(sourceScreen.xMin, sampledX);
        var clippedXMax = Mathf.Min(sourceScreen.xMax,
            sampledX + sampledWidth);
        var clippedYMin = Mathf.Max(sourceScreen.yMin, sampledTop);
        var clippedYMax = Mathf.Min(sourceScreen.yMax,
            sampledTop + sampledHeight);
        if (clippedXMax <= clippedXMin || clippedYMax <= clippedYMin) return;

        var monitor = Rect.MinMaxRect(
            contentRect.x + (clippedXMin - sampledX) / sampledWidth *
            contentRect.width,
            contentRect.y + (clippedYMin - sampledTop) / sampledHeight *
            contentRect.height,
            contentRect.x + (clippedXMax - sampledX) / sampledWidth *
            contentRect.width,
            contentRect.y + (clippedYMax - sampledTop) / sampledHeight *
            contentRect.height);
        GUI.color = new Color(.006f, .018f, .025f, .98f);
        GUI.DrawTexture(monitor, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .70f);
        DrawOutline(monitor, Mathf.Max(1f, monitor.height / 80f));

        var word = "—";
        var multiplier = 1f;
        if (freestyleWords != null && freestyleWords.Count > 0)
        {
            var index = Mathf.Clamp(freestyleRound, 0,
                freestyleWords.Count - 1);
            var prompt = freestyleWords[index];
            if (prompt != null)
            {
                word = prompt.DisplayText(UsesEnglishContent());
                multiplier = prompt.scoreMultiplier;
            }
        }

        var titleStyle = new GUIStyle(freestyleActionMetaStyle)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(monitor.height * .10f),
                6, 13),
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var wordStyle = new GUIStyle(freestyleWordStyle)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(monitor.height * .21f),
                8, 25),
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var wordContent = new GUIContent(word);
        while (wordStyle.fontSize > 7 &&
               wordStyle.CalcSize(wordContent).x > monitor.width - 10f)
            wordStyle.fontSize--;
        var metaStyle = new GUIStyle(titleStyle)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(monitor.height * .12f),
                7, 15),
            fontStyle = FontStyle.Bold
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(monitor.x + 3f, monitor.y + 4f,
            monitor.width - 6f, monitor.height * .18f),
            Loc("freestyle.ui.random_word"), titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(monitor.x + 5f, monitor.y + monitor.height * .23f,
            monitor.width - 10f, monitor.height * .38f), word, wordStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(monitor.x + 3f, monitor.y + monitor.height * .65f,
            monitor.width - 6f, monitor.height * .23f),
            $"MISS  ×{multiplier:0.0}", metaStyle);
        GUI.color = Color.white;
    }

    private static Rect FreestyleMissedWordMonitorLocalRect(int frame)
    {
        frame = Mathf.Clamp(frame, 0, 2);
        return frame == 0
            ? new Rect(291f, 18f, 136f, 136f)
            : new Rect(256f, 18f, 110f, 136f);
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
        return UiButton(rect, GUIContent.none, GUIStyle.none);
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
