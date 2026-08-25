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

    [TestCase("Kick 给住了。")]
    [TestCase("低频站住了。")]
    [TestCase("Hi-Hat 把速度撑起来了。")]
    [TestCase("鼓和旋律终于能喘口气了。")]
    [TestCase("The kick gives the melody a floor.")]
    public void AiProducerMetaphorsAreRejected(string response)
    {
        Assert.That(BossBeatVoicePolicy.TryFindAiMetaphor(response,
            out var phrase), Is.True);
        Assert.That(phrase, Is.Not.Empty);
    }

    [TestCase("Kick 和 Bass 撞了。移一下。")]
    [TestCase("Snare 准。这个可以留。")]
    [TestCase("Hat 太密。删两个。")]
    public void DirectEngineerCommentsAreAllowed(string response)
    {
        Assert.That(BossBeatVoicePolicy.TryFindAiMetaphor(response,
            out _), Is.False);
    }
}
