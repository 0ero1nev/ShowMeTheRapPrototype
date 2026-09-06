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
}
