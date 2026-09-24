using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DialogueSpeakerNameFitTests
{
    private static MethodInfo FitMethod()
    {
        return typeof(ShowMeTheRapDemo).GetMethod("FitSingleLineStyle",
            BindingFlags.Static | BindingFlags.NonPublic);
    }

    // An explicit font lets GUIStyle.CalcSize run outside OnGUI; an implicit
    // skin lookup would throw in batched editor tests.
    private static GUIStyle SingleLineSource(int size, FontStyle style)
    {
        return new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = size,
            fontStyle = style
        };
    }

    [Test]
    public void SpeakerNames_NeverWrap_AndShrinkToFit()
    {
        var method = FitMethod();
        Assert.IsNotNull(method, "FitSingleLineStyle must exist");
        var source = SingleLineSource(14, FontStyle.Normal);

        // Short name keeps full size; wrapping is off in every case.
        var shortStyle = (GUIStyle)method.Invoke(null,
            new object[] { source, "菲娅", 300f });
        Assert.AreEqual(14, shortStyle.fontSize);
        Assert.IsFalse(shortStyle.wordWrap, "speaker names must never wrap");

        // Overflowing text shrinks instead of folding to a second line.
        var longStyle = (GUIStyle)method.Invoke(null,
            new object[] { source, "RARE_VISIT_10 // 菲娅的深夜来访", 150f });
        Assert.IsFalse(longStyle.wordWrap);
        Assert.Less(longStyle.fontSize, 14);
        Assert.GreaterOrEqual(longStyle.fontSize, 11);

        // Extreme overflow stops at the floor and clips instead of folding.
        var flooredStyle = (GUIStyle)method.Invoke(null,
            new object[] { source, new string('W', 200), 150f });
        Assert.AreEqual(11, flooredStyle.fontSize);
        Assert.IsFalse(flooredStyle.wordWrap);
    }

    [Test]
    public void VisitTitleChip_NeverWraps()
    {
        var method = FitMethod();
        var source = SingleLineSource(12, FontStyle.Bold);
        var chip = "RARE_VISIT_10 // 菲娅的深夜来访";
        var style = (GUIStyle)method.Invoke(null,
            new object[] { source, chip, 380f });
        Assert.IsFalse(style.wordWrap);
        Assert.AreEqual(TextClipping.Clip, style.clipping);
        Assert.GreaterOrEqual(style.fontSize, 11);
    }
}
