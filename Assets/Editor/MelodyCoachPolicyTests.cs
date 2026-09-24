using NUnit.Framework;

public sealed class MelodyCoachPolicyTests
{
    [Test]
    public void Crowded_ShortensTheLongestNote()
    {
        var hint = MelodyCoachPolicy.Suggest(
            crowded: true, sparse: false, flat: false,
            longestStart: 12, longestPitch: 3, longestLength: 4,
            latestStart: 12, latestPitch: 3, firstFreeStep: 2);

        Assert.IsNotNull(hint);
        Assert.AreEqual(MelodyCoachAction.Shorten, hint.action);
        Assert.AreEqual(12, hint.step);
        Assert.AreEqual(3, hint.pitch);
        Assert.AreEqual(2, hint.length);
    }

    [Test]
    public void Sparse_AddsASteadyNoteAtTheFirstFreeStep()
    {
        var hint = MelodyCoachPolicy.Suggest(
            crowded: false, sparse: true, flat: false,
            longestStart: 0, longestPitch: 2, longestLength: 2,
            latestStart: 0, latestPitch: 2, firstFreeStep: 5);

        Assert.IsNotNull(hint);
        Assert.AreEqual(MelodyCoachAction.Add, hint.action);
        Assert.AreEqual(2, hint.pitch);
        Assert.AreEqual(5, hint.step);
        Assert.AreEqual(2, hint.length);
    }

    [Test]
    public void Flat_MovesANoteToANeighbouringLane()
    {
        var hint = MelodyCoachPolicy.Suggest(
            crowded: false, sparse: false, flat: true,
            longestStart: 4, longestPitch: 2, longestLength: 2,
            latestStart: 8, latestPitch: 2, firstFreeStep: 1);

        Assert.IsNotNull(hint);
        Assert.AreEqual(MelodyCoachAction.MovePitch, hint.action);
        Assert.AreEqual(2, hint.fromPitch);
        Assert.AreEqual(3, hint.pitch, "single STEADY note nudges up to BRIGHT");
        Assert.AreEqual(8, hint.step);
    }

    [Test]
    public void NothingToSay_ReturnsNull()
    {
        Assert.IsNull(MelodyCoachPolicy.Suggest(
            crowded: false, sparse: false, flat: false,
            longestStart: 4, longestPitch: 2, longestLength: 2,
            latestStart: 8, latestPitch: 2, firstFreeStep: 3));
    }

    [Test]
    public void CrowdedWithOnlyShortNotes_FallsThroughToNextSignal()
    {
        // A length-2 note cannot be shortened by two; the sparse signal
        // (if present) gets its chance instead.
        var hint = MelodyCoachPolicy.Suggest(
            crowded: true, sparse: true, flat: false,
            longestStart: 3, longestPitch: 1, longestLength: 2,
            latestStart: 3, latestPitch: 1, firstFreeStep: 6);

        Assert.IsNotNull(hint);
        Assert.AreEqual(MelodyCoachAction.Add, hint.action);
    }

    [Test]
    public void NeighbourLane_ClampsToTheGrid()
    {
        Assert.AreEqual(1, MelodyCoachPolicy.NeighbourLane(0));
        Assert.AreEqual(3, MelodyCoachPolicy.NeighbourLane(4),
            "the top lane can only move down");
        Assert.AreEqual(3, MelodyCoachPolicy.NeighbourLane(2));
    }
}
