using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class VocalProductionScoringPolicyTests
{
    private readonly List<AudioClip> clips = new List<AudioClip>();

    [TearDown]
    public void TearDown()
    {
        foreach (var clip in clips)
            if (clip != null) Object.DestroyImmediate(clip);
        clips.Clear();
    }

    [Test]
    public void AuthoredVocalProducesIndependentComponentScores()
    {
        var vocal = Vocal("store_mixer_beat_13", 120f, "C minor");
        var beat = Beat(120f, "C minor");

        var result = VocalProductionScoringPolicy.Analyze(
            new[] { vocal }, new[] { beat });

        Assert.AreEqual(1, result.vocalSourceCount);
        Assert.Greater(result.rhythm, 0);
        Assert.Greater(result.technical, 0);
        Assert.Greater(result.energy, 0);
        Assert.Greater(result.pitch, 0);
        Assert.Greater(result.content, 0);
        Assert.Greater(result.beatFit, 80);
        Assert.Greater(result.total, 0);
    }

    [Test]
    public void MatchingBeatScoresHigherThanTempoAndKeyConflict()
    {
        var vocal = Vocal("store_mixer_beat_14", 120f, "C minor");
        var matching = VocalProductionScoringPolicy.Analyze(
            new[] { vocal }, new[] { Beat(120f, "C minor") });
        var conflicting = VocalProductionScoringPolicy.Analyze(
            new[] { vocal }, new[] { Beat(173f, "F# minor") });

        Assert.Greater(matching.beatFit, conflicting.beatFit);
        Assert.Greater(matching.total, conflicting.total);
    }

    [Test]
    public void SilentAssetCannotReceiveCompatibilityOnlyPoints()
    {
        var clip = AudioClip.Create("silence", 44100, 1, 44100, false);
        clips.Add(clip);
        var vocal = new MusicFileData
        {
            id = "store_mixer_beat_15", type = MusicFileType.Vocal,
            bpm = 120f, clip = clip
        };

        var result = VocalProductionScoringPolicy.Analyze(
            new[] { vocal }, new[] { Beat(120f, "C minor") });

        Assert.AreEqual(0, result.vocalSourceCount);
        Assert.AreEqual(0, result.total);
    }

    [Test]
    public void TotalUsesDocumentedWeights()
    {
        var result = VocalProductionScoringPolicy.FinalizeScores(
            new VocalProductionScoreData
            {
                vocalSourceCount = 1,
                rhythm = 80, technical = 70, energy = 60,
                pitch = 50, content = 40, beatFit = 90
            });

        Assert.AreEqual(69, result.total);
    }

    private MusicFileData Vocal(string id, float bpm, string key)
    {
        const int sampleRate = 12000;
        const float duration = 4f;
        var values = new float[Mathf.RoundToInt(sampleRate * duration)];
        for (var index = 0; index < values.Length; index++)
        {
            var time = index / (float)sampleRate;
            var phase = time % .25f;
            var envelope = phase < .085f
                ? Mathf.Sin(Mathf.PI * phase / .085f) : 0f;
            values[index] = Mathf.Sin(time * 220f * Mathf.PI * 2f) *
                            envelope * .24f;
        }
        var clip = AudioClip.Create(id, values.Length, 1, sampleRate, false);
        clip.SetData(values, 0);
        clips.Add(clip);
        return new MusicFileData
        {
            id = id, type = MusicFileType.Vocal, bpm = bpm, key = key,
            energy = 72f, clip = clip
        };
    }

    private static MusicFileData Beat(float bpm, string key)
    {
        return new MusicFileData
        {
            id = "beat_" + bpm, type = MusicFileType.Beat,
            bpm = bpm, key = key, energy = 72f
        };
    }
}
