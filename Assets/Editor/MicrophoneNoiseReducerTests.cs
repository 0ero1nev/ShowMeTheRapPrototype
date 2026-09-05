using NUnit.Framework;
using UnityEngine;

public sealed class MicrophoneNoiseReducerTests
{
    [Test]
    public void QuietMicrophoneNoiseIsReducedWithoutMutingVoice()
    {
        const int sampleRate = 48000;
        var samples = new float[sampleRate];
        for (var index = 0; index < samples.Length; index++)
        {
            var noise = (index % 17 - 8) / 8f * .006f;
            var voice = index >= sampleRate / 3 && index < sampleRate * 2 / 3
                ? Mathf.Sin(2f * Mathf.PI * 220f * index / sampleRate) * .22f
                : 0f;
            samples[index] = noise + voice;
        }

        MicrophoneNoiseReducer.Process(samples, 1, sampleRate, .010f);

        var quietRms = Rms(samples, sampleRate / 6, sampleRate / 4);
        var voiceRms = Rms(samples, sampleRate / 2, sampleRate * 7 / 12);
        Assert.That(quietRms, Is.LessThan(.0018f));
        Assert.That(voiceRms, Is.GreaterThan(.12f));
    }

    [Test]
    public void StationaryElectricalHumIsReducedWhileVoiceIsPresent()
    {
        const int sampleRate = 48000;
        var samples = new float[sampleRate * 2];
        for (var index = 0; index < samples.Length; index++)
        {
            var hum = Mathf.Sin(2f * Mathf.PI * 600f * index / sampleRate) *
                      .018f;
            var voice = index >= sampleRate / 2
                ? Mathf.Sin(2f * Mathf.PI * 1000f * index / sampleRate) * .18f
                : 0f;
            samples[index] = hum + voice;
        }

        MicrophoneNoiseReducer.Process(samples, 1, sampleRate, .012f);

        var humAmplitude = ToneAmplitude(samples, sampleRate / 2,
            sampleRate * 3 / 2, sampleRate, 600f);
        var voiceAmplitude = ToneAmplitude(samples, sampleRate / 2,
            sampleRate * 3 / 2, sampleRate, 1000f);
        Assert.That(humAmplitude, Is.LessThan(.006f));
        Assert.That(voiceAmplitude, Is.GreaterThan(.10f));
    }

    private static float Rms(float[] samples, int start, int end)
    {
        double energy = 0d;
        for (var index = start; index < end; index++)
            energy += samples[index] * samples[index];
        return Mathf.Sqrt((float)(energy / Mathf.Max(1, end - start)));
    }

    private static float ToneAmplitude(float[] samples, int start, int end,
        int sampleRate, float frequency)
    {
        double sine = 0d;
        double cosine = 0d;
        for (var index = start; index < end; index++)
        {
            var phase = 2d * System.Math.PI * frequency * index / sampleRate;
            sine += samples[index] * System.Math.Sin(phase);
            cosine += samples[index] * System.Math.Cos(phase);
        }
        return (float)(2d * System.Math.Sqrt(sine * sine + cosine * cosine) /
            Mathf.Max(1, end - start));
    }
}
