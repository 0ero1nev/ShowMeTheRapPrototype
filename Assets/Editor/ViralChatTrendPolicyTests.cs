using NUnit.Framework;

public sealed class ViralChatTrendPolicyTests
{
    [TestCase(0f, true)]
    [TestCase(.499f, true)]
    [TestCase(.50f, false)]
    [TestCase(.999f, false)]
    public void ExactCardCluesUseHalfOfPreMomentChat(float roll,
        bool expected)
    {
        Assert.AreEqual(expected,
            ViralChatTrendPolicy.ShouldUseExactCardClue(roll));
    }

    [TestCase(0f, ViralPreMomentChatMix.Trend)]
    [TestCase(.879f, ViralPreMomentChatMix.Trend)]
    [TestCase(.88f, ViralPreMomentChatMix.Random)]
    [TestCase(.949f, ViralPreMomentChatMix.Random)]
    [TestCase(.95f, ViralPreMomentChatMix.Troll)]
    [TestCase(.999f, ViralPreMomentChatMix.Troll)]
    public void PreMomentMixPrioritizesActionableTrendClues(float roll,
        ViralPreMomentChatMix expected)
    {
        Assert.AreEqual(expected, ViralChatTrendPolicy.SelectMix(roll));
    }

    [Test]
    public void ImminentMomentPrioritizesRequestsAndExpectations()
    {
        Assert.AreEqual(ViralChatMessageType.Request,
            ViralChatTrendPolicy.SelectTrendType(.30f, true));
        Assert.AreEqual(ViralChatMessageType.Expectation,
            ViralChatTrendPolicy.SelectTrendType(.65f, true));
        Assert.AreEqual(ViralChatMessageType.Prediction,
            ViralChatTrendPolicy.SelectTrendType(.95f, true));
    }

    [Test]
    public void RequestsPushAudienceMoodMoreThanPredictionsOrTrolls()
    {
        Assert.Greater(ViralChatTrendPolicy.InfluenceFor(
                ViralChatMessageType.Request),
            ViralChatTrendPolicy.InfluenceFor(
                ViralChatMessageType.Expectation));
        Assert.Greater(ViralChatTrendPolicy.InfluenceFor(
                ViralChatMessageType.Prediction),
            ViralChatTrendPolicy.InfluenceFor(ViralChatMessageType.Troll));
    }
}
