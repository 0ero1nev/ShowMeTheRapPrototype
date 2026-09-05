using NUnit.Framework;

public sealed class ReleaseEconomyScalingTests
{
    [Test]
    public void NewArtistWithLowGradeGetsOnlySmallDiscoveryReach()
    {
        Assert.Less(ReleaseEconomyPolicy.BaseReleasePlays(20, 0, 3), 100);
        Assert.Less(ReleaseEconomyPolicy.BaseReleasePlays(20, 0, 0), 100);
    }

    [Test]
    public void ExistingFansAndQualityExpandTheReleaseFloor()
    {
        Assert.Greater(
            ReleaseEconomyPolicy.BaseReleasePlays(70, 0, 150),
            ReleaseEconomyPolicy.BaseReleasePlays(20, 0, 3));
        Assert.Greater(
            ReleaseEconomyPolicy.BaseReleasePlays(70, 0, 1000),
            ReleaseEconomyPolicy.BaseReleasePlays(70, 0, 150));
    }

    [Test]
    public void ChaosSpikeNeedsAnEstablishedAudience()
    {
        Assert.AreEqual(0f,
            ReleaseEconomyPolicy.ChaosSpikeChance(59, 100f));
        Assert.Greater(
            ReleaseEconomyPolicy.ChaosSpikeChance(1000, 100f), 0f);
        Assert.Greater(
            ReleaseEconomyPolicy.ChaosSpikeChance(1000, 100f),
            ReleaseEconomyPolicy.ChaosSpikeChance(1000, 55f));
    }

    [Test]
    public void MoreFansAndMoreChaosMakeAHotterSpike()
    {
        Assert.Greater(
            ReleaseEconomyPolicy.ChaosSpikeMultiplier(1000, 100f),
            ReleaseEconomyPolicy.ChaosSpikeMultiplier(60, 55f));
    }
}
