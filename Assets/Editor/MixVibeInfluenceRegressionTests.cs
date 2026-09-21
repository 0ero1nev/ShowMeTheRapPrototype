using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Player-facing regression for the complete material-to-song path:
/// Beat/Vocal form the backbone, while an audible SFX can color a close
/// decision and can move the release rating through the resulting vibe.
/// </summary>
public sealed class MixVibeInfluenceRegressionTests
{
    [MenuItem("Tools/Rap Or Die/Run Mix Vibe Influence Regression")]
    public static void RunFromMenu()
    {
        var tests = new MixVibeInfluenceRegressionTests();
        tests.BeatAndVocal_AreTheSongBackbone_OneInsertIsAccentWeight();
        tests.OneInsert_CannotOverwriteADecisiveBeatAndVocalStyle();
        tests.OneInsert_CanTipABorderlineSongIntoItsOwnStyle();
        tests.MatchingInsert_ChangesVibeModifierAndCanChangeReleaseGrade();
        Debug.Log("MixVibeInfluenceRegressionTests: 4/4 passed.");
        EditorUtility.DisplayDialog("Mix vibe regression",
            "4/4 player-facing mix vibe tests passed.", "OK");
    }

    private static VibeProfile Profile(float emotional = 0f,
        float dreamy = 0f, float dark = 0f, float energetic = 0f,
        float aggressive = 0f, float catchy = 0f, float digital = 0f,
        float oldSchool = 0f)
    {
        return new VibeProfile
        {
            emotional = emotional, dreamy = dreamy, dark = dark,
            energetic = energetic, aggressive = aggressive,
            catchy = catchy, digital = digital, oldSchool = oldSchool
        };
    }

    private static MusicFileData Material(MusicFileType type,
        VibeProfile vibe)
    {
        return new MusicFileData
        {
            type = type,
            vibeProfile = vibe,
            vibeManualOverride = true
        };
    }

    private static VibeProfile Mix(VibeProfile beat, VibeProfile vocal,
        VibeProfile sfx = null)
    {
        var materials = new List<MusicFileData>
        {
            Material(MusicFileType.Beat, beat),
            Material(MusicFileType.Vocal, vocal)
        };
        var influences = new List<float> { 1f, 1f };
        if (sfx != null)
        {
            materials.Add(Material(MusicFileType.SFX, sfx));
            influences.Add(FinalVibeResolver.MixInsertInfluence);
        }
        return FinalVibeResolver.Resolve(materials, influences);
    }

    [Test]
    public void BeatAndVocal_AreTheSongBackbone_OneInsertIsAccentWeight()
    {
        var result = Mix(
            Profile(emotional: 100f),
            Profile(dreamy: 100f),
            Profile(digital: 100f));

        var total = FinalVibeResolver.TypeWeight(MusicFileType.Beat) +
                    FinalVibeResolver.TypeWeight(MusicFileType.Vocal) +
                    FinalVibeResolver.TypeWeight(MusicFileType.SFX) *
                    FinalVibeResolver.MixInsertInfluence;
        Assert.That(result.emotional,
            Is.EqualTo(100f * 1.15f / total).Within(.01f));
        Assert.That(result.dreamy,
            Is.EqualTo(100f / total).Within(.01f));
        Assert.That(result.digital,
            Is.EqualTo(100f * .25f *
                FinalVibeResolver.MixInsertInfluence / total).Within(.01f));

        Assert.That(result.emotional, Is.GreaterThan(result.digital * 6f));
        Assert.That(result.dreamy, Is.GreaterThan(result.digital * 5f));
    }

    [Test]
    public void OneInsert_CannotOverwriteADecisiveBeatAndVocalStyle()
    {
        var decisiveTrap = Profile(emotional: 8f, dreamy: 8f, dark: 80f,
            energetic: 90f, aggressive: 70f, catchy: 12f, digital: 10f,
            oldSchool: 5f);
        var hyperpopEffect = Profile(emotional: 5f, dreamy: 8f, dark: 5f,
            energetic: 20f, aggressive: 10f, catchy: 100f, digital: 100f,
            oldSchool: 5f);

        var before = SongGenreResolver.Resolve(
            Mix(decisiveTrap, decisiveTrap));
        var after = SongGenreResolver.Resolve(
            Mix(decisiveTrap, decisiveTrap, hyperpopEffect));

        Assert.AreEqual(SongGenre.Trap, before.genre);
        Assert.AreEqual(SongGenre.Trap, after.genre,
            "one accent must not erase a decisive Beat/Vocal identity");
    }

    [Test]
    public void OneInsert_CanTipABorderlineSongIntoItsOwnStyle()
    {
        // Beat and Vocal deliberately sit on a close Trap/Hyperpop border.
        // The insert is an accent, but it is enough to resolve a real tie.
        var borderlineTrap = Profile(emotional: 8f, dreamy: 8f, dark: 55f,
            energetic: 58f, aggressive: 54f, catchy: 53f, digital: 52f,
            oldSchool: 6f);
        var hyperpopEffect = Profile(emotional: 5f, dreamy: 5f, dark: 5f,
            energetic: 0f, aggressive: 5f, catchy: 100f, digital: 100f,
            oldSchool: 5f);

        var before = SongGenreResolver.Resolve(
            Mix(borderlineTrap, borderlineTrap));
        var after = SongGenreResolver.Resolve(
            Mix(borderlineTrap, borderlineTrap, hyperpopEffect));

        Assert.AreEqual(SongGenre.Trap, before.genre);
        Assert.AreEqual(SongGenre.Hyperpop, after.genre,
            "an audible SFX should be able to color a borderline style");
    }

    [Test]
    public void MatchingInsert_ChangesVibeModifierAndCanChangeReleaseGrade()
    {
        // The backbone sits just under the 75-point genre-strength band.
        // A matching accent pushes the rendered song over that line.
        var nearQualityEmo = Profile(emotional: 82f, dreamy: 70f, dark: 60f,
            energetic: 10f, aggressive: 8f, catchy: 12f, digital: 8f,
            oldSchool: 6f);
        var premiumEmoEffect = Profile(emotional: 95f, dreamy: 90f,
            dark: 85f, energetic: 8f, aggressive: 6f, catchy: 12f,
            digital: 5f, oldSchool: 5f);

        var withoutSfx = VibeQualityPolicy.EvaluateReleaseModifier(
            Mix(nearQualityEmo, nearQualityEmo), 20f);
        var withSfx = VibeQualityPolicy.EvaluateReleaseModifier(
            Mix(nearQualityEmo, nearQualityEmo, premiumEmoEffect), 20f);

        Assert.AreEqual(SongGenre.EmoRap, withoutSfx.genre);
        Assert.AreEqual(SongGenre.EmoRap, withSfx.genre);
        Assert.That(withoutSfx.genreScore, Is.LessThan(75f));
        Assert.That(withSfx.genreScore, Is.GreaterThanOrEqualTo(75f));
        Assert.That(withSfx.modifier,
            Is.GreaterThanOrEqualTo(withoutSfx.modifier + 5f));

        const int ratingBeforeVibe = 64;
        var gradeWithout = EnglishReleaseReviewPolicy.GradeForRating(
            Mathf.RoundToInt(ratingBeforeVibe + withoutSfx.modifier));
        var gradeWith = EnglishReleaseReviewPolicy.GradeForRating(
            Mathf.RoundToInt(ratingBeforeVibe + withSfx.modifier));
        Assert.AreEqual("A", gradeWithout);
        Assert.AreEqual("S", gradeWith,
            "the SFX vibe must reach the same rating/grade path as the song");
    }
}
