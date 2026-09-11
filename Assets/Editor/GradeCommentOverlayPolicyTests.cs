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
    public void GradePoolContainsOnlyTheCuratedLowGradeComments()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        Assert.That(asset, Is.Not.Null);

        var entries = GradeCommentOverlayPolicy.Parse(asset.text);
        CollectionAssert.AreEquivalent(new[]
        {
            "c_roast_003", "c_roast_005", "d_signature_01", "d_006",
            "d_signature_02", "d_004", "d_009", "d_roast_031"
        }, entries.Select(item => item.id));
        Assert.That(entries.Count(item => item.grade == "C"), Is.EqualTo(2));
        Assert.That(entries.Count(item => item.grade == "D"), Is.EqualTo(6));
        Assert.That(entries.All(item =>
            !string.IsNullOrWhiteSpace(item.zh) &&
            !string.IsNullOrWhiteSpace(item.en)), Is.True);
    }

    [Test]
    public void RetirementRoastIsAvailableInBothLanguagesForBothLowGrades()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        Assert.That(asset, Is.Not.Null);

        const string expectedChinese =
            "挑一个坏日子隐退吧 那样坏日子就变成好日子了";
        const string expectedEnglish =
            "pick a bad day to retire then at least that bad day becomes a good day";
        var entries = GradeCommentOverlayPolicy.Parse(asset.text);

        CollectionAssert.AreEquivalent(new[] { "C", "D" }, entries
            .Where(item => item.zh == expectedChinese &&
                           item.en == expectedEnglish)
            .Select(item => item.grade));
    }

    [Test]
    public void BatchSelectionAddsTwoOrThreeOnlyForLowGrades()
    {
        var asset = Resources.Load<TextAsset>(
            "Data/release_grade_comment_pool");
        var entries = GradeCommentOverlayPolicy.Parse(asset.text);
        var evidence = new ReleaseEvidence();

        Assert.That(GradeCommentOverlayPolicy.SelectBatch(
            entries, "C", 3, evidence, 17), Has.Count.EqualTo(2));
        Assert.That(GradeCommentOverlayPolicy.SelectBatch(
            entries, "D", 3, evidence, 17), Has.Count.EqualTo(3));
        Assert.That(GradeCommentOverlayPolicy.SelectBatch(
            entries, "B", 3, evidence, 17), Is.Empty);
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
