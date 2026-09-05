using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class MixInputVolumeTests
{
    [Test]
    public void VocalGeneticInfluenceKeepsAMinimumLeadLevel()
    {
        var analysis = new MixAnalysisResult();
        analysis.inputInfluences.Add(.22f);
        var vocal = new MusicFileData { type = MusicFileType.Vocal };

        Assert.That(AudioMixProcessor.InputGain(vocal, analysis, 0),
            Is.EqualTo(.72f).Within(.0001f));
    }

    [Test]
    public void ZeroSlotVolumeMutesThatInputInRenderedMix()
    {
        var clip = AudioClip.Create("volume source", 32, 1, 8000, false);
        var source = new float[32];
        for (var i = 0; i < source.Length; i++) source[i] = .2f;
        Assert.IsTrue(clip.SetData(source, 0));
        var file = new MusicFileData
        {
            id = "volume-test", type = MusicFileType.Vocal, clip = clip
        };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0, archetype = MixArchetype.Clean,
            fileName = "volume test"
        };
        analysis.inputInfluences.Add(1f);

        var result = AudioMixProcessor.Render(new[] { file }, analysis, 1,
            false, .5f, new List<float> { 0f });
        Assert.IsNotNull(result);
        var rendered = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(rendered, 0));
        foreach (var sample in rendered)
            Assert.That(sample, Is.EqualTo(0f).Within(.000001f));

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void MultiTrackMixReceivesOnlyLimitedUpwardMasterGain()
    {
        var beatClip = ConstantClip("quiet beat", .1f);
        var vocalClip = ConstantClip("quiet vocal", .1f);
        var files = new[]
        {
            new MusicFileData { type = MusicFileType.Beat, clip = beatClip },
            new MusicFileData { type = MusicFileType.Vocal, clip = vocalClip }
        };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0, archetype = MixArchetype.Clean,
            fileName = "quiet mix"
        };
        analysis.inputInfluences.Add(1f);
        analysis.inputInfluences.Add(1f);
        analysis.effects.Add("HYPER VOCAL");

        var result = AudioMixProcessor.Render(files, analysis, 2);
        Assert.IsNotNull(result);
        var rendered = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(rendered, 0));
        Assert.That(rendered[0],
            Is.EqualTo(.14f * Mathf.Pow(10f, 3f / 20f)).Within(.001f));
        Assert.That(rendered[0], Is.LessThan(.9f));

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(beatClip);
        Object.DestroyImmediate(vocalClip);
    }

    private static AudioClip ConstantClip(string name, float value)
    {
        var clip = AudioClip.Create(name, 64, 1, 8000, false);
        var samples = new float[64];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = value;
        Assert.IsTrue(clip.SetData(samples, 0));
        return clip;
    }
}
