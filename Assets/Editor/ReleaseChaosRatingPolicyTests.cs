using NUnit.Framework;

public sealed class ReleaseChaosRatingPolicyTests
{
    [TestCase(92, 0f, 92)]
    [TestCase(92, 34f, 92)]
    [TestCase(92, 40f, 88)]
    [TestCase(100, 55f, 57)]
    [TestCase(100, 75f, 34)]
    public void ChaosLowersProductionGradeWithoutEncodingSentiment(
        int rating, float chaos, int expected)
    {
        Assert.AreEqual(expected,
            ReleaseChaosRatingPolicy.Apply(rating, chaos));
    }

    [Test]
    public void ChaosPolicyDoesNotRaiseAWeakRating()
    {
        Assert.AreEqual(41, ReleaseChaosRatingPolicy.Apply(41, 35f));
        Assert.AreEqual(20, ReleaseChaosRatingPolicy.Apply(20, 100f));
    }
}
