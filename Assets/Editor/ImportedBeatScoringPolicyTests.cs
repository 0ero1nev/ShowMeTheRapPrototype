using NUnit.Framework;

public sealed class ImportedBeatScoringPolicyTests
{
    [Test]
    public void PurchasedMasteredBeatDoesNotUseEmptyPatternScore()
    {
        Assert.IsTrue(ImportedBeatScoringPolicy.TryGetFixedScore(
            false, true, 82, out var score));
        Assert.AreEqual(84, score);
    }

    [Test]
    public void ProducerCollaborationKeepsItsOwnVerifiedScore()
    {
        Assert.IsTrue(ImportedBeatScoringPolicy.TryGetFixedScore(
            true, true, 82, out var score));
        Assert.AreEqual(82, score);
    }

    [Test]
    public void PlayerAuthoredBeatStillUsesPatternScoring()
    {
        Assert.IsFalse(ImportedBeatScoringPolicy.TryGetFixedScore(
            false, false, 82, out _));
    }
}
