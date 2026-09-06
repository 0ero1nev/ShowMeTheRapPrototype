using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreBeatCatalogTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Store Beat catalog test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("sfxSamplerUnlocked", true);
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

    private void Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [Test]
    public void CatalogOnlyShowsCompleteFullLengthUniqueBeats()
    {
        var visible = new List<int>();
        for (var storeIndex = 13; storeIndex < 53; storeIndex++)
            if (Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex))
                visible.Add(storeIndex);

        CollectionAssert.AreEqual(new[]
        {
            13, 14, 15, 16, 17, 18, 19, 20,
            22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
            32, 34, 39, 40, 41, 42, 43, 44, 45, 47, 48, 49, 50, 51, 52
        }, visible);
    }

    [Test]
    public void MissingOrganicStemsStayOutOfBeatCatalog()
    {
        Assert.IsFalse(Call<bool>("StoreMixerBeatContentAvailable", 33),
            "PROMISE is incomplete until both licensed stems are imported.");
        Assert.IsFalse(Call<bool>("StoreMixerBeatContentAvailable", 35),
            "GALAXY is incomplete until both licensed stems are imported.");

        foreach (var storeIndex in new[] { 24, 25, 26 })
            Assert.IsTrue(Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex),
                "Imported Internet vocal products should be sold in the catalog.");
    }

    [Test]
    public void VisibleCatalogHasNoDuplicateResourcePairs()
    {
        var resources = Get<string[]>("storeMixerBeatResources");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var slot = 0; slot < resources.Length; slot++)
        {
            var storeIndex = Call<int>("StoreMixerBeatStoreIndex", slot);
            if (!Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex))
                continue;
            var companion = (string)typeof(ShowMeTheRapDemo)
                .GetMethod("StoreMixerBeatCompanionResource",
                    BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { slot });
            Assert.IsTrue(seen.Add(resources[slot] + "\n" + (companion ?? "")),
                $"Store item {storeIndex} aliases an earlier audio product.");
        }
    }

    [Test]
    public void EveryVisibleBeatLoadsAnAudibleClip()
    {
        for (var storeIndex = 13; storeIndex < 53; storeIndex++)
        {
            if (!Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex))
                continue;
            var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);
            Assert.IsNotNull(clip, $"Store item {storeIndex} did not load.");
            Assert.GreaterOrEqual(clip.length, .9f,
                $"Store item {storeIndex} is too short to preview.");
        }
    }

    [Test]
    public void NewStutterLoopsKeepTheirAdvertisedTempoKeyAndDuration()
    {
        var expected = new[]
        {
            new { storeIndex = 47, key = "C" },
            new { storeIndex = 48, key = "B" }
        };
        var bpms = Get<int[]>("storeMixerBeatBpms");

        foreach (var item in expected)
        {
            var slot = Call<int>("StoreMixerBeatSlot", item.storeIndex);
            var clip = Call<AudioClip>("LoadStoreMixerBeatClip",
                item.storeIndex);
            Assert.AreEqual(125, bpms[slot]);
            Assert.AreEqual(item.key,
                Call<string>("StoreMixerBeatKey", slot));
            Assert.AreEqual(MusicFileType.Beat,
                Call<MusicFileType>("StoreMixerMusicFileType",
                    item.storeIndex));
            Assert.That(clip.length, Is.EqualTo(15.36f).Within(.02f));
        }
    }

    [Test]
    public void SpokenJapaneseOneShotIsAnAudibleSfxProduct()
    {
        const int storeIndex = 49;
        var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);

        Assert.AreEqual(0, Get<int[]>("storeMixerBeatBpms")[slot]);
        Assert.AreEqual(MusicFileType.SFX,
            Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
        Assert.That(clip.length, Is.EqualTo(3f).Within(.02f));
    }

    [Test]
    public void ImportedArcadeAndSceneEffectsAreVisibleSfxProducts()
    {
        const int firstStoreIndex = 58;
        const int productCount = 10;
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        for (var offset = 0; offset < productCount; offset++)
        {
            var storeIndex = firstStoreIndex + offset;
            var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
            var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);

            Assert.IsTrue(Call<bool>("StoreMixerBeatVisibleInCatalog",
                    storeIndex),
                $"Imported SFX store item {storeIndex} should be visible.");
            Assert.Contains(storeIndex, catalog,
                $"Imported SFX store item {storeIndex} should be sold in " +
                "the current chapter shop.");
            Assert.AreEqual(MusicFileType.SFX,
                Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
            Assert.AreEqual(3,
                Call<int>("StoreDesktopItemCategory", storeIndex));
            Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", storeIndex));
            Assert.AreEqual(storeIndex,
                Call<int>("StoreMixerBeatStoreIndex", slot));
            Assert.IsNotNull(clip);
            Assert.GreaterOrEqual(clip.length, .25f);
            Assert.DoesNotThrow(() =>
                Call<bool>("RegisterPurchasedStoreMixerBeatLoaded",
                    storeIndex));
        }
    }

    [Test]
    public void SfxProductsStayHiddenUntilFeatUnlocksTheSampler()
    {
        Set("sfxSamplerUnlocked", false);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        foreach (var storeIndex in catalog)
            Assert.IsFalse(Call<bool>("IsStoreOneShotSfxIndex", storeIndex));
        Assert.IsFalse(catalog.Contains(58));

        Set("sfxSamplerUnlocked", true);
        catalog = Call<List<int>>("BuildStoreCatalogItems");
        Assert.Contains(58, catalog);
    }

    [Test]
    public void StoreCatalogArraysStayAlignedAfterSfxExpansion()
    {
        Assert.AreEqual(69, Get<string[]>("storeNames").Length);
        Assert.AreEqual(69, Get<string[]>("storeNamesEnglish").Length);
        Assert.AreEqual(69, Get<string[]>("storeDescriptions").Length);
        Assert.AreEqual(69,
            Get<string[]>("storeDescriptionsEnglish").Length);
        Assert.AreEqual(69, Get<int[]>("storePrices").Length);
        Assert.AreEqual(69, Get<bool[]>("storePurchased").Length);
        Assert.AreEqual(50,
            Call<int>("StoreMixerBeatSlot", 67));
        Assert.AreEqual(51,
            Get<string[]>("storeMixerBeatResources").Length);
        Assert.AreEqual(51,
            Get<string[]>("storeMixerBeatFileNames").Length);
        Assert.AreEqual(51, Get<int[]>("storeMixerBeatBpms").Length);
    }

    [Test]
    public void MacrathHardcoreIsAnAudibleFullVocalProduct()
    {
        const int storeIndex = 50;
        var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);

        Assert.AreEqual(0, Get<int[]>("storeMixerBeatBpms")[slot]);
        Assert.AreEqual(MusicFileType.Vocal,
            Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
        Assert.That(clip.length, Is.EqualTo(10.16f).Within(.03f));
    }

    [Test]
    public void EmoRapCompletePhraseIsAnAudibleFullVocalProduct()
    {
        const int storeIndex = 51;
        var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);

        Assert.AreEqual(0, Get<int[]>("storeMixerBeatBpms")[slot]);
        Assert.AreEqual(MusicFileType.Vocal,
            Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
        Assert.That(clip.length, Is.EqualTo(10.10f).Within(.03f));
        Assert.DoesNotThrow(() =>
            Call<bool>("RegisterPurchasedStoreMixerBeatLoaded", storeIndex));
        var file = Call<MusicFileData>("FindMusicFile",
            $"store_mixer_beat_{slot + 1:00}");
        Assert.IsNotNull(file);
        Assert.AreEqual(68f, file.energy);
        Assert.AreEqual(18f, file.chaos);
        Assert.AreEqual(72f, file.darkness);
        Assert.AreEqual(56f, file.aggression);
    }

    [Test]
    public void EmoRapClearSungPhraseIsAnAudibleFullVocalProduct()
    {
        const int storeIndex = 52;
        var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);

        Assert.AreEqual(0, Get<int[]>("storeMixerBeatBpms")[slot]);
        Assert.AreEqual(MusicFileType.Vocal,
            Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
        Assert.That(clip.length, Is.EqualTo(8.8f).Within(.03f));
        Assert.DoesNotThrow(() =>
            Call<bool>("RegisterPurchasedStoreMixerBeatLoaded", storeIndex));
        var file = Call<MusicFileData>("FindMusicFile",
            $"store_mixer_beat_{slot + 1:00}");
        Assert.IsNotNull(file);
        Assert.AreEqual("Emo Rap Clear Sung Phrase 8.8s.wav", file.displayName);
        Assert.AreEqual(62f, file.energy);
        Assert.AreEqual(12f, file.chaos);
        Assert.AreEqual(68f, file.darkness);
        Assert.AreEqual(42f, file.aggression);
    }

    [Test]
    public void LegacyCrateDropPurchaseMigratesToTheSingleCanonicalEntry()
    {
        var purchased = Get<bool[]>("storePurchased");
        purchased[21] = true;

        Call("MigrateRetiredStoreBeatPurchases");

        Assert.IsFalse(purchased[21]);
        Assert.IsTrue(purchased[23]);
        Assert.IsNull(Get<string[]>("storeMixerBeatResources")[8],
            "The retired slot must never load the canonical file a second time.");
    }
}
