using NUnit.Framework;

public sealed class ExperimentalScoringPolicyTests
{
    [TestCase(0f, 0)]
    [TestCase(18f, 6)]
    [TestCase(20f, 7)]
    [TestCase(30f, 10)]
    [TestCase(55.5f, 43)]
    [TestCase(75f, 68)]
    [TestCase(100f, 100)]
    public void ScoreRisesWithMixChaos(float chaos, int expected)
    {
        Assert.AreEqual(expected, ExperimentalScoringPolicy.Score(chaos));
    }

    [Test]
    public void ConventionalBeatAndDryVocalStayWithinTenPoints()
    {
        Assert.LessOrEqual(ExperimentalScoringPolicy.Score(20f), 10);
        Assert.LessOrEqual(ExperimentalScoringPolicy.Score(30f), 10);
    }

    [TestCase(-20f, 0)]
    [TestCase(140f, 100)]
    public void ScoreStaysWithinSettlementRange(float chaos, int expected)
    {
        Assert.AreEqual(expected, ExperimentalScoringPolicy.Score(chaos));
    }
}
