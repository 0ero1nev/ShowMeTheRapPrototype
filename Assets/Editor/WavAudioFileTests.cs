using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class WavAudioFileTests
{
    [Test]
    public void WriteMixDelaysVocalAndKeepsBeatTimeline()
    {
        var beat = CreateClip("Beat", new[] { .25f, .25f, .25f, .25f });
        var vocal = CreateClip("Vocal", new[] { .5f, .5f, .5f, .5f });
        var path = TemporaryWavPath();
        AudioClip result = null;
        try
        {
            WavAudioFile.WriteMix(beat, 1f, vocal, 1f, .002f, path);
            result = WavAudioFile.Read(path, "Mixed");
            Assert.That(result, Is.Not.Null);
            Assert.That(result.frequency, Is.EqualTo(1000));
            Assert.That(result.samples, Is.EqualTo(6));
            var samples = new float[result.samples];
            Assert.That(result.GetData(samples, 0), Is.True);
            Assert.That(samples[0], Is.EqualTo(.25f).Within(.001f));
            Assert.That(samples[1], Is.EqualTo(.25f).Within(.001f));
            Assert.That(samples[2], Is.EqualTo(.75f).Within(.001f));
            Assert.That(samples[5], Is.EqualTo(.5f).Within(.001f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(beat);
            UnityEngine.Object.DestroyImmediate(vocal);
            if (result != null) UnityEngine.Object.DestroyImmediate(result);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Test]
    public void WriteMixNegativeOffsetSkipsVocalLeadIn()
    {
        var vocal = CreateClip("Vocal", new[] { .1f, .2f, .3f, .4f });
        var path = TemporaryWavPath();
        AudioClip result = null;
        try
        {
            WavAudioFile.WriteMix(null, 0f, vocal, 1f, -.002f, path);
            result = WavAudioFile.Read(path, "Mixed");
            Assert.That(result, Is.Not.Null);
            Assert.That(result.samples, Is.EqualTo(2));
            var samples = new float[result.samples];
            Assert.That(result.GetData(samples, 0), Is.True);
            Assert.That(samples[0], Is.EqualTo(.3f).Within(.001f));
            Assert.That(samples[1], Is.EqualTo(.4f).Within(.001f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(vocal);
            if (result != null) UnityEngine.Object.DestroyImmediate(result);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static AudioClip CreateClip(string name, float[] samples)
    {
        var clip = AudioClip.Create(name, samples.Length, 1, 1000, false);
        Assert.That(clip.SetData(samples, 0), Is.True);
        return clip;
    }

    private static string TemporaryWavPath()
    {
        return Path.Combine(Path.GetTempPath(),
            $"show-me-the-rap-mix-{Guid.NewGuid():N}.wav");
    }
}
