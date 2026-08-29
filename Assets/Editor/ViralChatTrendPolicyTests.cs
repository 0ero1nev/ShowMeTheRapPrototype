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

    [TestCase(0f, 0, 0, false)]
    [TestCase(0f, 2, 0, false)]
    [TestCase(.999f, 0, 2, true)]
    [TestCase(.2f, 0, 1, true)]
    [TestCase(.8f, 1, 0, false)]
    public void MixedChatStartsWithFillerAndCapsBothStreaks(float roll,
        int clueStreak, int ambientStreak, bool expected)
    {
        Assert.AreEqual(expected, ViralChatTrendPolicy.ShouldUseMixedCardClue(
            roll, clueStreak, ambientStreak));
    }

    [TestCase(0f, false, true)]
    [TestCase(.079f, false, true)]
    [TestCase(.08f, false, false)]
    [TestCase(.999f, false, false)]
    [TestCase(0f, true, false)]
    public void StrongTellsHaveEightPercentChanceAndOnePerMoment(
        float roll, bool alreadyUsed, bool expected)
    {
        Assert.AreEqual(expected,
            ViralChatTrendPolicy.ShouldUseRareCardClue(roll, alreadyUsed));
    }

    [Test]
    public void LongMixedChatContainsBothSignalsAndFillerWithoutWallsOfEither()
    {
        var random = new System.Random(741);
        var clues = 0;
        var clueStreak = 0;
        var ambientStreak = 0;
        for (var i = 0; i < 10000; i++)
        {
            if (ViralChatTrendPolicy.ShouldUseMixedCardClue(
                (float)random.NextDouble(), clueStreak, ambientStreak))
            {
                clues++;
                clueStreak++;
                ambientStreak = 0;
            }
            else
            {
                clueStreak = 0;
                ambientStreak++;
            }
            Assert.LessOrEqual(clueStreak, 2);
            Assert.LessOrEqual(ambientStreak, 2);
        }
        Assert.That(clues, Is.InRange(4500, 5500));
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
