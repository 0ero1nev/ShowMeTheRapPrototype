using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StudioHudPixelFontTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;

    [Test]
    public void PixelOperatorFonts_LoadAndWireIntoCareerHud()
    {
        var regular = Resources.Load<Font>("Fonts/PixelOperator");
        var bold = Resources.Load<Font>("Fonts/PixelOperator-Bold");
        Assert.IsNotNull(regular, "Fonts/PixelOperator must be importable");
        Assert.IsNotNull(bold, "Fonts/PixelOperator-Bold must be importable");

        var host = new GameObject("Studio HUD font test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            typeof(ShowMeTheRapDemo)
                .GetMethod("EnsureStudioHudPixelFonts", Private)
                .Invoke(demo, null);
            var regularField = (Font)typeof(ShowMeTheRapDemo)
                .GetField("studioHudPixelFont", Private).GetValue(demo);
            var boldField = (Font)typeof(ShowMeTheRapDemo)
                .GetField("studioHudPixelFontBold", Private).GetValue(demo);
            Assert.AreSame(regular, regularField);
            Assert.AreSame(bold, boldField);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }
}
