using NUnit.Framework;

public sealed class BossBeatReactionPolicyTests
{
    [Test]
    public void EmptyLoopCannotReceiveAHealthyGrooveReaction()
    {
        Assert.AreEqual(BossBeatFeature.EmptyBeat,
            BossBeatReactionPolicy.AnalyzeLoop(0, 0, 0, 0f, 0f, 0f));
    }

    [Test]
    public void MissingKickBeatsGenericPatternPraise()
    {
        Assert.AreEqual(BossBeatFeature.MissingKick,
            BossBeatReactionPolicy.AnalyzeLoop(0, 2, 8, .21f, 1f, 0f));
    }

    [Test]
    public void MissingSnareBeatsGenericPatternPraise()
    {
        Assert.AreEqual(BossBeatFeature.MissingSnare,
            BossBeatReactionPolicy.AnalyzeLoop(4, 0, 8, .25f, 0f, .25f));
    }

    [Test]
    public void MissingHatBeatsGenericPatternPraise()
    {
        Assert.AreEqual(BossBeatFeature.MissingHat,
            BossBeatReactionPolicy.AnalyzeLoop(4, 2, 0, .13f, 1f, .25f));
    }

    [Test]
    public void TwoAndFourSelectsSpecificBackbeatReaction()
    {
        Assert.AreEqual(BossBeatFeature.StrongBackbeat,
            BossBeatReactionPolicy.AnalyzeLoop(4, 2, 8, .29f, 1f, .25f));
    }

    [Test]
    public void DenseLoopBeatsStylePraise()
    {
        Assert.AreEqual(BossBeatFeature.DenseBeat,
            BossBeatReactionPolicy.AnalyzeLoop(12, 10, 12, .71f, 1f, .25f));
    }

    [Test]
    public void SyncopatedKickGetsItsOwnReactionInsteadOfBalancedPraise()
    {
        Assert.AreEqual(BossBeatFeature.SyncopatedKick,
            BossBeatReactionPolicy.AnalyzeLoop(4, 2, 6, .25f, .5f, .75f));
    }
}
