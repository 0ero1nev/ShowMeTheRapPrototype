using System;
using UnityEngine;

/// <summary>
/// Lightweight, deterministic microphone cleanup. Intended for recorded
/// takes before pitch processing: rumble/hiss filtering, stationary spectral
/// reduction, and a soft downward expander. No network or learned model.
/// </summary>
public static class MicrophoneNoiseReducer
{
    public static void Process(float[] samples, int channels, int sampleRate,
        float calibratedOpenThreshold = 0f)
    {
        if (samples == null || samples.Length == 0 || channels <= 0 ||
            sampleRate < 1000)
            return;

        channels = Mathf.Max(1, channels);
        var frameCount = samples.Length / channels;
        if (frameCount == 0) return;

        var previousInput = new float[channels];
        var previousHighPass = new float[channels];
        var lowPass = new float[channels];
        var highPassA = Mathf.Exp(-2f * Mathf.PI * 85f / sampleRate);
        var lowPassFrequency = Mathf.Min(11500f, sampleRate * .45f);
        var lowPassA = 1f - Mathf.Exp(-2f * Mathf.PI *
            lowPassFrequency / sampleRate);

        // Filter first so room rumble cannot keep the expander open and
        // ultrasonic microphone hiss cannot be shifted into the vocal band.
        for (var frame = 0; frame < frameCount; frame++)
        for (var channel = 0; channel < channels; channel++)
        {
            var index = frame * channels + channel;
            var input = samples[index];
            var highPassed = highPassA * (previousHighPass[channel] + input -
                previousInput[channel]);
            previousInput[channel] = input;
            previousHighPass[channel] = highPassed;
            lowPass[channel] += (highPassed - lowPass[channel]) * lowPassA;
            samples[index] = lowPass[channel];
        }

        var estimatedFloor = EstimateNoiseFloor(samples, channels, sampleRate);
        ApplyStationaryNoiseReduction(samples, channels, sampleRate,
            estimatedFloor);
        var openThreshold = calibratedOpenThreshold > 0f
            ? Mathf.Clamp(calibratedOpenThreshold * 1.15f, .006f, .045f)
            : Mathf.Clamp(estimatedFloor * 2.6f, .006f, .040f);
        var closeThreshold = openThreshold * .58f;
        var holdFrames = Mathf.RoundToInt(sampleRate * .065f);
        var holdRemaining = 0;
        var envelope = 0f;
        var gain = 1f;
        var openSmoothing = 1f - Mathf.Exp(-1f / (.004f * sampleRate));
        var closeSmoothing = 1f - Mathf.Exp(-1f / (.100f * sampleRate));

        for (var frame = 0; frame < frameCount; frame++)
        {
            var peak = 0f;
            var offset = frame * channels;
            for (var channel = 0; channel < channels; channel++)
                peak = Mathf.Max(peak, Mathf.Abs(samples[offset + channel]));
            envelope = peak > envelope
                ? Mathf.Lerp(envelope, peak, .22f)
                : envelope * .9985f;
            if (envelope >= openThreshold) holdRemaining = holdFrames;
            else if (holdRemaining > 0) holdRemaining--;

            var openness = holdRemaining > 0 ? 1f : Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(closeThreshold, openThreshold, envelope));
            var targetGain = Mathf.Lerp(.06f, 1f, openness);
            gain += (targetGain - gain) *
                    (targetGain > gain ? openSmoothing : closeSmoothing);
            for (var channel = 0; channel < channels; channel++)
                samples[offset + channel] *= gain;
        }
    }

    private static float EstimateNoiseFloor(float[] samples, int channels,
        int sampleRate)
    {
        const int bins = 128;
        const float maximumLevel = .08f;
        var histogram = new int[bins];
        var windowFrames = Mathf.Max(32, sampleRate / 50); // 20 ms
        var frameCount = samples.Length / channels;
        var windowCount = 0;
        for (var start = 0; start < frameCount; start += windowFrames)
        {
            var end = Mathf.Min(frameCount, start + windowFrames);
            double energy = 0d;
            var count = 0;
            for (var frame = start; frame < end; frame++)
            for (var channel = 0; channel < channels; channel++)
            {
                var value = samples[frame * channels + channel];
                energy += value * value;
                count++;
            }
            var rms = count > 0 ? Mathf.Sqrt((float)(energy / count)) : 0f;
            var bin = Mathf.Clamp(Mathf.FloorToInt(rms / maximumLevel *
                (bins - 1)), 0, bins - 1);
            histogram[bin]++;
            windowCount++;
        }

        var target = Mathf.Max(1, Mathf.CeilToInt(windowCount * .20f));
        var cumulative = 0;
        for (var bin = 0; bin < bins; bin++)
        {
            cumulative += histogram[bin];
            if (cumulative >= target)
                return Mathf.Clamp((bin + .5f) / (bins - 1) *
                    maximumLevel, .001f, .020f);
        }
        return .003f;
    }

    private static void ApplyStationaryNoiseReduction(float[] samples,
        int channels, int sampleRate, float estimatedFloor)
    {
        const int fftSize = 1024;
        const int hop = 256;
        const int binCount = fftSize / 2 + 1;
        var frameCount = samples.Length / channels;
        if (frameCount < fftSize / 2) return;

        var real = new float[fftSize];
        var imaginary = new float[fftSize];
        var profile = new float[binCount];
        var minimum = new float[binCount];
        var targetGain = new float[binCount];
        var frequencyGain = new float[binCount];
        var temporalGain = new float[binCount];
        const int histogramBins = 64;
        var activeHistogram = new int[binCount * histogramBins];
        var output = new float[samples.Length];
        var weight = new float[frameCount];
        var quietThreshold = Mathf.Max(.004f, estimatedFloor * 1.9f);

        for (var channel = 0; channel < channels; channel++)
        {
            Array.Clear(profile, 0, profile.Length);
            Array.Clear(activeHistogram, 0, activeHistogram.Length);
            for (var bin = 0; bin < binCount; bin++)
            {
                minimum[bin] = float.MaxValue;
                temporalGain[bin] = 1f;
            }
            var quietWindows = 0;
            var activeWindows = 0;
            for (var center = 0; center < frameCount; center += hop)
            {
                double energy = 0d;
                LoadWindow(samples, channels, channel, frameCount, center,
                    real, imaginary, ref energy);
                Fft(real, imaginary, false);
                var rms = Mathf.Sqrt((float)(energy / fftSize));
                // Ignore exact digital silence left by the old gate. It does
                // not contain a usable noise fingerprint and previously made
                // the learned profile underestimate USB/electrical whine.
                var quiet = rms >= Mathf.Max(.0003f, estimatedFloor * .25f) &&
                            rms <= quietThreshold;
                var active = rms > Mathf.Max(.004f, estimatedFloor * 1.5f);
                if (quiet) quietWindows++;
                if (active) activeWindows++;
                for (var bin = 0; bin < binCount; bin++)
                {
                    var magnitude = Mathf.Sqrt(real[bin] * real[bin] +
                        imaginary[bin] * imaginary[bin]);
                    minimum[bin] = Mathf.Min(minimum[bin], magnitude);
                    if (quiet) profile[bin] += magnitude;
                    if (active)
                    {
                        var normalizedMagnitude = magnitude /
                                                  (fftSize * .5f);
                        var db = 20f * Mathf.Log10(normalizedMagnitude + 1e-8f);
                        var histogramBin = Mathf.Clamp(Mathf.FloorToInt(
                            Mathf.InverseLerp(-100f, 0f, db) *
                            (histogramBins - 1)), 0, histogramBins - 1);
                        activeHistogram[bin * histogramBins + histogramBin]++;
                    }
                }
            }
            for (var bin = 0; bin < binCount; bin++)
            {
                profile[bin] = quietWindows > 0
                    ? profile[bin] / quietWindows
                    : minimum[bin] * 1.25f;
                // A fixed electrical line remains in nearly every active
                // speech window, while real speech harmonics move between
                // bins. The lower active-window quantile isolates the former
                // even when the saved clip's silent gaps were already gated.
                if (activeWindows <= 0) continue;
                var quantileTarget = Mathf.Max(1,
                    Mathf.CeilToInt(activeWindows * .22f));
                var cumulative = 0;
                for (var histogramBin = 0; histogramBin < histogramBins;
                     histogramBin++)
                {
                    cumulative += activeHistogram[bin * histogramBins +
                                                  histogramBin];
                    if (cumulative < quantileTarget) continue;
                    var db = Mathf.Lerp(-100f, 0f,
                        (histogramBin + .5f) / histogramBins);
                    var persistentMagnitude = Mathf.Pow(10f, db / 20f) *
                                              (fftSize * .5f);
                    profile[bin] = Mathf.Max(profile[bin],
                        persistentMagnitude * .90f);
                    break;
                }
            }

            ApplyPersistentToneNotches(samples, channels, channel,
                sampleRate, profile, fftSize);

            Array.Clear(weight, 0, weight.Length);
            for (var center = 0; center < frameCount; center += hop)
            {
                double ignoredEnergy = 0d;
                LoadWindow(samples, channels, channel, frameCount, center,
                    real, imaginary, ref ignoredEnergy);
                Fft(real, imaginary, false);
                for (var bin = 0; bin < binCount; bin++)
                {
                    var magnitude = Mathf.Sqrt(real[bin] * real[bin] +
                        imaginary[bin] * imaginary[bin]) + 1e-7f;
                    targetGain[bin] = Mathf.Clamp(1f -
                        profile[bin] * 1.35f / magnitude, .08f, 1f);
                }
                for (var bin = 0; bin < binCount; bin++)
                {
                    var sum = 0f;
                    var count = 0;
                    for (var offset = -2; offset <= 2; offset++)
                    {
                        var neighbor = bin + offset;
                        if (neighbor < 0 || neighbor >= binCount) continue;
                        sum += targetGain[neighbor];
                        count++;
                    }
                    frequencyGain[bin] = sum / Mathf.Max(1, count);
                }
                for (var bin = 0; bin < binCount; bin++)
                {
                    var smoothing = frequencyGain[bin] > temporalGain[bin]
                        ? .68f : .24f;
                    temporalGain[bin] = Mathf.Lerp(temporalGain[bin],
                        frequencyGain[bin], smoothing);
                    real[bin] *= temporalGain[bin];
                    imaginary[bin] *= temporalGain[bin];
                    if (bin > 0 && bin < fftSize / 2)
                    {
                        real[fftSize - bin] *= temporalGain[bin];
                        imaginary[fftSize - bin] *= temporalGain[bin];
                    }
                }
                Fft(real, imaginary, true);
                for (var index = 0; index < fftSize; index++)
                {
                    var frame = center + index - fftSize / 2;
                    if (frame < 0 || frame >= frameCount) continue;
                    var window = .5f - .5f * Mathf.Cos(2f * Mathf.PI *
                        index / fftSize);
                    output[frame * channels + channel] += real[index] * window;
                    weight[frame] += window * window;
                }
            }
            for (var frame = 0; frame < frameCount; frame++)
            {
                var index = frame * channels + channel;
                output[index] = weight[frame] > .0001f
                    ? output[index] / weight[frame] : samples[index];
            }
        }
        Array.Copy(output, samples, frameCount * channels);
    }

    private static void ApplyPersistentToneNotches(float[] samples,
        int channels, int channel, int sampleRate, float[] profile,
        int fftSize)
    {
        const int maximumNotches = 4;
        var selected = new int[maximumNotches];
        var selectedCount = 0;
        var minimumBin = Mathf.CeilToInt(350f * fftSize / sampleRate);
        var maximumBin = Mathf.Min(profile.Length - 2,
            Mathf.FloorToInt(9000f * fftSize / sampleRate));
        for (var pass = 0; pass < maximumNotches; pass++)
        {
            var bestBin = -1;
            var bestScore = 0f;
            for (var bin = minimumBin; bin <= maximumBin; bin++)
            {
                var tooClose = false;
                for (var index = 0; index < selectedCount; index++)
                    if (Mathf.Abs(selected[index] - bin) <= 4)
                    {
                        tooClose = true;
                        break;
                    }
                if (tooClose) continue;
                var neighborhood = 0f;
                var count = 0;
                for (var offset = -12; offset <= 12; offset++)
                {
                    if (Mathf.Abs(offset) <= 2) continue;
                    var neighbor = bin + offset;
                    if (neighbor < minimumBin || neighbor > maximumBin)
                        continue;
                    neighborhood += profile[neighbor];
                    count++;
                }
                if (count == 0) continue;
                var localAverage = neighborhood / count + 1e-7f;
                var normalizedMagnitude = profile[bin] / (fftSize * .5f);
                var score = profile[bin] / localAverage;
                if (normalizedMagnitude < .00025f || score < 2.6f ||
                    score <= bestScore)
                    continue;
                bestScore = score;
                bestBin = bin;
            }
            if (bestBin < 0) break;
            selected[selectedCount++] = bestBin;
            var left = Mathf.Log(profile[Mathf.Max(0, bestBin - 1)] + 1e-7f);
            var center = Mathf.Log(profile[bestBin] + 1e-7f);
            var right = Mathf.Log(profile[Mathf.Min(profile.Length - 1,
                bestBin + 1)] + 1e-7f);
            var denominator = left - 2f * center + right;
            var offsetBins = Mathf.Abs(denominator) > 1e-6f
                ? Mathf.Clamp(.5f * (left - right) / denominator, -.5f, .5f)
                : 0f;
            var frequency = (bestBin + offsetBins) * sampleRate / fftSize;
            ApplyNotch(samples, channels, channel, sampleRate, frequency, 18f);
        }
    }

    private static void ApplyNotch(float[] samples, int channels, int channel,
        int sampleRate, float frequency, float quality)
    {
        var omega = 2f * Mathf.PI * frequency / sampleRate;
        var cosine = Mathf.Cos(omega);
        var alpha = Mathf.Sin(omega) / (2f * quality);
        var inverseA0 = 1f / (1f + alpha);
        var b0 = inverseA0;
        var b1 = -2f * cosine * inverseA0;
        var b2 = inverseA0;
        var a1 = -2f * cosine * inverseA0;
        var a2 = (1f - alpha) * inverseA0;
        var x1 = 0f;
        var x2 = 0f;
        var y1 = 0f;
        var y2 = 0f;
        var frameCount = samples.Length / channels;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var index = frame * channels + channel;
            var input = samples[index];
            var output = b0 * input + b1 * x1 + b2 * x2 - a1 * y1 -
                         a2 * y2;
            x2 = x1;
            x1 = input;
            y2 = y1;
            y1 = output;
            samples[index] = output;
        }
    }

    private static void LoadWindow(float[] samples, int channels, int channel,
        int frameCount, int center, float[] real, float[] imaginary,
        ref double energy)
    {
        for (var index = 0; index < real.Length; index++)
        {
            var frame = center + index - real.Length / 2;
            var value = frame >= 0 && frame < frameCount
                ? samples[frame * channels + channel] : 0f;
            energy += value * value;
            var window = .5f - .5f * Mathf.Cos(2f * Mathf.PI *
                index / real.Length);
            real[index] = value * window;
            imaginary[index] = 0f;
        }
    }

    private static void Fft(float[] real, float[] imaginary, bool inverse)
    {
        var length = real.Length;
        for (int index = 1, reversed = 0; index < length; index++)
        {
            var bit = length >> 1;
            for (; (reversed & bit) != 0; bit >>= 1) reversed ^= bit;
            reversed ^= bit;
            if (index >= reversed) continue;
            var swap = real[index]; real[index] = real[reversed];
            real[reversed] = swap;
            swap = imaginary[index]; imaginary[index] = imaginary[reversed];
            imaginary[reversed] = swap;
        }
        for (var size = 2; size <= length; size <<= 1)
        {
            var angle = (inverse ? 2f : -2f) * Mathf.PI / size;
            var stepReal = Mathf.Cos(angle);
            var stepImaginary = Mathf.Sin(angle);
            for (var start = 0; start < length; start += size)
            {
                var wr = 1f;
                var wi = 0f;
                for (var offset = 0; offset < size / 2; offset++)
                {
                    var even = start + offset;
                    var odd = even + size / 2;
                    var tr = wr * real[odd] - wi * imaginary[odd];
                    var ti = wr * imaginary[odd] + wi * real[odd];
                    real[odd] = real[even] - tr;
                    imaginary[odd] = imaginary[even] - ti;
                    real[even] += tr;
                    imaginary[even] += ti;
                    var nextWr = wr * stepReal - wi * stepImaginary;
                    wi = wr * stepImaginary + wi * stepReal;
                    wr = nextWr;
                }
            }
        }
        if (!inverse) return;
        for (var index = 0; index < length; index++)
        {
            real[index] /= length;
            imaginary[index] /= length;
        }
    }
}
