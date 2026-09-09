using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class GradeCommentOverlayPolicyTests
{
    [Test]
    public void CGradeKeepsOneLightRoastWhenThereAreMultipleOverlaySlots()
    {
        var plan = GradeCommentOverlayPolicy.BuildGradeOverlayPlan(
            "C", 7, 2, 1);

        Assert.That(plan.targetCount, Is.EqualTo(3));
        Assert.That(plan.plannedSentiments.First(),
            Is.EqualTo(GradeCommentSentiment.Roast));
        Assert.That(plan.plannedSentiments.Count(item =>
            item == GradeCommentSentiment.Roast), Is.EqualTo(1));
        Assert.That(plan.plannedSentiments.Last(),
            Is.EqualTo(GradeCommentSentiment.ReluctantPositive));
    }

    [Test]
    public void DGradeRestoresAllThreeSignatureRoastsInATypicalOverlay()
    {
        var plan = GradeCommentOverlayPolicy.BuildGradeOverlayPlan(
            "D", 7, 2, 1);

        Assert.That(plan.targetCount, Is.EqualTo(3));
        Assert.That(plan.plannedSentiments.Count(item =>
            item == GradeCommentSentiment.Roast), Is.EqualTo(3));
        Assert.That(plan.signatureRoastBudget, Is.EqualTo(3));
    }

    [Test]
    public void GradePoolContainsRestoredChineseComedyForBothLowGrades()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        Assert.That(asset, Is.Not.Null);

        var entries = GradeCommentOverlayPolicy.Parse(asset.text);
        var cRoasts = entries.Where(item => item.grade == "C" &&
            item.sentiment == GradeCommentSentiment.Roast).ToList();
        var dRoasts = entries.Where(item => item.grade == "D" &&
            item.sentiment == GradeCommentSentiment.Roast).ToList();

        Assert.That(cRoasts.Count, Is.GreaterThanOrEqualTo(7));
        Assert.That(dRoasts.Count, Is.GreaterThanOrEqualTo(10));
        Assert.That(cRoasts.Any(item =>
            item.zh.Contains("暂停键还能用")), Is.True);
        Assert.That(dRoasts.Any(item =>
            item.zh.Contains("替音响报警")), Is.True);
    }

    [Test]
    public void TopicSpecificComedyStillRequiresMatchingEvidence()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        var entries = GradeCommentOverlayPolicy.Parse(asset.text);
        var collisionRoast = entries.Single(item =>
            item.id == "c_roast_mix_01");

        Assert.That(GradeCommentOverlayPolicy.IsGradeCommentFactuallyAllowed(
            collisionRoast, new ReleaseEvidence
            {
                hasBeat = true,
                hasMixCollision = false
            }), Is.False);
        Assert.That(GradeCommentOverlayPolicy.IsGradeCommentFactuallyAllowed(
            collisionRoast, new ReleaseEvidence
            {
                hasBeat = true,
                hasMixCollision = true
            }), Is.True);
    }

    [TestCase("A", "你早这么唱，我们现在至少还能有两个麦克风。")]
    [TestCase("B", "看来酒精和烟草对说唱也有点帮助。")]
    [TestCase("C", "发了浪费流量，不发浪费内存。")]
    public void OriginalChineseGradeJokesAreBoundToTheirExactGrade(
        string grade, string expected)
    {
        CollectionAssert.AreEqual(new[] { expected },
            ReleaseGradeComedyPolicy.Pool(grade, false));
    }

    [Test]
    public void NegativeBGradeReviewGetsMatchingComedyInsteadOfPraise()
    {
        var negative = ReleaseGradeComedyPolicy.PickCompatible("B", false, 1,
            "人声听不清，鼓和低频也太乱。");
        var neutral = ReleaseGradeComedyPolicy.PickCompatible("B", false, 1,
            "人声和Beat基本跟上了。");

        Assert.That(negative, Is.EqualTo("看来酒精和烟草这次也没帮上忙。"));
        Assert.That(neutral, Is.EqualTo("看来酒精和烟草对说唱也有点帮助。"));
    }

    [Test]
    public void DGradeBossPoolContainsTheThreeOriginalJokes()
    {
        CollectionAssert.AreEqual(new[]
        {
            "你敢唱，我都不敢听。",
            "混音师混完圆寂了。",
            "我应该昨天就把麦克风寄走的。"
        }, ReleaseGradeComedyPolicy.Pool("D", false));
    }
}
