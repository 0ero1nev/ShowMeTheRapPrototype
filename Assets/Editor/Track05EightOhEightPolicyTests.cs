using NUnit.Framework;

public sealed class Track05EightOhEightPolicyTests
{
    [Test]
    public void Evaluate_OneToFourSeparatedHits_AreGood()
    {
        Assert.That(Track05EightOhEightPolicy.Evaluate(
            new[] { .12f, .38f, .64f, .88f }),
            Is.EqualTo(Track05EightOhEightPolicy.Good));
    }

    [Test]
    public void Evaluate_FiveHits_AreTooMany()
    {
        Assert.That(Track05EightOhEightPolicy.Evaluate(
            new[] { .1f, .25f, .4f, .55f, .7f }),
            Is.EqualTo(Track05EightOhEightPolicy.TooMany));
    }

    [Test]
    public void Evaluate_MissingOrStackedHits_AreMisplaced()
    {
        Assert.That(Track05EightOhEightPolicy.Evaluate(null),
            Is.EqualTo(Track05EightOhEightPolicy.MissingOrMisplaced));
        Assert.That(Track05EightOhEightPolicy.Evaluate(
            new[] { .5f, .51f }),
            Is.EqualTo(Track05EightOhEightPolicy.MissingOrMisplaced));
    }
}
