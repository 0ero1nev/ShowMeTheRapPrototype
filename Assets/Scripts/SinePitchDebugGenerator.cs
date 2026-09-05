using System;
using UnityEngine;

[Serializable]
public sealed class SinePitchDebugSettings
{
    public bool enableSinePitchDebug;
    public bool useOriginalEnvelope = true;
    public float outputGain = .28f;
}

public sealed class SinePitchDebugResult
{
    public AudioClip clip;
    public VocalAnalysisResult analysis;
    public int voicedPitchPointCount;
    public string failureReason;
}

/// <summary>
/// Pure diagnostic renderer. It consumes VocalPitchAnalyzer pitch points and
/// never touches replacement samples, pitch shifting, resampling, or mixing.
/// </summary>
public static class SinePitchDebugGenerator
{
    public static SinePitchDebugResult Generate(AudioClip vocal,
        VocalAnalysisSettings analysisSettings,
        SinePitchDebugSettings debugSettings)
    {
        var analysis = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        return Generate(vocal, analysis, debugSettings);
    }

    public static SinePitchDebugResult Generate(AudioClip vocal,
        VocalAnalysisResult analysis, SinePitchDebugSettings debugSettings)
    {
        var result = new SinePitchDebugResult { analysis = analysis };
        if (debugSettings == null || !debugSettings.enableSinePitchDebug)
        {
            result.failureReason = "SINE_PITCH_DEBUG_DISABLED";
            return result;
        }
        if (vocal == null || vocal.samples <= 0 || vocal.channels <= 0 ||
            vocal.frequency <= 0)
        {
            result.failureReason = "VOCAL_CLIP_MISSING";
            return result;
        }
        if (analysis == null || !analysis.sourceReadable)
        {
            result.failureReason = "VOCAL_ANALYSIS_UNREADABLE";
            return result;
        }

        var gain = Mathf.Clamp(FiniteOr(debugSettings.outputGain, .28f),
            .01f, .35f);
        var output = new float[vocal.samples * vocal.channels];
        var maximumIntensity = FindMaximumIntensity(analysis);
        foreach (var region in analysis.regions)
        {
            if (region == null || region.pitchCurve == null ||
                region.pitchCurve.Count == 0) continue;
            for (var pointIndex = 0;
                 pointIndex < region.pitchCurve.Count; pointIndex++)
            {
                var point = region.pitchCurve[pointIndex];
                if (point == null) continue;
                var startTime = pointIndex == 0
                    ? region.startTime
                    : (region.pitchCurve[pointIndex - 1].time +
                       point.time) * .5f;
                var endTime = pointIndex + 1 == region.pitchCurve.Count
                    ? region.startTime + region.duration
                    : (point.time +
                       region.pitchCurve[pointIndex + 1].time) * .5f;
                var startFrame = Mathf.Clamp(Mathf.RoundToInt(
                    startTime * vocal.frequency), 0, vocal.samples);
                var endFrame = Mathf.Clamp(Mathf.RoundToInt(
                    endTime * vocal.frequency), startFrame, vocal.samples);

                // Use the YIN result after confidence gating, isolated octave
                // correction, and median smoothing. Unvoiced stays silent.
                if (!point.hasDetectedPitch ||
                    !IsFinite(point.detectedPitchHz) ||
                    point.detectedPitchHz <= 0f)
                    continue;

                var amplitude = gain;
                if (debugSettings.useOriginalEnvelope)
                    amplitude *= maximumIntensity > .000001f
                        ? Mathf.Clamp01(point.intensity / maximumIntensity)
                        : 0f;
                RenderPoint(output, vocal.channels, vocal.frequency,
                    startFrame, endFrame, point.detectedPitchHz, amplitude);
                result.voicedPitchPointCount++;
            }
        }

        result.clip = AudioClip.Create("pitch_debug_sine", vocal.samples,
            vocal.channels, vocal.frequency, false);
        if (!result.clip.SetData(output, 0))
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(result.clip);
            else UnityEngine.Object.DestroyImmediate(result.clip);
            result.clip = null;
            result.failureReason = "SINE_OUTPUT_WRITE_FAILED";
        }
        return result;
    }

    private static void RenderPoint(float[] output, int channels,
        int sampleRate, int startFrame, int endFrame, float frequency,
        float amplitude)
    {
        for (var frame = startFrame; frame < endFrame; frame++)
        {
            var time = frame / (double)sampleRate;
            var value = (float)Math.Sin(Math.PI * 2d * frequency * time) *
                        amplitude;
            for (var channel = 0; channel < channels; channel++)
                output[frame * channels + channel] = value;
        }
    }

    private static float FindMaximumIntensity(VocalAnalysisResult analysis)
    {
        var maximum = 0f;
        foreach (var region in analysis.regions)
            if (region != null && region.pitchCurve != null)
                foreach (var point in region.pitchCurve)
                    if (point != null && IsFinite(point.intensity))
                        maximum = Mathf.Max(maximum, point.intensity);
        return maximum;
    }

    private static float FiniteOr(float value, float fallback)
    {
        return IsFinite(value) ? value : fallback;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
