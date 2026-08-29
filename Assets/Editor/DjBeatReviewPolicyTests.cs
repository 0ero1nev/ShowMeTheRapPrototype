using NUnit.Framework;

public sealed class DjBeatReviewPolicyTests
{
    [TestCase(90, 10f, .25f, 3, DjBeatReviewTier.Good)]
    [TestCase(68, 20f, .30f, 3, DjBeatReviewTier.Okay)]
    [TestCase(42, 18f, .25f, 2, DjBeatReviewTier.Bad)]
    public void ConventionalQualityUsesThreeOrdinaryBands(int score,
        float chaos, float density, int variety, DjBeatReviewTier expected)
    {
        Assert.AreEqual(expected, DjBeatReviewPolicy.Evaluate(
            new DjBeatReviewSignals(score, chaos, density, variety)));
    }

    [TestCase(92, 88f, .15f, 2)]
    [TestCase(25, 72f, .42f, 2)]
    [TestCase(70, 70f, .20f, 6)]
    [TestCase(40, 40f, .65f, 4)]
    public void ExperimentalOverridesQualityInsteadOfBecomingALowScoreBand(
        int score, float chaos, float density, int variety)
    {
        Assert.AreEqual(DjBeatReviewTier.Experimental,
            DjBeatReviewPolicy.Evaluate(new DjBeatReviewSignals(
                score, chaos, density, variety)));
    }

    [Test]
    public void EveryTierHasThreeRepliesAndAResponseForEach()
    {
        foreach (DjBeatReviewTier tier in
                 System.Enum.GetValues(typeof(DjBeatReviewTier)))
        {
            Assert.IsNotEmpty(DjBeatReviewDialoguePolicy.Opening(tier));
            Assert.AreEqual(3,
                DjBeatReviewDialoguePolicy.Options(tier).Length);
            for (var choice = 0; choice < 3; choice++)
                Assert.IsNotEmpty(
                    DjBeatReviewDialoguePolicy.Response(tier, choice));
        }
    }

    [Test]
    public void ExperimentalCopyFramesChaosAsAChoiceNotAFailure()
    {
        var opening = DjBeatReviewDialoguePolicy.Opening(
            DjBeatReviewTier.Experimental);
        var combined = string.Join(" ",
            System.Array.ConvertAll(opening, line => line.english));
        StringAssert.Contains("experimental", combined.ToLowerInvariant());
        StringAssert.DoesNotContain("failed", combined.ToLowerInvariant());
    }
}
