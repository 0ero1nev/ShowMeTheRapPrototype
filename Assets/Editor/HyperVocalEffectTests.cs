using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class HyperVocalEffectTests
{
    [MenuItem("Tools/Show Me The Rap/Tests/Voice FX Macros")]
    public static void RunMacroChecks()
    {
        var effects = new HyperVocalEffectTests();
        effects.MacroMappingKeepsIndependentNonLinearPlayerControls();
        effects.VoiceMacroMapsCenterChildAndDeepEndpoints();
        effects.VoiceMacroReachesSignalsmithPitchAndFormantStage();
        effects.TextureParametersFavorMusicalOverloadOverDegradation();
        effects.TextureDebugStagesAreLoudnessMatched();
        effects.RequestedSeventeenNinetySevenNinetyCaseStaysCenterLed();
        effects.MacroDefaultsMatchHeartbreakRecommendedCenter();
        effects.TextureNoiseFallsSilentAfterVocalEnvelope();
        effects.SpaceMacroCreatesStereoShadowsForMonoVocal();
        effects.SpaceNinetyHasAudibleButCenterSafeSideEnergy();
        effects.LegacyControlsCanBeMigratedWithoutDeletingTheirSnapshot();
        new MixSourcePagingTests()
            .VoiceEffectHintsFitInsidePanelWithoutCoveringMixButton();
        var heartbreak = new HeartbreakReviewPolicyTests();
        heartbreak.TextureAndClarityShapeHeartbreakVerdict(20f, 1f,
            HeartbreakReviewTier.Okay);
        heartbreak.TextureAndClarityShapeHeartbreakVerdict(58f, .90f,
            HeartbreakReviewTier.Heartbroken);
        heartbreak.TextureAndClarityShapeHeartbreakVerdict(78f, .75f,
            HeartbreakReviewTier.Okay);
        heartbreak.TextureAndClarityShapeHeartbreakVerdict(86f, .65f,
            HeartbreakReviewTier.Weird);
        Debug.Log("[VOICE FX MACROS] 16 focused checks passed.");
    }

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
    public void MacroMappingKeepsIndependentNonLinearPlayerControls()
    {
        var clean = HyperVocalEffect.Parameters.ForMacros(0f, 0f, 0f);
        var middle = HyperVocalEffect.Parameters.ForMacros(.5f, .5f, .5f);
        var emo = HyperVocalEffect.Parameters.ForMacros(.65f, .70f, .70f);
        var broken = HyperVocalEffect.Parameters.ForMacros(1f, 1f, 1f);

        Assert.That(clean.tuneStrength, Is.EqualTo(0f).Within(.0001f));
        Assert.That(middle.tuneStrength, Is.EqualTo(.55f).Within(.0001f));
        Assert.That(broken.tuneStrength, Is.EqualTo(1f).Within(.0001f));
        Assert.Greater(clean.retuneMs, middle.retuneMs);
        Assert.Greater(middle.retuneMs, broken.retuneMs);
        Assert.That(middle.saturationWet, Is.EqualTo(.25f).Within(.001f));
        Assert.That(emo.gritWet, Is.LessThan(.003f));
        Assert.Greater(emo.noiseTexture, middle.noiseTexture);
        Assert.Greater(broken.clipWet, emo.clipWet);
        Assert.That(broken.shelfDb, Is.GreaterThan(-1f));
        Assert.Greater(broken.doublerWet, emo.doublerWet);
    }

    [Test]
    public void VoiceMacroMapsCenterChildAndDeepEndpoints()
    {
        var center = HyperVocalEffect.Parameters.ForMacros(0f, 0f, 0f, .5f);
        var child = HyperVocalEffect.Parameters.ForMacros(0f, 0f, 0f, 1f);
        var deep = HyperVocalEffect.Parameters.ForMacros(0f, 0f, 0f, 0f);
        var familiarChild = HyperVocalEffect.Parameters.ForMacros(
            0f, 0f, 0f, .8f);

        Assert.That(center.pitch, Is.EqualTo(0f).Within(.0001f));
        Assert.That(center.formant, Is.EqualTo(0f).Within(.0001f));
        Assert.That(child.pitch, Is.EqualTo(4f).Within(.0001f));
        Assert.That(child.formant, Is.EqualTo(7f).Within(.0001f));
        Assert.That(deep.pitch, Is.EqualTo(-5f).Within(.0001f));
        Assert.That(deep.formant, Is.EqualTo(-7f).Within(.0001f));
        Assert.That(familiarChild.pitch, Is.InRange(2f, 2.5f));
        Assert.That(familiarChild.formant, Is.InRange(3.6f, 4.3f));
    }

    [Test]
    public void VoiceMacroReachesSignalsmithPitchAndFormantStage()
    {
        const int sampleRate = 8000;
        var samples = new float[sampleRate];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Sin(2f * Mathf.PI * 220f * index /
                sampleRate) * .20f;
        var effect = new HyperVocalEffect(sampleRate, 1, samples.Length);
        effect.SetMacroControls(0f, 0f, 0f, 1f);
        effect.Reset();
        effect.ProcessAudio(samples);

        Assert.That(effect.LastPitchShiftSemitones,
            Is.EqualTo(4f).Within(.001f));
        Assert.That(effect.LastFormantShiftSemitones,
            Is.EqualTo(7f).Within(.001f));
        Assert.AreEqual(1, effect.FormantInvocationCount);
    }

    [Test]
    public void TextureParametersFavorMusicalOverloadOverDegradation()
    {
        var half = HyperVocalEffect.GetTextureParameters(.5f);
        var threeQuarters = HyperVocalEffect.GetTextureParameters(.75f);
        var emo = HyperVocalEffect.GetTextureParameters(.70f);
        var target = HyperVocalEffect.GetTextureParameters(.97f);
        var maximum = HyperVocalEffect.GetTextureParameters(1f);

        Assert.That(half.preGainDb, Is.EqualTo(4f).Within(.001f));
        Assert.That(threeQuarters.preGainDb, Is.EqualTo(8f).Within(.001f));
        Assert.That(maximum.preGainDb, Is.EqualTo(12f).Within(.001f));
        Assert.That(emo.parallelDirtyMix, Is.EqualTo(.18f).Within(.001f));
        Assert.That(target.compressorRatio, Is.InRange(5.35f, 5.55f));
        Assert.That(target.compressorAttackMs, Is.InRange(12f, 14f));
        Assert.That(target.compressorReleaseMs, Is.InRange(80f, 85f));
        Assert.That(target.saturationDrive, Is.InRange(2.7f, 3f));
        Assert.That(target.positiveSoftClipDrive, Is.GreaterThan(
            target.negativeSoftClipDrive));
        Assert.That(target.parallelDirtyMix, Is.InRange(.30f, .34f));
        Assert.That(target.presenceGainDb, Is.GreaterThan(2f));
        Assert.That(target.highRollOffDb, Is.GreaterThan(-1f));
        Assert.That(target.noiseMix, Is.LessThanOrEqualTo(.03f));
        Assert.That(HyperVocalEffect.GetTextureParameters(.90f).bitCrushMix,
            Is.EqualTo(0f).Within(.00001f));
        Assert.That(target.bitCrushMix, Is.LessThan(.005f));
    }

    [Test]
    public void TextureDebugStagesAreLoudnessMatched()
    {
        const int sampleRate = 8000;
        var source = new float[sampleRate];
        for (var index = 0; index < source.Length; index++)
        {
            var amplitude = index < sampleRate / 2 ? .06f : .34f;
            source[index] = (Mathf.Sin(2f * Mathf.PI * 180f * index /
                sampleRate) + Mathf.Sin(2f * Mathf.PI * 540f * index /
                sampleRate) * .18f) * amplitude;
        }
        var sourceRms = Rms(source);
        foreach (HyperVocalTextureDebugStage stage in
                 System.Enum.GetValues(typeof(HyperVocalTextureDebugStage)))
        {
            var samples = (float[])source.Clone();
            var effect = new HyperVocalEffect(sampleRate, 1, samples.Length);
            effect.SetTextureDebugStage(stage);
            effect.Reset();
            effect.ProcessAudio(samples);
            Assert.That(Mathf.Abs(20f * Mathf.Log10(Rms(samples) / sourceRms)),
                Is.LessThan(1.25f), $"{stage} must be RMS matched for A/B.");
        }
    }

    [Test]
    public void RequestedSeventeenNinetySevenNinetyCaseStaysCenterLed()
    {
        const int sampleRate = 8000;
        var clip = AudioClip.Create("voice fx 17 97 90", sampleRate, 1,
            sampleRate, false);
        var source = new float[sampleRate];
        for (var index = 0; index < source.Length; index++)
        {
            var phrase = .12f + .22f * Mathf.Sin(Mathf.PI * index /
                source.Length);
            source[index] = (Mathf.Sin(2f * Mathf.PI * 190f * index /
                sampleRate) + .16f * Mathf.Sin(2f * Mathf.PI * 2470f * index /
                sampleRate)) * phrase;
        }
        Assert.IsTrue(clip.SetData(source, 0));
        var file = new MusicFileData
            { id = "target-texture-vocal", type = MusicFileType.Vocal, clip = clip };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0, archetype = MixArchetype.Clean,
            fileName = "voice fx target result"
        };
        analysis.inputInfluences.Add(1f);

        var result = AudioMixProcessor.Render(new[] { file }, analysis, 17,
            hyperVocalEnabled: true, correctionMacro: .17f,
            textureMacro: .97f, spaceMacro: .90f);
        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.channels);
        var rendered = new float[result.samples * 2];
        Assert.IsTrue(result.GetData(rendered, 0));
        double centerEnergy = 0d;
        double sideEnergy = 0d;
        for (var frame = 0; frame < result.samples; frame++)
        {
            var center = (rendered[frame * 2] + rendered[frame * 2 + 1]) * .5f;
            var side = (rendered[frame * 2] - rendered[frame * 2 + 1]) * .5f;
            centerEnergy += center * center;
            sideEnergy += side * side;
            Assert.IsFalse(float.IsNaN(rendered[frame * 2]));
            Assert.IsFalse(float.IsNaN(rendered[frame * 2 + 1]));
        }
        Assert.Greater(sideEnergy, centerEnergy * .0001d,
            "Space 90 must retain audible stereo shadows.");
        Assert.Less(sideEnergy, centerEnergy * .25d,
            "The complete center vocal must remain dominant.");

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void MacroDefaultsMatchHeartbreakRecommendedCenter()
    {
        Assert.That(HyperVocalEffect.DefaultCorrectionMacro,
            Is.EqualTo(.65f).Within(.0001f));
        Assert.That(HyperVocalEffect.DefaultTextureMacro,
            Is.EqualTo(.58f).Within(.0001f));
        Assert.That(HyperVocalEffect.DefaultSpaceMacro,
            Is.EqualTo(.70f).Within(.0001f));
    }

    [Test]
    public void TextureNoiseFallsSilentAfterVocalEnvelope()
    {
        const int sampleRate = 8000;
        var samples = new float[sampleRate];
        for (var index = 0; index < sampleRate / 2; index++)
        {
            var envelope = Mathf.Sin(Mathf.PI * index / (sampleRate / 2f));
            samples[index] = (Mathf.Sin(2f * Mathf.PI * 180f * index /
                sampleRate) + Mathf.Sin(2f * Mathf.PI * 3600f * index /
                sampleRate) * .12f) * envelope * .25f;
        }
        var effect = new HyperVocalEffect(sampleRate, 1, samples.Length);
        effect.SetMacroControls(0f, .70f, 0f);
        effect.Reset();
        effect.ProcessAudio(samples);

        var lateSilencePeak = 0f;
        for (var index = sampleRate * 3 / 4; index < samples.Length; index++)
            lateSilencePeak = Mathf.Max(lateSilencePeak,
                Mathf.Abs(samples[index]));
        Assert.Less(lateSilencePeak, .0001f,
            "Envelope grit must not become continuous background hiss.");
    }

    [Test]
    public void SpaceMacroCreatesStereoShadowsForMonoVocal()
    {
        const int sampleRate = 8000;
        var clip = AudioClip.Create("mono voice fx space", sampleRate, 1,
            sampleRate, false);
        var source = new float[sampleRate];
        for (var index = 0; index < source.Length; index++)
            source[index] = Mathf.Sin(2f * Mathf.PI * 220f * index /
                sampleRate) * .25f;
        Assert.IsTrue(clip.SetData(source, 0));
        var file = new MusicFileData
        {
            id = "mono-space-vocal", type = MusicFileType.Vocal,
            clip = clip
        };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0, archetype = MixArchetype.Clean,
            fileName = "mono voice fx space result"
        };
        analysis.inputInfluences.Add(1f);

        var result = AudioMixProcessor.Render(new[] { file }, analysis, 5,
            hyperVocalEnabled: true, correctionMacro: 0f,
            textureMacro: 0f, spaceMacro: .70f);
        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.channels,
            "Space must promote an all-mono session to a stereo master.");
        var rendered = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(rendered, 0));
        var stereoDifference = 0f;
        for (var frame = 0; frame < result.samples; frame++)
            stereoDifference = Mathf.Max(stereoDifference, Mathf.Abs(
                rendered[frame * 2] - rendered[frame * 2 + 1]));
        Assert.Greater(stereoDifference, .001f,
            "Different L/R micro-delays must create side shadows.");

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void SpaceNinetyHasAudibleButCenterSafeSideEnergy()
    {
        const int sampleRate = 8000;
        var clip = AudioClip.Create("space 90 audibility", sampleRate, 1,
            sampleRate, false);
        var source = new float[sampleRate];
        for (var index = 0; index < source.Length; index++)
            source[index] = (Mathf.Sin(2f * Mathf.PI * 187f * index /
                sampleRate) + .22f * Mathf.Sin(2f * Mathf.PI * 1300f * index /
                sampleRate)) * .24f;
        Assert.IsTrue(clip.SetData(source, 0));
        var file = new MusicFileData
            { id = "space-90-vocal", type = MusicFileType.Vocal, clip = clip };
        var analysis = new MixAnalysisResult
        {
            anchorIndex = 0, archetype = MixArchetype.Clean,
            fileName = "space 90 result"
        };
        analysis.inputInfluences.Add(1f);

        var result = AudioMixProcessor.Render(new[] { file }, analysis, 90,
            hyperVocalEnabled: true, correctionMacro: 0f,
            textureMacro: 0f, spaceMacro: .90f);
        Assert.IsNotNull(result);
        var rendered = new float[result.samples * result.channels];
        Assert.IsTrue(result.GetData(rendered, 0));
        double centerEnergy = 0d;
        double sideEnergy = 0d;
        for (var frame = sampleRate / 20; frame < result.samples; frame++)
        {
            var left = rendered[frame * 2];
            var right = rendered[frame * 2 + 1];
            var center = (left + right) * .5f;
            var side = (left - right) * .5f;
            centerEnergy += center * center;
            sideEnergy += side * side;
        }
        var sideToCenter = sideEnergy / centerEnergy;
        Assert.Greater(sideToCenter, .0025d,
            "Space 90 must be obvious on headphones and stereo speakers.");
        Assert.Less(sideToCenter, .25d,
            "Space must not replace the centered lead with side voices.");

        Object.DestroyImmediate(result);
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void LegacyControlsCanBeMigratedWithoutDeletingTheirSnapshot()
    {
        var migrated = HyperVocalEffect.MacrosFromLegacy(true,
            .6f, -2f, -4f, .52f, .75f);
        Assert.IsTrue(migrated.enabled);
        Assert.That(migrated.correctionMacro, Is.EqualTo(.6f).Within(.001f));
        Assert.That(migrated.textureMacro, Is.EqualTo(.52f).Within(.001f));
        Assert.That(migrated.spaceMacro, Is.EqualTo(.75f).Within(.001f));
        Assert.That(migrated.voiceMacro, Is.LessThan(.5f));
        Assert.That(migrated.tuneStrength, Is.GreaterThan(.6f));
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
        Assert.AreEqual(0f, HyperVocalEffect.ChaosContribution(
            HyperVocalEffect.DefaultTextureMacro, 30f));
        Assert.AreEqual(0f,
            HyperVocalEffect.ChaosContribution(.65f, 30f));
        Assert.That(HyperVocalEffect.ChaosContribution(.7f, 30f),
            Is.EqualTo(30f * (.05f / .35f)).Within(.001f));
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
