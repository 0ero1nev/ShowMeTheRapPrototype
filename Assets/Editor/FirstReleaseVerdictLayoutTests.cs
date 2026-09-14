using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class FirstReleaseVerdictLayoutTests
{
    private static readonly BindingFlags PrivateStatic =
        BindingFlags.Static | BindingFlags.NonPublic;

    [Test]
    public void ResultContentStaysOrderedAndInsideScaledPanel()
    {
        var panel = new Rect(300f, 120f, 508f, 307f);
        var rows = new[]
        {
            ResultRect(panel, 30f, 34f, 660f, 70f),
            ResultRect(panel, 50f, 125f, 620f, 45f),
            ResultRect(panel, 50f, 170f, 620f, 55f),
            ResultRect(panel, 50f, 245f, 620f, 42f),
            ResultRect(panel, 50f, 287f, 620f, 60f),
            ResultRect(panel, 230f, 368f, 260f, 48f)
        };

        for (var index = 0; index < rows.Length; index++)
        {
            Assert.IsTrue(panel.Contains(rows[index].min));
            Assert.IsTrue(panel.Contains(rows[index].max));
            if (index > 0)
                Assert.GreaterOrEqual(rows[index].y, rows[index - 1].yMax,
                    $"Result row {index} overlaps the row above it.");
        }
    }

    [Test]
    public void VerdictDialogueUsesCompactBottomDock()
    {
        var panel = (Rect)typeof(ShowMeTheRapDemo).GetMethod(
                "FirstReleaseVerdictDialoguePanelRect", PrivateStatic)
            .Invoke(null, null);
        var plate = (Rect)typeof(ShowMeTheRapDemo).GetMethod(
                "ReleasePlateLocalRect", PrivateStatic)
            .Invoke(null, null);

        Assert.Greater(panel.y, plate.center.y);
        Assert.Less(panel.height, plate.height * .2f);
        Assert.IsTrue(plate.Contains(panel.min));
        Assert.IsTrue(plate.Contains(panel.max));
    }

    [Test]
    public void PhoneRequirementChecklistFitsInsideItsResultCard()
    {
        var card = new Rect(240f, 480f, 430f, 152f);
        Rect previous = default;
        for (var index = 0; index < 5; index++)
        {
            var row = (Rect)typeof(ShowMeTheRapDemo).GetMethod(
                    "FirstReleasePhoneRequirementRect", PrivateStatic)
                .Invoke(null, new object[] { card, index });
            Assert.IsTrue(card.Contains(row.min));
            Assert.IsTrue(card.Contains(row.max));
            Assert.GreaterOrEqual(row.height, 16f,
                "Checklist rows must remain tall enough for readable text.");
            if (index > 0) Assert.GreaterOrEqual(row.y, previous.yMax);
            previous = row;
        }
    }

    [Test]
    public void PhoneSettlementUsesTheSameOverallScoreAsReleaseCinematic()
    {
        var score = (int)typeof(ShowMeTheRapDemo).GetMethod(
                "FirstReleaseSettlementScore", PrivateStatic)
            .Invoke(null, new object[] { 33, 55 });

        Assert.AreEqual(33, score);
    }

    private static Rect ResultRect(Rect panel, float x, float y,
        float width, float height) =>
        (Rect)typeof(ShowMeTheRapDemo).GetMethod(
                "FirstReleaseVerdictResultRect", PrivateStatic)
            .Invoke(null, new object[] { panel, x, y, width, height });
}
