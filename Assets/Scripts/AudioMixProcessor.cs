using System;
using System.Collections.Generic;
using UnityEngine;

public static class AudioMixProcessor
{
    // Keep the lead vocal clearly in front of the instrumental. These gains
    // are applied before saturation and peak normalization, so the balance is
    // preserved in the exported master rather than only in the live preview.
    private const float BeatInputGain = .50f;
    private const float VocalInputGain = .90f;

    public static AudioClip Render(IReadOnlyList<MusicFileData> files,
        MixAnalysisResult analysis, int variationSeed,
        bool hyperVocalEnabled = false, float hyperVocalAmount = .5f,
        IReadOnlyList<float> inputVolumeGains = null,
        float hyperTune = HyperVocalEffect.DefaultTune,
        float hyperVoice = HyperVocalEffect.DefaultChild,
        float hyperCrush = HyperVocalEffect.DefaultCrush,
        float hyperWidth = HyperVocalEffect.DefaultWidth,
        IReadOnlyList<float> inputTempoBpms = null,
        float? hyperPitchSemitones = null,
        float? hyperFormantSemitones = null,
        float? correctionMacro = null, float? textureMacro = null,
        float? spaceMacro = null, float? voiceMacro = null,
        int psychedelicFxLevel = 0)
    {
        if (files == null || files.Count < 1 || analysis == null)
            return null;

        var sampleRate = 0;
        var channels = 1;
        var duration = 0f;
        var hasVocalTrack = false;
        var tempoRatios = new float[files.Count];
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            var clip = file?.clip;
            if (clip == null) continue;
            var requestedBpm = inputTempoBpms != null &&
                               index < inputTempoBpms.Count
                ? inputTempoBpms[index] : 0f;
            tempoRatios[index] = (file.type == MusicFileType.Beat ||
                                  file.type == MusicFileType.Vocal) &&
                                 file.bpm > 0f && requestedBpm > 0f
                ? Mathf.Clamp(requestedBpm / file.bpm, .25f, 4f)
                : 1f;
            sampleRate = Mathf.Max(sampleRate, clip.frequency);
            channels = Mathf.Max(channels, Mathf.Min(2, clip.channels));
            hasVocalTrack |= file.type == MusicFileType.Vocal ||
                             file.type == MusicFileType.Adlib;
            duration = Mathf.Max(duration,
                clip.length / Mathf.Max(.01f, tempoRatios[index]));
        }
        if (sampleRate <= 0 || duration <= 0f) return null;

        // Space is built from a centered dry vocal plus different L/R shadow
        // delays. Even an otherwise all-mono session therefore needs a stereo
        // master when the macro is raised.
        if (hyperVocalEnabled && hasVocalTrack &&
            spaceMacro.GetValueOrDefault() > .001f)
            channels = 2;

        duration = Mathf.Min(60f, duration);
        var frameCount = Mathf.Max(1, Mathf.CeilToInt(duration * sampleRate));
        var output = new float[frameCount * channels];
        var sourceSamples = new float[files.Count][];
        var songKey = "";
        for (var keyIndex = 0; keyIndex < files.Count; keyIndex++)
            if (!string.IsNullOrWhiteSpace(files[keyIndex]?.key))
            {
                songKey = files[keyIndex].key;
                break;
            }
        for (var index = 0; index < files.Count; index++)
        {
            var clip = files[index]?.clip;
            if (clip == null) return null;
            if (clip.loadState == AudioDataLoadState.Unloaded &&
                !clip.LoadAudioData())
                return null;
            if (clip.loadState != AudioDataLoadState.Loaded)
                return null;
            sourceSamples[index] = new float[clip.samples * clip.channels];
            if (!clip.GetData(sourceSamples[index], 0))
                return null;
            // The approved CleanChild core is intentionally unmasked. Do not
            // run the legacy denoiser before Hyper Vocal; it changes the same
            // harmonics Signalsmith uses for pitch/formant processing.
            if (NeedsLegacyMicrophoneCleanup(files[index]) &&
                !hyperVocalEnabled)
                MicrophoneNoiseReducer.Process(sourceSamples[index],
                    clip.channels, clip.frequency);
            if (hyperVocalEnabled &&
                (files[index].type == MusicFileType.Vocal ||
                 files[index].type == MusicFileType.Adlib))
            {
                var hyper = new HyperVocalEffect(clip.frequency, clip.channels,
                    sourceSamples[index].Length);
                if (correctionMacro.HasValue && textureMacro.HasValue &&
                    spaceMacro.HasValue)
                    hyper.SetMacroControls(correctionMacro.Value,
                        textureMacro.Value, spaceMacro.Value,
                        voiceMacro.GetValueOrDefault(
                            HyperVocalEffect.DefaultVoiceMacro));
                else if (hyperPitchSemitones.HasValue &&
                    hyperFormantSemitones.HasValue)
                    hyper.SetVoiceControls(hyperTune,
                        hyperPitchSemitones.Value,
                        hyperFormantSemitones.Value, hyperCrush,
                        hyperWidth);
                else
                    hyper.SetControls(hyperTune, hyperVoice, hyperCrush,
                        hyperWidth);
                hyper.SetTuning(songKey);
                hyper.SetPitchAnalysis(VocalPitchAnalyzer.Analyze(
                    sourceSamples[index], clip.channels, clip.frequency,
                    new VocalAnalysisSettings
                    {
                        detectionThreshold = .012f,
                        pitchFrameSizeSamples = 2048,
                        pitchHopSizeSamples = 256,
                        pitchSamplesPerRegion = 16,
                        maximumPitchPointsPerRegion = 4096,
                        minimumPitchConfidence = .68f,
                        yinThreshold = .18f,
                        minPitchHz = 70f,
                        maxPitchHz = 800f
                    }));
                hyper.Reset();
                hyper.ProcessAudio(sourceSamples[index]);
            }
            if (psychedelicFxLevel > 0)
                PsychedelicFxProcessor.ApplyStemBed(sourceSamples[index],
                    clip.channels, clip.frequency, files[index].type,
                    psychedelicFxLevel, variationSeed ^ index * 3571);
        }

        var random = new System.Random(variationSeed);
        var pitches = new float[files.Count];
        var pans = new float[files.Count];
        var gains = new float[files.Count];
        var hyperDoublerLow = new float[files.Count * channels];
        var hyperParameters = correctionMacro.HasValue &&
                              textureMacro.HasValue && spaceMacro.HasValue
            ? HyperVocalEffect.Parameters.ForMacros(correctionMacro.Value,
                textureMacro.Value, spaceMacro.Value,
                voiceMacro.GetValueOrDefault(
                    HyperVocalEffect.DefaultVoiceMacro))
            : hyperPitchSemitones.HasValue &&
                              hyperFormantSemitones.HasValue
            ? HyperVocalEffect.Parameters.ForVoiceControls(hyperTune,
                hyperPitchSemitones.Value, hyperFormantSemitones.Value,
                hyperCrush, hyperWidth)
            : HyperVocalEffect.Parameters.ForControls(hyperTune, hyperVoice,
                hyperCrush, hyperWidth);
        for (var index = 0; index < files.Count; index++)
        {
            var anchor = index == analysis.anchorIndex;
            var protectedHyperVocal = hyperVocalEnabled &&
                (files[index]?.type == MusicFileType.Vocal ||
                 files[index]?.type == MusicFileType.Adlib);
            pitches[index] = anchor || protectedHyperVocal ||
                             files[index]?.preserveRenderPitch == true
                ? 1f : VariationPitch(analysis, random);
            pans[index] = anchor || analysis.archetype == MixArchetype.Clean
                ? 0f : Mathf.Lerp(-.72f, .72f, (float)random.NextDouble());
            var playerGain = inputVolumeGains != null &&
                             index < inputVolumeGains.Count
                ? Mathf.Clamp(inputVolumeGains[index], 0f, 1.5f) : 1f;
            gains[index] = InputGain(files[index], analysis, index) * playerGain;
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

                var sourceTime = time * pitches[fileIndex] *
                                 tempoRatios[fileIndex];
                var protectedHyperVocal = hyperVocalEnabled &&
                    (file.type == MusicFileType.Vocal ||
                     file.type == MusicFileType.Adlib);
                if (hasStutter && !protectedHyperVocal &&
                    fileIndex != analysis.anchorIndex)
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
                    // Mono vocals cannot create L/R width inside their source
                    // buffer. Build the two HP-filtered micro-delay voices on
                    // the stereo mix bus while retaining one centered lead.
                    if (hyperVocalEnabled && channels > 1 && clip.channels == 1 &&
                        (file.type == MusicFileType.Vocal ||
                         file.type == MusicFileType.Adlib) &&
                        hyperParameters.doublerWet > 0f)
                    {
                        var widthAmount = Mathf.Clamp01(
                            hyperParameters.doublerWet / .12f);
                        var baseDelay = channel == 0 ? .011d : .023d;
                        var phase = time * .42d * Math.PI * 2d +
                                    (channel == 0 ? 0d : Math.PI);
                        // Sub-millisecond motion is a tiny pitch variation,
                        // giving the side shadows separation without moving
                        // the dry lead away from the center.
                        var delaySeconds = baseDelay + Math.Sin(phase) *
                            .00075d * widthAmount;
                        var delayed = SampleAt(clip, samples,
                            sourceTime - delaySeconds, channel);
                        var stateIndex = fileIndex * channels + channel;
                        var coefficient = 1f - Mathf.Exp(-2f * Mathf.PI *
                            250f / sampleRate);
                        hyperDoublerLow[stateIndex] += (delayed -
                            hyperDoublerLow[stateIndex]) * coefficient;
                        // SPACE=100% adds a clearly audible but subordinate
                        // (-8 dB) filtered shadow per side. Unequal delays and
                        // opposite modulation create width while the dry lead
                        // remains unchanged and dominant in the center.
                        var copyGain = .40f * widthAmount;
                        value += (delayed - hyperDoublerLow[stateIndex]) *
                                 copyGain;
                    }
                    var panGain = channels == 1 ? 1f : channel == 0
                        ? 1f - Mathf.Max(0f, pans[fileIndex])
                        : 1f + Mathf.Min(0f, pans[fileIndex]);
                    output[frame * channels + channel] +=
                        value * gains[fileIndex] * panGain;
                }
            }
        }

        ApplyRecipe(output, channels, sampleRate, analysis);
        Normalize(output, analysis.archetype == MixArchetype.Clean ? .90f : .94f,
            files.Count > 1 ? 3f : 0f);
        var result = AudioClip.Create(analysis.fileName, frameCount, channels,
            sampleRate, false);
        return result.SetData(output, 0) ? result : null;
    }

    private static bool NeedsLegacyMicrophoneCleanup(MusicFileData file)
    {
        if (file == null || file.type != MusicFileType.Vocal) return false;
        var cleaned = file.tags != null && file.tags.Exists(tag =>
            string.Equals(tag, "noise-cleaned-v2",
                StringComparison.OrdinalIgnoreCase));
        if (cleaned) return false;
        var taggedMicrophone = file.tags != null && file.tags.Exists(tag =>
            string.Equals(tag, "microphone",
                StringComparison.OrdinalIgnoreCase));
        return taggedMicrophone || !string.IsNullOrEmpty(file.id) &&
            file.id.StartsWith("vocal_", StringComparison.OrdinalIgnoreCase);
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

    public static float InputGain(MusicFileData file, MixAnalysisResult analysis,
        int index)
    {
        var influence = analysis.inputInfluences.Count > index
            ? analysis.inputInfluences[index] : 1f;
        // Genetics controls creative inheritance, but it must not make the
        // centered lead effectively disappear from the audio mix.
        if (file?.type == MusicFileType.Vocal)
            influence = Mathf.Clamp(influence, .8f, 1.5f);
        return BaseGain(file?.type ?? MusicFileType.Sample) * influence;
    }

    public static AudioClip InsertOneShot(AudioClip mix, AudioClip effect,
        float startSeconds, float gain = .72f)
    {
        if (mix == null || effect == null) return mix;
        if (mix.loadState == AudioDataLoadState.Unloaded && !mix.LoadAudioData())
            return mix;
        if (effect.loadState == AudioDataLoadState.Unloaded &&
            !effect.LoadAudioData()) return mix;
        if (mix.loadState != AudioDataLoadState.Loaded ||
            effect.loadState != AudioDataLoadState.Loaded) return mix;

        var channels = Mathf.Max(1, mix.channels);
        var mixSamples = new float[mix.samples * channels];
        if (!mix.GetData(mixSamples, 0)) return mix;
        var effectSamples = new float[effect.samples * effect.channels];
        if (!effect.GetData(effectSamples, 0)) return mix;

        var output = InsertOneShotSamples(mixSamples, channels,
            mix.frequency, effectSamples, effect.channels,
            effect.frequency, startSeconds, gain);
        if (output == null) return mix;
        var outputFrameCount = output.Length / channels;
        var result = AudioClip.Create(mix.name + " + Insert FX",
            outputFrameCount, channels, mix.frequency, false);
        return result.SetData(output, 0) ? result : mix;
    }

    // Pure PCM variant used by animated/offline renderers. Unlike AudioClip,
    // this routine is safe to run on a worker thread, keeping the Unity main
    // thread free to repaint progress animation while long masters are mixed.
    public static float[] InsertOneShotSamples(float[] mixSamples,
        int mixChannels, int mixFrequency, float[] effectSamples,
        int effectChannels, int effectFrequency, float startSeconds,
        float gain = .72f, bool normalize = true)
    {
        if (mixSamples == null || effectSamples == null ||
            mixChannels < 1 || effectChannels < 1 ||
            mixFrequency < 1 || effectFrequency < 1 ||
            mixSamples.Length < mixChannels ||
            effectSamples.Length < effectChannels)
            return null;

        var mixFrameCount = mixSamples.Length / mixChannels;
        var sourceEffectFrames = effectSamples.Length / effectChannels;
        var startFrame = Math.Max(0, Math.Min(mixFrameCount,
            (int)Math.Round(startSeconds * mixFrequency)));
        var effectFrameCount = Math.Max(1, (int)Math.Ceiling(
            sourceEffectFrames / (double)effectFrequency * mixFrequency));
        // An insert effect is a layer on the existing timeline, not a splice.
        // Keep the beat/vocal frames in place while the one-shot plays, and
        // only extend the master when the effect has a tail past its end.
        var outputFrameCount = Math.Max(mixFrameCount,
            startFrame + effectFrameCount);
        var output = new float[outputFrameCount * mixChannels];
        for (var frame = 0; frame < outputFrameCount; frame++)
        {
            var insideEffect = frame >= startFrame &&
                               frame < startFrame + effectFrameCount;
            for (var channel = 0; channel < mixChannels; channel++)
            {
                var value = frame < mixFrameCount
                    ? mixSamples[frame * mixChannels + channel] : 0f;
                if (insideEffect)
                {
                    var effectTime = (frame - startFrame) /
                                     (double)mixFrequency;
                    value += SampleAtPcm(
                        effectSamples, effectChannels, effectFrequency,
                        sourceEffectFrames, effectTime, channel) * gain;
                }
                output[frame * mixChannels + channel] = value;
            }
        }
        if (normalize) Normalize(output, .94f);
        return output;
    }

    public static void NormalizeOneShotMix(float[] samples)
    {
        if (samples == null || samples.Length == 0) return;
        Normalize(samples, .94f);
    }

    private static float SampleAtPcm(float[] samples, int channels,
        int frequency, int frameCount, double time, int outputChannel)
    {
        if (time < 0d || time >= frameCount / (double)frequency) return 0f;
        var position = time * frequency;
        var firstFrame = Math.Min((int)position, frameCount - 1);
        var secondFrame = Math.Min(firstFrame + 1, frameCount - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = channels == 1 ? 0 : outputChannel % channels;
        var first = samples[firstFrame * channels + sourceChannel];
        var second = samples[secondFrame * channels + sourceChannel];
        return first + (second - first) * blend;
    }

    private static float BaseGain(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.Beat: return BeatInputGain;
            case MusicFileType.Vocal: return VocalInputGain;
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
        var ownsVocalTexture = analysis.effects.Contains("HYPER VOCAL");
        if (!ownsVocalTexture)
        {
            var aggressive = MixGeneticsSystem.Dominance(analysis.genes,
                "aggressive", "distortion");
            var drive = analysis.archetype == MixArchetype.Clean
                ? 1.05f : analysis.archetype == MixArchetype.Internet
                    ? 1.15f : 2.35f;
            drive += aggressive / 100f * 2.4f;
            var crush = analysis.effects.Contains("BITCRUSH") ? 48f : 0f;
            for (var index = 0; index < samples.Length; index++)
            {
                var value = (float)Math.Tanh(samples[index] * drive);
                if (crush > 0f)
                {
                    var crushed = Mathf.Round(value * crush) / crush;
                    value = Mathf.Lerp(value, crushed, .12f);
                }
                samples[index] = value;
            }
        }

        var bass = MixGeneticsSystem.Dominance(analysis.genes, "808");
        if (bass >= 8f)
            ApplyLowEndInheritance(samples, channels, bass);

        // Hyper Vocal owns vocal texture and space. Do not add another
        // full-mix echo after deliberately preserving its clean pitch lift.
        if (analysis.archetype == MixArchetype.Clean ||
            ownsVocalTexture) return;
        var delayFrames = Mathf.RoundToInt(sampleRate *
            (analysis.archetype == MixArchetype.Internet ? .075f : .19f));
        var delaySamples = delayFrames * channels;
        var feedback = analysis.archetype == MixArchetype.Internet ? .06f : .23f;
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

    private static void Normalize(float[] samples, float ceiling,
        float maximumBoostDb = 0f)
    {
        var peak = .0001f;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        var requiredGain = ceiling / peak;
        var maximumBoost = Mathf.Pow(10f, Mathf.Max(0f, maximumBoostDb) / 20f);
        var gain = Mathf.Min(requiredGain, maximumBoost);
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Clamp(samples[index] * gain, -ceiling, ceiling);
    }
}
