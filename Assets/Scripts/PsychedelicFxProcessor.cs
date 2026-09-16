using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class PsychedelicFxEvent
{
    public string effect;
    public float startSeconds;
    public float durationSeconds;
    public float amount;
}

public static class PsychedelicFxProcessor
{
    private static readonly string[][] Pools = {
        new[] { "VOCAL CHOP", "DELAY BURST", "PITCH DRIFT", "STUTTER" },
        new[] { "STUTTER", "VOCAL CHOP", "REVERSE FRAGMENT", "PITCH SHIFT", "DELAY BURST" },
        new[] { "VOCAL CHOP", "STUTTER", "REVERSE FRAGMENT", "PITCH SHIFT", "BITCRUSH", "RANDOM REPEAT" }
    };

    public static List<PsychedelicFxEvent> GenerateEvents(float duration, int level, int seed)
    {
        var result = new List<PsychedelicFxEvent>();
        level = Mathf.Clamp(level, 0, 3);
        if (level == 0 || duration < .25f) return result;
        var random = new System.Random(seed);
        var count = Mathf.Clamp(1 + level + random.Next(2), 2, 5);
        var pool = Pools[level - 1];
        for (var i = 0; i < count; i++)
        {
            var length = Mathf.Min(duration * .28f, Mathf.Lerp(.22f, .72f,
                (float)random.NextDouble()) * (1f + level * .14f));
            // The old fully-random placement could leave the opening 20-30
            // seconds completely clean. Always print the first mutation near
            // the top so a short result preview communicates the pill effect.
            var latestStart = Mathf.Max(.03f, duration - length);
            var start = i == 0
                ? Mathf.Lerp(.12f, Mathf.Min(latestStart,
                    Mathf.Min(3.2f, duration * .08f)),
                    (float)random.NextDouble())
                : Mathf.Lerp(.03f, latestStart,
                    (float)random.NextDouble());
            result.Add(new PsychedelicFxEvent {
                effect = pool[random.Next(pool.Length)],
                startSeconds = start, durationSeconds = length,
                amount = Mathf.Lerp(.44f, .62f + level * .11f,
                    (float)random.NextDouble()) });
        }
        result.Sort((a, b) => a.startSeconds.CompareTo(b.startSeconds));
        return result;
    }

    public static AudioClip Process(AudioClip source, int level, int seed,
        out List<PsychedelicFxEvent> events)
    {
        events = GenerateEvents(source == null ? 0f : source.length, level, seed);
        if (source == null || events.Count == 0) return source;
        if (source.loadState == AudioDataLoadState.Unloaded && !source.LoadAudioData()) return source;
        var channels = Mathf.Max(1, source.channels);
        var samples = new float[source.samples * channels];
        if (!source.GetData(samples, 0)) return source;
        var original = (float[])samples.Clone();
        foreach (var item in events) Apply(samples, original, channels, source.frequency, item);
        for (var i = 0; i < samples.Length; i++)
            samples[i] = Mathf.Clamp((float)Math.Tanh(samples[i] * 1.08f), -.94f, .94f);
        var result = AudioClip.Create(source.name + " [PILL FX]", source.samples,
            channels, source.frequency, false);
        return result.SetData(samples, 0) ? result : source;
    }

    public static AudioClip BuildPreview(AudioClip source, MusicFileType type,
        int doseLevel, int seed, out List<PsychedelicFxEvent> events)
    {
        events = new List<PsychedelicFxEvent>();
        if (source == null || doseLevel <= 0) return source;
        if (source.loadState == AudioDataLoadState.Unloaded &&
            !source.LoadAudioData()) return source;
        var channels = Mathf.Max(1, source.channels);
        var samples = new float[source.samples * channels];
        if (!source.GetData(samples, 0)) return source;

        // Preview owns a disposable PCM copy. This makes the audible result
        // independent of AudioSource reuse and audio-thread timing while the
        // library asset remains byte-for-byte untouched.
        var dspLevel = Mathf.Clamp(doseLevel, 1, 3);
        var bedType = SupportsStemBed(type) ? type : MusicFileType.Instrument;
        ApplyStemBed(samples, channels, source.frequency, bedType, dspLevel,
            seed ^ 0x2A71);
        var eventSource = (float[])samples.Clone();
        events = GenerateEvents(source.length, dspLevel, seed ^ 0x51A7);
        foreach (var item in events)
            Apply(samples, eventSource, channels, source.frequency, item);
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Clamp(
                (float)Math.Tanh(samples[index] * 1.08f), -.94f, .94f);

        var result = AudioClip.Create(source.name + " [ALTERED PREVIEW]",
            source.samples, channels, source.frequency, false);
        if (result.SetData(samples, 0)) return result;
        if (Application.isPlaying) UnityEngine.Object.Destroy(result);
        else UnityEngine.Object.DestroyImmediate(result);
        return source;
    }

    // Prints a continuous, role-aware psychedelic bed into the source PCM
    // before the stems are mixed. Master events alone are too sparse to make
    // both the vocal and beat sound treated throughout the finished song.
    public static void ApplyStemBed(float[] samples, int channels, int rate,
        MusicFileType type, int level, int seed)
    {
        if (samples == null || samples.Length == 0 || channels < 1 ||
            rate < 1 || level < 1 || !SupportsStemBed(type)) return;
        level = Mathf.Clamp(level, 1, 3);
        var original = (float[])samples.Clone();
        var frames = samples.Length / channels;
        var vocal = type == MusicFileType.Vocal ||
                    type == MusicFileType.Adlib;
        var beat = type == MusicFileType.Beat ||
                   type == MusicFileType.FullMix;
        var random = new System.Random(seed ^ ((int)type + 1) * 48611);
        var phase = (float)random.NextDouble() * Mathf.PI * 2f;
        var chorusMix = vocal ? .25f + level * .055f :
            beat ? .16f + level * .045f : .14f + level * .04f;
        var echoMix = vocal ? .10f + level * .035f :
            beat ? .055f + level * .025f : .06f + level * .02f;
        var baseDelaySeconds = vocal ? .018f : beat ? .006f : .011f;
        var delayMotionSeconds = vocal ? .010f : beat ? .0045f : .006f;
        var echoSeconds = vocal ? .19f : beat ? .125f : .16f;
        var lowPassState = new float[channels];

        for (var frame = 0; frame < frames; frame++)
        {
            var time = frame / (float)rate;
            var slowWave = Mathf.Sin(time * Mathf.PI * 2f *
                (vocal ? .31f : .19f) + phase);
            var delayFrames = Mathf.RoundToInt((baseDelaySeconds +
                delayMotionSeconds * (.5f + .5f * slowWave)) * rate);
            var warpedFrame = Mathf.Max(0, frame - delayFrames);
            var echoFrame = frame - Mathf.RoundToInt(echoSeconds * rate);
            var pulse = beat
                ? 1f + Mathf.Sin(time * Mathf.PI * 2f * 1.65f + phase) *
                    (.025f + level * .018f)
                : 1f;
            // A moving low-pass contribution gives drums a sustained,
            // unmistakable filter sweep without erasing their transients.
            var cutoff = beat
                ? Mathf.Lerp(4200f, 14500f, .5f + .5f *
                    Mathf.Sin(time * Mathf.PI * 2f * .115f + phase))
                : 16000f;
            var coefficient = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
            var filterMix = beat ? .10f + level * .045f : .035f * level;

            for (var channel = 0; channel < channels; channel++)
            {
                var index = frame * channels + channel;
                var dry = original[index];
                var warped = original[warpedFrame * channels + channel];
                var echo = echoFrame >= 0
                    ? original[echoFrame * channels + channel] : 0f;
                lowPassState[channel] += (dry - lowPassState[channel]) *
                                         coefficient;
                var wet = Mathf.Lerp(dry, warped, chorusMix);
                wet += echo * echoMix;
                wet = Mathf.Lerp(wet, lowPassState[channel], filterMix);
                samples[index] = Mathf.Clamp((float)Math.Tanh(wet * pulse),
                    -.98f, .98f);
            }
        }
    }

    private static bool SupportsStemBed(MusicFileType type)
    {
        return type == MusicFileType.Beat || type == MusicFileType.Vocal ||
               type == MusicFileType.Adlib || type == MusicFileType.Melody ||
               type == MusicFileType.Instrument || type == MusicFileType.Sample ||
               type == MusicFileType.FullMix;
    }

    private static void Apply(float[] output, float[] original, int channels,
        int rate, PsychedelicFxEvent item)
    {
        var total = original.Length / channels;
        var start = Mathf.Clamp(Mathf.RoundToInt(item.startSeconds * rate), 0, total - 1);
        var frames = Mathf.Clamp(Mathf.RoundToInt(item.durationSeconds * rate), 1, total - start);
        for (var frame = 0; frame < frames; frame++)
        {
            var target = start + frame;
            var source = target;
            if (item.effect == "REVERSE FRAGMENT") source = start + frames - 1 - frame;
            else if (item.effect == "STUTTER" || item.effect == "VOCAL CHOP" || item.effect == "RANDOM REPEAT")
            {
                var block = Mathf.Max(1, Mathf.RoundToInt(rate * (item.effect == "VOCAL CHOP" ? .055f : .085f)));
                source = start + frame % block;
            }
            else if (item.effect == "PITCH SHIFT" || item.effect == "PITCH DRIFT")
            {
                var ratio = item.effect == "PITCH SHIFT" ? 1.18f : Mathf.Lerp(.94f, 1.07f, frame / (float)frames);
                source = start + Mathf.Min(frames - 1, Mathf.RoundToInt(frame * ratio));
            }
            source = Mathf.Clamp(source, 0, total - 1);
            for (var channel = 0; channel < channels; channel++)
            {
                var index = target * channels + channel;
                var wet = original[source * channels + channel];
                if (item.effect == "BITCRUSH") wet = Mathf.Round(wet * 24f) / 24f;
                if (item.effect == "DELAY BURST")
                {
                    var delay = Mathf.RoundToInt(rate * .12f);
                    wet = target >= delay ? original[(target - delay) * channels + channel] : 0f;
                }
                output[index] = Mathf.Lerp(output[index], wet, Mathf.Clamp01(item.amount));
            }
        }
    }
}
