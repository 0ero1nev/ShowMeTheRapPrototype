using System.Linq;
using NUnit.Framework;

public sealed class EnglishReleaseReviewPolicyTests
{
    [TestCase(100, "S")]
    [TestCase(88, "S")]
    [TestCase(87, "A")]
    [TestCase(75, "A")]
    [TestCase(74, "B")]
    [TestCase(58, "B")]
    [TestCase(57, "C")]
    [TestCase(35, "C")]
    [TestCase(34, "D")]
    [TestCase(0, "D")]
    public void RatingBoundariesReturnTheExpectedGrade(int rating, string grade)
    {
        Assert.That(EnglishReleaseReviewPolicy.GradeForRating(rating),
            Is.EqualTo(grade));
    }

    [TestCase("S")]
    [TestCase("A")]
    [TestCase("B")]
    [TestCase("C")]
    [TestCase("D")]
    public void EveryGradeHasEnglishBossToneReferences(string grade)
    {
        var pool = EnglishReleaseReviewPolicy.GradeToneReferences(grade);
        Assert.That(pool, Is.Not.Empty);
        Assert.That(pool.All(line => line.Length >= 20), Is.True);
        Assert.That(pool.All(IsEnglishOnly), Is.True);
    }

    [Test]
    public void HighAndLowGradePoolsHaveAppropriatelyDifferentTone()
    {
        var high = string.Join(" ",
            EnglishReleaseReviewPolicy.GradeToneReferences("S")).ToLowerInvariant();
        var low = string.Join(" ",
            EnglishReleaseReviewPolicy.GradeToneReferences("D")).ToLowerInvariant();
        Assert.That(high, Does.Contain("kendrick").Or.Contain("pretending"));
        Assert.That(low, Does.Contain("wastes").Or.Contain("unfollow")
            .Or.Contain("bad"));
        Assert.That(high, Is.Not.EqualTo(low));
    }

    [TestCase(ReleaseVocalEvidence.Missing, "zero vocals")]
    [TestCase(ReleaseVocalEvidence.Silent, "silence")]
    [TestCase(ReleaseVocalEvidence.Fragmented, "fragments")]
    [TestCase(ReleaseVocalEvidence.Simulated, "placeholder")]
    [TestCase(ReleaseVocalEvidence.Quiet, "no real performance")]
    public void IncompleteVocalReviewsNameTheActualProblem(
        ReleaseVocalEvidence evidence, string expectedEvidence)
    {
        var review = EnglishReleaseReviewPolicy.IncompleteVocalReview(evidence);
        Assert.That(review.ToLowerInvariant(), Does.Contain(expectedEvidence));
        Assert.That(IsEnglishOnly(review), Is.True);
    }

    [TestCase(false, 80, 80, 2, "vocal")]
    [TestCase(true, 82, 82, 2, "flow")]
    [TestCase(true, 40, 82, 2, "pocket")]
    [TestCase(true, 70, 40, 2, "drums")]
    [TestCase(true, 70, 70, 0, "payoff")]
    [TestCase(true, 75, 70, 2, "rhyme")]
    [TestCase(true, 65, 70, 2, "address")]
    public void ContextReviewRespondsToTheMeasuredWeakness(
        bool lyricEvidence, int recording, int beat, int rhymes,
        string expectedWord)
    {
        var review = EnglishReleaseReviewPolicy.ContextReview(
            lyricEvidence, recording, beat, rhymes);
        Assert.That(review.ToLowerInvariant(), Does.Contain(expectedWord));
        Assert.That(IsEnglishOnly(review), Is.True);
    }

    private static bool IsEnglishOnly(string value)
    {
        return value.All(character => character < 0x3400 || character > 0x9fff);
    }
}
