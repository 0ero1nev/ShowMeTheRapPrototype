using System;
using UnityEngine;

public enum DrugFxType
{
    None,
    TapeStop
}

[Serializable]
public sealed class DrugFxData
{
    public DrugFxType fxType;
    public float startTime;
    public float duration;
    public float endSpeed;
    public float crossfadeSeconds;
    public int curvePower;
    public int seed;
    public int doseLevel;
    public float intensity;
    public bool baked;
}

/// <summary>
/// Permanent, deterministic post-processing for songs created by the drug
/// task. The plan is saved with the song at mix time, while the PCM mutation
/// happens only after release scoring has completed.
/// </summary>
public static class DrugSongPostProcessor
{
    public const float TapeStopChance = .45f;

    public static DrugFxData Plan(string songId, float songLengthSeconds,
        bool drugTaskSong)
    {
        return Plan(songId, songLengthSeconds, drugTaskSong ? 1 : 0);
    }

    public static DrugFxData Plan(string songId, float songLengthSeconds,
        int doseLevel)
    {
        doseLevel = Mathf.Clamp(doseLevel, 0, 4);
        if (doseLevel <= 0) return null;
        var seed = StableSeed(songId);
        var data = new DrugFxData
        {
            fxType = DrugFxType.None,
            seed = seed,
            doseLevel = doseLevel,
            intensity = PlayerAlteredState.IntensityForDose(doseLevel),
            baked = false
        };
        if (songLengthSeconds <= 6.55f) return data;

        var random = new System.Random(seed);
        var chance = doseLevel == 1 ? TapeStopChance : 1f;
        if (random.NextDouble() >= chance) return data;

        var minimumDuration = Mathf.Lerp(.55f, .70f,
            (doseLevel - 1) / 3f);
        var duration = Mathf.Lerp(minimumDuration, .90f,
            (float)random.NextDouble());
        var minimumStart = Mathf.Max(3f, songLengthSeconds * .25f);
        var maximumStart = Mathf.Min(songLengthSeconds * .80f,
            songLengthSeconds - 3f - duration);
        if (maximumStart < minimumStart) return data;

        data.fxType = DrugFxType.TapeStop;
        data.startTime = Mathf.Lerp(minimumStart, maximumStart,
            (float)random.NextDouble());
        data.duration = duration;
        var maximumEndSpeed = Mathf.Lerp(.08f, .045f,
            (doseLevel - 1) / 3f);
        data.endSpeed = Mathf.Lerp(.03f, maximumEndSpeed,
            (float)random.NextDouble());
        data.crossfadeSeconds = Mathf.Lerp(.010f, .030f,
            (float)random.NextDouble());
        data.curvePower = random.NextDouble() < .5d ? 2 : 3;
        return data;
    }

    public static AudioClip BakePlanned(AudioClip source, DrugFxData data)
    {
        if (source == null || data == null || data.baked ||
            data.fxType != DrugFxType.TapeStop) return source;
        if (source.loadState == AudioDataLoadState.Unloaded &&
            !source.LoadAudioData()) return source;
        if (source.loadState != AudioDataLoadState.Loaded) return source;

        var channels = Mathf.Max(1, source.channels);
        var samples = new float[source.samples * channels];
        if (!source.GetData(samples, 0)) return source;
        BakeTapeStop(samples, source.frequency, channels, data.startTime,
            data.duration, data.endSpeed, data.crossfadeSeconds,
            data.curvePower);
        var result = AudioClip.Create(source.name + " [DRUG TAPE STOP]",
            source.samples, channels, source.frequency, false);
        if (!result.SetData(samples, 0))
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(result);
            else UnityEngine.Object.DestroyImmediate(result);
            return source;
        }
        data.baked = true;
        return result;
    }

    public static void BakeTapeStop(float[] interleavedSamples,
        int sampleRate, int channels, float startTime, float duration)
    {
        BakeTapeStop(interleavedSamples, sampleRate, channels, startTime,
            duration, .05f, .020f, 3);
    }

    public static void BakeTapeStop(float[] interleavedSamples,
        int sampleRate, int channels, float startTime, float duration,
        float endSpeed, float crossfadeSeconds, int curvePower)
    {
        if (interleavedSamples == null || interleavedSamples.Length == 0 ||
            sampleRate <= 0 || channels <= 0 || duration <= 0f) return;
        var frameCount = interleavedSamples.Length / channels;
        if (frameCount < 2) return;
        var source = (float[])interleavedSamples.Clone();
        var startFrame = Mathf.Clamp(Mathf.RoundToInt(startTime * sampleRate),
            0, frameCount - 2);
        var endFrame = Mathf.Clamp(startFrame +
            Mathf.RoundToInt(duration * sampleRate), startFrame + 1,
            frameCount);
        var effectFrames = endFrame - startFrame;
        var fadeFrames = Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Clamp(crossfadeSeconds, .010f, .030f) *
                             sampleRate), 1, Mathf.Max(1, effectFrames / 3));
        endSpeed = Mathf.Clamp(endSpeed, .03f, .08f);
        curvePower = Mathf.Clamp(curvePower, 2, 3);
        double readPosition = startFrame;

        for (var outputFrame = startFrame; outputFrame < endFrame;
             outputFrame++)
        {
            var localFrame = outputFrame - startFrame;
            var t = effectFrames <= 1 ? 1f :
                localFrame / (float)(effectFrames - 1);
            var curve = curvePower == 3 ? t * t * t : t * t;
            var speed = Mathf.Lerp(1f, endSpeed, curve);
            var fadeIn = Mathf.Clamp01(localFrame / (float)fadeFrames);
            var fadeOut = Mathf.Clamp01(
                (endFrame - 1 - outputFrame) / (float)fadeFrames);
            var wetMix = Mathf.Min(fadeIn, fadeOut);

            for (var channel = 0; channel < channels; channel++)
            {
                var dry = source[outputFrame * channels + channel];
                var wet = SampleLinear(source, readPosition, channel,
                    channels);
                interleavedSamples[outputFrame * channels + channel] =
                    Mathf.Lerp(dry, wet, wetMix);
            }
            readPosition = Math.Min(endFrame - 1d,
                readPosition + speed);
        }
    }

    public static float SampleLinear(float[] samples, double framePosition,
        int channel, int channels)
    {
        if (samples == null || samples.Length == 0 || channels <= 0)
            return 0f;
        var frameCount = samples.Length / channels;
        if (frameCount <= 0) return 0f;
        framePosition = Math.Max(0d, Math.Min(frameCount - 1d,
            framePosition));
        var frame0 = Mathf.FloorToInt((float)framePosition);
        var frame1 = Mathf.Min(frame0 + 1, frameCount - 1);
        var fraction = (float)(framePosition - frame0);
        var safeChannel = Mathf.Clamp(channel, 0, channels - 1);
        return Mathf.Lerp(samples[frame0 * channels + safeChannel],
            samples[frame1 * channels + safeChannel], fraction);
    }

    private static int StableSeed(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            var text = string.IsNullOrEmpty(value) ? "drug-song" : value;
            for (var i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 16777619;
            }
            return (int)(hash & 0x7fffffff);
        }
    }
}
