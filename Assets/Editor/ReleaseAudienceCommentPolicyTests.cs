using NUnit.Framework;
using System.Linq;

public sealed class ReleaseAudienceCommentPolicyTests
{
    private const string ChineseLyrics =
        "我还是记得你的号码\n" +
        "沿着这个名字我们继续争吵\n" +
        "可故事走到这里我们必须分手\n" +
        "转身离开不再回头";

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
    public void SixSeatPlanHasDistinctPurposesAndRequestedLengthMix()
    {
        var plan = ReleaseAudienceCommentPolicy.BuildPlan(
            6, true, false, 42);

        Assert.That(plan, Has.Count.EqualTo(6));
        Assert.That(plan.Select(slot => slot.purpose).Distinct().Count(),
            Is.EqualTo(6));
        Assert.That(plan.Count(slot =>
                slot.lengthBand == ReleaseAudienceLengthBand.Short),
            Is.EqualTo(3));
        Assert.That(plan.Count(slot =>
                slot.lengthBand == ReleaseAudienceLengthBand.Medium),
            Is.EqualTo(2));
        Assert.That(plan.Count(slot =>
                slot.lengthBand == ReleaseAudienceLengthBand.Long),
            Is.EqualTo(1));
    }

    [Test]
    public void PlanUsesMemeSeatOnlyWhenTheSongActuallyWentViral()
    {
        var ordinary = ReleaseAudienceCommentPolicy.BuildPlan(
            6, true, false, 7);
        var viral = ReleaseAudienceCommentPolicy.BuildPlan(
            6, true, true, 7);

        Assert.That(ordinary.Any(slot =>
            slot.purpose == ReleaseAudienceCommentPurpose.Meme), Is.False);
        Assert.That(ordinary.Any(slot =>
            slot.purpose == ReleaseAudienceCommentPurpose.RandomNonSequitur),
            Is.True);
        Assert.That(viral.Any(slot =>
            slot.purpose == ReleaseAudienceCommentPurpose.Meme), Is.True);
    }

    [Test]
    public void OnlyTheLyricSeatMayReuseTheProvidedLine()
    {
        const string lyrics = "Your key by the door still waits every night";
        const string lyricReaction =
            "That key by the door line actually hurt";

        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.LyricReaction, lyricReaction,
            true, true, lyrics), Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.LoyalFan, lyricReaction,
            true, true, lyrics), Is.False);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.BeatReaction,
            "snare came in like it pays rent here", true, true, lyrics),
            Is.True);
    }

    [Test]
    public void ListenerReactionSeatsMustActuallyServeTheirAssignedPurpose()
    {
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.LoyalFan,
            "Still here. Still supporting. We move.",
            true, false, ""), Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.LoyalFan,
            "the snare sounds wider now",
            true, false, ""), Is.False);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.EmotionalReaction,
            "that actually hurt",
            true, false, ""), Is.True);
        Assert.That(ReleaseAudienceCommentPolicy.IsPurposeCompatible(
            ReleaseAudienceCommentPurpose.PreviousSongComparison,
            "better than the last song",
            true, false, ""), Is.True);
    }

    [TestCase("BRO 😭", ReleaseAudienceLengthBand.Short, true)]
    [TestCase("beat fighting for its life", ReleaseAudienceLengthBand.Short, true)]
    [TestCase("still here and unfortunately still supporting this song", ReleaseAudienceLengthBand.Medium, true)]
    public void EnforcesPlannedLengthBand(string comment,
        ReleaseAudienceLengthBand band, bool english)
    {
        Assert.That(ReleaseAudienceCommentPolicy.FitsLengthBand(
            comment, band, english), Is.True);
    }
}
