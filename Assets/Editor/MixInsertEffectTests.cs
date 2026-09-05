using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class MixInsertEffectTests
{
    private static bool MeetsMinimum(List<MusicFileData> inputs,
        MusicFileData effect)
    {
        return (bool)typeof(ShowMeTheRapDemo).GetMethod(
                "MixAlchemyInputsMeetMinimum", BindingFlags.Static |
                BindingFlags.NonPublic)
            .Invoke(null, new object[] { inputs, effect });
    }

    [Test]
    public void InsertAtZeroPlaysEffectBeforeTheMixStarts()
    {
        var mix = AudioClip.Create("mix", 10, 1, 1000, false);
        mix.SetData(new[]
            { .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .7f, .6f }, 0);
        var effect = AudioClip.Create("effect", 2, 1, 1000, false);
        effect.SetData(new[] { .9f, .8f }, 0);

        var result = AudioMixProcessor.InsertOneShot(mix, effect, 0f, 1f);
        var samples = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(samples, 0));

        Assert.AreEqual(12, result.samples);
        Assert.That(samples[0], Is.EqualTo(.9f).Within(.0001f));
        Assert.That(samples[1], Is.EqualTo(.8f).Within(.0001f));
        Assert.That(samples[2], Is.EqualTo(.1f).Within(.0001f));
        Assert.That(samples[11], Is.EqualTo(.6f).Within(.0001f));

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(mix);
        Object.DestroyImmediate(effect);
    }

    [Test]
    public void InsertInMiddlePushesTheRemainingMixLater()
    {
        var mix = AudioClip.Create("mix", 6, 1, 1000, false);
        mix.SetData(new[] { .1f, .2f, .3f, .4f, .5f, .6f }, 0);
        var effect = AudioClip.Create("effect", 2, 1, 1000, false);
        effect.SetData(new[] { .8f, .9f }, 0);

        var result = AudioMixProcessor.InsertOneShot(mix, effect, .003f, 1f);
        var samples = new float[result.samples];
        Assert.IsTrue(result.GetData(samples, 0));

        Assert.AreEqual(8, result.samples);
        Assert.That(samples[0], Is.EqualTo(.1f).Within(.0001f));
        Assert.That(samples[2], Is.EqualTo(.3f).Within(.0001f));
        Assert.That(samples[3], Is.EqualTo(.8f).Within(.0001f));
        Assert.That(samples[4], Is.EqualTo(.9f).Within(.0001f));
        Assert.That(samples[5], Is.EqualTo(.4f).Within(.0001f));
        Assert.That(samples[7], Is.EqualTo(.6f).Within(.0001f));

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(mix);
        Object.DestroyImmediate(effect);
    }

    [Test]
    public void OneBeatOrVocalPlusInsertSfxUnlocksMixing()
    {
        var effect = new MusicFileData
            { id = "insert", type = MusicFileType.SFX };

        Assert.IsTrue(MeetsMinimum(new List<MusicFileData>
            { new MusicFileData { type = MusicFileType.Beat } }, effect));
        Assert.IsTrue(MeetsMinimum(new List<MusicFileData>
            { new MusicFileData { type = MusicFileType.Vocal } }, effect));
        Assert.IsFalse(MeetsMinimum(new List<MusicFileData>
            { new MusicFileData { type = MusicFileType.Beat } }, null));
        Assert.IsFalse(MeetsMinimum(new List<MusicFileData>
            { new MusicFileData { type = MusicFileType.FullMix } }, effect));
    }

    [Test]
    public void SingleTrackCanRenderBeforeTheInsertIsApplied()
    {
        var source = AudioClip.Create("beat", 10, 1, 1000, false);
        source.SetData(new[]
            { .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .7f, .6f }, 0);
        var file = new MusicFileData
        {
            id = "beat", displayName = "beat.wav",
            type = MusicFileType.Beat, clip = source, energy = 60f
        };
        var files = new List<MusicFileData> { file };
        var analysis = MixAlchemyPolicy.Analyze(files, 11);
        var result = AudioMixProcessor.Render(files, analysis, 11);

        Assert.IsNotNull(result);
        Assert.AreEqual(source.samples, result.samples);

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(source);
    }
}
