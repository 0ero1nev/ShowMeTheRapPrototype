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

    [Test]
    public void NormalSongKeepsTheOriginalExperimentalScore()
    {
        Assert.AreEqual(ExperimentalScoringPolicy.Score(55.5f),
            ExperimentalScoringPolicy.Score(55.5f, 0));
    }

    [Test]
    public void AlteredSongExperimentalScoreRisesWithDose()
    {
        const float chaos = 20f;
        var previous = ExperimentalScoringPolicy.Score(chaos, 0);
        for (var dose = 1; dose <= 4; dose++)
        {
            var score = ExperimentalScoringPolicy.Score(chaos, dose);
            Assert.AreEqual(previous +
                ExperimentalScoringPolicy.AlteredBonusPerDose, score);
            previous = score;
        }
    }

    [Test]
    public void AlteredBonusCannotPushExperimentalScorePastOneHundred()
    {
        Assert.AreEqual(100, ExperimentalScoringPolicy.Score(100f, 4));
        Assert.AreEqual(100, ExperimentalScoringPolicy.Score(75f, 4));
    }

    [Test]
    public void OrdinaryBeatAndVocalDoNotBecomeExperimentalFromInheritedChaos()
    {
        Assert.AreEqual(10, ExperimentalScoringPolicy.ScoreRelease(
            69f, 0, 2, false, 0f));
    }

    [Test]
    public void BrokenVoiceFxAddsOnlyItsExplicitChaosToAConventionalPair()
    {
        var score = ExperimentalScoringPolicy.ScoreRelease(
            69f, 0, 2, false, 9.43f);

        Assert.That(score, Is.InRange(21, 23));
    }

    [Test]
    public void InsertedSfxAndMultiSourceMixesKeepFullExperimentalChaos()
    {
        Assert.AreEqual(60, ExperimentalScoringPolicy.ScoreRelease(
            69f, 0, 3, false, 0f));
        Assert.AreEqual(60, ExperimentalScoringPolicy.ScoreRelease(
            69f, 0, 2, true, 0f));
    }
}
