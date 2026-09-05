using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Offline adapter for nakakq/AudioPitchEstimatorForUnity, commit
/// 274830be67e0c45002489e19d9af1e81673a8e50 (Unlicense).
/// The upstream SRH scoring equations and defaults are preserved. The adapter
/// replaces AudioSource.GetSpectrumData with an offline 2048-point Hanning FFT
/// so a saved Vocal can be compared on the exact same timeline.
/// </summary>
public static class AudioPitchEstimatorForUnityOffline
{
    public const int FrameSize = 2048;
    public const int HopSize = 256;
    public const int SpectrumSize = 1024;
    public const int OutputResolution = 200;
    public const int FrequencyMin = 70;
    public const int FrequencyMax = 800;
    public const int HarmonicsToUse = 5;
    public const float SmoothingWidth = 500f;
    public const float ThresholdSrh = 7f;

    public static VocalAnalysisResult Analyze(AudioClip vocal)
    {
        var result = new VocalAnalysisResult();
        if (vocal == null || vocal.samples <= 0 || vocal.channels <= 0 ||
            vocal.frequency <= 0) return result;

        var interleaved = new float[vocal.samples * vocal.channels];
        if (!vocal.GetData(interleaved, 0)) return result;
        var mono = new float[vocal.samples];
        for (var frame = 0; frame < vocal.samples; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < vocal.channels; channel++)
                sum += interleaved[frame * vocal.channels + channel];
            mono[frame] = sum / vocal.channels;
        }

        result.sampleRate = vocal.frequency;
        result.channels = vocal.channels;
        result.duration = vocal.samples / (float)vocal.frequency;
        result.sourceReadable = true;
        var region = new VocalRegion
        {
            startTime = 0f,
            duration = result.duration
        };
        var pitches = new List<float>();
        for (var center = 0; center < vocal.samples; center += HopSize)
        {
            var start = center - FrameSize / 2;
            var pitch = EstimateFrame(mono, start, vocal.frequency,
                out var bestSrh);
            var voiced = !float.IsNaN(pitch) && !float.IsInfinity(pitch) &&
                         pitch > 0f;
            var intensity = FrameRms(mono, start, FrameSize);
            region.pitchCurve.Add(new VocalPitchPoint
            {
                time = center / (float)vocal.frequency,
                pitchHz = voiced ? pitch : 0f,
                rawDetectedPitchHz = voiced ? pitch : 0f,
                detectedPitchHz = voiced ? pitch : 0f,
                pitchConfidence = bestSrh,
                hasDetectedPitch = voiced,
                intensity = intensity
            });
            if (voiced) pitches.Add(pitch);
        }
        if (pitches.Count > 0)
        {
            pitches.Sort();
            region.pitchHz = pitches[pitches.Count / 2];
        }
        result.regions.Add(region);
        return result;
    }

    public static float EstimateFrame(float[] mono, int start,
        int sampleRate, out float bestSrh)
    {
        var real = new double[FrameSize];
        var imaginary = new double[FrameSize];
        for (var index = 0; index < FrameSize; index++)
        {
            var source = start + index;
            var sample = source >= 0 && source < mono.Length
                ? mono[source] : 0f;
            var hanning = .5d - .5d * Math.Cos(Math.PI * 2d * index /
                                               (FrameSize - 1));
            real[index] = sample * hanning;
        }
        Fft(real, imaginary);

        var spectrum = new float[SpectrumSize];
        for (var index = 0; index < SpectrumSize; index++)
            spectrum[index] = (float)Math.Sqrt(real[index] * real[index] +
                                               imaginary[index] *
                                               imaginary[index]);
        return EstimateSpectrum(spectrum, sampleRate, out bestSrh);
    }

    private static float EstimateSpectrum(float[] spectrum, int sampleRate,
        out float bestSrh)
    {
        var nyquist = sampleRate / 2f;
        var raw = new float[SpectrumSize];
        var cumulative = new float[SpectrumSize];
        var residual = new float[SpectrumSize];
        for (var index = 0; index < SpectrumSize; index++)
            raw[index] = Mathf.Log(spectrum[index] + 1e-9f);

        cumulative[0] = 0f;
        for (var index = 1; index < SpectrumSize; index++)
            cumulative[index] = cumulative[index - 1] + raw[index];

        var halfRange = Mathf.Max(1, Mathf.RoundToInt(
            (SmoothingWidth * .5f) / nyquist * SpectrumSize));
        for (var index = 0; index < SpectrumSize; index++)
        {
            var upperIndex = Mathf.Min(index + halfRange,
                SpectrumSize - 1);
            var lowerIndex = Mathf.Max(index - halfRange + 1, 0);
            var divisor = Mathf.Max(1, upperIndex - lowerIndex);
            var smoothed = (cumulative[upperIndex] -
                            cumulative[lowerIndex]) / divisor;
            residual[index] = raw[index] - smoothed;
        }

        var bestFrequency = 0f;
        bestSrh = 0f;
        for (var index = 0; index < OutputResolution; index++)
        {
            var frequency = index / (float)(OutputResolution - 1) *
                (FrequencyMax - FrequencyMin) + FrequencyMin;
            var srh = SpectrumAmplitude(residual, frequency, nyquist);
            for (var harmonic = 2;
                 harmonic <= HarmonicsToUse; harmonic++)
            {
                srh += SpectrumAmplitude(residual,
                    frequency * harmonic, nyquist);
                srh -= SpectrumAmplitude(residual,
                    frequency * (harmonic - .5f), nyquist);
            }
            if (srh <= bestSrh) continue;
            bestFrequency = frequency;
            bestSrh = srh;
        }
        return bestSrh < ThresholdSrh ? float.NaN : bestFrequency;
    }

    private static float SpectrumAmplitude(float[] spectrum,
        float frequency, float nyquist)
    {
        var position = Mathf.Clamp(frequency / nyquist * spectrum.Length,
            0f, spectrum.Length - 1.0001f);
        var first = Mathf.Clamp((int)position, 0, spectrum.Length - 1);
        var second = Mathf.Min(first + 1, spectrum.Length - 1);
        return Mathf.Lerp(spectrum[first], spectrum[second],
            position - first);
    }

    private static float FrameRms(float[] samples, int start, int count)
    {
        double sum = 0d;
        var valid = 0;
        for (var index = 0; index < count; index++)
        {
            var source = start + index;
            if (source < 0 || source >= samples.Length) continue;
            sum += samples[source] * samples[source];
            valid++;
        }
        return valid > 0 ? Mathf.Sqrt((float)(sum / valid)) : 0f;
    }

    private static void Fft(double[] real, double[] imaginary)
    {
        var length = real.Length;
        for (int index = 1, reversed = 0; index < length; index++)
        {
            var bit = length >> 1;
            for (; (reversed & bit) != 0; bit >>= 1) reversed ^= bit;
            reversed ^= bit;
            if (index >= reversed) continue;
            var realSwap = real[index];
            real[index] = real[reversed];
            real[reversed] = realSwap;
            var imaginarySwap = imaginary[index];
            imaginary[index] = imaginary[reversed];
            imaginary[reversed] = imaginarySwap;
        }

        for (var block = 2; block <= length; block <<= 1)
        {
            var angle = -Math.PI * 2d / block;
            var blockReal = Math.Cos(angle);
            var blockImaginary = Math.Sin(angle);
            for (var offset = 0; offset < length; offset += block)
            {
                var twiddleReal = 1d;
                var twiddleImaginary = 0d;
                for (var index = 0; index < block / 2; index++)
                {
                    var even = offset + index;
                    var odd = even + block / 2;
                    var oddReal = real[odd] * twiddleReal -
                                  imaginary[odd] * twiddleImaginary;
                    var oddImaginary = real[odd] * twiddleImaginary +
                                       imaginary[odd] * twiddleReal;
                    real[odd] = real[even] - oddReal;
                    imaginary[odd] = imaginary[even] - oddImaginary;
                    real[even] += oddReal;
                    imaginary[even] += oddImaginary;
                    var nextReal = twiddleReal * blockReal -
                                   twiddleImaginary * blockImaginary;
                    twiddleImaginary = twiddleReal * blockImaginary +
                                       twiddleImaginary * blockReal;
                    twiddleReal = nextReal;
                }
            }
        }
    }
}
