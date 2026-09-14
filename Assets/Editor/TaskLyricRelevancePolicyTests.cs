using NUnit.Framework;

public sealed class TaskLyricRelevancePolicyTests
{
    [Test]
    public void CompletelyUnrelatedLyricsCannotReachB()
    {
        const string unrelated = "今天吃面然后坐地铁 天气不错准备回家";
        var relevance = TaskLyricRelevancePolicy.Score(0, unrelated);

        Assert.That(relevance, Is.LessThan(16));
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(100, relevance),
            Is.LessThan(35));
    }

    [Test]
    public void RelevanceOnlyExistsAfterACompleteLyricDraft()
    {
        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            0, "还活着"), Is.EqualTo(-1));
        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            0, "还活着\n地下室\n名字\n声音"), Is.GreaterThan(0));
    }

    [Test]
    public void NumericPlayerFillsCannotBorrowAHighScoreFromGeneratedContext()
    {
        const string generatedContext =
            "地下室的灯还亮着，我们还活着\n" +
            "我们继续创作123\n" +
            "他们说厂牌已经消失456\n" +
            "789";

        var rawThemeScore = TaskLyricRelevancePolicy.Score(
            0, generatedContext);
        var completedScore = TaskLyricRelevancePolicy.ScoreCompletedDraft(
            0, generatedContext, new[] { "123", "456", "789" });

        Assert.That(rawThemeScore, Is.GreaterThanOrEqualTo(60));
        Assert.That(completedScore, Is.LessThan(16));
    }

    [Test]
    public void LegacyDraftWithRepeatedNumericEndingsAlsoLosesRelevance()
    {
        const string generatedContext =
            "地下室的灯还亮着，我们还活着\n" +
            "我们继续创作123\n" +
            "他们说厂牌已经消失456\n" +
            "最后声音传到街上789";

        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            0, generatedContext), Is.LessThan(16));
    }

    [Test]
    public void MeaningfulLyricsMayStillContainNumbers()
    {
        const string lyrics =
            "地下室的灯还亮着，我们还活着\n" +
            "凌晨2点我们继续创作\n" +
            "他们说厂牌已经消失\n" +
            "到2026年也要让所有人听见声音";

        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            0, lyrics, new[] { "凌晨2点", "继续创作", "他们说完了", "到2026年也要被听见" }),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void HeartbreakUsesTheSameReadableFillRuleAsEarlierTasks()
    {
        const string generatedContext =
            "钥匙还躺在门边，像你随时会回来\n" +
            "我好几次想把它收起来，可今天吃面\n" +
            "你留下的东西越来越少，我准备坐地铁\n" +
            "天气不错所以早点回家睡觉";

        var completedDraftScore = TaskLyricRelevancePolicy.Score(
            3, generatedContext);
        Assert.That(completedDraftScore, Is.GreaterThanOrEqualTo(60));
        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            3, generatedContext,
            new[] { "今天吃面", "准备坐地铁", "天气不错所以早点回家睡觉" }),
            Is.EqualTo(completedDraftScore));
    }

    [Test]
    public void HeartbreakKeepsHighRelevanceWhenPlayerFillsDevelopTheBrief()
    {
        const string completedLyrics =
            "钥匙还躺在门边，像你随时会回来\n" +
            "我好几次想把它收起来，可还是想念\n" +
            "你留下的东西越来越少，照片却在倒带\n" +
            "我终于决定放开，不再等你回来";

        Assert.That(TaskLyricRelevancePolicy.ScoreCompletedDraft(
            3, completedLyrics,
            new[] { "还是想念", "照片却在倒带", "我终于决定放开，不再等你回来" }),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void HeartbreakScoresTheCompletedDraftWithoutPerBlankKeywords()
    {
        const string completedLyrics =
            "Your key by the door still waits every night\n" +
            "I TRIED TO PUT IT AWAY SO MANY TIMES, BUT I still leave it there like you're coming back\n" +
            "IF I REALLY RUN INTO YOU SOMEDAY, then watched your name fade into black.\n" +
            "I still leave it there like you're coming back";
        var playerInputs = new[]
        {
            "I still leave it there like you're coming back",
            "then watched your name fade into black.",
            "I still leave it there like you're coming back"
        };

        var freshScore = TaskLyricRelevancePolicy.ScoreCompletedDraft(
            3, completedLyrics, playerInputs);
        Assert.That(freshScore, Is.GreaterThanOrEqualTo(82));
        Assert.That(TaskLyricRelevancePolicy.ReconcileSavedCompletedDraftScore(
            3, completedLyrics, 39, 1), Is.EqualTo(freshScore));
    }

    [Test]
    public void APassingAudioScoreStillFallsToDWhenTheSongIsOffBrief()
    {
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(72, 0),
            Is.EqualTo(34));
    }

    [TestCase(0, "灯还亮着 证明我们还活着 名字和声音从地下室继续传播")]
    [TestCase(1, "那年地下室的灯光和旧墙 记得街区过去的故事")]
    [TestCase(2, "现在两手空空 以后我要站上舞台 亲手证明我的梦想")]
    [TestCase(3, "钥匙和外套留在房间 照片提醒我那段回忆还没放下")]
    [TestCase(5, "别担心妈妈 我很好 欠下的房租和坏消息等成功以后再说")]
    [TestCase(6, "不要香菜 外卖员别拉黑我 这单迟到我还在门口等你回来")]
    [TestCase(7, "便利店凌晨停电 最后一根烤肠还在发光 这是史诗般的告别")]
    [TestCase(8, "再睡五分钟 闹钟和早晨都是敌人 今天迟到不是我的错")]
    [TestCase(9, "现金还是扫码 二十元预算也要让Logo和品牌听起来很贵")]
    public void OnBriefChineseLyricsClearThePassingRelevanceBand(
        int taskIndex, string lyrics)
    {
        Assert.That(TaskLyricRelevancePolicy.Score(taskIndex, lyrics),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void EnglishLyricsAreScoredAgainstTheSameTaskMeaning()
    {
        var relevance = TaskLyricRelevancePolicy.Score(0,
            "The basement lights are on, the label is still alive, " +
            "and our sound will survive.");

        Assert.That(relevance, Is.GreaterThanOrEqualTo(75));
    }

    [Test]
    public void RewrittenStillAliveStudioDraftDoesNotNeedTheLegacyPassword()
    {
        const string lyrics =
            "This basement is still standing\n" +
            "THE PAINT PEELS OFF THE WALL, but we don't fall\n" +
            "IT DOES NOT MATTER IF THE SUN RISES TOMORROW, we'll give it our all\n" +
            "They'll know we were here.";

        Assert.That(TaskLyricRelevancePolicy.Score(0, lyrics),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void RewrittenStreetStoryStudioDraftDoesNotNeedTheLegacyPassword()
    {
        const string lyrics =
            "那年地下室 灯光彻夜不灭\n" +
            "那时候一到半夜，我们就开始写\n" +
            "有些东西拆掉以后，这里的一切\n" +
            "可我们从来没变";

        Assert.That(TaskLyricRelevancePolicy.Score(1, lyrics),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void LegacyTextSelectionStillPrefersRecognizedLyrics()
    {
        const string transcript = "The basement is still standing";
        const string draft = "The label is still alive";

        Assert.That(TaskLyricRelevancePolicy.ScoringText(
            transcript, draft, true), Is.EqualTo(transcript));
        Assert.That(TaskLyricRelevancePolicy.ScoringText(
            transcript, draft, false), Is.EqualTo(transcript));
    }

    [Test]
    public void MerelyRepeatingTheCoreIdeaDoesNotEarnB()
    {
        var relevance = TaskLyricRelevancePolicy.Score(0,
            "还活着 还活着 还活着");

        Assert.That(relevance, Is.EqualTo(22));
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(100, relevance),
            Is.EqualTo(49));
    }

    [Test]
    public void HighRelevanceDoesNotArtificiallyCapAStrongSong()
    {
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(92, 100),
            Is.GreaterThanOrEqualTo(88));
    }

    [Test]
    public void DreamLyricsRecognizeConcreteAmbitionLanguage()
    {
        const string lyrics = "我从来没想过过普通日子 他们问我以后要去哪，我说要活出个样子 " +
                              "在那之前，谁也别叫我毛头小子 我一定会实现梦想";

        Assert.That(TaskLyricRelevancePolicy.Score(2, lyrics),
            Is.GreaterThanOrEqualTo(75));
    }

    [Test]
    public void ProducerFeedbackQuotesThePerformedDreamLyric()
    {
        const string lyrics = "我从来没想过过普通日子 他们问我以后要去哪，我说要活出个样子 " +
                              "在那之前，谁也别叫我毛头小子 我一定会实现梦想";

        var feedback = TaskLyricRelevancePolicy.BuildProducerFeedback(
            2, lyrics, false);

        StringAssert.Contains("我一定会实现梦想", feedback);
        StringAssert.Contains("普通日子", feedback);
        StringAssert.DoesNotContain("没有围绕任务", feedback);
        Assert.That(ReleaseAudienceCommentPolicy.ContainsSystemLanguage(feedback),
            Is.False);
    }

    [Test]
    public void OffBriefFeedbackNamesWhatWasActuallyHeard()
    {
        const string lyrics = "今天吃面然后坐地铁";

        var feedback = TaskLyricRelevancePolicy.BuildProducerFeedback(
            2, lyrics, false);

        StringAssert.Contains("今天吃面然后坐地铁", feedback);
        StringAssert.Contains("明确中心", feedback);
        Assert.That(ReleaseAudienceCommentPolicy.ContainsSystemLanguage(feedback),
            Is.False);
    }

    [Test]
    public void AudienceFeedbackUsesRecordedLyricEvidence()
    {
        const string lyrics = "我一定会实现梦想 以后我要活出个样子 不过普通日子";

        var feedback = TaskLyricRelevancePolicy.BuildAudienceFeedback(
            2, lyrics, false);

        StringAssert.Contains("我一定会实现梦想", feedback);
        StringAssert.Contains("以后", feedback);
        Assert.That(ReleaseAudienceCommentPolicy.ContainsSystemLanguage(feedback),
            Is.False);
    }

    [Test]
    public void BestEvidenceUsesConcreteDetailWhenRequiredPhraseIsAbsent()
    {
        const string lyrics =
            "Your key by the door still waits every night. " +
            "I tried to put it away so many times.";

        var excerpt = TaskLyricRelevancePolicy.BestEvidenceExcerpt(
            3, lyrics, true);

        StringAssert.Contains("key by the door", excerpt);
        StringAssert.DoesNotContain("traces left behind", excerpt);
    }

    [Test]
    public void SavedGuidedTakeScoresTheRecognizedPerformanceInsteadOfNotebookText()
    {
        const string badTranscript = "要去把 doors 丢。";
        const string savedDraft =
            "Your key by the door still waits every night\n" +
            "I TRIED TO PUT IT AWAY SO MANY TIMES, BUT said goodbye.\n" +
            "IF I REALLY RUN INTO YOU SOMEDAY, it never feels right.\n" +
            "said goodbye.";

        var scoringText = TaskLyricRelevancePolicy.ScoringText(
            badTranscript, savedDraft, true);

        Assert.AreEqual(badTranscript, scoringText);
        Assert.That(TaskLyricRelevancePolicy.Score(3, scoringText),
            Is.LessThan(40));
    }

    [Test]
    public void StillAliveGuidedChoicesAreJudgedAsACompleteOnBriefVerse()
    {
        const string recognizedLyrics =
            "这个地下室还没有倒下\n" +
            "我们继续创作\n" +
            "他们说我们完了\n" +
            "我们还在";

        Assert.That(TaskLyricRelevancePolicy.Score(0, recognizedLyrics),
            Is.GreaterThanOrEqualTo(75));
    }

    [Test]
    public void OneGenericGoodbyeDoesNotPassTheHeartbreakBrief()
    {
        Assert.That(TaskLyricRelevancePolicy.Score(3,
            "I said goodbye and went to buy noodles"), Is.LessThan(40));
    }
}
