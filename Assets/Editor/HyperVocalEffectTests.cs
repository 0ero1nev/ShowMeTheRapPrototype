using NUnit.Framework;
using UnityEngine;

public sealed class HyperVocalEffectTests
{
    [Test]
    public void ZeroAmountIsTransparent()
    {
        var samples = new[] { -.8f, -.2f, 0f, .25f, .8f };
        var original = (float[])samples.Clone();
        var effect = new HyperVocalEffect(48000, 1, samples.Length);
        effect.SetAmount(0f);
        effect.Reset();
        effect.ProcessAudio(samples);
        CollectionAssert.AreEqual(original, samples);
    }

    [Test]
    public void ChildMappingMatchesAuthoredStops()
    {
        var zero = HyperVocalEffect.Parameters.ForControls(1f, 0f, 0f, 0f);
        var quarter = HyperVocalEffect.Parameters.ForControls(1f, .25f, 0f, 0f);
        var half = HyperVocalEffect.Parameters.ForControls(1f, .5f, 0f, 0f);
        var threeQuarters = HyperVocalEffect.Parameters.ForControls(
            1f, .75f, 0f, 0f);
        var maximum = HyperVocalEffect.Parameters.ForControls(1f, 1f, 0f, 0f);

        Assert.That(zero.pitch, Is.EqualTo(0f).Within(.0001f));
        Assert.That(zero.formant, Is.EqualTo(0f).Within(.0001f));
        Assert.That(zero.transformedWet, Is.EqualTo(0f).Within(.0001f));
        Assert.That(quarter.pitch, Is.EqualTo(.5f).Within(.0001f));
        Assert.That(quarter.formant, Is.EqualTo(1.5f).Within(.0001f));
        Assert.That(half.pitch, Is.EqualTo(1.5f).Within(.0001f));
        Assert.That(half.formant, Is.EqualTo(3f).Within(.0001f));
        Assert.That(threeQuarters.pitch, Is.EqualTo(2.25f).Within(.0001f));
        Assert.That(threeQuarters.formant, Is.EqualTo(3.75f).Within(.0001f));
        Assert.That(maximum.pitch, Is.EqualTo(3.5f).Within(.0001f));
        Assert.That(maximum.formant, Is.EqualTo(7f).Within(.0001f));
    }

    [Test]
    public void GeneralVoiceControlsSupportDeepAndBrightDirections()
    {
        var deep = HyperVocalEffect.Parameters.ForVoiceControls(
            .35f, -5f, -7f, .2f, .4f);
        var bright = HyperVocalEffect.Parameters.ForVoiceControls(
            .35f, 5f, 7f, .2f, .4f);

        Assert.That(deep.pitch, Is.EqualTo(-5f).Within(.0001f));
        Assert.That(deep.formant, Is.EqualTo(-7f).Within(.0001f));
        Assert.That(deep.shelfDb, Is.LessThan(0f));
        Assert.That(deep.transformedWet, Is.EqualTo(1f).Within(.0001f));
        Assert.That(bright.pitch, Is.EqualTo(5f).Within(.0001f));
        Assert.That(bright.formant, Is.EqualTo(7f).Within(.0001f));
        Assert.That(bright.shelfDb, Is.GreaterThan(0f));
        Assert.That(bright.transformedWet, Is.EqualTo(1f).Within(.0001f));
    }

    [Test]
    public void GeneralVoiceControlsClampToSafeSemitoneRange()
    {
        var mapped = HyperVocalEffect.Parameters.ForVoiceControls(
            0f, -30f, 30f, 0f, 0f);

        Assert.That(mapped.pitch, Is.EqualTo(
            HyperVocalEffect.MinimumPitchSemitones).Within(.0001f));
        Assert.That(mapped.formant, Is.EqualTo(
            HyperVocalEffect.MaximumFormantSemitones).Within(.0001f));
    }

    [Test]
    public void PlasticChildDefaultsMatchPreset()
    {
        var preset = HyperVocalEffect.Parameters.ForControls(
            HyperVocalEffect.DefaultTune, HyperVocalEffect.DefaultChild,
            HyperVocalEffect.DefaultCrush, HyperVocalEffect.DefaultWidth);

        Assert.That(preset.tuneStrength, Is.EqualTo(0f).Within(.0001f));
        Assert.That(preset.retuneMs, Is.EqualTo(35f).Within(.001f));
        Assert.That(preset.pitch, Is.EqualTo(2.4f).Within(.001f));
        Assert.That(preset.formant, Is.EqualTo(4f).Within(.001f));
        Assert.That(preset.transformedWet, Is.EqualTo(1f).Within(.001f));
        Assert.That(preset.drive, Is.EqualTo(1f).Within(.001f));
        Assert.That(preset.saturationWet, Is.EqualTo(0f).Within(.001f));
        Assert.That(preset.clip, Is.EqualTo(1f).Within(.001f));
        Assert.That(preset.clipWet, Is.EqualTo(0f).Within(.001f));
        Assert.That(preset.compressionAmount, Is.EqualTo(0f).Within(.001f));
        Assert.That(preset.doublerWet, Is.EqualTo(0f).Within(.001f));
        Assert.That(preset.chorusWet, Is.EqualTo(0f).Within(.001f));
        Assert.That(preset.delayMix, Is.EqualTo(0f).Within(.001f));
        Assert.AreEqual(16, preset.bits);
        Assert.AreEqual(1, preset.downsample);
        Assert.That(Mathf.Pow(2f, preset.formant / 12f),
            Is.EqualTo(1.25992f).Within(.001f));
    }

    [Test]
    public void PlayerDefaultMatchesPlasticChildDiagnosticSampleForSample()
    {
        const int sampleRate = 8000;
        var player = new float[sampleRate];
        for (var index = 0; index < player.Length; index++)
            player[index] = Mathf.Sin(2f * Mathf.PI * 220f * index /
                sampleRate) * .35f;
        var diagnostic = (float[])player.Clone();
        var analysis = new VocalAnalysisResult();
        var region = new VocalRegion { startTime = 0f, duration = 1f };
        for (var index = 0; index < 32; index++)
            region.pitchCurve.Add(new VocalPitchPoint
            {
                time = index / 32f,
                pitchHz = 220f,
                detectedPitchHz = 220f,
                hasDetectedPitch = true,
                pitchConfidence = 1f
            });
        analysis.regions.Add(region);

        var playerEffect = new HyperVocalEffect(sampleRate, 1, player.Length);
        playerEffect.SetControls(HyperVocalEffect.DefaultTune,
            HyperVocalEffect.DefaultChild, HyperVocalEffect.DefaultCrush,
            HyperVocalEffect.DefaultWidth);
        playerEffect.SetPitchAnalysis(analysis);
        playerEffect.Reset();
        playerEffect.ProcessAudio(player);

        var diagnosticEffect = new HyperVocalEffect(sampleRate, 1,
            diagnostic.Length);
        diagnosticEffect.SetPitchAnalysis(analysis);
        diagnosticEffect.SetDebugPreset(HyperVocalDebugPreset.PlasticChild);
        diagnosticEffect.Reset();
        diagnosticEffect.ProcessAudio(diagnostic);

        for (var index = 0; index < player.Length; index++)
            Assert.That(player[index], Is.EqualTo(diagnostic[index])
                .Within(.000001f), $"sample {index}");
    }

    [Test]
    public void PlasticChildRestoresRmsWithoutExceedingLimiterCeiling()
    {
        const int sampleRate = 8000;
        var samples = new float[sampleRate];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Sin(2f * Mathf.PI * 220f * index /
                sampleRate) * .24f;
        var originalRms = Rms(samples);
        var effect = new HyperVocalEffect(sampleRate, 1, samples.Length);
        effect.SetControls(HyperVocalEffect.DefaultTune,
            HyperVocalEffect.DefaultChild, HyperVocalEffect.DefaultCrush,
            HyperVocalEffect.DefaultWidth);
        effect.Reset();
        effect.ProcessAudio(samples);

        Assert.That(Rms(samples), Is.GreaterThan(originalRms * .72f));
        Assert.That(effect.LastMakeupGainDb, Is.InRange(0f, 6.001f));
        foreach (var sample in samples)
            Assert.That(Mathf.Abs(sample), Is.LessThanOrEqualTo(.891251f));
    }

    [Test]
    public void HyperVocalTagSkipsFullMixSaturationAndBitcrusher()
    {
        var clip = AudioClip.Create("clean bus source", 64, 1, 8000, false);
        var source = new float[64];
        for (var index = 0; index < source.Length; index++) source[index] = .2f;
        Assert.IsTrue(clip.SetData(source, 0));
        var file = new MusicFileData
        {
            id = "clean-bus-source", type = MusicFileType.Beat, clip = clip
        };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0,
            archetype = MixArchetype.Chaotic,
            fileName = "hyper clean bus test"
        };
        analysis.inputInfluences.Add(1f);
        analysis.effects.Add("BITCRUSH");
        analysis.effects.Add("HYPER VOCAL");

        var result = AudioMixProcessor.Render(new[] { file }, analysis, 7);
        Assert.IsNotNull(result);
        var rendered = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(rendered, 0));
        foreach (var sample in rendered)
            Assert.That(sample, Is.EqualTo(.1f).Within(.00001f));

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void ChaosMappingIsExposedAndWeighted()
    {
        Assert.AreEqual(0f, HyperVocalEffect.ChaosContribution(.4f, 30f));
        Assert.That(HyperVocalEffect.ChaosContribution(.7f, 30f),
            Is.EqualTo(15f).Within(.001f));
        Assert.AreEqual(30f, HyperVocalEffect.ChaosContribution(1f, 30f));
    }

    [Test]
    public void FullChainProducesFiniteBoundedAudio()
    {
        var samples = new float[4800 * 2];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = (i % 97 - 48) / 48f;
        var effect = new HyperVocalEffect(48000, 2, samples.Length);
        effect.SetAmount(1f);
        effect.Reset();
        effect.ProcessAudio(samples);
        foreach (var sample in samples)
        {
            Assert.IsFalse(float.IsNaN(sample));
            Assert.IsFalse(float.IsInfinity(sample));
            Assert.That(sample, Is.InRange(-2f, 2f));
        }
    }

    [Test]
    public void PitchCorrectionDoesNotWrapBeginningIntoEnd()
    {
        const int sampleRate = 8000;
        var samples = new float[sampleRate];
        for (var i = 0; i < 80; i++) samples[i] = .5f;
        var analysis = new VocalAnalysisResult();
        var region = new VocalRegion { startTime = 0f, duration = 1f };
        for (var i = 0; i < 20; i++)
            region.pitchCurve.Add(new VocalPitchPoint
            {
                time = i / 20f, pitchHz = 220f, detectedPitchHz = 220f,
                hasDetectedPitch = true, pitchConfidence = 1f
            });
        analysis.regions.Add(region);
        var effect = new HyperVocalEffect(sampleRate, 1, samples.Length);
        effect.SetAmount(.75f);
        effect.SetTuning("C minor");
        effect.SetPitchAnalysis(analysis);
        effect.Bypass = new HyperVocalEffect.StageBypass
        {
            gate = true, formant = true, correctiveEq = true,
            compressor = true, brightEq = true, saturation = true,
            clipper = true, bitCrusher = true, doubler = true,
            shortDelay = true, deEsser = true, limiter = true
        };
        effect.Reset();
        effect.ProcessAudio(samples);
        for (var i = sampleRate * 3 / 4; i < samples.Length; i++)
            Assert.That(Mathf.Abs(samples[i]), Is.LessThan(.0001f));
    }

    private static float Rms(float[] samples)
    {
        double energy = 0d;
        for (var index = 0; index < samples.Length; index++)
            energy += samples[index] * samples[index];
        return Mathf.Sqrt((float)(energy / samples.Length));
    }
}
