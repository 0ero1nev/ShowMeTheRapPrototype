using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class VibeProfileResolverTests
{
    [MenuItem("Tools/Rap Or Die/Run Vibe Regression Tests")]
    public static void RunFromMenu()
    {
        var tests = new VibeProfileResolverTests();
        tests.ExistingDna_IsTheStrongestEvidence();
        tests.DirectDna_DoesNotDoubleCountLegacyFeeling();
        tests.FileNameKeyword_IsOnlyAWeakTendency();
        tests.ManualOverride_IsNeverReplaced();
        tests.GeneratedProfile_HasAtMostThreeProminentVibes();
        tests.Sfx_KeepsFullProfileButGetsLowerSongWeight();
        tests.BatchScope_ExcludesPlaybackOnlySounds();
        tests.VibeProfile_SurvivesLibraryJsonRoundTrip();
        tests.StorePreviewClassification_ProducesMeaningfulTopThree();
        new MixSourcePagingTests()
            .MaterialHoverShowsTheSameThreeRankedVibeValues();
        Debug.Log("VibeProfileResolverTests: 10/10 passed.");
        EditorUtility.DisplayDialog("Vibe regression",
            "10/10 Vibe tests passed.", "OK");
    }

    [Test]
    public void ExistingDna_IsTheStrongestEvidence()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Beat,
            displayName = "happy_cloud.wav",
            musicDNA = new MusicDNA()
        };
        file.musicDNA.Set("boom_bap", 90f);
        file.musicDNA.Set("era_90s", 88f);

        float confidence;
        bool existingDNA;
        var vibe = VibeProfileResolver.ResolveMaterialVibe(file,
            "beat", file.displayName, out confidence, out existingDNA);

        Assert.IsTrue(existingDNA);
        Assert.That(vibe.oldSchool, Is.GreaterThan(vibe.dreamy));
        Assert.That(confidence, Is.GreaterThanOrEqualTo(.85f));
    }

    [Test]
    public void DirectDna_DoesNotDoubleCountLegacyFeeling()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Beat,
            displayName = "plain.wav",
            energy = 82f,
            darkness = 68f,
            aggression = 76f,
            musicDNA = new MusicDNA()
        };
        file.musicDNA.Set("energy", 82f);
        file.musicDNA.Set("darkness", 68f);
        file.musicDNA.Set("aggression", 76f);

        var vibe = VibeProfileResolver.ResolveMaterialVibe(file);

        Assert.That(vibe.energetic, Is.EqualTo(82f));
        Assert.That(vibe.dark, Is.EqualTo(68f));
        Assert.That(vibe.aggressive, Is.EqualTo(76f));
    }

    [Test]
    public void FileNameKeyword_IsOnlyAWeakTendency()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Sample,
            displayName = "sad.wav"
        };
        float confidence;
        bool existingDNA;
        var vibe = VibeProfileResolver.ResolveMaterialVibe(file, "",
            file.displayName, out confidence, out existingDNA);

        Assert.IsFalse(existingDNA);
        Assert.That(vibe.emotional, Is.LessThan(60f));
        Assert.That(confidence, Is.InRange(.3f, .6f));
    }

    [Test]
    public void ManualOverride_IsNeverReplaced()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Beat,
            displayName = "rage_hyperpop.wav",
            vibeManualOverride = true,
            vibeProfile = new VibeProfile { emotional = 77f },
            vibeConfidence = 1f
        };

        Assert.IsFalse(VibeProfileResolver.RebuildMaterialVibe(file));
        Assert.That(file.vibeProfile.emotional, Is.EqualTo(77f));
        Assert.That(file.vibeProfile.aggressive, Is.EqualTo(0f));
    }

    [Test]
    public void GeneratedProfile_HasAtMostThreeProminentVibes()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Vocal,
            displayName = "all.wav",
            tags = new List<string>
            {
                "sad", "ambient", "dark", "party", "rage", "pop",
                "glitch", "boom-bap"
            }
        };
        var vibe = VibeProfileResolver.ResolveMaterialVibe(file);
        Assert.That(vibe.ToArray().Count(value => value >= 25f),
            Is.LessThanOrEqualTo(3));
    }

    [Test]
    public void Sfx_KeepsFullProfileButGetsLowerSongWeight()
    {
        var effect = new MusicFileData
        {
            type = MusicFileType.SFX,
            displayName = "arcade_glitch.wav",
            tags = new List<string> { "glitch", "digital" }
        };
        VibeProfileResolver.RebuildMaterialVibe(effect);

        Assert.That(effect.vibeProfile.digital, Is.GreaterThanOrEqualTo(60f));
        Assert.That(FinalVibeResolver.TypeWeight(MusicFileType.SFX),
            Is.LessThan(FinalVibeResolver.TypeWeight(MusicFileType.Beat)));
    }

    [Test]
    public void BatchScope_ExcludesPlaybackOnlySounds()
    {
        Assert.IsTrue(MaterialVibeBatchTool.IsSongMaterialPath(
            "Assets/Resources/Audio/StoreBeats/CrateBeat01.mp3"));
        Assert.IsTrue(MaterialVibeBatchTool.IsSongMaterialPath(
            "Assets/Resources/Audio/Kits/CC0Indigo/Kick.wav"));
        Assert.IsFalse(MaterialVibeBatchTool.IsSongMaterialPath(
            "Assets/Resources/Audio/UI/DialogueChoiceConfirm.wav"));
        Assert.IsFalse(MaterialVibeBatchTool.IsSongMaterialPath(
            "Assets/Resources/Audio/Ambience/StudioLobbyMuffled.mp3"));
    }

    [Test]
    public void VibeProfile_SurvivesLibraryJsonRoundTrip()
    {
        var source = new MusicFileData
        {
            id = "round-trip",
            vibeProfile = new VibeProfile { dreamy = 72f, digital = 31f },
            vibeAutoGenerated = true,
            vibeConfidence = .87f
        };
        var restored = JsonUtility.FromJson<MusicFileData>(
            JsonUtility.ToJson(source));

        Assert.That(restored.vibeProfile.dreamy, Is.EqualTo(72f));
        Assert.That(restored.vibeProfile.digital, Is.EqualTo(31f));
        Assert.IsTrue(restored.vibeAutoGenerated);
        Assert.That(restored.vibeConfidence, Is.EqualTo(.87f));
    }

    [Test]
    public void StorePreviewClassification_ProducesMeaningfulTopThree()
    {
        var file = new MusicFileData
        {
            type = MusicFileType.Beat,
            displayName = "Engine Room.wav"
        };
        float confidence;
        bool existingDna;
        var vibe = VibeProfileResolver.ResolveMaterialVibe(file,
            "INDUSTRIAL TRAP DARK MECHANICAL", file.displayName,
            out confidence, out existingDna);

        Assert.That(vibe.dark, Is.GreaterThanOrEqualTo(60f));
        Assert.That(vibe.aggressive, Is.GreaterThanOrEqualTo(40f));
        Assert.That(vibe.digital, Is.GreaterThanOrEqualTo(40f));
        Assert.That(vibe.ToArray().Count(value => value >= 25f),
            Is.EqualTo(3));
    }
}
