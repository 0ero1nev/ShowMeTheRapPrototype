using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

[Serializable]
public sealed class OIIAVocalizerSettings
{
    public float globalPitchOffsetSemitones = -5f;
    public float melodyFollowAmount = 2f;
    public float melodyReadability = .65f;
    public bool slowPhonemeSwitch = true;
    public bool phraseBasedRendering = true;
    public bool useSourceAmplitudeEnvelope = true;
    public float minimumOnsetIntervalSeconds = .12f;
    public float maximumSyllableDurationSeconds = .60f;
    public float continuationValleyThreshold = .82f;
    public bool splitSustainTails = true;
    public bool fixedPitchArticulationDebug;
    public float minimumPhonemeHoldSeconds = .22f;
    public float maximumPhonemeHoldSeconds = .60f;
    public float minimumPitchShiftSemitones = -18f;
    public float maximumPitchShiftSemitones = 18f;
    public float minimumPlaybackRatio = .5f;
    public float maximumPlaybackRatio = 2f;
    public float minimumPlaybackDurationSeconds = .08f;
    public float maximumPlaybackDurationSeconds = .30f;
    public float phonemeOverlapSeconds = .025f;
    public float protectedAttackSeconds = .035f;
    public float oOriginalReleaseSeconds = .05f;
    public float iOriginalReleaseSeconds = .08f;
    public float aOriginalReleaseSeconds = .08f;
    public float attackBodyCrossfadeSeconds = .015f;
    public float bodyReleaseCrossfadeSeconds = .022f;
    public float minimumTimeStretchRatio = .8f;
    public float maximumTimeStretchRatio = 2.5f;
    public float stablePitchEdgeTrimSeconds = .025f;
    public float attackFadeSeconds = .015f;
    public float releaseSeconds = .04f;
    public float outputGain = 1f;
    public float tailPitchStartRatio = .65f;
    public float tailPitchOffsetClampSemitones = 3f;
    public float pitchCurveFollowAmount = .25f;
    public float pitchCurveOffsetClampSemitones = 2f;
    public int pitchCurveMedianWindow = 5;
    public float pitchCurveSmoothingSeconds = .14f;
    public float pitchCurveIgnoreAttackSeconds = .04f;
    public float pitchCurveIgnoreReleaseSeconds = .03f;
    public float maxPitchChangeSemitonesPerSecond = 8f;
    public bool singlePhonemeMelodyDebug;
}

/// <summary>
/// Separate OIIA meme-vocal renderer. It shares only Vocal region timing and
/// the offline pitch-estimator output with Cat Vocalizer; Cat rendering is not
/// routed through or altered by this class.
/// </summary>
public static class OIIAVocalizerProcessor
{
    private const float PitchCurveSampleSeconds = .04f;
    private const int PhonemeCount = 3;
    private static readonly string[] PhonemeNames = { "O", "I", "A" };
    private static readonly int[] PhonemeSequence = { 0, 1, 1, 2 };

    public static AudioClip CreatePitchStepsDebug(AudioClip o,
        OIIAVocalizerSettings sourceSettings = null)
    {
        float[] source;
        if (!ReadClip(o, out source)) return null;
        var settings = Sanitize(sourceSettings);
        var rate = o.frequency;
        var channels = o.channels;
        var segmentFrames = Mathf.RoundToInt(.4f * rate);
        var silenceFrames = Mathf.RoundToInt(.1f * rate);
        var totalFrames = segmentFrames * 3 + silenceFrames * 2;
        var output = new float[totalFrames * channels];
        var shifts = new[] { -6f, 0f, 6f };
        for (var index = 0; index < shifts.Length; index++)
        {
            float actual;
            float stretch;
            var rendered = RenderEventAudio(channels, rate, .4f, .25f,
                source, channels, rate, shifts[index], 0f, true, 0, null,
                ReleaseSecondsForPhoneme(settings, 0), null, 0f, 0f, settings,
                out actual, out stretch);
            if (rendered == null) continue;
            var start = index * (segmentFrames + silenceFrames);
            var count = Mathf.Min(rendered.Length / channels,
                segmentFrames);
            Array.Copy(rendered, 0, output, start * channels,
                count * channels);
            Debug.Log(string.Format(
                "OIIA Pitch Step {0:+0;-0;0} semitones: duration={1:0}ms, " +
                "measured={2:0.00}Hz", shifts[index], actual * 1000f,
                MeasureOutputPitch(rendered, channels, rate)));
        }
        var clip = AudioClip.Create("oiia_pitch_steps_debug", totalFrames,
            channels, rate, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip CreateNormalizedPhonemesDebug(AudioClip o,
        AudioClip ii, AudioClip a,
        OIIAVocalizerSettings sourceSettings = null)
    {
        var clips = new[] { o, ii, a };
        var samples = new float[PhonemeCount][];
        var basePitches = new float[PhonemeCount];
        for (var index = 0; index < PhonemeCount; index++)
        {
            if (!ReadClip(clips[index], out samples[index])) return null;
            basePitches[index] = DetectBasePitch(clips[index], .025f);
            if (basePitches[index] <= 0f) return null;
        }

        var commonRoot = Median(basePitches);
        var settings = Sanitize(sourceSettings);
        var rate = o.frequency;
        var channels = o.channels;
        var segmentFrames = Mathf.RoundToInt(.4f * rate);
        var silenceFrames = Mathf.RoundToInt(.1f * rate);
        var totalFrames = segmentFrames * PhonemeCount +
                          silenceFrames * (PhonemeCount - 1);
        var output = new float[totalFrames * channels];
        for (var index = 0; index < PhonemeCount; index++)
        {
            var normalization = 12f * Mathf.Log(
                commonRoot / basePitches[index], 2f);
            float actual;
            float stretch;
            var rendered = RenderEventAudio(channels, rate, .4f, .25f,
                samples[index], clips[index].channels,
                clips[index].frequency, normalization, 0f, true, 0,
                null, ReleaseSecondsForPhoneme(settings, index), null,
                0f, 0f, settings,
                out actual, out stretch);
            if (rendered == null) return null;
            var start = index * (segmentFrames + silenceFrames);
            var count = Mathf.Min(rendered.Length / channels,
                segmentFrames);
            Array.Copy(rendered, 0, output, start * channels,
                count * channels);
            Debug.Log(string.Format(
                "Normalized {0}: base={1:0.00}Hz, common={2:0.00}Hz, " +
                "shift={3:+0.00;-0.00;0.00}, measured={4:0.00}Hz",
                PhonemeNames[index], basePitches[index], commonRoot,
                normalization, MeasureOutputPitch(rendered, channels,
                    rate)));
        }

        LogBasePitches(basePitches, commonRoot);
        var clip = AudioClip.Create("oiia_normalized_phonemes_debug",
            totalFrames, channels, rate, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip CreateOriginalReleaseDebug(AudioClip o,
        AudioClip ii, AudioClip a,
        OIIAVocalizerSettings sourceSettings = null)
    {
        var clips = new[] { o, ii, a };
        var samples = new float[PhonemeCount][];
        var basePitches = new float[PhonemeCount];
        for (var index = 0; index < PhonemeCount; index++)
        {
            if (!ReadClip(clips[index], out samples[index])) return null;
            basePitches[index] = DetectBasePitch(clips[index], .025f);
            if (basePitches[index] <= 0f) return null;
        }

        var settings = Sanitize(sourceSettings);
        var commonRoot = Median(basePitches);
        var rate = o.frequency;
        var channels = o.channels;
        const float segmentSeconds = .35f;
        const float silenceSeconds = .08f;
        var segmentFrames = Mathf.RoundToInt(segmentSeconds * rate);
        var silenceFrames = Mathf.RoundToInt(silenceSeconds * rate);
        var totalFrames = segmentFrames * PhonemeSequence.Length +
                          silenceFrames * (PhonemeSequence.Length - 1);
        var output = new float[totalFrames * channels];
        for (var index = 0; index < PhonemeSequence.Length; index++)
        {
            var phoneme = PhonemeSequence[index];
            var shift = 12f * Mathf.Log(
                commonRoot / basePitches[phoneme], 2f) +
                        settings.globalPitchOffsetSemitones;
            float actual;
            float stretch;
            var rendered = RenderEventAudio(channels, rate, segmentSeconds,
                .25f, samples[phoneme], clips[phoneme].channels,
                clips[phoneme].frequency, shift, 0f, true, 0, null,
                ReleaseSecondsForPhoneme(settings, phoneme), null,
                0f, 0f, settings,
                out actual, out stretch);
            if (rendered == null) return null;
            var start = index * (segmentFrames + silenceFrames);
            var copyFrames = Mathf.Min(segmentFrames,
                rendered.Length / channels);
            Array.Copy(rendered, 0, output, start * channels,
                copyFrames * channels);
            Debug.Log(string.Format(
                "OIIA Original Release Debug {0}: phoneme={1}, " +
                "duration={2:0}ms, protectedRelease={3:0}ms, " +
                "stretch={4:0.00}x", index, PhonemeNames[phoneme],
                actual * 1000f,
                ReleaseSecondsForPhoneme(settings, phoneme) * 1000f,
                stretch));
        }

        var clip = AudioClip.Create("oiia_original_release_debug",
            totalFrames, channels, rate, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip CreateOriginalEnvelopeDebug(AudioClip vocal,
        VocalAnalysisSettings analysisSettings = null,
        OIIAVocalizerSettings sourceSettings = null)
    {
        if (vocal == null) return null;
        float[] source;
        if (!ReadClip(vocal, out source)) return null;
        var settings = Sanitize(sourceSettings);
        var timing = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        if (timing == null || !timing.sourceReadable) return null;
        var estimator = AudioPitchEstimatorForUnityOffline.Analyze(vocal);
        var stable = StableRegions(timing, estimator,
            settings.stablePitchEdgeTrimSeconds);
        var syllables = BuildPhraseBasedSyllables(stable, settings);
        var output = new float[source.Length];
        var medianMidi = MedianRegionMidi(syllables, 69f);
        var frequency = 440f * Mathf.Pow(2f, (medianMidi - 69f) / 12f);
        var phase = 0d;
        var phaseStep = Math.PI * 2d * frequency / vocal.frequency;
        foreach (var region in syllables.regions)
        {
            var envelope = BuildSourceAmplitudeEnvelope(source, vocal.channels,
                vocal.frequency, region, region.duration);
            var start = Mathf.Clamp(Mathf.RoundToInt(region.startTime *
                vocal.frequency), 0, vocal.samples);
            var attack = Mathf.Max(1, Mathf.RoundToInt(.015f *
                vocal.frequency));
            var release = Mathf.Max(1, Mathf.RoundToInt(.02f *
                vocal.frequency));
            for (var frame = 0; frame < envelope.Length &&
                 start + frame < vocal.samples; frame++)
            {
                var fadeIn = Mathf.Clamp01(frame / (float)attack);
                var fadeOut = Mathf.Clamp01((envelope.Length - 1 - frame) /
                                             (float)release);
                var value = (float)Math.Sin(phase) * envelope[frame] * .35f *
                            Mathf.SmoothStep(0f, 1f, fadeIn) *
                            Mathf.SmoothStep(0f, 1f, fadeOut);
                phase += phaseStep;
                for (var channel = 0; channel < vocal.channels; channel++)
                    output[(start + frame) * vocal.channels + channel] = value;
            }
        }
        var clip = AudioClip.Create("oiia_original_envelope_debug",
            vocal.samples, vocal.channels, vocal.frequency, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip CreateOriginalEnvelopeClicksDebug(AudioClip vocal,
        VocalAnalysisSettings analysisSettings = null,
        OIIAVocalizerSettings sourceSettings = null)
    {
        if (vocal == null) return null;
        var settings = Sanitize(sourceSettings);
        var timing = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        if (timing == null || !timing.sourceReadable) return null;
        var estimator = AudioPitchEstimatorForUnityOffline.Analyze(vocal);
        var stable = StableRegions(timing, estimator,
            settings.stablePitchEdgeTrimSeconds);
        var syllables = BuildPhraseBasedSyllables(stable, settings);
        var output = new float[vocal.samples * vocal.channels];
        var clickFrames = Mathf.Max(1, Mathf.RoundToInt(.009f *
            vocal.frequency));
        foreach (var syllable in syllables.regions)
        {
            var start = Mathf.Clamp(Mathf.RoundToInt(syllable.startTime *
                vocal.frequency), 0, vocal.samples - 1);
            for (var frame = 0; frame < clickFrames &&
                 start + frame < vocal.samples; frame++)
            {
                var decay = Mathf.Pow(1f - frame / (float)clickFrames, 2f);
                var click = Mathf.Sin(2f * Mathf.PI * 1800f * frame /
                                      vocal.frequency) * decay * .7f;
                for (var channel = 0; channel < vocal.channels; channel++)
                    output[(start + frame) * vocal.channels + channel] = click;
            }
        }
        var clip = AudioClip.Create("oiia_original_envelope_clicks",
            vocal.samples, vocal.channels, vocal.frequency, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip CreateContinuousODebug(AudioClip vocal,
        AudioClip o, VocalAnalysisSettings analysisSettings,
        OIIAVocalizerSettings sourceSettings, bool useOriginalPitch,
        bool useOriginalEnvelope, bool useSoftArticulation,
        out string stateDebugCsv)
    {
        stateDebugCsv = "";
        if (vocal == null || o == null) return null;
        float[] vocalSamples;
        float[] oSamples;
        if (!ReadClip(vocal, out vocalSamples) ||
            !ReadClip(o, out oSamples)) return null;
        var settings = Sanitize(sourceSettings);
        var timing = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        if (timing == null || !timing.sourceReadable) return null;
        var estimator = AudioPitchEstimatorForUnityOffline.Analyze(vocal);
        var stable = StableRegions(timing, estimator,
            settings.stablePitchEdgeTrimSeconds);
        var syllables = BuildPhraseBasedSyllables(stable, settings);
        var phrases = BuildContinuousPhrases(syllables);
        float detectedPeak;
        float confidence;
        int divider;
        var rootF0 = DetectRootPitch(o, settings.stablePitchEdgeTrimSeconds,
            out detectedPeak, out confidence, out divider);
        if (rootF0 <= 0f) return null;
        var medianMidi = MedianRegionMidi(stable, 69f);
        var globalMedianF0 = 440f * Mathf.Pow(2f,
            (medianMidi - 69f) / 12f);
        var output = new float[vocal.samples * vocal.channels];
        var log = new StringBuilder();
        log.AppendLine("time,phraseIndex,activeVoiceId," +
            "sourcePlaybackPosition,sourceRestarted,inputF0,smoothedF0," +
            "renderPitchRatio,inputAmplitude,renderGain," +
            "articulationModulation");
        foreach (var phrase in phrases)
        {
            var duration = phrase.endTime - phrase.startTime;
            List<PitchPoint> pitchEnvelope;
            List<ContinuousPitchSample> pitchSamples;
            BuildContinuousPitchTrajectory(phrase, rootF0, globalMedianF0,
                settings.globalPitchOffsetSemitones, useOriginalPitch,
                out pitchEnvelope, out pitchSamples);
            float loopStartSeconds;
            float loopDurationSeconds;
            var shifted = BuildLoopedCarrier(oSamples, o.channels,
                o.frequency, vocal.channels, vocal.frequency, duration,
                rootF0, pitchEnvelope, out loopStartSeconds,
                out loopDurationSeconds);
            if (shifted == null) continue;
            var phraseRegion = new VocalRegion
            {
                startTime = phrase.startTime,
                duration = duration
            };
            var amplitude = useOriginalEnvelope
                ? BuildSourceAmplitudeEnvelope(vocalSamples, vocal.channels,
                    vocal.frequency, phraseRegion, duration)
                : Enumerable.Repeat(1f, Mathf.Max(1,
                    Mathf.RoundToInt(duration * vocal.frequency))).ToArray();
            var carrierEnvelope = BuildNormalizedCarrierEnvelope(shifted,
                vocal.channels, vocal.frequency);
            var frames = Mathf.Min(amplitude.Length,
                shifted.Length / vocal.channels);
            var attackFrames = Mathf.Max(1, Mathf.RoundToInt(.015f *
                vocal.frequency));
            var releaseFrames = Mathf.Max(1, Mathf.RoundToInt(.03f *
                vocal.frequency));
            var startFrame = Mathf.RoundToInt(phrase.startTime *
                vocal.frequency);
            for (var frame = 0; frame < frames &&
                 startFrame + frame < vocal.samples; frame++)
            {
                var localTime = frame / (float)vocal.frequency;
                var phraseFade = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(frame / (float)attackFrames)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                        (frames - 1 - frame) / (float)releaseFrames));
                var articulation = useSoftArticulation
                    ? SoftArticulationAt(phrase, localTime) : 1f;
                var carrierGain = frame < carrierEnvelope.Length
                    ? carrierEnvelope[frame] : 1f;
                var envelopeCorrection = useOriginalEnvelope
                    ? Mathf.Clamp(amplitude[frame] /
                        Mathf.Max(.08f, carrierGain), .25f, 4f) : 1f;
                var renderGain = phraseFade * articulation *
                                 envelopeCorrection * .8f;
                for (var channel = 0; channel < vocal.channels; channel++)
                    output[(startFrame + frame) * vocal.channels + channel] +=
                        shifted[frame * vocal.channels + channel] * renderGain;
            }
            AppendContinuousVoiceState(log, phrase, pitchSamples, amplitude,
                useSoftArticulation, loopStartSeconds, loopDurationSeconds,
                vocal.frequency);
        }
        ApplyPerceptualPitchBalance(output, vocal.channels, vocal.frequency);
        stateDebugCsv = log.ToString();
        var clip = AudioClip.Create("oiia_continuous_o", vocal.samples,
            vocal.channels, vocal.frequency, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    public static AudioClip[] CreateStableOSourceTests(AudioClip o,
        out string loopMetadataCsv, out string stabilityCsv,
        out string stabilitySummary, out string periodDebugCsv)
    {
        loopMetadataCsv = "";
        stabilityCsv = "";
        stabilitySummary = "";
        periodDebugCsv = "";
        float[] source;
        if (o == null || !ReadClip(o, out source)) return null;
        float detectedPeak;
        float confidence;
        int divider;
        var rootF0 = DetectRootPitch(o, .025f, out detectedPeak,
            out confidence, out divider);
        if (rootF0 <= 0f) return null;
        var region = FindStableOLoopRegion(source, o.channels, o.frequency,
            rootF0);
        if (region == null) return null;
        var loopRootF0 = region.detectedLoopRootF0 > 0f
            ? region.detectedLoopRootF0 : rootF0;
        const float duration = 5f;
        var raw = BuildRawStableRegionTest(source, o.channels, o.frequency,
            region, duration);
        // Natural-pitch loop uses one phase-aligned root cycle. This keeps the
        // source unshifted while removing the source clip's 125 ms w->o glide.
        var naturalLoop = RenderCycleSynchronousVowel(source, o.channels,
            o.frequency, region, loopRootF0, loopRootF0, duration, false);
        var fixed150 = RenderCycleSynchronousVowel(source, o.channels,
            o.frequency, region, loopRootF0, 150f, duration, false);
        var fixed120 = RenderCycleSynchronousVowel(source, o.channels,
            o.frequency, region, loopRootF0, 120f, duration, false);
        var cycle150 = RenderCycleSynchronousVowel(source, o.channels,
            o.frequency, region, loopRootF0, 150f, duration, true);
        var buffers = new[] { raw, naturalLoop, fixed150, fixed120, cycle150 };
        var names = new[]
        {
            "test_O_raw_stable_region", "test_O_loop_no_pitchshift",
            "test_O_loop_fixed_150hz_v2",
            "test_O_loop_fixed_120hz_v2",
            "test_O_cycle_synchronous_150hz_v2"
        };
        var clips = new AudioClip[buffers.Length];
        for (var index = 0; index < buffers.Length; index++)
        {
            clips[index] = AudioClip.Create(names[index],
                Mathf.RoundToInt(duration * o.frequency), o.channels,
                o.frequency, false);
            if (clips[index].SetData(buffers[index], 0)) continue;
            foreach (var clip in clips) if (clip != null) Destroy(clip);
            return null;
        }
        loopMetadataCsv = BuildStableLoopMetadata(region, rootF0,
            detectedPeak, confidence, divider, o.frequency, o.length);
        var csv = new StringBuilder();
        csv.AppendLine("testName,time,measuredF0,f0DeviationCents," +
                       "rmsDb,spectralCentroid,spectralFlux");
        var summary = new StringBuilder();
        summary.AppendLine("testName,targetF0,f0StdCents,rmsStdDb," +
                           "spectralCentroidStd,slowModulationHz," +
                           "slowModulationCorrelation");
        AppendSustainStability(csv, summary, names[1], naturalLoop,
            o.channels, o.frequency, loopRootF0);
        AppendSustainStability(csv, summary, names[2], fixed150,
            o.channels, o.frequency, 150f);
        AppendSustainStability(csv, summary, names[3], fixed120,
            o.channels, o.frequency, 120f);
        AppendSustainStability(csv, summary, names[4], cycle150,
            o.channels, o.frequency, 150f);
        stabilityCsv = csv.ToString();
        stabilitySummary = summary.ToString();
        periodDebugCsv = BuildRawPeriodDebug(region, o.frequency,
            new[] { names[2], names[3], names[4] },
            new[] { fixed150, fixed120, cycle150 }, o.channels,
            new[] { 150f, 120f, 150f });
        return clips;
    }

    public static AudioClip CreateContinuousOPitchOnly(AudioClip vocal,
        AudioClip o, VocalAnalysisSettings analysisSettings,
        out string oscillatorDebugCsv)
    {
        oscillatorDebugCsv = "";
        if (vocal == null || o == null) return null;
        float[] oSamples;
        if (!ReadClip(o, out oSamples)) return null;
        var analysis = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        if (analysis == null || !analysis.sourceReadable) return null;
        float detectedPeak;
        float confidence;
        int divider;
        var wholeClipRoot = DetectRootPitch(o, .025f, out detectedPeak,
            out confidence, out divider);
        if (wholeClipRoot <= 0f) return null;
        var stableRegion = FindStableOLoopRegion(oSamples, o.channels,
            o.frequency, wholeClipRoot);
        if (stableRegion == null || stableRegion.detectedLoopRootF0 <= 0f)
            return null;
        const int tableSize = 512;
        var table = BuildAveragePitchCycle(oSamples, o.channels,
            o.frequency, stableRegion, stableRegion.detectedLoopRootF0,
            tableSize, true);
        var output = new float[vocal.samples * vocal.channels];
        var controls = BuildPitchOnlyControls(analysis, vocal.frequency,
            vocal.samples);
        if (controls.Count == 0) return null;
        var csv = new StringBuilder();
        csv.AppendLine("time,pitchTargetHz,actualOscillatorFrequency," +
                       "phaseIncrement,voicedMask,oscillatorPhase," +
                       "phaseReset,detectedLoopRootF0");
        var controlIndex = 0;
        var phase = 0d;
        const float constantGain = .30f;
        for (var frame = 0; frame < vocal.samples; frame++)
        {
            while (controlIndex + 1 < controls.Count &&
                   controls[controlIndex + 1].frame <= frame)
                controlIndex++;
            var current = controls[controlIndex];
            var next = controls[Mathf.Min(controlIndex + 1,
                controls.Count - 1)];
            var blend = next.frame > current.frame
                ? Mathf.InverseLerp(current.frame, next.frame, frame) : 0f;
            var voiced = current.voiced && next.voiced;
            var targetF0 = voiced
                ? Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(20f,
                        current.targetF0)),
                    Mathf.Log(Mathf.Max(20f, next.targetF0)), blend)) : 0f;
            var phaseIncrement = voiced
                ? targetF0 * tableSize / vocal.frequency : 0f;
            if (voiced)
            {
                var first = Mathf.Clamp((int)phase, 0, tableSize - 1);
                var following = (first + 1) % tableSize;
                var phaseBlend = (float)(phase - first);
                for (var channel = 0; channel < vocal.channels; channel++)
                {
                    var sourceChannel = Mathf.Min(channel, o.channels - 1);
                    output[frame * vocal.channels + channel] = Mathf.Lerp(
                        table[first * o.channels + sourceChannel],
                        table[following * o.channels + sourceChannel],
                        phaseBlend) * constantGain;
                }
                phase += phaseIncrement;
                while (phase >= tableSize) phase -= tableSize;
            }
            if (frame != current.frame) continue;
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0:0.000000},{1:0.000},{2:0.000},{3:0.000000}," +
                "{4},{5:0.000000},false,{6:0.000}",
                frame / (float)vocal.frequency,
                current.voiced ? current.targetF0 : 0f,
                current.voiced ? current.targetF0 : 0f,
                current.voiced
                    ? current.targetF0 * tableSize / vocal.frequency : 0f,
                current.voiced ? 1 : 0, phase,
                stableRegion.detectedLoopRootF0));
        }
        oscillatorDebugCsv = csv.ToString();
        var clip = AudioClip.Create("test_O_continuous_vocal_pitch_only",
            vocal.samples, vocal.channels, vocal.frequency, false);
        if (clip.SetData(output, 0)) return clip;
        Destroy(clip);
        return null;
    }

    private sealed class ContinuousPhrase
    {
        public int index;
        public float startTime;
        public float endTime;
        public readonly List<VocalRegion> syllables =
            new List<VocalRegion>();
        public readonly List<VocalPitchPoint> pitchCurve =
            new List<VocalPitchPoint>();
    }

    private sealed class ContinuousPitchSample
    {
        public float time;
        public float inputF0;
        public float smoothedF0;
        public float ratio;
    }

    private sealed class PitchOnlyControl
    {
        public int frame;
        public bool voiced;
        public float targetF0;
    }

    private sealed class StableOLoopRegion
    {
        public int analysisStartFrame;
        public int analysisEndFrame;
        public int loopStartFrame;
        public int loopEndFrame;
        public int crossfadeFrames;
        public float f0StdCents;
        public float rmsStdDb;
        public float spectralCentroidStd;
        public float spectralFlux;
        public float voicedConfidence;
        public float waveformDifference;
        public float slopeDifference;
        public float detectedLoopRootF0;
        public float sourcePeriodSamples;
        public float rootAutocorrelation;
        public float doubledPeriodAutocorrelation;
        public bool shortSourceFallback;
    }

    private static List<PitchOnlyControl> BuildPitchOnlyControls(
        VocalAnalysisResult analysis, int rate, int totalFrames)
    {
        var controls = new List<PitchOnlyControl>();
        var hop = Mathf.Max(1, Mathf.RoundToInt(.0075f * rate));
        for (var frame = 0; frame < totalFrames; frame += hop)
        {
            float targetF0;
            var voiced = SourcePitchAt(analysis, frame / (float)rate,
                out targetF0);
            controls.Add(new PitchOnlyControl
            {
                frame = frame,
                voiced = voiced,
                targetF0 = voiced ? targetF0 : 0f
            });
        }
        if (controls.Count == 0 ||
            controls[controls.Count - 1].frame != totalFrames - 1)
        {
            float targetF0;
            var voiced = SourcePitchAt(analysis,
                (totalFrames - 1) / (float)rate, out targetF0);
            controls.Add(new PitchOnlyControl
            {
                frame = Mathf.Max(0, totalFrames - 1),
                voiced = voiced,
                targetF0 = voiced ? targetF0 : 0f
            });
        }
        return controls;
    }

    private static bool SourcePitchAt(VocalAnalysisResult analysis,
        float time, out float targetF0)
    {
        targetF0 = 0f;
        if (analysis == null) return false;
        VocalRegion selected = null;
        foreach (var region in analysis.regions)
        {
            if (region == null || time < region.startTime ||
                time > region.startTime + region.duration) continue;
            selected = region;
            break;
        }
        if (selected == null || selected.pitchCurve == null ||
            selected.pitchCurve.Count == 0) return false;
        var points = selected.pitchCurve;
        var previousIndex = -1;
        var nextIndex = -1;
        for (var index = 0; index < points.Count; index++)
        {
            if (points[index] == null) continue;
            if (points[index].time <= time) previousIndex = index;
            if (points[index].time < time) continue;
            nextIndex = index;
            break;
        }
        if (previousIndex < 0) previousIndex = nextIndex >= 0
            ? nextIndex : 0;
        if (nextIndex < 0) nextIndex = previousIndex;
        if (previousIndex < 0 || nextIndex < 0 ||
            !PitchPointUsable(points[previousIndex]) ||
            !PitchPointUsable(points[nextIndex])) return false;
        var previous = points[previousIndex];
        var next = points[nextIndex];
        var blend = next.time > previous.time
            ? Mathf.InverseLerp(previous.time, next.time, time) : 0f;
        targetF0 = Mathf.Exp(Mathf.Lerp(
            Mathf.Log(Mathf.Max(20f, previous.detectedPitchHz)),
            Mathf.Log(Mathf.Max(20f, next.detectedPitchHz)), blend));
        return IsFinite(targetF0) && targetF0 > 0f;
    }

    private sealed class EventPlan
    {
        public int index;
        public int phoneme;
        public float startTime;
        public float targetDuration;
        public float actualDuration;
        public float pitchHz;
        public float relativeSemitone;
        public float finalPitchShift;
        public float timeStretchRatio;
        public float measuredOutputPitchHz;
        public float[] audio;
    }

    private sealed class PitchPoint
    {
        public float timeOffset;
        public float pitchHz;
        public float renderPitchHz;
        public float curveOffsetSemitones;
        public float semitoneOffset;
        public float targetOutputPitchHz;
        public bool forceEventBase;
    }

    public static ReplacementEffectResult Process(AudioClip vocal,
        AudioClip o, AudioClip ii, AudioClip a,
        VocalAnalysisSettings analysisSettings = null,
        OIIAVocalizerSettings sourceSettings = null)
    {
        var result = new ReplacementEffectResult();
        if (vocal == null)
        {
            result.failureReason = "TARGET_CLIP_MISSING";
            return result;
        }
        var clips = new[] { o, ii, a };
        var samples = new float[PhonemeCount][];
        for (var index = 0; index < PhonemeCount; index++)
        {
            if (!ReadClip(clips[index], out samples[index]))
            {
                result.failureReason = "OIIA_PHONEME_MISSING_" +
                                       PhonemeNames[index];
                return result;
            }
        }

        var settings = Sanitize(sourceSettings);
        var basePitches = new float[PhonemeCount];
        for (var index = 0; index < PhonemeCount; index++)
        {
            float detectedPeak;
            float confidence;
            int divider;
            basePitches[index] = DetectRootPitch(clips[index],
                settings.stablePitchEdgeTrimSeconds, out detectedPeak,
                out confidence, out divider);
            Debug.Log(string.Format(
                "OIIA Root Calibration: phoneme={0} detectedPeakHz={1:0.000} " +
                "correctedRootF0={2:0.000} harmonicConfidence={3:0.000} " +
                "selectedHarmonicDivider={4}", PhonemeNames[index],
                detectedPeak, basePitches[index], confidence, divider));
            if (basePitches[index] > 0f) continue;
            result.failureReason = "OIIA_BASE_PITCH_UNVOICED_" +
                                   PhonemeNames[index];
            return result;
        }
        var commonRootPitch = Median(basePitches);
        LogBasePitches(basePitches, commonRootPitch);
        MatchPhonemeLoudnessAndBrightness(samples, clips);
        var timing = VocalPitchAnalyzer.Analyze(vocal, analysisSettings);
        if (timing == null || !timing.sourceReadable)
        {
            result.failureReason = "TARGET_CLIP_UNREADABLE";
            return result;
        }
        var estimator = AudioPitchEstimatorForUnityOffline.Analyze(vocal);
        var stable = StableRegions(timing, estimator,
            settings.stablePitchEdgeTrimSeconds);
        if (settings.phraseBasedRendering)
        {
            stable = BuildPhraseBasedSyllables(stable, settings);
            if (settings.splitSustainTails)
                stable = SplitSustainTails(stable);
        }
        result.analysis = stable;

        float[] vocalSamples;
        ReadClip(vocal, out vocalSamples);

        var medianMidi = MedianRegionMidi(stable, 69f);
        var globalMedianF0 = 440f * Mathf.Pow(2f,
            (medianMidi - 69f) / 12f);
        var globalShiftedMedianF0 = globalMedianF0 * Mathf.Pow(2f,
            settings.globalPitchOffsetSemitones / 12f);
        var output = new float[vocal.samples * vocal.channels];
        var plans = new List<EventPlan>(stable.regions.Count);
        var csv = new StringBuilder();
        var curveCsv = new StringBuilder();
        var structureCsv = new StringBuilder();
        structureCsv.AppendLine("phraseIndex,syllableIndex,syllableStart," +
            "syllableEnd,syllableDuration,syllableType," +
            "detectedEnergyPeakTime,previousValleyTime,amplitudeDropDb," +
            "spectralFluxScore,isSustain,newArticulationPulse," +
            "articulationDepth,pitchResetAtOnset,onsetTimeErrorMs," +
            "durationRatio,peakTimeErrorMs,envelopeCorrelation,phoneme," +
            "continuationFromPrevious,segmentStart,segmentEnd");
        curveCsv.AppendLine("eventIndex,time,inputPitch,renderInputPitch," +
                            "curveOffsetSemitones,outputPitch," +
                            "measuredOutputPitch,finalSemitoneOffset");
        csv.AppendLine("eventIndex,startTime,eventDuration,phoneme," +
                       "sourceStartF0,sourceMedianF0,sourceMidF0," +
                       "sourceEndF0,phonemeRootF0,targetF0," +
                       "globalTransposeSemitones,melodyOffsetSemitones," +
                       "rootCorrectionSemitones,finalPlaybackSemitones," +
                       "pitchRatio,clamped," +
                       "crossfadeDuration,outputDuration," +
                       "measuredCorrectedF0,pitchErrorCents," +
                       "harmonicCorrected,onsetStrength,energyValley," +
                       "splitReason");

        Debug.Log("Original vocal event count: " + timing.regions.Count);

        var minimumTargetF0 = float.PositiveInfinity;
        var maximumTargetF0 = 0f;
        var clampedEventCount = 0;
        var unvoicedEventCount = 0;
        var outputPitches = new List<float>();
        var absolutePitchErrors = new List<float>();
        var harmonicCorrectionCount = 0;
        var previousSourceMedianF0 = 0f;
        var previousTargetF0 = 0f;
        var currentPhoneme = PhonemeSequence[0];
        var phonemeSequencePosition = 0;
        var phonemeStartedAt = stable.regions.Count > 0
            ? stable.regions[0].startTime : 0f;
        var previousPitchDirection = 0f;
        var articulationOrdinal = -1;
        EventPlan previousPlan = null;
        for (var index = 0; index < stable.regions.Count; index++)
        {
            var region = stable.regions[index];
            float sourceStartF0;
            float sourceMidF0;
            float sourceEndF0;
            var sourceMedianF0 = EventPitchSummary(region, globalMedianF0,
                out sourceStartF0, out sourceMidF0, out sourceEndF0);
            if (settings.fixedPitchArticulationDebug)
            {
                sourceMedianF0 = globalMedianF0;
                sourceStartF0 = globalMedianF0;
                sourceMidF0 = globalMedianF0;
                sourceEndF0 = globalMedianF0;
            }
            if (region.pitchHz <= 0f) unvoicedEventCount++;
            var relative = 12f * Mathf.Log(
                sourceMedianF0 / globalMedianF0, 2f);
            // Phoneme identity carries the O-I-I-A meme. Pitch remains a
            // completely independent melodic control signal.
            if (region.newArticulationPulse) articulationOrdinal++;
            var sequencePhoneme = PhonemeSequence[Mathf.Max(0,
                articulationOrdinal) %
                PhonemeSequence.Length];
            if (settings.slowPhonemeSwitch && index > 0 &&
                region.newArticulationPulse)
            {
                var held = region.startTime - phonemeStartedAt;
                var gap = previousPlan == null ? 0f : region.startTime -
                    (previousPlan.startTime + previousPlan.targetDuration);
                var pitchDirection = Mathf.Sign(sourceMedianF0 -
                                                 previousSourceMedianF0);
                var directionTurn = previousPitchDirection != 0f &&
                                    pitchDirection != 0f &&
                                    pitchDirection != previousPitchDirection;
                var priorityBoundary = gap >= .06f ||
                    string.Equals(region.splitReason, "activity_start",
                        StringComparison.OrdinalIgnoreCase) ||
                    region.onsetStrength >= 1.25f || directionTurn;
                if (held >= settings.maximumPhonemeHoldSeconds ||
                    (held >= settings.minimumPhonemeHoldSeconds &&
                     priorityBoundary))
                {
                    phonemeSequencePosition = (phonemeSequencePosition + 1) %
                                              PhonemeSequence.Length;
                    currentPhoneme = PhonemeSequence[phonemeSequencePosition];
                    phonemeStartedAt = region.startTime;
                }
                if (pitchDirection != 0f)
                    previousPitchDirection = pitchDirection;
            }
            else if (!settings.slowPhonemeSwitch &&
                     region.newArticulationPulse)
                currentPhoneme = sequencePhoneme;
            var phoneme = settings.singlePhonemeMelodyDebug
                ? 0
                : currentPhoneme;
            var exaggeratedOffset = relative * settings.melodyFollowAmount;
            var rootCorrectionSemitones = 12f * Mathf.Log(
                globalMedianF0 / basePitches[phoneme], 2f);
            var targetF0 = globalShiftedMedianF0 * Mathf.Pow(2f,
                exaggeratedOffset / 12f);
            targetF0 = ApplyMelodyReadability(previousSourceMedianF0,
                sourceMedianF0, previousTargetF0, targetF0,
                settings.melodyReadability);
            var unclampedShift = 12f * Mathf.Log(
                targetF0 / basePitches[phoneme], 2f);
            var finalShift = Mathf.Clamp(unclampedShift,
                settings.minimumPitchShiftSemitones,
                settings.maximumPitchShiftSemitones);
            var clamped = Mathf.Abs(finalShift - unclampedShift) > .001f;
            targetF0 = basePitches[phoneme] * Mathf.Pow(2f,
                finalShift / 12f);
            // Re-apply the directional rule after the per-phoneme clamp. The
            // three roots differ, so clamping can otherwise invert a small
            // but meaningful source rise or fall at a phoneme boundary.
            var directionSafeTarget = ApplyMelodyReadability(
                previousSourceMedianF0, sourceMedianF0, previousTargetF0,
                targetF0, settings.melodyReadability);
            var directionSafeShift = 12f * Mathf.Log(
                directionSafeTarget / basePitches[phoneme], 2f);
            var finalDirectionSafeShift = Mathf.Clamp(directionSafeShift,
                settings.minimumPitchShiftSemitones,
                settings.maximumPitchShiftSemitones);
            clamped |= Mathf.Abs(finalDirectionSafeShift -
                                 directionSafeShift) > .001f;
            finalShift = finalDirectionSafeShift;
            targetF0 = basePitches[phoneme] * Mathf.Pow(2f,
                finalShift / 12f);
            if (clamped) clampedEventCount++;
            var pitchEnvelope = BuildPitchEnvelope(region, basePitches[phoneme],
                globalMedianF0, globalShiftedMedianF0, settings, finalShift,
                sourceMedianF0, sourceStartF0, sourceMidF0, sourceEndF0);
            // Event timing is owned exclusively by the source Vocal event.
            // The O-I-I-A sequence only selects a sample; it cannot alter the
            // event count, start, or duration.
            var duration = Mathf.Clamp(region.duration *
                (settings.phraseBasedRendering ? 1f : 1.05f),
                settings.minimumPlaybackDurationSeconds,
                settings.phraseBasedRendering
                    ? settings.maximumSyllableDurationSeconds
                    : settings.maximumPlaybackDurationSeconds);
            var crossfadeDuration = settings.phraseBasedRendering
                ? region.newArticulationPulse
                    ? Mathf.Min(.008f, region.duration * .08f)
                    : Mathf.Min(.025f, region.duration * .10f)
                : Mathf.Min(settings.phonemeOverlapSeconds,
                    region.duration * .18f);

            float actualDuration;
            float stretchRatio;
            var durationReferenceFrames = 0;
            if (settings.singlePhonemeMelodyDebug)
            {
                var referenceClip = clips[sequencePhoneme];
                var referenceRateStep = referenceClip.frequency /
                                        (double)vocal.frequency;
                durationReferenceFrames = Mathf.Max(1, Mathf.CeilToInt(
                    referenceClip.samples / (float)referenceRateStep));
            }
            var renderSamples = duration < .10f || region.isSustain
                ? ExtractStableVowel(samples[phoneme], clips[phoneme].channels,
                    clips[phoneme].frequency, duration)
                : samples[phoneme];
            var sourceEnvelope = settings.useSourceAmplitudeEnvelope
                ? BuildSourceAmplitudeEnvelope(vocalSamples, vocal.channels,
                    vocal.frequency, region, duration)
                : null;
            var nextContinuesPhrase = index + 1 < stable.regions.Count &&
                stable.regions[index + 1].phraseIndex == region.phraseIndex;
            var attackFloor = !region.newArticulationPulse ? 1f :
                region.continuationFromPrevious ? .55f : 0f;
            var releaseFloor = nextContinuesPhrase ? .65f : 0f;
            var eventAudio = RenderEventAudio(vocal.channels,
                vocal.frequency, duration, region.intensity,
                renderSamples, clips[phoneme].channels,
                clips[phoneme].frequency, finalShift,
                finalShift, false, durationReferenceFrames,
                pitchEnvelope, ReleaseSecondsForPhoneme(settings, phoneme),
                sourceEnvelope, attackFloor, releaseFloor,
                settings,
                out actualDuration, out stretchRatio);
            var plan = new EventPlan
            {
                index = index,
                phoneme = phoneme,
                startTime = region.startTime,
                targetDuration = duration,
                actualDuration = actualDuration,
                pitchHz = sourceMedianF0,
                relativeSemitone = relative,
                finalPitchShift = finalShift,
                timeStretchRatio = stretchRatio,
                audio = eventAudio
            };
            bool harmonicCorrected;
            plan.measuredOutputPitchHz = MeasureOutputPitch(eventAudio,
                vocal.channels, vocal.frequency, targetF0,
                out harmonicCorrected);
            if (harmonicCorrected) harmonicCorrectionCount++;
            var pitchErrorCents = plan.measuredOutputPitchHz > 0f
                ? 1200f * Mathf.Log(plan.measuredOutputPitchHz / targetF0, 2f)
                : 0f;
            if (plan.measuredOutputPitchHz > 0f)
            {
                absolutePitchErrors.Add(Mathf.Abs(pitchErrorCents));
            }
            AppendPitchCurveDebug(curveCsv, index, pitchEnvelope,
                eventAudio, vocal.channels, vocal.frequency,
                region.startTime);
            var silenceBefore = previousPlan == null ? region.startTime :
                Mathf.Max(0f, region.startTime - (previousPlan.startTime +
                    previousPlan.targetDuration));
            plans.Add(plan);
            if (MixEvent(output, vocal.channels, vocal.frequency, plan,
                    previousPlan, crossfadeDuration))
                result.renderedRegionCount++;
            previousPlan = plan;
            previousSourceMedianF0 = sourceMedianF0;
            previousTargetF0 = targetF0;
            if (!settings.slowPhonemeSwitch && index > 0)
                previousPitchDirection = Mathf.Sign(sourceMedianF0 -
                    previousSourceMedianF0);
            minimumTargetF0 = Mathf.Min(minimumTargetF0, targetF0);
            maximumTargetF0 = Mathf.Max(maximumTargetF0, targetF0);
            if (plan.measuredOutputPitchHz > 0f)
                outputPitches.Add(plan.measuredOutputPitchHz);
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2:0.000000},{3},{4:0.000}," +
                "{5:0.000},{6:0.000},{7:0.000},{8:0.000},{9:0.000}," +
                "{10:0.000},{11:0.000},{12:0.000},{13:0.000}," +
                "{14:0.000000},{15},{16:0.000000},{17:0.000000}," +
                "{18:0.000},{19:0.000},{20},{21:0.000},{22:0.000},{23}",
                index, region.startTime, region.duration,
                PhonemeNames[phoneme], sourceStartF0, sourceMedianF0,
                sourceMidF0, sourceEndF0, basePitches[phoneme], targetF0,
                settings.globalPitchOffsetSemitones, exaggeratedOffset,
                rootCorrectionSemitones, finalShift,
                targetF0 / basePitches[phoneme], clamped ? "true" : "false",
                crossfadeDuration, actualDuration,
                plan.measuredOutputPitchHz, pitchErrorCents,
                harmonicCorrected ? "true" : "false",
                region.onsetStrength, region.energyValley,
                region.splitReason ?? "activity_start"));
            Debug.Log(string.Format(
                "OIIA Pitch Event {0}: start={1:0.000}s duration=" +
                "{2:0.000}s phoneme={3} sourceStartF0={4:0.0} " +
                "sourceMedianF0={5:0.0} sourceEndF0={6:0.0} " +
                "phonemeRootF0={7:0.0} targetF0={8:0.0} " +
                "pitchSemitones={9:+0.00;-0.00;0.00} pitchRatio={10:0.000} " +
                "clamped={11} crossfade={12:0.000}s", index,
                region.startTime, region.duration, PhonemeNames[phoneme],
                sourceStartF0, sourceMedianF0, sourceEndF0,
                basePitches[phoneme], targetF0, finalShift,
                targetF0 / basePitches[phoneme], clamped,
                crossfadeDuration));
            float sourcePeakOffset;
            float previousValleyOffset;
            float amplitudeDropDb;
            float renderedPeakOffset;
            float envelopeCorrelation;
            MeasureEnvelopeMatch(sourceEnvelope, eventAudio, vocal.channels,
                vocal.frequency, out sourcePeakOffset,
                out previousValleyOffset, out amplitudeDropDb,
                out renderedPeakOffset, out envelopeCorrelation);
            var durationRatio = actualDuration /
                                Mathf.Max(.001f, region.duration);
            var peakTimeErrorMs = (renderedPeakOffset - sourcePeakOffset) *
                                  1000f;
            structureCsv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2:0.000000},{3:0.000000},{4:0.000000},{5}," +
                "{6:0.000000},{7:0.000000},{8:0.000},{9:0.000},{10}," +
                "{11},{12:0.000},{13},{14:0.000},{15:0.000}," +
                "{16:0.000},{17:0.000},{18},{19},{20:0.000000}," +
                "{21:0.000000}", region.phraseIndex,
                region.syllableIndex, region.startTime,
                region.startTime + region.duration, region.duration,
                region.syllableType,
                region.startTime + sourcePeakOffset,
                region.startTime + previousValleyOffset, amplitudeDropDb,
                region.onsetStrength,
                region.isSustain ? "true" : "false",
                region.newArticulationPulse ? "true" : "false",
                region.articulationDepth,
                region.pitchResetAtOnset ? "true" : "false", 0f,
                durationRatio, peakTimeErrorMs, envelopeCorrelation,
                PhonemeNames[phoneme],
                region.continuationFromPrevious ? "true" : "false",
                region.startTime, region.startTime + region.duration));
        }

        var outputMedianF0 = Median(outputPitches);
        var medianPitchErrorCents = Median(absolutePitchErrors);
        var meanAbsolutePitchErrorCents = absolutePitchErrors.Count > 0
            ? absolutePitchErrors.Average() : 0f;
        var eventsWithin50Cents = absolutePitchErrors.Count(value =>
            value <= 50f);
        var eventsWithin100Cents = absolutePitchErrors.Count(value =>
            value <= 100f);
        var pitchRangeSemitones = minimumTargetF0 > 0f &&
                                  maximumTargetF0 >= minimumTargetF0
            ? 12f * Mathf.Log(maximumTargetF0 / minimumTargetF0, 2f) : 0f;
        csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "summary,sourceGlobalMedianF0={0:0.000},outputMedianF0={1:0.000}," +
            "minimumTargetF0={2:0.000},maximumTargetF0={3:0.000}," +
            "pitchRangeSemitones={4:0.000},clampedEventCount={5}," +
            "unvoicedEventCount={6},medianPitchErrorCents={7:0.000}," +
            "meanAbsolutePitchErrorCents={8:0.000},eventsWithin50Cents={9}," +
            "eventsWithin100Cents={10},harmonicCorrectionCount={11}",
            globalMedianF0, outputMedianF0,
            minimumTargetF0, maximumTargetF0, pitchRangeSemitones,
            clampedEventCount, unvoicedEventCount, medianPitchErrorCents,
            meanAbsolutePitchErrorCents, eventsWithin50Cents,
            eventsWithin100Cents, harmonicCorrectionCount));
        Debug.Log(string.Format(
            "OIIA Pitch Summary: sourceGlobalMedianF0={0:0.00}Hz " +
            "outputMedianF0={1:0.00}Hz minimumTargetF0={2:0.00}Hz " +
            "maximumTargetF0={3:0.00}Hz pitchRangeSemitones={4:0.00} " +
            "clampedEventCount={5} unvoicedEventCount={6} " +
            "medianAbsolutePitchErrorCents={7:0.0} " +
            "meanAbsolutePitchErrorCents={8:0.0} eventsWithin50Cents={9} " +
            "eventsWithin100Cents={10} harmonicCorrectionCount={11}",
            globalMedianF0, outputMedianF0, minimumTargetF0,
            maximumTargetF0, pitchRangeSemitones, clampedEventCount,
            unvoicedEventCount, medianPitchErrorCents,
            meanAbsolutePitchErrorCents, eventsWithin50Cents,
            eventsWithin100Cents, harmonicCorrectionCount));

        Debug.Log("Rendered OIIA event count: " +
                  result.renderedRegionCount);
        Debug.Log("OIIA event mapping count match: " +
                  (stable.regions.Count == result.renderedRegionCount));

        result.pitchDebugCsv = csv.ToString();
        result.pitchCurveRenderDebugCsv = curveCsv.ToString();
        result.structureDebugCsv = structureCsv.ToString();
        ApplyPerceptualPitchBalance(output, vocal.channels, vocal.frequency);
        result.clip = AudioClip.Create(settings.singlePhonemeMelodyDebug
                ? "oiia_single_o_melody_debug"
                : "oiia_only_debug",
            vocal.samples, vocal.channels, vocal.frequency, false);
        if (!result.clip.SetData(output, 0))
        {
            Destroy(result.clip);
            result.clip = null;
            result.failureReason = "OUTPUT_CLIP_WRITE_FAILED";
            return result;
        }
        result.replacementApplied = result.renderedRegionCount > 0;
        Debug.Log(string.Format(
            "OIIA Vocalizer rendered {0} replacement events; median MIDI " +
            "{1:0.00}; mode={2}; dry Vocal=0%, OIIA=100%.",
            result.renderedRegionCount, medianMidi,
            settings.singlePhonemeMelodyDebug ? "Single-O" : "O-I-I-A"));
        return result;
    }

    private static VocalAnalysisResult BuildPhraseBasedSyllables(
        VocalAnalysisResult source, OIIAVocalizerSettings settings)
    {
        var result = new VocalAnalysisResult
        {
            sampleRate = source.sampleRate,
            channels = source.channels,
            duration = source.duration,
            sourceReadable = source.sourceReadable
        };
        VocalRegion current = null;
        foreach (var candidate in source.regions)
        {
            if (current == null)
            {
                current = CopyRegion(candidate);
                continue;
            }
            var currentEnd = current.startTime + current.duration;
            var candidateEnd = candidate.startTime + candidate.duration;
            var gap = candidate.startTime - currentEnd;
            var combinedDuration = candidateEnd - current.startTime;
            var onsetInterval = candidate.startTime - current.startTime;
            var explicitPhrase = gap >= .06f || string.Equals(
                candidate.splitReason, "activity_start",
                StringComparison.OrdinalIgnoreCase);
            var clearValley = candidate.energyValley >=
                              settings.continuationValleyThreshold;
            var closeCandidate = onsetInterval <
                                 settings.minimumOnsetIntervalSeconds;
            var continuousVoicing = gap < .06f && !clearValley;
            var merge = !explicitPhrase &&
                        combinedDuration <=
                        settings.maximumSyllableDurationSeconds &&
                        (closeCandidate || continuousVoicing);
            if (!merge)
            {
                result.regions.Add(current);
                current = CopyRegion(candidate);
                continue;
            }
            var previousDuration = current.duration;
            current.duration = candidateEnd - current.startTime;
            current.intensity = (current.intensity * previousDuration +
                candidate.intensity * candidate.duration) /
                Mathf.Max(.001f, previousDuration + candidate.duration);
            current.onsetStrength = Mathf.Max(current.onsetStrength,
                candidate.onsetStrength);
            foreach (var point in candidate.pitchCurve)
                if (point != null) current.pitchCurve.Add(point);
            current.pitchHz = Median(current.pitchCurve.Where(PitchPointUsable)
                .Select(point => point.detectedPitchHz).ToList());
        }
        if (current != null) result.regions.Add(current);
        var phraseIndex = -1;
        var syllableIndex = 0;
        VocalRegion previous = null;
        foreach (var region in result.regions)
        {
            var gap = previous == null ? region.startTime : region.startTime -
                (previous.startTime + previous.duration);
            var newPhrase = previous == null || gap >= .06f || string.Equals(
                region.splitReason, "activity_start",
                StringComparison.OrdinalIgnoreCase);
            if (newPhrase)
            {
                phraseIndex++;
                syllableIndex = 0;
            }
            else syllableIndex++;
            region.phraseIndex = phraseIndex;
            region.syllableIndex = syllableIndex;
            region.syllableStart = region.startTime;
            region.syllableEnd = region.startTime + region.duration;
            region.syllableType = region.duration <= .15f ? "short" :
                region.duration <= .30f ? "normal" : "sustain";
            region.isSustain = false;
            region.newArticulationPulse = true;
            region.continuationFromPrevious = !newPhrase;
            region.articulationDepth = newPhrase ? 1f : .55f;
            region.pitchResetAtOnset = true;
            previous = region;
        }
        Debug.Log(string.Format(
            "OIIA phrase structure: rawEvents={0} syllables={1} " +
            "minimumOnsetIntervalMs={2:0} maximumSyllableMs={3:0}",
            source.regions.Count, result.regions.Count,
            settings.minimumOnsetIntervalSeconds * 1000f,
            settings.maximumSyllableDurationSeconds * 1000f));
        return result;
    }

    private static VocalAnalysisResult SplitSustainTails(
        VocalAnalysisResult source)
    {
        var result = new VocalAnalysisResult
        {
            sampleRate = source.sampleRate,
            channels = source.channels,
            duration = source.duration,
            sourceReadable = source.sourceReadable
        };
        foreach (var region in source.regions)
        {
            if (region.duration <= .30f)
            {
                result.regions.Add(CopyRegion(region));
                continue;
            }
            var headDuration = Mathf.Clamp(region.duration * .45f,
                .16f, .24f);
            var head = SliceRegion(region, region.startTime, headDuration);
            head.syllableType = "normal";
            head.isSustain = false;
            head.newArticulationPulse = true;
            head.pitchResetAtOnset = true;
            result.regions.Add(head);
            var tailStart = region.startTime + headDuration;
            var tail = SliceRegion(region, tailStart,
                region.duration - headDuration);
            tail.syllableType = "sustain";
            tail.isSustain = true;
            tail.newArticulationPulse = false;
            tail.continuationFromPrevious = true;
            tail.articulationDepth = 0f;
            tail.pitchResetAtOnset = false;
            result.regions.Add(tail);
        }
        return result;
    }

    private static VocalRegion SliceRegion(VocalRegion source, float start,
        float duration)
    {
        var copy = CopyRegion(source);
        copy.startTime = start;
        copy.duration = duration;
        copy.pitchCurve.Clear();
        var end = start + duration;
        foreach (var point in source.pitchCurve)
            if (point != null && point.time >= start && point.time <= end)
                copy.pitchCurve.Add(point);
        if (copy.pitchCurve.Count == 0 && source.pitchCurve.Count > 0)
            copy.pitchCurve.Add(source.pitchCurve.OrderBy(point =>
                Mathf.Abs(point.time - (start + duration * .5f))).First());
        copy.pitchHz = Median(copy.pitchCurve.Where(PitchPointUsable)
            .Select(point => point.detectedPitchHz).ToList());
        if (copy.pitchHz <= 0f) copy.pitchHz = source.pitchHz;
        return copy;
    }

    private static VocalRegion CopyRegion(VocalRegion source)
    {
        var copy = new VocalRegion
        {
            startTime = source.startTime,
            duration = source.duration,
            pitchHz = source.pitchHz,
            intensity = source.intensity,
            onsetStrength = source.onsetStrength,
            energyValley = source.energyValley,
            splitReason = source.splitReason
        };
        copy.phraseIndex = source.phraseIndex;
        copy.syllableIndex = source.syllableIndex;
        copy.syllableStart = source.syllableStart;
        copy.syllableEnd = source.syllableEnd;
        copy.syllableType = source.syllableType;
        copy.isSustain = source.isSustain;
        copy.newArticulationPulse = source.newArticulationPulse;
        copy.continuationFromPrevious = source.continuationFromPrevious;
        copy.articulationDepth = source.articulationDepth;
        copy.pitchResetAtOnset = source.pitchResetAtOnset;
        foreach (var point in source.pitchCurve)
            if (point != null) copy.pitchCurve.Add(point);
        return copy;
    }

    private static List<ContinuousPhrase> BuildContinuousPhrases(
        VocalAnalysisResult syllables)
    {
        var phrases = new List<ContinuousPhrase>();
        ContinuousPhrase current = null;
        foreach (var syllable in syllables.regions)
        {
            if (current == null || current.index != syllable.phraseIndex)
            {
                current = new ContinuousPhrase
                {
                    index = syllable.phraseIndex,
                    startTime = syllable.startTime,
                    endTime = syllable.startTime + syllable.duration
                };
                phrases.Add(current);
            }
            current.syllables.Add(syllable);
            current.endTime = Mathf.Max(current.endTime,
                syllable.startTime + syllable.duration);
            foreach (var point in syllable.pitchCurve)
                if (PitchPointUsable(point)) current.pitchCurve.Add(point);
        }
        foreach (var phrase in phrases)
            phrase.pitchCurve.Sort((left, right) =>
                left.time.CompareTo(right.time));
        return phrases;
    }

    private static float[] BuildLoopedCarrier(float[] source,
        int sourceChannels, int sourceRate, int outputChannels,
        int outputRate, float duration, float rootF0,
        List<PitchPoint> pitchEnvelope,
        out float loopStartSeconds, out float loopDurationSeconds)
    {
        loopStartSeconds = 0f;
        loopDurationSeconds = 0f;
        if (source == null || source.Length == 0 || sourceChannels <= 0 ||
            sourceRate <= 0 || outputChannels <= 0 || outputRate <= 0)
            return null;
        var region = FindStableOLoopRegion(source, sourceChannels,
            sourceRate, rootF0);
        if (region == null) return null;
        loopStartSeconds = region.loopStartFrame / (float)sourceRate;
        loopDurationSeconds = (region.loopEndFrame -
            region.loopStartFrame) / (float)sourceRate;

        // The Continuous O carrier is a single cycle-synchronous oscillator.
        // Its phase never resets at source-loop boundaries; target F0 drives
        // this same phase accumulator directly for the whole phrase.
        return RenderCycleSynchronousTrajectory(source, sourceChannels,
            sourceRate, outputChannels, outputRate, region,
            region.detectedLoopRootF0 > 0f
                ? region.detectedLoopRootF0 : rootF0,
            pitchEnvelope, duration);
    }

    private static StableOLoopRegion FindStableOLoopRegion(float[] source,
        int channels, int rate, float rootF0)
    {
        if (source == null || source.Length == 0 || channels <= 0 ||
            rate <= 0 || rootF0 <= 0f) return null;
        var mono = ToMono(source, channels);
        var frames = mono.Length;
        var duration = frames / (float)rate;
        var requestedGuard = .08f;
        var guard = Mathf.Min(requestedGuard,
            Mathf.Max(.008f, duration * .18f));
        var first = Mathf.RoundToInt(guard * rate);
        var last = frames - first;
        if (last - first < Mathf.RoundToInt(.04f * rate))
        {
            first = Mathf.Min(Mathf.RoundToInt(.008f * rate), frames / 8);
            last = frames - first;
        }
        var available = Mathf.Max(1, last - first);
        var windowFrames = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.Min(.12f, available / (float)rate * .65f) * rate),
            Mathf.Min(available, Mathf.RoundToInt(.045f * rate)), available);
        var hopFrames = Mathf.Max(1, Mathf.RoundToInt(.01f * rate));
        StableOLoopRegion best = null;
        var bestScore = float.PositiveInfinity;
        for (var start = first; start + windowFrames <= last;
             start += hopFrames)
        {
            var candidate = MeasureStableWindow(mono, rate, start,
                start + windowFrames, rootF0);
            var score = candidate.f0StdCents / 25f +
                        candidate.rmsStdDb / 1.25f +
                        candidate.spectralCentroidStd / 400f +
                        candidate.spectralFlux * 3f +
                        (1f - candidate.voicedConfidence) * 4f;
            if (score >= bestScore) continue;
            best = candidate;
            bestScore = score;
        }
        if (best == null)
            best = MeasureStableWindow(mono, rate, first, last, rootF0);
        best.shortSourceFallback = duration < .28f;
        float rootCorrelation;
        float doublePeriodCorrelation;
        float rootPeriod;
        best.detectedLoopRootF0 = DetectShortestStableRoot(mono, rate,
            best.analysisStartFrame, best.analysisEndFrame,
            out rootPeriod, out rootCorrelation,
            out doublePeriodCorrelation);
        if (best.detectedLoopRootF0 <= 0f)
            best.detectedLoopRootF0 = rootF0;
        best.sourcePeriodSamples = rootPeriod > 0f
            ? rootPeriod : rate / best.detectedLoopRootF0;
        best.rootAutocorrelation = rootCorrelation;
        best.doubledPeriodAutocorrelation = doublePeriodCorrelation;
        AlignLoopToPitchCycles(mono, rate, best.detectedLoopRootF0, best);
        return best;
    }

    private static float DetectShortestStableRoot(float[] mono, int rate,
        int start, int end, out float periodSamples,
        out float selectedCorrelation, out float doubledPeriodCorrelation)
    {
        periodSamples = 0f;
        selectedCorrelation = 0f;
        doubledPeriodCorrelation = 0f;
        start = Mathf.Clamp(start, 0, mono.Length - 2);
        end = Mathf.Clamp(end, start + 2, mono.Length);
        var length = end - start;
        var minimumLag = Mathf.Max(2, Mathf.FloorToInt(rate / 400f));
        var maximumLag = Mathf.Min(length / 2,
            Mathf.CeilToInt(rate / 80f));
        if (maximumLag <= minimumLag) return 0f;
        var mean = 0f;
        for (var index = start; index < end; index++) mean += mono[index];
        mean /= length;
        var correlations = new float[maximumLag + 1];
        var maximumCorrelation = 0f;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            double cross = 0d;
            double leftEnergy = 0d;
            double rightEnergy = 0d;
            for (var index = lag; index < length; index++)
            {
                var left = mono[start + index] - mean;
                var right = mono[start + index - lag] - mean;
                cross += left * right;
                leftEnergy += left * left;
                rightEnergy += right * right;
            }
            var denominator = Math.Sqrt(leftEnergy * rightEnergy);
            var correlation = denominator > 1e-12
                ? (float)(cross / denominator) : 0f;
            correlations[lag] = correlation;
            maximumCorrelation = Mathf.Max(maximumCorrelation, correlation);
        }
        var threshold = Mathf.Max(.72f, maximumCorrelation * .90f);
        var selectedLag = 0;
        // Prefer the shortest strong local repetition. A doubled lag can also
        // correlate well, but it must not redefine two identical cycles as
        // one octave-lower fundamental.
        for (var lag = minimumLag + 1; lag < maximumLag; lag++)
        {
            if (correlations[lag] < threshold ||
                correlations[lag] < correlations[lag - 1] ||
                correlations[lag] < correlations[lag + 1]) continue;
            selectedLag = lag;
            break;
        }
        if (selectedLag == 0)
        {
            selectedLag = minimumLag;
            for (var lag = minimumLag + 1; lag <= maximumLag; lag++)
                if (correlations[lag] > correlations[selectedLag])
                    selectedLag = lag;
        }
        var fractionalLag = RefineCorrelationPeak(correlations, selectedLag);
        periodSamples = fractionalLag;
        selectedCorrelation = correlations[selectedLag];
        var doubledLag = Mathf.RoundToInt(fractionalLag * 2f);
        if (doubledLag <= maximumLag)
            doubledPeriodCorrelation = correlations[doubledLag];
        return fractionalLag > 0f ? rate / fractionalLag : 0f;
    }

    private static float RefineCorrelationPeak(float[] correlations,
        int index)
    {
        if (index <= 0 || index >= correlations.Length - 1) return index;
        var left = correlations[index - 1];
        var center = correlations[index];
        var right = correlations[index + 1];
        var denominator = left - 2f * center + right;
        if (Mathf.Abs(denominator) < 1e-6f) return index;
        var offset = .5f * (left - right) / denominator;
        return index + Mathf.Clamp(offset, -.5f, .5f);
    }

    private static StableOLoopRegion MeasureStableWindow(float[] mono,
        int rate, int start, int end, float rootF0)
    {
        var result = new StableOLoopRegion
        {
            analysisStartFrame = start,
            analysisEndFrame = end,
            loopStartFrame = start,
            loopEndFrame = end
        };
        var f0Values = new List<float>();
        var rmsValues = new List<float>();
        var centroids = new List<float>();
        var confidenceValues = new List<float>();
        var spectralFrames = new List<float[]>();
        var analysisFrames = Mathf.Min(end - start,
            Mathf.RoundToInt(.035f * rate));
        analysisFrames = Mathf.Max(Mathf.RoundToInt(.025f * rate),
            analysisFrames);
        var hop = Mathf.Max(1, Mathf.RoundToInt(.005f * rate));
        for (var frame = start; frame + analysisFrames <= end; frame += hop)
        {
            float confidence;
            var f0 = EstimatePitchAt(mono, rate, frame, analysisFrames,
                rootF0, out confidence);
            if (f0 > 0f) f0Values.Add(f0);
            confidenceValues.Add(confidence);
            rmsValues.Add(RmsDb(mono, frame, analysisFrames));
            float centroid;
            var spectrum = SpectrumAt(mono, rate, frame, analysisFrames,
                out centroid);
            centroids.Add(centroid);
            spectralFrames.Add(spectrum);
        }
        var medianF0 = Median(f0Values);
        var cents = f0Values.Where(value => value > 0f).Select(value =>
            1200f * Mathf.Log(value / Mathf.Max(1f, medianF0), 2f)).ToList();
        result.f0StdCents = StandardDeviation(cents);
        result.rmsStdDb = StandardDeviation(rmsValues);
        result.spectralCentroidStd = StandardDeviation(centroids);
        result.voicedConfidence = confidenceValues.Count > 0
            ? confidenceValues.Average() : 0f;
        var flux = new List<float>();
        for (var index = 1; index < spectralFrames.Count; index++)
            flux.Add(SpectralFlux(spectralFrames[index - 1],
                spectralFrames[index]));
        result.spectralFlux = flux.Count > 0 ? flux.Average() : 0f;
        return result;
    }

    private static void AlignLoopToPitchCycles(float[] mono, int rate,
        float rootF0, StableOLoopRegion region)
    {
        var period = Mathf.Max(2, Mathf.RoundToInt(rate / rootF0));
        var start = FindPositiveZeroCrossing(mono, region.analysisStartFrame,
            Mathf.Min(region.analysisEndFrame - period * 4,
                region.analysisStartFrame + period), period);
        var desiredCycles = Mathf.Max(4, Mathf.RoundToInt(
            (region.analysisEndFrame - start) / (float)period));
        var expectedEnd = start + desiredCycles * period;
        var search = Mathf.Max(3, period / 3);
        var end = FindPositiveZeroCrossing(mono,
            Mathf.Max(start + period * 4, expectedEnd - search),
            Mathf.Min(region.analysisEndFrame, expectedEnd + search),
            search);
        if (end <= start + period * 3)
            end = Mathf.Min(region.analysisEndFrame,
                start + period * desiredCycles);
        region.loopStartFrame = start;
        region.loopEndFrame = Mathf.Max(start + 2, end);
        var loopFrames = region.loopEndFrame - region.loopStartFrame;
        var maximumCrossfade = Mathf.Max(1,
            Mathf.FloorToInt(loopFrames * .08f));
        region.crossfadeFrames = Mathf.Clamp(
            Mathf.RoundToInt(.004f * rate),
            Mathf.Min(maximumCrossfade, Mathf.RoundToInt(.002f * rate)),
            Mathf.Min(maximumCrossfade, Mathf.RoundToInt(.008f * rate)));
        var compare = Mathf.Min(Mathf.RoundToInt(.002f * rate),
            Mathf.Max(1, loopFrames / 8));
        double difference = 0d;
        for (var index = 0; index < compare; index++)
        {
            var left = mono[Mathf.Clamp(start + index, 0, mono.Length - 1)];
            var right = mono[Mathf.Clamp(region.loopEndFrame - compare +
                index, 0, mono.Length - 1)];
            var delta = left - right;
            difference += delta * delta;
        }
        region.waveformDifference = Mathf.Sqrt((float)(difference / compare));
        var startSlope = mono[Mathf.Min(mono.Length - 1, start + 1)] -
                         mono[Mathf.Max(0, start - 1)];
        var endSlope = mono[Mathf.Min(mono.Length - 1,
                           region.loopEndFrame)] -
                       mono[Mathf.Max(0, region.loopEndFrame - 2)];
        region.slopeDifference = Mathf.Abs(startSlope - endSlope);
    }

    private static int FindPositiveZeroCrossing(float[] mono, int start,
        int end, int fallbackRadius)
    {
        start = Mathf.Clamp(start, 1, mono.Length - 2);
        end = Mathf.Clamp(end, start + 1, mono.Length - 1);
        var middle = (start + end) / 2;
        var best = -1;
        var bestDistance = int.MaxValue;
        for (var frame = start; frame < end; frame++)
        {
            if (mono[frame - 1] > 0f || mono[frame] < 0f) continue;
            var distance = Mathf.Abs(frame - middle);
            if (distance >= bestDistance) continue;
            best = frame;
            bestDistance = distance;
        }
        return best >= 0 ? best : Mathf.Clamp(middle, start,
            Mathf.Min(end, start + Mathf.Max(1, fallbackRadius)));
    }

    private static float[] BuildRawStableRegionTest(float[] source,
        int channels, int rate, StableOLoopRegion region, float duration)
    {
        var frames = Mathf.RoundToInt(duration * rate);
        var result = new float[frames * channels];
        var sourceFrames = region.analysisEndFrame - region.analysisStartFrame;
        var destinationStart = Mathf.RoundToInt(.1f * rate);
        Array.Copy(source, region.analysisStartFrame * channels, result,
            destinationStart * channels, Mathf.Min(sourceFrames * channels,
                result.Length - destinationStart * channels));
        return result;
    }

    private static float[] RenderAlignedStableLoop(float[] source,
        int channels, int rate, StableOLoopRegion region, float duration)
    {
        var outputFrames = Mathf.RoundToInt(duration * rate);
        var result = new float[outputFrames * channels];
        var loopFrames = region.loopEndFrame - region.loopStartFrame;
        var crossfade = Mathf.Clamp(region.crossfadeFrames, 1,
            Mathf.Max(1, loopFrames / 10));
        for (var frame = 0; frame < outputFrames; frame++)
        {
            var offset = frame % loopFrames;
            for (var channel = 0; channel < channels; channel++)
            {
                var value = source[(region.loopStartFrame + offset) *
                                   channels + channel];
                if (offset >= loopFrames - crossfade)
                {
                    var blend = (offset - (loopFrames - crossfade)) /
                                (float)Mathf.Max(1, crossfade - 1);
                    var gainOut = Mathf.Cos(blend * Mathf.PI * .5f);
                    var gainIn = Mathf.Sin(blend * Mathf.PI * .5f);
                    var incoming = source[(region.loopStartFrame + offset -
                        (loopFrames - crossfade)) * channels + channel];
                    value = value * gainOut + incoming * gainIn;
                }
                result[frame * channels + channel] = value;
            }
        }
        return result;
    }

    private static float[] RenderCycleSynchronousVowel(float[] source,
        int channels, int rate, StableOLoopRegion region, float rootF0,
        float targetF0, float duration, bool averageCycles = true)
    {
        const int tableSize = 512;
        var table = BuildAveragePitchCycle(source, channels, rate, region,
            rootF0, tableSize, averageCycles);
        var frames = Mathf.Max(1, Mathf.RoundToInt(duration * rate));
        var result = new float[frames * channels];
        var phase = 0d;
        var increment = targetF0 * tableSize / rate;
        for (var frame = 0; frame < frames; frame++)
        {
            var first = (int)phase;
            var next = (first + 1) % tableSize;
            var blend = (float)(phase - first);
            for (var channel = 0; channel < channels; channel++)
            {
                var value = Mathf.Lerp(table[first * channels + channel],
                    table[next * channels + channel], blend);
                result[frame * channels + channel] = value;
            }
            phase += increment;
            while (phase >= tableSize) phase -= tableSize;
        }
        return result;
    }

    private static float[] RenderCycleSynchronousTrajectory(float[] source,
        int sourceChannels, int sourceRate, int outputChannels,
        int outputRate, StableOLoopRegion region, float rootF0,
        List<PitchPoint> pitchEnvelope, float duration)
    {
        const int tableSize = 512;
        var table = BuildAveragePitchCycle(source, sourceChannels,
            sourceRate, region, rootF0, tableSize, true);
        var frames = Mathf.Max(1, Mathf.RoundToInt(duration * outputRate));
        var result = new float[frames * outputChannels];
        var phase = 0d;
        for (var frame = 0; frame < frames; frame++)
        {
            var time = frame / (float)outputRate;
            var targetF0 = TargetPitchAt(pitchEnvelope, time, rootF0);
            var first = (int)phase;
            var next = (first + 1) % tableSize;
            var blend = (float)(phase - first);
            for (var channel = 0; channel < outputChannels; channel++)
            {
                var sourceChannel = Mathf.Min(channel, sourceChannels - 1);
                result[frame * outputChannels + channel] = Mathf.Lerp(
                    table[first * sourceChannels + sourceChannel],
                    table[next * sourceChannels + sourceChannel], blend);
            }
            phase += targetF0 * tableSize / outputRate;
            while (phase >= tableSize) phase -= tableSize;
        }
        return result;
    }

    private static float TargetPitchAt(List<PitchPoint> envelope, float time,
        float fallback)
    {
        if (envelope == null || envelope.Count == 0) return fallback;
        if (time <= envelope[0].timeOffset)
            return Mathf.Max(20f, envelope[0].targetOutputPitchHz);
        for (var index = 1; index < envelope.Count; index++)
        {
            if (time > envelope[index].timeOffset) continue;
            var previous = envelope[index - 1];
            var next = envelope[index];
            var blend = Mathf.InverseLerp(previous.timeOffset,
                next.timeOffset, time);
            return Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(20f,
                    previous.targetOutputPitchHz)),
                Mathf.Log(Mathf.Max(20f, next.targetOutputPitchHz)), blend));
        }
        return Mathf.Max(20f,
            envelope[envelope.Count - 1].targetOutputPitchHz);
    }

    private static float[] BuildAveragePitchCycle(float[] source,
        int channels, int rate, StableOLoopRegion region, float rootF0,
        int tableSize, bool averageCycles)
    {
        var mono = ToMono(source, channels);
        var expected = Mathf.Max(2, Mathf.RoundToInt(rate / rootF0));
        var crossings = new List<int>();
        for (var frame = Mathf.Max(1, region.analysisStartFrame);
             frame < region.analysisEndFrame; frame++)
            if (mono[frame - 1] <= 0f && mono[frame] > 0f)
                crossings.Add(frame);
        var cycles = new List<int[]>();
        for (var index = 0; index < crossings.Count; index++)
        {
            var bestEnd = -1;
            var bestDistance = int.MaxValue;
            for (var next = index + 1; next < crossings.Count; next++)
            {
                var length = crossings[next] - crossings[index];
                if (length > expected * 1.35f) break;
                if (length < expected * .65f) continue;
                var distance = Mathf.Abs(length - expected);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                bestEnd = crossings[next];
            }
            if (bestEnd > crossings[index])
                cycles.Add(new[] { crossings[index], bestEnd });
        }
        if (cycles.Count == 0)
            cycles.Add(new[] { region.loopStartFrame,
                Mathf.Min(region.loopEndFrame,
                    region.loopStartFrame + expected) });
        var table = new float[tableSize * channels];
        var cyclesToUse = averageCycles ? cycles : new List<int[]>
        {
            cycles.OrderBy(pair => Mathf.Abs((pair[1] - pair[0]) -
                expected)).First()
        };
        foreach (var cycle in cyclesToUse)
        {
            var length = Mathf.Max(2, cycle[1] - cycle[0]);
            for (var index = 0; index < tableSize; index++)
            {
                var position = cycle[0] + index / (float)tableSize * length;
                for (var channel = 0; channel < channels; channel++)
                    table[index * channels + channel] += Sample(source,
                        channels, source.Length / channels, position, channel);
            }
        }
        var scale = 1f / cyclesToUse.Count;
        for (var channel = 0; channel < channels; channel++)
        {
            var mean = 0f;
            for (var index = 0; index < tableSize; index++)
                mean += table[index * channels + channel] * scale;
            mean /= tableSize;
            for (var index = 0; index < tableSize; index++)
                table[index * channels + channel] =
                    table[index * channels + channel] * scale - mean;
        }
        return table;
    }

    private static float[] ResampleAndMapChannels(float[] source,
        int sourceChannels, int sourceRate, int outputChannels,
        int outputRate, float duration)
    {
        var sourceFrames = source.Length / sourceChannels;
        var outputFrames = Mathf.Max(1, Mathf.RoundToInt(duration *
            outputRate));
        var result = new float[outputFrames * outputChannels];
        var step = sourceRate / (double)outputRate;
        for (var frame = 0; frame < outputFrames; frame++)
        {
            var position = Mathf.Min(sourceFrames - 1,
                (float)(frame * step));
            for (var channel = 0; channel < outputChannels; channel++)
                result[frame * outputChannels + channel] = Sample(source,
                    sourceChannels, sourceFrames, position, channel);
        }
        return result;
    }

    private static float[] ToMono(float[] source, int channels)
    {
        var frames = source.Length / channels;
        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var value = 0f;
            for (var channel = 0; channel < channels; channel++)
                value += source[frame * channels + channel];
            mono[frame] = value / channels;
        }
        return mono;
    }

    private static float EstimatePitchAt(float[] mono, int rate, int start,
        int length, float expectedF0, out float confidence)
    {
        confidence = 0f;
        start = Mathf.Clamp(start, 0, Mathf.Max(0, mono.Length - 1));
        length = Mathf.Clamp(length, 2, mono.Length - start);
        var minimumF0 = Mathf.Max(55f, expectedF0 * .65f);
        var maximumF0 = Mathf.Min(500f, expectedF0 * 1.45f);
        var minimumLag = Mathf.Max(2, Mathf.FloorToInt(rate / maximumF0));
        var maximumLag = Mathf.Min(length - 2,
            Mathf.CeilToInt(rate / minimumF0));
        var mean = 0f;
        for (var index = 0; index < length; index++)
            mean += mono[start + index];
        mean /= length;
        var bestLag = 0;
        var bestCorrelation = float.NegativeInfinity;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            double cross = 0d;
            double leftEnergy = 0d;
            double rightEnergy = 0d;
            for (var index = lag; index < length; index++)
            {
                var left = mono[start + index] - mean;
                var right = mono[start + index - lag] - mean;
                cross += left * right;
                leftEnergy += left * left;
                rightEnergy += right * right;
            }
            var denominator = Math.Sqrt(leftEnergy * rightEnergy);
            var correlation = denominator > 1e-12
                ? (float)(cross / denominator) : 0f;
            if (correlation <= bestCorrelation) continue;
            bestCorrelation = correlation;
            bestLag = lag;
        }
        confidence = Mathf.Clamp01(bestCorrelation);
        return bestLag > 0 ? rate / (float)bestLag : 0f;
    }

    private static float RmsDb(float[] mono, int start, int length)
    {
        start = Mathf.Clamp(start, 0, Mathf.Max(0, mono.Length - 1));
        length = Mathf.Clamp(length, 1, mono.Length - start);
        double energy = 0d;
        for (var index = 0; index < length; index++)
        {
            var value = mono[start + index];
            energy += value * value;
        }
        return 20f * Mathf.Log10(Mathf.Max(1e-7f,
            Mathf.Sqrt((float)(energy / length))));
    }

    private static float[] SpectrumAt(float[] mono, int rate, int start,
        int length, out float centroid)
    {
        const int fftSize = 1024;
        var real = new double[fftSize];
        var imaginary = new double[fftSize];
        var used = Mathf.Min(length, fftSize);
        for (var index = 0; index < used; index++)
        {
            var sourceIndex = Mathf.Clamp(start + index, 0,
                mono.Length - 1);
            var window = .5d - .5d * Math.Cos(Math.PI * 2d * index /
                                             Math.Max(1, used - 1));
            real[index] = mono[sourceIndex] * window;
        }
        Fft(real, imaginary, false);
        var magnitudes = new float[fftSize / 2 + 1];
        double sum = 0d;
        double weighted = 0d;
        for (var bin = 0; bin < magnitudes.Length; bin++)
        {
            var magnitude = Math.Sqrt(real[bin] * real[bin] +
                                      imaginary[bin] * imaginary[bin]);
            magnitudes[bin] = (float)magnitude;
            sum += magnitude;
            weighted += magnitude * bin * rate / fftSize;
        }
        centroid = sum > 1e-12 ? (float)(weighted / sum) : 0f;
        return magnitudes;
    }

    private static float SpectralFlux(float[] previous, float[] current)
    {
        var count = Mathf.Min(previous.Length, current.Length);
        double difference = 0d;
        double reference = 0d;
        for (var index = 0; index < count; index++)
        {
            var delta = Mathf.Max(0f, current[index] - previous[index]);
            difference += delta * delta;
            reference += previous[index] * previous[index];
        }
        return reference > 1e-12
            ? Mathf.Sqrt((float)(difference / reference)) : 0f;
    }

    private static float StandardDeviation(IList<float> values)
    {
        if (values == null || values.Count < 2) return 0f;
        var mean = values.Average();
        double sum = 0d;
        foreach (var value in values)
        {
            var delta = value - mean;
            sum += delta * delta;
        }
        return Mathf.Sqrt((float)(sum / values.Count));
    }

    private static string BuildStableLoopMetadata(StableOLoopRegion region,
        float rootF0, float detectedPeak, float confidence, int divider,
        int rate, float sourceDuration)
    {
        var csv = new StringBuilder();
        csv.AppendLine("sourceDurationSeconds,wholeClipCorrectedRootF0," +
                       "detectedLoopRootF0,sourcePeriodSamples," +
                       "rootAutocorrelation,doubledPeriodAutocorrelation," +
                       "detectedPeak,rootConfidence,harmonicDivider," +
                       "analysisStartSeconds,analysisEndSeconds," +
                       "loopStartSeconds,loopEndSeconds,loopDurationMs," +
                       "crossfadeMs,f0StdCents,rmsStdDb," +
                       "spectralCentroidStd,spectralFlux," +
                       "voicedConfidence,waveformDifference," +
                       "slopeDifference,shortSourceFallback");
        csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "{0:0.000000},{1:0.000},{2:0.000},{3:0.000}," +
            "{4:0.000000},{5:0.000000},{6:0.000},{7:0.000000},{8}," +
            "{9:0.000000},{10:0.000000},{11:0.000000},{12:0.000000}," +
            "{13:0.000},{14:0.000},{15:0.000},{16:0.000}," +
            "{17:0.000},{18:0.000000},{19:0.000000},{20:0.000000}," +
            "{21:0.000000},{22}",
            sourceDuration, rootF0, region.detectedLoopRootF0,
            region.sourcePeriodSamples, region.rootAutocorrelation,
            region.doubledPeriodAutocorrelation, detectedPeak, confidence,
            divider,
            region.analysisStartFrame / (float)rate,
            region.analysisEndFrame / (float)rate,
            region.loopStartFrame / (float)rate,
            region.loopEndFrame / (float)rate,
            (region.loopEndFrame - region.loopStartFrame) * 1000f / rate,
            region.crossfadeFrames * 1000f / rate,
            region.f0StdCents, region.rmsStdDb,
            region.spectralCentroidStd, region.spectralFlux,
            region.voicedConfidence, region.waveformDifference,
            region.slopeDifference,
            region.shortSourceFallback ? "true" : "false"));
        return csv.ToString();
    }

    private static string BuildRawPeriodDebug(StableOLoopRegion region,
        int rate, string[] names, float[][] buffers, int channels,
        float[] targets)
    {
        var csv = new StringBuilder();
        csv.AppendLine("testName,detectedLoopRootF0,sourcePeriodSamples," +
                       "targetF0,expectedTargetPeriodSamples," +
                       "actualRenderedPeriodSamples,actualRenderedF0," +
                       "pitchRatio,rawFundamentalPeriod," +
                       "rawLowestStableSpectralComponent," +
                       "expectedTargetF0,harmonicFoldedF0," +
                       "rawAutocorrelation,doubledPeriodAutocorrelation");
        for (var index = 0; index < names.Length; index++)
        {
            var mono = ToMono(buffers[index], channels);
            var start = Mathf.Min(mono.Length - 2,
                Mathf.RoundToInt(.2f * rate));
            var end = Mathf.Min(mono.Length,
                start + Mathf.RoundToInt(.35f * rate));
            float rawPeriod;
            float rawCorrelation;
            float doubledCorrelation;
            var rawF0 = DetectShortestStableRoot(mono, rate, start, end,
                out rawPeriod, out rawCorrelation,
                out doubledCorrelation);
            var spectralF0 = FindLowestStableSpectralComponent(mono, rate,
                start, Mathf.Min(Mathf.RoundToInt(.5f * rate),
                    mono.Length - start));
            var folded = rawF0 > targets[index] * 1.5f
                ? rawF0 * .5f : rawF0;
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000},{2:0.000},{3:0.000},{4:0.000}," +
                "{5:0.000},{6:0.000},{7:0.000000},{8:0.000}," +
                "{9:0.000},{10:0.000},{11:0.000},{12:0.000000}," +
                "{13:0.000000}", names[index],
                region.detectedLoopRootF0, region.sourcePeriodSamples,
                targets[index], rate / targets[index], rawPeriod, rawF0,
                targets[index] / region.detectedLoopRootF0, rawPeriod,
                spectralF0, targets[index], folded, rawCorrelation,
                doubledCorrelation));
        }
        return csv.ToString();
    }

    private static float FindLowestStableSpectralComponent(float[] mono,
        int rate, int start, int length)
    {
        start = Mathf.Clamp(start, 0, mono.Length - 2);
        length = Mathf.Clamp(length, 2, mono.Length - start);
        const int minimumFrequency = 60;
        const int maximumFrequency = 500;
        var amplitudes = new float[maximumFrequency + 1];
        var maximum = 0f;
        var windowed = new double[length];
        for (var index = 0; index < length; index++)
        {
            var window = .5d - .5d * Math.Cos(Math.PI * 2d * index /
                                             Math.Max(1, length - 1));
            windowed[index] = mono[start + index] * window;
        }
        for (var frequency = minimumFrequency;
             frequency <= maximumFrequency; frequency++)
        {
            var angular = Math.PI * 2d * frequency / rate;
            var coefficient = 2d * Math.Cos(angular);
            double previous = 0d;
            double previousPrevious = 0d;
            for (var index = 0; index < length; index++)
            {
                var current = windowed[index] + coefficient * previous -
                              previousPrevious;
                previousPrevious = previous;
                previous = current;
            }
            var power = previousPrevious * previousPrevious +
                        previous * previous - coefficient * previous *
                        previousPrevious;
            amplitudes[frequency] = Mathf.Sqrt(Mathf.Max(0f, (float)power));
            maximum = Mathf.Max(maximum, amplitudes[frequency]);
        }
        var threshold = maximum * .06f;
        for (var frequency = minimumFrequency + 1;
             frequency < maximumFrequency; frequency++)
            if (amplitudes[frequency] >= threshold &&
                amplitudes[frequency] >= amplitudes[frequency - 1] &&
                amplitudes[frequency] >= amplitudes[frequency + 1])
                return frequency;
        var best = minimumFrequency;
        for (var frequency = minimumFrequency + 1;
             frequency <= maximumFrequency; frequency++)
            if (amplitudes[frequency] > amplitudes[best]) best = frequency;
        return best;
    }

    private static void AppendSustainStability(StringBuilder csv,
        StringBuilder summary, string name, float[] samples, int channels,
        int rate, float targetF0)
    {
        var mono = ToMono(samples, channels);
        var hop = Mathf.Max(1, Mathf.RoundToInt(.01f * rate));
        var window = Mathf.Max(hop + 2, Mathf.RoundToInt(.05f * rate));
        var start = Mathf.RoundToInt(.15f * rate);
        var end = mono.Length - Mathf.RoundToInt(.15f * rate);
        var cents = new List<float>();
        var rmsValues = new List<float>();
        var centroids = new List<float>();
        var spectralFrames = new List<float[]>();
        for (var frame = start; frame + window <= end; frame += hop)
        {
            float pitchConfidence;
            var measured = EstimatePitchAt(mono, rate, frame, window,
                targetF0, out pitchConfidence);
            var deviation = measured > 0f
                ? 1200f * Mathf.Log(measured / targetF0, 2f) : 0f;
            var rms = RmsDb(mono, frame, window);
            float centroid;
            var spectrum = SpectrumAt(mono, rate, frame, window,
                out centroid);
            var flux = spectralFrames.Count > 0
                ? SpectralFlux(spectralFrames[spectralFrames.Count - 1],
                    spectrum) : 0f;
            spectralFrames.Add(spectrum);
            if (measured > 0f && pitchConfidence >= .35f)
                cents.Add(deviation);
            rmsValues.Add(rms);
            centroids.Add(centroid);
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2:0.000},{3:0.000},{4:0.000}," +
                "{5:0.000},{6:0.000000}", name, frame / (float)rate,
                measured, deviation, rms, centroid, flux));
        }
        float slowFrequency;
        float slowCorrelation;
        FindSlowModulation(rmsValues, .01f, out slowFrequency,
            out slowCorrelation);
        summary.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "{0},{1:0.000},{2:0.000},{3:0.000},{4:0.000}," +
            "{5:0.000},{6:0.000000}", name, targetF0,
            StandardDeviation(cents), StandardDeviation(rmsValues),
            StandardDeviation(centroids), slowFrequency,
            slowCorrelation));
    }

    private static void FindSlowModulation(IList<float> values,
        float hopSeconds, out float frequency, out float correlation)
    {
        frequency = 0f;
        correlation = 0f;
        if (values == null || values.Count < 40) return;
        // Sub-tenth-dB numerical ripple is far below the acceptance threshold
        // and should not be reported as an audible slow modulation merely
        // because its tiny residual happens to be periodic.
        if (StandardDeviation(values) < .1f) return;
        var mean = values.Average();
        double energy = 0d;
        foreach (var value in values)
        {
            var delta = value - mean;
            energy += delta * delta;
        }
        if (energy <= 1e-12) return;
        var minimumLag = Mathf.Max(1, Mathf.RoundToInt(1f /
            (8f * hopSeconds)));
        var maximumLag = Mathf.Min(values.Count / 2,
            Mathf.RoundToInt(1f / (3f * hopSeconds)));
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            double cross = 0d;
            double left = 0d;
            double right = 0d;
            for (var index = lag; index < values.Count; index++)
            {
                var a = values[index] - mean;
                var b = values[index - lag] - mean;
                cross += a * b;
                left += a * a;
                right += b * b;
            }
            var denominator = Math.Sqrt(left * right);
            var value = denominator > 1e-12
                ? (float)(cross / denominator) : 0f;
            if (value <= correlation) continue;
            correlation = value;
            frequency = 1f / (lag * hopSeconds);
        }
    }

    private static void BuildContinuousPitchTrajectory(
        ContinuousPhrase phrase, float rootF0, float globalMedianF0,
        float globalOffsetSemitones, bool useOriginalPitch,
        out List<PitchPoint> envelope,
        out List<ContinuousPitchSample> samples)
    {
        envelope = new List<PitchPoint>();
        samples = new List<ContinuousPitchSample>();
        const float hop = .015f;
        const float smoothingSeconds = .025f;
        var duration = phrase.endTime - phrase.startTime;
        var smoothedLog = Mathf.Log(Mathf.Max(70f, globalMedianF0));
        var first = true;
        for (var time = 0f; time < duration + hop * .5f; time += hop)
        {
            var absoluteTime = phrase.startTime + Mathf.Min(time, duration);
            var inputF0 = PitchCurveValueAt(phrase.pitchCurve, absoluteTime,
                true, globalMedianF0);
            var detectedF0 = PitchCurveValueAt(phrase.pitchCurve, absoluteTime,
                false, globalMedianF0);
            var detectedLog = Mathf.Log(Mathf.Max(70f, detectedF0));
            var alpha = 1f - Mathf.Exp(-hop / smoothingSeconds);
            smoothedLog = first ? detectedLog : Mathf.Lerp(smoothedLog,
                detectedLog, alpha);
            first = false;
            var smoothedF0 = Mathf.Exp(smoothedLog);
            var renderF0 = (useOriginalPitch ? smoothedF0 : globalMedianF0) *
                Mathf.Pow(2f, globalOffsetSemitones / 12f);
            var semitones = 12f * Mathf.Log(renderF0 / rootF0, 2f);
            var ratio = renderF0 / rootF0;
            envelope.Add(new PitchPoint
            {
                timeOffset = Mathf.Min(time, duration),
                pitchHz = inputF0,
                renderPitchHz = smoothedF0,
                semitoneOffset = semitones,
                targetOutputPitchHz = renderF0
            });
            samples.Add(new ContinuousPitchSample
            {
                time = Mathf.Min(time, duration),
                inputF0 = inputF0,
                smoothedF0 = smoothedF0,
                ratio = ratio
            });
        }
        if (envelope.Count == 1)
        {
            envelope.Add(new PitchPoint
            {
                timeOffset = duration,
                pitchHz = envelope[0].pitchHz,
                renderPitchHz = envelope[0].renderPitchHz,
                semitoneOffset = envelope[0].semitoneOffset,
                targetOutputPitchHz = envelope[0].targetOutputPitchHz
            });
        }
    }

    private static float PitchCurveValueAt(List<VocalPitchPoint> points,
        float time, bool raw, float fallback)
    {
        if (points == null || points.Count == 0) return fallback;
        var firstValue = PitchPointValue(points[0], raw);
        if (time <= points[0].time) return firstValue > 0f
            ? firstValue : fallback;
        for (var index = 1; index < points.Count; index++)
        {
            var next = points[index];
            if (time > next.time) continue;
            var previous = points[index - 1];
            var previousValue = PitchPointValue(previous, raw);
            var nextValue = PitchPointValue(next, raw);
            if (previousValue <= 0f) previousValue = nextValue;
            if (nextValue <= 0f) nextValue = previousValue;
            if (previousValue <= 0f || nextValue <= 0f) return fallback;
            var blend = Mathf.InverseLerp(previous.time, next.time, time);
            return Mathf.Exp(Mathf.Lerp(Mathf.Log(previousValue),
                Mathf.Log(nextValue), blend));
        }
        var lastValue = PitchPointValue(points[points.Count - 1], raw);
        return lastValue > 0f ? lastValue : fallback;
    }

    private static float PitchPointValue(VocalPitchPoint point, bool raw)
    {
        if (point == null) return 0f;
        if (raw && point.rawDetectedPitchHz > 0f)
            return point.rawDetectedPitchHz;
        if (point.detectedPitchHz > 0f) return point.detectedPitchHz;
        return point.pitchHz;
    }

    private static float SoftArticulationAt(ContinuousPhrase phrase,
        float localTime)
    {
        var modulation = 1f;
        const float preDip = .008f;
        const float recovery = .028f;
        for (var index = 1; index < phrase.syllables.Count; index++)
        {
            var onset = phrase.syllables[index].startTime - phrase.startTime;
            var delta = localTime - onset;
            if (delta < -preDip || delta > recovery) continue;
            var value = delta < 0f
                ? Mathf.Lerp(1f, .78f, Mathf.SmoothStep(0f, 1f,
                    (delta + preDip) / preDip))
                : Mathf.Lerp(.78f, 1f, Mathf.SmoothStep(0f, 1f,
                    delta / recovery));
            modulation = Mathf.Min(modulation, value);
        }
        return modulation;
    }

    private static void AppendContinuousVoiceState(StringBuilder csv,
        ContinuousPhrase phrase, List<ContinuousPitchSample> pitchSamples,
        float[] amplitude, bool useArticulation, float loopStartSeconds,
        float loopDurationSeconds, int rate)
    {
        for (var index = 0; index < pitchSamples.Count; index++)
        {
            var sample = pitchSamples[index];
            var amplitudeIndex = Mathf.Clamp(Mathf.RoundToInt(sample.time *
                rate), 0, Mathf.Max(0, amplitude.Length - 1));
            var inputAmplitude = amplitude.Length > 0
                ? amplitude[amplitudeIndex] : 1f;
            var articulation = useArticulation
                ? SoftArticulationAt(phrase, sample.time) : 1f;
            var playbackPosition = loopStartSeconds +
                (loopDurationSeconds > 0f
                    ? sample.time % loopDurationSeconds : 0f);
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0:0.000000},{1},O-P{1},{2:0.000000},{3}," +
                "{4:0.000},{5:0.000},{6:0.000000},{7:0.000000}," +
                "{8:0.000000},{9:0.000000}",
                phrase.startTime + sample.time, phrase.index,
                playbackPosition, index == 0 ? "true" : "false",
                sample.inputF0, sample.smoothedF0, sample.ratio,
                inputAmplitude, inputAmplitude * articulation,
                articulation));
        }
    }

    private static float[] BuildSourceAmplitudeEnvelope(float[] source,
        int channels, int rate, VocalRegion region, float outputDuration)
    {
        if (source == null || source.Length == 0 || channels <= 0 ||
            rate <= 0 || region == null) return null;
        var frames = Mathf.Max(1, Mathf.RoundToInt(outputDuration * rate));
        var envelope = new float[frames];
        var sourceFrames = source.Length / channels;
        for (var frame = 0; frame < frames; frame++)
        {
            var time = region.startTime + frame / (float)rate;
            var sourceFrame = Mathf.Clamp(Mathf.RoundToInt(time * rate), 0,
                sourceFrames - 1);
            var value = 0f;
            for (var channel = 0; channel < channels; channel++)
                value += Mathf.Abs(source[sourceFrame * channels + channel]);
            envelope[frame] = value / channels;
        }
        var smoothing = Mathf.Max(1, Mathf.RoundToInt(.012f * rate));
        var alpha = 1f / smoothing;
        for (var frame = 1; frame < frames; frame++)
            envelope[frame] = Mathf.Lerp(envelope[frame - 1],
                envelope[frame], alpha);
        for (var frame = frames - 2; frame >= 0; frame--)
            envelope[frame] = Mathf.Lerp(envelope[frame + 1],
                envelope[frame], alpha);
        var articulationEnvelope = (float[])envelope.Clone();
        var phraseEnvelope = (float[])envelope.Clone();
        var phraseAlpha = 1f / Mathf.Max(1,
            Mathf.RoundToInt(.06f * rate));
        for (var frame = 1; frame < frames; frame++)
            phraseEnvelope[frame] = Mathf.Lerp(phraseEnvelope[frame - 1],
                phraseEnvelope[frame], phraseAlpha);
        for (var frame = frames - 2; frame >= 0; frame--)
            phraseEnvelope[frame] = Mathf.Lerp(phraseEnvelope[frame + 1],
                phraseEnvelope[frame], phraseAlpha);
        for (var frame = 0; frame < frames; frame++)
            envelope[frame] = Mathf.Lerp(phraseEnvelope[frame],
                articulationEnvelope[frame], .65f);
        var ordered = envelope.OrderBy(value => value).ToArray();
        var reference = ordered[Mathf.Clamp(Mathf.RoundToInt(
            (ordered.Length - 1) * .85f), 0, ordered.Length - 1)];
        reference = Mathf.Max(.0001f, reference);
        for (var frame = 0; frame < frames; frame++)
            envelope[frame] = Mathf.Clamp(envelope[frame] / reference,
                .08f, 1.35f);
        return envelope;
    }

    private static void MeasureEnvelopeMatch(float[] sourceEnvelope,
        float[] rendered, int channels, int rate, out float sourcePeakTime,
        out float previousValleyTime, out float amplitudeDropDb,
        out float renderedPeakTime, out float correlation)
    {
        sourcePeakTime = 0f;
        previousValleyTime = 0f;
        amplitudeDropDb = 0f;
        renderedPeakTime = 0f;
        correlation = 0f;
        if (sourceEnvelope == null || sourceEnvelope.Length == 0 ||
            rendered == null || rendered.Length == 0 || channels <= 0)
            return;
        var frames = Mathf.Min(sourceEnvelope.Length,
            rendered.Length / channels);
        var renderedEnvelope = new float[frames];
        var smoothing = Mathf.Max(1, Mathf.RoundToInt(.012f * rate));
        var alpha = 1f / smoothing;
        for (var frame = 0; frame < frames; frame++)
        {
            var value = 0f;
            for (var channel = 0; channel < channels; channel++)
                value += Mathf.Abs(rendered[frame * channels + channel]);
            value /= channels;
            renderedEnvelope[frame] = frame == 0 ? value : Mathf.Lerp(
                renderedEnvelope[frame - 1], value, alpha);
        }
        var sourcePeak = 0;
        var renderedPeak = 0;
        for (var frame = 1; frame < frames; frame++)
        {
            if (sourceEnvelope[frame] > sourceEnvelope[sourcePeak])
                sourcePeak = frame;
            if (renderedEnvelope[frame] > renderedEnvelope[renderedPeak])
                renderedPeak = frame;
        }
        var valley = 0;
        for (var frame = 1; frame <= sourcePeak; frame++)
            if (sourceEnvelope[frame] < sourceEnvelope[valley]) valley = frame;
        sourcePeakTime = sourcePeak / (float)rate;
        renderedPeakTime = renderedPeak / (float)rate;
        previousValleyTime = valley / (float)rate;
        amplitudeDropDb = 20f * Mathf.Log10(Mathf.Max(.001f,
            sourceEnvelope[valley]) / Mathf.Max(.001f,
            sourceEnvelope[sourcePeak]));
        var sourceMean = 0f;
        var renderedMean = 0f;
        for (var frame = 0; frame < frames; frame++)
        {
            sourceMean += sourceEnvelope[frame];
            renderedMean += renderedEnvelope[frame];
        }
        sourceMean /= frames;
        renderedMean /= frames;
        double cross = 0d;
        double sourceEnergy = 0d;
        double renderedEnergy = 0d;
        for (var frame = 0; frame < frames; frame++)
        {
            var sourceValue = sourceEnvelope[frame] - sourceMean;
            var renderedValue = renderedEnvelope[frame] - renderedMean;
            cross += sourceValue * renderedValue;
            sourceEnergy += sourceValue * sourceValue;
            renderedEnergy += renderedValue * renderedValue;
        }
        correlation = sourceEnergy > 0d && renderedEnergy > 0d
            ? Mathf.Clamp((float)(cross / Math.Sqrt(sourceEnergy *
                renderedEnergy)), -1f, 1f) : 0f;
    }

    private static float[] FitEventBufferToDuration(float[] audio,
        int channels, int rate, float duration)
    {
        if (channels <= 0 || rate <= 0) return audio;
        var targetFrames = Mathf.Max(1, Mathf.RoundToInt(duration * rate));
        var fitted = new float[targetFrames * channels];
        if (audio != null)
            Array.Copy(audio, fitted, Mathf.Min(audio.Length, fitted.Length));
        return fitted;
    }

    private static float[] ExtractStableVowel(float[] source, int channels,
        int rate, float duration)
    {
        if (source == null || source.Length == 0 || channels <= 0) return source;
        var sourceFrames = source.Length / channels;
        var wantedFrames = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.Clamp(duration, .08f, .12f) * rate), 1, sourceFrames);
        var center = sourceFrames / 2;
        var start = Mathf.Clamp(center - wantedFrames / 2, 0,
            sourceFrames - wantedFrames);
        var stable = new float[wantedFrames * channels];
        Array.Copy(source, start * channels, stable, 0, stable.Length);
        return stable;
    }

    private static void ApplyPerceptualPitchBalance(float[] samples,
        int channels, int rate)
    {
        if (samples == null || channels <= 0 || rate <= 0) return;
        var lp55 = new float[channels];
        var lp4 = new float[channels];
        var lp2 = new float[channels];
        var a55 = 1f - Mathf.Exp(-2f * Mathf.PI * 5500f / rate);
        var a4 = 1f - Mathf.Exp(-2f * Mathf.PI * 4000f / rate);
        var a2 = 1f - Mathf.Exp(-2f * Mathf.PI * 2000f / rate);
        for (var index = 0; index < samples.Length; index++)
        {
            var channel = index % channels;
            var value = samples[index];
            lp55[channel] += a55 * (value - lp55[channel]);
            lp4[channel] += a4 * (value - lp4[channel]);
            lp2[channel] += a2 * (value - lp2[channel]);
            samples[index] = lp55[channel] -
                (lp4[channel] - lp2[channel]) * .18f;
        }
    }

    private static OIIAVocalizerSettings Sanitize(
        OIIAVocalizerSettings source)
    {
        source = source ?? new OIIAVocalizerSettings();
        var minimumDuration = Mathf.Clamp(FiniteOr(
            source.minimumPlaybackDurationSeconds, .08f), .06f, .12f);
        var maximumDuration = Mathf.Clamp(FiniteOr(
            source.maximumPlaybackDurationSeconds, .30f), minimumDuration,
            .32f);
        return new OIIAVocalizerSettings
        {
            globalPitchOffsetSemitones = Mathf.Clamp(FiniteOr(
                source.globalPitchOffsetSemitones, -5f), -9f, 0f),
            melodyFollowAmount = Mathf.Clamp(FiniteOr(
                source.melodyFollowAmount, 2f), 0f, 2.2f),
            melodyReadability = Mathf.Clamp01(FiniteOr(
                source.melodyReadability, .65f)),
            slowPhonemeSwitch = source.slowPhonemeSwitch,
            phraseBasedRendering = source.phraseBasedRendering,
            useSourceAmplitudeEnvelope = source.useSourceAmplitudeEnvelope,
            minimumOnsetIntervalSeconds = Mathf.Clamp(FiniteOr(
                source.minimumOnsetIntervalSeconds, .12f), .09f, .13f),
            maximumSyllableDurationSeconds = Mathf.Clamp(FiniteOr(
                source.maximumSyllableDurationSeconds, .60f), .35f, .8f),
            continuationValleyThreshold = Mathf.Clamp01(FiniteOr(
                source.continuationValleyThreshold, .82f)),
            splitSustainTails = source.splitSustainTails,
            fixedPitchArticulationDebug = source.fixedPitchArticulationDebug,
            minimumPhonemeHoldSeconds = Mathf.Clamp(FiniteOr(
                source.minimumPhonemeHoldSeconds, .22f), .2f, .4f),
            maximumPhonemeHoldSeconds = Mathf.Clamp(FiniteOr(
                source.maximumPhonemeHoldSeconds, .60f), .35f, .7f),
            minimumPitchShiftSemitones = Mathf.Clamp(FiniteOr(
                source.minimumPitchShiftSemitones, -18f), -24f, -1f),
            maximumPitchShiftSemitones = Mathf.Clamp(FiniteOr(
                source.maximumPitchShiftSemitones, 18f), 0f, 24f),
            minimumPlaybackRatio = Mathf.Clamp(FiniteOr(
                source.minimumPlaybackRatio, .5f), .5f, 1f),
            maximumPlaybackRatio = Mathf.Clamp(FiniteOr(
                source.maximumPlaybackRatio, 2f), 1f, 2f),
            minimumPlaybackDurationSeconds = minimumDuration,
            maximumPlaybackDurationSeconds = maximumDuration,
            phonemeOverlapSeconds = Mathf.Clamp(FiniteOr(
                source.phonemeOverlapSeconds, .025f), .012f, .025f),
            protectedAttackSeconds = Mathf.Clamp(FiniteOr(
                source.protectedAttackSeconds, .035f), .02f, .05f),
            oOriginalReleaseSeconds = Mathf.Clamp(FiniteOr(
                source.oOriginalReleaseSeconds, .05f), .04f, .1f),
            iOriginalReleaseSeconds = Mathf.Clamp(FiniteOr(
                source.iOriginalReleaseSeconds, .08f), .04f, .1f),
            aOriginalReleaseSeconds = Mathf.Clamp(FiniteOr(
                source.aOriginalReleaseSeconds, .08f), .04f, .1f),
            attackBodyCrossfadeSeconds = Mathf.Clamp(FiniteOr(
                source.attackBodyCrossfadeSeconds, .015f), .01f, .02f),
            bodyReleaseCrossfadeSeconds = Mathf.Clamp(FiniteOr(
                source.bodyReleaseCrossfadeSeconds, .022f), .015f, .03f),
            minimumTimeStretchRatio = Mathf.Clamp(FiniteOr(
                source.minimumTimeStretchRatio, .8f), .7f, 1f),
            maximumTimeStretchRatio = Mathf.Clamp(FiniteOr(
                source.maximumTimeStretchRatio, 2.5f), 1f, 2.5f),
            stablePitchEdgeTrimSeconds = Mathf.Clamp(FiniteOr(
                source.stablePitchEdgeTrimSeconds, .025f), 0f, .08f),
            attackFadeSeconds = Mathf.Clamp(FiniteOr(
                source.attackFadeSeconds, .01f), .005f, .015f),
            releaseSeconds = Mathf.Clamp(FiniteOr(
                source.releaseSeconds, .04f), .02f, .05f),
            outputGain = Mathf.Clamp(FiniteOr(source.outputGain, 1f), 0f, 2f),
            tailPitchStartRatio = Mathf.Clamp(FiniteOr(
                source.tailPitchStartRatio, .65f), .6f, .7f),
            tailPitchOffsetClampSemitones = Mathf.Clamp(FiniteOr(
                source.tailPitchOffsetClampSemitones, 3f), .5f, 3f),
            pitchCurveFollowAmount = Mathf.Clamp(FiniteOr(
                source.pitchCurveFollowAmount, .25f), 0f, 1f),
            pitchCurveOffsetClampSemitones = Mathf.Clamp(FiniteOr(
                source.pitchCurveOffsetClampSemitones, 2f), .25f, 4f),
            pitchCurveMedianWindow = Mathf.Clamp(
                source.pitchCurveMedianWindow, 5, 9) | 1,
            pitchCurveSmoothingSeconds = Mathf.Clamp(FiniteOr(
                source.pitchCurveSmoothingSeconds, .14f), .1f, .18f),
            pitchCurveIgnoreAttackSeconds = Mathf.Clamp(FiniteOr(
                source.pitchCurveIgnoreAttackSeconds, .04f), 0f, .08f),
            pitchCurveIgnoreReleaseSeconds = Mathf.Clamp(FiniteOr(
                source.pitchCurveIgnoreReleaseSeconds, .03f), 0f, .08f),
            maxPitchChangeSemitonesPerSecond = Mathf.Clamp(FiniteOr(
                source.maxPitchChangeSemitonesPerSecond, 8f), 1f, 12f),
            singlePhonemeMelodyDebug = source.singlePhonemeMelodyDebug
        };
    }

    private static float ReleaseSecondsForPhoneme(
        OIIAVocalizerSettings settings, int phoneme)
    {
        if (phoneme == 1) return settings.iOriginalReleaseSeconds;
        if (phoneme == 2) return settings.aOriginalReleaseSeconds;
        return settings.oOriginalReleaseSeconds;
    }

    private static float[] RenderEventAudio(int outputChannels,
        int outputRate, float targetDuration, float amplitude, float[] source,
        int sourceChannels, int sourceRate, float semitones,
        float durationReferenceSemitones, bool forceExactDuration,
        int durationReferenceFrames,
        List<PitchPoint> pitchEnvelope,
        float originalReleaseSeconds,
        float[] sourceAmplitudeEnvelope,
        float attackFloor,
        float releaseFloor,
        OIIAVocalizerSettings settings, out float actualDuration,
        out float timeStretchRatio)
    {
        var sourceFrames = source.Length / sourceChannels;
        var sampleRateStep = sourceRate / (double)outputRate;
        var baseFrames = Mathf.Max(1, Mathf.CeilToInt(
            sourceFrames / (float)sampleRateStep));
        if (sourceFrames <= 1 || baseFrames <= 1)
        {
            actualDuration = 0f;
            timeStretchRatio = 0f;
            return null;
        }

        // Stage 1: sample-rate conversion only. No pitch mapping is applied.
        var sourceAtOutputRate = new float[baseFrames * outputChannels];
        for (var frame = 0; frame < baseFrames; frame++)
            for (var channel = 0; channel < outputChannels; channel++)
                sourceAtOutputRate[frame * outputChannels + channel] =
                    Sample(source, sourceChannels, sourceFrames,
                        frame * sampleRateStep, channel);

        var requestedFrames = Mathf.Max(1,
            Mathf.RoundToInt(targetDuration * outputRate));
        var attackFrames = Mathf.Clamp(Mathf.RoundToInt(
            settings.protectedAttackSeconds * outputRate), 1,
            Mathf.Min(baseFrames, requestedFrames));
        var originalReleaseFrames = Mathf.Clamp(Mathf.RoundToInt(
            originalReleaseSeconds * outputRate), 1,
            Mathf.Max(1, baseFrames - 1));
        var targetFrames = requestedFrames;
        timeStretchRatio = targetFrames / (float)baseFrames;

        float[] durationMatched;
        if (targetFrames == baseFrames)
        {
            durationMatched = sourceAtOutputRate;
            timeStretchRatio = 1f;
        }
        else
        {
            durationMatched = TimeStretchProtectedEdges(sourceAtOutputRate,
                outputChannels, outputRate, targetFrames, attackFrames,
                originalReleaseFrames,
                Mathf.RoundToInt(settings.attackBodyCrossfadeSeconds *
                                 outputRate),
                Mathf.RoundToInt(settings.bodyReleaseCrossfadeSeconds *
                                 outputRate));
        }

        // Stage 2: duration-preserving pitch shift. This is deliberately the
        // final DSP stage, so WSOLA cannot pull the mapped pitch back.
        var rendered = PitchShiftPreservingDuration(durationMatched,
            outputChannels, outputRate, semitones, pitchEnvelope);
        var count = rendered.Length / outputChannels;
        var fadeInFrames = Mathf.Min(count / 2,
            Mathf.RoundToInt(settings.attackFadeSeconds * outputRate));
        var releaseFrames = Mathf.Min(count / 2,
            Mathf.RoundToInt(settings.releaseSeconds * outputRate));
        var carrierEnvelope = sourceAmplitudeEnvelope != null
            ? BuildNormalizedCarrierEnvelope(rendered, outputChannels,
                outputRate) : null;
        var gain = Mathf.Clamp(amplitude * 4f, .16f, 1f) *
                   settings.outputGain;
        for (var relative = 0; relative < count; relative++)
        {
            var fadeIn = fadeInFrames > 0
                ? Mathf.Clamp01(relative / (float)fadeInFrames) : 1f;
            var fadeOut = releaseFrames > 0
                ? Mathf.Clamp01((count - 1 - relative) /
                                (float)releaseFrames) : 1f;
            var equalPowerRelease = Mathf.Sin(fadeOut * Mathf.PI * .5f);
            var attackGain = Mathf.Lerp(Mathf.Clamp01(attackFloor), 1f,
                Mathf.SmoothStep(0f, 1f, fadeIn));
            var releaseGain = Mathf.Lerp(Mathf.Clamp01(releaseFloor), 1f,
                equalPowerRelease);
            var envelope = attackGain * releaseGain;
            var sourceGain = sourceAmplitudeEnvelope != null &&
                             sourceAmplitudeEnvelope.Length > 0
                ? sourceAmplitudeEnvelope[Mathf.Clamp(Mathf.RoundToInt(
                    relative / (float)Mathf.Max(1, count - 1) *
                    (sourceAmplitudeEnvelope.Length - 1)), 0,
                    sourceAmplitudeEnvelope.Length - 1)] : 1f;
            var carrierGain = carrierEnvelope != null &&
                              carrierEnvelope.Length > 0
                ? carrierEnvelope[Mathf.Clamp(relative, 0,
                    carrierEnvelope.Length - 1)] : 1f;
            var envelopeCorrection = sourceAmplitudeEnvelope != null
                ? Mathf.Clamp(sourceGain / Mathf.Max(.08f, carrierGain),
                    .25f, 4f) : 1f;
            for (var channel = 0; channel < outputChannels; channel++)
                rendered[relative * outputChannels + channel] *=
                    envelope * envelopeCorrection * gain;
        }
        actualDuration = count / (float)outputRate;
        return rendered;
    }

    private static float[] BuildNormalizedCarrierEnvelope(float[] samples,
        int channels, int rate)
    {
        var frames = samples.Length / Mathf.Max(1, channels);
        var envelope = new float[frames];
        var alpha = 1f / Mathf.Max(1, Mathf.RoundToInt(.012f * rate));
        for (var frame = 0; frame < frames; frame++)
        {
            var value = 0f;
            for (var channel = 0; channel < channels; channel++)
                value += Mathf.Abs(samples[frame * channels + channel]);
            value /= channels;
            envelope[frame] = frame == 0 ? value : Mathf.Lerp(
                envelope[frame - 1], value, alpha);
        }
        for (var frame = frames - 2; frame >= 0; frame--)
            envelope[frame] = Mathf.Lerp(envelope[frame + 1],
                envelope[frame], alpha);
        var ordered = envelope.OrderBy(value => value).ToArray();
        var reference = ordered.Length > 0 ? ordered[Mathf.Clamp(
            Mathf.RoundToInt((ordered.Length - 1) * .85f), 0,
            ordered.Length - 1)] : 1f;
        reference = Mathf.Max(.0001f, reference);
        for (var frame = 0; frame < frames; frame++)
            envelope[frame] /= reference;
        return envelope;
    }

    private static float[] PitchShiftPreservingDuration(float[] source,
        int channels, int rate, float fallbackSemitones,
        List<PitchPoint> envelope)
    {
        if (source == null || source.Length == 0) return source;
        var shifts = envelope != null && envelope.Count >= 3
            ? envelope.Select(point => point.semitoneOffset).ToArray()
            : new[] { fallbackSemitones };
        var versions = new float[shifts.Length][];
        var frames = source.Length / channels;
        for (var index = 0; index < shifts.Length; index++)
        {
            versions[index] = new float[source.Length];
            int code;
            SignalsmithStretchProcessor.Diagnostics diagnostics;
            if (SignalsmithStretchProcessor.Process(source, versions[index],
                    frames, channels, rate, shifts[index], 0f, 0f, false,
                    out code, out diagnostics)) continue;
            return PitchShiftPhaseVocoder(source, channels, rate,
                fallbackSemitones, envelope);
        }
        if (versions.Length == 1) return versions[0];
        var result = new float[source.Length];
        for (var frame = 0; frame < frames; frame++)
        {
            var position = frames <= 1 ? 0f : frame / (float)(frames - 1);
            var scaled = position * (versions.Length - 1);
            var first = Mathf.Min(versions.Length - 2,
                Mathf.FloorToInt(scaled));
            var second = first + 1;
            var blend = scaled - first;
            blend = Mathf.SmoothStep(0f, 1f, blend);
            var fadeOut = Mathf.Cos(blend * Mathf.PI * .5f);
            var fadeIn = Mathf.Sin(blend * Mathf.PI * .5f);
            for (var channel = 0; channel < channels; channel++)
            {
                var sample = frame * channels + channel;
                result[sample] = versions[first][sample] * fadeOut +
                                 versions[second][sample] * fadeIn;
            }
        }
        return result;
    }

    private static float[] PitchShiftPhaseVocoder(float[] source,
        int channels, int rate, float semitones,
        List<PitchPoint> pitchEnvelope = null)
    {
        if (source == null || source.Length == 0) return source;
        if ((pitchEnvelope == null || pitchEnvelope.Count == 0) &&
            Mathf.Abs(semitones) < .001f) return (float[])source.Clone();
        const int fftSize = 1024;
        const int hop = 256;
        var half = fftSize / 2;
        var frames = source.Length / channels;
        var result = new float[source.Length];

        for (var channel = 0; channel < channels; channel++)
        {
            var accumulator = new double[frames + fftSize];
            var weights = new double[frames + fftSize];
            var previousPhase = new double[half + 1];
            var synthesisPhase = new double[half + 1];
            var firstFrame = true;
            for (var start = -fftSize / 2; start < frames;
                 start += hop)
            {
                var frameTime = Mathf.Max(0f, start + fftSize * .5f) / rate;
                var frameSemitones = PitchSemitoneAt(pitchEnvelope,
                    frameTime, semitones);
                var ratio = Mathf.Pow(2f, frameSemitones / 12f);
                var real = new double[fftSize];
                var imaginary = new double[fftSize];
                for (var index = 0; index < fftSize; index++)
                {
                    var sourceFrame = start + index;
                    var sample = sourceFrame >= 0 && sourceFrame < frames
                        ? source[sourceFrame * channels + channel] : 0f;
                    var window = .5d - .5d * Math.Cos(Math.PI * 2d * index /
                                                     (fftSize - 1));
                    real[index] = sample * window;
                }
                Fft(real, imaginary, false);

                var magnitudes = new double[half + 1];
                var frequencies = new double[half + 1];
                for (var bin = 0; bin <= half; bin++)
                {
                    var magnitude = Math.Sqrt(real[bin] * real[bin] +
                                              imaginary[bin] * imaginary[bin]);
                    var phase = Math.Atan2(imaginary[bin], real[bin]);
                    var expected = Math.PI * 2d * hop * bin / fftSize;
                    var delta = phase - previousPhase[bin] - expected;
                    previousPhase[bin] = phase;
                    delta -= Math.PI * 2d * Math.Round(delta /
                                                       (Math.PI * 2d));
                    var trueBin = bin + delta * fftSize /
                                  (Math.PI * 2d * hop);
                    var destination = (int)Math.Round(bin * ratio);
                    if (destination < 0 || destination > half) continue;
                    magnitudes[destination] += magnitude;
                    frequencies[destination] += trueBin * ratio * magnitude;
                    if (firstFrame) synthesisPhase[destination] = phase;
                }

                Array.Clear(real, 0, real.Length);
                Array.Clear(imaginary, 0, imaginary.Length);
                for (var bin = 0; bin <= half; bin++)
                {
                    var magnitude = magnitudes[bin];
                    if (magnitude <= 0d) continue;
                    var trueBin = frequencies[bin] / magnitude;
                    if (!firstFrame)
                        synthesisPhase[bin] += Math.PI * 2d * hop * trueBin /
                                               fftSize;
                    real[bin] = magnitude * Math.Cos(synthesisPhase[bin]);
                    imaginary[bin] = magnitude * Math.Sin(
                        synthesisPhase[bin]);
                    if (bin <= 0 || bin >= half) continue;
                    real[fftSize - bin] = real[bin];
                    imaginary[fftSize - bin] = -imaginary[bin];
                }
                Fft(real, imaginary, true);
                for (var index = 0; index < fftSize; index++)
                {
                    var outputFrame = start + index;
                    if (outputFrame < 0 || outputFrame >= frames) continue;
                    var window = .5d - .5d * Math.Cos(Math.PI * 2d * index /
                                                     (fftSize - 1));
                    accumulator[outputFrame] += real[index] * window;
                    weights[outputFrame] += window * window;
                }
                firstFrame = false;
            }
            for (var frame = 0; frame < frames; frame++)
                result[frame * channels + channel] = (float)(
                    accumulator[frame] / Math.Max(1e-12, weights[frame]));
        }
        return result;
    }

    private static void Fft(double[] real, double[] imaginary, bool inverse)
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
            var angle = (inverse ? 1d : -1d) * Math.PI * 2d / block;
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
        if (!inverse) return;
        for (var index = 0; index < length; index++)
        {
            real[index] /= length;
            imaginary[index] /= length;
        }
    }

    private static float[] CopyFrames(float[] source, int channels,
        int frames)
    {
        frames = Mathf.Clamp(frames, 1, source.Length / channels);
        var result = new float[frames * channels];
        Array.Copy(source, result, result.Length);
        return result;
    }

    private static float[] TimeStretchProtectedEdges(float[] source,
        int channels, int rate, int targetFrames, int attackFrames,
        int releaseFrames, int attackCrossfadeFrames,
        int releaseCrossfadeFrames)
    {
        var sourceFrames = source.Length / channels;
        targetFrames = Mathf.Max(1, targetFrames);
        attackFrames = Mathf.Clamp(attackFrames, 1, sourceFrames);
        releaseFrames = Mathf.Clamp(releaseFrames, 1,
            Mathf.Max(1, sourceFrames - attackFrames));
        var result = new float[targetFrames * channels];

        // Very short Vocal events cannot contain both protected edges at
        // their configured lengths. Keep an identifiable attack and the
        // actual last samples of the original release; remove Body first.
        if (targetFrames <= attackFrames + releaseFrames)
        {
            var attackUse = Mathf.Min(attackFrames,
                Mathf.Max(1, targetFrames / 2));
            var releaseUse = Mathf.Max(0, targetFrames - attackUse);
            Array.Copy(source, 0, result, 0,
                attackUse * channels);
            if (releaseUse > 0)
                Array.Copy(source,
                    (sourceFrames - releaseUse) * channels,
                    result, attackUse * channels,
                    releaseUse * channels);
            return result;
        }

        var bodySourceStart = attackFrames;
        var bodySourceFrames = sourceFrames - attackFrames - releaseFrames;
        if (bodySourceFrames <= 1)
        {
            bodySourceStart = Mathf.Max(0, attackFrames - 1);
            bodySourceFrames = Mathf.Max(2,
                sourceFrames - releaseFrames - bodySourceStart);
        }

        var attackCrossfade = Mathf.Clamp(attackCrossfadeFrames, 1,
            Mathf.Min(attackFrames / 2,
                Mathf.Max(1, targetFrames / 4)));
        var releaseCrossfade = Mathf.Clamp(releaseCrossfadeFrames, 1,
            Mathf.Min(releaseFrames / 2,
                Mathf.Max(1, targetFrames / 4)));
        var releaseOutputStart = targetFrames - releaseFrames;
        var bodyOutputStart = attackFrames - attackCrossfade;
        var bodyOutputEnd = releaseOutputStart + releaseCrossfade;
        var bodyTargetFrames = Mathf.Max(1,
            bodyOutputEnd - bodyOutputStart);
        var stretchedBody = StretchMonotonicWsola(source, channels,
            bodySourceStart, bodySourceFrames, bodyTargetFrames, rate);

        Array.Copy(source, 0, result, 0,
            Mathf.Min(attackFrames, targetFrames) * channels);
        for (var relative = 0; relative < bodyTargetFrames; relative++)
        {
            var targetFrame = bodyOutputStart + relative;
            if (targetFrame < 0 || targetFrame >= targetFrames) continue;
            var inAttackCrossfade = targetFrame < attackFrames;
            var blend = inAttackCrossfade
                ? Mathf.Clamp01((targetFrame - bodyOutputStart + 1f) /
                                attackCrossfade)
                : 1f;
            var fadeOut = Mathf.Cos(blend * Mathf.PI * .5f);
            var fadeIn = Mathf.Sin(blend * Mathf.PI * .5f);
            for (var channel = 0; channel < channels; channel++)
            {
                var incoming = stretchedBody[
                    relative * channels + channel];
                var target = targetFrame * channels + channel;
                result[target] = inAttackCrossfade
                    ? result[target] * fadeOut + incoming * fadeIn
                    : incoming;
            }
        }

        var releaseSourceStart = sourceFrames - releaseFrames;
        for (var relative = 0; relative < releaseFrames; relative++)
        {
            var targetFrame = releaseOutputStart + relative;
            if (targetFrame < 0 || targetFrame >= targetFrames) continue;
            var inCrossfade = relative < releaseCrossfade;
            var blend = inCrossfade
                ? Mathf.Clamp01((relative + 1f) / releaseCrossfade)
                : 1f;
            var fadeOut = Mathf.Cos(blend * Mathf.PI * .5f);
            var fadeIn = Mathf.Sin(blend * Mathf.PI * .5f);
            for (var channel = 0; channel < channels; channel++)
            {
                var incoming = source[(releaseSourceStart + relative) *
                                      channels + channel];
                var target = targetFrame * channels + channel;
                result[target] = inCrossfade
                    ? result[target] * fadeOut + incoming * fadeIn
                    : incoming;
            }
        }
        return result;
    }

    private static float[] StretchMonotonicWsola(float[] source,
        int channels, int sourceStart, int sourceFrames, int targetFrames,
        int rate)
    {
        targetFrames = Mathf.Max(1, targetFrames);
        if (sourceFrames <= 2)
            return CopyFrames(source, channels,
                Mathf.Min(sourceFrames, targetFrames));
        var window = Mathf.Clamp(Mathf.RoundToInt(.04f * rate), 128,
            Mathf.Min(sourceFrames, targetFrames));
        var synthesisHop = Mathf.Max(1, window / 2);
        var grainCount = targetFrames <= window ? 1 :
            Mathf.CeilToInt((targetFrames - window) /
                            (float)synthesisHop) + 1;
        var analysisHop = grainCount > 1
            ? (sourceFrames - window) / (float)(grainCount - 1) : 0f;
        var searchRadius = Mathf.RoundToInt(.003f * rate);
        var accumulator = new float[targetFrames * channels];
        var weights = new float[targetFrames];
        var previousSource = -1;

        for (var grain = 0; grain < grainCount; grain++)
        {
            var outputPosition = grain * synthesisHop;
            var maximumSource = Mathf.Max(0, sourceFrames - window);
            var expectedSource = Mathf.Clamp(Mathf.RoundToInt(
                grain * analysisHop), 0, maximumSource);
            var sourcePosition = grain == 0
                ? expectedSource
                : BestWsolaPosition(source, channels, sourceStart,
                    sourceFrames, accumulator, weights, outputPosition,
                    expectedSource, previousSource, searchRadius,
                    synthesisHop, window);
            previousSource = sourcePosition;
            for (var frame = 0; frame < window; frame++)
            {
                var outputFrame = outputPosition + frame;
                if (outputFrame >= targetFrames) break;
                var sourceFrame = sourceStart + sourcePosition + frame;
                if (sourceFrame >= sourceStart + sourceFrames) break;
                var windowGain = Mathf.Sin(Mathf.PI *
                    (frame + .5f) / window);
                windowGain *= windowGain;
                weights[outputFrame] += windowGain;
                for (var channel = 0; channel < channels; channel++)
                    accumulator[outputFrame * channels + channel] +=
                        source[sourceFrame * channels + channel] * windowGain;
            }
        }

        var result = new float[targetFrames * channels];
        for (var frame = 0; frame < targetFrames; frame++)
        {
            var weight = Mathf.Max(.000001f, weights[frame]);
            for (var channel = 0; channel < channels; channel++)
                result[frame * channels + channel] =
                    accumulator[frame * channels + channel] / weight;
        }
        return result;
    }

    private static int BestWsolaPosition(float[] source, int channels,
        int sourceStart, int sourceFrames, float[] accumulator,
        float[] weights, int outputPosition, int expectedSource,
        int previousSource, int searchRadius, int overlap, int window)
    {
        var minimum = Mathf.Max(previousSource + 1,
            expectedSource - searchRadius);
        var maximum = Mathf.Min(sourceFrames - window,
            expectedSource + searchRadius);
        if (minimum > maximum) return Mathf.Clamp(expectedSource, 0,
            Mathf.Max(0, sourceFrames - window));
        var best = minimum;
        var bestScore = float.NegativeInfinity;
        for (var candidate = minimum; candidate <= maximum; candidate += 4)
        {
            var correlation = 0d;
            var existingEnergy = 0d;
            var candidateEnergy = 0d;
            var compared = 0;
            for (var frame = 0; frame < overlap; frame += 2)
            {
                var outputFrame = outputPosition + frame;
                if (outputFrame >= weights.Length ||
                    weights[outputFrame] <= .000001f) continue;
                var sourceFrame = sourceStart + candidate + frame;
                if (sourceFrame >= sourceStart + sourceFrames) break;
                var existing = 0f;
                var incoming = 0f;
                for (var channel = 0; channel < channels; channel++)
                {
                    existing += accumulator[outputFrame * channels + channel] /
                                weights[outputFrame];
                    incoming += source[sourceFrame * channels + channel];
                }
                existing /= channels;
                incoming /= channels;
                correlation += existing * incoming;
                existingEnergy += existing * existing;
                candidateEnergy += incoming * incoming;
                compared++;
            }
            if (compared == 0) continue;
            var score = (float)(correlation / Math.Sqrt(
                Math.Max(1e-12, existingEnergy * candidateEnergy)));
            if (score <= bestScore) continue;
            bestScore = score;
            best = candidate;
        }
        return best;
    }

    private static bool MixEvent(float[] output, int channels, int rate,
        EventPlan current, EventPlan previous, float maximumOverlapSeconds)
    {
        if (current == null || current.audio == null ||
            current.audio.Length == 0) return false;
        var outputFrames = output.Length / channels;
        var start = Mathf.Clamp(Mathf.RoundToInt(current.startTime * rate),
            0, outputFrames);
        var count = Mathf.Min(current.audio.Length / channels,
            outputFrames - start);
        var overlapFrames = 0;
        if (previous != null && previous.audio != null)
        {
            var previousEnd = Mathf.RoundToInt((previous.startTime +
                previous.actualDuration) * rate);
            overlapFrames = Mathf.Clamp(previousEnd - start, 0,
                Mathf.RoundToInt(maximumOverlapSeconds * rate));
        }
        var wrote = false;
        for (var relative = 0; relative < count; relative++)
        {
            var existingGain = 1f;
            var incomingGain = 1f;
            if (overlapFrames > 0 && relative < overlapFrames)
            {
                var blend = Mathf.Clamp01((relative + 1f) / overlapFrames);
                existingGain = Mathf.Cos(blend * Mathf.PI * .5f);
                incomingGain = Mathf.Sin(blend * Mathf.PI * .5f);
            }
            for (var channel = 0; channel < channels; channel++)
            {
                var target = (start + relative) * channels + channel;
                var incoming = current.audio[relative * channels + channel];
                output[target] = Mathf.Clamp(output[target] * existingGain +
                    incoming * incomingGain, -1f, 1f);
                wrote |= Mathf.Abs(incoming) > .000001f;
            }
        }
        return wrote;
    }

    private static List<PitchPoint> BuildPitchEnvelope(VocalRegion region,
        float phonemeRootF0, float globalMedianF0,
        float globalShiftedMedianF0, OIIAVocalizerSettings settings,
        float fallbackSemitones, float eventMedianF0, float startF0,
        float midF0, float endF0)
    {
        var envelope = new List<PitchPoint>();
        if (region == null || phonemeRootF0 <= 0f || globalMedianF0 <= 0f)
            return envelope;
        var valid = new List<VocalPitchPoint>();
        if (region.pitchCurve != null)
            foreach (var point in region.pitchCurve)
                if (PitchPointUsable(point)) valid.Add(point);
        // Three controls retain real rises, falls and tail slides without
        // asking the meme vowel to reproduce frame-level Rap jitter.
        var source = new[] { startF0, midF0, endF0 };
        var times = new[] { 0f, region.duration * .5f, region.duration };
        var eventMedian = eventMedianF0 > 0f ? eventMedianF0 :
            Median(new List<float> { startF0, midF0, endF0 });
        var rawEventOffset = 12f * Mathf.Log(eventMedian / globalMedianF0, 2f) *
                             settings.melodyFollowAmount;
        var rawEventTarget = globalShiftedMedianF0 * Mathf.Pow(2f,
            rawEventOffset / 12f);
        var rawEventSemitones = 12f * Mathf.Log(rawEventTarget /
                                                phonemeRootF0, 2f);
        // Readability is an event-relative listening aid. Add only its delta
        // to the already-correct base envelope so raw mode remains unchanged.
        var readabilityDelta = fallbackSemitones - rawEventSemitones;
        for (var index = 0; index < source.Length; index++)
        {
            var sourceF0 = source[index] > 0f ? source[index] : globalMedianF0;
            if (eventMedian > 0f && Mathf.Abs(1200f * Mathf.Log(
                    sourceF0 / eventMedian, 2f)) < 35f)
                sourceF0 = eventMedian;
            var offset = 12f * Mathf.Log(sourceF0 / globalMedianF0, 2f) *
                         settings.melodyFollowAmount;
            var targetF0 = globalShiftedMedianF0 * Mathf.Pow(2f,
                offset / 12f);
            var unclamped = 12f * Mathf.Log(targetF0 / phonemeRootF0, 2f);
            var semitones = Mathf.Clamp(unclamped + readabilityDelta,
                settings.minimumPitchShiftSemitones,
                settings.maximumPitchShiftSemitones);
            if (!IsFinite(semitones)) semitones = fallbackSemitones;
            envelope.Add(new PitchPoint
            {
                timeOffset = times[index],
                pitchHz = sourceF0,
                renderPitchHz = sourceF0,
                curveOffsetSemitones = offset,
                semitoneOffset = semitones,
                targetOutputPitchHz = phonemeRootF0 * Mathf.Pow(2f,
                    semitones / 12f)
            });
        }
        return envelope;
    }

    private static float EventPitchSummary(VocalRegion region,
        float fallback, out float startF0, out float midF0, out float endF0)
    {
        var valid = new List<VocalPitchPoint>();
        if (region?.pitchCurve != null)
            foreach (var point in region.pitchCurve)
                if (PitchPointUsable(point) && point.detectedPitchHz >= 70f &&
                    point.detectedPitchHz <= 800f)
                    valid.Add(point);
        var medianValues = new List<float>();
        foreach (var point in valid) medianValues.Add(point.detectedPitchHz);
        var median = Median(medianValues);
        if (median <= 0f) median = region != null && region.pitchHz > 0f
            ? region.pitchHz : fallback;
        // Reject octave-doubled event medians before they become absolute
        // targets. The global voiced median is a stable octave reference.
        median = CorrectPitchOctave(median, fallback);
        var startTime = region?.startTime ?? 0f;
        var duration = region?.duration ?? 0f;
        startF0 = PitchNear(valid, startTime + duration * .15f, median);
        midF0 = PitchNear(valid, startTime + duration * .50f, median);
        endF0 = PitchNear(valid, startTime + duration * .85f, median);
        startF0 = CorrectPitchOctave(startF0, median);
        midF0 = CorrectPitchOctave(midF0, median);
        endF0 = CorrectPitchOctave(endF0, median);
        return median;
    }

    private static float PitchNear(List<VocalPitchPoint> points,
        float targetTime, float fallback)
    {
        VocalPitchPoint nearest = null;
        var distance = float.PositiveInfinity;
        foreach (var point in points)
        {
            var candidate = Mathf.Abs(point.time - targetTime);
            if (candidate >= distance) continue;
            nearest = point;
            distance = candidate;
        }
        return nearest != null ? nearest.detectedPitchHz : fallback;
    }

    private static float ApplyMelodyReadability(float previousSourceF0,
        float sourceF0, float previousTargetF0, float targetF0,
        float readability)
    {
        if (previousSourceF0 <= 0f || sourceF0 <= 0f ||
            previousTargetF0 <= 0f || targetF0 <= 0f || readability <= 0f)
            return targetF0;
        var sourceDelta = 12f * Mathf.Log(sourceF0 / previousSourceF0, 2f);
        if (Mathf.Abs(sourceDelta) * 100f < 35f)
            return Mathf.Lerp(targetF0, previousTargetF0, readability);
        if (Mathf.Abs(sourceDelta) < .7f) return targetF0;
        var targetDelta = 12f * Mathf.Log(targetF0 / previousTargetF0, 2f);
        var readableMagnitude = Mathf.Max(Mathf.Abs(targetDelta), 1.5f);
        var reinforced = Mathf.Lerp(Mathf.Abs(targetDelta), readableMagnitude,
            readability) * Mathf.Sign(sourceDelta);
        return previousTargetF0 * Mathf.Pow(2f, reinforced / 12f);
    }

    private static void MatchPhonemeLoudnessAndBrightness(float[][] samples,
        AudioClip[] clips)
    {
        if (samples == null || clips == null || samples.Length < 3) return;
        var rms = new float[3];
        for (var phoneme = 0; phoneme < 3; phoneme++)
        {
            double sum = 0d;
            for (var index = 0; index < samples[phoneme].Length; index++)
                sum += samples[phoneme][index] * samples[phoneme][index];
            rms[phoneme] = Mathf.Sqrt((float)(sum /
                Mathf.Max(1, samples[phoneme].Length)));
        }
        var reference = Mathf.Max(.0001f, rms[0]);
        for (var phoneme = 0; phoneme < 3; phoneme++)
        {
            var gain = Mathf.Clamp(reference / Mathf.Max(.0001f, rms[phoneme]),
                .82f, 1.22f);
            var channels = Mathf.Max(1, clips[phoneme].channels);
            var state = new float[channels];
            var brightnessBlend = phoneme == 1 ? .14f :
                phoneme == 2 ? .10f : 0f;
            var cutoff = phoneme == 1 ? 3600f : 3000f;
            var alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff /
                                      clips[phoneme].frequency);
            for (var index = 0; index < samples[phoneme].Length; index++)
            {
                var channel = index % channels;
                var value = samples[phoneme][index] * gain;
                state[channel] += alpha * (value - state[channel]);
                samples[phoneme][index] = Mathf.Lerp(value, state[channel],
                    brightnessBlend);
            }
        }
    }

    private static void AddTailPitchPoint(List<PitchPoint> envelope,
        float time, float inputPitchHz, float renderPitchHz,
        float eventBaseSemitone, float phonemeBasePitchHz,
        float curveOffsetSemitones)
    {
        var semitone = eventBaseSemitone + curveOffsetSemitones;
        envelope.Add(new PitchPoint
        {
            timeOffset = time,
            pitchHz = inputPitchHz,
            renderPitchHz = renderPitchHz,
            curveOffsetSemitones = curveOffsetSemitones,
            semitoneOffset = semitone,
            targetOutputPitchHz = phonemeBasePitchHz *
                Mathf.Pow(2f, semitone / 12f)
        });
    }

    private static float PitchAtSampledTime(List<PitchPoint> sampled,
        float time, float fallbackPitchHz)
    {
        if (sampled == null || sampled.Count == 0) return fallbackPitchHz;
        if (time <= sampled[0].timeOffset)
            return sampled[0].renderPitchHz;
        for (var index = 1; index < sampled.Count; index++)
        {
            var next = sampled[index];
            if (time > next.timeOffset) continue;
            var previous = sampled[index - 1];
            var span = Mathf.Max(.000001f,
                next.timeOffset - previous.timeOffset);
            return Mathf.Lerp(previous.renderPitchHz, next.renderPitchHz,
                Mathf.Clamp01((time - previous.timeOffset) / span));
        }
        return sampled[sampled.Count - 1].renderPitchHz > 0f
            ? sampled[sampled.Count - 1].renderPitchHz
            : fallbackPitchHz;
    }

    private static float CorrectPitchOctave(float pitchHz, float referenceHz)
    {
        if (!IsFinite(pitchHz) || pitchHz <= 0f ||
            !IsFinite(referenceHz) || referenceHz <= 0f) return pitchHz;
        var best = pitchHz;
        var bestDistance = Mathf.Abs(12f * Mathf.Log(
            pitchHz / referenceHz, 2f));
        var multipliers = new[] { .25f, .5f, 2f, 4f };
        foreach (var multiplier in multipliers)
        {
            var candidate = pitchHz * multiplier;
            if (candidate < AudioPitchEstimatorForUnityOffline.FrequencyMin ||
                candidate > AudioPitchEstimatorForUnityOffline.FrequencyMax)
                continue;
            var distance = Mathf.Abs(12f * Mathf.Log(
                candidate / referenceHz, 2f));
            if (distance >= bestDistance) continue;
            best = candidate;
            bestDistance = distance;
        }
        return best;
    }

    private static float PitchSemitoneAt(List<PitchPoint> envelope,
        float time, float fallback)
    {
        if (envelope == null || envelope.Count == 0) return fallback;
        if (time <= envelope[0].timeOffset)
            return envelope[0].semitoneOffset;
        for (var index = 1; index < envelope.Count; index++)
        {
            var next = envelope[index];
            if (time > next.timeOffset) continue;
            var previous = envelope[index - 1];
            var span = Mathf.Max(.000001f,
                next.timeOffset - previous.timeOffset);
            return Mathf.Lerp(previous.semitoneOffset,
                next.semitoneOffset,
                Mathf.Clamp01((time - previous.timeOffset) / span));
        }
        return envelope[envelope.Count - 1].semitoneOffset;
    }

    private static void AppendPitchCurveDebug(StringBuilder csv,
        int eventIndex, List<PitchPoint> envelope, float[] audio,
        int channels, int rate, float eventStartTime)
    {
        if (csv == null || envelope == null || envelope.Count == 0 ||
            audio == null) return;
        var measured = AnalyzeOutputPitchCurve(audio, channels, rate);
        var duration = audio.Length / (float)(channels * rate);
        foreach (var point in envelope)
        {
            if (point.timeOffset > duration) continue;
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2:0.000},{3:0.000},{4:0.000}," +
                "{5:0.000},{6:0.000},{7:0.000}", eventIndex,
                eventStartTime + point.timeOffset, point.pitchHz,
                point.renderPitchHz, point.curveOffsetSemitones,
                point.targetOutputPitchHz,
                PitchAtTime(measured, point.timeOffset),
                point.semitoneOffset));
        }
    }

    private static List<VocalPitchPoint> AnalyzeOutputPitchCurve(float[] audio,
        int channels, int rate)
    {
        var points = new List<VocalPitchPoint>();
        AudioClip clip = null;
        try
        {
            clip = AudioClip.Create("oiia_curve_pitch_measurement",
                audio.Length / channels, channels, rate, false);
            if (!clip.SetData(audio, 0)) return points;
            var analysis = AudioPitchEstimatorForUnityOffline.Analyze(clip);
            if (analysis == null || analysis.regions.Count == 0) return points;
            foreach (var point in analysis.regions[0].pitchCurve)
                if (point != null && point.hasDetectedPitch &&
                    point.pitchConfidence >=
                    AudioPitchEstimatorForUnityOffline.ThresholdSrh &&
                    IsFinite(point.detectedPitchHz) &&
                    point.detectedPitchHz > 0f)
                    points.Add(point);
            return points;
        }
        finally
        {
            Destroy(clip);
        }
    }

    private static float PitchAtTime(List<VocalPitchPoint> points, float time)
    {
        if (points == null || points.Count == 0) return 0f;
        VocalPitchPoint nearest = null;
        var distance = float.PositiveInfinity;
        foreach (var point in points)
        {
            var candidate = Mathf.Abs(point.time - time);
            if (candidate >= distance) continue;
            distance = candidate;
            nearest = point;
        }
        return nearest != null && distance <= PitchCurveSampleSeconds
            ? nearest.detectedPitchHz
            : 0f;
    }

    private static float MeasureOutputPitch(float[] audio, int channels,
        int rate)
    {
        bool ignored;
        return MeasureOutputPitch(audio, channels, rate, 0f, out ignored);
    }

    private static float MeasureOutputPitch(float[] audio, int channels,
        int rate, float expectedTargetF0, out bool harmonicCorrected)
    {
        harmonicCorrected = false;
        if (audio == null || audio.Length < channels * 2) return 0f;
        AudioClip clip = null;
        try
        {
            clip = AudioClip.Create("oiia_event_pitch_measurement",
                audio.Length / channels, channels, rate, false);
            if (!clip.SetData(audio, 0)) return 0f;
            var analysis = AudioPitchEstimatorForUnityOffline.Analyze(clip);
            if (analysis == null || analysis.regions.Count == 0) return 0f;
            var pitches = new List<float>();
            foreach (var point in analysis.regions[0].pitchCurve)
                if (point != null && point.hasDetectedPitch &&
                    point.pitchConfidence >=
                    AudioPitchEstimatorForUnityOffline.ThresholdSrh &&
                    IsFinite(point.detectedPitchHz) &&
                    point.detectedPitchHz > 0f)
                    pitches.Add(point.detectedPitchHz);
            if (pitches.Count == 0) return 0f;
            var corrected = new List<float>();
            foreach (var candidate in pitches)
            {
                var selected = SelectFundamental(candidate, expectedTargetF0,
                    out var divided);
                if (selected <= 0f) continue;
                corrected.Add(selected);
                harmonicCorrected |= divided > 1;
            }
            return Median(corrected);
        }
        finally
        {
            Destroy(clip);
        }
    }

    private static float SelectFundamental(float candidateF0,
        float expectedTargetF0, out int selectedDivider)
    {
        selectedDivider = 1;
        if (candidateF0 <= 0f || expectedTargetF0 <= 0f) return candidateF0;
        var minimum = expectedTargetF0 * .7f;
        var maximum = expectedTargetF0 * 1.4f;
        var best = 0f;
        var bestDistance = float.PositiveInfinity;
        for (var divider = 1; divider <= 4; divider++)
        {
            var value = candidateF0 / divider;
            if (value < minimum || value > maximum) continue;
            var distance = Mathf.Abs(1200f * Mathf.Log(
                value / expectedTargetF0, 2f));
            if (distance >= bestDistance) continue;
            best = value;
            bestDistance = distance;
            selectedDivider = divider;
        }
        return best;
    }

    private static float DetectBasePitch(AudioClip clip, float edgeTrim)
    {
        float peak;
        float confidence;
        int divider;
        return DetectRootPitch(clip, edgeTrim, out peak, out confidence,
            out divider);
    }

    private static float DetectRootPitch(AudioClip clip, float edgeTrim,
        out float detectedPeak, out float harmonicConfidence,
        out int selectedHarmonicDivider)
    {
        detectedPeak = 0f;
        harmonicConfidence = 0f;
        selectedHarmonicDivider = 1;
        if (clip == null) return 0f;
        var spectral = AudioPitchEstimatorForUnityOffline.Analyze(clip);
        if (spectral != null && spectral.regions.Count > 0)
        {
            var peaks = new List<float>();
            foreach (var point in spectral.regions[0].pitchCurve)
                if (PitchPointUsable(point)) peaks.Add(point.detectedPitchHz);
            detectedPeak = Median(peaks);
        }
        var analysis = VocalPitchAnalyzer.Analyze(clip,
            new VocalAnalysisSettings
            {
                pitchWindowSeconds = .045f,
                pitchHopSeconds = .0075f,
                pitchFrameSizeSamples = 2048,
                pitchHopSizeSamples = 256,
                yinThreshold = .18f,
                minimumPitchConfidence = .65f,
                medianSmoothingFrames = 3,
                minPitchHz = 70f,
                maxPitchHz = 350f,
                pitchSamplesPerRegion = 32,
                maximumPitchPointsPerRegion = 4096
            });
        if (analysis == null || analysis.regions.Count == 0) return 0f;
        var trim = Mathf.Min(Mathf.Max(0f, edgeTrim), clip.length * .2f);
        var end = clip.length - trim;
        var pitches = new List<float>();
        var confidences = new List<float>();
        foreach (var region in analysis.regions)
            foreach (var point in region.pitchCurve)
            {
                if (point == null || point.time < trim || point.time > end ||
                    !PitchPointUsable(point) || point.detectedPitchHz > 350f)
                    continue;
                pitches.Add(point.detectedPitchHz);
                confidences.Add(Mathf.Clamp01(point.pitchConfidence));
            }
        var root = Median(pitches);
        harmonicConfidence = Median(confidences);
        if (root <= 0f && detectedPeak > 0f)
        {
            root = detectedPeak;
            while (root > 350f) root *= .5f;
        }
        if (root > 0f)
        {
            float correlation;
            int autocorrelationDivider;
            root = CorrectRootSubharmonic(clip, root, out correlation,
                out autocorrelationDivider);
            if (correlation > 0f) harmonicConfidence = correlation;
            selectedHarmonicDivider = detectedPeak > 0f
                ? Mathf.Clamp(Mathf.RoundToInt(detectedPeak / root), 1, 4)
                : autocorrelationDivider;
        }
        return root;
    }

    private static float CorrectRootSubharmonic(AudioClip clip,
        float detectedF0, out float confidence, out int divider)
    {
        confidence = 0f;
        divider = 1;
        float[] interleaved;
        if (!ReadClip(clip, out interleaved) || detectedF0 <= 0f)
            return detectedF0;
        var frames = interleaved.Length / clip.channels;
        var trim = Mathf.Min(Mathf.RoundToInt(.025f * clip.frequency),
            frames / 5);
        var first = trim;
        var last = frames - trim;
        if (last - first < 128) return detectedF0;
        var mono = new float[last - first];
        var mean = 0f;
        for (var frame = first; frame < last; frame++)
        {
            var value = 0f;
            for (var channel = 0; channel < clip.channels; channel++)
                value += interleaved[frame * clip.channels + channel];
            mono[frame - first] = value / clip.channels;
            mean += mono[frame - first];
        }
        mean /= mono.Length;
        for (var index = 0; index < mono.Length; index++) mono[index] -= mean;
        var primary = AutocorrelationNear(mono, clip.frequency / detectedF0);
        var half = detectedF0 * .5f;
        var halfScore = half >= 70f
            ? AutocorrelationNear(mono, clip.frequency / half) : 0f;
        var third = detectedF0 / 3f;
        var thirdScore = third >= 70f
            ? AutocorrelationNear(mono, clip.frequency / third) : 0f;
        confidence = primary;
        // Short vowels often put more energy in H2 than H1. Accept the lower
        // period when it still has a coherent autocorrelation peak; requiring
        // it to beat H2 would preserve exactly the octave error we are fixing.
        if (halfScore >= Mathf.Max(.16f, primary * .48f))
        {
            confidence = halfScore;
            divider = 2;
            return half;
        }
        if (thirdScore >= Mathf.Max(.18f, primary * .82f))
        {
            confidence = thirdScore;
            divider = 3;
            return third;
        }
        return detectedF0;
    }

    private static float AutocorrelationNear(float[] mono, float lagEstimate)
    {
        var center = Mathf.RoundToInt(lagEstimate);
        var radius = Mathf.Max(3, Mathf.RoundToInt(center * .10f));
        var best = float.NegativeInfinity;
        for (var lag = Mathf.Max(2, center - radius);
             lag <= center + radius; lag++)
        {
            double cross = 0d;
            double firstEnergy = 0d;
            double secondEnergy = 0d;
            for (var index = 0; index + lag < mono.Length; index += 2)
            {
                var a = mono[index];
                var b = mono[index + lag];
                cross += a * b;
                firstEnergy += a * a;
                secondEnergy += b * b;
            }
            var score = (float)(cross / Math.Sqrt(Math.Max(1e-12,
                firstEnergy * secondEnergy)));
            best = Mathf.Max(best, score);
        }
        return Mathf.Max(0f, best);
    }

    private static void LogBasePitches(float[] basePitches,
        float commonRoot)
    {
        for (var index = 0; index < PhonemeCount; index++)
            Debug.Log(string.Format("{0} base pitch: {1:0.00} Hz",
                PhonemeNames[index], basePitches[index]));
        Debug.Log(string.Format("OIIA common root pitch: {0:0.00} Hz",
            commonRoot));
    }

    private static float Median(List<float> values)
    {
        if (values == null || values.Count == 0) return 0f;
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) * .5f
            : values[middle];
    }

    private static float Median(float[] values)
    {
        if (values == null || values.Length == 0) return 0f;
        var sorted = (float[])values.Clone();
        Array.Sort(sorted);
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 0
            ? (sorted[middle - 1] + sorted[middle]) * .5f
            : sorted[middle];
    }

    private static float Sample(float[] samples, int channels, int frames,
        double position, int outputChannel)
    {
        var first = Mathf.Clamp((int)position, 0, frames - 1);
        var second = Mathf.Min(first + 1, frames - 1);
        var blend = (float)(position - first);
        var channel = channels == 1 ? 0 : outputChannel % channels;
        return Mathf.Lerp(samples[first * channels + channel],
            samples[second * channels + channel], blend);
    }

    private static VocalAnalysisResult StableRegions(
        VocalAnalysisResult timing, VocalAnalysisResult estimator,
        float edgeTrim)
    {
        var result = new VocalAnalysisResult
        {
            sampleRate = timing.sampleRate,
            channels = timing.channels,
            duration = timing.duration,
            sourceReadable = timing.sourceReadable
        };
        var fallbackCurve = estimator != null && estimator.regions.Count > 0
            ? estimator.regions[0].pitchCurve : null;
        foreach (var source in timing.regions)
        {
            var region = new VocalRegion
            {
                startTime = source.startTime,
                duration = source.duration,
                intensity = source.intensity,
                onsetStrength = source.onsetStrength,
                energyValley = source.energyValley,
                splitReason = source.splitReason
            };
            var curve = source.pitchCurve != null &&
                        source.pitchCurve.Count > 0
                ? source.pitchCurve : fallbackCurve;
            var trim = Mathf.Min(edgeTrim, source.duration * .25f);
            var pitches = new List<float>();
            if (curve != null)
                foreach (var point in curve)
                {
                    if (point == null || point.time < source.startTime + trim ||
                        point.time > source.startTime + source.duration - trim ||
                        !PitchPointUsable(point)) continue;
                    pitches.Add(point.detectedPitchHz);
                    region.pitchCurve.Add(point);
                    region.intensity = Mathf.Max(region.intensity,
                        point.intensity);
                }
            if (pitches.Count > 0)
            {
                pitches.Sort();
                var middle = pitches.Count / 2;
                region.pitchHz = pitches.Count % 2 == 0
                    ? (pitches[middle - 1] + pitches[middle]) * .5f
                    : pitches[middle];
            }
            result.regions.Add(region);
        }
        return result;
    }

    private static float MedianRegionMidi(VocalAnalysisResult analysis,
        float fallback)
    {
        var values = new List<float>();
        foreach (var region in analysis.regions)
            if (region != null && IsFinite(region.pitchHz) &&
                region.pitchHz > 0f)
                values.Add(69f + 12f * Mathf.Log(region.pitchHz / 440f, 2f));
        if (values.Count == 0) return fallback;
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) * .5f
            : values[middle];
    }

    private static bool ReadClip(AudioClip clip, out float[] samples)
    {
        samples = null;
        if (clip == null || clip.samples <= 0 || clip.channels <= 0 ||
            clip.frequency <= 0) return false;
        try
        {
            if (clip.loadState == AudioDataLoadState.Unloaded &&
                !clip.LoadAudioData()) return false;
            samples = new float[clip.samples * clip.channels];
            return clip.GetData(samples, 0);
        }
        catch (Exception)
        {
            samples = null;
            return false;
        }
    }

    private static float FiniteOr(float value, float fallback)
    {
        return IsFinite(value) ? value : fallback;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static bool PitchPointUsable(VocalPitchPoint point)
    {
        if (point == null || !point.hasDetectedPitch ||
            !IsFinite(point.detectedPitchHz) || point.detectedPitchHz <= 0f)
            return false;
        return point.pitchConfidence <= 1.001f
            ? point.pitchConfidence >= .55f
            : point.pitchConfidence >=
              AudioPitchEstimatorForUnityOffline.ThresholdSrh;
    }

    private static void Destroy(UnityEngine.Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(value);
        else UnityEngine.Object.DestroyImmediate(value);
    }
}
