using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StudioCareerHudLayoutTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private GUIStyle source;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Studio career HUD layout test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        source = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 21,
            padding = new RectOffset(8, 8, 4, 4),
            contentOffset = new Vector2(5f, -3f)
        };
        typeof(ShowMeTheRapDemo).GetField("phoneContactNameStyle", Private)
            .SetValue(demo, source);
        typeof(ShowMeTheRapDemo).GetField("suppressCareerSaveForTitleReload", Private)
            .SetValue(demo, true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private object Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);

    [TestCase("UNDERGROUND LEGEND")]
    [TestCase("UNDERGROUND FORCE")]
    [TestCase("NO-NAME LABEL")]
    [TestCase("地下传奇")]
    public void LabelTitlesFitInsideTheirCrt(string title)
    {
        var module = new Rect(96f, 20f, 181f, 62f);
        var rect = (Rect)Call("StudioParallelValueRect", module);
        var style = (GUIStyle)Call("StudioParallelValueStyle", rect, title, true);
        Assert.LessOrEqual(style.CalcSize(new GUIContent(title)).x, rect.width);
        Assert.LessOrEqual(style.CalcSize(new GUIContent(title)).y, rect.height);
        Assert.That(style.fontSize, Is.InRange(10, 15));
        Assert.AreEqual(TextAnchor.MiddleCenter, style.alignment);
        Assert.IsFalse(style.wordWrap);
        Assert.AreEqual(Vector2.zero, style.contentOffset);
    }

    [Test]
    public void ShortLabelTitleKeepsTheNormalSize()
    {
        var rect = (Rect)Call("StudioParallelValueRect",
            new Rect(96f, 20f, 181f, 62f));
        var style = (GUIStyle)Call("StudioParallelValueStyle",
            rect, "BLOCK BUZZ", true);
        Assert.AreEqual(15, style.fontSize);
    }

    [Test]
    public void FittingDoesNotMutateTheSharedContactStyle()
    {
        var rect = (Rect)Call("StudioParallelValueRect",
            new Rect(96f, 20f, 181f, 62f));
        Call("StudioParallelValueStyle", rect, "UNDERGROUND LEGEND", true);
        Assert.AreEqual(21, source.fontSize);
        Assert.AreEqual(new Vector2(5f, -3f), source.contentOffset);
        Assert.AreEqual(8, source.padding.left);
    }

    [Test]
    public void CareerTimeOccupiesTheBottomRightRail()
    {
        var rect = (Rect)Call("StudioCareerTimeRect");

        Assert.AreEqual(new Rect(958f, 688f, 202f, 68f), rect);
        Assert.LessOrEqual(rect.xMax, 1180f);
        Assert.LessOrEqual(rect.yMax, 760f);
    }
}
