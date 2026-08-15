using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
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
    private GUIStyle freestyleHeaderStyle;
    private GUIStyle freestyleWordStyle;
    private GUIStyle freestylePanelTitleStyle;
    private GUIStyle freestyleBodyStyle;
    private GUIStyle freestyleButtonStyle;
    private GUIStyle freestyleInputStyle;

    private void StartFreestyleInvite()
    {
        CancelRecordingForNavigation();
        careerEventPending = false;
        careerEventResolved = false;
        phoneOpen = false;
        selectedPublisher = -1;
        stage = Stage.Freestyle;
        freestylePhase = FreestylePhase.Intro;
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
        status = SettingsText(
            "FREESTYLE INVITE // 4 WORDS · 4 BARS · ONE TAKE",
            "FREESTYLE INVITE // 4 WORDS · 4 BARS · ONE TAKE");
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
        status = SettingsText(
            $"WORD {freestyleRound + 1} / {freestyleScoreConfig.barsPerSession} · 8 秒写一句",
            $"WORD {freestyleRound + 1} / {freestyleScoreConfig.barsPerSession} · WRITE ONE BAR IN 8 SECONDS");
    }

    private void UpdateFreestyle()
    {
        if (stage != Stage.Freestyle) return;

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
            var rhyme = AnalyzeRecordedRhymes(
                freestyleBars[freestyleRound - 1] + "\n" + line);
            analysis.rhymeBonus = Mathf.Clamp(rhyme.bonus * 3f, 0f,
                freestyleScoreConfig.maximumRhymeBonus);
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
            freestyleFeedbackHeadline = SettingsText("TIME UP // EMPTY BAR",
                "TIME UP // EMPTY BAR");
            freestyleFeedbackDetail = SettingsText(
                "时间到了，这一轮没有形成 Bar。", "TIME RAN OUT BEFORE A BAR WAS FORMED.");
            return;
        }

        if (!analysis.wordPresent)
        {
            freestyleHostReaction = FreestyleHostReaction.MissedWord;
            freestyleFeedbackHeadline = SettingsText("WORD MISSED",
                "WORD MISSED");
            freestyleFeedbackDetail = SettingsText(
                "句子成立，但没有接住屏幕上的随机词。",
                "THE LINE DID NOT USE THE RANDOM WORD.");
            return;
        }

        if (!analysis.meaningfulUse)
        {
            freestyleHostReaction = FreestyleHostReaction.MissedWord;
            freestyleFeedbackHeadline = SettingsText("WORD USED // NO BAR",
                "WORD USED // NO BAR");
            freestyleFeedbackDetail = analysis.repetitiveSpam
                ? SettingsText("你只是把那个词念了几遍。",
                    "YOU JUST SAID THE WORD A FEW TIMES.")
                : SettingsText("这个词出现了，但还没有形成可理解的表达。",
                    "THE WORD APPEARS, BUT IT DOES NOT FORM A COHERENT BAR.");
            return;
        }

        if (analysis.creativeUse)
        {
            freestyleHostReaction = FreestyleHostReaction.FireBar;
            freestyleFeedbackHeadline = SettingsText(
                $"FIRE BAR // WORDPLAY +{Mathf.RoundToInt(analysis.wordplayScore)}",
                $"FIRE BAR // WORDPLAY +{Mathf.RoundToInt(analysis.wordplayScore)}");
            freestyleFeedbackDetail = analysis.rhymeBonus > 0f
                ? $"WORD HIT +10   RHYME +{Mathf.RoundToInt(analysis.rhymeBonus)}   COMBO ×{freestyleCombo}"
                : $"WORD HIT +10   COMBO ×{freestyleCombo}";
            return;
        }

        freestyleHostReaction = analysis.barQualityScore >= 11f
            ? FreestyleHostReaction.GoodHit
            : FreestyleHostReaction.WeakBar;
        freestyleFeedbackHeadline = SettingsText("WORD HIT +10",
            "WORD HIT +10");
        freestyleFeedbackDetail = analysis.rhymeBonus > 0f
            ? $"RHYME +{Mathf.RoundToInt(analysis.rhymeBonus)}   COMBO ×{freestyleCombo}"
            : SettingsText($"表达成立   COMBO ×{freestyleCombo}",
                $"COHERENT BAR   COMBO ×{freestyleCombo}");
    }

    private void AdvanceFreestyleAfterFeedback()
    {
        if (freestyleRound + 1 >= freestyleScoreConfig.barsPerSession)
        {
            freestylePhase = FreestylePhase.BarsLocked;
            lyrics = string.Join("\n", freestyleBars);
            status = SettingsText("BARS LOCKED // 四句不能再修改",
                "BARS LOCKED // THE FOUR BARS CANNOT BE EDITED");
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
        status = SettingsText(
            $"SKIP USED // 新词：{replacement.wordCN}",
            $"SKIP USED // NEW WORD: {replacement.wordEN}");
    }

    private void PrepareFreestyleOneTake()
    {
        if (freestylePhase != FreestylePhase.BarsLocked) return;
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
        status = SettingsText("ONE TAKE // 固定 Beat · 四句一次录完",
            "ONE TAKE // FIXED BEAT · RECORD ALL FOUR BARS ONCE");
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
        freestyleFlowResult = Mathf.Clamp(Mathf.RoundToInt(
            (recordingFlowScore + recordingTimingScore) * .5f), 0, 100);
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
        beatSource.Stop();
        status = $"FREESTYLE SCORE {freestyleFinalScore:00} // {freestyleGrade}";
        Debug.Log($"[FREESTYLE RESULT] Score={freestyleFinalScore} Grade={freestyleGrade} " +
                  $"WordCraft={freestyleWordCraftScore} Rhyme={freestyleRhymeScore} " +
                  $"Flow={freestyleFlowResult} Delivery={freestyleDeliveryResult} " +
                  $"Recovery={freestyleTakeRecovered}");
    }

    private void BuildFreestyleCrowdReactions()
    {
        freestyleCrowdReactions.Clear();
        var english = UsesEnglishContent();
        if (freestyleFinalScore >= 78)
        {
            freestyleCrowdReactions.Add(english ? "OOOOHHHHHH" : "OOOOHHHHHH");
            freestyleCrowdReactions.Add(english ? "Run another round!" : "再来一轮！");
            freestyleCrowdReactions.Add(english
                ? "No way that was off the top."
                : "这真没写稿？");
        }
        else if (freestyleFinalScore >= 55)
        {
            freestyleCrowdReactions.Add(english
                ? "Couple of those bars were actually nice."
                : "有几句真可以。");
            freestyleCrowdReactions.Add(english
                ? "Word three had you panicking."
                : "第三个词开始慌了哈哈。");
            freestyleCrowdReactions.Add(english
                ? "Not bad. Run it again sometime."
                : "还行，再来一轮应该更好。");
        }
        else
        {
            freestyleCrowdReactions.Add(english
                ? "The beat did everything it could."
                : "Beat 已经尽力了。");
            freestyleCrowdReactions.Add(english
                ? "What happened after word two?"
                : "第二个词以后发生了什么？");
            freestyleCrowdReactions.Add(english
                ? "Maybe bring notes next time."
                : "建议下次 Freestyle 带稿。");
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
            freestyleCrowdReactions.Add(english
                ? "Wait, they actually made the weird word work?"
                : "等等，那个怪词真让他圆回来了？");
        if (spam)
            freestyleCrowdReactions.Add(english
                ? "They really just said the word three times."
                : "他真的把那个词念了三遍。");
        if (freestyleTakeRecovered)
            freestyleCrowdReactions.Add(english
                ? "Thought they lost it, then caught the beat again."
                : "我以为他卡死了，居然接回来了。");
        if (!freestyleSkipUsed && freestyleAnalyses.Count == 4 &&
            freestyleAnalyses.TrueForAll(value => value.meaningfulUse))
            freestyleCrowdReactions.Add(english
                ? "They caught all four."
                : "四个词全接住了。");
        while (freestyleCrowdReactions.Count > 6)
            freestyleCrowdReactions.RemoveAt(
                freestyleCrowdReactions.Count - 1);
    }

    private void FinishFreestyleChallenge()
    {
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
        status = SettingsText(
            $"FREESTYLE 完成 · ¥80 · 粉丝 +{fanReward}",
            $"FREESTYLE COMPLETE · ¥80 · FANS +{fanReward}");
    }

    private void ExitFreestyleToStudio()
    {
        if (freestylePhase != FreestylePhase.Intro &&
            freestylePhase != FreestylePhase.Result)
        {
            status = SettingsText(
                "FREESTYLE 进行中 · 完成当前挑战后才能离开",
                "FREESTYLE IN PROGRESS · FINISH THE CHALLENGE BEFORE LEAVING");
            return;
        }
        CancelRecordingForNavigation();
        stage = Stage.Brief;
        phoneOpen = false;
        status = SettingsText("已返回录音室", "BACK IN THE STUDIO");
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
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(18, 18, 10, 10),
            normal = { textColor = new Color(.88f, .94f, .94f) },
            focused = { textColor = Color.white }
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
        GUI.Label(new Rect(28f, 15f, 300f, 36f), "ON AIR 98.7",
            freestyleHeaderStyle);
        GUI.color = beatIce;
        GUI.Label(new Rect(660f, 15f, 480f, 36f),
            SettingsText("FREESTYLE // 即兴挑战",
                "FREESTYLE // RADIO CHALLENGE"), freestyleHeaderStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleIntro()
    {
        var host = new Rect(18f, 72f, 720f, 446f);
        DrawFreestyleMetalPanel(host, beatRose, true);
        DrawFreestyleHostFrame(new Rect(host.x + 8f, host.y + 8f,
            host.width - 16f, host.height - 16f),
            FreestyleHostReaction.GoodHit, 0);

        var rules = new Rect(750f, 72f, 412f, 446f);
        DrawFreestyleMetalPanel(rules, beatIce, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(rules.x + 24f, rules.y + 24f,
            rules.width - 48f, 28f), "FREESTYLE INVITE",
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rules.x + 24f, rules.y + 74f,
                rules.width - 48f, 190f),
            SettingsText(
                "4 WORDS\n4 BARS\nONE TAKE\n\n每个随机词有 8 秒。\n锁定后不能修改。\n四句完成后一次录完。",
                "4 WORDS\n4 BARS\nONE TAKE\n\n8 SECONDS FOR EACH WORD.\nLOCKED BARS CANNOT BE EDITED.\nRECORD ALL FOUR IN ONE TAKE."),
            freestyleWordStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(rules.x + 24f, rules.y + 302f,
                rules.width - 48f, 80f),
            SettingsText("重点不是把词塞进去。\n要让它成为一句成立的 Bar。",
                "DO NOT JUST INSERT THE WORD.\nTURN IT INTO A BAR THAT WORKS."),
            freestyleBodyStyle);
        GUI.color = Color.white;

        var back = new Rect(18f, 540f, 190f, 148f);
        if (DrawFreestyleButton(back, SettingsText("◀ 返回", "◀ BACK"),
                beatLavender, false))
            ExitFreestyleToStudio();
        var accept = new Rect(760f, 540f, 402f, 148f);
        if (DrawFreestyleButton(accept,
                SettingsText("接受挑战 ▶\n4 WORDS · 4 BARS",
                    "ACCEPT CHALLENGE ▶\n4 WORDS · 4 BARS"), beatIce, true))
            StartFreestyleWriting();
    }

    private void DrawFreestyleWriting()
    {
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
            220f, 24f), "RANDOM WORD", freestylePanelTitleStyle);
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
            $"{word.difficulty.ToString().ToUpperInvariant()}  ×{word.scoreMultiplier:0.0}\n" +
            SettingsText("把这个词变成一句能成立的 Bar。",
                "TURN THIS WORD INTO A BAR THAT WORKS."),
            freestyleBodyStyle);
        GUI.color = Color.white;

        DrawFreestyleCueSlots(new Rect(18f, 410f, 1144f, 78f));
        DrawFreestyleMetalPanel(new Rect(18f, 500f, 1144f, 188f),
            beatLavender, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(40f, 512f, 360f, 24f),
            SettingsText($"你的即兴 // BAR {freestyleRound + 1}",
                $"YOUR FREESTYLE // BAR {freestyleRound + 1}"),
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        var inputRect = new Rect(40f, 544f, 770f, 116f);
        DrawFreestyleInset(inputRect, beatIce);
        if (freestylePhase == FreestylePhase.Writing)
        {
            GUI.SetNextControlName("FreestyleBarInput");
            freestyleInput = GUI.TextArea(new Rect(inputRect.x + 6f,
                inputRect.y + 6f, inputRect.width - 12f,
                inputRect.height - 12f), freestyleInput, 120,
                freestyleInputStyle);
            if (freestyleInputFocusPending && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("FreestyleBarInput");
                freestyleInputFocusPending = false;
            }
        }
        else
        {
            GUI.Label(new Rect(inputRect.x + 18f, inputRect.y + 10f,
                inputRect.width - 36f, inputRect.height - 20f),
                freestyleBars[freestyleRound], freestyleInputStyle);
        }

        GUI.enabled = freestylePhase == FreestylePhase.Writing &&
                      freestyleSkipAvailable;
        if (DrawFreestyleButton(new Rect(826f, 544f, 138f, 116f),
                freestyleSkipAvailable
                    ? SettingsText("换词 ×1", "SKIP ×1")
                    : SettingsText("已使用", "USED"), beatRose, false))
            SkipFreestyleWord();
        GUI.enabled = freestylePhase == FreestylePhase.Writing;
        if (DrawFreestyleButton(new Rect(978f, 544f, 162f, 116f),
                SettingsText("提交这一句 ▶", "LOCK BAR ▶"), beatIce, true))
            LockFreestyleBar(false);
        GUI.enabled = true;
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

    private void DrawFreestyleBarsLocked()
    {
        var panel = new Rect(18f, 76f, 1144f, 464f);
        DrawFreestyleMetalPanel(panel, beatRose, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(44f, 94f, 420f, 36f), "BARS LOCKED // 4 / 4",
            freestyleHeaderStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(44f, 132f, 620f, 24f),
            SettingsText("四句已经锁定，不能修改。",
                "THE FOUR BARS ARE LOCKED AND CANNOT BE EDITED."),
            freestyleBodyStyle);
        GUI.color = Color.white;
        for (var index = 0; index < 4; index++)
        {
            var row = new Rect(44f, 178f + index * 78f, 1092f, 64f);
            DrawFreestyleInset(row, index == 3 ? beatRose : beatIce);
            GUI.color = index == 3 ? beatRose : beatIce;
            GUI.Label(new Rect(row.x + 14f, row.y + 12f, 44f, 38f),
                (index + 1).ToString("00"), freestylePanelTitleStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 68f, row.y + 10f,
                row.width - 84f, 42f),
                string.IsNullOrWhiteSpace(freestyleBars[index])
                    ? SettingsText("— EMPTY BAR —", "— EMPTY BAR —")
                    : freestyleBars[index], freestyleBodyStyle);
        }

        if (DrawFreestyleButton(new Rect(730f, 558f, 432f, 130f),
                SettingsText("进入 ONE TAKE ▶\n固定 Beat · 一次录完",
                    "ENTER ONE TAKE ▶\nFIXED BEAT · ONE RECORDING"),
                beatIce, true))
            PrepareFreestyleOneTake();
        DrawFreestyleMetalPanel(new Rect(18f, 558f, 690f, 130f),
            beatLavender, true);
        GUI.color = beatLavender;
        GUI.Label(new Rect(42f, 574f, 640f, 88f),
            SettingsText(
                $"最高 COMBO ×{freestyleBestCombo}\nSKIP {(freestyleSkipUsed ? "USED" : "SAVED")}\n录音允许失败后重试一次",
                $"BEST COMBO ×{freestyleBestCombo}\nSKIP {(freestyleSkipUsed ? "USED" : "SAVED")}\nONE RETRY IS AVAILABLE AFTER THE TAKE"),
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
            "ONE TAKE // 4 BARS", freestylePanelTitleStyle);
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
            isArmingRecording ? $"COUNT IN // {Mathf.Max(1, countInBeat)}" :
            isRecording ? $"● REC  {elapsed:00.0}s / 32.0s" :
            isTranscribing ? "LOCAL ASR // ANALYZING" :
            vocalClip != null ? "TAKE SAVED // READY" : "MIC READY // TAKE 1",
            freestyleHeaderStyle);
        GUI.color = Color.white;
        DrawFreestyleLevelMeter(new Rect(44f, 516f, 620f, 28f),
            isRecording ? liveInputLevel : 0f);
        GUI.color = beatLavender;
        GUI.Label(new Rect(44f, 558f, 620f, 76f),
            freestyleTakeRecovered
                ? SettingsText("RECOVERY DETECTED // 卡顿后重新接回 Beat",
                    "RECOVERY DETECTED // YOU CAUGHT THE BEAT AGAIN")
                : isTranscribing
                    ? SettingsText("正在本地识别唱词并计算 Flow……",
                        "TRANSCRIBING LOCALLY AND CALCULATING FLOW...")
                    : SettingsText("Beat 固定。四句一次完成。",
                        "THE BEAT IS FIXED. COMPLETE ALL FOUR BARS IN ONE TAKE."),
            freestyleBodyStyle);
        GUI.color = Color.white;

        if (!isRecording && !isArmingRecording && vocalClip == null)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    SettingsText("● 开始 ONE TAKE\n倒数 3 秒",
                        "● START ONE TAKE\n3-SECOND COUNT-IN"), beatRose, true))
                StartFreestyleTake(false);
        }
        else if (isRecording)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    SettingsText("■ STOP\n保存当前 TAKE",
                        "■ STOP\nSAVE THIS TAKE"), beatRose, true))
                StopRecording();
        }
        else if (isArmingRecording)
        {
            if (DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                    SettingsText("取消倒数", "CANCEL COUNT-IN"),
                    beatLavender, false))
                CancelRecordingCountIn();
        }
        else if (isTranscribing)
        {
            GUI.enabled = false;
            DrawFreestyleButton(new Rect(712f, 486f, 430f, 154f),
                SettingsText("正在分析……", "ANALYZING..."), beatLavender,
                false);
            GUI.enabled = true;
        }
        else
        {
            GUI.enabled = freestyleRetryRemaining > 0;
            if (DrawFreestyleButton(new Rect(712f, 486f, 174f, 154f),
                    SettingsText($"重试 ×{freestyleRetryRemaining}",
                        $"RETRY ×{freestyleRetryRemaining}"), beatRose, false))
                StartFreestyleTake(true);
            GUI.enabled = true;
            if (DrawFreestyleButton(new Rect(900f, 486f, 242f, 154f),
                    SettingsText("查看评分 ▶", "VIEW SCORE ▶"),
                    beatIce, true))
                FinalizeFreestyleResult();
        }
    }

    private void DrawFreestyleResult()
    {
        var score = new Rect(18f, 76f, 330f, 470f);
        DrawFreestyleMetalPanel(score, beatRose, true);
        GUI.color = beatRose;
        GUI.Label(new Rect(score.x + 24f, score.y + 28f,
            score.width - 48f, 30f), "FREESTYLE SCORE",
            freestylePanelTitleStyle);
        GUI.color = beatIce;
        var scoreStyle = new GUIStyle(freestyleWordStyle)
        {
            fontSize = 78,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(score.x + 20f, score.y + 76f,
            score.width - 40f, 110f), freestyleFinalScore.ToString("00"),
            scoreStyle);
        GUI.color = beatRose;
        var gradeStyle = new GUIStyle(scoreStyle) { fontSize = 66 };
        GUI.Label(new Rect(score.x + 20f, score.y + 188f,
            score.width - 40f, 84f), freestyleGrade, gradeStyle);
        GUI.color = Color.white;
        DrawFreestyleMetric(score, 296f, "WORDPLAY", freestyleWordCraftScore,
            beatRose);
        DrawFreestyleMetric(score, 338f, "RHYME", freestyleRhymeScore, beatIce);
        DrawFreestyleMetric(score, 380f, "FLOW", freestyleFlowResult, beatIce);
        DrawFreestyleMetric(score, 422f, "DELIVERY", freestyleDeliveryResult,
            beatLavender);

        var crowd = new Rect(360f, 76f, 802f, 470f);
        DrawFreestyleMetalPanel(crowd, beatIce, true);
        GUI.color = beatIce;
        GUI.Label(new Rect(crowd.x + 24f, crowd.y + 22f,
            crowd.width - 48f, 30f), "CROWD REACTION",
            freestylePanelTitleStyle);
        GUI.color = Color.white;
        for (var index = 0; index < freestyleCrowdReactions.Count; index++)
        {
            var row = new Rect(crowd.x + 24f, crowd.y + 66f + index * 62f,
                crowd.width - 48f, 50f);
            DrawFreestyleInset(row, index % 2 == 0 ? beatRose : beatIce);
            GUI.Label(new Rect(row.x + 15f, row.y + 7f,
                row.width - 30f, row.height - 14f),
                freestyleCrowdReactions[index], freestyleBodyStyle);
        }

        if (freestyleTakeRecovered)
        {
            GUI.color = new Color(.92f, .84f, .37f);
            GUI.Label(new Rect(40f, 566f, 470f, 28f),
                "+10 RECOVERY BONUS", freestylePanelTitleStyle);
            GUI.color = Color.white;
        }
        GUI.Label(new Rect(40f, 604f, 470f, 50f),
            SettingsText("奖励：¥80 · 粉丝与厂牌声誉根据表现结算",
                "REWARD: ¥80 · FANS AND LABEL HEALTH SCALE WITH PERFORMANCE"),
            freestyleBodyStyle);
        if (DrawFreestyleButton(new Rect(760f, 566f, 402f, 122f),
                SettingsText("领取奖励并返回 ▶", "CLAIM REWARD & RETURN ▶"),
                beatIce, true))
            FinishFreestyleChallenge();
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
