using NUnit.Framework;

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
}
