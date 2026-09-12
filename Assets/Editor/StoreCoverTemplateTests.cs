using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreCoverTemplateTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Store cover template test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [Test]
    public void AllReusableCoverTemplatesAreImportedAtTheExpectedSize()
    {
        var names = new[]
        {
            "NetworkNight", "SubwayCrown", "VocalShards",
            "VinylNoir", "ChromeHeart", "CloudSignal"
        };
        foreach (var name in names)
        {
            var texture = Resources.Load<Texture2D>(
                $"UI/StoreCoverTemplates/{name}");
            Assert.IsNotNull(texture, name);
            Assert.AreEqual(1024, texture.width, name);
            Assert.AreEqual(576, texture.height, name);
        }
    }

    [Test]
    public void RuntimeCoverTitleUsesTheProductNameWithoutMetadata()
    {
        Assert.AreEqual("NET DROP 01",
            Call<string>("StoreDesktopCoverTitle", 22));
        Assert.AreEqual("MINI SKIRT",
            Call<string>("StoreDesktopCoverTitle", 25));
        Assert.AreEqual("UNTITLED",
            Call<string>("StoreDesktopCoverTitle", -1));
    }

    [Test]
    public void EveryProductMapsToOneOfTheReusableTemplates()
    {
        var names = typeof(ShowMeTheRapDemo).GetField("storeNames", Private)
            .GetValue(demo) as string[];
        Assert.IsNotNull(names);
        for (var index = 0; index < names.Length; index++)
        {
            var template = Call<int>("StoreDesktopCoverTemplateIndex", index);
            Assert.That(template, Is.InRange(0, 5), $"Store item {index}");
        }
    }
}
