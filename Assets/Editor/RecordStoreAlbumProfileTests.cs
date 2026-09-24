using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class RecordStoreAlbumProfileTests
{
    private static MusicFileData Song(string id, int releasedRating,
        VibeProfile vibe)
    {
        return new MusicFileData
        {
            id = id, type = MusicFileType.FullMix, displayName = id,
            releasedRating = releasedRating, vibeProfile = vibe,
            vibeManualOverride = true
        };
    }

    private static VibeProfile EmoVibe => new VibeProfile
        { emotional = 85f, dreamy = 55f, dark = 75f };
    private static VibeProfile TrapVibe => new VibeProfile
        { dark = 75f, energetic = 80f, aggressive = 65f };
    private static VibeProfile BoomBapVibe => new VibeProfile
        { oldSchool = 80f, catchy = 70f, energetic = 45f };
    private static VibeProfile RageVibe => new VibeProfile
        { digital = 90f, energetic = 85f, catchy = 60f };

    private static RecordStoreVibeCohesion.Result Cohesion(
        RecordStoreVibeCohesion.Tier tier)
    {
        return new RecordStoreVibeCohesion.Result { tier = tier };
    }

    [Test]
    public void SpecExample_StrongCohesiveEmoAlbum_IsGradeA()
    {
        // Ratings 80/75/85 -> average 80; cohesive -> 90; same genre -> 100.
        // Score = 80×.6 + 90×.25 + 100×.15 = 85.5 -> A.
        // Price = 50 × 1.35(A) × 1.2(cohesion) × 1.1(EMO RAP) = 89.
        var songs = new List<MusicFileData>
        {
            Song("a", 80, EmoVibe), Song("b", 75, EmoVibe),
            Song("c", 85, EmoVibe)
        };
        var profile = RecordStoreAlbumAnalyzer.Analyze("MIDNIGHT TAPE",
            songs, Cohesion(RecordStoreVibeCohesion.Tier.Cohesive));

        Assert.AreEqual("EMO RAP", profile.primaryGenre);
        Assert.AreEqual("", profile.secondaryGenre);
        Assert.That(profile.averageSongRating, Is.EqualTo(80f).Within(.1f));
        Assert.That(profile.albumScore, Is.EqualTo(85.5f).Within(.1f));
        Assert.AreEqual("A", profile.grade);
        Assert.AreEqual(89, profile.price);
    }

    [Test]
    public void GradeBands_FollowSpecThresholds()
    {
        Assert.AreEqual("S", AlbumGradeResolver.GradeFor(90f));
        Assert.AreEqual("A", AlbumGradeResolver.GradeFor(89.9f));
        Assert.AreEqual("A", AlbumGradeResolver.GradeFor(80f));
        Assert.AreEqual("B", AlbumGradeResolver.GradeFor(79.9f));
        Assert.AreEqual("B", AlbumGradeResolver.GradeFor(65f));
        Assert.AreEqual("C", AlbumGradeResolver.GradeFor(64.9f));
        Assert.AreEqual("C", AlbumGradeResolver.GradeFor(50f));
        Assert.AreEqual("D", AlbumGradeResolver.GradeFor(49.9f));

        // Spec worked example: 82 / 90 / 100 -> 86.7 -> A.
        Assert.That(AlbumGradeResolver.Evaluate(82f, 90f, 100f),
            Is.EqualTo(86.7f).Within(.1f));
    }

    [Test]
    public void AlbumGenre_AllSame_Majority_AndExperimental()
    {
        var allSame = AlbumGenreResolver.Resolve(new List<MusicFileData>
        {
            Song("a", 80, EmoVibe), Song("b", 75, EmoVibe),
            Song("c", 85, EmoVibe)
        });
        Assert.AreEqual("EMO RAP", allSame.primaryGenre);
        Assert.AreEqual("", allSame.secondaryGenre);

        var majority = AlbumGenreResolver.Resolve(new List<MusicFileData>
        {
            Song("a", 80, EmoVibe), Song("b", 75, EmoVibe),
            Song("c", 85, TrapVibe)
        });
        Assert.AreEqual("EMO RAP", majority.primaryGenre);
        Assert.AreEqual("TRAP", majority.secondaryGenre);

        var experimental = AlbumGenreResolver.Resolve(new List<MusicFileData>
        {
            Song("a", 80, BoomBapVibe), Song("b", 75, TrapVibe),
            Song("c", 85, RageVibe)
        });
        Assert.AreEqual(AlbumGenreResolver.ExperimentalLabel,
            experimental.primaryGenre);
        Assert.AreEqual("", experimental.secondaryGenre);
    }

    [Test]
    public void GenreConsistency_100_70_30()
    {
        Assert.AreEqual(100f, AlbumGenreResolver.Consistency(new[]
            { SongGenre.EmoRap, SongGenre.EmoRap, SongGenre.EmoRap }));
        Assert.AreEqual(70f, AlbumGenreResolver.Consistency(new[]
            { SongGenre.EmoRap, SongGenre.EmoRap, SongGenre.Trap }));
        Assert.AreEqual(70f, AlbumGenreResolver.Consistency(new[]
            { SongGenre.Trap, SongGenre.EmoRap, SongGenre.EmoRap }));
        Assert.AreEqual(30f, AlbumGenreResolver.Consistency(new[]
            { SongGenre.BoomBap, SongGenre.Trap, SongGenre.Rage }));
    }

    [Test]
    public void CohesionScore_ConvertsTierTo90_65_35()
    {
        Assert.AreEqual(90f, RecordStoreAlbumAnalyzer.CohesionScoreFor(
            RecordStoreVibeCohesion.Tier.Cohesive));
        Assert.AreEqual(65f, RecordStoreAlbumAnalyzer.CohesionScoreFor(
            RecordStoreVibeCohesion.Tier.Normal));
        Assert.AreEqual(35f, RecordStoreAlbumAnalyzer.CohesionScoreFor(
            RecordStoreVibeCohesion.Tier.Mixed));
    }

    [Test]
    public void Pricing_MultipliesGradeCohesionAndStoreTaste()
    {
        // BOOM BAP A cohesive: 50 × 1.35 × 1.2 × 1.5 = 121.5 -> 122.
        Assert.AreEqual(122, RecordStoreAlbumPricing.Compute(
            "A", 90f, "BOOM BAP"));
        // S cohesive boom bap tops out at 50 × 1.6 × 1.2 × 1.5 = 144.
        Assert.AreEqual(144, RecordStoreAlbumPricing.Compute(
            "S", 90f, "BOOM BAP"));
        // D mixed with no store preference: 50 × .7 × .6 × 1.0 = 21.
        Assert.AreEqual(21, RecordStoreAlbumPricing.Compute(
            "D", 35f, "TRAP"));
    }

    [Test]
    public void StorePreference_BonusesNeverPenalize()
    {
        Assert.AreEqual(1.5f, RecordStorePreference.BonusFor("BOOM BAP"));
        Assert.AreEqual(1.4f, RecordStorePreference.BonusFor("JAZZ HIP-HOP"));
        Assert.AreEqual(1.3f, RecordStorePreference.BonusFor("CONSCIOUS RAP"));
        Assert.AreEqual(1.2f, RecordStorePreference.BonusFor("GANGSTA RAP"));
        Assert.AreEqual(1.1f, RecordStorePreference.BonusFor("EMO RAP"));
        Assert.AreEqual(RecordStorePreference.DefaultBonus,
            RecordStorePreference.BonusFor("TRAP"));
        Assert.AreEqual(RecordStorePreference.DefaultBonus,
            RecordStorePreference.BonusFor(null));
    }

    [Test]
    public void UnreleasedSong_AppraisesAsRoughCNotZero()
    {
        var songs = new List<MusicFileData>
        {
            Song("a", 90, EmoVibe),
            Song("b", 0, EmoVibe),
            Song("c", 90, EmoVibe)
        };
        var profile = RecordStoreAlbumAnalyzer.Analyze("demo tape", songs,
            Cohesion(RecordStoreVibeCohesion.Tier.Cohesive));
        // (90 + 45 + 90) / 3 = 75, not 60 — a missing rating must not
        // drag the average to the floor.
        Assert.That(profile.averageSongRating,
            Is.EqualTo(75f).Within(.1f));
    }

    [Test]
    public void ReviewLibrary_HasALineForEveryGrade()
    {
        foreach (var grade in new[] { "S", "A", "B", "C", "D" })
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(
                AlbumReviewLibrary.Review(grade, false)), grade);
            Assert.IsFalse(string.IsNullOrWhiteSpace(
                AlbumReviewLibrary.Review(grade, true)), grade);
        }
    }

    [Test]
    public void Profile_SurvivesJsonRoundTrip()
    {
        var songs = new List<MusicFileData>
        {
            Song("a", 80, EmoVibe), Song("b", 75, EmoVibe),
            Song("c", 85, TrapVibe)
        };
        var profile = RecordStoreAlbumAnalyzer.Analyze("MIDNIGHT TAPE",
            songs, Cohesion(RecordStoreVibeCohesion.Tier.Normal));
        var restored = JsonUtility.FromJson<RecordStoreAlbumProfile>(
            JsonUtility.ToJson(profile));
        Assert.AreEqual(profile.grade, restored.grade);
        Assert.AreEqual(profile.primaryGenre, restored.primaryGenre);
        Assert.AreEqual(profile.secondaryGenre, restored.secondaryGenre);
        Assert.AreEqual(profile.price, restored.price);
        Assert.That(restored.albumScore,
            Is.EqualTo(profile.albumScore).Within(.01f));
    }

    [Test]
    public void SongCards_ShowGenreAndReleaseGradeNotMixTags()
    {
        // The picker card's 风格 line shows the judged genre, and the number
        // slot shows the release grade letter — not the GLITCHY/INTERNET
        // mix tags or the mix quality score.
        var host = new GameObject("record store card label test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var flags = System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Static;
            var demoType = typeof(ShowMeTheRapDemo);

            var released = Song("released", 85, EmoVibe);
            Assert.AreEqual("EMO RAP", demoType
                .GetMethod("RecordStoreSongGenreLabel", flags)
                .Invoke(demo, new object[] { released }));
            // Release grades: S >= 80, so an 85-rated single is an S.
            Assert.AreEqual("S", demoType
                .GetMethod("RecordStoreSongGrade", flags)
                .Invoke(demo, new object[] { released }));

            var unreleased = Song("unreleased", 0, EmoVibe);
            Assert.AreEqual("EMO RAP", demoType
                .GetMethod("RecordStoreSongGenreLabel", flags)
                .Invoke(demo, new object[] { unreleased }));
            Assert.AreEqual("—", demoType
                .GetMethod("RecordStoreSongGrade", flags)
                .Invoke(demo, new object[] { unreleased }));

            Assert.AreEqual("—", demoType
                .GetMethod("RecordStoreSongGenreLabel", flags)
                .Invoke(demo, new object[] { null }));
            Assert.AreEqual("—", demoType
                .GetMethod("RecordStoreSongGrade", flags)
                .Invoke(demo, new object[] { null }));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }
}
