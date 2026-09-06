using NUnit.Framework;
using System;
using System.Linq;
using UnityEngine;

public sealed class ReleaseAudienceCommentPolicyTests
{
    private const string ChineseLyrics =
        "我还是记得你的号码\n" +
        "沿着这个名字我们继续争吵\n" +
        "可故事走到这里我们必须分手\n" +
        "转身离开不再回头";

    [Test]
    public void EnglishInternetVoiceUsesSessionLevelShapeAndDecorationQuotas()
    {
        var shapes = new EnglishCommentShape[20];
        var emojiComments = 0;
        var doubleEmojiComments = 0;
        var slangComments = 0;
        for (var index = 0; index < 20; index++)
        {
            var plan = EnglishInternetVoicePolicy.Plan("@busstop.wav",
                ListenerIdentityId.RandomScroller, DiscussionStance.Observes,
                null, index, 91);
            shapes[index] = plan.shape;
            if (plan.emojiCount > 0) emojiComments++;
            if (plan.emojiCount > 1) doubleEmojiComments++;
            if (plan.allowSlang) slangComments++;
        }

        Assert.That(shapes.Count(item => item == EnglishCommentShape.Micro),
            Is.EqualTo(4));
        Assert.That(shapes.Count(item => item == EnglishCommentShape.Fragment),
            Is.EqualTo(6));
        Assert.That(shapes.Count(item => item == EnglishCommentShape.Casual),
            Is.EqualTo(7));
        Assert.That(shapes.Count(item => item == EnglishCommentShape.Developed),
            Is.EqualTo(3));
        Assert.That(slangComments, Is.EqualTo(5));
        Assert.That(emojiComments, Is.EqualTo(6));
        Assert.That(doubleEmojiComments, Is.EqualTo(1));
    }

    [Test]
    public void EnglishFreeListenerRenderingHonorsEveryPlannedShape()
    {
        for (var index = 0; index < 20; index++)
        {
            var plan = EnglishInternetVoicePolicy.Plan("@busstop.wav",
                ListenerIdentityId.RandomScroller, DiscussionStance.Observes,
                null, index, 177);
            string templateId;
            string raw;
            var rendered = EnglishInternetVoicePolicy.RenderFreeListener(
                plan, 177 + index, out templateId, out raw);

            Assert.That(ReleaseAudienceCommentPolicy.FitsLengthBand(rendered,
                EnglishInternetVoicePolicy.LengthBand(plan), true), Is.True,
                $"shape={plan.shape}; text={rendered}");
            Assert.That(ReleaseAudienceCommentPolicy.EmojiCount(rendered),
                Is.EqualTo(plan.emojiCount));
            Assert.That(ReleaseAudienceCommentPolicy.EnglishSlangCount(rendered),
                Is.LessThanOrEqualTo(2));
        }
    }

    [Test]
    public void SameHookTopicSoundsDifferentAcrossEnglishProfiles()
    {
        var topic = new DiscussionTopic
        {
            kind = DiscussionTopicKind.Hook,
            subject = "the hook keeps looping"
        };
        var producerPlan = EnglishInternetVoicePolicy.Plan("@pocketwatcher",
            ListenerIdentityId.Producer, DiscussionStance.Observes, topic,
            3, 31);
        var fanPlan = EnglishInternetVoicePolicy.Plan("@hook_stuck",
            ListenerIdentityId.HookLooper, DiscussionStance.Replays, topic,
            3, 31);
        var skepticPlan = EnglishInternetVoicePolicy.Plan("@skipbutton",
            ListenerIdentityId.Skeptic, DiscussionStance.Disagrees, topic,
            3, 31);
        string templateId;
        string raw;
        var producer = EnglishInternetVoicePolicy.RenderTopic(producerPlan,
            topic, DiscussionStance.Observes, null, 31, out templateId, out raw);
        var fan = EnglishInternetVoicePolicy.RenderTopic(fanPlan, topic,
            DiscussionStance.Replays, null, 31, out templateId, out raw);
        var skeptic = EnglishInternetVoicePolicy.RenderTopic(skepticPlan,
            topic, DiscussionStance.Disagrees, null, 31, out templateId, out raw);

        Assert.That(producer, Is.EqualTo("hook placement is doing a lot here"));
        Assert.That(fan, Is.EqualTo("yeah im replaying that hook"));
        Assert.That(skeptic, Is.EqualTo("ok the hook actually works"));
        Assert.That(new[] { producer, fan, skeptic }.Distinct().Count(),
            Is.EqualTo(3));
    }

    [Test]
    public void ProducerVoiceDoesNotReceiveRandomSlangOrEmoji()
    {
        for (var index = 0; index < 20; index++)
        {
            var plan = EnglishInternetVoicePolicy.Plan("@pocketwatcher",
                ListenerIdentityId.Producer, DiscussionStance.Observes,
                new DiscussionTopic { kind = DiscussionTopicKind.Groove },
                index, 55);
            Assert.That(plan.profile,
                Is.EqualTo(EnglishInternetVoiceProfile.Producer));
            Assert.That(plan.allowSlang, Is.False);
            Assert.That(plan.emojiCount, Is.Zero);
        }
    }

    [Test]
    public void SocialAgreementIsPlannedAsAListenerBehaviorNotANewFact()
    {
        var plan = EnglishInternetVoicePolicy.Plan("@busstop.wav",
            ListenerIdentityId.RandomScroller, DiscussionStance.Observes,
            null, 8, 21);
        string templateId;
        string raw;
        var rendered = EnglishInternetVoicePolicy.RenderFreeListener(plan,
            21, out templateId, out raw);

        Assert.That(plan.socialAgreement, Is.True);
        Assert.That(plan.intent,
            Is.EqualTo(EnglishExpressionIntent.SocialAgreement));
        Assert.That(templateId, Does.StartWith("english_social_agreement_"));
        Assert.That(rendered, Does.Not.Contain("hook"));
        Assert.That(rendered, Does.Not.Contain("drum"));
        Assert.That(rendered, Does.Not.Contain("vocal"));
    }

    [Test]
    public void EnglishTimestampCanOnlyComeFromTheGroundedMoment()
    {
        var topic = new DiscussionTopic
        {
            kind = DiscussionTopicKind.Hook,
            subject = "the hook lands",
            memorableMoment = new AudienceMemorableMoment
                { timestamp = "0:11", description = "hook enters" }
        };
        var plan = EnglishInternetVoicePolicy.Plan("@hook_stuck",
            ListenerIdentityId.HookLooper, DiscussionStance.Replays, topic,
            0, 18);
        string templateId;
        string raw;
        var rendered = EnglishInternetVoicePolicy.RenderTopic(plan, topic,
            DiscussionStance.Replays, null, 18, out templateId, out raw);

        Assert.That(rendered, Does.Contain("0:11"));
        Assert.That(ReleaseAudienceCommentPolicy.UsesOnlyTrustedTimestamp(
            rendered, "0:11"), Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.UsesOnlyTrustedTimestamp(
            "wait 0:09???", "0:11"), Is.False);
        Assert.That(ReleaseAudienceCommentPolicy.UsesOnlyTrustedTimestamp(
            "wait 0:09???", ""), Is.False);
    }

    [TestCase("music 2", true)]
    [TestCase("song 14", true)]
    [TestCase("wait 0:11???", false)]
    [TestCase("third listen already", false)]
    public void DetectsMeaninglessEnglishNounNumberPairs(string comment,
        bool expected)
    {
        Assert.That(ReleaseAudienceCommentPolicy
            .LooksLikeMeaninglessEnglishNounNumber(comment), Is.EqualTo(expected));
    }

    [TestCase("i like this one")]
    [TestCase("interesting")]
    [TestCase("this is pretty good")]
    [TestCase("yeah not for me")]
    public void DetectsHighGenericnessEnglishComments(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish(
            comment), Is.True);
    }

    [TestCase("0:11 got me 😭")]
    [TestCase("the 808 is doing too much")]
    [TestCase("went back for that last line")]
    [TestCase("why is the vocal so far back")]
    public void KeepsGroundedOrBehavioralEnglishOutOfTheGenericBucket(
        string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsHighGenericnessEnglish(
            comment), Is.False);
    }

    [Test]
    public void EnglishMicroLengthAllowsAnEmojiOnlyReaction()
    {
        Assert.That(ReleaseAudienceCommentPolicy.FitsLengthBand("😭😭",
            ReleaseAudienceLengthBand.Micro, true), Is.True);
    }

    [Test]
    public void SlangLimitCountsRepeatedTokensNotOnlyDistinctTokens()
    {
        Assert.That(ReleaseAudienceCommentPolicy.EnglishSlangCount(
            "bro bro bro"), Is.EqualTo(3));
    }

    [TestCase("what key is this")]
    [TestCase("BRO")]
    [TestCase("autotune fighting for its life")]
    public void DetectsEnglishOnlyCommentsBeforeTheyReachTheChineseFeed(
        string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsLikelyEnglishOnly(comment),
            Is.True);
    }

    [TestCase("这是什么调")]
    [TestCase("他跟 Beat 认识吗")]
    [TestCase("808????")]
    [TestCase("😭😭😭")]
    public void KeepsChineseAndLanguageNeutralReactions(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsLikelyEnglishOnly(comment),
            Is.False);
    }

    [TestCase("@dayone_dre", "我看到你在后台哭了，因为你还记得他的号码，爷爷的名字。")]
    [TestCase("@basementangel", "对不起，我在想我和他分手了，不过我还在用他的号码，我们继续争执，故事走到这里，我必须离开。")]
    [TestCase("@scrollingpast", "我刚听到他说我们继续争吵，那是他离开的信号，不过前面的歌词还说要继续。")]
    [TestCase("@808archive", "这是你最喜欢的旋律，KICK位置留给我们回答吧，不过这句人声没能接上。")]
    public void RejectsTheHallucinatedCommentsSeenInTheReleaseThread(
        string author, string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            author, comment, false, true, ChineseLyrics, false), Is.False);
    }

    [Test]
    public void AcceptsAShortReactionGroundedInOneLyricLine()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@dayone_dre", "号码还记得，这首倒是先发出来了。",
            false, true, ChineseLyrics, false), Is.True);
    }

    [TestCase("还是比这首狠")]
    [TestCase("依然比这首更炸")]
    public void RejectsComparisonsThatNeverNameTheOtherSong(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@basementangel", comment,
            false, true, ChineseLyrics, false), Is.False);
    }

    [Test]
    public void AcceptsAComparisonThatNamesBothSongs()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@basementangel", "上一首还是比这首狠",
            false, true, ChineseLyrics, false), Is.True);
    }

    [Test]
    public void AcceptsAProducerWhoOnlyDiscussesTheBeat()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@808archive", "Kick给Snare留了位置，这次鼓终于不堵门了。",
            false, true, ChineseLyrics, false), Is.True);
    }

    [Test]
    public void RejectsACommentThatMergesTwoLyricLines()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@basementkid", "号码还没删，故事却已经走到这里了。",
            false, true, ChineseLyrics, false), Is.False);
    }

    [Test]
    public void RejectsAnUngroundedFamilyMember()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@dayone_dre", "爷爷听完都记住了这个号码。",
            false, true, ChineseLyrics, false), Is.False);
    }

    [TestCase(false, "我没去过这个地下室，听完居然有点怀念。", "今天路过街口")]
    [TestCase(true, "Never saw this basement, but the track made me miss it.", "walking home today")]
    public void FeatRejectsBasementNarrativeUnlessLyricsActuallyContainIt(
        bool english, string comment, string lyricsWithoutBasement)
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@scrollingpast", comment, english, true,
            lyricsWithoutBasement, true), Is.False);
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@scrollingpast", comment, english, true,
            english ? "I came out of the basement" : "我从地下室走出来",
            true), Is.True);
    }

    [Test]
    public void RejectsMultipleSentencesEvenWhenTheFormatIsValid()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@busstop.wav", "这句还行。后面又开始解释。",
            false, true, ChineseLyrics, false), Is.False);
    }

    [Test]
    public void EnglishSpecialistMustStayInLane()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@pocketwatcher", "The melody works, but the delivery missed the pocket.",
            true, true, "I still know your number", false), Is.False);
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@pocketwatcher", "The delivery rushed the pocket and never sat down.",
            true, true, "I still know your number", false), Is.True);
    }

    [TestCase("the required phrase never reaches the recording")]
    [TestCase("this points toward the brief")]
    [TestCase("keyword hit but the score is low")]
    [TestCase("the player completed the assignment")]
    [TestCase("this game mission failed")]
    [TestCase("目标任务没有命中关键词")]
    [TestCase("主题匹配不足，所以评分很低")]
    [TestCase("玩家没完成关卡任务")]
    public void RejectsInternalGameVocabulary(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.ContainsSystemLanguage(comment),
            Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsAcceptable(
            "@busstop.wav", comment, !comment.Contains("中"), true,
            ChineseLyrics, false), Is.False);
    }

    [Test]
    public void SixCommentsCapOneTopicAtThreeAndFillWithFreeListeners()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                story = 96,
                emotion = 90,
                vocalPresence = 70,
                flow = 60,
                pitchVariation = 50,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "这里还活，我们还没走完", "这首歌在写仍然没有放弃。", true);
        var plan = DiscussionTopicPolicy.Plan(6, profile, 42);

        Assert.That(plan, Has.Count.EqualTo(6));
        Assert.That(plan.Count(slot => slot.topic?.id == "lyric_line"),
            Is.EqualTo(3));
        Assert.That(plan.Count(slot => slot.freeListenerReaction),
            Is.EqualTo(3));
        Assert.That(plan.Where(slot => !slot.freeListenerReaction)
            .All(slot => slot.observation != null), Is.True);
        Assert.That(plan.Where(slot => !slot.freeListenerReaction)
            .Select(slot => slot.observation.id).Distinct().Count(),
            Is.EqualTo(3));
        Assert.That(profile.MainTopic.triggerType, Is.EqualTo("memorable_lyric"));
        Assert.That(profile.MainTopic.targetGene, Is.Not.Empty);
        Assert.That(profile.MainTopic.importance, Is.InRange(0f, 1f));
        Assert.That(profile.MainTopic.controversy, Is.InRange(0f, 1f));
        Assert.That(profile.MainTopic.availablePerspectives, Is.Not.Empty);
    }

    [Test]
    public void OneStrongTopicCannotFillTwelveCommentsWithOpinions()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                story = 98, emotion = 92, vocalPresence = 72,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "这里还活，我们就还会往前走", "整段都在写没有放弃。", true);
        var plan = DiscussionTopicPolicy.Plan(12, profile, 73);

        Assert.That(profile.topics, Has.Count.EqualTo(1));
        Assert.That(plan, Has.Count.EqualTo(12));
        Assert.That(plan.Count(slot => !slot.freeListenerReaction),
            Is.EqualTo(5));
        Assert.That(plan.Count(slot => slot.freeListenerReaction),
            Is.EqualTo(7));
        Assert.That(plan.Where(slot => !slot.freeListenerReaction)
            .Select(slot => slot.observation.id).Distinct().Count(),
            Is.EqualTo(5));
    }

    [TestCase(6, 3)]
    [TestCase(7, 4)]
    [TestCase(8, 4)]
    [TestCase(9, 5)]
    [TestCase(12, 5)]
    public void TopicCapAndLowInformationShareAreEnforced(
        int commentCount, int topicCap)
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 96, chaos = 92, vocalPresence = 68,
                presenceEvidenceProvided = true,
                hasAudibleVocal = true, hasBeat = true,
                audibleBeatElementCount = 1
            });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        profile.topics = profile.topics.Take(1).ToList();

        var plan = DiscussionTopicPolicy.Plan(commentCount, profile, 17);

        Assert.That(plan, Has.Count.EqualTo(commentCount));
        Assert.That(plan.Count(item => !item.freeListenerReaction),
            Is.LessThanOrEqualTo(topicCap));
        Assert.That(plan.Count(item => item.freeListenerReaction),
            Is.GreaterThanOrEqualTo((int)Math.Ceiling(commentCount * .4f)));
        Assert.That(plan.Where(item => item.freeListenerReaction).All(item =>
            item.topic == null && string.IsNullOrWhiteSpace(item.topicId) &&
            item.observation == null), Is.True);
    }

    [Test]
    public void TopicAllowsAtMostOneMetaphorAndOneProfessionalAnalysis()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 96, chaos = 92, vocalPresence = 68,
                presenceEvidenceProvided = true,
                hasAudibleVocal = true, hasBeat = true,
                audibleBeatElementCount = 1
            });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        profile.topics = profile.topics.Take(1).ToList();

        var plan = DiscussionTopicPolicy.Plan(12, profile, 3)
            .Where(item => !item.freeListenerReaction).ToList();

        Assert.That(plan.Count(item => item.metaphorAllowed),
            Is.LessThanOrEqualTo(1));
        Assert.That(plan.Count(item => item.reactionType ==
            ReactionType.Analytical), Is.LessThanOrEqualTo(1));
        Assert.That(plan.Count(item =>
            ReleaseAudienceCommentPolicy.LooksLikeObviousMetaphor(
                item.observation?.observation, false)), Is.LessThanOrEqualTo(1));
        Assert.That(plan.Where(item => !item.metaphorAllowed).All(item =>
            !ReleaseAudienceCommentPolicy.LooksLikeObviousMetaphor(
                item.observation?.observation, false)), Is.True);
    }

    [Test]
    public void HumanObservationsContainFactsWithoutStancePrefixes()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 96, chaos = 92, vocalPresence = 68,
                presenceEvidenceProvided = true,
                hasAudibleVocal = true, hasBeat = true,
                audibleBeatElementCount = 1
            });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        var forbidden = new[]
            { "我觉得", "感觉", "第二遍", "是不是", "我反而" };

        foreach (var observation in profile.topics.SelectMany(topic =>
                     topic.observations))
            Assert.That(forbidden.Any(marker =>
                    observation.observation.Contains(marker)), Is.False,
                observation.observation);
    }

    [TestCase("第二遍才听出来 第二遍才发现空间不够")]
    [TestCase("回去再听才发现 第二遍还是太挤")]
    public void RepeatedReplayPrefixesAreRejected(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.HasRepeatedStancePrefix(
            comment, false), Is.True);
    }

    [Test]
    public void FreeListenerReactionsContainNoTopicOrProductionClaim()
    {
        var banned = new[]
            { "mix", "混音", "轨", "层", "低频", "人声", "鼓", "压缩", "gene" };
        for (var seed = 0; seed < 12; seed++)
        {
            string templateId;
            var text = FreeListenerReactionPolicy.Pick(false, seed,
                out templateId);
            Assert.That(templateId, Does.StartWith("free_listener_"));
            Assert.That(banned.Any(term => text.IndexOf(term,
                StringComparison.OrdinalIgnoreCase) >= 0), Is.False, text);
        }
    }

    [Test]
    public void NoValidTopicProducesOnlyFreeListenerReactions()
    {
        var profile = new DiscussionProfile();

        var plan = DiscussionTopicPolicy.Plan(6, profile, 31);

        Assert.That(plan, Has.Count.EqualTo(6));
        Assert.That(plan.All(item => item.freeListenerReaction), Is.True);
        Assert.That(plan.All(item => item.topic == null &&
            string.IsNullOrWhiteSpace(item.topicId) &&
            item.observation == null), Is.True);
    }

    [Test]
    public void DiscussionProfileDoesNotInventAnUnremarkableBeatTopic()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                story = 94,
                emotion = 86,
                bass = 48,
                groove = 51,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "这里还活，我们就还会往前走", "这首歌在写没有放弃。", true);

        Assert.That(profile.topics, Has.Count.InRange(1, 4));
        Assert.That(profile.topics.Any(topic =>
            topic.kind == DiscussionTopicKind.BassImpact ||
            topic.kind == DiscussionTopicKind.Groove), Is.False);
    }

    [Test]
    public void RealLyricsDoNotForceALyricTopicWhenAnotherGeneOwnsAttention()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                story = 55, emotion = 54, bass = 97,
                vocalPresence = 70, flow = 60,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "我今天照常出门", "存在真实演唱歌词。", true);

        Assert.That(profile.topics.Any(topic =>
            topic.kind == DiscussionTopicKind.LyricLine ||
            topic.kind == DiscussionTopicKind.LyricMeaning), Is.False);
        Assert.That(profile.MainTopic.kind,
            Is.EqualTo(DiscussionTopicKind.BassImpact));
    }

    [Test]
    public void DnaPerceptionPromotesTheMostNoticeableSubjects()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                emotion = 96,
                story = 34,
                bass = 94,
                vocalPresence = 38,
                flow = 61,
                catchy = 55,
                groove = 50,
                lyricEvidenceAllowed = true
            });

        Assert.That(perception.signatureTraits, Has.Count.EqualTo(3));
        Assert.That(perception.reactions, Is.Not.Empty);
        Assert.That(perception.noticeableElements, Is.Not.Empty);
        Assert.That(perception.discussionPotential, Is.GreaterThan(0));
        Assert.That(perception.Has(AudienceTraitId.RawEmotion), Is.True);
        Assert.That(perception.Has(AudienceTraitId.VocalBuriedByBass), Is.True);
        Assert.That(perception.PublicFacts().All(fact =>
            !ReleaseAudienceCommentPolicy.ContainsSystemLanguage(fact)), Is.True);
    }

    [Test]
    public void StrongestTopicReceivesSeveralDifferentPerspectives()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                bass = 96,
                vocalPresence = 35,
                flow = 91,
                emotion = 52,
                story = 58,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "这里还活，我们就还会往前走", "这首歌在写没有放弃。", true);
        var plan = DiscussionTopicPolicy.Plan(8, profile, 42);
        var mainTopicPlans = plan.Where(slot =>
            slot.topic == profile.MainTopic && !slot.casualAside).ToList();

        Assert.That(plan, Has.Count.EqualTo(8));
        Assert.That(mainTopicPlans, Has.Count.InRange(1, 4));
        Assert.That(plan.Count(item => item.freeListenerReaction),
            Is.GreaterThanOrEqualTo(4));
        Assert.That(plan.All(item => (item.freeListenerReaction ||
            !string.IsNullOrWhiteSpace(item.topicId)) &&
            !string.IsNullOrWhiteSpace(item.personality) &&
            !string.IsNullOrWhiteSpace(item.style)), Is.True);
    }

    [Test]
    public void TenCommentsUseMainSecondaryAndPassingReactionAllocation()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                bass = 96, chaos = 91, vocalPresence = 68,
                pitchVariation = 88, flow = 58
            });
        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        var plan = DiscussionTopicPolicy.Plan(10, profile, 23);

        Assert.That(plan, Has.Count.EqualTo(10));
        Assert.That(plan.Count(item => item.topic == profile.topics[0] &&
            !item.casualAside), Is.InRange(1, 5));
        Assert.That(plan.Count(item => item.topic == profile.topics[1] &&
            !item.casualAside), Is.InRange(1, 5));
        Assert.That(plan.Where(item => !item.freeListenerReaction)
            .GroupBy(item => item.topicId).All(group => group.Count() <= 5),
            Is.True);
        Assert.That(plan.Count(item => item.freeListenerReaction),
            Is.GreaterThanOrEqualTo(4));
    }

    [Test]
    public void CommentersPreferBothGenesAndReactionMotivations()
    {
        Assert.That(CommenterPreferencePolicy.ReactionAffinity(
            "@808archive", ReactionType.Analytical), Is.GreaterThan(0));
        Assert.That(CommenterPreferencePolicy.ReactionAffinity(
            "@basementangel", ReactionType.Defensive), Is.GreaterThan(0));
        Assert.That(CommenterPreferencePolicy.ReactionAffinity(
            "@scrollingpast", ReactionType.Funny), Is.GreaterThan(0));
    }

    [Test]
    public void StoryLedSongTurnsEmotionIntoALyricPerspective()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                story = 94,
                emotion = 82,
                vocalPresence = 75,
                flow = 60,
                pitchVariation = 50,
                lyricEvidenceAllowed = true
            });
        var profile = DiscussionTopicPolicy.Build(perception,
            "这里还活，我们就还会往前走", "这首歌在写没有放弃。", true);
        var plan = DiscussionTopicPolicy.Plan(6, profile, 9);

        Assert.That(profile.topics.Any(topic =>
            topic.kind == DiscussionTopicKind.Emotion), Is.False);
        Assert.That(plan.Count(slot => slot.topic?.kind ==
            DiscussionTopicKind.LyricLine), Is.GreaterThanOrEqualTo(3));
    }

    [Test]
    public void PerceptionProvidesFacetsAndAnHonestUntimedMoment()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                bass = 95,
                groove = 88,
                vocalPresence = 70
            });

        Assert.That(perception.music.impressions, Is.Not.Empty);
        Assert.That(perception.memorableMoments, Has.Count.EqualTo(1));
        Assert.That(perception.memorableMoments[0].timestamp, Is.Empty);
        Assert.That(perception.memorableMoments[0].description, Is.Not.Empty);
    }

    [Test]
    public void ExplicitMomentTimeIsTheOnlySourceOfAForumTimestamp()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                samplePresence = 96,
                explicitMomentSeconds = 18f,
                explicitMomentElement = "hook进入"
            });

        Assert.That(perception.memorableMoments[0].timestamp,
            Is.EqualTo("0:18"));
    }

    [Test]
    public void SpecialistPreferencesFollowGenesAndRespectIgnoredAreas()
    {
        Assert.That(CommenterPreferencePolicy.Affinity(
            "@barcounter_16", "lyrics.rhyme"), Is.GreaterThan(0));
        Assert.That(CommenterPreferencePolicy.Affinity(
            "@barcounter_16", "mix.808"), Is.LessThan(0));
        Assert.That(CommenterPreferencePolicy.Affinity(
            "@808archive", "beat.808.bass"), Is.GreaterThan(0));
        Assert.That(CommenterPreferencePolicy.Affinity(
            "@pocketwatcher", "performance.flow"), Is.GreaterThan(0));
        Assert.That(CommenterPreferencePolicy.IdentityFor(
            "@basementkid", ListenerIdentityId.RandomScroller),
            Is.EqualTo(ListenerIdentityId.LyricResonator));
        Assert.That(CommenterPreferencePolicy.IdentityFor(
            "@scrollingpast", ListenerIdentityId.LyricResonator),
            Is.EqualTo(ListenerIdentityId.RandomScroller));
    }

    [Test]
    public void ReactionTemplatesAreShortCommunityResponses()
    {
        foreach (AudienceReactionType reaction in System.Enum.GetValues(
                     typeof(AudienceReactionType)))
        {
            var line = AudienceReactionTemplateLibrary.Pick(
                reaction, false, (int)reaction);
            Assert.That(line, Is.Not.Empty);
            Assert.That(line.Length, Is.LessThanOrEqualTo(24));
            Assert.That(ReleaseAudienceCommentPolicy.ContainsSystemLanguage(line),
                Is.False);
            var tagged = AudienceReactionTemplateLibrary.Templates(false)
                .Single(template => template.reaction == reaction);
            Assert.That(tagged.triggerGenes, Is.Not.Empty);
            Assert.That(System.Enum.IsDefined(typeof(ListenerIdentityId),
                tagged.identity), Is.True);
        }
    }

    [Test]
    public void NewPurposesValidateReactionInsteadOfReviewLanguage()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.MemorableMoment,
            "副歌一进来真的抓住我了", false, true, "这里还活着"),
            Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.CommunityInteraction,
            "我一个人觉得那一下有点东西吗？", false, true, "这里还活着"),
            Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.ProductionInsight,
            "低频处理其实挺大胆", false, true, "这里还活着"),
            Is.True);
    }

    [Test]
    public void DiscussionSkeletonCsvParsesAllBilingualSpeechFrames()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/discussion_comment_skeletons");
        Assert.That(asset, Is.Not.Null);
        var presets = DiscussionCommentSkeletonPolicy.Parse(asset.text);

        Assert.That(presets, Has.Count.EqualTo(50));
        Assert.That(presets.All(item =>
            !string.IsNullOrWhiteSpace(item.zh) &&
            !string.IsNullOrWhiteSpace(item.en) &&
            !string.IsNullOrWhiteSpace(item.reaction) &&
            !string.IsNullOrWhiteSpace(item.trigger)), Is.True);
        Assert.That(presets.All(item =>
            !HasLegacyFactPlaceholder(item.zh) &&
            !HasLegacyFactPlaceholder(item.en)), Is.True);
        Assert.That(presets.Single(item => item.id == "001").zh,
            Does.Contain("{personalReaction}"));
    }

    [Test]
    public void SkeletonRendersHumanObservationWithoutAppendingTopicFacts()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/discussion_comment_skeletons");
        var skeletons = DiscussionCommentSkeletonPolicy.Parse(asset.text);
        var observation = new HumanObservation
        {
            id = "lyric_line:003",
            observation = "唱到这里时注意力被拉过去"
        };
        var plan = new CommentReaction
        {
            topic = new DiscussionTopic
            {
                kind = DiscussionTopicKind.LyricLine,
                triggerType = "memorable_lyric",
                subject = "这里还活，我们就还会往前走",
                evidence = "实际演唱确认存在这句",
                personalExpression = "听到这里我突然不想划走了"
            },
            perspective = DiscussionStance.Resonates,
            reactionType = ReactionType.Nostalgic,
            identity = ListenerIdentityId.LyricResonator,
            observation = observation
        };

        var rendered = DiscussionCommentSkeletonPolicy.Render(
            skeletons, plan, false, 17);

        Assert.That(rendered, Is.EqualTo(
            plan.topic.personalExpression));
        StringAssert.DoesNotContain(plan.topic.subject, rendered);
        StringAssert.DoesNotContain(plan.topic.evidence, rendered);
    }

    [Test]
    public void ExactTriggerOutranksAnOtherwiseGenericSkeleton()
    {
        var plan = new CommentReaction
        {
            topic = new DiscussionTopic
            {
                kind = DiscussionTopicKind.MixCollision,
                triggerType = "mix_collision"
            },
            perspective = DiscussionStance.Questions,
            reactionType = ReactionType.Confused,
            identity = ListenerIdentityId.RandomScroller,
            observation = new HumanObservation
                { observation = "几层声音一起进来" }
        };
        var skeletons = new[]
        {
            new DiscussionCommentSkeleton
            {
                id = "generic", topicKind = "mixcollision",
                perspective = "questions", reaction = "confused",
                identity = "randomscroller", trigger = "any",
                zh = "泛化 {observation}", en = "generic {observation}"
            },
            new DiscussionCommentSkeleton
            {
                id = "triggered", topicKind = "mixcollision",
                perspective = "questions", reaction = "any",
                identity = "any", trigger = "mix_collision",
                zh = "命中 {observation}", en = "matched {observation}"
            }
        };

        string templateId;
        string rawTemplate;
        var rendered = DiscussionCommentSkeletonPolicy.Render(
            skeletons, plan, false, 1, out templateId, out rawTemplate);

        Assert.That(templateId, Is.EqualTo("triggered"));
        Assert.That(rawTemplate, Is.EqualTo("命中 {observation}"));
        Assert.That(rendered, Is.EqualTo("命中 几层声音一起进来"));
    }

    private static bool HasLegacyFactPlaceholder(string template) =>
        template.Contains("{subject}") || template.Contains("{detail}") ||
        template.Contains("{lyric}") || template.Contains("{moment}") ||
        template.Contains("{interpretation}") || template.Contains("{context}");

    [Test]
    public void EmptyVocalRecordingCannotBecomeAVocalOrCollisionTrait()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                flow = 0,
                pitchVariation = 96,
                vocalPresence = 0,
                compression = 96,
                chaos = 82,
                bass = 88,
                presenceEvidenceProvided = true,
                hasAudibleVocal = false,
                hasBeat = true,
                audibleBeatElementCount = 1
            });

        Assert.That(perception.Has(AudienceTraitId.BeatOnly), Is.True);
        Assert.That(perception.Has(AudienceTraitId.SparseArrangement), Is.True);
        Assert.That(perception.Has(AudienceTraitId.HeavyBass), Is.True);
        Assert.That(perception.Has(AudienceTraitId.VocalBuriedByBass), Is.False);
        Assert.That(perception.Has(AudienceTraitId.LooseFlow), Is.False);
        Assert.That(perception.Has(AudienceTraitId.ComplexFlow), Is.False);
        Assert.That(perception.Has(AudienceTraitId.StrangeVocal), Is.False);
        Assert.That(perception.Has(AudienceTraitId.RawEmotion), Is.False);
        Assert.That(perception.Has(AudienceTraitId.OvercompressedMix), Is.False);
        Assert.That(perception.Has(AudienceTraitId.ChaoticMix), Is.False);
        Assert.That(perception.memorableMoments, Is.Empty);
        Assert.That(perception.PublicFacts().Any(fact =>
            ReleaseAudienceCommentPolicy.RequiresAudibleVocal(fact) ||
            ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(fact)),
            Is.False);

        var profile = DiscussionTopicPolicy.Build(perception, "", "", false);
        Assert.That(profile.topics.Any(topic =>
            topic.kind == DiscussionTopicKind.MixCollision ||
            topic.kind == DiscussionTopicKind.VocalMoment ||
            topic.kind == DiscussionTopicKind.StrangeSound), Is.False);
        Assert.That(profile.topics.Any(topic =>
            topic.kind == DiscussionTopicKind.MissingVocal), Is.True);
        Assert.That(profile.topics.SelectMany(topic => topic.observations)
            .Any(observation =>
                ReleaseAudienceCommentPolicy.RequiresAudibleVocal(
                    observation.observation) ||
                ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(
                    observation.observation)), Is.False);
    }

    [Test]
    public void BeatOnlyMixCollisionRequiresConfirmedInternalLayers()
    {
        var singleLayer = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 96, chaos = 92,
                presenceEvidenceProvided = true,
                hasAudibleVocal = false, hasBeat = true,
                audibleBeatElementCount = 1
            });
        var layeredBeat = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 96, chaos = 92,
                presenceEvidenceProvided = true,
                hasAudibleVocal = false, hasBeat = true,
                audibleBeatElementCount = 2
            });

        Assert.That(singleLayer.Has(AudienceTraitId.OvercompressedMix), Is.False);
        Assert.That(singleLayer.Has(AudienceTraitId.ChaoticMix), Is.False);
        Assert.That(layeredBeat.Has(AudienceTraitId.OvercompressedMix) ||
            layeredBeat.Has(AudienceTraitId.ChaoticMix), Is.True);
        var profile = DiscussionTopicPolicy.Build(layeredBeat, "", "", false);
        Assert.That(profile.topics.Where(topic =>
            topic.kind == DiscussionTopicKind.MixCollision)
            .SelectMany(topic => topic.observations)
            .Any(observation =>
                ReleaseAudienceCommentPolicy.RequiresAudibleVocal(
                    observation.observation)), Is.False);
    }

    [Test]
    public void VocalPresenceMustReachTheAudibleThreshold()
    {
        var belowThreshold = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                bass = 96, emotion = 94, flow = 90,
                pitchVariation = 92, compression = 94, chaos = 90,
                vocalPresence =
                    AudiencePerceptionPolicy.MinimumAudibleVocalPresence - 1f,
                presenceEvidenceProvided = true,
                hasAudibleVocal = true, hasBeat = true,
                audibleBeatElementCount = 1
            });
        var audible = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                bass = 96, vocalPresence =
                    AudiencePerceptionPolicy.MinimumAudibleVocalPresence,
                presenceEvidenceProvided = true,
                hasAudibleVocal = true, hasBeat = true,
                audibleBeatElementCount = 1
            });

        Assert.That(belowThreshold.hasAudibleVocal, Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.RawEmotion), Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.ComplexFlow), Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.StrangeVocal), Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.VocalBuriedByBass),
            Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.OvercompressedMix),
            Is.False);
        Assert.That(belowThreshold.Has(AudienceTraitId.ChaoticMix), Is.False);
        Assert.That(audible.hasAudibleVocal, Is.True);
        Assert.That(audible.Has(AudienceTraitId.VocalBuriedByBass), Is.True);
    }

    [TestCase("人声被盖住了")]
    [TestCase("人声和鼓打架")]
    [TestCase("这段唱得太靠后")]
    [TestCase("the delivery keeps falling behind")]
    [TestCase("the vocal has no room")]
    public void VocalClaimsRequireAudibleVocalEvidence(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.RequiresAudibleVocal(comment),
            Is.True);
    }

    [TestCase("几层声音都在抢空间")]
    [TestCase("所有东西挤在一起")]
    [TestCase("every layer is fighting for space")]
    public void LayerCollisionClaimsRequireMultipleAudibleElements(
        string comment)
    {
        Assert.That(
            ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(comment),
            Is.True);
    }

    [TestCase("这版人声几乎没听见")]
    [TestCase("伴奏一直在 人声没怎么进来")]
    [TestCase("中间空得很明显")]
    public void MissingVocalFactsDoNotPretendToKnowTheCause(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy.RequiresAudibleVocal(comment),
            Is.False);
        Assert.That(
            ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(comment),
            Is.False);
    }

    [Test]
    public void RecordingWithoutBeatOrVocalBecomesEmptyRecording()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput
            {
                compression = 99, chaos = 99, vocalPresence = 0,
                presenceEvidenceProvided = true,
                hasAudibleVocal = false, hasBeat = false,
                audibleBeatElementCount = 0
            });

        Assert.That(perception.Has(AudienceTraitId.EmptyRecording), Is.True);
        Assert.That(perception.Has(AudienceTraitId.BeatOnly), Is.False);
        Assert.That(perception.Has(AudienceTraitId.HeavyBass), Is.False);
        Assert.That(perception.Has(AudienceTraitId.OvercompressedMix), Is.False);
        Assert.That(perception.Has(AudienceTraitId.ChaoticMix), Is.False);
        Assert.That(perception.memorableMoments, Is.Empty);
    }

    [TestCase("是不是忘记录音了")]
    [TestCase("麦克风坏了吧")]
    [TestCase("maybe the mic wasn't on")]
    public void MissingVocalCauseSpeculationIsRejected(string comment)
    {
        Assert.That(ReleaseAudienceCommentPolicy
            .ClaimsUnverifiedMissingVocalCause(comment), Is.True);
    }

    [Test]
    public void DistinctiveSampleBecomesASurprisedListenerTopic()
    {
        var perception = AudiencePerceptionPolicy.Build(
            new AudiencePerceptionInput { samplePresence = 94 });
        var trait = perception.traits.Single(item =>
            item.id == AudienceTraitId.DistinctiveSample);

        Assert.That(trait.reaction, Is.EqualTo(AudienceReactionType.Surprised));
        Assert.That(trait.purpose,
            Is.EqualTo(ReleaseAudienceCommentPurpose.WeirdSoundReaction));
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            trait.purpose, "开头那个Sample直接抓住我了", false,
            false, ""), Is.True);
    }

    [Test]
    public void LyricReactionDoesNotCutAShortChineseSentenceAtFourCharacters()
    {
        Assert.That(AudiencePerceptionPolicy.ChineseLyricReactionExcerpt(
            "这里还活着"), Is.EqualTo("这里还活着"));
        var longExcerpt = AudiencePerceptionPolicy.ChineseLyricReactionExcerpt(
            "这是一句明显超过评论引用预算而且还在继续延伸很久很久的完整唱词");
        Assert.That(longExcerpt, Does.EndWith("…"));
        Assert.That(longExcerpt.Length, Is.LessThanOrEqualTo(29));
    }

    [TestCase("BRO 😭", ReleaseAudienceLengthBand.Micro, true)]
    [TestCase("beat fighting for its life", ReleaseAudienceLengthBand.Short, true)]
    [TestCase("still here and unfortunately still supporting this song", ReleaseAudienceLengthBand.Medium, true)]
    public void EnforcesPlannedLengthBand(string comment,
        ReleaseAudienceLengthBand band, bool english)
    {
        Assert.That(ReleaseAudienceCommentPolicy.FitsLengthBand(
            comment, band, english), Is.True);
    }
}
