using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreImportedAudioTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Imported store audio test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("sfxSamplerUnlocked", true);
        Set("internetStudioActive", false);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [Test]
    public void NewAudioKeepsLegacyIndicesAndUsesRequestedCategories()
    {
        Assert.AreEqual(76, Get<bool[]>("storePurchased").Length);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        foreach (var storeIndex in new[] { 69, 70, 71, 72 })
            Assert.Contains(storeIndex, catalog);

        Assert.AreEqual(MusicFileType.SFX,
            Call<MusicFileType>("StoreMixerMusicFileType", 69));
        Assert.AreEqual(MusicFileType.Vocal,
            Call<MusicFileType>("StoreMixerMusicFileType", 70));
        Assert.AreEqual(MusicFileType.SFX,
            Call<MusicFileType>("StoreMixerMusicFileType", 71));
        Assert.AreEqual(MusicFileType.SFX,
            Call<MusicFileType>("StoreMixerMusicFileType", 72));

        Assert.AreEqual(51, Call<int>("StoreMixerBeatSlot", 69));
        Assert.AreEqual(52, Call<int>("StoreMixerBeatSlot", 70));
        Assert.AreEqual(53, Call<int>("StoreMixerBeatSlot", 71));
        Assert.AreEqual(54, Call<int>("StoreMixerBeatSlot", 72));
        Assert.AreEqual(67, Call<int>("StoreMixerBeatStoreIndex", 50));
        Assert.IsFalse(Call<bool>("IsStoreMixerBeatIndex", 68),
            "The existing voice changer index must not become an audio slot.");
    }

    [TestCase(69, 1.714286f)]
    [TestCase(70, 23.04f)]
    [TestCase(71, .826304f)]
    [TestCase(72, 1.671859f)]
    public void ImportedClipsAreAvailableAtTheirFullLength(int storeIndex,
        float expectedSeconds)
    {
        Assert.IsTrue(Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex));
        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);
        Assert.IsNotNull(clip);
        Assert.That(clip.length, Is.EqualTo(expectedSeconds).Within(.02f));
    }

    [Test]
    public void ChineseStoreUsesBeatInsteadOfTheOldRhythmLabel()
    {
        Set("uiLanguageIndex", 0);
        StringAssert.StartsWith("Beat · ",
            Call<string>("StoreDesktopItemMeta", 32));
    }
}
