using NUnit.Framework;

public sealed class ViralResponseDealPolicyTests
{
    [TestCase("funny", "FUNNY_FALL", ViralResponseRelation.Strong)]
    [TestCase("skill", "INSTANT_CHOREO", ViralResponseRelation.Strong)]
    [TestCase("cute", "HEART_THE_CHAT", ViralResponseRelation.Strong)]
    [TestCase("hype", "CAMERA_FINGER_GUN", ViralResponseRelation.Strong)]
    [TestCase("interaction", "ANSWER_THE_CHAT", ViralResponseRelation.Strong)]
    [TestCase("funny", "CAMERA_FINGER_GUN", ViralResponseRelation.Strong)]
    [TestCase("skill", "CONTROL_THE_BEAT", ViralResponseRelation.Strong)]
    [TestCase("cute", "ANSWER_THE_CHAT", ViralResponseRelation.Strong)]
    [TestCase("hype", "INSTANT_CHOREO", ViralResponseRelation.Strong)]
    [TestCase("skill", "FUNNY_FALL", ViralResponseRelation.Opposed)]
    [TestCase("hype", "HEART_THE_CHAT", ViralResponseRelation.Opposed)]
    public void CardsHaveExplicitRelationshipToChatTarget(string target,
        string cardId, ViralResponseRelation expected)
    {
        Assert.AreEqual(expected,
            ViralResponseDealPolicy.RelationFor(target, cardId));
    }

    [Test]
    public void StrongAndOpposedCardsProduceClearlySeparatedMatches()
    {
        var strong = ViralResponseDealPolicy.AudienceMatch(50f,
            ViralResponseRelation.Strong);
        var neutral = ViralResponseDealPolicy.AudienceMatch(50f,
            ViralResponseRelation.Neutral);
        var opposed = ViralResponseDealPolicy.AudienceMatch(50f,
            ViralResponseRelation.Opposed);
        Assert.GreaterOrEqual(strong - neutral, 20f);
        Assert.GreaterOrEqual(neutral - opposed, 20f);
    }

    [TestCase(ViralHypeTiming.Perfect)]
    [TestCase(ViralHypeTiming.Good)]
    [TestCase(ViralHypeTiming.Bad)]
    [TestCase(ViralHypeTiming.Miss)]
    public void TrapAlwaysLosesHype(ViralHypeTiming timing)
    {
        Assert.Less(ViralResponseDealPolicy.GuaranteedTrapChange(timing), 0f);
    }

    [TestCase(ViralResponseRelation.Neutral, ViralHypeTiming.Perfect)]
    [TestCase(ViralResponseRelation.Neutral, ViralHypeTiming.Good)]
    [TestCase(ViralResponseRelation.Opposed, ViralHypeTiming.Perfect)]
    [TestCase(ViralResponseRelation.Opposed, ViralHypeTiming.Miss)]
    public void EveryNonMatchingChoiceLosesHype(
        ViralResponseRelation relation, ViralHypeTiming timing)
    {
        var result = ViralResponseDealPolicy.ResolveHypeChange(relation,
            timing, 35f);
        Assert.Less(result, 0f);
    }

    [Test]
    public void StrongChoiceKeepsCalculatedHypeResult()
    {
        Assert.AreEqual(22f, ViralResponseDealPolicy.ResolveHypeChange(
            ViralResponseRelation.Strong, ViralHypeTiming.Perfect, 22f));
    }
}
