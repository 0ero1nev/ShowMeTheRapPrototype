using NUnit.Framework;

public sealed class ImportedBeatScoringPolicyTests
{
    [Test]
    public void PurchasedMasteredBeatDoesNotReceiveAFixedScore()
    {
        Assert.IsFalse(ImportedBeatScoringPolicy.TryGetFixedScore(
            false, true, 82, out var score));
        Assert.AreEqual(0, score);
    }

    [Test]
    public void ProducerCollaborationDoesNotReceiveAFixedScore()
    {
        Assert.IsFalse(ImportedBeatScoringPolicy.TryGetFixedScore(
            true, true, 82, out var score));
        Assert.AreEqual(0, score);
    }

    [Test]
    public void PlayerAuthoredBeatAlsoHasNoFixedScore()
    {
        Assert.IsFalse(ImportedBeatScoringPolicy.TryGetFixedScore(
            false, false, 82, out _));
    }
}
