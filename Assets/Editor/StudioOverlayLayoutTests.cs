using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class StudioOverlayLayoutTests
{
    private const BindingFlags PrivateStatic = BindingFlags.Static |
                                                BindingFlags.NonPublic;

    private static Rect CallRect(string name, params object[] args) =>
        (Rect)typeof(ShowMeTheRapDemo).GetMethod(name, PrivateStatic)
            .Invoke(null, args);

    private static void AssertInsideStudioCanvas(Rect rect)
    {
        Assert.GreaterOrEqual(rect.xMin, 0f);
        Assert.GreaterOrEqual(rect.yMin, 0f);
        Assert.LessOrEqual(rect.xMax, 1180f);
        Assert.LessOrEqual(rect.yMax, 760f);
    }

    [Test]
    public void PhoneMessageFollowsTheLauncherToTheLeftRail()
    {
        var launcher = new Rect(18f, 120f, 72f, 76f);
        var popup = CallRect("PhoneMessagePopupRect", launcher, 1f);

        Assert.Greater(popup.xMin, launcher.xMax);
        AssertInsideStudioCanvas(popup);
    }

    [Test]
    public void PhoneMessageStillSupportsTheLegacyRightRail()
    {
        var launcher = new Rect(1072f, 120f, 84f, 92f);
        var popup = CallRect("PhoneMessagePopupRect", launcher, 1f);

        Assert.Less(popup.xMax, launcher.xMin);
        AssertInsideStudioCanvas(popup);
    }

    [Test]
    public void ProductionGuideSitsAboveTheBottomProductionRail()
    {
        var card = CallRect("FirstSongProductionGuideCardRect", false);
        var rack = CallRect("StudioProductionRackRect");

        Assert.Less(card.yMax, rack.yMin);
        AssertInsideStudioCanvas(card);
    }

    [Test]
    public void ShopGuideSitsBesideTheLeftRailLauncher()
    {
        var card = CallRect("FirstSongProductionGuideCardRect", true);
        var launcher = CallRect("StudioStoreLauncherRect");

        Assert.Greater(card.xMin, launcher.xMax);
        AssertInsideStudioCanvas(card);
    }

    [Test]
    public void CurrentTaskBarSitsBelowStoreInTheHomeRoom()
    {
        var launcher = CallRect("StudioStoreLauncherRect");
        var card = CallRect("StudioCurrentTaskBarRect", true);
        var productionRack = CallRect("StudioProductionRackRect");

        Assert.AreEqual(launcher.xMin, card.xMin);
        Assert.Greater(card.yMin, launcher.yMax);
        Assert.Less(card.yMax, productionRack.yMin);
        AssertInsideStudioCanvas(card);
    }

    [Test]
    public void StillAliveRequirementSectionsFitInsideExpandedTaskPanel()
    {
        var panel = CallRect("StudioCurrentTaskBarRect", true);
        var screen = new Rect(panel.x + 9f, panel.y + 8f,
            panel.width - 18f, panel.height - 16f);
        Rect previous = default;
        for (var section = 0; section < 3; section++)
        {
            var rect = CallRect("StudioStillAliveTaskSectionRect", screen,
                section);
            Assert.IsTrue(screen.Contains(rect.min));
            Assert.IsTrue(screen.Contains(rect.max));
            if (section > 0)
                Assert.GreaterOrEqual(rect.y, previous.yMax);
            previous = rect;
        }
    }

    [Test]
    public void FiveMissionResultChecksFitInsidePhoneResultCard()
    {
        var card = new Rect(240f, 480f, 430f, 152f);
        Rect previous = default;
        for (var index = 0; index < 5; index++)
        {
            var row = CallRect("MissionResultRequirementRect", card, index);
            Assert.IsTrue(card.Contains(row.min));
            Assert.IsTrue(card.Contains(row.max));
            if (index > 0)
                Assert.GreaterOrEqual(row.y, previous.yMax);
            previous = row;
        }
    }
}
