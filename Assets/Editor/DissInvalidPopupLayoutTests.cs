using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DissInvalidPopupLayoutTests
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic |
                                               BindingFlags.Static;

    [Test]
    public void EditButtonStaysBelowExampleAtBattlePlateScale()
    {
        var demoType = typeof(ShowMeTheRapDemo);
        var plateRect = demoType.GetMethod("DissPlateRect", PrivateStatic);
        var childRect = demoType.GetMethod("DissInvalidPopupRect",
            PrivateStatic);
        Assert.IsNotNull(plateRect);
        Assert.IsNotNull(childRect);

        var panel = (Rect)plateRect.Invoke(null,
            new object[] { 476f, 286f, 720f, 286f });
        var example = (Rect)childRect.Invoke(null,
            new object[] { panel, 62f, 142f, 596f, 48f });
        var button = (Rect)childRect.Invoke(null,
            new object[] { panel, 210f, 216f, 300f, 44f });

        Assert.Greater(button.y, example.yMax,
            "The edit button must not cover the example sentence.");
        Assert.AreEqual(panel.width * 300f / 720f, button.width, .01f,
            "Child widths must use the same battle-plate scale as the panel.");
    }
}
