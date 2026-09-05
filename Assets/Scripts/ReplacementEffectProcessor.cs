using System;
using UnityEngine;

[Serializable]
public sealed class ReplacementEffectProcessingSettings
{
    // Audio-MAD style playback: every VocalRegion triggers one fresh hit.
    // The hit is time-fitted to the region and is never looped.
    public bool perRegionTrigger;
    public bool matchRegionDuration = true;
    public float maximumOneShotSeconds = .30f;
    public float granularWindowSeconds = .045f;
    public bool useAudioPitchEstimatorStableRegionPitch;
    public float stablePitchEdgeTrimSeconds = .025f;
    public bool useRelativeMelodyPitchMapping;
    public float maximumRelativePitchSemitones = 7f;
    public float melodyExaggeration = 1f;
    public bool followPitch = true;
    public bool followPitchCurve;
    public bool muteUnvoicedPitch = true;
    public bool followRhythm = true;
    public float pitchFollowAmount = 1f;
    public float envelopeFollowAmount = 1f;
    public float basePitchHz = 440f;
    public float outputGain = 1f;
    public float originalGain;
    public bool useRegionOverallGain;
    public float regionGainCompensation = 4f;
    public float minimumRegionGain = .5f;
    public float maximumRegionGain = 1f;
    public bool followIntensity = true;
    public float minimumIntensityGain = .05f;
    public float maximumIntensityGain = 1.35f;
    public float fadeSeconds = .01f;
    public float releaseSeconds = .015f;
    public float loopCrossfadeSeconds = .01f;
    public bool loopReplacement = true;
    public float minimumPitchRatio = .25f;
    public float maximumPitchRatio = 4f;
    public float maximumPitchJumpSemitones = 7f;
    public float trimSilenceThreshold = .002f;
}

public sealed class ReplacementEffectResult
{
    public AudioClip clip;
    public VocalAnalysisResult analysis;
    public string structureDebugCsv;
    public bool replacementApplied;
    public int renderedRegionCount;
    public string pitchDebugCsv;
    public string pitchCurveRenderDebugCsv;
    public string failureReason;
}

/// <summary>
/// Re-synthesizes a target clip's active regions with an arbitrary one-shot.
/// The returned clip contains the replacement track plus the optional dry
/// target amount selected by originalGain.
/// </summary>
public static class ReplacementEffectProcessor
{
    public static ReplacementEffectResult Process(AudioClip targetClip,
        AudioClip replacementClip, VocalAnalysisSettings analysisSettings = null,
        ReplacementEffectProcessingSettings processingSettings = null)
    {
        var analysis = VocalPitchAnalyzer.Analyze(targetClip,
            analysisSettings);
        return Process(targetClip, replacementClip, analysis,
            processingSettings);
    }

    public static ReplacementEffectResult Process(AudioClip targetClip,
        AudioClip replacementClip, VocalAnalysisResult analysis,
        ReplacementEffectProcessingSettings processingSettings = null)
    {
        var result = new ReplacementEffectResult { analysis = analysis };
        if (targetClip == null)
        {
            result.failureReason = "TARGET_CLIP_MISSING";
            return result;
        }
        if (replacementClip == null)
        {
            result.failureReason = "REPLACEMENT_CLIP_MISSING";
            return result;
        }
        if (analysis == null || !analysis.sourceReadable)
        {
            result.failureReason = "TARGET_CLIP_UNREADABLE";
            return result;
        }
        if (targetClip.samples <= 0 || targetClip.channels <= 0 ||
            targetClip.frequency <= 0)
        {
            result.failureReason = "TARGET_CLIP_EMPTY";
            return result;
        }

        float[] replacementSamples;
        try
        {
            if (replacementClip.loadState == AudioDataLoadState.Unloaded &&
                !replacementClip.LoadAudioData())
            {
                result.failureReason = "REPLACEMENT_CLIP_UNREADABLE";
                return result;
            }
            if (replacementClip.loadState != AudioDataLoadState.Loaded ||
                replacementClip.samples <= 0 || replacementClip.channels <= 0 ||
                replacementClip.frequency <= 0)
            {
                result.failureReason = "REPLACEMENT_CLIP_EMPTY";
                return result;
            }
            replacementSamples = new float[
                replacementClip.samples * replacementClip.channels];
            if (!replacementClip.GetData(replacementSamples, 0))
            {
                result.failureReason = "REPLACEMENT_CLIP_UNREADABLE";
                return result;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Replacement effect skipped unreadable audio: " +
                             exception.Message);
            result.failureReason = "REPLACEMENT_CLIP_UNREADABLE";
            return result;
        }

        var settings = Sanitize(processingSettings);
        var output = new float[targetClip.samples * targetClip.channels];
        if (settings.originalGain > 0f)
        {
            var targetSamples = new float[output.Length];
            try
            {
                if (targetClip.GetData(targetSamples, 0))
                    for (var index = 0; index < output.Length; index++)
                        output[index] = IsFinite(targetSamples[index])
                            ? Mathf.Clamp(targetSamples[index] *
                                settings.originalGain, -1f, 1f)
                            : 0f;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Replacement dry signal was unreadable: " +
                                 exception.Message);
            }
        }
        FindActiveReplacementBounds(replacementSamples,
            replacementClip.channels, settings.trimSilenceThreshold,
            out var replacementStartFrame, out var replacementEndFrame);
        if (replacementEndFrame <= replacementStartFrame)
        {
            result.failureReason = "REPLACEMENT_CLIP_SILENT";
            return result;
        }

        var renderAnalysis = analysis;
        if (settings.useAudioPitchEstimatorStableRegionPitch)
        {
            var libraryPitchAnalysis =
                AudioPitchEstimatorForUnityOffline.Analyze(targetClip);
            renderAnalysis = BuildStableLibraryPitchRegions(analysis,
                libraryPitchAnalysis, settings);
            result.analysis = renderAnalysis;
        }
        var regionPitches = ResolveRegionPitches(renderAnalysis, settings);
        if (settings.useRelativeMelodyPitchMapping)
            regionPitches = MapRelativeMelodyPitches(renderAnalysis,
                regionPitches, settings, result);
        if (settings.followRhythm)
        {
            for (var regionIndex = 0;
                 regionIndex < renderAnalysis.regions.Count; regionIndex++)
            {
                var region = renderAnalysis.regions[regionIndex];
                if (RenderRegion(output, targetClip.channels,
                        targetClip.frequency, region, replacementSamples,
                        replacementClip.channels, replacementClip.frequency,
                        replacementStartFrame, replacementEndFrame, settings,
                        regionPitches[regionIndex]))
                    result.renderedRegionCount++;
            }
        }
        else
        {
            var continuous = new VocalRegion
            {
                startTime = 0f,
                duration = targetClip.samples / (float)targetClip.frequency,
                pitchHz = MedianPitch(analysis),
                intensity = 1f
            };
            if (RenderRegion(output, targetClip.channels,
                    targetClip.frequency, continuous, replacementSamples,
                    replacementClip.channels, replacementClip.frequency,
                    replacementStartFrame, replacementEndFrame, settings,
                    continuous.pitchHz))
                result.renderedRegionCount = 1;
        }

        result.clip = AudioClip.Create(
            targetClip.name + " + " + replacementClip.name + " Replacement",
            targetClip.samples, targetClip.channels, targetClip.frequency,
            false);
        if (!result.clip.SetData(output, 0))
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(result.clip);
            else
                UnityEngine.Object.DestroyImmediate(result.clip);
            result.clip = null;
            result.failureReason = "OUTPUT_CLIP_WRITE_FAILED";
            return result;
        }
        result.replacementApplied = result.renderedRegionCount > 0;
        return result;
    }

    private static ReplacementEffectProcessingSettings Sanitize(
        ReplacementEffectProcessingSettings source)
    {
        source = source ?? new ReplacementEffectProcessingSettings();
        var minimumRatio = Mathf.Clamp(FiniteOr(
            source.minimumPitchRatio, .25f),
            .05f, 8f);
        var result = new ReplacementEffectProcessingSettings
        {
            perRegionTrigger = source.perRegionTrigger,
            matchRegionDuration = source.matchRegionDuration,
            maximumOneShotSeconds = Mathf.Clamp(FiniteOr(
                source.maximumOneShotSeconds, .30f), .05f, 2f),
            granularWindowSeconds = Mathf.Clamp(FiniteOr(
                source.granularWindowSeconds, .045f), .015f, .10f),
            useAudioPitchEstimatorStableRegionPitch =
                source.useAudioPitchEstimatorStableRegionPitch,
            stablePitchEdgeTrimSeconds = Mathf.Clamp(FiniteOr(
                source.stablePitchEdgeTrimSeconds, .025f), 0f, .08f),
            useRelativeMelodyPitchMapping =
                source.useRelativeMelodyPitchMapping,
            maximumRelativePitchSemitones = Mathf.Clamp(FiniteOr(
                source.maximumRelativePitchSemitones, 7f), 1f, 12f),
            melodyExaggeration = Mathf.Clamp(FiniteOr(
                source.melodyExaggeration, 1f), .25f, 3f),
            followPitch = source.followPitch,
            followPitchCurve = source.followPitchCurve,
            muteUnvoicedPitch = source.muteUnvoicedPitch,
            followRhythm = source.followRhythm,
            pitchFollowAmount = Mathf.Clamp01(FiniteOr(
                source.pitchFollowAmount, 1f)),
            envelopeFollowAmount = Mathf.Clamp01(FiniteOr(
                source.envelopeFollowAmount, 1f)),
            basePitchHz = Mathf.Clamp(FiniteOr(source.basePitchHz, 440f),
                20f, 5000f),
            outputGain = Mathf.Clamp(FiniteOr(source.outputGain, 1f),
                0f, 8f),
            originalGain = Mathf.Clamp(FiniteOr(source.originalGain, 0f),
                0f, 1f),
            useRegionOverallGain = source.useRegionOverallGain,
            regionGainCompensation = Mathf.Clamp(FiniteOr(
                source.regionGainCompensation, 4f), 0f, 20f),
            minimumRegionGain = Mathf.Clamp(FiniteOr(
                source.minimumRegionGain, .5f), 0f, 4f),
            maximumRegionGain = Mathf.Clamp(FiniteOr(
                source.maximumRegionGain, 1f), 0f, 4f),
            followIntensity = source.followIntensity,
            minimumIntensityGain = Mathf.Clamp(FiniteOr(
                source.minimumIntensityGain, .05f), 0f, 4f),
            maximumIntensityGain = Mathf.Clamp(FiniteOr(
                source.maximumIntensityGain, 1.35f), 0f, 4f),
            fadeSeconds = Mathf.Clamp(FiniteOr(source.fadeSeconds, .01f),
                0f, .05f),
            releaseSeconds = Mathf.Clamp(FiniteOr(
                source.releaseSeconds, .015f), 0f, .08f),
            loopCrossfadeSeconds = Mathf.Clamp(FiniteOr(
                source.loopCrossfadeSeconds, .01f), 0f, .05f),
            loopReplacement = source.loopReplacement,
            minimumPitchRatio = minimumRatio,
            maximumPitchRatio = Mathf.Clamp(FiniteOr(
                source.maximumPitchRatio, 4f), minimumRatio, 8f),
            maximumPitchJumpSemitones = Mathf.Clamp(FiniteOr(
                source.maximumPitchJumpSemitones, 7f), 1f, 24f),
            trimSilenceThreshold = Mathf.Clamp(
                FiniteOr(source.trimSilenceThreshold, .002f), 0f, 1f)
        };
        if (result.maximumIntensityGain < result.minimumIntensityGain)
            result.maximumIntensityGain = result.minimumIntensityGain;
        if (result.maximumRegionGain < result.minimumRegionGain)
            result.maximumRegionGain = result.minimumRegionGain;
        return result;
    }

    private static VocalAnalysisResult BuildStableLibraryPitchRegions(
        VocalAnalysisResult timingAnalysis,
        VocalAnalysisResult libraryPitchAnalysis,
        ReplacementEffectProcessingSettings settings)
    {
        var stable = new VocalAnalysisResult
        {
            sampleRate = timingAnalysis.sampleRate,
            channels = timingAnalysis.channels,
            duration = timingAnalysis.duration,
            sourceReadable = timingAnalysis.sourceReadable
        };
        var libraryCurve = libraryPitchAnalysis != null &&
                           libraryPitchAnalysis.regions.Count > 0
            ? libraryPitchAnalysis.regions[0].pitchCurve : null;
        foreach (var sourceRegion in timingAnalysis.regions)
        {
            if (sourceRegion == null) continue;
            var region = new VocalRegion
            {
                startTime = sourceRegion.startTime,
                duration = sourceRegion.duration,
                intensity = sourceRegion.intensity,
                onsetStrength = sourceRegion.onsetStrength,
                energyValley = sourceRegion.energyValley,
                splitReason = sourceRegion.splitReason
            };
            var trim = Mathf.Min(settings.stablePitchEdgeTrimSeconds,
                sourceRegion.duration * .25f);
            var stableStart = sourceRegion.startTime + trim;
            var stableEnd = sourceRegion.startTime +
                            sourceRegion.duration - trim;
            var pitches = new System.Collections.Generic.List<float>();
            if (libraryCurve != null)
                foreach (var point in libraryCurve)
                {
                    if (point == null || point.time < stableStart ||
                        point.time > stableEnd || !point.hasDetectedPitch ||
                        !IsFinite(point.detectedPitchHz) ||
                        point.detectedPitchHz <= 0f ||
                        !IsFinite(point.pitchConfidence) ||
                        point.pitchConfidence <
                        AudioPitchEstimatorForUnityOffline.ThresholdSrh)
                        continue;
                    region.pitchCurve.Add(point);
                    pitches.Add(point.detectedPitchHz);
                    if (IsFinite(point.intensity))
                        region.intensity = Mathf.Max(region.intensity,
                            point.intensity);
                }
            if (pitches.Count == 0)
            {
                // Keep low-confidence/empty library regions out of the pitch
                // median. Relative mapping will place this event on the global
                // median MIDI instead of consulting the previous detector.
                region.pitchHz = 0f;
                Debug.LogWarning(string.Format(
                    "Cat stable pitch region at {0:0.000}s had no valid " +
                    "AudioPitchEstimator frames; using median MIDI center.",
                    region.startTime));
            }
            else
            {
                pitches.Sort();
                var middle = pitches.Count / 2;
                region.pitchHz = pitches.Count % 2 == 0
                    ? (pitches[middle - 1] + pitches[middle]) * .5f
                    : pitches[middle];
            }
            stable.regions.Add(region);
        }
        return stable;
    }

    private static float FiniteOr(float value, float fallback)
    {
        return float.IsNaN(value) || float.IsInfinity(value)
            ? fallback : value;
    }

    private static bool RenderRegion(float[] output, int outputChannels,
        int outputRate, VocalRegion region, float[] replacement,
        int replacementChannels, int replacementRate,
        int replacementStartFrame, int replacementEndFrame,
        ReplacementEffectProcessingSettings settings,
        float dominantPitchHz)
    {
        if (region == null || !IsFinite(region.startTime) ||
            !IsFinite(region.duration) || region.duration <= 0f)
            return false;
        var outputFrames = output.Length / outputChannels;
        var startFrame = Mathf.Clamp(Mathf.RoundToInt(
            region.startTime * outputRate), 0, outputFrames);
        var endFrame = Mathf.Clamp(Mathf.RoundToInt(
            (region.startTime + region.duration) * outputRate),
            startFrame, outputFrames);
        if (endFrame <= startFrame) return false;

        var sourceLength = replacementEndFrame - replacementStartFrame;
        if (settings.perRegionTrigger)
        {
            sourceLength = Mathf.Min(sourceLength, Mathf.Max(1,
                Mathf.RoundToInt(settings.maximumOneShotSeconds *
                                 replacementRate)));
            replacementEndFrame = replacementStartFrame + sourceLength;
        }
        var fadeInFrames = Mathf.Min((endFrame - startFrame) / 2,
            Mathf.RoundToInt(settings.fadeSeconds * outputRate));
        var fadeOutFrames = Mathf.Min((endFrame - startFrame) / 2,
            Mathf.RoundToInt(settings.releaseSeconds * outputRate));
        var loopCrossfadeFrames = Mathf.Min(sourceLength / 2,
            Mathf.RoundToInt(settings.loopCrossfadeSeconds *
                             replacementRate));
        var wroteSamples = false;
        double sourceOffset = 0d;
        var dominantPitch = ResolvePitch(dominantPitchHz,
            settings.basePitchHz, settings.pitchFollowAmount);
        var pitchPointIndex = 0;

        if (settings.perRegionTrigger && settings.matchRegionDuration)
            return RenderTimeFittedOneShot(output, outputChannels,
                outputRate, startFrame, endFrame, region, replacement,
                replacementChannels, replacementRate,
                replacementStartFrame, replacementEndFrame, settings,
                dominantPitch, fadeInFrames, fadeOutFrames);
        if (settings.perRegionTrigger)
            return RenderPlainOneShot(output, outputChannels, outputRate,
                startFrame, region, replacement, replacementChannels,
                replacementRate, replacementStartFrame,
                replacementEndFrame, settings, dominantPitch);

        for (var frame = startFrame; frame < endFrame; frame++)
        {
            var relativeFrame = frame - startFrame;
            if (!settings.loopReplacement && sourceOffset >= sourceLength)
                break;
            var loopedOffset = settings.loopReplacement && sourceLength > 0
                ? sourceOffset % sourceLength : sourceOffset;
            var sourcePosition = replacementStartFrame + loopedOffset;
            var envelope = RegionEnvelope(relativeFrame,
                endFrame - startFrame, fadeInFrames, fadeOutFrames);
            var time = frame / (float)outputRate;
            var intensityGain = settings.followIntensity
                ? RegionIntensityGainAt(region, time, settings)
                : 1f;
            var pitch = dominantPitch;
            var voiced = true;
            if (settings.followPitch && settings.followPitchCurve)
            {
                var detected = RegionPitchAt(region, time,
                    ref pitchPointIndex, dominantPitchHz, out voiced);
                pitch = ResolvePitch(detected, settings.basePitchHz,
                    settings.pitchFollowAmount);
                if (!voiced && settings.muteUnvoicedPitch)
                    intensityGain = 0f;
            }
            var pitchRatio = settings.followPitch
                ? Mathf.Clamp(pitch / settings.basePitchHz,
                    settings.minimumPitchRatio, settings.maximumPitchRatio)
                : 1f;

            for (var channel = 0; channel < outputChannels; channel++)
            {
                var value = SampleReplacement(replacement,
                    replacementChannels,
                    replacementStartFrame, replacementEndFrame,
                    sourcePosition, loopCrossfadeFrames,
                    settings.loopReplacement, channel);
                var outputIndex = frame * outputChannels + channel;
                output[outputIndex] = Mathf.Clamp(output[outputIndex] +
                    value * settings.outputGain * intensityGain * envelope,
                    -1f, 1f);
                wroteSamples |= Mathf.Abs(value * intensityGain * envelope) >
                                .000001f;
            }
            sourceOffset += replacementRate / (double)outputRate * pitchRatio;
        }
        return wroteSamples;
    }

    /// <summary>
    /// Minimal diagnostic one-shot path. A region starts one recognizable cat
    /// hit; the source then plays forward once and ends naturally. Region
    /// duration and frame-level Vocal envelopes are intentionally ignored.
    /// </summary>
    private static bool RenderPlainOneShot(float[] output,
        int outputChannels, int outputRate, int startFrame,
        VocalRegion region, float[] replacement, int replacementChannels,
        int replacementRate, int replacementStartFrame,
        int replacementEndFrame, ReplacementEffectProcessingSettings settings,
        float pitchHz)
    {
        var outputFrames = output.Length / outputChannels;
        var sourceFrames = replacementEndFrame - replacementStartFrame;
        if (sourceFrames <= 0 || startFrame >= outputFrames) return false;

        var pitchRatio = settings.followPitch
            ? Mathf.Clamp(pitchHz / settings.basePitchHz,
                settings.minimumPitchRatio, settings.maximumPitchRatio)
            : 1f;
        var sourceStep = replacementRate /
                         (double)outputRate * pitchRatio;
        var playFrames = Mathf.Max(1, Mathf.CeilToInt(
            sourceFrames / (float)sourceStep));
        var endFrame = Mathf.Min(outputFrames, startFrame + playFrames);
        var releaseFrames = Mathf.Min((endFrame - startFrame) / 2,
            Mathf.RoundToInt(settings.releaseSeconds * outputRate));
        var regionGain = settings.useRegionOverallGain
            ? RegionOverallGain(region, settings) : 1f;
        var wroteSamples = false;
        double sourceOffset = 0d;

        for (var frame = startFrame; frame < endFrame; frame++)
        {
            if (sourceOffset >= sourceFrames) break;
            var relativeFrame = frame - startFrame;
            // No fade-in: the original meow attack must remain intact. Only a
            // very short tail fade protects a 300 ms diagnostic crop.
            var tail = releaseFrames > 0
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                    (endFrame - 1 - frame) / (float)releaseFrames))
                : 1f;
            var sourcePosition = replacementStartFrame + sourceOffset;
            for (var channel = 0; channel < outputChannels; channel++)
            {
                var value = SampleLinear(replacement, replacementChannels,
                    replacementStartFrame, replacementEndFrame,
                    sourcePosition, channel);
                var wet = value * settings.outputGain * regionGain * tail;
                var outputIndex = frame * outputChannels + channel;
                output[outputIndex] = Mathf.Clamp(output[outputIndex] + wet,
                    -1f, 1f);
                wroteSamples |= Mathf.Abs(wet) > .000001f;
            }
            sourceOffset += sourceStep;
        }
        return wroteSamples;
    }

    /// <summary>
    /// Fits one short source hit to one region without looping. The slow source
    /// position follows the region duration, while overlapping granular read
    /// heads apply the requested pitch ratio locally. This keeps the meow's
    /// attack-to-release shape and its target pitch independently controllable.
    /// </summary>
    private static bool RenderTimeFittedOneShot(float[] output,
        int outputChannels, int outputRate, int startFrame, int endFrame,
        VocalRegion region, float[] replacement, int replacementChannels,
        int replacementRate, int replacementStartFrame,
        int replacementEndFrame, ReplacementEffectProcessingSettings settings,
        float pitchHz, int fadeInFrames, int fadeOutFrames)
    {
        var regionFrames = endFrame - startFrame;
        var sourceFrames = replacementEndFrame - replacementStartFrame;
        if (regionFrames <= 0 || sourceFrames <= 1) return false;

        var pitchRatio = settings.followPitch
            ? Mathf.Clamp(pitchHz / settings.basePitchHz,
                settings.minimumPitchRatio, settings.maximumPitchRatio)
            : 1f;
        var grainFrames = Mathf.Clamp(Mathf.RoundToInt(
                settings.granularWindowSeconds * outputRate),
            Mathf.Min(8, regionFrames), regionFrames);
        var grainHalf = Mathf.Max(1f, grainFrames * .5f);
        var grainHop = Mathf.Max(1, grainFrames / 4);
        var sourcePerOutputFrame = replacementRate /
                                   (double)outputRate * pitchRatio;
        var wroteSamples = false;

        for (var frame = startFrame; frame < endFrame; frame++)
        {
            var relativeFrame = frame - startFrame;
            var envelope = RegionEnvelope(relativeFrame, regionFrames,
                fadeInFrames, fadeOutFrames);
            var time = frame / (float)outputRate;
            var intensityGain = settings.followIntensity
                ? RegionIntensityGainAt(region, time, settings)
                : 1f;
            var nearestGrain = Mathf.RoundToInt(relativeFrame /
                                                (float)grainHop);

            for (var channel = 0; channel < outputChannels; channel++)
            {
                double sum = 0d;
                double weightSum = 0d;
                // Four 75%-overlapped grains normally contribute. The extra
                // endpoints make the first and last region samples stable.
                for (var grainOffset = -3; grainOffset <= 3; grainOffset++)
                {
                    var grainCenter = (nearestGrain + grainOffset) * grainHop;
                    var distance = relativeFrame - grainCenter;
                    if (Mathf.Abs(distance) >= grainHalf) continue;

                    var normalizedCenter = regionFrames <= 1
                        ? 0f : Mathf.Clamp01(grainCenter /
                            (float)(regionFrames - 1));
                    var sourceCenter = replacementStartFrame +
                        normalizedCenter * (sourceFrames - 1);
                    var sourcePosition = sourceCenter +
                        distance * sourcePerOutputFrame;
                    if (sourcePosition < replacementStartFrame ||
                        sourcePosition >= replacementEndFrame - 1)
                        continue;

                    var window = .5f + .5f * Mathf.Cos(
                        Mathf.PI * distance / grainHalf);
                    var sample = SampleLinear(replacement,
                        replacementChannels, replacementStartFrame,
                        replacementEndFrame, sourcePosition, channel);
                    sum += sample * window;
                    weightSum += window;
                }

                var value = weightSum > .000001d
                    ? (float)(sum / weightSum) : 0f;
                var wet = value * settings.outputGain * intensityGain *
                          envelope;
                var outputIndex = frame * outputChannels + channel;
                output[outputIndex] = Mathf.Clamp(output[outputIndex] + wet,
                    -1f, 1f);
                wroteSamples |= Mathf.Abs(wet) > .000001f;
            }
        }
        return wroteSamples;
    }

    private static float ResolvePitch(float regionPitch, float basePitch,
        float followAmount)
    {
        if (!IsFinite(regionPitch) || regionPitch <= 0f) return basePitch;
        return basePitch * Mathf.Pow(regionPitch / basePitch,
            Mathf.Clamp01(followAmount));
    }

    private static float RegionPitchAt(VocalRegion region, float time,
        ref int pointIndex, float fallback, out bool voiced)
    {
        voiced = true;
        var curve = region == null ? null : region.pitchCurve;
        if (curve == null || curve.Count == 0) return fallback;
        pointIndex = Mathf.Clamp(pointIndex, 0, curve.Count - 1);
        while (pointIndex + 1 < curve.Count)
        {
            var boundary = (curve[pointIndex].time +
                            curve[pointIndex + 1].time) * .5f;
            if (time <= boundary) break;
            pointIndex++;
        }
        var point = curve[pointIndex];
        var pitch = point != null && point.detectedPitchHz > 0f
            ? point.detectedPitchHz
            : point != null ? point.pitchHz : 0f;
        voiced = IsFinite(pitch) && pitch > 0f;
        return voiced ? pitch : fallback;
    }

    private static float[] ResolveRegionPitches(
        VocalAnalysisResult analysis,
        ReplacementEffectProcessingSettings settings)
    {
        var count = analysis == null ? 0 : analysis.regions.Count;
        var resolved = new float[count];
        for (var index = 0; index < count; index++)
        {
            var region = analysis.regions[index];
            resolved[index] = region != null && IsFinite(region.pitchHz) &&
                              region.pitchHz > 0f
                ? region.pitchHz : settings.basePitchHz;
        }

        // Stable library-region medians are the requested diagnostic truth;
        // do not apply the older cross-region octave heuristic afterward.
        if (settings.useAudioPitchEstimatorStableRegionPitch)
            return resolved;

        // Correct only isolated octave flips. A real two-phrase octave jump is
        // preserved; a single bad region surrounded by a stable melody is not.
        for (var index = 1; index + 1 < count; index++)
        {
            var previous = resolved[index - 1];
            var current = resolved[index];
            var next = resolved[index + 1];
            if (SemitoneDistance(previous, next) >
                settings.maximumPitchJumpSemitones) continue;

            var currentDistance = Mathf.Max(
                SemitoneDistance(previous, current),
                SemitoneDistance(current, next));
            if (currentDistance < 9f) continue;

            var lower = current * .5f;
            var upper = current * 2f;
            var lowerDistance = Mathf.Max(
                SemitoneDistance(previous, lower),
                SemitoneDistance(lower, next));
            var upperDistance = Mathf.Max(
                SemitoneDistance(previous, upper),
                SemitoneDistance(upper, next));
            var corrected = lowerDistance <= upperDistance ? lower : upper;
            var correctedDistance = Mathf.Min(lowerDistance, upperDistance);
            if (correctedDistance <= settings.maximumPitchJumpSemitones &&
                correctedDistance + 2f < currentDistance)
                resolved[index] = corrected;
        }
        return resolved;
    }

    private static float[] MapRelativeMelodyPitches(
        VocalAnalysisResult analysis, float[] regionPitches,
        ReplacementEffectProcessingSettings settings,
        ReplacementEffectResult result)
    {
        var referenceMidi = MedianValidRegionMidi(analysis,
            regionPitches, 69f);
        var referencePitch = 440f * Mathf.Pow(2f,
            (referenceMidi - 69f) / 12f);
        var mapped = new float[regionPitches.Length];
        var csv = new System.Text.StringBuilder();
        csv.AppendLine(
            "index,start,duration,dominantPitchHz,midiNote,semitoneOffset," +
            "onsetTime,onsetStrength,energyValley,splitReason");
        var minimumApplied = float.PositiveInfinity;
        var maximumApplied = float.NegativeInfinity;
        var minimumRaw = float.PositiveInfinity;
        var maximumRaw = float.NegativeInfinity;
        var clampedCount = 0;

        for (var index = 0; index < regionPitches.Length; index++)
        {
            var regionPitch = regionPitches[index];
            var valid = analysis != null && index < analysis.regions.Count &&
                        analysis.regions[index] != null &&
                        IsFinite(analysis.regions[index].pitchHz) &&
                        analysis.regions[index].pitchHz > 0f &&
                        IsFinite(regionPitch) && regionPitch > 0f;
            if (!valid) regionPitch = referencePitch;
            var midi = 69f + 12f * Mathf.Log(regionPitch / 440f, 2f);
            var relativeSemitones = midi - referenceMidi;
            var exaggeratedSemitones = relativeSemitones *
                                       settings.melodyExaggeration;
            var appliedSemitones = Mathf.Clamp(exaggeratedSemitones,
                -settings.maximumRelativePitchSemitones,
                settings.maximumRelativePitchSemitones);
            if (Mathf.Abs(exaggeratedSemitones - appliedSemitones) > .0001f)
                clampedCount++;
            minimumRaw = Mathf.Min(minimumRaw, exaggeratedSemitones);
            maximumRaw = Mathf.Max(maximumRaw, exaggeratedSemitones);
            minimumApplied = Mathf.Min(minimumApplied, appliedSemitones);
            maximumApplied = Mathf.Max(maximumApplied, appliedSemitones);
            mapped[index] = settings.basePitchHz * Mathf.Pow(2f,
                appliedSemitones / 12f);

            var region = analysis.regions[index];
            csv.AppendLine(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2:0.000000},{3:0.000},{4:0.000}," +
                "{5:0.000},{6:0.000000},{7:0.000},{8:0.000},{9}",
                index, region.startTime, region.duration, regionPitch, midi,
                appliedSemitones, region.startTime, region.onsetStrength,
                region.energyValley,
                region.splitReason ?? "activity_start"));

            Debug.Log(string.Format(
                "Cat Pitch Region {0}: Region Pitch={1:0.00} Hz, " +
                "MIDI={2:0.00}, Median Region MIDI={3:0.00}, " +
                "Relative Semitone={4:+0.00;-0.00;0.00}, " +
                "After Exaggeration={5:+0.00;-0.00;0.00}, " +
                "After Clamp={6:+0.00;-0.00;0.00}",
                index, regionPitch, midi, referenceMidi, relativeSemitones,
                exaggeratedSemitones, appliedSemitones));
        }

        result.pitchDebugCsv = csv.ToString();

        if (regionPitches.Length > 0)
            Debug.Log(string.Format(
                "Cat Pitch Mapping Summary: Median Region MIDI={0:0.00} " +
                "({1:0.00} Hz), Exaggeration={2:0.00}x, " +
                "Pre-clamp Range={3:+0.00;-0.00;0.00}..{4:+0.00;-0.00;0.00} st, " +
                "Minimum semitone offset={5:+0.00;-0.00;0.00}, " +
                "Maximum semitone offset={6:+0.00;-0.00;0.00}, " +
                "Number of regions clamped={7}/{8}",
                referenceMidi, referencePitch, settings.melodyExaggeration,
                minimumRaw, maximumRaw, minimumApplied, maximumApplied,
                clampedCount, regionPitches.Length));
        return mapped;
    }

    private static float MedianValidRegionMidi(
        VocalAnalysisResult analysis, float[] resolvedPitches,
        float fallback)
    {
        var valid = new System.Collections.Generic.List<float>();
        if (analysis != null && resolvedPitches != null)
            for (var index = 0; index < resolvedPitches.Length &&
                 index < analysis.regions.Count; index++)
            {
                var region = analysis.regions[index];
                var pitch = resolvedPitches[index];
                if (region != null && IsFinite(region.pitchHz) &&
                    region.pitchHz > 0f && IsFinite(pitch) && pitch > 0f)
                    valid.Add(69f + 12f * Mathf.Log(pitch / 440f, 2f));
            }
        if (valid.Count == 0) return fallback;
        valid.Sort();
        var middle = valid.Count / 2;
        return valid.Count % 2 == 0
            ? (valid[middle - 1] + valid[middle]) * .5f
            : valid[middle];
    }

    private static float SemitoneDistance(float first, float second)
    {
        if (!IsFinite(first) || !IsFinite(second) ||
            first <= 0f || second <= 0f)
            return float.PositiveInfinity;
        return Mathf.Abs(12f * Mathf.Log(second / first, 2f));
    }

    private static float RegionIntensityGainAt(VocalRegion region,
        float time, ReplacementEffectProcessingSettings settings)
    {
        if (region.pitchCurve == null || region.pitchCurve.Count == 0 ||
            !IsFinite(region.intensity) || region.intensity <= .000001f)
            return 1f;
        var intensity = InterpolateCurve(region.pitchCurve, time, false,
            region.intensity);
        var followed = Mathf.Clamp(intensity / region.intensity,
            settings.minimumIntensityGain, settings.maximumIntensityGain);
        return Mathf.Lerp(1f, followed, settings.envelopeFollowAmount);
    }

    private static float RegionOverallGain(VocalRegion region,
        ReplacementEffectProcessingSettings settings)
    {
        var peak = region != null && IsFinite(region.intensity)
            ? Mathf.Max(0f, region.intensity) : 0f;
        if (region != null && region.pitchCurve != null)
            foreach (var point in region.pitchCurve)
                if (point != null && IsFinite(point.intensity))
                    peak = Mathf.Max(peak, point.intensity);
        return Mathf.Clamp(peak * settings.regionGainCompensation,
            settings.minimumRegionGain, settings.maximumRegionGain);
    }

    private static float InterpolateCurve(
        System.Collections.Generic.List<VocalPitchPoint> curve, float time,
        bool pitch, float fallback)
    {
        if (curve == null || curve.Count == 0) return fallback;
        var first = pitch ? curve[0].pitchHz : curve[0].intensity;
        if (time <= curve[0].time)
            return IsFinite(first) && first > 0f ? first : fallback;
        for (var index = 1; index < curve.Count; index++)
        {
            if (time > curve[index].time) continue;
            var previous = pitch ? curve[index - 1].pitchHz :
                curve[index - 1].intensity;
            var next = pitch ? curve[index].pitchHz :
                curve[index].intensity;
            if (!IsFinite(previous) || previous <= 0f) previous = fallback;
            if (!IsFinite(next) || next <= 0f) next = previous;
            var blend = Mathf.InverseLerp(curve[index - 1].time,
                curve[index].time, time);
            return Mathf.Lerp(previous, next, blend);
        }
        var last = pitch ? curve[curve.Count - 1].pitchHz :
            curve[curve.Count - 1].intensity;
        return IsFinite(last) && last > 0f ? last : fallback;
    }

    private static float RegionEnvelope(int frame, int totalFrames,
        int fadeInFrames, int fadeOutFrames)
    {
        var fadeIn = fadeInFrames > 0
            ? Mathf.Clamp01(frame / (float)fadeInFrames) : 1f;
        var fadeOut = fadeOutFrames > 0
            ? Mathf.Clamp01((totalFrames - 1 - frame) /
                            (float)fadeOutFrames) : 1f;
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut));
    }

    private static float SampleReplacement(float[] samples, int channels,
        int startFrame, int endFrame, double position,
        int crossfadeFrames, bool loop, int outputChannel)
    {
        var value = SampleLinear(samples, channels, startFrame, endFrame,
            position, outputChannel);
        if (!loop || crossfadeFrames <= 0) return value;
        var crossfadeStart = endFrame - crossfadeFrames;
        if (position < crossfadeStart) return value;
        var blend = Mathf.InverseLerp(crossfadeStart, endFrame,
            (float)position);
        var wrappedPosition = startFrame + (position - crossfadeStart);
        var wrapped = SampleLinear(samples, channels, startFrame, endFrame,
            wrappedPosition, outputChannel);
        return Mathf.Lerp(value, wrapped, blend);
    }

    private static float SampleLinear(float[] samples, int channels,
        int startFrame, int endFrame, double position, int outputChannel)
    {
        var firstFrame = Mathf.Clamp((int)position, startFrame,
            endFrame - 1);
        var secondFrame = Mathf.Min(firstFrame + 1, endFrame - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = channels == 1 ? 0 : outputChannel % channels;
        var first = samples[firstFrame * channels + sourceChannel];
        var second = samples[secondFrame * channels + sourceChannel];
        if (!IsFinite(first)) first = 0f;
        if (!IsFinite(second)) second = 0f;
        return Mathf.Lerp(first, second, blend);
    }

    private static void FindActiveReplacementBounds(float[] samples,
        int channels, float threshold, out int startFrame, out int endFrame)
    {
        var frames = samples.Length / channels;
        startFrame = 0;
        endFrame = frames;
        if (threshold <= 0f) return;

        while (startFrame < frames &&
               FramePeak(samples, channels, startFrame) <= threshold)
            startFrame++;
        while (endFrame > startFrame &&
               FramePeak(samples, channels, endFrame - 1) <= threshold)
            endFrame--;
    }

    private static float FramePeak(float[] samples, int channels, int frame)
    {
        var peak = 0f;
        for (var channel = 0; channel < channels; channel++)
        {
            var value = samples[frame * channels + channel];
            if (IsFinite(value)) peak = Mathf.Max(peak, Mathf.Abs(value));
        }
        return peak;
    }

    private static float MedianPitch(VocalAnalysisResult analysis)
    {
        var pitches = new System.Collections.Generic.List<float>();
        foreach (var region in analysis.regions)
            if (region != null && IsFinite(region.pitchHz) &&
                region.pitchHz > 0f)
                pitches.Add(region.pitchHz);
        if (pitches.Count == 0) return 0f;
        pitches.Sort();
        var middle = pitches.Count / 2;
        return pitches.Count % 2 == 0
            ? (pitches[middle - 1] + pitches[middle]) * .5f
            : pitches[middle];
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
