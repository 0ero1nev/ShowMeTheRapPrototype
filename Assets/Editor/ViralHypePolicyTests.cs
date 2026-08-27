using NUnit.Framework;

public sealed class ViralHypePolicyTests
{
    [Test]
    public void MatchingPerfectHighImpactMomentCanExplodeHype()
    {
        var change = ViralHypePolicy.CalculateChange(82f,
            ViralHypeTiming.Perfect, 94f);
        Assert.GreaterOrEqual(change, 30f);
    }

    [Test]
    public void CorrectIdeaStillLosesHypeWhenExecutionMisses()
    {
        var change = ViralHypePolicy.CalculateChange(82f,
            ViralHypeTiming.Miss, 94f);
        Assert.Less(change, -15f);
    }

    [Test]
    public void UnexpectedPerfectHighImpactChoiceCanStillWin()
    {
        var change = ViralHypePolicy.CalculateChange(28f,
            ViralHypeTiming.Perfect, 88f);
        Assert.Greater(change, 15f);
    }

    [TestCase(0f, ViralHypeBand.Cold)]
    [TestCase(29.9f, ViralHypeBand.Cold)]
    [TestCase(30f, ViralHypeBand.Building)]
    [TestCase(70f, ViralHypeBand.Hot)]
    [TestCase(90f, ViralHypeBand.Viral)]
    public void HypeBandsUseDesignedThresholds(float hype,
        ViralHypeBand expected)
    {
        Assert.AreEqual(expected, ViralHypePolicy.Band(hype));
    }

    [Test]
    public void ColdChatSlowsAndViralChatAccelerates()
    {
        Assert.Greater(ViralHypePolicy.ChatIntervalMultiplier(20f), 1f);
        Assert.Less(ViralHypePolicy.ChatIntervalMultiplier(95f), .5f);
    }

    [Test]
    public void NegativeHypeLosesViewers()
    {
        Assert.Less(ViralHypePolicy.ViewerChange(-12f, 1200), 0);
        Assert.Greater(ViralHypePolicy.ViewerChange(25f, 1200), 0);
    }
}
