using NUnit.Framework;

public sealed class MelodyEditFeedbackPolicyTests
{
    private static MelodyEditFeedbackPolicy.Result Evaluate(
        int beforeCraft, int afterCraft,
        int beforeG, int beforeE, int beforeC,
        int afterG, int afterE, int afterC)
    {
        return MelodyEditFeedbackPolicy.Evaluate(
            beforeCraft, afterCraft,
            beforeG, beforeE, beforeC,
            afterG, afterE, afterC);
    }

    [Test]
    public void SmallDeltas_StaySilent()
    {
        var result = Evaluate(55, 57, 50, 50, 50, 52, 48, 51);
        Assert.IsFalse(result.speak);
    }

    [Test]
    public void CraftRise_Alone_SpeaksImprovement()
    {
        var result = Evaluate(55, 60, 50, 50, 50, 52, 49, 51);
        Assert.IsTrue(result.speak);
        Assert.IsTrue(result.craftChanged);
        Assert.IsTrue(result.craftImproved);
        Assert.IsFalse(result.directionChanged);
    }

    [Test]
    public void CraftFall_Alone_SpeaksWithoutJudgingDirection()
    {
        var result = Evaluate(60, 54, 50, 50, 50, 48, 51, 50);
        Assert.IsTrue(result.speak);
        Assert.IsTrue(result.craftChanged);
        Assert.IsFalse(result.craftImproved);
    }

    [Test]
    public void DirectionRise_Alone_PointsAtTheAxis()
    {
        var result = Evaluate(60, 60, 50, 50, 50, 58, 51, 51);
        Assert.IsTrue(result.speak);
        Assert.IsFalse(result.craftChanged);
        Assert.IsTrue(result.directionChanged);
        Assert.AreEqual(0, result.directionAxis);
        Assert.IsTrue(result.directionRising);
    }

    [Test]
    public void DirectionFall_IsNeutral_NotAVerdict()
    {
        var result = Evaluate(60, 60, 50, 50, 50, 41, 51, 52);
        Assert.IsTrue(result.speak);
        Assert.AreEqual(0, result.directionAxis);
        Assert.IsFalse(result.directionRising);
        Assert.IsFalse(result.craftChanged);
    }

    [Test]
    public void CraftFallWithEmotionRise_MergesIntoOneLine()
    {
        var result = Evaluate(60, 55, 50, 50, 50, 48, 62, 51);
        Assert.IsTrue(result.speak);
        Assert.IsTrue(result.craftChanged);
        Assert.IsFalse(result.craftImproved);
        Assert.IsTrue(result.directionChanged);
        Assert.AreEqual(1, result.directionAxis);
        Assert.IsTrue(result.directionRising);
    }

    [Test]
    public void HighCraft_RaisesBothThresholds()
    {
        // Same deltas that would speak below craft 80 stay silent here.
        var result = Evaluate(80, 84, 50, 50, 50, 56, 51, 51);
        Assert.IsFalse(result.speak);

        // Bigger moves still get through.
        var strong = Evaluate(80, 88, 50, 50, 50, 60, 51, 51);
        Assert.IsTrue(strong.speak);
        Assert.IsTrue(strong.craftChanged);
        Assert.IsTrue(strong.directionChanged);
    }

    [Test]
    public void BiggestAxisDelta_Wins()
    {
        var result = Evaluate(60, 60, 50, 50, 50, 55, 52, 64);
        Assert.IsTrue(result.directionChanged);
        Assert.AreEqual(2, result.directionAxis);
        Assert.IsTrue(result.directionRising);
    }
}
