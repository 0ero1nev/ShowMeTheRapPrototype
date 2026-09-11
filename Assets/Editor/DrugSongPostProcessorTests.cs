using NUnit.Framework;
using UnityEngine;

public sealed class DrugSongPostProcessorTests
{
    [Test]
    public void NormalSongPcmIsCompletelyUnchanged()
    {
        var clip = CreateClip("normal", 10f, 2);
        var before = Read(clip);
        var plan = DrugSongPostProcessor.Plan("normal-song", clip.length,
            false);
        var result = DrugSongPostProcessor.BakePlanned(clip, plan);
        Assert.IsNull(plan);
        Assert.AreSame(clip, result);
        CollectionAssert.AreEqual(before, Read(clip));
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void DrugTaskSongCanPlanAndBakeOneTapeStop()
    {
        var id = FindTapeStopSongId();
        var clip = CreateClip(id, 10f, 2);
        var plan = DrugSongPostProcessor.Plan(id, clip.length, true);
        Assert.IsNotNull(plan);
        Assert.AreEqual(DrugFxType.TapeStop, plan.fxType);
        var result = DrugSongPostProcessor.BakePlanned(clip, plan);
        Assert.AreNotSame(clip, result);
        Assert.IsTrue(plan.baked);
        Assert.That(MeanAbsoluteDifference(Read(clip), Read(result)),
            Is.GreaterThan(.001f));
        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void BakedSongLengthMatchesCleanSong()
    {
        var id = FindTapeStopSongId();
        var clip = CreateClip(id, 10f, 2);
        var result = DrugSongPostProcessor.BakePlanned(clip,
            DrugSongPostProcessor.Plan(id, clip.length, true));
        Assert.AreEqual(clip.samples, result.samples);
        Assert.AreEqual(clip.length, result.length, .0001f);
        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void EveryChannelKeepsTheSameFrameCount()
    {
        const int channels = 4;
        var source = Signal(8000, 10f, channels);
        var originalLength = source.Length;
        DrugSongPostProcessor.BakeTapeStop(source, 8000, channels, 4f,
            .8f, .05f, .02f, 3);
        Assert.AreEqual(originalLength, source.Length);
        Assert.AreEqual(0, source.Length % channels);
        Assert.AreEqual(80000, source.Length / channels);
    }

    [Test]
    public void PcmAfterEffectKeepsTheOriginalTimeline()
    {
        const int rate = 8000;
        const int channels = 2;
        const float start = 4f;
        const float duration = .8f;
        var source = Signal(rate, 10f, channels);
        var original = (float[])source.Clone();
        DrugSongPostProcessor.BakeTapeStop(source, rate, channels, start,
            duration, .05f, .02f, 3);
        var firstFrameAfterEffect = Mathf.RoundToInt((start + duration) * rate);
        for (var frame = firstFrameAfterEffect;
             frame < source.Length / channels; frame++)
            for (var channel = 0; channel < channels; channel++)
                Assert.AreEqual(original[frame * channels + channel],
                    source[frame * channels + channel]);
    }

    [Test]
    public void SameSongIdReloadKeepsTheSameTapeStopPlan()
    {
        var id = FindTapeStopSongId();
        var first = DrugSongPostProcessor.Plan(id, 60f, true);
        var reloaded = DrugSongPostProcessor.Plan(id, 60f, true);
        Assert.AreEqual(first.fxType, reloaded.fxType);
        Assert.AreEqual(first.startTime, reloaded.startTime);
        Assert.AreEqual(first.duration, reloaded.duration);
        Assert.AreEqual(first.endSpeed, reloaded.endSpeed);
        Assert.AreEqual(first.crossfadeSeconds, reloaded.crossfadeSeconds);
        Assert.AreEqual(first.curvePower, reloaded.curvePower);
        Assert.AreEqual(first.seed, reloaded.seed);
        var restored = JsonUtility.FromJson<DrugFxData>(
            JsonUtility.ToJson(first));
        Assert.AreEqual(first.startTime, restored.startTime);
        Assert.AreEqual(first.duration, restored.duration);
        Assert.AreEqual(first.endSpeed, restored.endSpeed);
        Assert.AreEqual(first.seed, restored.seed);
    }

    [Test]
    public void CrossfadesDoNotAddSingleSampleEdgeDiscontinuities()
    {
        const int rate = 8000;
        const int channels = 2;
        const float start = 4f;
        const float duration = .8f;
        var source = Signal(rate, 10f, channels);
        var original = (float[])source.Clone();
        DrugSongPostProcessor.BakeTapeStop(source, rate, channels, start,
            duration, .05f, .02f, 3);
        var startFrame = Mathf.RoundToInt(start * rate);
        var endFrame = Mathf.RoundToInt((start + duration) * rate);
        for (var channel = 0; channel < channels; channel++)
        {
            Assert.AreEqual(original[startFrame * channels + channel],
                source[startFrame * channels + channel]);
            Assert.AreEqual(original[(endFrame - 1) * channels + channel],
                source[(endFrame - 1) * channels + channel]);
            Assert.AreEqual(original[endFrame * channels + channel],
                source[endFrame * channels + channel]);
        }
    }

    private static string FindTapeStopSongId()
    {
        for (var index = 0; index < 1000; index++)
        {
            var id = "drug-song-" + index;
            if (DrugSongPostProcessor.Plan(id, 10f, true).fxType ==
                DrugFxType.TapeStop) return id;
        }
        Assert.Fail("Expected at least one deterministic Tape Stop plan.");
        return "";
    }

    private static AudioClip CreateClip(string name, float seconds,
        int channels)
    {
        const int rate = 8000;
        var frames = Mathf.RoundToInt(rate * seconds);
        var clip = AudioClip.Create(name, frames, channels, rate, false);
        clip.SetData(Signal(rate, seconds, channels), 0);
        return clip;
    }

    private static float[] Signal(int rate, float seconds, int channels)
    {
        var frames = Mathf.RoundToInt(rate * seconds);
        var samples = new float[frames * channels];
        for (var frame = 0; frame < frames; frame++)
            for (var channel = 0; channel < channels; channel++)
                samples[frame * channels + channel] =
                    Mathf.Sin(frame * (.071f + channel * .009f)) * .34f +
                    Mathf.Sin(frame * .013f) * .12f;
        return samples;
    }

    private static float[] Read(AudioClip clip)
    {
        var samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);
        return samples;
    }

    private static float MeanAbsoluteDifference(float[] left, float[] right)
    {
        var total = 0f;
        for (var index = 0; index < left.Length; index++)
            total += Mathf.Abs(left[index] - right[index]);
        return total / left.Length;
    }
}
