using System;
using System.Collections.Generic;
using UnityEngine;

public static class AudioMixProcessor
{
    public static AudioClip Render(IReadOnlyList<MusicFileData> files,
        MixAnalysisResult analysis, int variationSeed)
    {
        if (files == null || files.Count < 2 || analysis == null)
            return null;

        var sampleRate = 0;
        var channels = 1;
        var duration = 0f;
        for (var index = 0; index < files.Count; index++)
        {
            var clip = files[index]?.clip;
            if (clip == null) continue;
            sampleRate = Mathf.Max(sampleRate, clip.frequency);
            channels = Mathf.Max(channels, Mathf.Min(2, clip.channels));
            duration = Mathf.Max(duration, clip.length);
        }
        if (sampleRate <= 0 || duration <= 0f) return null;

        duration = Mathf.Min(60f, duration);
        var frameCount = Mathf.Max(1, Mathf.CeilToInt(duration * sampleRate));
        var output = new float[frameCount * channels];
        var sourceSamples = new float[files.Count][];
        for (var index = 0; index < files.Count; index++)
        {
            var clip = files[index]?.clip;
            if (clip == null) continue;
            sourceSamples[index] = new float[clip.samples * clip.channels];
            if (!clip.GetData(sourceSamples[index], 0))
                sourceSamples[index] = null;
        }

        var random = new System.Random(variationSeed);
        var pitches = new float[files.Count];
        var pans = new float[files.Count];
        var gains = new float[files.Count];
        for (var index = 0; index < files.Count; index++)
        {
            var anchor = index == analysis.anchorIndex;
            pitches[index] = anchor ? 1f : VariationPitch(analysis, random);
            pans[index] = anchor || analysis.archetype == MixArchetype.Clean
                ? 0f : Mathf.Lerp(-.72f, .72f, (float)random.NextDouble());
            gains[index] = InputGain(files[index], analysis, index);
        }

        var hasStutter = analysis.effects.Contains("STUTTER") ||
                         analysis.effects.Contains("MEME REPEAT");
        for (var frame = 0; frame < frameCount; frame++)
        {
            var time = frame / (double)sampleRate;
            for (var fileIndex = 0; fileIndex < files.Count; fileIndex++)
            {
                var file = files[fileIndex];
                var clip = file?.clip;
                var samples = sourceSamples[fileIndex];
                if (clip == null || samples == null) continue;

                var sourceTime = time * pitches[fileIndex];
                if (hasStutter && fileIndex != analysis.anchorIndex)
                {
                    var beatWindow = analysis.archetype == MixArchetype.Chaotic
                        ? .18d : .28d;
                    var block = (int)(sourceTime / beatWindow);
                    if (block % 9 == 7 || block % 13 == 11)
                        sourceTime -= beatWindow;
                }
                if ((file.type == MusicFileType.Beat ||
                     file.type == MusicFileType.FullMix) && clip.length > .01f)
                    sourceTime %= clip.length;

                for (var channel = 0; channel < channels; channel++)
                {
                    var value = SampleAt(clip, samples, sourceTime, channel);
                    var panGain = channels == 1 ? 1f : channel == 0
                        ? 1f - Mathf.Max(0f, pans[fileIndex])
                        : 1f + Mathf.Min(0f, pans[fileIndex]);
                    output[frame * channels + channel] +=
                        value * gains[fileIndex] * panGain;
                }
            }
        }

        ApplyRecipe(output, channels, sampleRate, analysis);
        Normalize(output, analysis.archetype == MixArchetype.Clean ? .90f : .94f);
        var result = AudioClip.Create(analysis.fileName, frameCount, channels,
            sampleRate, false);
        return result.SetData(output, 0) ? result : null;
    }

    private static float VariationPitch(MixAnalysisResult analysis,
        System.Random random)
    {
        var archetype = analysis.archetype;
        var anime = MixGeneticsSystem.Dominance(analysis.genes,
            "anime", "cute");
        if (anime >= 8f && random.NextDouble() < .72d)
            return random.NextDouble() < .65d ? 1.19f : 1.34f;
        if (archetype == MixArchetype.Clean) return 1f;
        if (archetype == MixArchetype.Internet)
            return random.NextDouble() < .45d
                ? (random.NextDouble() < .5d ? .88f : 1.19f) : 1f;
        var values = new[] { .75f, .84f, 1f, 1.19f, 1.34f };
        return values[random.Next(values.Length)];
    }

    public static float InputGain(MusicFileData file, MixAnalysisResult analysis, int index)
        => BaseGain(file?.type ?? MusicFileType.Sample) *
            (analysis.inputInfluences.Count > index ? analysis.inputInfluences[index] : 1f);

    private static float BaseGain(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.Beat: return .58f;
            case MusicFileType.Vocal: return .76f;
            case MusicFileType.Adlib: return .48f;
            case MusicFileType.SFX: return .38f;
            case MusicFileType.FullMix: return .62f;
            default: return .52f;
        }
    }

    private static float SampleAt(AudioClip clip, float[] samples,
        double time, int outputChannel)
    {
        if (time < 0d || time >= clip.length) return 0f;
        var position = time * clip.frequency;
        var firstFrame = Math.Min((int)position, clip.samples - 1);
        var secondFrame = Math.Min(firstFrame + 1, clip.samples - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = clip.channels == 1 ? 0 : outputChannel % clip.channels;
        var first = samples[firstFrame * clip.channels + sourceChannel];
        var second = samples[secondFrame * clip.channels + sourceChannel];
        return Mathf.Lerp(first, second, blend);
    }

    private static void ApplyRecipe(float[] samples, int channels,
        int sampleRate, MixAnalysisResult analysis)
    {
        var aggressive = MixGeneticsSystem.Dominance(analysis.genes,
            "aggressive", "distortion");
        var drive = analysis.archetype == MixArchetype.Clean
            ? 1.05f : analysis.archetype == MixArchetype.Internet ? 1.65f : 2.35f;
        drive += aggressive / 100f * 2.4f;
        var crush = analysis.effects.Contains("BITCRUSH") ? 48f : 0f;
        for (var index = 0; index < samples.Length; index++)
        {
            var value = (float)Math.Tanh(samples[index] * drive);
            if (crush > 0f) value = Mathf.Round(value * crush) / crush;
            samples[index] = value;
        }

        var bass = MixGeneticsSystem.Dominance(analysis.genes, "808");
        if (bass >= 8f)
            ApplyLowEndInheritance(samples, channels, bass);

        if (analysis.archetype == MixArchetype.Clean) return;
        var delayFrames = Mathf.RoundToInt(sampleRate *
            (analysis.archetype == MixArchetype.Internet ? .115f : .19f));
        var delaySamples = delayFrames * channels;
        var feedback = analysis.archetype == MixArchetype.Internet ? .16f : .23f;
        for (var index = delaySamples; index < samples.Length; index++)
            samples[index] += samples[index - delaySamples] * feedback;
    }

    private static void ApplyLowEndInheritance(float[] samples, int channels,
        float dominance)
    {
        var lowState = new float[Mathf.Max(1, channels)];
        var amount = Mathf.Lerp(.08f, .34f,
            Mathf.Clamp01(dominance / 35f));
        for (var index = 0; index < samples.Length; index++)
        {
            var channel = index % lowState.Length;
            lowState[channel] += (samples[index] - lowState[channel]) * .075f;
            samples[index] = Mathf.Clamp(samples[index] +
                lowState[channel] * amount, -1.25f, 1.25f);
        }
    }

    private static void Normalize(float[] samples, float ceiling)
    {
        var peak = .0001f;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        var gain = peak > ceiling ? ceiling / peak : 1f;
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Clamp(samples[index] * gain, -ceiling, ceiling);
    }
}
