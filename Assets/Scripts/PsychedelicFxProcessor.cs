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
            var length = Mathf.Min(duration * .22f, Mathf.Lerp(.09f, .48f,
                (float)random.NextDouble()) * (1f + level * .12f));
            result.Add(new PsychedelicFxEvent {
                effect = pool[random.Next(pool.Length)],
                startSeconds = Mathf.Lerp(.03f, Mathf.Max(.03f, duration - length),
                    (float)random.NextDouble()), durationSeconds = length,
                amount = Mathf.Lerp(.22f, .42f + level * .13f, (float)random.NextDouble()) });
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
