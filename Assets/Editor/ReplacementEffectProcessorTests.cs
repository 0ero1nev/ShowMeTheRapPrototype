using NUnit.Framework;
using UnityEngine;

public sealed class ReplacementEffectProcessorTests
{
    private AudioClip target;
    private AudioClip syntheticMeow;
    private AudioClip rendered;

    [TearDown]
    public void TearDown()
    {
        if (rendered != null) Object.DestroyImmediate(rendered);
        if (syntheticMeow != null) Object.DestroyImmediate(syntheticMeow);
        if (target != null) Object.DestroyImmediate(target);
        rendered = null;
        syntheticMeow = null;
        target = null;
    }

    [Test]
    public void VocalAnalysisFindsSeparatedActivityAndCoarsePitch()
    {
        target = TwoPhraseVocal();

        var analysis = VocalPitchAnalyzer.Analyze(target, AnalysisSettings());

        Assert.IsTrue(analysis.sourceReadable);
        Assert.AreEqual(2, analysis.regions.Count);
        Assert.That(analysis.regions[0].startTime,
            Is.InRange(.10f, .20f));
        Assert.That(analysis.regions[1].startTime,
            Is.InRange(.60f, .70f));
        Assert.That(analysis.regions[0].pitchHz,
            Is.EqualTo(220f).Within(25f));
        Assert.That(analysis.regions[1].pitchHz,
            Is.EqualTo(440f).Within(45f));
        Assert.That(analysis.regions[0].pitchCurve.Count,
            Is.GreaterThanOrEqualTo(5));
        Assert.That(analysis.regions[1].pitchCurve.Count,
            Is.GreaterThanOrEqualTo(5));
    }

    [Test]
    public void OneContinuousPhraseRetainsItsInternalPitchMovement()
    {
        target = ConnectedPitchVocal();

        var analysis = VocalPitchAnalyzer.Analyze(target,
            AnalysisSettings());

        Assert.AreEqual(1, analysis.regions.Count);
        var curve = analysis.regions[0].pitchCurve;
        Assert.That(curve.Count, Is.GreaterThanOrEqualTo(8));
        Assert.That(curve[1].pitchHz, Is.InRange(160f, 230f));
        Assert.That(curve[curve.Count - 2].pitchHz,
            Is.InRange(320f, 440f));
        Assert.Greater(curve[curve.Count - 2].pitchHz,
            curve[1].pitchHz * 1.5f);
    }

    [Test]
    public void ShortSilenceMergesButLongSilenceStartsANewRegion()
    {
        const int rate = 16000;
        var samples = new float[rate];
        AddTone(samples, rate, .10f, .28f, 220f, .34f);
        AddTone(samples, rate, .315f, .44f, 220f, .34f);
        AddTone(samples, rate, .66f, .82f, 220f, .34f);
        target = AudioClip.Create("region gaps", samples.Length, 1, rate,
            false);
        target.SetData(samples, 0);
        var settings = AnalysisSettings();
        settings.mergeGapSeconds = .08f;

        var analysis = VocalPitchAnalyzer.Analyze(target, settings);

        Assert.AreEqual(2, analysis.regions.Count);
        Assert.That(analysis.regions[0].duration, Is.GreaterThan(.30f));
        Assert.That(analysis.regions[1].startTime, Is.InRange(.62f, .70f));
    }

    [Test]
    public void RapSegmentationKeepsRepeatedSamePitchOnsetsSeparate()
    {
        const int rate = 16000;
        const float duration = 1.05f;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        for (var frame = 0; frame < samples.Length; frame++)
        {
            var time = frame / (float)rate;
            if (time < .08f || time > .96f) continue;
            samples[frame] = Mathf.Sin(time * 220f * Mathf.PI * 2f) * .07f;
        }
        var onsets = new[] { .10f, .25f, .40f, .55f, .70f, .85f };
        for (var onsetIndex = 0; onsetIndex < onsets.Length; onsetIndex++)
        {
            var onset = onsets[onsetIndex];
            var start = Mathf.RoundToInt(onset * rate);
            var count = Mathf.RoundToInt(.028f * rate);
            for (var offset = 0; offset < count; offset++)
            {
                var time = offset / (float)rate;
                var transient = Mathf.Sin(time *
                    (1350f + onsetIndex * 110f) * Mathf.PI * 2f) *
                    Mathf.Exp(-time * 65f) * .38f;
                samples[start + offset] += transient;
            }
        }
        target = AudioClip.Create("same pitch rap onsets", samples.Length,
            1, rate, false);
        target.SetData(samples, 0);
        var settings = AnalysisSettings();
        settings.detectionThreshold = .025f;
        settings.mergeGapSeconds = .04f;
        settings.enableRapEventSegmentation = true;
        settings.rapMinimumEventSeconds = .08f;
        settings.rapMaximumEventSeconds = .30f;

        var analysis = VocalPitchAnalyzer.Analyze(target, settings);

        Assert.That(analysis.regions.Count, Is.InRange(5, 8));
        foreach (var region in analysis.regions)
        {
            Assert.LessOrEqual(region.duration, .305f);
            Assert.IsFalse(string.IsNullOrWhiteSpace(region.splitReason));
        }
        Assert.That(analysis.regions.FindAll(region =>
                region.splitReason.Contains("spectral_flux") ||
                region.splitReason.Contains("energy_rise") ||
                region.splitReason.Contains("short_silence")).Count,
            Is.GreaterThanOrEqualTo(4));
    }

    [Test]
    public void ReplacementKeepsThePhraseAmplitudeEnvelope()
    {
        const int rate = 16000;
        var samples = new float[rate];
        AddTone(samples, rate, .10f, .31f, 220f, .10f);
        AddTone(samples, rate, .31f, .55f, 220f, .40f);
        target = AudioClip.Create("dynamic phrase", samples.Length, 1,
            rate, false);
        target.SetData(samples, 0);
        syntheticMeow = ToneClip("meow.wav", .12f, 220f, .30f,
            rate, 1);
        var settings = AnalysisSettings();
        settings.mergeGapSeconds = .08f;
        settings.pitchHopSeconds = .02f;
        settings.envelopeWindowSeconds = .02f;

        var result = ReplacementEffectProcessor.Process(target,
            syntheticMeow, settings,
            new ReplacementEffectProcessingSettings
            {
                basePitchHz = 220f,
                outputGain = .8f,
                originalGain = 0f,
                followIntensity = true,
                envelopeFollowAmount = 1f,
                minimumIntensityGain = .2f,
                maximumIntensityGain = 2f,
                loopCrossfadeSeconds = .008f
            });
        rendered = result.clip;

        Assert.IsNotNull(rendered, result.failureReason);
        Assert.AreEqual(1, result.renderedRegionCount);
        Assert.That(Rms(rendered, .38f, .49f),
            Is.GreaterThan(Rms(rendered, .16f, .27f) * 1.8f));
    }

    [Test]
    public void OriginalGainKeepsAControlledDryVocalUnderReplacement()
    {
        target = TwoPhraseVocal();
        syntheticMeow = ToneClip("meow.wav", .20f, 220f, .3f,
            16000, 1);
        var result = ReplacementEffectProcessor.Process(target,
            syntheticMeow, AnalysisSettings(),
            new ReplacementEffectProcessingSettings
            {
                basePitchHz = 220f,
                outputGain = 0f,
                originalGain = .18f
            });
        rendered = result.clip;

        Assert.IsNotNull(rendered, result.failureReason);
        var source = Sample(target, .25f);
        var dry = Sample(rendered, .25f);
        Assert.That(dry, Is.EqualTo(source * .18f).Within(.0001f));
    }

    [Test]
    public void RealCatMeowOnlyPlaysWhereTheVocalIsActive()
    {
        target = TwoPhraseVocal();
        var meow = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/CatMeow");
        Assert.IsNotNull(meow, "The supplied CatMeow WAV must be imported.");

        var result = ReplacementEffectProcessor.Process(target, meow,
            AnalysisSettings(), new ReplacementEffectProcessingSettings
            {
                basePitchHz = 440f,
                outputGain = 1f,
                fadeSeconds = .01f,
                loopReplacement = true
            });
        rendered = result.clip;

        Assert.IsNotNull(rendered, result.failureReason);
        Assert.IsTrue(result.replacementApplied);
        Assert.AreEqual(2, result.renderedRegionCount);
        Assert.That(Peak(rendered, .00f, .08f), Is.LessThan(.0001f));
        Assert.That(Peak(rendered, .20f, .35f), Is.GreaterThan(.02f));
        Assert.That(Peak(rendered, .50f, .58f), Is.LessThan(.0001f));
        Assert.That(Peak(rendered, .72f, .90f), Is.GreaterThan(.02f));
        Assert.That(Peak(rendered, 1.05f, 1.15f), Is.LessThan(.0001f));
    }

    [Test]
    public void ResampledReplacementFollowsLowAndHighVocalPhrases()
    {
        target = TwoPhraseVocal();
        syntheticMeow = ToneClip("meow.wav", .20f, 110f, .32f,
            12000, 1);
        var result = ReplacementEffectProcessor.Process(target,
            syntheticMeow, AnalysisSettings(),
            new ReplacementEffectProcessingSettings
            {
                basePitchHz = 110f,
                outputGain = .8f,
                fadeSeconds = .008f,
                minimumPitchRatio = .25f,
                maximumPitchRatio = 4.5f
            });
        rendered = result.clip;
        Assert.IsNotNull(rendered, result.failureReason);

        var outputAnalysis = VocalPitchAnalyzer.Analyze(rendered,
            AnalysisSettings());

        Assert.AreEqual(2, outputAnalysis.regions.Count);
        Assert.That(outputAnalysis.regions[0].pitchHz,
            Is.EqualTo(220f).Within(28f));
        Assert.That(outputAnalysis.regions[1].pitchHz,
            Is.EqualTo(440f).Within(50f));
    }

    [Test]
    public void MissingReplacementAndSilentVocalAreSafe()
    {
        target = TwoPhraseVocal();
        Assert.DoesNotThrow(() =>
        {
            var missing = ReplacementEffectProcessor.Process(target, null,
                AnalysisSettings());
            Assert.IsNull(missing.clip);
            Assert.AreEqual("REPLACEMENT_CLIP_MISSING",
                missing.failureReason);
        });

        Object.DestroyImmediate(target);
        target = AudioClip.Create("silent vocal", 16000, 2, 16000,
            false);
        syntheticMeow = ToneClip("meow.wav", .20f, 180f, .3f,
            22050, 1);
        var silent = ReplacementEffectProcessor.Process(target,
            syntheticMeow, AnalysisSettings());
        rendered = silent.clip;

        Assert.IsNotNull(rendered, silent.failureReason);
        Assert.IsFalse(silent.replacementApplied);
        Assert.AreEqual(0, silent.renderedRegionCount);
        Assert.That(Peak(rendered, 0f, 1f), Is.LessThan(.0001f));
    }

    [Test]
    public void InvalidNumericSettingsNeverProduceNaN()
    {
        target = TwoPhraseVocal();
        syntheticMeow = ToneClip("meow.wav", .20f, 180f, .3f,
            22050, 2);
        var result = ReplacementEffectProcessor.Process(target,
            syntheticMeow, new VocalAnalysisSettings
            {
                detectionThreshold = float.NaN,
                minPitchHz = float.NegativeInfinity,
                maxPitchHz = float.PositiveInfinity
            }, new ReplacementEffectProcessingSettings
            {
                basePitchHz = float.NaN,
                outputGain = float.PositiveInfinity,
                fadeSeconds = float.NaN,
                minimumPitchRatio = float.NaN,
                maximumPitchRatio = float.PositiveInfinity
            });
        rendered = result.clip;

        Assert.IsNotNull(rendered, result.failureReason);
        var samples = new float[rendered.samples * rendered.channels];
        Assert.IsTrue(rendered.GetData(samples, 0));
        foreach (var sample in samples)
            Assert.IsFalse(float.IsNaN(sample) || float.IsInfinity(sample));
    }

    private static VocalAnalysisSettings AnalysisSettings()
    {
        return new VocalAnalysisSettings
        {
            windowSeconds = .03f,
            hopSeconds = .01f,
            detectionThreshold = .05f,
            minimumRegionSeconds = .04f,
            mergeGapSeconds = .02f,
            pitchWindowSeconds = .05f,
            minPitchHz = 80f,
            maxPitchHz = 800f,
            pitchSamplesPerRegion = 5
        };
    }

    private static AudioClip TwoPhraseVocal()
    {
        const int rate = 16000;
        const float duration = 1.2f;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        AddTone(samples, rate, .15f, .40f, 220f, .34f);
        AddTone(samples, rate, .65f, .95f, 440f, .34f);
        var clip = AudioClip.Create("two phrase vocal", samples.Length, 1,
            rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip ConnectedPitchVocal()
    {
        const int rate = 16000;
        var samples = new float[Mathf.RoundToInt(rate * 1.1f)];
        AddTone(samples, rate, .12f, .52f, 190f, .34f);
        AddTone(samples, rate, .52f, .94f, 380f, .34f);
        var clip = AudioClip.Create("connected pitch vocal", samples.Length,
            1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip ToneClip(string name, float duration,
        float pitch, float gain, int rate, int channels)
    {
        var frames = Mathf.RoundToInt(duration * rate);
        var samples = new float[frames * channels];
        for (var frame = 0; frame < frames; frame++)
        {
            var value = Mathf.Sin(frame * pitch * Mathf.PI * 2f / rate) *
                        gain;
            for (var channel = 0; channel < channels; channel++)
                samples[frame * channels + channel] = value;
        }
        var clip = AudioClip.Create(name, frames, channels, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static void AddTone(float[] samples, int rate, float startTime,
        float endTime, float pitch, float gain)
    {
        var start = Mathf.RoundToInt(startTime * rate);
        var end = Mathf.RoundToInt(endTime * rate);
        var fade = Mathf.Max(1, Mathf.RoundToInt(.008f * rate));
        for (var frame = start; frame < end; frame++)
        {
            var local = frame - start;
            var envelope = Mathf.Min(1f, local / (float)fade,
                (end - 1 - frame) / (float)fade);
            samples[frame] = Mathf.Sin(frame * pitch * Mathf.PI * 2f /
                rate) * gain * Mathf.Clamp01(envelope);
        }
    }

    private static float Peak(AudioClip clip, float startTime, float endTime)
    {
        var start = Mathf.Clamp(Mathf.RoundToInt(startTime * clip.frequency),
            0, clip.samples);
        var end = Mathf.Clamp(Mathf.RoundToInt(endTime * clip.frequency),
            start, clip.samples);
        var samples = new float[(end - start) * clip.channels];
        if (samples.Length == 0 || !clip.GetData(samples, start)) return 0f;
        var peak = 0f;
        foreach (var sample in samples)
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        return peak;
    }

    private static float Rms(AudioClip clip, float startTime, float endTime)
    {
        var start = Mathf.Clamp(Mathf.RoundToInt(startTime * clip.frequency),
            0, clip.samples);
        var end = Mathf.Clamp(Mathf.RoundToInt(endTime * clip.frequency),
            start, clip.samples);
        var samples = new float[(end - start) * clip.channels];
        if (samples.Length == 0 || !clip.GetData(samples, start)) return 0f;
        double sum = 0d;
        foreach (var sample in samples) sum += sample * sample;
        return Mathf.Sqrt((float)(sum / samples.Length));
    }

    private static float Sample(AudioClip clip, float time)
    {
        var frame = Mathf.Clamp(Mathf.RoundToInt(time * clip.frequency),
            0, clip.samples - 1);
        var sample = new float[clip.channels];
        return clip.GetData(sample, frame) ? sample[0] : 0f;
    }
}
