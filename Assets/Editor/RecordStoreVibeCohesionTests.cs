using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RecordStoreVibeCohesionTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;

    private static VibeProfile Profile(float emotional, float dreamy,
        float dark, float energetic, float aggressive, float catchy,
        float digital, float oldSchool)
    {
        return new VibeProfile
        {
            emotional = emotional, dreamy = dreamy, dark = dark,
            energetic = energetic, aggressive = aggressive, catchy = catchy,
            digital = digital, oldSchool = oldSchool
        };
    }

    // Typical FinalVibeResolver output for an emo/dreamy master: one to
    // three spikes with a flattened tail (Normalize caps ranks 4-8 at 24).
    private static VibeProfile EmoMaster(float jitter = 0f)
    {
        return Profile(82f - jitter, 65f - jitter, 70f - jitter, 30f,
            10f, 42f, 12f, 8f);
    }

    // An old-school banger: the dominant identity fully swapped.
    private static VibeProfile OldSchoolMaster()
    {
        return Profile(15f, 8f, 20f, 32f, 12f, 40f, 10f, 85f);
    }

    private static VibeProfile AggressiveMaster()
    {
        return Profile(18f, 10f, 40f, 60f, 82f, 35f, 20f, 8f);
    }

    private static VibeProfile EmotionalDarkMaster()
    {
        return Profile(82f, 30f, 78f, 25f, 15f, 35f, 10f, 6f);
    }

    private static VibeProfile DigitalEnergeticMaster()
    {
        return Profile(10f, 8f, 15f, 78f, 55f, 40f, 82f, 12f);
    }

    // Same emotional/dark cluster, but the #1 vibe rotates from emotional
    // to dark: off-album flavor, not a different record.
    private static VibeProfile RotatedTopOneMaster()
    {
        return Profile(60f, 50f, 68f, 35f, 15f, 30f, 12f, 10f);
    }

    [MenuItem("Tools/Rap Or Die/Run Record Store Vibe Cohesion Tests")]
    public static void RunFromMenu()
    {
        var tests = new RecordStoreVibeCohesionTests();
        tests.NearlyIdenticalTrio_PricesAtFifty();
        tests.SharedDominantVibeWithSpread_PricesAtForty();
        tests.DominantVibesClearlyDifferent_PricesAtTwenty();
        tests.TwoIdenticalPlusOutlier_NotTopPriceAndFlagsOutlier();
        tests.ExtremeGenreTrio_StablyPricesAtTwenty();
        tests.SwappedDominantVibe_IsAFarPair();
        tests.MissingProfiles_AreSkippedNotCountedAsZeroVibe();
        tests.RecordStoreFeedback_NamesOutlierAndPrice();
        tests.AlbumUnitPrice_UsesFrozenSalePriceWithLegacyFallback();
        Debug.Log("RecordStoreVibeCohesionTests: 9/9 passed.");
        EditorUtility.DisplayDialog("Record store vibe cohesion",
            "9/9 cohesion & pricing tests passed.", "OK");
    }

    [Test]
    public void NearlyIdenticalTrio_PricesAtFifty()
    {
        var result = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            EmoMaster(), EmoMaster(6f), EmoMaster(-4f)
        });

        Assert.IsTrue(result.evaluated);
        Assert.AreEqual(RecordStoreVibeCohesion.Tier.Cohesive, result.tier);
        Assert.AreEqual(RecordStoreVibeCohesion.CohesivePrice,
            RecordStoreVibeCohesion.PriceForTier(result.tier));
        Assert.AreEqual(-1, result.outlierIndex);
    }

    [Test]
    public void SharedDominantVibeWithSpread_PricesAtForty()
    {
        var result = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            EmoMaster(), EmoMaster(4f), RotatedTopOneMaster()
        });

        Assert.AreEqual(-1, result.outlierIndex,
            "a same-cluster rotation must not be called an outlier");
        Assert.AreEqual(RecordStoreVibeCohesion.Tier.Normal, result.tier);
        Assert.AreEqual(RecordStoreVibeCohesion.NormalPrice,
            RecordStoreVibeCohesion.PriceForTier(result.tier));
    }

    [Test]
    public void DominantVibesClearlyDifferent_PricesAtTwenty()
    {
        var result = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            EmoMaster(), OldSchoolMaster(), AggressiveMaster()
        });

        Assert.AreEqual(-1, result.outlierIndex);
        Assert.AreEqual(RecordStoreVibeCohesion.Tier.Mixed, result.tier);
        Assert.AreEqual(RecordStoreVibeCohesion.MixedPrice,
            RecordStoreVibeCohesion.PriceForTier(result.tier));
    }

    [Test]
    public void TwoIdenticalPlusOutlier_NotTopPriceAndFlagsOutlier()
    {
        var result = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            EmoMaster(), OldSchoolMaster(), EmoMaster(5f)
        });

        Assert.AreNotEqual(RecordStoreVibeCohesion.Tier.Cohesive,
            result.tier, "an obvious outlier must block the top price");
        Assert.AreEqual(1, result.outlierIndex);
        Assert.AreEqual(RecordStoreVibeCohesion.MixedPrice,
            RecordStoreVibeCohesion.PriceForTier(result.tier));
    }

    [Test]
    public void ExtremeGenreTrio_StablyPricesAtTwenty()
    {
        var result = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            OldSchoolMaster(), EmotionalDarkMaster(),
            DigitalEnergeticMaster()
        });

        Assert.AreEqual(RecordStoreVibeCohesion.Tier.Mixed, result.tier);
        Assert.AreEqual(RecordStoreVibeCohesion.MixedPrice,
            RecordStoreVibeCohesion.PriceForTier(result.tier));
        Assert.That(result.cohesion, Is.LessThan(.45f),
            "three clashing identities must sit deep in the Mixed band");
    }

    [Test]
    public void SwappedDominantVibe_IsAFarPair()
    {
        // Same energy/aggression numbers, opposite personality: the old
        // four-dimension DNA check read these as near-identical.
        var distance = RecordStoreVibeCohesion.PairDistance(
            EmoMaster(), OldSchoolMaster());

        Assert.That(distance, Is.GreaterThanOrEqualTo(
            RecordStoreVibeCohesion.OutlierPairDistance));
        Assert.That(RecordStoreVibeCohesion.PairDistance(EmoMaster(),
            EmoMaster()), Is.EqualTo(0f).Within(.001f));
    }

    [Test]
    public void MissingProfiles_AreSkippedNotCountedAsZeroVibe()
    {
        var partial = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            EmoMaster(), null, EmoMaster(3f)
        });
        Assert.IsTrue(partial.evaluated);
        Assert.AreEqual(RecordStoreVibeCohesion.Tier.Cohesive, partial.tier);

        var empty = RecordStoreVibeCohesion.Evaluate(new List<VibeProfile>
        {
            null, null, null
        });
        Assert.IsFalse(empty.evaluated);
        Assert.That(empty.cohesion, Is.EqualTo(.5f).Within(.001f));
    }

    [Test]
    public void RecordStoreFeedback_NamesOutlierAndPrice()
    {
        var host = new GameObject("Record store cohesion test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var demoType = typeof(ShowMeTheRapDemo);
            var library = (List<MusicFileData>)demoType
                .GetField("firstChapterMusicLibrary", Private)
                .GetValue(demo);
            library.Clear();
            library.Add(new MusicFileData
            {
                id = "song_a", type = MusicFileType.FullMix,
                displayName = "emo_master.wav",
                vibeProfile = EmoMaster(), vibeManualOverride = true
            });
            library.Add(new MusicFileData
            {
                id = "song_b", type = MusicFileType.FullMix,
                displayName = "oldschool_banger.wav",
                vibeProfile = OldSchoolMaster(), vibeManualOverride = true
            });
            library.Add(new MusicFileData
            {
                id = "song_c", type = MusicFileType.FullMix,
                displayName = "emo_master_2.wav",
                vibeProfile = EmoMaster(5f), vibeManualOverride = true
            });
            var selected = (List<string>)demoType
                .GetField("recordStoreSelectedSongIds", Private)
                .GetValue(demo);
            selected.Clear();
            selected.AddRange(new[] { "song_a", "song_b", "song_c" });

            var feedback = (string)demoType
                .GetMethod("RecordStoreSelectionFeedback", Private)
                .Invoke(demo, null);
            Assert.IsNotNull(feedback);
            StringAssert.Contains("oldschool_banger", feedback,
                "the outlier must be called out by name");
            StringAssert.Contains("价钱上不去", feedback,
                "the outlier trio reads as hard to price");

            var evaluation = (RecordStoreVibeCohesion.Result)demoType
                .GetMethod("RecordStoreSelectionCohesion", Private)
                .Invoke(demo, null);
            Assert.AreEqual(1, evaluation.outlierIndex);
            Assert.AreEqual(RecordStoreVibeCohesion.Tier.Mixed,
                evaluation.tier);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void AlbumUnitPrice_UsesFrozenSalePriceWithLegacyFallback()
    {
        var host = new GameObject("Record store pricing test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var demoType = typeof(ShowMeTheRapDemo);
            var albumType = demoType.GetNestedType(
                "RecordStoreAlbumData", Private);
            Assert.IsNotNull(albumType);
            var method = demoType.GetMethod("RecordStoreAlbumUnitPrice",
                Private);
            Assert.IsNotNull(method);

            var tiered = System.Activator.CreateInstance(albumType);
            albumType.GetField("salePrice").SetValue(tiered, 50);
            Assert.AreEqual(50, method.Invoke(demo, new[] { tiered }));

            // Legacy saves deserialize salePrice as 0 and must keep the
            // old flat price instead of selling for nothing.
            var legacy = System.Activator.CreateInstance(albumType);
            albumType.GetField("salePrice").SetValue(legacy, 0);
            Assert.AreEqual(40, method.Invoke(demo, new[] { legacy }));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }
}
