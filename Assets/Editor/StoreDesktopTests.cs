using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreDesktopTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Store desktop test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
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
    public void ChapterOneShelfContainsOnlyAvailableUniqueProducts()
    {
        Set("internetStudioActive", false);

        CollectionAssert.AreEqual(new[]
        {
            32, 34, 9, 10, 12, 13, 14, 15, 16, 17, 18, 19, 20,
            36, 37, 38, 46
        }, Call<List<int>>("BuildStoreCatalogItems"));
    }

    [Test]
    public void ChapterTwoShelfIncludesClassifiedAudioAndRejectsDuplicates()
    {
        Set("internetStudioActive", true);

        CollectionAssert.AreEqual(new[]
            { 22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
              39, 40, 41, 42, 43, 44, 45, 47, 48, 49, 50 },
            Call<List<int>>("BuildStoreCatalogItems"));
    }

    [Test]
    public void DesktopColumnsAndStatusStripNeverOverlap()
    {
        var categories = Call<Rect>("StoreDesktopCategoryPanelRect");
        var catalog = Call<Rect>("StoreDesktopCatalogPanelRect");
        var preview = Call<Rect>("StoreDesktopPreviewPanelRect");
        var advertisement = Call<Rect>("StoreDesktopAdvertisementPanelRect");
        var status = Call<Rect>("StoreDesktopStatusRect");

        Assert.Less(categories.xMax, catalog.xMin);
        Assert.Less(catalog.xMax, preview.xMin);
        Assert.Less(categories.yMax, status.yMin);
        Assert.Less(catalog.yMax, status.yMin);
        Assert.Less(preview.yMax, status.yMin);
        Assert.LessOrEqual(preview.xMax, 1180f);
        Assert.LessOrEqual(status.yMax, 708f);
        Assert.AreEqual(catalog.xMin, advertisement.xMin);
        Assert.AreEqual(preview.xMax, advertisement.xMax);
        Assert.Less(advertisement.yMax, status.yMin);
    }

    [Test]
    public void AdvertisementCategoryIsAlwaysSelectableButContainsNoProducts()
    {
        const int advertisementCategory = 8;
        Set("internetStudioActive", false);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        Assert.AreEqual(0, Call<int>("StoreDesktopCategoryCount", catalog,
            advertisementCategory));
        foreach (var index in catalog)
            Assert.IsFalse(Call<bool>("StoreDesktopItemMatchesCategory", index,
                advertisementCategory));
    }

    [Test]
    public void FullAudioBeatsAdvertiseAnAudioPreview()
    {
        Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", 13));
        Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", 32));
        Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", 12));
        Assert.IsFalse(Call<bool>("StoreDesktopCanPreview", 9));
    }

    [Test]
    public void BothCatVocalizersAppearInEffectsWithTheirSuppliedPreviews()
    {
        const int catVocalizer = 36;
        const int grumpyCatVocalizer = 37;
        Set("internetStudioActive", false);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        Assert.Contains(catVocalizer, catalog);
        Assert.Contains(grumpyCatVocalizer, catalog);
        Assert.AreEqual(5,
            Call<int>("StoreDesktopItemCategory", catVocalizer));
        Assert.AreEqual(4,
            Call<int>("StoreDesktopCategoryCount", catalog, 5));
        foreach (var index in new[] { catVocalizer, grumpyCatVocalizer })
        {
            Assert.AreEqual(5, Call<int>("StoreDesktopItemCategory", index));
            Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", index));
            Assert.IsNotNull(Call<AudioClip>("LoadStoreDesktopPreviewClip",
                index));
        }
        Assert.That(Call<AudioClip>("LoadStoreDesktopPreviewClip",
            grumpyCatVocalizer).length, Is.GreaterThan(2f));
        Assert.AreEqual(53, Get<bool[]>("storePurchased").Length);
        Assert.AreEqual(120, Get<int[]>("storePrices")[catVocalizer]);
        Assert.AreEqual(140, Get<int[]>("storePrices")[grumpyCatVocalizer]);
    }

    [Test]
    public void OiiaVocalizerPreviewPlaysTheCompleteOiiaCatPhrase()
    {
        const int oiiaVocalizer = 38;

        var preview = Call<AudioClip>("LoadStoreDesktopPreviewClip",
            oiiaVocalizer);

        Assert.IsNotNull(preview);
        Assert.AreEqual("OiiaCatVocalChop", preview.name);
        Assert.That(preview.length, Is.EqualTo(.88f).Within(.02f));
    }

    [Test]
    public void DogVocalizerAppearsInEffectsWithHuskyPreview()
    {
        const int dogVocalizer = 46;
        Set("internetStudioActive", false);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        Assert.Contains(dogVocalizer, catalog);
        Assert.AreEqual(5,
            Call<int>("StoreDesktopItemCategory", dogVocalizer));
        Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", dogVocalizer));
        var preview = Call<AudioClip>("LoadStoreDesktopPreviewClip",
            dogVocalizer);
        Assert.IsNotNull(preview);
        Assert.That(preview.length, Is.EqualTo(5.221f).Within(.02f));
        Assert.AreEqual(140, Get<int[]>("storePrices")[dogVocalizer]);
    }

    [Test]
    public void InternetAudioUsesSeparateBeatVocalAndSfxCategories()
    {
        foreach (var index in new[] { 24, 39, 40, 41, 45, 49 })
        {
            Assert.AreEqual(3, Call<int>("StoreDesktopItemCategory", index));
            Assert.AreEqual(MusicFileType.SFX,
                Call<MusicFileType>("StoreMixerMusicFileType", index));
        }

        foreach (var index in new[] { 25, 26, 50 })
        {
            Assert.AreEqual(2, Call<int>("StoreDesktopItemCategory", index));
            Assert.AreEqual(MusicFileType.Vocal,
                Call<MusicFileType>("StoreMixerMusicFileType", index));
        }

        foreach (var index in new[] { 42, 43, 44, 47, 48 })
        {
            Assert.AreEqual(1, Call<int>("StoreDesktopItemCategory", index));
            Assert.AreEqual(MusicFileType.Beat,
                Call<MusicFileType>("StoreMixerMusicFileType", index));
        }
    }
}
