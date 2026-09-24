using System.Linq;
using NUnit.Framework;

public sealed class EnglishReleaseReviewPolicyTests
{
    [TestCase(100, "S")]
    [TestCase(80, "S")]
    [TestCase(79, "A")]
    [TestCase(76, "A")]
    [TestCase(75, "A")]
    [TestCase(70, "A")]
    [TestCase(69, "B")]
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

    [Test]
    public void BorderlineSRequiresStrongMixQuality()
    {
        Assert.That(EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(
            79, 54.9f), Is.EqualTo(79));
        Assert.That(EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(
            79, 55f), Is.EqualTo(80));
        Assert.That(EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(
            78, 54.9f), Is.EqualTo(78));
        Assert.That(EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(
            78, 55f), Is.EqualTo(80));
        Assert.That(EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(
            77, 100f), Is.EqualTo(77));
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
        Assert.That(low, Does.Contain("dare").Or.Contain("mortal")
            .Or.Contain("microphone"));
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
    [TestCase(true, 70, 70, 0, "rhyme")]
    [TestCase(true, 75, 70, 2, "rhyme")]
    [TestCase(true, 65, 70, 2, "missing")]
    public void ContextReviewRespondsToTheMeasuredWeakness(
        bool lyricEvidence, int recording, int beat, int rhymes,
        string expectedWord)
    {
        var review = EnglishReleaseReviewPolicy.ContextReview(
            lyricEvidence, recording, beat, rhymes);
        Assert.That(review.ToLowerInvariant(), Does.Contain(expectedWord));
        Assert.That(IsEnglishOnly(review), Is.True);
    }

    [TestCase("Flow勉强站住了，鼓和低频挤在一起。")]
    [TestCase("Beat给人声留出了空间。")]
    [TestCase("The flow locks into the drums.")]
    [TestCase("The beat leaves room for the vocal.")]
    public void AiProducerMetaphorsAreRejected(string review)
    {
        Assert.That(ReleaseReviewVoicePolicy.TryFindAiProducerMetaphor(
            review, out var phrase), Is.True);
        Assert.That(phrase, Is.Not.Empty);
    }

    [TestCase("Flow没跟上鼓。删几个字。")]
    [TestCase("Kick太多。删两个。")]
    [TestCase("The vocal keeps missing the pocket.")]
    public void DirectReleaseReviewsAreAllowed(string review)
    {
        Assert.That(ReleaseReviewVoicePolicy.TryFindAiProducerMetaphor(
            review, out _), Is.False);
    }

    [Test]
    public void DeterministicContextReviewsUseDirectLanguage()
    {
        var reviews = new[]
        {
            EnglishReleaseReviewPolicy.ContextReview(false, 80, 80, 2),
            EnglishReleaseReviewPolicy.ContextReview(false, 40, 40, 0),
            EnglishReleaseReviewPolicy.ContextReview(true, 82, 82, 2),
            EnglishReleaseReviewPolicy.ContextReview(true, 40, 82, 2),
            EnglishReleaseReviewPolicy.ContextReview(true, 70, 40, 2),
            EnglishReleaseReviewPolicy.ContextReview(true, 70, 70, 0),
            EnglishReleaseReviewPolicy.ContextReview(true, 75, 70, 2),
            EnglishReleaseReviewPolicy.ContextReview(true, 65, 70, 2)
        };
        Assert.That(reviews.All(review =>
            !ReleaseReviewVoicePolicy.TryFindAiProducerMetaphor(
                review, out _)), Is.True);
    }

    private static bool IsEnglishOnly(string value)
    {
        return value.All(character => character < 0x3400 || character > 0x9fff);
    }
}
