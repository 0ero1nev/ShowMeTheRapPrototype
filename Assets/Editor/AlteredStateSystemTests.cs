using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class AlteredStateSystemTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;

    [TestCase(1, .15f)]
    [TestCase(2, .35f)]
    [TestCase(3, .65f)]
    [TestCase(4, 1f)]
    public void OneToFourPillsCreateFixedDoseLevels(int dose,
        float expectedIntensity)
    {
        var state = new PlayerAlteredState();
        state.Activate(dose, 2f);

        Assert.IsTrue(state.IsActive);
        Assert.AreEqual(dose, state.CurrentLevel);
        Assert.AreEqual(expectedIntensity, state.VisualIntensity, .0001f);
    }

    [Test]
    public void AlteredStateAdvancesWithGameTimeAndSurvivesJsonRoundTrip()
    {
        var state = new PlayerAlteredState();
        state.Activate(3, 4f, 1f);
        Assert.IsFalse(state.Advance(4.25f));
        var json = JsonUtility.ToJson(state.Snapshot());
        var restoredData = JsonUtility.FromJson<AlteredStateData>(json);
        var restored = new PlayerAlteredState();
        restored.Restore(restoredData, 4.25f);

        Assert.AreEqual(3, restored.CurrentLevel);
        Assert.AreEqual(.75f, restored.RemainingDuration, .0001f);
        Assert.IsTrue(restored.Advance(5f));
        Assert.IsFalse(restored.IsActive);
    }

    [Test]
    public void CareerSaveRoundTripRestoresInventoryAndCurrentDose()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "drugInventory", new DrugInventory { ownedCount = 7 });
        CallVoid(demo, "ActivateAlteredState", 3);
        var save = Call<object>(demo, "BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save),
            save.GetType());

        Set(demo, "drugInventory", new DrugInventory());
        CallVoid(demo, "CompletePillEffectSession");
        CallVoid(demo, "ApplyCareerSaveData", restored);

        Assert.AreEqual(7, Inventory(demo).ownedCount);
        Assert.AreEqual(3, Call<int>(demo, "CurrentPillFxLevel"));
        Assert.IsTrue(Get<bool>(demo, "pillEffectActive"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void BuyingAndTakingAreSeparateAndConsumeOnlyChosenAmount()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "cash", 2000);

        Assert.IsTrue(Call<bool>(demo, "TryPurchasePills", 3));
        Assert.AreEqual(500, Get<int>(demo, "cash"));
        Assert.AreEqual(3, Inventory(demo).ownedCount);
        Assert.IsFalse(Get<bool>(demo, "pillEffectActive"));

        Assert.IsTrue(Call<bool>(demo, "UsePills", 2));
        Assert.AreEqual(1, Inventory(demo).ownedCount);
        Assert.AreEqual(2, Call<int>(demo, "CurrentPillFxLevel"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void FoodCanBeTakenWithoutBaseDrugAndOnlySelectedItemsAreConsumed()
    {
        var host = CreateDemo(out var demo);
        var food = Get<int[]>(demo, "storeFoodInventory");
        food[0] = 2;
        food[1] = 1;

        Assert.IsTrue(Call<bool>(demo, "TryTakeFoodMix", 0,
            new[] { true, false, false, false, false }));
        Assert.AreEqual(1, food[0]);
        Assert.AreEqual(1, food[1]);
        Assert.IsFalse(Get<bool>(demo, "pillEffectActive"));
        Assert.IsTrue(Call<bool>(demo, "FoodMixActive"));
        CollectionAssert.AreEqual(new[] { true, false, false, false, false },
            Get<bool[]>(demo, "activeFoodMix"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void SedativeCanBeTakenAloneWithoutUsingTheContactDrug()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "drugInventory", new DrugInventory { ownedCount = 2 });
        var food = Get<int[]>(demo, "storeFoodInventory");
        food[4] = 1;

        Assert.IsTrue(Call<bool>(demo, "TryTakeFoodMix", 0,
            new[] { false, false, false, false, true }));
        Assert.AreEqual(2, Inventory(demo).ownedCount);
        Assert.AreEqual(0, food[4]);
        Assert.AreEqual(0, Call<int>(demo, "CurrentPillFxLevel"));
        Assert.IsTrue(Get<bool[]>(demo, "activeFoodMix")[4]);
        Object.DestroyImmediate(host);
    }

    [Test]
    public void MixedDoseConsumesPillsAndIngredientsWithoutScalingIngredients()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "drugInventory", new DrugInventory { ownedCount = 3 });
        var food = Get<int[]>(demo, "storeFoodInventory");
        food[1] = 1;
        food[2] = 1;
        food[4] = 1;

        Assert.IsTrue(Call<bool>(demo, "TryTakeFoodMix", 2,
            new[] { false, true, true, false, true }));
        Assert.AreEqual(1, Inventory(demo).ownedCount);
        Assert.AreEqual(2, Call<int>(demo, "CurrentPillFxLevel"));
        Assert.AreEqual(.35f, PlayerAlteredState.IntensityForDose(2));
        Assert.AreEqual(0, food[1]);
        Assert.AreEqual(0, food[2]);
        Assert.AreEqual(0, food[4]);
        CollectionAssert.AreEqual(new[] { false, true, true, false, true },
            Get<bool[]>(demo, "activeFoodMix"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void ActiveFoodMixAndRemainingStockSurviveSaveRoundTrip()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "drugInventory", new DrugInventory { ownedCount = 2 });
        Get<int[]>(demo, "storeFoodInventory")[3] = 2;
        Assert.IsTrue(Call<bool>(demo, "TryTakeFoodMix", 1,
            new[] { false, false, false, true, false }));
        var save = Call<object>(demo, "BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save),
            save.GetType());

        CallVoid(demo, "CompletePillEffectSession");
        Get<int[]>(demo, "storeFoodInventory")[3] = 0;
        CallVoid(demo, "ApplyCareerSaveData", restored);

        Assert.AreEqual(1, Inventory(demo).ownedCount);
        Assert.AreEqual(1, Get<int[]>(demo, "storeFoodInventory")[3]);
        Assert.IsTrue(Get<bool[]>(demo, "activeFoodMix")[3]);
        Assert.IsTrue(Call<bool>(demo, "FoodMixActive"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void FivePillsTriggerBlackoutWithoutCreatingLevelFive()
    {
        var host = CreateDemo(out var demo);
        Set(demo, "drugInventory", new DrugInventory { ownedCount = 5 });

        Assert.IsTrue(Call<bool>(demo, "UsePills", 5));
        Assert.IsTrue(Get<bool>(demo, "pillBlackoutActive"));
        Assert.IsFalse(Get<bool>(demo, "pillEffectActive"));
        Assert.AreEqual(0, Call<int>(demo, "CurrentPillFxLevel"));
        Assert.AreEqual(0, Inventory(demo).ownedCount);
        AudioListener.volume = 1f;
        Object.DestroyImmediate(host);
    }

    [Test]
    public void OnlySuccessfulAlteredMixConsumesTheCurrentStateAndNotice()
    {
        var host = CreateDemo(out var demo);
        CallVoid(demo, "ActivateAlteredState", 2);

        Assert.IsTrue(Call<bool>(demo,
            "PillMixConsumptionNoticeVisible"));
        CallVoid(demo, "CompletePillEffectAfterSuccessfulMix", 0);
        Assert.AreEqual(2, Call<int>(demo, "CurrentPillFxLevel"));

        CallVoid(demo, "CompletePillEffectAfterSuccessfulMix", 2);
        Assert.AreEqual(0, Call<int>(demo, "CurrentPillFxLevel"));
        Assert.IsFalse(Call<bool>(demo,
            "PillMixConsumptionNoticeVisible"));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void SongMetadataPermanentlyKeepsDoseAndEffectSeed()
    {
        var effect = DrugSongPostProcessor.Plan("dose-four", 30f, 4);
        var metadata = SongAlteredStateData.Create(4, effect);
        var restored = JsonUtility.FromJson<SongAlteredStateData>(
            JsonUtility.ToJson(metadata));

        Assert.IsTrue(restored.createdUnderInfluence);
        Assert.AreEqual(4, restored.doseLevel);
        Assert.AreEqual(effect.seed, restored.fxSeed);
        Assert.AreEqual(1, restored.bakedEffects.Count);
    }

    [Test]
    public void DrugCommentsReadSongDoseAndNormalSongIsNeverEligible()
    {
        var onePill = new MusicFileData
        {
            id = "one-pill-release",
            alteredStateData = SongAlteredStateData.Create(1,
                DrugSongPostProcessor.Plan("one-pill-release", 20f, 1))
        };
        var twoPills = new MusicFileData
        {
            id = "two-pill-release",
            alteredStateData = SongAlteredStateData.Create(2,
                DrugSongPostProcessor.Plan("two-pill-release", 20f, 2))
        };
        var altered = new MusicFileData
        {
            id = "altered-release",
            alteredStateData = SongAlteredStateData.Create(4,
                DrugSongPostProcessor.Plan("altered-release", 20f, 4))
        };
        var normal = new MusicFileData { id = "normal-release" };

        Assert.IsFalse(CallStatic<bool>("ShouldAddDrugReleaseComment", onePill));
        Assert.IsTrue(CallStatic<bool>("ShouldAddDrugReleaseComment", twoPills));
        Assert.IsTrue(CallStatic<bool>("ShouldAddDrugReleaseComment", altered));
        Assert.IsFalse(CallStatic<bool>("ShouldAddDrugReleaseComment", normal));
        Assert.AreEqual(4, CallStatic<int>("SongAlteredStateLevel", altered));
        Assert.AreEqual(0, CallStatic<int>("SongAlteredStateLevel", normal));
    }

    [Test]
    public void MissingSongMetadataDefaultsToNormalUnlessLegacyDrugMarked()
    {
        var ordinaryOldSong = new MusicFileData { id = "ordinary-old-song" };
        var alteredOldSong = new MusicFileData
        {
            id = "altered-old-song",
            drugTaskSong = true,
            psychedelicFxLevel = 3,
            drugFx = DrugSongPostProcessor.Plan("altered-old-song", 20f, 3)
        };

        Assert.IsFalse(CallStatic<bool>("EnsureAlteredSongMetadata",
            ordinaryOldSong));
        Assert.AreEqual(0, CallStatic<int>("SongAlteredStateLevel",
            ordinaryOldSong));
        Assert.IsTrue(CallStatic<bool>("EnsureAlteredSongMetadata",
            alteredOldSong));
        Assert.AreEqual(3, CallStatic<int>("SongAlteredStateLevel",
            alteredOldSong));
    }

    [Test]
    public void DrugCommentCountMatchesDoseBands()
    {
        Assert.AreEqual(0, CallStatic<int>("DrugReleaseCommentCount", 0, 0));
        Assert.AreEqual(0, CallStatic<int>("DrugReleaseCommentCount", 1, 0));
        for (var seed = 0; seed < 100; seed++)
        {
            Assert.AreEqual(1,
                CallStatic<int>("DrugReleaseCommentCount", 2, seed));
            Assert.That(CallStatic<int>("DrugReleaseCommentCount", 3, seed),
                Is.InRange(2, 3));
            Assert.That(CallStatic<int>("DrugReleaseCommentCount", 4, seed),
                Is.InRange(3, 4));
        }
    }

    [Test]
    public void DrugCommentPoolsIncludeWhatWasAddedInBothLanguages()
    {
        var chinese = (string[][])Field("DrugReleaseCommentsChinese")
            .GetValue(null);
        var english = (string[][])Field("DrugReleaseCommentsEnglish")
            .GetValue(null);

        for (var dose = 2; dose <= 4; dose++)
        {
            CollectionAssert.Contains(chinese[dose],
                "你到底在这首歌里加了什么东西");
            CollectionAssert.Contains(english[dose],
                "what did you put in this song");
        }
    }

    [Test]
    public void ChaosSnapshotReleaseStillIncludesDoseSpecificComments()
    {
        var host = CreateDemo(out var demo);
        var song = new MusicFileData
        {
            id = "altered-chaos-snapshot",
            displayName = "altered-chaos-snapshot.wav",
            type = MusicFileType.FullMix,
            chaos = 80f,
            drugFx = DrugSongPostProcessor.Plan(
                "altered-chaos-snapshot", 20f, 3),
            alteredStateData = SongAlteredStateData.Create(3,
                DrugSongPostProcessor.Plan(
                    "altered-chaos-snapshot", 20f, 3)),
            reactionProfile = new ReleaseReactionProfile
            {
                releaseId = "altered-chaos-snapshot",
                comments = new List<CommentEntry>
                {
                    new CommentEntry
                    {
                        id = "ordinary-snapshot-comment",
                        username = "@ordinary_listener",
                        text = "snapshot reaction"
                    }
                }
            }
        };
        var library = (List<MusicFileData>)Field(
            "firstChapterMusicLibrary").GetValue(demo);
        library.Add(song);
        Set(demo, "selectedReleaseMusicFileId", song.id);

        CallVoid(demo, "BeginReleaseCommentsInternal", false,
            "AlteredStateSystemTests");

        var authors = (List<string>)Field("liveCommentAuthors")
            .GetValue(demo);
        Assert.That(authors, Does.Contain("@ordinary_listener"));
        Assert.That(authors, Does.Contain("@phase_error"));
        Assert.Greater(authors.Count, song.reactionProfile.comments.Count);
        Object.DestroyImmediate(host);
    }

    private static GameObject CreateDemo(out ShowMeTheRapDemo demo)
    {
        var host = new GameObject("Altered state system test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set(demo, "suppressCareerSaveForTitleReload", true);
        return host;
    }

    private static DrugInventory Inventory(ShowMeTheRapDemo demo)
    {
        return (DrugInventory)Field("drugInventory").GetValue(demo);
    }

    private static void Set(ShowMeTheRapDemo demo, string name, object value)
    {
        Field(name).SetValue(demo, value);
    }

    private static T Get<T>(ShowMeTheRapDemo demo, string name)
    {
        return (T)Field(name).GetValue(demo);
    }

    private static FieldInfo Field(string name)
    {
        var field = typeof(ShowMeTheRapDemo).GetField(name, Private);
        Assert.NotNull(field, name);
        return field;
    }

    private static T Call<T>(ShowMeTheRapDemo demo, string name,
        params object[] args)
    {
        return (T)Method(name, args).Invoke(demo, args);
    }

    private static void CallVoid(ShowMeTheRapDemo demo, string name,
        params object[] args)
    {
        Method(name, args).Invoke(demo, args);
    }

    private static T CallStatic<T>(string name, params object[] args)
    {
        return (T)Method(name, args).Invoke(null, args);
    }

    private static MethodInfo Method(string name, object[] args)
    {
        var types = new Type[args.Length];
        for (var index = 0; index < args.Length; index++)
            types[index] = args[index].GetType();
        var method = typeof(ShowMeTheRapDemo).GetMethod(name, Private,
            null, types, null);
        Assert.NotNull(method, name);
        return method;
    }
}
