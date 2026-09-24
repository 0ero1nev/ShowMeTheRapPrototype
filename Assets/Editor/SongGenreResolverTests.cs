using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class SongGenreResolverTests
{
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

    [Test]
    public void TypicalEmoRap_IsGoodMaturity()
    {
        var result = SongGenreResolver.Resolve(
            Profile(85f, 55f, 75f, 20f, 10f, 30f, 10f, 10f));

        Assert.AreEqual(SongGenre.EmoRap, result.genre);
        // 85×.50 + 55×.30 + 75×.20 = 74 -> GOOD.
        Assert.That(result.genreScore, Is.EqualTo(74f).Within(.5f));
        Assert.AreEqual(SongQualityTier.Good, result.qualityTier);
    }

    [Test]
    public void TypicalBoomBap_IsBoomBap()
    {
        var result = SongGenreResolver.Resolve(
            Profile(15f, 20f, 25f, 45f, 30f, 70f, 10f, 80f));

        Assert.AreEqual(SongGenre.BoomBap, result.genre);
    }

    [Test]
    public void TypicalHyperpop_IsQuality()
    {
        var result = SongGenreResolver.Resolve(
            Profile(10f, 10f, 10f, 60f, 20f, 75f, 90f, 10f));

        Assert.AreEqual(SongGenre.Hyperpop, result.genre);
        // 90×.50 + 75×.30 + 60×.20 = 79.5 beats Rage's 78 — the catchier
        // digital song reads Hyperpop, the edgier one reads Rage.
        Assert.AreEqual(SongQualityTier.Quality, result.qualityTier);
        Assert.AreEqual(SongGenre.Undefined, result.secondaryGenre,
            "Rage grades the same three axes and must not repeat as a label.");
    }

    [Test]
    public void ScreenshotHyperpopProfile_DoesNotDuplicateRageInfluence()
    {
        var result = SongGenreResolver.Resolve(
            Profile(0f, 0f, 0f, 61f, 0f, 88f, 52f, 0f));

        Assert.AreEqual(SongGenre.Hyperpop, result.genre);
        Assert.That(result.genreScore, Is.EqualTo(64.6f).Within(.05f));
        Assert.AreEqual(SongGenre.Undefined, result.secondaryGenre);
    }

    [Test]
    public void TypicalJazzHipHop_IsJazzHipHop()
    {
        var result = SongGenreResolver.Resolve(
            Profile(45f, 70f, 10f, 10f, 10f, 20f, 10f, 75f));

        Assert.AreEqual(SongGenre.JazzHipHop, result.genre);
        // OldSchool+Dreamy lead, but Emotional is right there in the Top 3:
        // the emo flavor surfaces as the influence genre.
        Assert.AreEqual(SongGenre.EmoRap, result.secondaryGenre);
    }

    [Test]
    public void TypicalTrap_IsTrap()
    {
        var result = SongGenreResolver.Resolve(
            Profile(10f, 10f, 75f, 80f, 65f, 20f, 10f, 10f));

        Assert.AreEqual(SongGenre.Trap, result.genre);
        // Energy-led dark (Trap) beats dark-led aggressive (Drill) here.
        Assert.AreEqual(SongGenre.Drill, result.secondaryGenre);
    }

    [Test]
    public void RageAndDrill_AreRecognized()
    {
        var rage = SongGenreResolver.Resolve(
            Profile(10f, 10f, 45f, 85f, 40f, 60f, 90f, 10f));
        Assert.AreEqual(SongGenre.Rage, rage.genre);

        var drill = SongGenreResolver.Resolve(
            Profile(10f, 10f, 85f, 55f, 90f, 15f, 10f, 10f));
        Assert.AreEqual(SongGenre.Drill, drill.genre);
    }

    [Test]
    public void LowValueEmoStillReadsEmoRap_RoughMaturity()
    {
        // The player's song B: weak numbers, but the Top 3 combo is
        // Emotional/Dreamy/Dark — identity comes from the combo, maturity
        // from the values (37.4 -> ROUGH).
        var result = SongGenreResolver.Resolve(
            Profile(42f, 38f, 25f, 15f, 10f, 14f, 8f, 8f));

        Assert.AreEqual(SongGenre.EmoRap, result.genre);
        Assert.That(result.genreScore, Is.EqualTo(37.4f).Within(.5f));
        Assert.AreEqual(SongQualityTier.Rough, result.qualityTier);
    }

    [Test]
    public void NoComboFits_IsUndefinedWithoutTier()
    {
        // Top 3 = Emotional/OldSchool/Digital: no genre's primary pair fits.
        var result = SongGenreResolver.Resolve(
            Profile(55f, 10f, 10f, 10f, 10f, 10f, 45f, 50f));

        Assert.AreEqual(SongGenre.Undefined, result.genre);
        Assert.AreEqual(SongQualityTier.None, result.qualityTier);
        Assert.AreEqual(SongGenre.Undefined, result.secondaryGenre);
    }

    [Test]
    public void SingleInflatedVibe_IsEmoRapButNeverQuality()
    {
        var result = SongGenreResolver.Resolve(
            Profile(96f, 15f, 36f, 10f, 5f, 10f, 5f, 5f));

        Assert.AreEqual(SongGenre.EmoRap, result.genre);
        // 96×.50 + 15×.30 + 36×.20 = 59.7 — one loud vibe cannot fake a
        // mature genre when its partners are thin.
        Assert.That(result.genreScore, Is.LessThan(65f));
        Assert.AreEqual(SongQualityTier.Standard, result.qualityTier);
    }

    [Test]
    public void MixedTop3_KeepsPrimaryAndNamesTheInfluence()
    {
        // Emotional 70 / Digital 65 / Dreamy 60: the song is emo rap with a
        // strong digital signature — EMO RAP + HYPERPOP influence.
        var result = SongGenreResolver.Resolve(
            Profile(70f, 60f, 25f, 10f, 10f, 20f, 65f, 10f));

        Assert.AreEqual(SongGenre.EmoRap, result.genre);
        Assert.AreEqual(SongGenre.Hyperpop, result.secondaryGenre);
        Assert.That(result.secondaryGenreScore, Is.GreaterThan(0f));
    }

    [Test]
    public void UndefinedHeaderShowsNoQuality()
    {
        var result = SongGenreResolver.Resolve(
            Profile(55f, 10f, 10f, 10f, 10f, 10f, 45f, 50f));
        Assert.AreEqual("UNDEFINED", SongGenreResolver.HeaderLabel(result, true));
        Assert.AreEqual("未定型", SongGenreResolver.HeaderLabel(result, false));

        var emo = SongGenreResolver.Resolve(
            Profile(85f, 55f, 75f, 20f, 10f, 30f, 10f, 10f));
        Assert.AreEqual("EMO RAP · GOOD",
            SongGenreResolver.HeaderLabel(emo, true));
        Assert.AreEqual("EMO RAP · 良品",
            SongGenreResolver.HeaderLabel(emo, false));
    }

    [Test]
    public void DebugReport_CoversEveryGenre()
    {
        var result = SongGenreResolver.Resolve(
            Profile(85f, 55f, 75f, 20f, 10f, 30f, 10f, 10f));
        var report = result.ToDebugString();

        Assert.That(result.candidates.Count, Is.EqualTo(7));
        StringAssert.Contains("[SongGenre]", report);
        StringAssert.Contains("valid = false", report);
        StringAssert.Contains("primary vibes not in Top 3", report);
        StringAssert.Contains("GOOD", report);
    }
}
