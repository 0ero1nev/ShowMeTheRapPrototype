using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class MixAlchemyPolicyTests
{
    [Test]
    public void EveryGeneratedMixNameHasAChineseVersionAndEnglishIsStable()
    {
        var names = new[]
        {
            "this_should_not_work.wav", "accidental_banger.wav",
            "DO_NOT_UPLOAD.wav", "what_happened.wav", "untitled_disaster.wav",
            "internet_mix_07.wav", "final_final_REAL.wav", "why_is_it_louder.wav",
            "nightshift_mix.wav", "final_mix.wav", "demo_03.wav"
        };
        foreach (var name in names)
        {
            Assert.AreEqual(name, GameLocalization.LocalizeGeneratedMixFileName(
                GameUiLanguage.English, name));
            var chinese = GameLocalization.LocalizeGeneratedMixFileName(
                GameUiLanguage.Chinese, name);
            Assert.AreNotEqual(name, chinese, name);
            Assert.That(chinese, Does.EndWith(".wav"), name);
            Assert.That(chinese, Does.Not.Contain("[mix.name."), name);
        }
        Assert.AreEqual("发生了什么.wav",
            GameLocalization.LocalizeGeneratedMixFileName(
                GameUiLanguage.Chinese, "what_happened.wav"));
    }

    [Test]
    public void GeneratedMixNameLocalizationLeavesCustomNamesUntouched()
    {
        Assert.AreEqual("我的歌.wav", GameLocalization.LocalizeGeneratedMixFileName(
            GameUiLanguage.Chinese, "我的歌.wav"));
        Assert.AreEqual("custom_title.wav", GameLocalization.LocalizeGeneratedMixFileName(
            GameUiLanguage.Chinese, "custom_title.wav"));
    }

    [Test]
    public void BeatAndVocalBecomeCleanMix()
    {
        var files = new List<MusicFileData>
        {
            File(MusicFileType.Beat, 142f, 18f, 78f),
            File(MusicFileType.Vocal, 142f, 12f, 68f)
        };

        var result = MixAlchemyPolicy.Analyze(files, 100);

        Assert.AreEqual(MixArchetype.Clean, result.archetype);
        Assert.Greater(result.compatibility, 70f);
        Assert.AreEqual(0, result.anchorIndex);
    }

    [Test]
    public void InternetTagKeepsRecipeFamilyStableAcrossVariations()
    {
        var files = new List<MusicFileData>
        {
            File(MusicFileType.Beat, 140f, 18f, 74f),
            File(MusicFileType.Vocal, 140f, 24f, 66f),
            File(MusicFileType.SFX, 0f, 72f, 55f, "anime", "internet")
        };

        var first = MixAlchemyPolicy.Analyze(files, 10);
        var second = MixAlchemyPolicy.Analyze(files, 999);

        Assert.AreEqual(MixArchetype.Internet, first.archetype);
        Assert.AreEqual(first.archetype, second.archetype);
    }

    [Test]
    public void BadCombinationsRemainMixableAndBecomeChaotic()
    {
        var files = new List<MusicFileData>
        {
            File(MusicFileType.Beat, 80f, 70f, 75f),
            File(MusicFileType.Beat, 145f, 74f, 82f),
            File(MusicFileType.Beat, 190f, 76f, 88f),
            File(MusicFileType.Vocal, 95f, 64f, 70f),
            File(MusicFileType.Vocal, 160f, 68f, 72f)
        };

        var result = MixAlchemyPolicy.Analyze(files, 42);

        Assert.AreEqual(MixArchetype.Chaotic, result.archetype);
        Assert.Greater(result.chaos, 65f);
        Assert.IsNotEmpty(result.fileName);
    }

    [Test]
    public void TwoBeatsCanBeMixedWithoutVocals()
    {
        var files = new List<MusicFileData>
        {
            File(MusicFileType.Beat, 120f, 20f, 68f),
            File(MusicFileType.Beat, 128f, 32f, 76f)
        };

        var result = MixAlchemyPolicy.Analyze(files, 24);

        Assert.IsNotNull(result);
        Assert.AreEqual(0, result.anchorIndex);
        Assert.IsNotEmpty(result.fileName);
    }

    [Test]
    public void FullMixCanBeNestedAndAdvancesGeneration()
    {
        var oldMix = File(MusicFileType.FullMix, 120f, 35f, 70f);
        oldMix.generation = 3;
        var files = new List<MusicFileData>
        {
            oldMix,
            File(MusicFileType.SFX, 0f, 25f, 45f, "glitch")
        };

        var result = MixAlchemyPolicy.Analyze(files, 7);

        Assert.AreEqual(4, result.generation);
        Assert.Contains("DEEP FRIED", result.resultTags);
    }

    [Test]
    public void GenealogyRecordsParentsAndRespectsCapacity()
    {
        var beat = File(MusicFileType.Beat, 140f, 10f, 70f);
        beat.id = "beat_a";
        beat.aggression = 70f;
        var vocal = File(MusicFileType.Vocal, 140f, 12f, 64f);
        vocal.id = "vocal_a";
        vocal.aggression = 72f;

        var genetics = MixGeneticsSystem.Resolve(
            new List<MusicFileData> { beat, vocal });

        Assert.AreEqual(1, genetics.generation);
        CollectionAssert.AreEquivalent(new[] { "beat_a", "vocal_a" },
            genetics.parentIds);
        Assert.LessOrEqual(SumDominance(genetics.genes),
            MixGeneticsSystem.GeneCapacity + .01f);
        Assert.Greater(genetics.genes.Count, 0);
    }

    [Test]
    public void FreshAudioOutgrowsDecayedAncestorGenes()
    {
        var beat = File(MusicFileType.Beat, 140f, 12f, 72f);
        beat.id = "beat_a";
        var vocal = File(MusicFileType.Vocal, 140f, 12f, 66f);
        vocal.id = "vocal_a";
        var first = MixGeneticsSystem.Resolve(
            new List<MusicFileData> { beat, vocal });
        var firstDrums = MixGeneticsSystem.Dominance(first.genes, "drums");

        var parentMix = File(MusicFileType.FullMix, 140f, 35f, 70f);
        parentMix.id = "mix_01";
        parentMix.generation = first.generation;
        parentMix.genes = first.genes;
        parentMix.parentIds = first.parentIds;
        var anime = File(MusicFileType.SFX, 0f, 45f, 52f,
            "anime", "cute", "internet");
        anime.id = "anime_sfx";

        var second = MixGeneticsSystem.Resolve(
            new List<MusicFileData> { parentMix, anime });
        var secondDrums = MixGeneticsSystem.Dominance(second.genes, "drums");
        var animeDominance = MixGeneticsSystem.Dominance(second.genes, "anime");

        Assert.AreEqual(2, second.generation);
        Assert.Less(secondDrums, firstDrums);
        Assert.Greater(animeDominance, secondDrums);
        Assert.Greater(second.inputInfluences[1], second.inputInfluences[0]);
    }

    [Test]
    public void DominantInternetGenesDriveRecipeAndDsp()
    {
        var oldMix = File(MusicFileType.FullMix, 140f, 18f, 68f);
        oldMix.id = "mix_old";
        oldMix.generation = 2;
        var anime = File(MusicFileType.SFX, 0f, 20f, 50f,
            "anime", "glitch", "internet");
        anime.id = "anime_new";

        var result = MixAlchemyPolicy.Analyze(
            new List<MusicFileData> { oldMix, anime }, 88);

        Assert.AreEqual(MixArchetype.Internet, result.archetype);
        Assert.Contains("PITCH SHIFT", result.effects);
        Assert.Contains("STUTTER", result.effects);
        Assert.AreEqual(3, result.generation);
    }

    [Test]
    public void ProducerFeatBeatIsReadableByOfflineMixer()
    {
        var beat = Resources.Load<AudioClip>(
            "Audio/Feat/BasementChromeFeat60");

        Assert.IsNotNull(beat);
        if (beat.loadState == AudioDataLoadState.Unloaded)
            Assert.IsTrue(beat.LoadAudioData());
        Assert.AreEqual(AudioDataLoadState.Loaded, beat.loadState);
        var samples = new float[Mathf.Min(beat.samples * beat.channels, 8192)];
        Assert.IsTrue(beat.GetData(samples, 0),
            "The task beat must use Decompress On Load for offline mixing.");
        Assert.That(Peak(samples), Is.GreaterThan(.001f));
    }

    [Test]
    public void RenderKeepsBeatAudibleAfterShortVocalEnds()
    {
        var beatClip = Tone("beat", 2f, 110f, .28f);
        var vocalClip = Tone("vocal", .5f, 440f, .18f);
        AudioClip result = null;
        try
        {
            var files = new List<MusicFileData>
            {
                File(MusicFileType.Vocal, 92f, 10f, 65f),
                File(MusicFileType.Beat, 146f, 10f, 72f)
            };
            files[0].clip = vocalClip;
            files[1].clip = beatClip;
            var analysis = MixAlchemyPolicy.Analyze(files, 77);

            result = AudioMixProcessor.Render(files, analysis, 77);

            Assert.IsNotNull(result);
            var tail = new float[4096 * result.channels];
            Assert.IsTrue(result.GetData(tail,
                Mathf.RoundToInt(result.frequency * 1.25f)));
            Assert.That(Peak(tail), Is.GreaterThan(.02f),
                "The Beat must remain in the output after the Vocal ends.");
        }
        finally
        {
            if (result != null) Object.DestroyImmediate(result);
            Object.DestroyImmediate(vocalClip);
            Object.DestroyImmediate(beatClip);
        }
    }

    [Test]
    public void ExportedMixKeepsLeadVocalInFrontOfBeat()
    {
        var beat = File(MusicFileType.Beat, 140f, 10f, 70f);
        var vocal = File(MusicFileType.Vocal, 140f, 10f, 70f);
        var files = new List<MusicFileData> { beat, vocal };
        var analysis = MixAlchemyPolicy.Analyze(files, 31);

        var beatGain = AudioMixProcessor.InputGain(beat, analysis, 0);
        var vocalGain = AudioMixProcessor.InputGain(vocal, analysis, 1);

        Assert.That(vocalGain / beatGain, Is.GreaterThanOrEqualTo(1.75f),
            "The exported master must keep the lead vocal clearly above the beat.");
    }

    private static AudioClip Tone(string name, float duration,
        float frequency, float amplitude)
    {
        const int sampleRate = 8000;
        var samples = new float[Mathf.RoundToInt(duration * sampleRate)];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Sin(index * frequency * Mathf.PI * 2f /
                sampleRate) * amplitude;
        var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float Peak(float[] samples)
    {
        var peak = 0f;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        return peak;
    }

    private static float SumDominance(List<AudioGene> genes)
    {
        var total = 0f;
        foreach (var gene in genes) total += gene.dominance;
        return total;
    }

    private static MusicFileData File(MusicFileType type, float bpm,
        float chaos, float energy, params string[] tags)
    {
        return new MusicFileData
        {
            type = type,
            bpm = bpm,
            chaos = chaos,
            energy = energy,
            tags = new List<string>(tags)
        };
    }
}
