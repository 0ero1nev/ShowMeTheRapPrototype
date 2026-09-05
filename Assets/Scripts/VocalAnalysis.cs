using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class VocalAnalysisSettings
{
    public float windowSeconds = .03f;
    public float hopSeconds = .01f;
    public float detectionThreshold = .05f;
    public float minimumRegionSeconds = .04f;
    public float mergeGapSeconds = .025f;
    public bool enableRapEventSegmentation;
    public float rapMinimumEventSeconds = .08f;
    public float rapMaximumEventSeconds = .30f;
    public float rapFeatureWindowSeconds = .023f;
    public float rapFeatureHopSeconds = .005f;
    public float rapSpectralFluxThreshold = 1.45f;
    public float rapOnsetRiseThreshold = 1.30f;
    public float rapEnergyValleyThreshold = .18f;
    public float rapActivityThresholdScale = .55f;
    public float pitchWindowSeconds = .05f;
    public float pitchHopSeconds = .04f;
    public float envelopeWindowSeconds = .02f;
    public int pitchFrameSizeSamples = 2048;
    public int pitchHopSizeSamples = 256;
    public float yinThreshold = .15f;
    public float minimumPitchConfidence = .80f;
    public float octaveCorrectionToleranceSemitones = 2.5f;
    public int medianSmoothingFrames = 5;
    public float minPitchHz = 70f;
    public float maxPitchHz = 800f;
    public int pitchSamplesPerRegion = 5;
    public int maximumPitchPointsPerRegion = 64;
    public int maximumPitchAnalysisSampleRate = 12000;
}

[Serializable]
public sealed class VocalPitchPoint
{
    public float time;
    public float pitchHz;
    // Direct YIN answer before octave correction and median smoothing.
    public float rawDetectedPitchHz;
    public float pitchConfidence;
    // Stabilized detector output used by Sine Pitch Debug.
    public float detectedPitchHz;
    public bool hasDetectedPitch;
    public float intensity;
}

[Serializable]
public sealed class VocalRegion
{
    public float startTime;
    public float duration;
    public float pitchHz;
    public float intensity;
    public float onsetStrength;
    public float energyValley;
    public string splitReason = "activity_start";
    public int phraseIndex;
    public int syllableIndex;
    public float syllableStart;
    public float syllableEnd;
    public string syllableType = "normal";
    public bool isSustain;
    public bool newArticulationPulse = true;
    public bool continuationFromPrevious;
    public float articulationDepth = 1f;
    public bool pitchResetAtOnset = true;
    public readonly List<VocalPitchPoint> pitchCurve =
        new List<VocalPitchPoint>();
}

[Serializable]
public sealed class VocalAnalysisResult
{
    public int sampleRate;
    public int channels;
    public float duration;
    public bool sourceReadable;
    public readonly List<VocalRegion> regions = new List<VocalRegion>();
}

/// <summary>
/// Offline, intentionally coarse vocal activity and pitch analysis for playful
/// replacement effects. It does not attempt transcription or note recognition.
/// </summary>
public static class VocalPitchAnalyzer
{
    private const int MaximumPitchSamplesPerRegion = 9;

    public static VocalAnalysisResult Analyze(AudioClip clip,
        VocalAnalysisSettings settings = null)
    {
        var result = new VocalAnalysisResult();
        if (clip == null) return result;

        result.sampleRate = Mathf.Max(0, clip.frequency);
        result.channels = Mathf.Max(0, clip.channels);
        result.duration = Mathf.Max(0f, clip.length);
        if (clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
            return result;

        try
        {
            if (clip.loadState == AudioDataLoadState.Unloaded &&
                !clip.LoadAudioData())
                return result;
            if (clip.loadState != AudioDataLoadState.Loaded) return result;

            var interleaved = new float[clip.samples * clip.channels];
            if (!clip.GetData(interleaved, 0)) return result;
            return Analyze(interleaved, clip.channels, clip.frequency,
                settings);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Vocal analysis skipped unreadable audio: " +
                             exception.Message);
            return result;
        }
    }

    public static VocalAnalysisResult Analyze(float[] interleaved,
        int channels, int sampleRate, VocalAnalysisSettings settings = null)
    {
        var result = new VocalAnalysisResult
        {
            sampleRate = Mathf.Max(0, sampleRate),
            channels = Mathf.Max(0, channels)
        };
        if (interleaved == null || interleaved.Length == 0 ||
            channels <= 0 || sampleRate <= 0)
            return result;

        var frameCount = interleaved.Length / channels;
        if (frameCount <= 0) return result;
        result.duration = frameCount / (float)sampleRate;

        var mono = new float[frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                var value = interleaved[frame * channels + channel];
                if (!float.IsNaN(value) && !float.IsInfinity(value))
                    sum += value;
            }
            mono[frame] = sum / channels;
        }

        var safe = Sanitize(settings);
        DetectRegions(mono, sampleRate, safe, result.regions);
        foreach (var region in result.regions)
            AnalyzeRegionPitchCurve(mono, sampleRate, region, safe);
        result.sourceReadable = true;
        return result;
    }

    private static VocalAnalysisSettings Sanitize(
        VocalAnalysisSettings source)
    {
        source = source ?? new VocalAnalysisSettings();
        var minimumPitch = Mathf.Clamp(FiniteOr(source.minPitchHz, 70f),
            20f, 4000f);
        return new VocalAnalysisSettings
        {
            windowSeconds = Mathf.Clamp(FiniteOr(source.windowSeconds, .03f),
                .02f, .05f),
            hopSeconds = Mathf.Clamp(FiniteOr(source.hopSeconds, .01f),
                .005f, .05f),
            detectionThreshold = Mathf.Max(0f,
                FiniteOr(source.detectionThreshold, .05f)),
            minimumRegionSeconds = Mathf.Max(0f,
                FiniteOr(source.minimumRegionSeconds, .04f)),
            mergeGapSeconds = Mathf.Max(0f,
                FiniteOr(source.mergeGapSeconds, .025f)),
            enableRapEventSegmentation = source.enableRapEventSegmentation,
            rapMinimumEventSeconds = Mathf.Clamp(FiniteOr(
                source.rapMinimumEventSeconds, .08f), .05f, .20f),
            rapMaximumEventSeconds = Mathf.Clamp(FiniteOr(
                source.rapMaximumEventSeconds, .30f), .12f, .50f),
            rapFeatureWindowSeconds = Mathf.Clamp(FiniteOr(
                source.rapFeatureWindowSeconds, .023f), .012f, .04f),
            rapFeatureHopSeconds = Mathf.Clamp(FiniteOr(
                source.rapFeatureHopSeconds, .005f), .0025f, .015f),
            rapSpectralFluxThreshold = Mathf.Clamp(FiniteOr(
                source.rapSpectralFluxThreshold, 1.45f), 1.05f, 4f),
            rapOnsetRiseThreshold = Mathf.Clamp(FiniteOr(
                source.rapOnsetRiseThreshold, 1.30f), 1.05f, 4f),
            rapEnergyValleyThreshold = Mathf.Clamp01(FiniteOr(
                source.rapEnergyValleyThreshold, .18f)),
            rapActivityThresholdScale = Mathf.Clamp(FiniteOr(
                source.rapActivityThresholdScale, .55f), .20f, 1f),
            pitchWindowSeconds = Mathf.Clamp(FiniteOr(
                source.pitchWindowSeconds, .05f), .025f, .12f),
            pitchHopSeconds = Mathf.Clamp(FiniteOr(
                source.pitchHopSeconds, .04f), .02f, .10f),
            envelopeWindowSeconds = Mathf.Clamp(FiniteOr(
                source.envelopeWindowSeconds, .02f), .01f, .05f),
            pitchFrameSizeSamples = Mathf.Clamp(
                source.pitchFrameSizeSamples, 512, 8192),
            pitchHopSizeSamples = Mathf.Clamp(
                source.pitchHopSizeSamples, 64, 2048),
            yinThreshold = Mathf.Clamp(FiniteOr(
                source.yinThreshold, .15f), .05f, .40f),
            minimumPitchConfidence = Mathf.Clamp01(FiniteOr(
                source.minimumPitchConfidence, .80f)),
            octaveCorrectionToleranceSemitones = Mathf.Clamp(FiniteOr(
                source.octaveCorrectionToleranceSemitones, 2.5f),
                .5f, 5f),
            medianSmoothingFrames = SanitizeOddWindow(
                source.medianSmoothingFrames, 5),
            minPitchHz = minimumPitch,
            maxPitchHz = Mathf.Clamp(FiniteOr(source.maxPitchHz, 800f),
                minimumPitch + 1f, 5000f),
            pitchSamplesPerRegion = Mathf.Clamp(
                source.pitchSamplesPerRegion, 1,
                MaximumPitchSamplesPerRegion),
            maximumPitchPointsPerRegion = Mathf.Clamp(
                source.maximumPitchPointsPerRegion, 4, 4096),
            maximumPitchAnalysisSampleRate = Mathf.Clamp(
                source.maximumPitchAnalysisSampleRate, 4000, 24000)
        };
    }

    private static float FiniteOr(float value, float fallback)
    {
        return float.IsNaN(value) || float.IsInfinity(value)
            ? fallback : value;
    }

    private static int SanitizeOddWindow(int value, int fallback)
    {
        if (value < 1) value = fallback;
        value = Mathf.Clamp(value, 1, 9);
        return value % 2 == 0 ? Mathf.Min(9, value + 1) : value;
    }

    private static void DetectRegions(float[] mono, int sampleRate,
        VocalAnalysisSettings settings, List<VocalRegion> regions)
    {
        var windowFrames = Mathf.Max(1,
            Mathf.RoundToInt(settings.windowSeconds * sampleRate));
        var hopFrames = Mathf.Max(1,
            Mathf.RoundToInt(settings.hopSeconds * sampleRate));
        var mergeGapFrames = Mathf.RoundToInt(
            settings.mergeGapSeconds * sampleRate);
        var minimumFrames = Mathf.RoundToInt(
            settings.minimumRegionSeconds * sampleRate);
        var activityThreshold = settings.detectionThreshold *
            (settings.enableRapEventSegmentation
                ? settings.rapActivityThresholdScale : 1f);
        var activeStart = -1;
        var lastActiveEnd = -1;
        var intensitySum = 0f;
        var intensityCount = 0;

        for (var start = 0; start < mono.Length; start += hopFrames)
        {
            var end = Mathf.Min(mono.Length, start + windowFrames);
            var rms = CalculateRms(mono, start, end);
            if (rms > activityThreshold)
            {
                if (activeStart < 0) activeStart = start;
                lastActiveEnd = end;
                intensitySum += rms;
                intensityCount++;
                continue;
            }

            if (activeStart >= 0 && start - lastActiveEnd >= mergeGapFrames)
            {
                AddRegion(activeStart, lastActiveEnd, intensitySum,
                    intensityCount, minimumFrames, sampleRate, regions);
                activeStart = -1;
                lastActiveEnd = -1;
                intensitySum = 0f;
                intensityCount = 0;
            }
        }

        if (activeStart >= 0)
            AddRegion(activeStart, lastActiveEnd, intensitySum,
                intensityCount, minimumFrames, sampleRate, regions);

        if (settings.enableRapEventSegmentation && regions.Count > 0)
            SplitRapRegions(mono, sampleRate, settings, regions);
    }

    private static void AddRegion(int start, int end, float intensitySum,
        int intensityCount, int minimumFrames, int sampleRate,
        List<VocalRegion> regions)
    {
        if (end <= start || end - start < minimumFrames) return;
        regions.Add(new VocalRegion
        {
            startTime = start / (float)sampleRate,
            duration = (end - start) / (float)sampleRate,
            intensity = intensityCount > 0
                ? FiniteOr(intensitySum / intensityCount, 0f) : 0f,
            splitReason = "activity_start"
        });
    }

    private sealed class RapFeatureFrame
    {
        public int sample;
        public float rms;
        public float spectralFlux;
        public float onsetRise;
    }

    private sealed class RapBoundary
    {
        public int sample;
        public float onsetStrength;
        public float energyValley;
        public string reason;
    }

    private static void SplitRapRegions(float[] mono, int sampleRate,
        VocalAnalysisSettings settings, List<VocalRegion> regions)
    {
        var features = BuildRapFeatures(mono, sampleRate, settings);
        if (features.Count == 0) return;
        var sourceRegions = new List<VocalRegion>(regions);
        regions.Clear();
        foreach (var source in sourceRegions)
            SplitRapRegion(mono, sampleRate, settings, features, source,
                regions);
    }

    private static List<RapFeatureFrame> BuildRapFeatures(float[] mono,
        int sampleRate, VocalAnalysisSettings settings)
    {
        var fftSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(
            settings.rapFeatureWindowSeconds * sampleRate)), 256, 2048);
        var hop = Mathf.Max(1, Mathf.RoundToInt(
            settings.rapFeatureHopSeconds * sampleRate));
        var frames = new List<RapFeatureFrame>();
        var real = new float[fftSize];
        var imaginary = new float[fftSize];
        var previousMagnitude = new float[fftSize / 2 + 1];
        var firstBin = Mathf.Clamp(Mathf.FloorToInt(80f * fftSize /
            sampleRate), 1, fftSize / 2);
        var lastBin = Mathf.Clamp(Mathf.CeilToInt(8000f * fftSize /
            sampleRate), firstBin, fftSize / 2);
        var previousRms = 0f;

        for (var start = 0; start < mono.Length; start += hop)
        {
            Array.Clear(real, 0, real.Length);
            Array.Clear(imaginary, 0, imaginary.Length);
            double squareSum = 0d;
            var available = Mathf.Min(fftSize, mono.Length - start);
            for (var index = 0; index < available; index++)
            {
                var sample = mono[start + index];
                squareSum += sample * sample;
                var window = .5f - .5f * Mathf.Cos(2f * Mathf.PI * index /
                    Mathf.Max(1, fftSize - 1));
                real[index] = sample * window;
            }
            Fft(real, imaginary);
            var positiveFlux = 0f;
            var previousEnergy = 0f;
            for (var bin = firstBin; bin <= lastBin; bin++)
            {
                var magnitude = Mathf.Log(1f + Mathf.Sqrt(
                    real[bin] * real[bin] +
                    imaginary[bin] * imaginary[bin]));
                positiveFlux += Mathf.Max(0f,
                    magnitude - previousMagnitude[bin]);
                previousEnergy += previousMagnitude[bin];
                previousMagnitude[bin] = magnitude;
            }
            var rms = available > 0
                ? Mathf.Sqrt((float)(squareSum / available)) : 0f;
            var normalizedFlux = positiveFlux /
                Mathf.Max(.0001f, previousEnergy);
            frames.Add(new RapFeatureFrame
            {
                sample = Mathf.Min(mono.Length,
                    start + available / 2),
                rms = rms,
                spectralFlux = normalizedFlux,
                onsetRise = rms / Mathf.Max(.0001f, previousRms)
            });
            previousRms = Mathf.Lerp(previousRms, rms, .35f);
        }
        return frames;
    }

    private static void SplitRapRegion(float[] mono, int sampleRate,
        VocalAnalysisSettings settings, List<RapFeatureFrame> features,
        VocalRegion source, List<VocalRegion> output)
    {
        var regionStart = Mathf.Clamp(Mathf.RoundToInt(
            source.startTime * sampleRate), 0, mono.Length);
        var regionEnd = Mathf.Clamp(Mathf.RoundToInt(
            (source.startTime + source.duration) * sampleRate),
            regionStart, mono.Length);
        var minimumFrames = Mathf.Max(1, Mathf.RoundToInt(
            settings.rapMinimumEventSeconds * sampleRate));
        var maximumFrames = Mathf.Max(minimumFrames + 1, Mathf.RoundToInt(
            settings.rapMaximumEventSeconds * sampleRate));
        if (regionEnd - regionStart <= maximumFrames)
        {
            output.Add(source);
            return;
        }

        var candidates = FindRapBoundaries(features, regionStart, regionEnd,
            sampleRate, settings);
        var boundaries = new List<RapBoundary>
        {
            new RapBoundary
            {
                sample = regionStart,
                onsetStrength = source.onsetStrength,
                energyValley = source.energyValley,
                reason = source.splitReason
            }
        };
        foreach (var candidate in candidates)
        {
            var previous = boundaries[boundaries.Count - 1];
            if (candidate.sample - previous.sample < minimumFrames ||
                regionEnd - candidate.sample < minimumFrames) continue;
            boundaries.Add(candidate);
        }
        EnsureMaximumRapEventLength(boundaries, candidates, features,
            regionEnd, minimumFrames, maximumFrames);
        boundaries.Sort((left, right) => left.sample.CompareTo(right.sample));

        for (var index = 0; index < boundaries.Count; index++)
        {
            var start = boundaries[index].sample;
            var end = index + 1 < boundaries.Count
                ? boundaries[index + 1].sample : regionEnd;
            if (end <= start) continue;
            if (end - start < minimumFrames && output.Count > 0)
            {
                var previous = output[output.Count - 1];
                previous.duration = end / (float)sampleRate -
                                    previous.startTime;
                continue;
            }
            var boundary = boundaries[index];
            output.Add(new VocalRegion
            {
                startTime = start / (float)sampleRate,
                duration = (end - start) / (float)sampleRate,
                intensity = CalculateRms(mono, start, end),
                onsetStrength = boundary.onsetStrength,
                energyValley = boundary.energyValley,
                splitReason = string.IsNullOrEmpty(boundary.reason)
                    ? "activity_start" : boundary.reason
            });
        }
    }

    private static List<RapBoundary> FindRapBoundaries(
        List<RapFeatureFrame> features, int regionStart, int regionEnd,
        int sampleRate, VocalAnalysisSettings settings)
    {
        var result = new List<RapBoundary>();
        var localRadius = Mathf.Max(2, Mathf.RoundToInt(.025f /
            settings.rapFeatureHopSeconds));
        var valleyRadius = Mathf.Max(2, Mathf.RoundToInt(.035f /
            settings.rapFeatureHopSeconds));
        for (var index = 1; index < features.Count - 1; index++)
        {
            var frame = features[index];
            if (frame.sample <= regionStart || frame.sample >= regionEnd)
                continue;
            var baselineFlux = 0f;
            var baselineCount = 0;
            var localMaximum = true;
            for (var offset = -localRadius; offset <= localRadius; offset++)
            {
                var neighbor = index + offset;
                if (neighbor < 0 || neighbor >= features.Count || offset == 0)
                    continue;
                if (features[neighbor].spectralFlux > frame.spectralFlux)
                    localMaximum = false;
                if (offset < -1)
                {
                    baselineFlux += features[neighbor].spectralFlux;
                    baselineCount++;
                }
            }
            baselineFlux = baselineCount > 0
                ? baselineFlux / baselineCount : 0f;
            var fluxRatio = frame.spectralFlux /
                            Mathf.Max(.0001f, baselineFlux);
            var valleyRms = frame.rms;
            var surroundingRms = frame.rms;
            for (var offset = -valleyRadius; offset <= valleyRadius; offset++)
            {
                var neighbor = index + offset;
                if (neighbor < 0 || neighbor >= features.Count) continue;
                if (offset <= 0)
                    valleyRms = Mathf.Min(valleyRms, features[neighbor].rms);
                if (Mathf.Abs(offset) >= valleyRadius / 2)
                    surroundingRms = Mathf.Max(surroundingRms,
                        features[neighbor].rms);
            }
            var valley = Mathf.Clamp01(1f - valleyRms /
                Mathf.Max(.0001f, surroundingRms));
            var fluxOnset = localMaximum &&
                fluxRatio >= settings.rapSpectralFluxThreshold &&
                (frame.onsetRise >= settings.rapOnsetRiseThreshold ||
                 valley >= settings.rapEnergyValleyThreshold ||
                 fluxRatio >= settings.rapSpectralFluxThreshold * 1.45f);
            var energyOnset = frame.onsetRise >=
                settings.rapOnsetRiseThreshold * 1.18f &&
                frame.onsetRise >= features[index - 1].onsetRise &&
                frame.onsetRise >= features[index + 1].onsetRise;
            var silenceOnset = valley >= .65f &&
                frame.rms > settings.detectionThreshold *
                            settings.rapActivityThresholdScale;
            if (!fluxOnset && !energyOnset && !silenceOnset) continue;

            var reason = silenceOnset ? "short_silence" :
                fluxOnset && energyOnset ? "spectral_flux+transient" :
                fluxOnset ? "spectral_flux" : "energy_rise";
            var strength = Mathf.Max(fluxRatio /
                settings.rapSpectralFluxThreshold,
                frame.onsetRise / settings.rapOnsetRiseThreshold);
            var candidate = new RapBoundary
            {
                sample = frame.sample,
                onsetStrength = strength,
                energyValley = valley,
                reason = reason
            };
            if (result.Count > 0 && candidate.sample -
                result[result.Count - 1].sample <
                Mathf.RoundToInt(.035f * sampleRate))
            {
                if (candidate.onsetStrength >
                    result[result.Count - 1].onsetStrength)
                    result[result.Count - 1] = candidate;
                continue;
            }
            result.Add(candidate);
        }
        return result;
    }

    private static void EnsureMaximumRapEventLength(
        List<RapBoundary> boundaries, List<RapBoundary> candidates,
        List<RapFeatureFrame> features, int regionEnd, int minimumFrames,
        int maximumFrames)
    {
        var index = 0;
        while (index < boundaries.Count)
        {
            var start = boundaries[index].sample;
            var end = index + 1 < boundaries.Count
                ? boundaries[index + 1].sample : regionEnd;
            if (end - start <= maximumFrames)
            {
                index++;
                continue;
            }
            var latest = Mathf.Min(end - minimumFrames,
                start + maximumFrames);
            var earliest = start + minimumFrames;
            var selected = StrongestRapCandidate(candidates, earliest,
                latest);
            if (selected == null)
                selected = DeepestEnergyValley(features, earliest, latest);
            if (selected == null)
                selected = new RapBoundary
                {
                    sample = latest,
                    onsetStrength = 0f,
                    energyValley = 0f,
                    reason = "max_duration_fallback"
                };
            boundaries.Insert(index + 1, selected);
        }
    }

    private static RapBoundary StrongestRapCandidate(
        List<RapBoundary> candidates, int start, int end)
    {
        RapBoundary selected = null;
        foreach (var candidate in candidates)
        {
            if (candidate.sample < start || candidate.sample > end) continue;
            if (selected == null || candidate.onsetStrength >
                selected.onsetStrength) selected = candidate;
        }
        return selected;
    }

    private static RapBoundary DeepestEnergyValley(
        List<RapFeatureFrame> features, int start, int end)
    {
        RapFeatureFrame selected = null;
        foreach (var frame in features)
        {
            if (frame.sample < start || frame.sample > end) continue;
            if (selected == null || frame.rms < selected.rms)
                selected = frame;
        }
        if (selected == null) return null;
        var surrounding = selected.rms;
        foreach (var frame in features)
            if (Mathf.Abs(frame.sample - selected.sample) <= end - start)
                surrounding = Mathf.Max(surrounding, frame.rms);
        return new RapBoundary
        {
            sample = selected.sample,
            onsetStrength = 0f,
            energyValley = Mathf.Clamp01(1f - selected.rms /
                Mathf.Max(.0001f, surrounding)),
            reason = "energy_valley_max_duration"
        };
    }

    private static void Fft(float[] real, float[] imaginary)
    {
        var length = real.Length;
        for (int index = 1, reversed = 0; index < length; index++)
        {
            var bit = length >> 1;
            while ((reversed & bit) != 0)
            {
                reversed ^= bit;
                bit >>= 1;
            }
            reversed ^= bit;
            if (index >= reversed) continue;
            var realValue = real[index];
            real[index] = real[reversed];
            real[reversed] = realValue;
            var imaginaryValue = imaginary[index];
            imaginary[index] = imaginary[reversed];
            imaginary[reversed] = imaginaryValue;
        }

        for (var size = 2; size <= length; size <<= 1)
        {
            var angle = -2f * Mathf.PI / size;
            var stepReal = Mathf.Cos(angle);
            var stepImaginary = Mathf.Sin(angle);
            for (var start = 0; start < length; start += size)
            {
                var twiddleReal = 1f;
                var twiddleImaginary = 0f;
                for (var offset = 0; offset < size / 2; offset++)
                {
                    var even = start + offset;
                    var odd = even + size / 2;
                    var oddReal = real[odd] * twiddleReal -
                                  imaginary[odd] * twiddleImaginary;
                    var oddImaginary = real[odd] * twiddleImaginary +
                                       imaginary[odd] * twiddleReal;
                    real[odd] = real[even] - oddReal;
                    imaginary[odd] = imaginary[even] - oddImaginary;
                    real[even] += oddReal;
                    imaginary[even] += oddImaginary;
                    var nextReal = twiddleReal * stepReal -
                                   twiddleImaginary * stepImaginary;
                    twiddleImaginary = twiddleReal * stepImaginary +
                                        twiddleImaginary * stepReal;
                    twiddleReal = nextReal;
                }
            }
        }
    }

    private static float CalculateRms(float[] samples, int start, int end)
    {
        double sum = 0d;
        for (var index = start; index < end; index++)
            sum += samples[index] * samples[index];
        return end > start
            ? Mathf.Sqrt((float)(sum / (end - start))) : 0f;
    }

    private static void AnalyzeRegionPitchCurve(float[] mono, int sampleRate,
        VocalRegion region, VocalAnalysisSettings settings)
    {
        var regionStart = Mathf.Clamp(
            Mathf.RoundToInt(region.startTime * sampleRate), 0, mono.Length);
        var regionEnd = Mathf.Clamp(Mathf.RoundToInt(
            (region.startTime + region.duration) * sampleRate),
            regionStart, mono.Length);
        var regionFrames = regionEnd - regionStart;
        if (regionFrames < 4) return;

        var desiredWindow = settings.pitchFrameSizeSamples;
        var minimumWindow = Mathf.CeilToInt(
            sampleRate / settings.minPitchHz * 2.25f);
        var windowFrames = Mathf.Min(regionFrames,
            Mathf.Max(desiredWindow, minimumWindow));
        var envelopeFrames = Mathf.Min(regionFrames, Mathf.Max(1,
            Mathf.RoundToInt(settings.envelopeWindowSeconds * sampleRate)));
        var curveSamples = Mathf.CeilToInt(region.duration * sampleRate /
                                           settings.pitchHopSizeSamples);
        var sampleCount = Mathf.Clamp(Mathf.Max(
                settings.pitchSamplesPerRegion, curveSamples), 1,
            settings.maximumPitchPointsPerRegion);

        for (var index = 0; index < sampleCount; index++)
        {
            var centerBlend = (index + .5f) / sampleCount;
            var center = Mathf.RoundToInt(Mathf.Lerp(regionStart,
                regionEnd, centerBlend));
            var start = Mathf.Clamp(center - windowFrames / 2,
                regionStart, Mathf.Max(regionStart, regionEnd - windowFrames));
            var pitch = EstimatePitchYin(mono, start,
                Mathf.Min(regionEnd, start + windowFrames), sampleRate,
                settings, out var confidence);
            var envelopeStart = Mathf.Clamp(center - envelopeFrames / 2,
                regionStart,
                Mathf.Max(regionStart, regionEnd - envelopeFrames));
            region.pitchCurve.Add(new VocalPitchPoint
            {
                time = center / (float)sampleRate,
                pitchHz = pitch,
                rawDetectedPitchHz = pitch,
                pitchConfidence = confidence,
                detectedPitchHz = pitch,
                hasDetectedPitch = pitch > 0f,
                intensity = CalculateRms(mono, envelopeStart,
                    Mathf.Min(regionEnd, envelopeStart + envelopeFrames))
            });
        }

        StabilizePitchCurve(region.pitchCurve, settings);
        var candidates = new List<float>();
        foreach (var point in region.pitchCurve)
            if (point.hasDetectedPitch && point.detectedPitchHz > 0f)
                candidates.Add(point.detectedPitchHz);
        if (candidates.Count == 0)
        {
            SmoothIntensityCurve(region.pitchCurve);
            return;
        }
        candidates.Sort();
        var middle = candidates.Count / 2;
        region.pitchHz = candidates.Count % 2 == 0
            ? (candidates[middle - 1] + candidates[middle]) * .5f
            : candidates[middle];
        SmoothIntensityCurve(region.pitchCurve);
    }

    private static void SmoothIntensityCurve(List<VocalPitchPoint> points)
    {
        if (points == null || points.Count < 2) return;
        var smoothed = new float[points.Count];
        for (var index = 0; index < points.Count; index++)
        {
            var start = Mathf.Max(0, index - 1);
            var end = Mathf.Min(points.Count - 1, index + 1);
            var sum = 0f;
            var count = 0;
            for (var neighbor = start; neighbor <= end; neighbor++)
            {
                var value = points[neighbor].intensity;
                if (float.IsNaN(value) || float.IsInfinity(value)) continue;
                sum += Mathf.Max(0f, value);
                count++;
            }
            smoothed[index] = count > 0 ? sum / count : 0f;
        }
        for (var index = 0; index < points.Count; index++)
            points[index].intensity = smoothed[index];
    }

    private static void StabilizePitchCurve(List<VocalPitchPoint> points,
        VocalAnalysisSettings settings)
    {
        if (points == null || points.Count == 0) return;
        var corrected = new float[points.Count];
        for (var index = 0; index < points.Count; index++)
            corrected[index] = points[index].hasDetectedPitch
                ? points[index].rawDetectedPitchHz : 0f;

        // Correct isolated 0.5x/2x estimates against nearby voiced frames.
        // Sustained octave changes remain because their local median moves too.
        var referenceRadius = 2;
        for (var index = 0; index < points.Count; index++)
        {
            if (corrected[index] <= 0f) continue;
            var neighbors = new List<float>(referenceRadius * 2);
            for (var offset = -referenceRadius;
                 offset <= referenceRadius; offset++)
            {
                if (offset == 0) continue;
                var candidate = index + offset;
                if (candidate < 0 || candidate >= points.Count) continue;
                var pitch = corrected[candidate];
                if (pitch > 0f) neighbors.Add(pitch);
            }
            if (neighbors.Count < 2) continue;
            neighbors.Sort();
            var reference = Median(neighbors);
            corrected[index] = CorrectOctave(corrected[index], reference,
                settings);
        }

        var smoothed = new float[points.Count];
        var radius = settings.medianSmoothingFrames / 2;
        for (var index = 0; index < points.Count; index++)
        {
            if (corrected[index] <= 0f) continue;
            var local = new List<float>(settings.medianSmoothingFrames);
            for (var offset = -radius; offset <= radius; offset++)
            {
                var candidate = index + offset;
                if (candidate < 0 || candidate >= points.Count) continue;
                // Never smooth across an unvoiced boundary.
                var rangeStart = Mathf.Min(index, candidate);
                var rangeEnd = Mathf.Max(index, candidate);
                var connected = true;
                for (var between = rangeStart; between <= rangeEnd; between++)
                    if (corrected[between] <= 0f)
                    {
                        connected = false;
                        break;
                    }
                if (connected) local.Add(corrected[candidate]);
            }
            local.Sort();
            smoothed[index] = Median(local);
        }

        for (var index = 0; index < points.Count; index++)
        {
            var voiced = smoothed[index] > 0f;
            points[index].hasDetectedPitch = voiced;
            points[index].detectedPitchHz = voiced ? smoothed[index] : 0f;
            points[index].pitchHz = points[index].detectedPitchHz;
        }
    }

    private static float CorrectOctave(float pitch, float reference,
        VocalAnalysisSettings settings)
    {
        if (pitch <= 0f || reference <= 0f) return pitch;
        var ratioSemitones = 12f * Mathf.Log(pitch / reference, 2f);
        var tolerance = settings.octaveCorrectionToleranceSemitones;
        if (Mathf.Abs(ratioSemitones - 12f) <= tolerance)
        {
            var corrected = pitch * .5f;
            if (corrected >= settings.minPitchHz) return corrected;
        }
        if (Mathf.Abs(ratioSemitones + 12f) <= tolerance)
        {
            var corrected = pitch * 2f;
            if (corrected <= settings.maxPitchHz) return corrected;
        }
        return pitch;
    }

    private static float Median(List<float> values)
    {
        if (values == null || values.Count == 0) return 0f;
        var middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) * .5f
            : values[middle];
    }

    private static float EstimatePitchYin(float[] samples, int start,
        int end, int sampleRate, VocalAnalysisSettings settings,
        out float confidence)
    {
        confidence = 0f;
        var stride = Mathf.Max(1, Mathf.CeilToInt(sampleRate /
            (float)settings.maximumPitchAnalysisSampleRate));
        var count = Mathf.Max(0, (end - start + stride - 1) / stride);
        if (count < 8) return 0f;
        var effectiveRate = sampleRate / (float)stride;
        var minimumLag = Mathf.Max(2,
            Mathf.FloorToInt(effectiveRate / settings.maxPitchHz));
        var maximumLag = Mathf.Min(count / 2,
            Mathf.CeilToInt(effectiveRate / settings.minPitchHz));
        if (maximumLag <= minimumLag) return 0f;

        var difference = new float[maximumLag + 1];
        var comparisonCount = count - maximumLag;
        for (var lag = 1; lag <= maximumLag; lag++)
        {
            double sum = 0d;
            for (var index = 0; index < comparisonCount; index++)
            {
                var first = samples[start + index * stride];
                var second = samples[start + (index + lag) * stride];
                var delta = first - second;
                sum += delta * delta;
            }
            difference[lag] = (float)sum;
        }

        var cumulativeMeanNormalized = new float[maximumLag + 1];
        cumulativeMeanNormalized[0] = 1f;
        double runningSum = 0d;
        for (var lag = 1; lag <= maximumLag; lag++)
        {
            runningSum += difference[lag];
            cumulativeMeanNormalized[lag] = runningSum > 1e-12d
                ? difference[lag] * lag / (float)runningSum : 1f;
        }

        var selectedLag = 0;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            if (cumulativeMeanNormalized[lag] > settings.yinThreshold)
                continue;
            while (lag + 1 <= maximumLag &&
                   cumulativeMeanNormalized[lag + 1] <
                   cumulativeMeanNormalized[lag]) lag++;
            selectedLag = lag;
            break;
        }
        if (selectedLag <= 0) return 0f;
        confidence = Mathf.Clamp01(1f -
            cumulativeMeanNormalized[selectedLag]);
        if (confidence < settings.minimumPitchConfidence)
        {
            confidence = 0f;
            return 0f;
        }

        var refinedLag = (float)selectedLag;
        if (selectedLag > minimumLag && selectedLag < maximumLag)
        {
            var left = cumulativeMeanNormalized[selectedLag - 1];
            var center = cumulativeMeanNormalized[selectedLag];
            var right = cumulativeMeanNormalized[selectedLag + 1];
            var denominator = left - center * 2f + right;
            if (Mathf.Abs(denominator) > .00001f)
                refinedLag += Mathf.Clamp(.5f * (left - right) /
                    denominator, -.5f, .5f);
        }

        var pitch = effectiveRate / Mathf.Max(.001f, refinedLag);
        return pitch >= settings.minPitchHz && pitch <= settings.maxPitchHz
            ? pitch : 0f;
    }
}
