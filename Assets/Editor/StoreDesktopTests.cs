using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreDesktopTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [MenuItem("Tools/Rap Or Die/Run Store Vibe Preview Tests")]
    public static void RunVibePreviewTestsFromMenu()
    {
        var tests = new StoreDesktopTests();
        tests.SetUp();
        try
        {
            tests.PreviewDeckShowsOnlyTheThreeHighestVibeScores();
            tests.UnownedPreviewUsesPurchasedAuthoredVibeProfile();
            tests.EngineRoomPreviewUsesAuthoredPurchasedVibes();
            tests.GuitarTrapPreviewShowsItsEmotionalCharacter();
            tests.StoreMixerCatalogHasClearVibeSignatures();
            tests.StoreGenrePairsResolveAsAdvertised();
            tests.StoreMixDifficultyRemainsPlayable();
            Debug.Log("StoreDesktopTests: 7/7 store Vibe preview tests passed.");
            EditorUtility.DisplayDialog("Store Vibe preview",
                "7/7 store Vibe preview tests passed.", "OK");
        }
        finally
        {
            tests.TearDown();
        }
    }

    [MenuItem("Tools/Rap Or Die/Audit Store Mix Difficulty")]
    public static void AuditStoreMixDifficultyFromMenu()
    {
        var tests = new StoreDesktopTests();
        tests.SetUp();
        try
        {
            var report = tests.BuildStoreMixDifficultyReport();
            var reportDirectory = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Reports"));
            Directory.CreateDirectory(reportDirectory);
            File.WriteAllText(Path.Combine(reportDirectory,
                "StoreMixDifficultyLatest.txt"), report);
            Debug.Log(report);
        }
        finally
        {
            tests.TearDown();
        }
    }

    [MenuItem("Tools/Rap Or Die/Run Voice Changer Hot Reload Tests")]
    public static void RunVoiceChangerHotReloadTestsFromMenu()
    {
        var tests = new StoreDesktopTests();
        tests.SetUp();
        try
        {
            tests.HotReloadRepairsPurchasedVoiceChangerAndAcceptedHeartbreak();
            tests.ExistingCareerPurchaseSurvivesTransientEmptyReloadArray();
            Debug.Log("StoreDesktopTests: 2/2 voice changer hot-reload " +
                      "tests passed.");
        }
        finally
        {
            tests.TearDown();
        }
    }

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Store desktop test");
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
    public void StoreSedativeAndContactBaseDrugUseSeparateInventories()
    {
        Set("cash", 1000);
        Assert.IsFalse(Call<bool>("StoreFoodUnlocked"));
        Assert.IsFalse(Call<bool>("TryPurchaseStoreFood", 0));
        Assert.AreEqual(1000, Get<int>("cash"));

        Set("internetChallengeContactUnlocked", true);
        Assert.IsTrue(Call<bool>("StoreFoodUnlocked"));
        var foodIndex = Get<string[]>("storeNames").Length;
        CollectionAssert.Contains(Call<List<int>>("BuildStoreCatalogItems"),
            foodIndex);
        Assert.IsTrue(Call<bool>("StoreDesktopItemMatchesCategory",
            foodIndex, 8));
        Assert.IsTrue(Call<bool>("TryPurchaseStoreFood", 0));
        Assert.AreEqual(980, Get<int>("cash"));
        Assert.AreEqual(1, Get<int[]>("storeFoodInventory")[0]);
        Assert.IsTrue(Call<bool>("StoreDesktopItemMatchesCategory",
            foodIndex, 7));
        Assert.IsTrue(Call<bool>("TryPurchaseStoreFood", 4));
        Assert.AreEqual(480, Get<int>("cash"));
        Assert.AreEqual(1, Get<int[]>("storeFoodInventory")[4]);
        Assert.AreEqual(0, Get<DrugInventory>("drugInventory").ownedCount);
        Assert.IsFalse(Call<bool>("TryPurchaseStoreFood", 4));
        Assert.AreEqual(480, Get<int>("cash"));
        Set("cash", 500);
        Assert.IsTrue(Call<bool>("TryPurchasePills", 1));
        Assert.AreEqual(1, Get<DrugInventory>("drugInventory").ownedCount);
        Assert.AreEqual(1, Get<int[]>("storeFoodInventory")[4]);
    }

    [Test]
    public void ChapterOneShelfContainsOnlyAvailableUniqueProducts()
    {
        Set("internetStudioActive", false);

        CollectionAssert.AreEqual(new[]
        {
            32, 34, 9, 10, 12, 13, 14, 15, 16, 17, 18, 19, 20,
            24, 36, 37, 38, 39, 40, 41, 45, 46, 49,
            53, 54, 55, 56, 57,
            58, 59, 60, 61, 62, 63, 64, 65, 66, 67,
            69, 70, 71, 72, 74, 75
        }, Call<List<int>>("BuildStoreCatalogItems"));
    }

    [Test]
    public void ChapterTwoShelfIncludesClassifiedAudioAndRejectsDuplicates()
    {
        Set("internetStudioActive", true);

        CollectionAssert.AreEqual(new[]
            { 22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
              36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46,
              47, 48, 49, 50, 51, 52,
              57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67,
              69, 71, 72, 73, 74, 75 },
            Call<List<int>>("BuildStoreCatalogItems"));
    }

    [Test]
    public void EveryEffectProductIsSharedByBothChapterStores()
    {
        foreach (var index in new[] { 7, 36, 37, 38, 46, 68 })
            Assert.IsTrue(Call<bool>("StoreItemSharedBetweenChapters", index),
                $"Effect {index} must be available in both chapters once its own unlock condition is met.");

        // The voice changer keeps its story reveal, but chapter selection must
        // not hide it after that reveal has happened.
        Set("heartbreakDialogueStep", 4);
        var choices = Get<int[]>("heartbreakDialogueChoices");
        for (var index = 0; index < choices.Length; index++) choices[index] = 0;
        Set("heartbreakDialogueRevealCount", 99);
        Set("internetStudioActive", false);
        var chapterOne = Call<List<int>>("BuildStoreCatalogItems");
        Set("internetStudioActive", true);
        var chapterTwo = Call<List<int>>("BuildStoreCatalogItems");
        foreach (var index in new[] { 36, 37, 38, 46, 68 })
        {
            Assert.Contains(index, chapterOne);
            Assert.Contains(index, chapterTwo);
        }
    }

    [Test]
    public void EverySfxProductIsSharedByBothChapterStores()
    {
        Set("internetStudioActive", false);
        var chapterOne = Call<List<int>>("BuildStoreCatalogItems");
        Set("internetStudioActive", true);
        var chapterTwo = Call<List<int>>("BuildStoreCatalogItems");

        for (var index = 0; index < Get<string[]>("storeNames").Length;
             index++)
        {
            if (!Call<bool>("IsStoreOneShotSfxIndex", index)) continue;
            Assert.Contains(index, chapterOne,
                $"SFX {index} is missing from chapter one.");
            Assert.Contains(index, chapterTwo,
                $"SFX {index} is missing from chapter two.");
        }
    }

    [Test]
    public void FahTimbreIsSoldInBothChaptersAndUnlocksTheRealSample()
    {
        const int storeIndex = 74;
        const int instrumentIndex = 10;
        Set("internetStudioActive", false);
        Assert.Contains(storeIndex,
            Call<List<int>>("BuildStoreCatalogItems"));
        Set("internetStudioActive", true);
        Assert.Contains(storeIndex,
            Call<List<int>>("BuildStoreCatalogItems"));
        Assert.AreEqual("fah", Get<string[]>("melodyInstrumentNames")
            [instrumentIndex]);
        Assert.IsFalse(Get<bool[]>("melodyInstrumentUnlocked")
            [instrumentIndex]);
        Assert.IsNotNull(Resources.Load<AudioClip>(
            "Audio/Instruments/Fah"));

        Set("cash", 120);
        Call("BuyStoreItem", storeIndex);
        Assert.IsTrue(Get<bool[]>("storePurchased")[storeIndex]);
        Assert.IsTrue(Get<bool[]>("melodyInstrumentUnlocked")
            [instrumentIndex]);
        Assert.AreEqual(instrumentIndex, Get<int>("melodyInstrument"));
    }

    [Test]
    public void ThudIsAnAudibleSharedStoreSfx()
    {
        const int storeIndex = 75;
        Set("internetStudioActive", false);
        Assert.Contains(storeIndex,
            Call<List<int>>("BuildStoreCatalogItems"));
        Set("internetStudioActive", true);
        Assert.Contains(storeIndex,
            Call<List<int>>("BuildStoreCatalogItems"));
        Assert.IsTrue(Call<bool>("IsStoreOneShotSfxIndex", storeIndex));
        Assert.AreEqual(MusicFileType.SFX,
            Call<MusicFileType>("StoreMixerMusicFileType", storeIndex));
        Assert.AreEqual(55, Call<int>("StoreMixerBeatSlot", storeIndex));
        var clip = Call<AudioClip>("LoadStoreDesktopPreviewClip", storeIndex);
        Assert.IsNotNull(clip);
        Assert.That(clip.length, Is.EqualTo(3.108f).Within(.02f));
        Assert.AreEqual(80, Get<int[]>("storePrices")[storeIndex]);
    }

    [Test]
    public void Startup1995BellAppearsOnlyInChapterTwoAndUnlocksOnPurchase()
    {
        const int storeIndex = 73;
        const int instrumentIndex = 9;
        Set("internetStudioActive", false);
        Assert.IsFalse(Call<List<int>>("BuildStoreCatalogItems")
            .Contains(storeIndex));

        Set("internetStudioActive", true);
        Assert.Contains(storeIndex,
            Call<List<int>>("BuildStoreCatalogItems"));
        Assert.AreEqual(180, Get<int[]>("storePrices")[storeIndex]);
        Assert.IsFalse(Get<bool[]>("melodyInstrumentUnlocked")
            [instrumentIndex]);
        Assert.IsTrue(Call<bool>("StoreDesktopCanPreview", storeIndex));

        Set("melodyInstrument", 8);
        var preview = Call<AudioClip>("LoadStoreDesktopPreviewClip",
            storeIndex);
        Assert.IsNotNull(preview);
        Assert.AreEqual(8, Get<int>("melodyInstrument"),
            "Store preview must preserve the selected timbre.");
        var samples = new float[preview.samples];
        Assert.IsTrue(preview.GetData(samples, 0));
        var peak = 0f;
        foreach (var sample in samples)
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        Assert.Greater(peak, .001f);

        Set("cash", 180);
        Call("BuyStoreItem", storeIndex);
        Assert.AreEqual(0, Get<int>("cash"));
        Assert.IsTrue(Get<bool[]>("storePurchased")[storeIndex]);
        Assert.IsTrue(Get<bool[]>("melodyInstrumentUnlocked")
            [instrumentIndex]);
        Assert.AreEqual(instrumentIndex, Get<int>("melodyInstrument"));
    }

    [Test]
    public void DesktopColumnsAndStatusStripNeverOverlap()
    {
        var categories = Call<Rect>("StoreDesktopCategoryPanelRect");
        var catalog = Call<Rect>("StoreDesktopCatalogPanelRect");
        var preview = Call<Rect>("StoreDesktopPreviewPanelRect");
        var status = Call<Rect>("StoreDesktopStatusRect");

        Assert.Less(categories.xMax, catalog.xMin);
        Assert.Less(catalog.xMax, preview.xMin);
        Assert.Less(categories.yMax, status.yMin);
        Assert.Less(catalog.yMax, status.yMin);
        Assert.Less(preview.yMax, status.yMin);
        Assert.LessOrEqual(preview.xMax, 1180f);
        Assert.LessOrEqual(status.yMax, 708f);
    }

    [Test]
    public void ProductCardTextRowsDoNotOverlap()
    {
        var card = new Rect(0f, 0f, 244f * 1180f / 1600f,
            251f * 708f / 900f);
        var cover = Call<Rect>("StoreDesktopProductCoverRect", card);
        var name = Call<Rect>("StoreDesktopProductNameRect", card);
        var meta = Call<Rect>("StoreDesktopProductMetaRect", card);
        var price = Call<Rect>("StoreDesktopProductPriceRect", card);

        Assert.Less(cover.yMax, name.yMin);
        Assert.Less(name.yMax, meta.yMin);
        Assert.Less(meta.yMax, price.yMin);
        Assert.LessOrEqual(price.yMax, card.yMax);
        Assert.That(name.height, Is.GreaterThanOrEqualTo(40f));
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
        Assert.AreEqual(76, Get<bool[]>("storePurchased").Length);
        Assert.AreEqual(120, Get<int[]>("storePrices")[catVocalizer]);
        Assert.AreEqual(140, Get<int[]>("storePrices")[grumpyCatVocalizer]);
    }

    [Test]
    public void VoiceChangerCostsThreeHundredAndUnlocksVoiceMod()
    {
        const int voiceChanger = 68;
        const string mixerGuideKey =
            "show_me_the_rap.heartbreak_voice_fx_mixer_guide_dismissed";
        PlayerPrefs.SetInt(mixerGuideKey, 1);
        Set("showingPrologue", false);
        Set("internetStudioActive", false);
        Set("heartbreakDialogueStep", 4);
        var choices = Get<int[]>("heartbreakDialogueChoices");
        for (var index = 0; index < choices.Length; index++) choices[index] = 0;
        Set("heartbreakDialogueRevealCount", 99);
        var catalog = Call<List<int>>("BuildStoreCatalogItems");

        Assert.Contains(voiceChanger, catalog);
        Assert.AreEqual(5,
            Call<int>("StoreDesktopItemCategory", voiceChanger));
        Assert.AreEqual(300, Get<int[]>("storePrices")[voiceChanger]);
        Assert.IsFalse(Call<bool>("VoiceChangerUnlocked"));

        Set("cash", 300);
        Set("storeOpen", true);
        Set("hyperVocalEnabled", true);
        Call("BuyStoreItem", voiceChanger);

        Assert.IsTrue(Call<bool>("VoiceChangerUnlocked"));
        Assert.AreEqual(0, Get<int>("cash"));
        Assert.IsFalse(Get<bool>("hyperVocalEnabled"));
        Assert.IsFalse(Get<bool>("storeOpen"));
        Assert.IsTrue(Call<bool>("ShouldShowVoiceChangerStudioDevice"));
        Assert.AreEqual(0, PlayerPrefs.GetInt(mixerGuideKey, 0));
        PlayerPrefs.DeleteKey(mixerGuideKey);
    }

    [Test]
    public void VoiceChangerDeviceOpensMixerAndPointsOutVoiceFx()
    {
        const string mixerGuideKey =
            "show_me_the_rap.heartbreak_voice_fx_mixer_guide_dismissed";
        PlayerPrefs.DeleteKey(mixerGuideKey);
        try
        {
            Get<bool[]>("storePurchased")[68] = true;
            Set("showingPrologue", false);
            Set("internetStudioActive", false);

            Assert.IsTrue(Call<bool>("ShouldShowVoiceChangerStudioDevice"));
            Call("OpenVoiceChangerMixerFromStudio");

            Assert.AreEqual("Mix", Get<object>("stage").ToString());
            Assert.IsTrue(Call<bool>("ShouldShowHeartbreakVoiceFxMixerGuide"));
            Call("AcknowledgeHeartbreakVoiceFxMixerGuide");
            Assert.IsFalse(Call<bool>("ShouldShowHeartbreakVoiceFxMixerGuide"));
        }
        finally
        {
            PlayerPrefs.DeleteKey(mixerGuideKey);
        }
    }

    [Test]
    public void HotReloadRepairsPurchasedVoiceChangerAndAcceptedHeartbreak()
    {
        const string mixerGuideKey =
            "show_me_the_rap.heartbreak_voice_fx_mixer_guide_dismissed";
        var hadMixerGuidePreference = PlayerPrefs.HasKey(mixerGuideKey);
        var mixerGuidePreference = PlayerPrefs.GetInt(mixerGuideKey, 0);
        PlayerPrefs.SetInt(mixerGuideKey, 1);
        try
        {
            Set("showingPrologue", false);
            Set("internetStudioActive", false);
            Set("studioTaskAccepted", true);
            Set("briefIndex", 3);
            Set("producerCollabActive", false);
            Set("dissStoryComplete", true);
            var completed = Get<bool[]>("completedTasks");
            completed[0] = true;
            completed[1] = true;
            completed[2] = true;
            completed[3] = false;
            Get<bool[]>("storePurchased")[68] = false;
            Set("heartbreakDialogueStep", 0);
            var choices = Get<int[]>("heartbreakDialogueChoices");
            for (var index = 0; index < choices.Length; index++)
                choices[index] = -1;
            Set("heartbreakDialogueRevealCount", 0);

            Call("RepairVoiceChangerOwnershipFromDurableEvidence");
            Call("RepairAcceptedHeartbreakDialogueCheckpoint");

            Assert.IsTrue(Call<bool>("VoiceChangerUnlocked"));
            Assert.IsTrue(Call<bool>("HeartbreakIntroComplete"));
            Assert.IsTrue(Call<bool>("ShouldShowVoiceChangerStudioDevice"));
        }
        finally
        {
            if (hadMixerGuidePreference)
                PlayerPrefs.SetInt(mixerGuideKey, mixerGuidePreference);
            else
                PlayerPrefs.DeleteKey(mixerGuideKey);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ExistingCareerPurchaseSurvivesTransientEmptyReloadArray()
    {
        var current = new bool[76];
        var existing = new bool[76];
        existing[68] = true;
        existing[21] = true;

        Call("PreservePurchasedStoreItems", current, existing);

        Assert.IsTrue(current[68]);
        Assert.IsFalse(current[21],
            "The retired duplicate slot must remain eligible for migration.");
    }

    [Test]
    public void VoiceChangerAppearsOnlyWhenHeartbreakArrives()
    {
        const int voiceChanger = 68;
        Set("internetStudioActive", false);

        Assert.IsFalse(Call<List<int>>("BuildStoreCatalogItems")
            .Contains(voiceChanger));

        Set("heartbreakDialogueStep", 4);
        var choices = Get<int[]>("heartbreakDialogueChoices");
        for (var index = 0; index < choices.Length; index++) choices[index] = 0;
        Set("heartbreakDialogueRevealCount", 99);

        Assert.IsTrue(Call<List<int>>("BuildStoreCatalogItems")
            .Contains(voiceChanger));
    }

    [Test]
    public void HeartbreakGuideTakesThePlayerToTheNewVoiceChanger()
    {
        const string guideKey =
            "show_me_the_rap.heartbreak_voice_fx_guide_dismissed_v2";
        PlayerPrefs.DeleteKey(guideKey);
        try
        {
            Set("showingPrologue", false);
            Set("titleScreenOpen", false);
            Set("studioTaskAccepted", true);
            Set("briefIndex", 3);
            Set("heartbreakDialogueStep", 4);
            var choices = Get<int[]>("heartbreakDialogueChoices");
            for (var index = 0; index < choices.Length; index++)
                choices[index] = 0;
            Set("heartbreakDialogueRevealCount", 99);
            var input = new Event { type = EventType.MouseDown, button = 0 };

            Assert.IsTrue(Call<bool>("HandleTaskEquipmentGuideInput",
                input));
            Assert.IsTrue(Get<bool>("storeOpen"));
            Assert.AreEqual(5, Get<int>("storeCategory"));
            Assert.AreEqual(68, Get<int>("storeSelectedItem"));
            Assert.IsFalse(Call<bool>("VoiceChangerUnlocked"));
        }
        finally
        {
            PlayerPrefs.DeleteKey(guideKey);
        }
    }

    [Test]
    public void FeatGuideOpensSfxSamplerWithoutBorrowingHeartbreakVoiceFx()
    {
        const string guideKey =
            "show_me_the_rap.producer_feat_sfx_guide_dismissed";
        PlayerPrefs.DeleteKey(guideKey);
        try
        {
            Set("showingPrologue", false);
            Set("titleScreenOpen", false);
            Set("studioTaskAccepted", true);
            Set("briefIndex", 3);
            Set("producerCollabActive", true);
            Set("sfxSamplerUnlocked", true);
            Set("firstChapterMusicLibraryLoaded", true);
            var input = new Event { type = EventType.MouseDown, button = 0 };

            Assert.IsFalse(Call<bool>("HeartbreakVoiceFxShoppingRequired"));
            Assert.IsFalse(Call<bool>("ShouldShowHeartbreakVoiceFxGuide"));
            Assert.IsTrue(Call<bool>("ShouldShowProducerFeatSfxGuide"));
            Assert.IsTrue(Call<bool>("HandleTaskEquipmentGuideInput", input));
            Assert.IsTrue(Get<bool>("sfxSamplerDesktopOpen"),
                "The FEAT equipment guide must open the SFX sampler.");
            Assert.IsFalse(Get<bool>("storeOpen"),
                "FEAT must not open the store's vocal-effects category.");
            Assert.AreEqual(0, Call<int>("TaskGuidedStoreCategory"));
            Assert.AreEqual(-1, Call<int>("TaskGuidedStoreSelectedItem"));
        }
        finally
        {
            PlayerPrefs.DeleteKey(guideKey);
        }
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

    [Test]
    public void BeatAndVocalCardsExposeStyleAndMoodMetadata()
    {
        Set("uiLanguageIndex", 0);
        StringAssert.Contains("暗黑 TRAP",
            Call<string>("StoreDesktopCreativeMeta", 13));
        StringAssert.Contains("紧张 / 强势",
            Call<string>("StoreDesktopCreativeMeta", 13));
        StringAssert.Contains("BOOM BAP / JAZZ",
            Call<string>("StoreDesktopCreativeMeta", 54));
        StringAssert.Contains("脆弱 / 忧郁",
            Call<string>("StoreDesktopCreativeMeta", 51));
        Assert.AreEqual("风格 // EMO RAP",
            Call<string>("StoreDesktopStyleMeta", 51));
        Assert.AreEqual("情感 // 脆弱 / 忧郁",
            Call<string>("StoreDesktopMoodMeta", 51));

        Set("uiLanguageIndex", 1);
        Assert.AreEqual("STYLE EMO RAP · MOOD VULNERABLE / MELANCHOLIC",
            Call<string>("StoreDesktopCreativeMeta", 51));
        Assert.AreEqual("STYLE // EMO RAP",
            Call<string>("StoreDesktopStyleMeta", 51));
        Assert.AreEqual("MOOD // VULNERABLE / MELANCHOLIC",
            Call<string>("StoreDesktopMoodMeta", 51));
        Assert.AreEqual("", Call<string>("StoreDesktopCreativeMeta", 57));
    }

    [Test]
    public void PreviewDeckShowsOnlyTheThreeHighestVibeScores()
    {
        var profile = new VibeProfile
        {
            emotional = 22f,
            dreamy = 71f,
            dark = 48f,
            energetic = 83f,
            aggressive = 18f,
            catchy = 62f,
            digital = 33f,
            oldSchool = 12f
        };

        CollectionAssert.AreEqual(new[] { 3, 1, 5 },
            Call<int[]>("StoreDesktopTopVibeIndices", profile));
    }

    [Test]
    public void UnownedPreviewUsesPurchasedAuthoredVibeProfile()
    {
        const int crateDrop06StoreIndex = 18;

        var profile = Call<VibeProfile>("StoreDesktopVibeProfile",
            crateDrop06StoreIndex);

        Assert.That(profile.energetic, Is.GreaterThanOrEqualTo(85f));
        Assert.That(profile.dark, Is.GreaterThanOrEqualTo(78f));
        Assert.That(profile.catchy, Is.GreaterThanOrEqualTo(72f));
        CollectionAssert.AreEqual(new[] { 3, 2, 5 },
            Call<int[]>("StoreDesktopTopVibeIndices", profile));
    }

    [Test]
    public void EngineRoomPreviewUsesAuthoredPurchasedVibes()
    {
        const int engineRoomStoreIndex = 44;
        Assert.AreEqual(
            "Audio/StoreBeats/KMRBI_GHS_140_songstarter_loop_engineroom_G#m",
            Call<string>("StoreDesktopVibeResourcePath",
                engineRoomStoreIndex));

        var profile = Call<VibeProfile>("StoreDesktopVibeProfile",
            engineRoomStoreIndex);
        Assert.IsNotNull(profile);
        Assert.That(profile.energetic, Is.GreaterThanOrEqualTo(88f));
        Assert.That(profile.dark, Is.GreaterThanOrEqualTo(82f));
        Assert.That(profile.aggressive, Is.GreaterThanOrEqualTo(66f));
        CollectionAssert.AreEqual(new[] { 3, 2, 4 },
            Call<int[]>("StoreDesktopTopVibeIndices", profile));
    }

    [Test]
    public void WhirlyPianoAndMiniSkirtHookResolveAsHyperpop()
    {
        var beat = new MusicFileData { id = "store_mixer_beat_31" };
        var vocal = new MusicFileData { id = "store_mixer_beat_13" };
        Call("PopulateStoreMixerBeatMetadata", beat, 47, 30);
        Call("PopulateStoreMixerBeatMetadata", vocal, 25, 12);

        Assert.That(beat.vibeProfile.digital, Is.GreaterThanOrEqualTo(90f));
        Assert.That(beat.vibeProfile.catchy, Is.GreaterThanOrEqualTo(90f));
        var mix = FinalVibeResolver.Resolve(new[] { beat, vocal });
        Assert.AreEqual(SongGenre.Hyperpop,
            SongGenreResolver.Resolve(mix).genre);
    }

    [Test]
    public void StoreMixerCatalogHasClearVibeSignatures()
    {
        var beatCount = 0;
        var vocalCount = 0;
        var sfxCount = 0;
        for (var storeIndex = 13;
             storeIndex <= Get<int>("StoreThudSfxIndex"); storeIndex++)
        {
            if (!Call<bool>("IsStoreMixerBeatIndex", storeIndex)) continue;
            var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
            var material = new MusicFileData
                { id = $"store_mixer_beat_{slot + 1:00}" };
            Call("PopulateStoreMixerBeatMetadata", material, storeIndex, slot);
            if (material.type == MusicFileType.Beat) beatCount++;
            else if (material.type == MusicFileType.Vocal) vocalCount++;
            else if (material.type == MusicFileType.SFX) sfxCount++;
            Assert.IsNotNull(material.vibeProfile,
                $"Store item {storeIndex} has no Vibe profile.");
            var values = material.vibeProfile.ToArray();
            Assert.That(values.Count(value => value >= 65f),
                Is.GreaterThanOrEqualTo(2),
                $"Store item {storeIndex} lacks a clear pair of Vibes.");
            Assert.That(values.Count(value => value > 22f),
                Is.LessThanOrEqualTo(3),
                $"Store item {storeIndex} has too many competing Vibes.");
        }
        Assert.Greater(beatCount, 0);
        Assert.Greater(vocalCount, 0);
        Assert.Greater(sfxCount, 0);
    }

    [Test]
    public void StoreGenrePairsResolveAsAdvertised()
    {
        AssertStoreMixGenre(SongGenre.Trap, 13, 25);
        AssertStoreMixGenre(SongGenre.Hyperpop, 47, 25);
        AssertStoreMixGenre(SongGenre.EmoRap, 23, 51);
        AssertStoreMixGenre(SongGenre.BoomBap, 34, 55);
        AssertStoreMixGenre(SongGenre.JazzHipHop, 53, 55);
        AssertStoreMixGenre(SongGenre.Rage, 19, 26);
        AssertStoreMixGenre(SongGenre.Drill, 42, 50);
    }

    private void AssertStoreMixGenre(SongGenre expected, int beatIndex,
        int vocalIndex)
    {
        var beatSlot = Call<int>("StoreMixerBeatSlot", beatIndex);
        var vocalSlot = Call<int>("StoreMixerBeatSlot", vocalIndex);
        var beat = new MusicFileData
            { id = $"store_mixer_beat_{beatSlot + 1:00}" };
        var vocal = new MusicFileData
            { id = $"store_mixer_beat_{vocalSlot + 1:00}" };
        Call("PopulateStoreMixerBeatMetadata", beat, beatIndex, beatSlot);
        Call("PopulateStoreMixerBeatMetadata", vocal, vocalIndex,
            vocalSlot);
        var mix = FinalVibeResolver.Resolve(new[] { beat, vocal });
        Assert.AreEqual(expected, SongGenreResolver.Resolve(mix).genre,
            $"Store Beat {beatIndex} + Vocal {vocalIndex}");
    }

    internal string BuildStoreMixDifficultyReport()
    {
        var beats = new List<(int index, MusicFileData file)>();
        var vocals = new List<(int index, MusicFileData file)>();
        var effects = new List<MusicFileData>();
        for (var storeIndex = 13;
             storeIndex <= Get<int>("StoreThudSfxIndex"); storeIndex++)
        {
            if (!Call<bool>("IsStoreMixerBeatIndex", storeIndex)) continue;
            var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
            var file = new MusicFileData
                { id = $"store_mixer_beat_{slot + 1:00}" };
            Call("PopulateStoreMixerBeatMetadata", file, storeIndex, slot);
            file.clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);
            if (file.type == MusicFileType.Beat)
            {
                file.beatProduction = BeatProductionScoringPolicy.Analyze(
                    new[] { file });
                beats.Add((storeIndex, file));
            }
            else if (file.type == MusicFileType.Vocal)
            {
                file.vocalProduction = VocalProductionScoringPolicy.Analyze(
                    new[] { file }, null);
                vocals.Add((storeIndex, file));
            }
            else if (file.type == MusicFileType.SFX) effects.Add(file);
        }

        var pairCount = new Dictionary<SongGenre, int>();
        var tierCounts = new Dictionary<SongGenre, int[]>();
        var allTierCounts = new int[4];
        var genreBeats = new Dictionary<SongGenre, HashSet<int>>();
        var genreVocals = new Dictionary<SongGenre, HashSet<int>>();
        var retained = new List<string>();
        var sfxFlips = 0;
        var sfxChecks = 0;
        var sfxTierRaises = 0;
        var sfxTierDrops = 0;
        const int releaseSamplesPerPair = 64;
        var releaseGradeCounts = new Dictionary<string, int>();
        var bestSfxReleaseGradeCounts = new Dictionary<string, int>();
        var pairsReachingS = 0;
        var pairsReachingAOrBetter = 0;
        var pairsReachingSWithBestSfx = 0;
        var pairsReachingAWithBestSfx = 0;
        var maximumStoreOnlyRating = 0;
        var maximumStoreOnlyRatingWithSfx = 0;
        foreach (var beat in beats)
        {
            var beatGenre = SongGenreResolver.Resolve(beat.file.vibeProfile).genre;
            var beatRetained = 0;
            foreach (var vocal in vocals)
            {
                var mix = FinalVibeResolver.Resolve(new[]
                    { beat.file, vocal.file });
                var result = SongGenreResolver.Resolve(mix);
                if (result.genre == beatGenre) beatRetained++;
                pairCount[result.genre] = CountFor(pairCount,
                    result.genre) + 1;
                if (result.qualityTier != SongQualityTier.None)
                {
                    if (!tierCounts.ContainsKey(result.genre))
                        tierCounts[result.genre] = new int[4];
                    var tierIndex = TierIndex(result.qualityTier);
                    tierCounts[result.genre][tierIndex]++;
                    allTierCounts[tierIndex]++;
                }
                if (!genreBeats.ContainsKey(result.genre))
                    genreBeats[result.genre] = new HashSet<int>();
                if (!genreVocals.ContainsKey(result.genre))
                    genreVocals[result.genre] = new HashSet<int>();
                genreBeats[result.genre].Add(beat.index);
                genreVocals[result.genre].Add(vocal.index);
                var pairReachedS = false;
                var pairReachedA = false;
                var pairReachedSWithSfx = false;
                var pairReachedAWithSfx = false;
                for (var sample = 0; sample < releaseSamplesPerPair; sample++)
                {
                    var analysis = MixAlchemyPolicy.Analyze(
                        new[] { beat.file, vocal.file }, sample);
                    var rating = ProjectStoreOnlyReleaseRating(beat.file,
                        vocal.file, mix, analysis);
                    maximumStoreOnlyRating = Mathf.Max(
                        maximumStoreOnlyRating, rating);
                    var grade = EnglishReleaseReviewPolicy
                        .GradeForRating(rating);
                    releaseGradeCounts[grade] = CountFor(
                        releaseGradeCounts, grade) + 1;
                    if (grade == "S") pairReachedS = true;
                    if (grade == "S" || grade == "A") pairReachedA = true;

                    var bestRating = rating;
                    foreach (var effect in effects)
                    {
                        var withEffectVibe = FinalVibeResolver.Resolve(
                            new[] { beat.file, vocal.file, effect },
                            new[] { 1f, 1f,
                                FinalVibeResolver.MixInsertInfluence });
                        bestRating = Mathf.Max(bestRating,
                            ProjectStoreOnlyReleaseRating(beat.file,
                                vocal.file, withEffectVibe, analysis));
                    }
                    var bestGrade = EnglishReleaseReviewPolicy
                        .GradeForRating(bestRating);
                    maximumStoreOnlyRatingWithSfx = Mathf.Max(
                        maximumStoreOnlyRatingWithSfx, bestRating);
                    bestSfxReleaseGradeCounts[bestGrade] = CountFor(
                        bestSfxReleaseGradeCounts, bestGrade) + 1;
                    if (bestGrade == "S") pairReachedSWithSfx = true;
                    if (bestGrade == "S" || bestGrade == "A")
                        pairReachedAWithSfx = true;
                }
                if (pairReachedS) pairsReachingS++;
                if (pairReachedA) pairsReachingAOrBetter++;
                if (pairReachedSWithSfx) pairsReachingSWithBestSfx++;
                if (pairReachedAWithSfx) pairsReachingAWithBestSfx++;
                foreach (var effect in effects)
                {
                    var withEffect = FinalVibeResolver.Resolve(
                        new[] { beat.file, vocal.file, effect },
                        new[] { 1f, 1f, FinalVibeResolver.MixInsertInfluence });
                    var effectResult = SongGenreResolver.Resolve(withEffect);
                    if (effectResult.genre != result.genre) sfxFlips++;
                    if (effectResult.qualityTier > result.qualityTier)
                        sfxTierRaises++;
                    else if (effectResult.qualityTier < result.qualityTier)
                        sfxTierDrops++;
                    sfxChecks++;
                }
            }
            retained.Add($"{beat.index}:{beatGenre} " +
                $"{beatRetained}/{vocals.Count}");
        }

        var report = new StringBuilder("[STORE MIX DIFFICULTY]\n")
            .Append("Sources: ").Append(beats.Count).Append(" Beats, ")
            .Append(vocals.Count).Append(" Vocals, ")
            .Append(effects.Count).Append(" SFX\n")
            .Append("Vocal production: ")
            .Append(string.Join(", ", vocals.Select(item =>
                $"{item.index}:{item.file.vocalProduction?.total ?? 0}")))
            .Append('\n').Append("Beat production range: ")
            .Append(beats.Min(item => item.file.beatProduction?.total ?? 0))
            .Append('-')
            .Append(beats.Max(item => item.file.beatProduction?.total ?? 0))
            .Append('\n')
            .Append("Beat + Vocal pairs: ")
            .Append(beats.Count * vocals.Count).Append('\n');
        foreach (SongGenre genre in System.Enum.GetValues(typeof(SongGenre)))
        {
            if (genre == SongGenre.Undefined) continue;
            var tiers = tierCounts.TryGetValue(genre, out var foundTiers)
                ? foundTiers : new int[4];
            var total = CountFor(pairCount, genre);
            report.Append(genre).Append(": pairs=")
                .Append(total)
                .Append(", Rough=").Append(TierStat(tiers[0], total))
                .Append(", Standard=").Append(TierStat(tiers[1], total))
                .Append(", Good=").Append(TierStat(tiers[2], total))
                .Append(", Quality=").Append(TierStat(tiers[3], total))
                .Append(", Beats=")
                .Append(genreBeats.TryGetValue(genre, out var beatSet)
                    ? beatSet.Count : 0)
                .Append(", Vocals=")
                .Append(genreVocals.TryGetValue(genre, out var vocalSet)
                    ? vocalSet.Count : 0).Append('\n');
        }
        report.Append("Undefined: ")
            .Append(CountFor(pairCount, SongGenre.Undefined))
            .Append('\n').Append("All defined quality tiers: Rough=")
            .Append(allTierCounts[0]).Append(", Standard=")
            .Append(allTierCounts[1]).Append(", Good=")
            .Append(allTierCounts[2]).Append(", Quality=")
            .Append(allTierCounts[3])
            .Append('\n').Append("SFX genre changes: ")
            .Append(sfxFlips).Append('/').Append(sfxChecks)
            .Append(", tier raises=").Append(sfxTierRaises)
            .Append(", tier drops=").Append(sfxTierDrops)
            .Append('\n').Append("Projected free-release grades (store Beat + Vocal, ")
            .Append(releaseSamplesPerPair).Append(" mix rolls each): ")
            .Append("S=").Append(GradeStat(releaseGradeCounts, "S",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append(", A=").Append(GradeStat(releaseGradeCounts, "A",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append(", B=").Append(GradeStat(releaseGradeCounts, "B",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append(", C=").Append(GradeStat(releaseGradeCounts, "C",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append(", D=").Append(GradeStat(releaseGradeCounts, "D",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append('\n').Append("Pairs capable of S: ")
            .Append(pairsReachingS).Append('/')
            .Append(beats.Count * vocals.Count)
            .Append("; pairs capable of A+: ")
            .Append(pairsReachingAOrBetter).Append('/')
            .Append(beats.Count * vocals.Count)
            .Append("; max rating=").Append(maximumStoreOnlyRating)
            .Append('\n').Append("With the best optional store SFX: ")
            .Append("S=").Append(GradeStat(bestSfxReleaseGradeCounts, "S",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append(", A=").Append(GradeStat(bestSfxReleaseGradeCounts, "A",
                beats.Count * vocals.Count * releaseSamplesPerPair))
            .Append("; pairs capable of S=")
            .Append(pairsReachingSWithBestSfx).Append('/')
            .Append(beats.Count * vocals.Count)
            .Append(", A+=").Append(pairsReachingAWithBestSfx).Append('/')
            .Append(beats.Count * vocals.Count)
            .Append(", max rating=")
            .Append(maximumStoreOnlyRatingWithSfx)
            .Append('\n').Append("Beat identity retained by vocals:\n")
            .Append(string.Join(", ", retained));
        return report.ToString();
    }

    [Test]
    public void StoreMixDifficultyRemainsPlayable()
    {
        var beats = new List<MusicFileData>();
        var vocals = new List<MusicFileData>();
        var effects = new List<MusicFileData>();
        for (var storeIndex = 13;
             storeIndex <= Get<int>("StoreThudSfxIndex"); storeIndex++)
        {
            if (!Call<bool>("IsStoreMixerBeatIndex", storeIndex)) continue;
            var slot = Call<int>("StoreMixerBeatSlot", storeIndex);
            var file = new MusicFileData
                { id = $"store_mixer_beat_{slot + 1:00}" };
            Call("PopulateStoreMixerBeatMetadata", file, storeIndex, slot);
            if (file.type == MusicFileType.Beat) beats.Add(file);
            else if (file.type == MusicFileType.Vocal) vocals.Add(file);
            else if (file.type == MusicFileType.SFX) effects.Add(file);
        }

        var genres = new Dictionary<SongGenre, int>();
        var strongGenres = new Dictionary<SongGenre, int>();
        var tiers = new int[4];
        var undefined = 0;
        var sfxFlips = 0;
        var sfxChecks = 0;
        foreach (var beat in beats)
        foreach (var vocal in vocals)
        {
            var mix = FinalVibeResolver.Resolve(new[] { beat, vocal });
            var result = SongGenreResolver.Resolve(mix);
            if (result.genre == SongGenre.Undefined) undefined++;
            else
            {
                genres[result.genre] = CountFor(genres, result.genre) + 1;
                tiers[TierIndex(result.qualityTier)]++;
                if (result.qualityTier == SongQualityTier.Good ||
                    result.qualityTier == SongQualityTier.Quality)
                    strongGenres[result.genre] = CountFor(strongGenres,
                        result.genre) + 1;
            }
            foreach (var effect in effects)
            {
                var withEffect = FinalVibeResolver.Resolve(
                    new[] { beat, vocal, effect },
                    new[] { 1f, 1f, FinalVibeResolver.MixInsertInfluence });
                if (SongGenreResolver.Resolve(withEffect).genre !=
                    result.genre) sfxFlips++;
                sfxChecks++;
            }
        }

        foreach (SongGenre genre in System.Enum.GetValues(typeof(SongGenre)))
        {
            if (genre == SongGenre.Undefined) continue;
            Assert.That(CountFor(genres, genre), Is.GreaterThanOrEqualTo(6),
                $"{genre} has too few reachable store combinations.");
            Assert.That(CountFor(strongGenres, genre),
                Is.GreaterThanOrEqualTo(1),
                $"{genre} cannot reach GOOD or QUALITY.");
        }
        Assert.That(undefined, Is.LessThanOrEqualTo(
            Mathf.CeilToInt(beats.Count * vocals.Count * .05f)),
            "Too many normal Beat + Vocal choices are undefined.");
        for (var tier = 0; tier < tiers.Length; tier++)
            Assert.That(tiers[tier], Is.GreaterThan(0),
                $"Quality tier {tier} is unreachable.");
        Assert.That(sfxFlips, Is.LessThanOrEqualTo(
            Mathf.CeilToInt(sfxChecks * .20f)),
            "One-shot SFX change the song genre too often.");
    }

    private static int CountFor(Dictionary<SongGenre, int> counts,
        SongGenre genre)
    {
        return counts.TryGetValue(genre, out var count) ? count : 0;
    }

    private static int CountFor(Dictionary<string, int> counts, string grade)
    {
        return counts.TryGetValue(grade, out var count) ? count : 0;
    }

    /// <summary>Free-release projection for a song made only from an authored
    /// store Beat and Vocal. There is no player lyric/task bonus. It follows
    /// the production blend, vibe modifier, vocal ceiling and chaos cap used
    /// by the real release screen.</summary>
    private static int ProjectStoreOnlyReleaseRating(MusicFileData beat,
        MusicFileData vocal, VibeProfile mixVibe, MixAnalysisResult analysis)
    {
        var beatScore = beat?.beatProduction?.total ?? 0;
        var vocalScore = vocal?.vocalProduction?.total ?? 0;
        var raw = 9f + vocalScore * .45f + beatScore * .30f;
        var rating = Mathf.Clamp(Mathf.RoundToInt(raw), 20, 100);
        rating = Mathf.Clamp(Mathf.RoundToInt(
            rating * .42f + analysis.quality * .58f), 20, 100);
        var vibe = VibeQualityPolicy.EvaluateReleaseModifier(mixVibe,
            analysis.chaos);
        rating = Mathf.Clamp(Mathf.RoundToInt(rating + vibe.modifier),
            20, 100);
        if (vocalScore < 35) rating = Mathf.Min(rating, 57);
        else if (vocalScore < 58) rating = Mathf.Min(rating, 69);
        else if (vocalScore < 70) rating = Mathf.Min(rating, 79);
        rating = ReleaseChaosRatingPolicy.Apply(rating, analysis.chaos);
        return EnglishReleaseReviewPolicy.ApplyBorderlineSPromotion(rating,
            analysis.quality);
    }

    private static int TierIndex(SongQualityTier tier)
    {
        switch (tier)
        {
            case SongQualityTier.Rough: return 0;
            case SongQualityTier.Standard: return 1;
            case SongQualityTier.Good: return 2;
            case SongQualityTier.Quality: return 3;
            default: return 0;
        }
    }

    private static string TierStat(int count, int total)
    {
        var percent = total > 0 ? count * 100f / total : 0f;
        return $"{count}({percent:0}%)";
    }

    private static string GradeStat(Dictionary<string, int> counts,
        string grade, int total)
    {
        return TierStat(CountFor(counts, grade), total);
    }

    [Test]
    public void GuitarTrapPreviewShowsItsEmotionalCharacter()
    {
        const int netDrop01StoreIndex = 22;

        var profile = Call<VibeProfile>("StoreDesktopVibeProfile",
            netDrop01StoreIndex);

        CollectionAssert.AreEqual(new[] { 3, 2, 0 },
            Call<int[]>("StoreDesktopTopVibeIndices", profile));
        Assert.That(profile.emotional, Is.GreaterThanOrEqualTo(70f));
        Assert.That(profile.energetic, Is.GreaterThanOrEqualTo(82f));
        Assert.That(profile.dark, Is.GreaterThanOrEqualTo(78f));
    }

    [Test]
    public void StoreSearchMatchesStyleAndMoodTags()
    {
        Set("internetStudioActive", true);
        Set("storeSearch", "vulnerable");
        var filtered = Call<List<int>>("FilterStoreCatalogItems",
            Call<List<int>>("BuildStoreCatalogItems"));

        CollectionAssert.AreEqual(new[] { 51 }, filtered);
    }

    [Test]
    public void GearCardsExposeTheirRealGameplayEffects()
    {
        Set("uiLanguageIndex", 1);

        Assert.AreEqual("EFFECT // RELEASE INCOME +12%",
            Call<string>("StoreDesktopGearEffectMeta", 9));
        Assert.AreEqual("EFFECT // DISS DAMAGE +10",
            Call<string>("StoreDesktopGearEffectMeta", 10));
        Assert.AreEqual("", Call<string>("StoreDesktopGearEffectMeta", 12));
    }

    [Test]
    public void EquippedGearAppliesReleaseAndDissBonuses()
    {
        var equipped = Get<bool[]>("gearEquipped");
        Assert.AreEqual(100, Call<int>("ApplyReleaseGearPlayBonus", 100));
        Assert.AreEqual(100, Call<int>("ApplyReleaseGearIncomeBonus", 100));
        Assert.AreEqual(0, Call<int>("DissBandanaAttackBonus"));

        equipped[0] = true;
        equipped[1] = true;
        equipped[2] = true;

        Assert.AreEqual(108, Call<int>("ApplyReleaseGearPlayBonus", 100));
        Assert.AreEqual(112, Call<int>("ApplyReleaseGearIncomeBonus", 100));
        Assert.AreEqual(10, Call<int>("DissBandanaAttackBonus"));
    }

    [Test]
    public void OwnedGearCanBeEquippedAndUnequipped()
    {
        Get<bool[]>("storePurchased")[9] = true;

        Call<object>("ToggleGear", 1);
        Assert.IsTrue(Get<bool[]>("gearEquipped")[1]);

        Call<object>("ToggleGear", 1);
        Assert.IsFalse(Get<bool[]>("gearEquipped")[1]);
    }
}

[InitializeOnLoad]
internal static class CodexTemporaryVibeVerification
{
    static CodexTemporaryVibeVerification()
    {
        EditorApplication.delayCall += Run;
    }

    private static void Run()
    {
        var store = new StoreDesktopTests();
        store.SetUp();
        try
        {
            store.UnownedPreviewUsesPurchasedAuthoredVibeProfile();
            store.EngineRoomPreviewUsesAuthoredPurchasedVibes();
            store.GuitarTrapPreviewShowsItsEmotionalCharacter();
        }
        finally
        {
            store.TearDown();
        }
        var emo = new EmoBoyRequestTests();
        emo.SetUp();
        try
        {
            emo.StoreGuitarTrapTagRepairsOlderZeroTraitSnapshot();
        }
        finally
        {
            emo.TearDown();
        }
        Debug.Log("CODEX_VIBE_VERIFICATION_PASSED");
    }
}
