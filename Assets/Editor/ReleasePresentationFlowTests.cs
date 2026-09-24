using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public sealed class ReleasePresentationFlowTests
{
    [TestCase(0, "回复 6/6")]
    [TestCase(0, "REPLIES 6/6")]
    [TestCase(0, "REPLIES 12/12")]
    [TestCase(1, "帖子 #0001")]
    [TestCase(1, "帖子 #9999")]
    [TestCase(1, "THREAD #0001")]
    [TestCase(1, "THREAD #9999")]
    [TestCase(1, "THREAD // ONE TAKE")]
    public void HeaderCountersFitAndCenterWithoutChangingOtherReleaseText(
        int column, string text)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var rect = (Rect)typeof(ShowMeTheRapDemo)
            .GetMethod("ReleaseHeaderCounterRect", flags)
            .Invoke(null, new object[] { column });
        var source = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(6, 2, 0, 0)
        };
        var style = (GUIStyle)typeof(ShowMeTheRapDemo)
            .GetMethod("FitCenteredReleaseHeaderStyle", flags)
            .Invoke(null, new object[] { source, rect, text });

        Assert.AreEqual(TextAnchor.MiddleCenter, style.alignment);
        Assert.AreEqual(style.padding.left, style.padding.right);
        Assert.IsFalse(style.wordWrap);
        var size = style.CalcSize(new GUIContent(text));
        Assert.LessOrEqual(size.x, rect.width, text);
        Assert.LessOrEqual(size.y, rect.height, text);
        Assert.AreEqual(TextAnchor.MiddleLeft, source.alignment);
        Assert.AreEqual(6, source.padding.left,
            "Centering the counters must not move other release labels.");
    }

    [TestCase(GameUiLanguage.Chinese, 1, "帖子 #0001")]
    [TestCase(GameUiLanguage.Chinese, 12, "帖子 #0012")]
    [TestCase(GameUiLanguage.English, 1, "THREAD #0001")]
    [TestCase(GameUiLanguage.English, 12, "THREAD #0012")]
    public void ThreadCaptionLocalizesWithoutChangingPaddedNumber(
        GameUiLanguage language, int number, string expected)
    {
        Assert.AreEqual(expected,
            GameLocalization.Format(language, "release.thread", number));
    }

    [Test]
    public void ScoreScreenHoldsBeforeTheChartReveal()
    {
        const float scoreHold = 5.38f;
        var elapsed = ReleasePresentationPolicy.VisibleElapsed(
            20f, false, false, scoreHold, 6.55f);

        Assert.That(elapsed, Is.EqualTo(scoreHold).Within(.01f));
        Assert.That(elapsed, Is.LessThan(5.42f),
            "The held score frame must remain before the chart overlay starts.");
    }

    [Test]
    public void ScoreAndChartRequireSeparateConfirmations()
    {
        var scoreConfirmation = ReleasePresentationPolicy.AdvanceAction(
            20f, false, false, 5.38f, 6.55f);
        var chartConfirmation = ReleasePresentationPolicy.AdvanceAction(
            20f, true, false, 5.38f, 6.55f);

        Assert.That(scoreConfirmation,
            Is.EqualTo(ReleasePresentationAdvanceAction.OpenChart));
        Assert.That(chartConfirmation,
            Is.EqualTo(ReleasePresentationAdvanceAction.OpenComments));
        Assert.That(scoreConfirmation, Is.Not.EqualTo(chartConfirmation),
            "The score click must not also dismiss the chart result.");
    }
}

public sealed class ProducerFeatReleaseCommentTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("FEAT release comment test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("briefIndex", 1); // Street Story remains selected during FEAT.
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string field, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);
    }

    private string TaskComment(string grade)
    {
        var personaType = typeof(ShowMeTheRapDemo).GetNestedType(
            "CommentPersona", BindingFlags.NonPublic);
        var persona = System.Enum.Parse(personaType, "Casual");
        return (string)typeof(ShowMeTheRapDemo).GetMethod(
                "BuildTaskSpecificIdentityComment", Private)
            .Invoke(demo, new[] { persona, grade });
    }

    private string ProducerComment()
    {
        return (string)typeof(ShowMeTheRapDemo).GetMethod(
                "ProducerFeatReleaseCommentText", Private)
            .Invoke(demo, null);
    }

    [TestCase(0, "B", "Feat")]
    [TestCase(0, "D", "Feat")]
    [TestCase(1, "B", "feature")]
    [TestCase(1, "D", "feature")]
    public void CompletedFeatDoesNotReuseStreetStoryComment(
        int language, string grade, string expectedContext)
    {
        Set("uiLanguageIndex", language);
        Set("gameLanguageIndex", language);
        Set("producerCollabActive", false);
        Set("producerCollabReleased", true);

        var comment = TaskComment(grade);

        StringAssert.Contains(expectedContext, comment);
        StringAssert.DoesNotContain("地下室", comment);
        StringAssert.DoesNotContain("basement", comment.ToLowerInvariant());
        StringAssert.DoesNotContain("Street Story", comment);
    }

    [Test]
    public void OrdinaryStreetStoryKeepsItsOwnComment()
    {
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("producerCollabActive", false);
        Set("producerCollabReleased", false);

        StringAssert.Contains("地下室", TaskComment("B"));
    }

    [Test]
    public void SuccessfulFeatWithSfxUsesTheSamplerResponse()
    {
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("producerCollabSucceeded", true);
        Set("producerCollabUsedSfx", true);

        var comment = ProducerComment();

        StringAssert.Contains("那个声音放得不错", comment);
        StringAssert.Contains("合作费已转", comment);
    }

    [Test]
    public void SuccessfulFeatWithoutSfxKeepsTheFingerprintResponse()
    {
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("producerCollabSucceeded", true);
        Set("producerCollabUsedSfx", false);

        var comment = ProducerComment();

        StringAssert.Contains("留了指纹", comment);
        StringAssert.DoesNotContain("那个声音", comment);
    }
}

public sealed class RecordedLyricReleaseCommentTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private const string DreamTranscript =
        "我从来没想过过普通日子，他们问我以后要去哪，我说要活出个样子，" +
        "在那之前，谁也别叫我毛头小子，我一定会实现梦想";
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("recorded lyric comment test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("briefIndex", 2);
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("transcribedLyrics", DreamTranscript);
        Set("releaseTaskRelevanceScore", 76);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string field, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);
    }

    private string CallString(string method, params object[] arguments)
    {
        return (string)typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, arguments);
    }

    [Test]
    public void TaskAudienceCommentQuotesTheRecordedDreamLine()
    {
        var personaType = typeof(ShowMeTheRapDemo).GetNestedType(
            "CommentPersona", BindingFlags.NonPublic);
        var persona = System.Enum.Parse(personaType, "Casual");

        var comment = CallString("BuildTaskSpecificIdentityComment",
            persona, "B");

        StringAssert.Contains("我一定会实现梦想", comment);
        StringAssert.Contains("普通日子", comment);
    }

    [TestCase(true, "不甘普通")]
    [TestCase(false, "实际动作")]
    public void LyricJudgementUsesTheRecordedLineInsteadOfGenericCopy(
        bool praise, string expectedJudgement)
    {
        var comment = CallString("BuildLyricContentReaction", praise);

        StringAssert.Contains("我一定会实现梦想", comment);
        StringAssert.Contains(expectedJudgement, comment);
        StringAssert.DoesNotContain("地下室", comment);
    }
}

public sealed class AudiencePromptIsolationTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("audience prompt isolation test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("briefIndex", 3);
        Set("uiLanguageIndex", 1);
        Set("gameLanguageIndex", 1);
        Set("releaseTaskRelevanceScore", 62);
        Set("rating", 49);
        Set("recordingPerformanceScore", 53);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string field, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);
    }

    [Test]
    public void ForumPromptReceivesWorldFactsButNotThePrivateEvaluation()
    {
        const string lyrics =
            "Your key by the door still waits every night. " +
            "I tried to put it away so many times.";
        var vocalType = typeof(ShowMeTheRapDemo).GetNestedType(
            "VocalTakeKind", BindingFlags.NonPublic);
        var performed = System.Enum.Parse(vocalType, "Performed");
        var facts = (List<string>)typeof(ShowMeTheRapDemo).GetMethod(
                "BuildAudienceCommentableFacts", Private)
            .Invoke(demo, new[] { performed, true, lyrics, true });
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                english = true,
                emotion = 86,
                story = 82,
                vocalPresence = 75,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "Your key by the door still waits every night",
            facts[0], true);
        var perspectives = DiscussionTopicPolicy.Plan(6, profile, 17);
        var slots = typeof(ShowMeTheRapDemo).GetMethod(
                "BuildPlannedAudienceComments", Private)
            .Invoke(demo, new object[] { perspectives, 0 });
        var prompt = (string)typeof(ShowMeTheRapDemo).GetMethod(
                "BuildAudienceOnlyAiPrompt", Private)
            .Invoke(demo, new[] { slots, (object)true });

        Assert.That(facts.Exists(
            ReleaseAudienceCommentPolicy.ContainsSystemLanguage), Is.False);
        StringAssert.Contains("key by the door", prompt);
        StringAssert.Contains("SELECTED REACTIONS", prompt);
        StringAssert.Contains("TOPIC:", prompt);
        StringAssert.Contains("EVIDENCE:", prompt);
        StringAssert.Contains("OBSERVATION:", prompt);
        StringAssert.Contains("COUNTER OBSERVATION:", prompt);
        StringAssert.Contains("METAPHOR:", prompt);
        StringAssert.Contains("PERSONAL REACTION:", prompt);
        StringAssert.Contains("REACTION:", prompt);
        StringAssert.Contains("PERSPECTIVE:", prompt);
        StringAssert.Contains("Several people may discuss the same topic", prompt);
        StringAssert.Contains("not a critic", prompt);
        StringAssert.DoesNotContain("traces left behind", prompt);
        StringAssert.DoesNotContain("62", prompt);
        StringAssert.DoesNotContain("49/100", prompt);
        StringAssert.DoesNotContain("53/100", prompt);
        StringAssert.DoesNotContain("THEME MATCH", prompt);
        StringAssert.DoesNotContain("MISSING:", prompt);
    }

    [Test]
    public void MissingVocalPromptAsksForFirstReactionsNotAudioAnalysis()
    {
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                english = false,
                presenceEvidenceProvided = true,
                hasAudibleVocal = false,
                hasBeat = true,
                audibleBeatElementCount = 1
            });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        var perspectives = DiscussionTopicPolicy.Plan(6, profile, 23);
        var slots = typeof(ShowMeTheRapDemo).GetMethod(
                "BuildPlannedAudienceComments", Private)
            .Invoke(demo, new object[] { perspectives, 0 });
        var prompt = (string)typeof(ShowMeTheRapDemo).GetMethod(
                "BuildAudienceOnlyAiPrompt", Private)
            .Invoke(demo, new[] { slots, (object)false });

        StringAssert.Contains("你不是音频分析员", prompt);
        StringAssert.Contains("允许吐槽、疑问、误解、玩梗和极短评论", prompt);
        StringAssert.Contains("优先4至15个字", prompt);
        StringAssert.Contains("Beat存在，但完全听不到rapper", prompt);
        StringAssert.DoesNotContain("TOPIC：中间缺少的可听声部", prompt);
        StringAssert.DoesNotContain("观察：人声很少进入前景", prompt);
    }

    [Test]
    public void SpecialEventFamilyDownweightsANonStrongestOrdinaryTopic()
    {
        var occupied = (HashSet<string>)typeof(ShowMeTheRapDemo).GetField(
                "occupiedDiscussionFamilies", Private)
            .GetValue(demo);
        occupied.Add("mix");
        var strongest = new DiscussionTopic
        {
            id = "heavybass", kind = DiscussionTopicKind.BassImpact,
            importance = .9f, salience = 90f
        };
        var occupiedTopic = new DiscussionTopic
        {
            id = "chaoticmix", kind = DiscussionTopicKind.MixCollision,
            importance = .8f, salience = 80f
        };
        var otherTopic = new DiscussionTopic
        {
            id = "stronggroove", kind = DiscussionTopicKind.Groove,
            importance = .7f, salience = 70f
        };
        var profile = new DiscussionProfile();
        profile.topics.Add(strongest);
        profile.topics.Add(occupiedTopic);
        profile.topics.Add(otherTopic);

        typeof(ShowMeTheRapDemo).GetMethod(
                "ApplyOccupiedDiscussionFamilies", Private)
            .Invoke(demo, new object[] { profile });

        Assert.That(occupiedTopic.importance, Is.EqualTo(.44f).Within(.001f));
        Assert.That(occupiedTopic.salience, Is.EqualTo(44f).Within(.001f));
        Assert.That(profile.topics[1], Is.SameAs(otherTopic));
    }

    [Test]
    public void CommentTracePrintsTheCompleteChainInOneLogEntry()
    {
        var trace = new ReleaseCommentTrace
        {
            releaseId = "release-1-generation-4",
            planInstanceId = "release-1-generation-4-plan-0001",
            sourceType = ReleaseCommentSourceType.DiscussionSkeleton,
            topicId = "chaoticmix",
            topicKind = "MixCollision",
            targetGene = "mix.compression",
            importance = .86f,
            subject = "混音压得没有呼吸",
            evidence = "compression 82 / chaos 71",
            perspective = "Disagrees",
            reactionType = "Critical",
            identity = "Skeptic",
            chosenAccount = "@skipbutton",
            observationId = "chaoticmix_observation_3",
            observation = "几层声音同时贴在最前面",
            humanObservation = "几层声音同时贴在最前面",
            counterObservation = "所有东西挤在一起有点爽",
            templateId = "mix_disagree_03",
            templateSource = "Data/discussion_comment_skeletons.csv",
            rawTemplate = "我反而觉得{counterObservation}",
            filledText = "我反而觉得所有东西挤在一起有点爽",
            finalText = "我反而觉得所有东西挤在一起有点爽"
        };

        var formatted = (string)typeof(ShowMeTheRapDemo).GetMethod(
                "FormatReleaseCommentTrace",
                BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { trace, 0 });

        StringAssert.StartsWith("=== COMMENT TRACE #1 ===", formatted);
        foreach (var required in new[]
                 {
                     "ReleaseId:\nrelease-1-generation-4",
                     "PlanInstanceId:\nrelease-1-generation-4-plan-0001",
                     "SourceType:\nDiscussionSkeleton",
                     "kind = MixCollision",
                     "subject = 混音压得没有呼吸",
                     "evidence = compression 82 / chaos 71",
                     "Perspective:\nDisagrees",
                     "HumanObservation:\n几层声音同时贴在最前面",
                     "TemplateId:\nmix_disagree_03",
                     "RawTemplate:\n我反而觉得{counterObservation}",
                     "AIUsed:\nfalse",
                     "FallbackUsed:\nfalse",
                     "FinalText:\n我反而觉得所有东西挤在一起有点爽"
                 })
            StringAssert.Contains(required, formatted);
    }

    [Test]
    public void PlannedAudienceSlotsKeepTheSharedPlanInstanceId()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput { chaos = 94, groove = 88,
                vocalPresence = 68 });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        var reactions = DiscussionTopicPolicy.Plan(6, profile, 17);
        const string planId = "release-1-generation-4-plan-0001";
        foreach (var reaction in reactions) reaction.planInstanceId = planId;

        var slots = (System.Collections.IEnumerable)typeof(ShowMeTheRapDemo)
            .GetMethod("BuildPlannedAudienceComments", Private)
            .Invoke(demo, new object[] { reactions, 0 });

        var count = 0;
        foreach (var slot in slots)
        {
            var field = slot.GetType().GetField("planInstanceId",
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic);
            Assert.That(field.GetValue(slot), Is.EqualTo(planId));
            count++;
        }
        Assert.That(count, Is.EqualTo(6));
    }

    [Test]
    public void LyricTopicExpandsAMatchedPhraseBackToTheCompletePerformedLine()
    {
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        var line = (string)typeof(ShowMeTheRapDemo).GetMethod(
                "CompleteReleaseLyricLine", Private)
            .Invoke(demo, new object[]
            {
                "灯还亮着\n这里还活，我们就还会往前走\n门外已经天亮",
                "这里还活"
            });

        Assert.That(line, Is.EqualTo("这里还活，我们就还会往前走"));
    }

    [Test]
    public void PostReleaseBossReviewUsesAuthoredPoolWithoutAiPrompt()
    {
        var asset = Resources.Load<TextAsset>(
            ReleaseBossReviewPolicy.ResourcePath);

        Assert.That(asset, Is.Not.Null);
        Assert.That(ReleaseBossReviewPolicy.Parse(asset.text).Count,
            Is.GreaterThan(100));
        Assert.That(typeof(ShowMeTheRapDemo).GetMethod(
            "BuildBossOnlyAiPrompt", Private), Is.Null);
    }
}

public sealed class ReleaseDesktopIntroTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private void Set(string name, object value) => typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo).GetField(name, Private).GetValue(demo);
    private object Call(string name) => typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, null);
    private bool Intro => (bool)Call("ReleaseDesktopIntroActive");
    private void At(float elapsed) => Set("releaseSequenceStartedAt", Time.unscaledTime - elapsed);

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Release intro test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Release"));
        Set("releaseUploadPending", false);
    }

    [TearDown]
    public void TearDown()
    {
        // Clips built by BeginReleaseSequence belong only to this fixture.
        foreach (var field in typeof(ShowMeTheRapDemo).GetFields(Private))
            if (field.FieldType == typeof(AudioClip) && field.Name.StartsWith("release"))
            {
                var clip = field.GetValue(demo) as AudioClip;
                if (clip != null) Object.DestroyImmediate(clip);
                field.SetValue(demo, null);
            }
        Object.DestroyImmediate(host);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EveryReleaseStartsWithIntroAndRebuildsAudibleCues(bool free)
    {
        Set("freeSessionMode", free);
        Set("releaseScoreAcknowledged", true);
        Set("releaseResultAcknowledged", true);
        Set("releaseSequenceCueMask", 4095);
        Set("releaseVisibleCommentCount", 6);
        Call("BeginReleaseSequence");
        Assert.IsTrue(Intro);
        Assert.IsFalse(Get<bool>("releaseScoreAcknowledged"));
        Assert.IsFalse(Get<bool>("releaseResultAcknowledged"));
        Assert.AreEqual(0, Get<int>("releaseSequenceCueMask"));
        Assert.AreEqual(0, Get<int>("releaseVisibleCommentCount"));
        foreach (var name in new[] { "releaseChartTickClip", "releaseChartLockClip", "releaseRevealClip", "releaseRewardClip", "releaseGoalClearClip" })
        {
            var clip = Get<AudioClip>(name);
            Assert.IsNotNull(clip, name);
            var samples = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(samples, 0));
            var peak = 0f;
            foreach (var value in samples)
            {
                Assert.IsFalse(float.IsNaN(value) || float.IsInfinity(value));
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }
            Assert.Greater(peak, .02f, name + " must not be silent");
        }
    }

    [Test]
    public void IntroPlaysAllCuesThenHoldsResultUntilCommentsAction()
    {
        Call("BeginReleaseSequence");
        Get<List<string>>("liveComments").Add("A reply must wait for the result action.");
        var times = new[] { .2f, .4f, 1f, 1.9f, 2.1f, 3f, 3.2f, 4.1f, 4.5f };
        var masks = new[] { 0, 1, 3, 7, 15, 31, 63, 127, 255 };
        for (var i = 0; i < times.Length; i++)
        {
            At(times[i]); Call("UpdateReleaseSequence");
            Assert.IsTrue(Intro);
            Assert.AreEqual(masks[i], Get<int>("releaseSequenceCueMask"));
        }
        At(5.4f); Call("UpdateReleaseSequence");
        Assert.IsTrue(Get<bool>("releaseScoreAcknowledged"));
        Assert.IsTrue(Intro, "The chart must play after the score reveal.");
        At(5.65f); Call("UpdateReleaseSequence");
        Assert.AreEqual(1023, Get<int>("releaseSequenceCueMask"));
        At(6.50f); Call("UpdateReleaseSequence");
        Assert.AreEqual(4095, Get<int>("releaseSequenceCueMask"));
        At(6.60f); Call("UpdateReleaseSequence");
        Assert.IsFalse(Intro);
        Assert.IsFalse(Get<bool>("releaseResultAcknowledged"));
        At(200f); Call("UpdateReleaseSequence");
        Assert.AreEqual(0, Get<int>("releaseVisibleCommentCount"));
        Call("OpenReleaseDesktopThread");
        Assert.IsTrue(Get<bool>("releaseResultAcknowledged"));
        At(8.2f);
        Set("releaseNextCommentRevealAt", Time.unscaledTime - 1f);
        Call("UpdateReleaseSequence");
        Assert.AreEqual(1, Get<int>("releaseVisibleCommentCount"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SkipStopsOnResultAndNeedsAnotherActionForComments(bool chartPhase)
    {
        At(chartPhase ? 5.6f : 1f);
        Set("releaseScoreAcknowledged", chartPhase);
        var beforeCount = Get<int>("releaseCount");
        var beforeCash = Get<int>("cash");
        Call("OpenReleaseDesktopThread");
        Assert.IsFalse(Intro);
        Assert.IsFalse(Get<bool>("releaseResultAcknowledged"));
        Assert.AreEqual(4095, Get<int>("releaseSequenceCueMask"));
        Call("OpenReleaseDesktopThread");
        Assert.IsTrue(Get<bool>("releaseResultAcknowledged"));
        Assert.AreEqual(beforeCount, Get<int>("releaseCount"));
        Assert.AreEqual(beforeCash, Get<int>("cash"));
    }

    [Test]
    public void NoIntroOrCuesWhileChoosingSongOrShowingStory()
    {
        Assert.IsFalse(Intro); // Terminal sentinel: no upload has occurred.
        Call("UpdateReleaseSequence");
        Assert.AreEqual(0, Get<int>("releaseSequenceCueMask"));
        At(2f); Set("releaseUploadPending", true);
        Assert.IsFalse(Intro);
        Call("UpdateReleaseSequence");
        Assert.AreEqual(0, Get<int>("releaseSequenceCueMask"));
        Set("releaseUploadPending", false);
        Set("firstReleaseKitEventActive", true);
        Assert.IsFalse(Intro);
    }

    [Test]
    public void IntroAndSkipFitInsideDesktopAboveTaskbar()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var skip = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopIntroSkipRect", flags).Invoke(null, null);
        var canvas = new Rect(0, 0, 1180, 708);
        Assert.IsTrue(canvas.Contains(skip.min) && canvas.Contains(skip.max));
        foreach (var bounds in new[] {
            new object[] { 420f, 177f, 1135f, 270f }, // grade/features or chart
            new object[] { 612f, 624f, 943f, 101f }, // rewards
            new object[] { 52f, 511f, 535f, 206f } }) // file info
        {
            var panel = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopRect", flags).Invoke(null, bounds);
            Assert.IsTrue(canvas.Contains(panel.min) && canvas.Contains(panel.max));
            Assert.IsFalse(panel.Overlaps(skip));
        }
        Assert.Less(skip.yMax, 850f * 708f / 900f);
    }

    [Test]
    public void DesktopAnimatedCountersReachFinalValuesWithoutOvershooting()
    {
        var method = typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopRevealProgress", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (var range in new[] { new Vector2(2.02f, 2.92f), new Vector2(3.12f, 4.02f), new Vector2(4.30f, 5.38f), new Vector2(5.48f, 6.30f) })
        {
            float Progress(float elapsed) => (float)method.Invoke(null, new object[] { elapsed, range.x, range.y });
            Assert.AreEqual(0f, Progress(0f));
            Assert.AreEqual(0f, Progress(range.x));
            Assert.That(Progress((range.x + range.y) * .5f), Is.EqualTo(.5f).Within(.001f));
            Assert.AreEqual(1f, Progress(range.y));
            Assert.AreEqual(1f, Progress(100f));
        }
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Release Intro")]
    public static void RunChecks()
    {
        var tests = new ReleaseDesktopIntroTests();
        System.Action[] checks = {
            () => tests.EveryReleaseStartsWithIntroAndRebuildsAudibleCues(false),
            () => tests.EveryReleaseStartsWithIntroAndRebuildsAudibleCues(true),
            tests.IntroPlaysAllCuesThenHoldsResultUntilCommentsAction,
            () => tests.SkipStopsOnResultAndNeedsAnotherActionForComments(false),
            () => tests.SkipStopsOnResultAndNeedsAnotherActionForComments(true),
            tests.NoIntroOrCuesWhileChoosingSongOrShowingStory,
            tests.IntroAndSkipFitInsideDesktopAboveTaskbar,
            tests.DesktopAnimatedCountersReachFinalValuesWithoutOvershooting
        };
        foreach (var check in checks)
        {
            tests.SetUp();
            try { check(); }
            finally { tests.TearDown(); }
        }
        Debug.Log("[RELEASE INTRO TESTS] 8 checks passed.");
    }
}


// A saved master must never borrow vocal/lyric state from the recording page.
public sealed class ReleaseVocalEvidenceTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private readonly List<AudioClip> clips = new List<AudioClip>();
    private const string Draft = "夜里的灯照着方向\n走过那扇关上的窗\n把没说的话留在纸上\n天亮之前还要再唱";

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Saved release evidence test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstChapterMusicLibraryLoaded", true);
        Set("localAiEnabled", false);
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Release"));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
        foreach (var clip in clips) if (clip != null) Object.DestroyImmediate(clip);
        clips.Clear();
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo).GetField(field, Private).SetValue(demo, value);
    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);
    private object Call(string method, params object[] args) => typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);
    private T Property<T>(string name) => (T)typeof(ShowMeTheRapDemo).GetProperty(name, Private).GetValue(demo);
    private List<MusicFileData> Library => Get<List<MusicFileData>>("firstChapterMusicLibrary");
    private string TakeKind() => Call("AnalyzeVocalTake", new object[] { 0f, 0f }).ToString();

    [TestCase("Missing", "我看见歌词了。\n没听见你。")]
    [TestCase("Silent", "你这是录了，还是麦克风坏了？")]
    public void MissingVocalBossReviewUsesShortFixedLine(
        string kindName, string expected)
    {
        var vocalType = typeof(ShowMeTheRapDemo).GetNestedType(
            "VocalTakeKind", BindingFlags.NonPublic);
        var kind = System.Enum.Parse(vocalType, kindName);

        Assert.AreEqual(expected, Call("IncompleteVocalBossReview", kind));
    }
    private MusicFileData File(string id, MusicFileType type, bool audible = true)
    {
        var clip = AudioClip.Create(id, 44100, 1, 22050, false);
        var data = new float[clip.samples];
        if (audible) for (var i = 0; i < data.Length; i++) data[i] = .12f * Mathf.Sin(i * .071f);
        clip.SetData(data, 0);
        clips.Add(clip);
        var file = new MusicFileData { id = id, displayName = id + ".wav", type = type, clip = clip };
        Library.Add(file);
        return file;
    }
    private MusicFileData Mix(string id, params MusicFileData[] parents)
    {
        var file = File(id, MusicFileType.FullMix);
        foreach (var parent in parents) file.parentIds.Add(parent.id);
        file.vocalEvidence = (MusicVocalEvidence)Call("BuildMixedVocalEvidence", (object)parents);
        return file;
    }
    private void Select(MusicFileData master) => Set("selectedReleaseMusicFileId", master.id);

    [TestCase(0)]
    [TestCase(1)]
    public void UnmeasuredVocalMasterReceivesAssetQualityWithoutFabricatingPerformance(int language)
    {
        Set("uiLanguageIndex", language); Set("gameLanguageIndex", language);
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        var beat = File("beat", MusicFileType.Beat);
        var master = File("old-master", MusicFileType.FullMix);
        master.parentIds.AddRange(new[] { vocal.id, beat.id }); master.lyricDraft = Draft;
        Select(master);
        Assert.IsNull(Get<AudioClip>("vocalClip"));
        Assert.AreEqual("Performed", TakeKind());
        Call("FinalizeVocalPerformanceScores");
        Assert.GreaterOrEqual((int)Call("ReleaseDisplayedVocalScore", 6), 0);
        Assert.AreEqual(language == 0 ? "词作" : "WRITING", Property<string>("ReleaseLyricScoreLabel"));
        Assert.IsFalse(Get<bool>("recordingLyricsAccuracyAvailable"), "A notebook is not an actual transcript");
        Assert.IsFalse(Property<bool>("ReleaseHasMeasuredVocal"));
        Assert.IsTrue(Property<bool>("ReleaseUsesAuthoredVocalScore"));
        Assert.IsTrue(Property<bool>("ReleaseOverallGradeAvailable"));
        Assert.GreaterOrEqual((int)Call("ReleaseDisplayedVocalScore", 0), 0,
            "Unmeasured audio should receive asset-quality metrics, not fake live counters");
        Assert.AreEqual(language == 0 ? "Vocal 素材评分" :
            "VOCAL ASSET QUALITY", Property<string>("ReleaseVocalScoreHeading"));
        Set("rating", 69);
        Assert.Greater((int)Call("ReleaseRecordingScore"), 0);
        Assert.AreEqual("B", Call("ReleaseGrade"));
        Assert.AreEqual(69, Property<int>("ReleaseOverallScore"));
        Assert.IsEmpty(Property<string>("ReleaseOverallGradeNote"));
        StringAssert.Contains("69/100", Property<string>("ReleaseOverallPromptEvidence"));
        Call("BeginReleaseComments");
        var comments = string.Join("\n", Get<List<string>>("liveComments"));
        foreach (var bad in new[] { "麦没开", "人声没来", "空拍", "没听见你", "No vocal", "zero vocals", "was there supposed to be a vocal" })
            StringAssert.DoesNotContain(bad, comments);
        StringAssert.DoesNotContain("一句人声都没有", (string)Call("PickBossReview"));
    }

    [Test]
    public void MixerDoesNotReclassifyMeasuredPlayerTakeAsAuthoredVocal()
    {
        var vocal = File("measured-player-take", MusicFileType.Vocal);
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Usable,
                    measured = true,
                    rhythm = 73,
                    flow = 74,
                    timing = 75,
                    energy = 76,
                    pronunciation = 77,
                    emotion = 78,
                    performance = 79,
                    overall = 80
                }
            }
        };

        var score = Call("BuildVocalProductionScore",
            (object)new List<MusicFileData> { vocal });

        Assert.IsNull(score,
            "A player recording must keep its measured performance scores instead of receiving asset metrics");
    }

    [TestCase(0)]
    [TestCase(1)]
    public void PurchasedVocalAnalysisEnablesAnHonestReleaseGrade(int language)
    {
        Set("uiLanguageIndex", language); Set("gameLanguageIndex", language);
        var vocal = File("store_mixer_beat_13", MusicFileType.Vocal);
        vocal.vocalProduction = new VocalProductionScoreData
        {
            vocalSourceCount = 1, rhythm = 78, beatFit = 91,
            technical = 82, energy = 74, pitch = 69, content = 88,
            total = 80
        };
        var beat = File("store_mixer_beat_01", MusicFileType.Beat);
        var master = Mix("purchased-master", vocal, beat);
        master.vocalProduction = vocal.vocalProduction.Clone();
        Select(master);
        Set("rating", 76);

        Assert.IsFalse(Property<bool>("ReleaseHasMeasuredVocal"));
        Assert.IsTrue(Property<bool>("ReleaseUsesAuthoredVocalScore"));
        Assert.IsTrue(Property<bool>("ReleaseOverallGradeAvailable"));
        Assert.AreEqual(80, Call("ReleaseRecordingScore"));
        Assert.AreEqual(91, Call("ReleaseDisplayedVocalScore", 1));
        Assert.AreEqual(82, Call("ReleaseDisplayedVocalScore", 2));
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6),
            "A waveform cannot invent lyric evidence.");
        Assert.AreEqual(language == 0 ? "Vocal 素材评分" :
            "VOCAL ASSET QUALITY", Property<string>("ReleaseVocalScoreHeading"));
        Assert.AreEqual("A", Call("ReleaseGrade"));
        Assert.AreEqual(76, Property<int>("ReleaseOverallScore"));
    }

    [Test]
    public void SavedPerformanceAndLyricsSurviveNestedMixReloadAndParentRemoval()
    {
        var vocal = File("voice", MusicFileType.Vocal);
        vocal.lyricDraft = Draft;
        vocal.vocalEvidence = new MusicVocalEvidence { takes = new List<MusicVocalTake> {
            new MusicVocalTake { sourceId = vocal.id, kind = ReleaseVocalEvidence.Usable, measured = true,
                draft = Draft, transcript = Draft, lyricScore = 82, rhythm = 73, flow = 74, timing = 75,
                energy = 76, pronunciation = 77, emotion = 78, performance = 79, overall = 80,
                contentMode = 1, accuracyAvailable = true, accuracy = 100, duration = 2, activeRatio = .8f } } };
        var beat = File("beat", MusicFileType.Beat);
        var first = Mix("first", vocal, beat);
        var second = Mix("second", first, vocal, beat);
        Assert.AreEqual(1, second.vocalEvidence.takes.Count, "Same take through two paths is not two performances");
        var restored = JsonUtility.FromJson<MusicFileData>(JsonUtility.ToJson(second));
        Library.Clear(); Library.Add(restored); Select(restored);
        Set("lyrics", "unrelated notebook"); Set("transcribedLyrics", "unrelated transcript");
        Set("recordingFlowScore", 1);
        Call("FinalizeVocalPerformanceScores");
        Assert.AreEqual("Performed", TakeKind());
        Assert.AreEqual(74, Get<int>("recordingFlowScore"));
        Assert.AreEqual(80, Call("ReleaseRecordingScore"));
        Assert.AreEqual(82, Call("ReleaseDisplayedVocalScore", 6));
        Set("rating", 76);
        Assert.AreEqual("A", Call("ReleaseGrade"));
        Assert.AreEqual(76, Property<int>("ReleaseOverallScore"));
        Assert.IsEmpty(Property<string>("ReleaseOverallGradeNote"));
        Assert.AreEqual(Draft, Property<string>("ReleaseTranscript"));
        Assert.AreEqual("unrelated notebook", Get<string>("lyrics"), "Do not overwrite the player's draft");
        Assert.IsNull(Get<AudioClip>("vocalClip"));
    }

    [Test]
    public void InstrumentalCannotBorrowAnotherTakesVoiceOrLyricGrade()
    {
        var beat = File("beat", MusicFileType.Beat);
        var master = Mix("instrumental", beat);
        var other = File("other", MusicFileType.Vocal);
        Set("vocalClip", other.clip); Set("lyrics", Draft); Set("transcribedLyrics", Draft);
        Set("flowDetectedVoiceSeconds", 2f); Set("recordingFlowScore", 100);
        Select(master);
        Assert.AreEqual("Missing", TakeKind());
        Call("FinalizeVocalPerformanceScores");
        Assert.AreEqual(0, Get<int>("recordingFlowScore"));
        Assert.AreEqual(0, Call("ReleaseRecordingScore"));
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6));
        Assert.IsEmpty(Property<string>("ReleaseTranscript"));
    }

    [Test]
    public void UnknownLegacyMixIsNotDeclaredVocalFree()
    {
        Select(File("untracked", MusicFileType.FullMix));
        Assert.AreEqual("Unknown", TakeKind());
        StringAssert.DoesNotContain("一句人声都没有", (string)Call("PickBossReview"));
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PartiallyMissingLegacySourcesCannotProveNoVocals(bool silentVocalSurvives)
    {
        var surviving = File("surviving", silentVocalSurvives ? MusicFileType.Vocal : MusicFileType.Beat, false);
        var master = File("incomplete-ancestry", MusicFileType.FullMix);
        master.parentIds.AddRange(new[] { surviving.id, "deleted-source" });
        Select(master);
        Assert.AreEqual("Unknown", TakeKind());
        Assert.IsTrue(master.vocalEvidence.unknown);
        StringAssert.DoesNotContain("一句人声都没有", (string)Call("PickBossReview"));
    }

    [Test]
    public void UnityHotReloadEmptyInlineObjectsAreNotKnownInstrumentals()
    {
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        vocal.vocalEvidence = JsonUtility.FromJson<MusicVocalEvidence>("{\"unknown\":false,\"takes\":[]}");
        var master = File("hot-reload-master", MusicFileType.FullMix);
        master.parentIds.Add(vocal.id);
        master.vocalEvidence = JsonUtility.FromJson<MusicVocalEvidence>("{\"unknown\":false,\"takes\":[]}");
        Select(master);
        Assert.AreEqual("Performed", TakeKind());
        Assert.AreEqual(1, master.vocalEvidence.version);
        Assert.AreEqual(1, master.vocalEvidence.takes.Count);
        Assert.GreaterOrEqual((int)Call("ReleaseDisplayedVocalScore", 6), 0);
    }

    [Test]
    public void SilentVocalDoesNotBecomeUsableBecauseADraftExists()
    {
        var silent = File("silent", MusicFileType.Vocal, false); silent.lyricDraft = Draft;
        Select(Mix("silent-master", silent));
        Assert.AreEqual("Silent", TakeKind());
        Assert.IsEmpty(Property<string>("ReleaseTranscript"));
        Assert.GreaterOrEqual((int)Call("ReleaseDisplayedVocalScore", 6), 0, "Writing is still writing, not a performed lyric claim");
    }

    [Test]
    public void ShortAudibleLegacyVocalIsAFragmentNotMissingOrSilent()
    {
        var vocal = File("short-voice", MusicFileType.Vocal, false);
        var samples = new float[vocal.clip.samples];
        for (var i = 0; i < 1800; i++) samples[i] = .035f * Mathf.Sin(i * .07f);
        vocal.clip.SetData(samples, 0);
        Select(Mix("short-master", vocal));
        Assert.AreEqual("Fragmented", TakeKind());
        Set("selectedReleaseMusicFileId", "");
        Set("vocalClip", vocal.clip); Set("flowDetectedVoiceSeconds", 0f);
        Assert.AreEqual("Silent", TakeKind(), "Unverified live knocks still do not become full vocal evidence");
    }

    [Test]
    public void LateTranscriptUpdatesOnlyDescendantsOfTheSavedTake()
    {
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft; vocal.lyricTaskIndex = 2;
        var master = Mix("master", vocal);
        var unrelated = Mix("unrelated", File("beat", MusicFileType.Beat));
        Set("transcribingVocalMusicFileId", vocal.id);
        Set("transcribedLyrics", Draft); Set("lyrics", "another task's notebook"); Set("briefIndex", 0);
        Call("SyncTranscriptToCapturedVocalFile");
        Assert.AreEqual(Draft, vocal.lyricDraft); Assert.AreEqual(2, vocal.lyricTaskIndex);
        Assert.AreEqual(Draft, master.lyricTranscript);
        Assert.IsTrue(master.vocalEvidence.takes[0].accuracyAvailable);
        Assert.AreEqual(100, master.vocalEvidence.takes[0].accuracy);
        Assert.IsEmpty(unrelated.vocalEvidence.takes);
        Select(master);
        Assert.AreEqual(Draft, Property<string>("ReleaseTranscript"));
    }

    [Test]
    public void CancelingFinalAsrPreservesUsefulLiveTranscriptInSavedTake()
    {
        var vocal = File("voice", MusicFileType.Vocal);
        vocal.lyricDraft = Draft;
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Usable,
                    measured = true,
                    draft = Draft
                }
            }
        };
        var master = Mix("master", vocal);
        Set("vocalClip", vocal.clip);
        Set("flowDetectedVoiceSeconds", 2f);
        Set("transcribingVocalMusicFileId", vocal.id);
        Set("transcribedLyrics", "");
        Set("liveTranscript", "夜里的灯照着方向 走过那扇关上的窗");
        Set("isTranscribing", true);

        Call("CancelFinalTranscription");

        Assert.IsNotEmpty(vocal.lyricTranscript);
        Assert.AreEqual(vocal.lyricTranscript,
            vocal.vocalEvidence.takes[0].transcript);
        Assert.AreEqual(vocal.lyricTranscript, master.lyricTranscript);
        Assert.IsFalse(Get<bool>("isTranscribing"));
    }

    [Test]
    public void SavingWaitsForFinalAsrThenPersistsTheBestTranscript()
    {
        var clip = AudioClip.Create("save-while-asr", 44100, 1, 44100,
            false);
        clips.Add(clip);
        Set("vocalClip", clip);
        Set("flowDetectedVoiceSeconds", 2f);
        Set("lyrics", Draft);
        Set("transcriptionUsesLyricGuide", true);
        Set("transcribedLyrics", "");
        Set("liveTranscript", "夜里的灯照着方向 走过那扇关上的窗");
        Set("isTranscribing", true);

        Call("SaveCurrentVocalTake");

        Assert.IsEmpty(Get<string>("currentVocalMusicFileId"));

        Set("isTranscribing", false);
        Set("transcribedLyrics",
            "Your key by the door still waits every night");
        Call("SaveCurrentVocalTake");

        var id = Get<string>("transcribingVocalMusicFileId");
        var vocal = Library.Find(file => file.id == id);
        Assert.NotNull(vocal);
        Assert.IsNotEmpty(vocal.lyricTranscript);
        Assert.AreEqual(vocal.lyricTranscript,
            vocal.vocalEvidence.takes[0].transcript);
        Assert.AreEqual(id, Get<string>("currentVocalMusicFileId"));
    }

    [Test]
    public void LegacySourceSnapshotIsResolvedBeforeDeletingParent()
    {
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        var master = File("legacy", MusicFileType.FullMix); master.parentIds.Add(vocal.id);
        Call("DeleteMusicLibraryFile", vocal);
        Select(master);
        Assert.AreEqual("Performed", TakeKind());
        Assert.GreaterOrEqual((int)Call("ReleaseDisplayedVocalScore", 6), 0);
    }

    [Test]
    public void NewRecordingPersistsItsActualScoresBeforeLeavingRecorder()
    {
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Record"));
        var source = File("capture", MusicFileType.Vocal);
        Set("vocalClip", source.clip); Set("flowDetectedVoiceSeconds", 1.8f);
        Set("lyrics", Draft); Set("transcribedLyrics", Draft);
        Set("transcriptionUsesLyricGuide", false);
        Set("lyricBuilderAnalysis", new LyricAnalysisResult { overallScore = 82 });
        Set("recordingRhythmScore", 71); Set("recordingFlowScore", 72);
        Set("recordingTimingScore", 73); Set("recordingEnergyScore", 74);
        Set("recordingPerformanceScore", 75);
        Call("CaptureCurrentVocalMusicFile");
        var captured = Library.Find(file => file.id == Get<string>("currentVocalMusicFileId"));
        Assert.NotNull(captured.vocalEvidence);
        Assert.IsTrue(captured.vocalEvidence.takes[0].measured);
        Assert.AreEqual(72, captured.vocalEvidence.takes[0].flow);
        Assert.AreEqual(ReleaseVocalEvidence.Usable, captured.vocalEvidence.takes[0].kind);
        var mix = Mix("captured-master", captured);
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Release"));
        Select(mix); Set("vocalClip", null); Set("recordingFlowScore", 0); Set("lyrics", "");
        Call("FinalizeVocalPerformanceScores");
        Assert.AreEqual(72, Get<int>("recordingFlowScore"));
        Assert.Greater((int)Call("ReleaseDisplayedVocalScore", 6), 0);
    }

    [Test]
    public void HotReloadCapturePreservesTheAnalyzedTake()
    {
        // Regression: every editor script recompile fired the hot-reload
        // workspace capture, which re-ran the take analysis with the
        // notebook session fields already cleared by the domain reload —
        // wiping the saved draft and overwriting the fused lyric vibe with
        // the performance-only fallback the player saw in the naming modal.
        var take = File("capture", MusicFileType.Vocal);
        take.lyricDraft = Draft;
        take.vibeManualOverride = true;
        take.vibeProfile = new VibeProfile { emotional = 78f };
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Record"));
        Set("currentVocalMusicFileId", take.id);
        Set("vocalClip", take.clip);
        Set("lyrics", ""); Set("transcribedLyrics", "");
        // Live-workspace scores measured during the reload — garbage for an
        // already analyzed take.
        Set("recordingEmotionScore", 90); Set("recordingEnergyScore", 95);
        Set("recordingFlowScore", 90);
        Call("CaptureCurrentVocalMusicFilePreservingTake");
        Assert.AreEqual(Draft, take.lyricDraft);
        Assert.AreEqual(78f, take.vibeProfile.emotional);
        Assert.IsTrue(take.vibeManualOverride);
    }

    [Test]
    public void ReRecordAfterReloadFallsBackToTheSavedTranscript()
    {
        // Worst case: an older build already wiped the saved draft. The
        // local recognition of what was actually sung is the last line of
        // defense for the take's words.
        Set("stage", System.Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Record"));
        var source = File("capture", MusicFileType.Vocal);
        Set("vocalClip", source.clip);
        Set("lyrics", ""); Set("transcribedLyrics", "");
        Call("CaptureCurrentVocalMusicFile");
        var captured = Library.Find(file => file.id == Get<string>("currentVocalMusicFileId"));
        captured.lyricDraft = "";
        captured.lyricTranscript = "我覺得特別愛你為什麼你會蘿泪";
        Set("currentVocalMusicFileId", captured.id);
        Call("CaptureCurrentVocalMusicFile");
        Assert.AreEqual("我覺得特別愛你為什麼你會蘿泪", captured.lyricDraft,
            "the saved transcript is the last-resort draft source");
    }

    [Test]
    public void FreeReleaseUsesChosenMasterEvidenceThroughSettlement()
    {
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        var master = Mix("master", vocal, File("beat", MusicFileType.Beat));
        master.lyricDraft = Draft;
        Select(master);
        Set("releaseRouteSelection", 1); Set("freeSessionMode", true);
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Assert.AreEqual("Performed", TakeKind());
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6),
            "A free release cannot score an unrecognized notebook draft as performed lyrics.");
        StringAssert.DoesNotContain("人声都没有", Get<string>("releaseBossReview"));
        Assert.AreEqual(1, Get<int>("releaseCount"));
    }

    [Test]
    public void ReleasedSingle_KeepsItsRatingForTheHoverCard()
    {
        // After release the final rating freezes onto the master and
        // survives the library JSON round trip, so the mixing-desktop hover
        // card can show the grade next to the genre.
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        var master = Mix("master", vocal, File("beat", MusicFileType.Beat));
        master.lyricDraft = Draft;
        Select(master);
        Set("releaseRouteSelection", 1); Set("freeSessionMode", true);
        Assert.IsTrue((bool)Call("GenerateRelease"));

        Assert.IsTrue(master.hasBeenReleased);
        Assert.That(master.releasedRating, Is.InRange(20, 100));
        var grade = EnglishReleaseReviewPolicy.GradeForRating(
            master.releasedRating);
        StringAssert.IsMatch("[SABCD]", grade);

        var restored = JsonUtility.FromJson<MusicFileData>(
            JsonUtility.ToJson(master));
        Assert.AreEqual(master.releasedRating, restored.releasedRating,
            "the released rating must persist with the library");
    }

    [Test]
    public void FreeReleaseLyricScoreUsesRecognizedWordsNotSavedDraftScore()
    {
        const string transcript =
            "I left my red umbrella by the train and never went back";
        var vocal = File("recognized-free-voice", MusicFileType.Vocal);
        vocal.lyricDraft = "The basement story is still alive forever";
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Usable,
                    measured = true,
                    transcript = transcript,
                    draft = vocal.lyricDraft,
                    contentMode = 1,
                    lyricScore = 99
                }
            }
        };
        Select(Mix("recognized-free-master", vocal));
        Set("freeSessionMode", true);
        Set("uiLanguageIndex", 1);
        Set("gameLanguageIndex", 1);

        var expected = (int)typeof(ShowMeTheRapDemo).GetMethod(
                "ScoreSavedLyricText",
                BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { transcript });

        Assert.AreEqual(transcript, Property<string>("ReleaseLyricCommentText"));
        Assert.AreEqual(expected, Property<int>("ReleaseLyricScore"));
        Assert.AreNotEqual(99, Property<int>("ReleaseLyricScore"));
    }

    [Test]
    public void FreeReleaseEmotionCommentQuotesRecognitionAndNeverBasementCopy()
    {
        const string transcript =
            "I left my red umbrella by the train and never went back";
        var vocal = File("emotion-free-voice", MusicFileType.Vocal);
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Usable,
                    measured = true,
                    transcript = transcript,
                    draft = "A completely unrelated basement story",
                    contentMode = 1,
                    lyricScore = 95
                }
            }
        };
        Select(Mix("emotion-free-master", vocal));
        Set("freeSessionMode", true);
        Set("uiLanguageIndex", 1);
        Set("gameLanguageIndex", 1);
        var focusType = typeof(ShowMeTheRapDemo).GetNestedType(
            "ReleaseCommentFocus", BindingFlags.NonPublic);
        var highEmotion = System.Enum.Parse(focusType, "HighEmotion");

        var comment = (string)Call("BuildCasualFocusComment",
            highEmotion, "B");

        StringAssert.Contains("red umbrella", comment);
        StringAssert.DoesNotContain("basement", comment.ToLowerInvariant());
    }

    [Test]
    public void FreeReleaseWithoutRecognitionDoesNotEvaluateDraftAsLyrics()
    {
        var vocal = File("unrecognized-free-voice", MusicFileType.Vocal);
        vocal.lyricDraft = Draft;
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Usable,
                    measured = true,
                    draft = Draft,
                    contentMode = 1,
                    lyricScore = 88
                }
            }
        };
        Select(Mix("unrecognized-free-master", vocal));
        Set("freeSessionMode", true);

        Assert.IsFalse(Property<bool>("ReleaseLyricScoreAvailable"));
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6));
    }

    [Test]
    public void PolishedMixAndStrongWritingCannotReplaceMissingVocalMeasurements()
    {
        var vocal = File("old-voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        var master = Mix("polished-master", vocal, File("beat", MusicFileType.Beat));
        master.mixQuality = 100;
        Select(master);
        Set("releaseRouteSelection", 1); Set("freeSessionMode", true);
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Assert.GreaterOrEqual(Get<int>("rating"), 58, "Known production terms can still drive distribution");
        Assert.AreEqual("--", Call("ReleaseGrade"), "Distribution outcome is not an assessed overall grade");
        Assert.AreEqual(-1, Call("ReleaseDisplayedVocalScore", 6),
            "Free release lyric content requires recognized words.");
        Assert.AreEqual(-1, Call("ReleaseRecordingScore"));
        Assert.AreEqual(0, Get<int>("bestReleaseRating"));
        Assert.AreEqual(0, Get<int[]>("labelObjectiveTiers")[2], "No quality achievement from an unassessed master");
    }

    [Test]
    public void MeasuredZeroIsALowGradeNotMissingData()
    {
        var vocal = File("measured", MusicFileType.Vocal, false);
        vocal.vocalEvidence = new MusicVocalEvidence { version = 1, takes = new List<MusicVocalTake> {
            new MusicVocalTake { sourceId = vocal.id, measured = true, kind = ReleaseVocalEvidence.Silent } } };
        Select(Mix("measured-master", vocal));
        Set("rating", 20);
        Assert.IsTrue(Property<bool>("ReleaseOverallGradeAvailable"));
        Assert.AreEqual(0, Call("ReleaseDisplayedVocalScore", 0));
        Assert.AreEqual("D", Call("ReleaseGrade"));
    }

    [Test]
    public void QuietTakeUsesMeasuredVocalScoreInsteadOfLyricProxy()
    {
        var vocal = File("quiet", MusicFileType.Vocal);
        vocal.lyricDraft = Draft;
        vocal.vocalEvidence = new MusicVocalEvidence
        {
            version = 1,
            takes = new List<MusicVocalTake>
            {
                new MusicVocalTake
                {
                    sourceId = vocal.id,
                    kind = ReleaseVocalEvidence.Quiet,
                    measured = true,
                    overall = 8,
                    lyricScore = 88,
                    draft = Draft,
                    transcript = Draft
                }
            }
        };
        var master = Mix("quiet-master", vocal, File("beat", MusicFileType.Beat));
        Select(master);

        Assert.AreEqual(8, Call("ReleaseRecordingScore"));
        Assert.AreEqual(57, Call("ApplyVocalPerformanceCeiling", 95, 8));
    }

    [TestCase(34, 57)]
    [TestCase(35, 69)]
    [TestCase(57, 69)]
    [TestCase(58, 79)]
    [TestCase(69, 79)]
    [TestCase(70, 95)]
    public void VocalCeilingMatchesCurrentReleaseGradeBands(
        int vocalScore, int expected)
    {
        Assert.AreEqual(expected,
            Call("ApplyVocalPerformanceCeiling", 95, vocalScore));
    }

    [TestCase(0)]
    [TestCase(1)]
    public void PublishedMasterStaysLockedAfterRenameReloadAndRouteSwitch(int nextRoute)
    {
        var master = Mix("once", File("voice", MusicFileType.Vocal), File("beat", MusicFileType.Beat));
        Select(master); Call("SelectReleaseRoute", 1);
        Assert.IsTrue((bool)Call("CanPublishReleaseMaster", master));
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Assert.IsTrue(master.hasBeenReleased);
        var restored = JsonUtility.FromJson<MusicFileData>(JsonUtility.ToJson(master));
        restored.clip = master.clip; restored.displayName = "renamed.wav";
        Library[Library.IndexOf(master)] = restored;
        Set("mixAlchemyResult", restored); Call("SaveAlchemyResult");
        Call("SelectReleaseRoute", nextRoute);
        Assert.IsFalse((bool)Call("CanPublishReleaseMaster", restored));
        var fields = new[] { "cash", "fans", "streetReputation", "internetTraffic", "daysLeft",
            "labelHealth", "releaseCount", "cumulativeReleaseIncome", "releaseIncome", "rating" };
        var before = System.Array.ConvertAll(fields, name => Get<int>(name));
        var rng = Random.state;
        Assert.IsFalse((bool)Call("GenerateRelease"));
        CollectionAssert.AreEqual(before, System.Array.ConvertAll(fields, name => Get<int>(name)));
        Assert.AreEqual(rng, Random.state, "A rejected duplicate must not reroll rewards or comments");
        StringAssert.Contains("已经发行", Get<string>("status"));
    }

    [Test]
    public void RejectedTaskSubmissionDoesNotConsumeTheMaster()
    {
        var master = Mix("not-task-ready", File("beat", MusicFileType.Beat));
        Select(master); Call("SelectReleaseRoute", 0);
        Assert.IsFalse((bool)Call("GenerateRelease"));
        Assert.IsFalse(master.hasBeenReleased);
        Call("SelectReleaseRoute", 1);
        Assert.IsTrue((bool)Call("CanPublishReleaseMaster", master));
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Assert.IsTrue(master.hasBeenReleased);
    }

    [Test]
    public void ActualRemixCreatesANewPublishableMasterWithoutUnlockingItsParent()
    {
        var beat = File("beat", MusicFileType.Beat);
        var original = Mix("original", File("voice", MusicFileType.Vocal), beat);
        Select(original); Call("SelectReleaseRoute", 1);
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Call("RenderMixAlchemyResult", new List<MusicFileData> { original, beat });
        var remix = Get<MusicFileData>("mixAlchemyResult");
        Assert.NotNull(remix);
        clips.Add(remix.clip);
        Assert.AreNotEqual(original.id, remix.id);
        Assert.IsFalse(remix.hasBeenReleased);
        Call("SaveAlchemyResult");
        Select(remix);
        Assert.IsTrue((bool)Call("CanPublishReleaseMaster", remix));
        Assert.IsTrue((bool)Call("GenerateRelease"));
        Assert.AreEqual(2, Get<int>("releaseCount"));
        Assert.IsTrue(original.hasBeenReleased);
        Assert.IsFalse((bool)Call("CanPublishReleaseMaster", original));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LegacyReleaseMigrationOnlyLocksAConfirmedResult(bool uploadPending)
    {
        var master = File("legacy-result", MusicFileType.FullMix);
        var unrelated = File("different-render", MusicFileType.FullMix);
        unrelated.displayName = master.displayName;
        Select(master); Set("releaseCount", 1); Set("releaseSequenceStartedAt", 0f);
        Set("releaseUploadPending", uploadPending);
        Call("RememberVisibleLegacyRelease");
        Assert.AreEqual(!uploadPending, master.hasBeenReleased);
        Assert.IsFalse(unrelated.hasBeenReleased, "A matching filename is not publication evidence");
    }

    [TestCase("明明写了词，成品里没有人声。")]
    [TestCase("No vocal take. The beat wins by default.")]
    public void FinalCommentInsertionRejectsFalseMissingVocalClaims(string comment)
    {
        var vocal = File("voice", MusicFileType.Vocal); vocal.lyricDraft = Draft;
        Select(Mix("master", vocal));
        var persona = System.Enum.Parse(typeof(ShowMeTheRapDemo).GetNestedType("CommentPersona", BindingFlags.NonPublic), "Casual");
        Call("AddReleaseComment", "@test", persona, comment, false);
        Assert.IsFalse(ReleaseAudienceCommentPolicy.ClaimsNoVocal(Get<List<string>>("liveComments")[0]));
    }

    [TestCase("人声和鼓打架")]
    [TestCase("这段唱得一直靠后")]
    [TestCase("所有东西挤在一起")]
    [TestCase("是不是忘记录音了")]
    public void FinalCommentInsertionRejectsClaimsRequiringMissingElements(
        string comment)
    {
        Select(Mix("beat-only-master", File("beat", MusicFileType.Beat)));
        var persona = System.Enum.Parse(typeof(ShowMeTheRapDemo)
            .GetNestedType("CommentPersona", BindingFlags.NonPublic), "Casual");

        Call("AddReleaseComment", "@test", persona, comment, false);

        var finalText = Get<List<string>>("liveComments")[0];
        Assert.IsFalse(ReleaseAudienceCommentPolicy.RequiresAudibleVocal(
            finalText));
        Assert.IsFalse(
            ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(
                finalText));
        Assert.IsFalse(ReleaseAudienceCommentPolicy
            .ClaimsUnverifiedMissingVocalCause(finalText));
    }
}
