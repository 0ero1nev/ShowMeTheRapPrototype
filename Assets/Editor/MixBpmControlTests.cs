using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class MixBpmControlTests
{
    private const BindingFlags PrivateStatic = BindingFlags.Static |
                                               BindingFlags.NonPublic;

    [TestCase(20f, 60f)]
    [TestCase(92.4f, 92f)]
    [TestCase(260f, 200f)]
    public void MixerBpmControlClampsAndRounds(float input, float expected)
    {
        Assert.AreEqual(expected, CallStatic<float>("ClampMixSlotBpm", input));
    }

    [Test]
    public void SelectedBeatBpmControlsRenderedPlaybackDuration()
    {
        var source = AudioClip.Create("80 BPM beat", 2000, 1, 1000, false);
        var samples = new float[2000];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Sin(index * Mathf.PI * 2f / 40f) * .2f;
        source.SetData(samples, 0);
        var beat = new MusicFileData
        {
            id = "tempo-test", displayName = "tempo-test.wav",
            type = MusicFileType.Beat, bpm = 80f, clip = source,
            energy = 50f, tags = new List<string> { "beat" }
        };
        var files = new[] { beat };
        var analysis = MixAlchemyPolicy.Analyze(files, 11);

        var rendered = AudioMixProcessor.Render(files, analysis, 11,
            inputTempoBpms: new[] { 200f });

        Assert.IsNotNull(rendered);
        Assert.That(rendered.length, Is.EqualTo(.8f).Within(.002f));
        Assert.AreEqual(80f, beat.bpm,
            "Changing a mixer slot must not rewrite the library file BPM.");
        Object.DestroyImmediate(rendered);
        Object.DestroyImmediate(source);
    }

    [Test]
    public void MixOutputUsesTheAdjustedBeatBpmEvenWhenVocalIsAnchor()
    {
        var inputs = new List<MusicFileData>
        {
            new MusicFileData { type = MusicFileType.Vocal, bpm = 0f },
            new MusicFileData { type = MusicFileType.Beat, bpm = 92f }
        };
        var selected = new[] { 0f, 108f };

        Assert.AreEqual(108f, CallStatic<float>("SelectedMixBpm",
            inputs, selected, 0));
    }

    private static T CallStatic<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, PrivateStatic)
            .Invoke(null, args);
}
