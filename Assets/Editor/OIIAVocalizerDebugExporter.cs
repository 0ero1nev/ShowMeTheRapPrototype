using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class OIIAVocalizerDebugExporter
{
    // Pending requests render the raw, readable, slow-switch and final-FX audits.
    private const string RequestName = "oiia_vocalizer.request.json";
    private static bool UsePitchOnlyExpressionDebug { get { return true; } }
    private static bool UseStableOSourceDebug { get { return false; } }
    private static bool UseContinuousODebug { get { return false; } }

    [Serializable]
    private sealed class Request
    {
        public bool enabled;
        public string sourcePath;
        public string outputPath;
        public bool completed;
        public string result;
    }

    [InitializeOnLoadMethod]
    private static void SchedulePendingRequest()
    {
        EditorApplication.delayCall += RunPendingRequest;
    }

    [MenuItem("Show Me The Rap/Pitch Debug/Export OIIA Only Debug")]
    private static void ExportFromMenu()
    {
        var source = EditorUtility.OpenFilePanel(
            "Select Vocal WAV for OIIA", "", "wav");
        if (string.IsNullOrWhiteSpace(source)) return;
        var output = Path.Combine(ProjectRoot(),
            "oiia_pitch_debug_clean.wav");
        Debug.Log(Export(source, output));
    }

    public static void ExportPendingFromCommandLine()
    {
        var arguments = Environment.GetCommandLineArgs();
        string source = null;
        string output = null;
        for (var index = 0; index < arguments.Length - 1; index++)
        {
            if (arguments[index] == "-oiiaSource")
                source = arguments[index + 1];
            else if (arguments[index] == "-oiiaOutput")
                output = arguments[index + 1];
        }
        if (string.IsNullOrWhiteSpace(source) ||
            string.IsNullOrWhiteSpace(output))
        {
            Debug.LogError("OIIA batch export requires -oiiaSource and " +
                           "-oiiaOutput.");
            return;
        }
        Debug.Log(Export(source, output));
    }

    private static void RunPendingRequest()
    {
        var path = Path.Combine(ProjectRoot(), "Temp", RequestName);
        if (!File.Exists(path)) return;
        try
        {
            var request = JsonUtility.FromJson<Request>(
                File.ReadAllText(path));
            if (request == null || !request.enabled || request.completed)
                return;
            request.result = Export(request.sourcePath, request.outputPath);
            request.completed = true;
            File.WriteAllText(path, JsonUtility.ToJson(request, true));
            Debug.Log(request.result);
        }
        catch (Exception exception)
        {
            Debug.LogError("OIIA debug export failed: " + exception.Message);
        }
    }

    private static string Export(string sourcePath, string outputPath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return "OIIA debug export failed: Vocal WAV not found.";
        if (UsePitchOnlyExpressionDebug)
            return ExportContinuousOPitchOnly(sourcePath, outputPath);
        if (UseStableOSourceDebug)
        {
            var stableResult = ExportStableOSource(outputPath);
            var continuousResult = UseContinuousODebug
                ? ExportContinuousO(sourcePath, outputPath) : "";
            return stableResult + " " + continuousResult;
        }
        if (UseContinuousODebug)
            return ExportContinuousO(sourcePath, outputPath);
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        var o = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/O");
        var ii = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/II");
        var a = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/A");
        AudioClip rendered = null;
        AudioClip rawRendered = null;
        AudioClip readableRendered = null;
        AudioClip originalEnvelope = null;
        AudioClip envelopeDebug = null;
        AudioClip rawDebug = null;
        AudioClip readableDebug = null;
        AudioClip slowDebug = null;
        AudioClip fxDebug = null;
        AudioClip pitchSteps = null;
        AudioClip normalizedPhonemes = null;
        AudioClip originalRelease = null;
        try
        {
            var settings = new OIIAVocalizerSettings
            {
                globalPitchOffsetSemitones = 0f,
                melodyFollowAmount = 1f,
                melodyReadability = .65f,
                slowPhonemeSwitch = true,
                phraseBasedRendering = true,
                useSourceAmplitudeEnvelope = true,
                minimumOnsetIntervalSeconds = .12f,
                maximumSyllableDurationSeconds = .60f,
                continuationValleyThreshold = .82f,
                splitSustainTails = true,
                minimumPhonemeHoldSeconds = .22f,
                maximumPhonemeHoldSeconds = .60f,
                minimumPitchShiftSemitones = -24f,
                maximumPitchShiftSemitones = 24f,
                minimumPlaybackRatio = .5f,
                maximumPlaybackRatio = 2f,
                minimumPlaybackDurationSeconds = .08f,
                maximumPlaybackDurationSeconds = .30f,
                phonemeOverlapSeconds = .025f,
                protectedAttackSeconds = .035f,
                oOriginalReleaseSeconds = .05f,
                iOriginalReleaseSeconds = .08f,
                aOriginalReleaseSeconds = .08f,
                attackBodyCrossfadeSeconds = .015f,
                bodyReleaseCrossfadeSeconds = .022f,
                minimumTimeStretchRatio = .8f,
                maximumTimeStretchRatio = 2.5f,
                stablePitchEdgeTrimSeconds = .025f,
                attackFadeSeconds = .01f,
                releaseSeconds = .04f,
                outputGain = 1f,
                tailPitchStartRatio = .65f,
                tailPitchOffsetClampSemitones = 3f,
                pitchCurveFollowAmount = .25f,
                pitchCurveOffsetClampSemitones = 2f,
                pitchCurveMedianWindow = 5,
                pitchCurveSmoothingSeconds = .14f,
                pitchCurveIgnoreAttackSeconds = .04f,
                pitchCurveIgnoreReleaseSeconds = .03f,
                maxPitchChangeSemitonesPerSecond = 8f
            };
            pitchSteps = OIIAVocalizerProcessor.CreatePitchStepsDebug(
                o, settings);
            if (pitchSteps == null)
                return "OIIA debug export failed: pitch steps could not render.";
            var pitchStepsPath = Path.Combine(ProjectRoot(),
                "oiia_pitch_steps_debug.wav");
            WavAudioFile.Write(pitchSteps, pitchStepsPath);
            normalizedPhonemes =
                OIIAVocalizerProcessor.CreateNormalizedPhonemesDebug(
                    o, ii, a, settings);
            if (normalizedPhonemes == null)
                return "OIIA debug export failed: normalized phonemes " +
                       "could not render.";
            var normalizedPath = Path.Combine(ProjectRoot(),
                "oiia_normalized_phonemes_debug.wav");
            WavAudioFile.Write(normalizedPhonemes, normalizedPath);
            originalRelease =
                OIIAVocalizerProcessor.CreateOriginalReleaseDebug(
                    o, ii, a, settings);
            if (originalRelease == null)
                return "OIIA debug export failed: original-release debug " +
                       "could not render.";
            var originalReleasePath = Path.Combine(ProjectRoot(),
                "oiia_original_release_debug.wav");
            WavAudioFile.Write(originalRelease, originalReleasePath);
            originalEnvelope = OIIAVocalizerProcessor.
                CreateOriginalEnvelopeClicksDebug(vocal, AnalysisSettings(),
                    settings);
            if (originalEnvelope == null)
                return "OIIA debug export failed: original envelope could " +
                       "not render.";
            var rawSettings = JsonUtility.FromJson<OIIAVocalizerSettings>(
                JsonUtility.ToJson(settings));
            rawSettings.globalPitchOffsetSemitones = 0f;
            rawSettings.singlePhonemeMelodyDebug = true;
            rawSettings.fixedPitchArticulationDebug = true;
            var rawResult = OIIAVocalizerProcessor.Process(vocal, o, ii, a,
                AnalysisSettings(), rawSettings);
            rawRendered = rawResult.clip;
            var readableSettings = JsonUtility.FromJson<OIIAVocalizerSettings>(
                JsonUtility.ToJson(settings));
            readableSettings.globalPitchOffsetSemitones = 0f;
            readableSettings.singlePhonemeMelodyDebug = true;
            readableSettings.fixedPitchArticulationDebug = false;
            var readableResult = OIIAVocalizerProcessor.Process(vocal, o, ii,
                a, AnalysisSettings(), readableSettings);
            readableRendered = readableResult.clip;
            var generated = OIIAVocalizerProcessor.Process(vocal, o, ii, a,
                AnalysisSettings(), settings);
            rendered = generated.clip;
            if (rawRendered == null || readableRendered == null ||
                rendered == null)
                return "OIIA debug export failed: " +
                       generated.failureReason;
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            envelopeDebug = CreateDebugMaster(originalEnvelope, false,
                generated.analysis);
            rawDebug = CreateDebugMaster(rawRendered, false, rawResult.analysis);
            readableDebug = CreateDebugMaster(readableRendered, false,
                readableResult.analysis);
            slowDebug = CreateDebugMaster(rendered, false, generated.analysis);
            fxDebug = CreateDebugMaster(rendered, true, generated.analysis);
            if (envelopeDebug == null || rawDebug == null || readableDebug == null ||
                slowDebug == null || fxDebug == null)
                return "OIIA debug export failed: comparison masters " +
                       "could not render.";
            var envelopePath = Path.Combine(directory ?? ProjectRoot(),
                "01_original_envelope_clicks.wav");
            var rawPath = Path.Combine(directory ?? ProjectRoot(),
                "02_O_articulation_only.wav");
            var readablePath = Path.Combine(directory ?? ProjectRoot(),
                "03_O_pitch_and_articulation.wav");
            var slowPath = Path.Combine(directory ?? ProjectRoot(),
                "04_OIIA_articulation.wav");
            var fxPath = Path.Combine(directory ?? ProjectRoot(),
                "05_final_fx.wav");
            WavAudioFile.Write(envelopeDebug, envelopePath);
            WavAudioFile.Write(rawDebug, rawPath);
            WavAudioFile.Write(readableDebug, Path.Combine(
                directory ?? ProjectRoot(), "oiia_similarity_O_only.wav"));
            WavAudioFile.Write(readableDebug, readablePath);
            WavAudioFile.Write(slowDebug, slowPath);
            WavAudioFile.Write(fxDebug, fxPath);
            var csv = Path.Combine(directory ?? "",
                Path.GetFileNameWithoutExtension(outputPath) +
                "_events.csv");
            File.WriteAllText(csv, generated.pitchDebugCsv ?? "");
            var structureCsv = Path.Combine(directory ?? "",
                "oiia_phrase_structure.csv");
            File.WriteAllText(structureCsv,
                generated.structureDebugCsv ?? "");
            var curveRenderPath = Path.Combine(ProjectRoot(),
                "oiia_pitch_curve_render_debug.csv");
            File.WriteAllText(curveRenderPath,
                generated.pitchCurveRenderDebugCsv ?? "");
            var pitchCurvePath = Path.Combine(ProjectRoot(),
                "oiia_vocal_pitch_curve.csv");
            var eventPitchPath = Path.Combine(ProjectRoot(),
                "oiia_vocal_event_pitch.csv");
            var rawPitchAnalysis =
                AudioPitchEstimatorForUnityOffline.Analyze(vocal);
            File.WriteAllText(pitchCurvePath,
                BuildPitchCurveCsv(rawPitchAnalysis, generated.analysis));
            File.WriteAllText(eventPitchPath,
                BuildEventPitchCsv(generated.analysis));
            var articulationCount = 0;
            foreach (var region in generated.analysis.regions)
                if (region.newArticulationPulse) articulationCount++;
            AssetDatabase.Refresh();
            return string.Format(
                "OIIA articulation export rendered {0} pulses in {1} " +
                "segments to {2}, {3}, {4}, {5}, and {6}; pitch CSV: {7}; " +
                "structure CSV: {8}; Vocal pitch curve: {9}; Event pitch " +
                "data: {10}", articulationCount,
                generated.renderedRegionCount, envelopePath, rawPath,
                readablePath, slowPath, fxPath, csv, structureCsv,
                pitchCurvePath, eventPitchPath) +
                "; Pitch curve render data: " + curveRenderPath +
                "; Original-release debug: " + originalReleasePath;
        }
        finally
        {
            if (vocal != null) UnityEngine.Object.DestroyImmediate(vocal);
            if (rendered != null)
                UnityEngine.Object.DestroyImmediate(rendered);
            if (rawRendered != null)
                UnityEngine.Object.DestroyImmediate(rawRendered);
            if (readableRendered != null)
                UnityEngine.Object.DestroyImmediate(readableRendered);
            if (originalEnvelope != null)
                UnityEngine.Object.DestroyImmediate(originalEnvelope);
            if (envelopeDebug != null)
                UnityEngine.Object.DestroyImmediate(envelopeDebug);
            if (rawDebug != null)
                UnityEngine.Object.DestroyImmediate(rawDebug);
            if (readableDebug != null)
                UnityEngine.Object.DestroyImmediate(readableDebug);
            if (slowDebug != null)
                UnityEngine.Object.DestroyImmediate(slowDebug);
            if (fxDebug != null)
                UnityEngine.Object.DestroyImmediate(fxDebug);
            if (pitchSteps != null)
                UnityEngine.Object.DestroyImmediate(pitchSteps);
            if (normalizedPhonemes != null)
                UnityEngine.Object.DestroyImmediate(normalizedPhonemes);
            if (originalRelease != null)
                UnityEngine.Object.DestroyImmediate(originalRelease);
        }
    }

    private static string ExportContinuousO(string sourcePath,
        string outputPath)
    {
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        var o = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/O");
        if (vocal == null || o == null)
            return "Continuous O debug export failed: source missing.";
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        var rendered = new AudioClip[4];
        var masters = new AudioClip[4];
        try
        {
            var settings = new OIIAVocalizerSettings
            {
                globalPitchOffsetSemitones = 0f,
                melodyFollowAmount = 1f,
                melodyReadability = 0f,
                phraseBasedRendering = true,
                useSourceAmplitudeEnvelope = true,
                minimumOnsetIntervalSeconds = .12f,
                continuationValleyThreshold = .82f,
                splitSustainTails = false,
                attackFadeSeconds = .015f,
                releaseSeconds = .04f
            };
            string ignored;
            string stateLog;
            rendered[0] = OIIAVocalizerProcessor.CreateContinuousODebug(
                vocal, o, AnalysisSettings(), settings, false, false, false,
                out ignored);
            rendered[1] = OIIAVocalizerProcessor.CreateContinuousODebug(
                vocal, o, AnalysisSettings(), settings, true, false, false,
                out ignored);
            rendered[2] = OIIAVocalizerProcessor.CreateContinuousODebug(
                vocal, o, AnalysisSettings(), settings, true, true, false,
                out ignored);
            rendered[3] = OIIAVocalizerProcessor.CreateContinuousODebug(
                vocal, o, AnalysisSettings(), settings, true, true, true,
                out stateLog);
            for (var index = 0; index < rendered.Length; index++)
            {
                if (rendered[index] == null)
                    return "Continuous O debug export failed at stage " +
                           (index + 1) + ".";
                masters[index] = CreateDebugMaster(rendered[index], false,
                    null);
                if (masters[index] == null)
                    return "Continuous O debug master failed at stage " +
                           (index + 1) + ".";
            }
            var names = new[]
            {
                "01_continuous_O_flat_pitch.wav",
                "02_continuous_O_original_pitch.wav",
                "03_continuous_O_pitch_and_envelope.wav",
                "04_continuous_O_soft_articulation.wav"
            };
            for (var index = 0; index < names.Length; index++)
                WavAudioFile.Write(masters[index], Path.Combine(
                    directory ?? ProjectRoot(), names[index]));
            var statePath = Path.Combine(directory ?? ProjectRoot(),
                "continuous_o_voice_state.csv");
            File.WriteAllText(statePath, stateLog ?? "");
            AssetDatabase.Refresh();
            return "Continuous O debug exported four stages to " +
                   (directory ?? ProjectRoot()) + "; state log: " +
                   statePath;
        }
        finally
        {
            if (vocal != null) UnityEngine.Object.DestroyImmediate(vocal);
            for (var index = 0; index < rendered.Length; index++)
            {
                if (rendered[index] != null)
                    UnityEngine.Object.DestroyImmediate(rendered[index]);
                if (masters[index] != null)
                    UnityEngine.Object.DestroyImmediate(masters[index]);
            }
        }
    }

    private static string ExportStableOSource(string outputPath)
    {
        var o = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/O");
        if (o == null) return "Stable O source export failed: O missing.";
        var directory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrWhiteSpace(directory)) directory = ProjectRoot();
        Directory.CreateDirectory(directory);
        AudioClip[] rendered = null;
        try
        {
            string metadata;
            string stability;
            string summary;
            string periodDebug;
            rendered = OIIAVocalizerProcessor.CreateStableOSourceTests(o,
                out metadata, out stability, out summary, out periodDebug);
            if (rendered == null || rendered.Length != 5)
                return "Stable O source export failed during render.";
            var names = new[]
            {
                "test_O_loop_fixed_150hz_v2.wav",
                "test_O_loop_fixed_120hz_v2.wav",
                "test_O_cycle_synchronous_150hz_v2.wav"
            };
            for (var index = 0; index < names.Length; index++)
                WavAudioFile.Write(rendered[index + 2], Path.Combine(
                    directory, names[index]));
            File.WriteAllText(Path.Combine(directory,
                "o_stable_loop_metadata.csv"), metadata ?? "");
            File.WriteAllText(Path.Combine(directory,
                "o_fixed_pitch_stability.csv"), stability ?? "");
            File.WriteAllText(Path.Combine(directory,
                "o_fixed_pitch_stability_summary.csv"), summary ?? "");
            File.WriteAllText(Path.Combine(directory,
                "o_period_debug_v2.csv"), periodDebug ?? "");
            AssetDatabase.Refresh();
            return "Stable O source exported three corrected v2 tests to " +
                   directory + ".";
        }
        finally
        {
            if (rendered != null)
                foreach (var clip in rendered)
                    if (clip != null)
                        UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportContinuousOPitchOnly(string sourcePath,
        string outputPath)
    {
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        var o = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/OIIA/O");
        if (vocal == null || o == null)
            return "Continuous O pitch-only export failed: source missing.";
        var directory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrWhiteSpace(directory)) directory = ProjectRoot();
        Directory.CreateDirectory(directory);
        AudioClip rendered = null;
        try
        {
            string csv;
            rendered = OIIAVocalizerProcessor.CreateContinuousOPitchOnly(
                vocal, o, AnalysisSettings(), out csv);
            if (rendered == null)
                return "Continuous O pitch-only render failed.";
            var wavPath = Path.Combine(directory,
                "test_O_continuous_vocal_pitch_only.wav");
            var csvPath = Path.Combine(directory,
                "test_O_continuous_vocal_pitch_only.csv");
            WavAudioFile.Write(rendered, wavPath);
            File.WriteAllText(csvPath, csv ?? "");
            AssetDatabase.Refresh();
            return "Continuous O pitch-only export completed: " + wavPath +
                   "; debug: " + csvPath;
        }
        finally
        {
            if (rendered != null)
                UnityEngine.Object.DestroyImmediate(rendered);
            if (vocal != null) UnityEngine.Object.DestroyImmediate(vocal);
        }
    }

    private static AudioClip CreateDebugMaster(AudioClip source, bool fx,
        VocalAnalysisResult analysis)
    {
        if (source == null) return null;
        var samples = new float[source.samples * source.channels];
        if (!source.GetData(samples, 0)) return null;
        var drive = fx ? 1.15f : 1f;
        for (var index = 0; index < samples.Length; index++)
        {
            var value = (float)Math.Tanh(samples[index] * drive);
            if (fx)
            {
                var crushed = Mathf.Round(value * 48f) / 48f;
                value = Mathf.Lerp(value, crushed, .12f);
            }
            samples[index] = value;
        }
        if (fx)
        {
            var delaySamples = Mathf.RoundToInt(source.frequency * .075f) *
                               source.channels;
            var delaySend = new float[source.samples];
            for (var frame = 0; frame < delaySend.Length; frame++)
                delaySend[frame] = 1f;
            if (analysis != null)
                for (var eventIndex = 0; eventIndex < analysis.regions.Count;
                     eventIndex++)
                {
                    var region = analysis.regions[eventIndex];
                    var nextDelta = eventIndex + 1 < analysis.regions.Count
                        ? analysis.regions[eventIndex + 1].startTime -
                          region.startTime : 1f;
                    var send = nextDelta < .15f ? .4f :
                        Mathf.Lerp(.4f, 1f, Mathf.InverseLerp(.15f, .25f,
                            nextDelta));
                    var start = Mathf.Clamp(Mathf.RoundToInt(region.startTime *
                        source.frequency), 0, delaySend.Length);
                    var end = Mathf.Clamp(Mathf.RoundToInt((region.startTime +
                        region.duration) * source.frequency), start,
                        delaySend.Length);
                    for (var frame = start; frame < end; frame++)
                        delaySend[frame] = send;
                }
            for (var index = delaySamples; index < samples.Length; index++)
            {
                var sourceFrame = (index - delaySamples) / source.channels;
                samples[index] += samples[index - delaySamples] * .06f *
                                  delaySend[sourceFrame];
            }
        }
        var peak = .0001f;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        var gain = Mathf.Min(.94f / peak, Mathf.Pow(10f, 3f / 20f));
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Clamp(samples[index] * gain, -.94f, .94f);
        var clip = AudioClip.Create(fx ? "oiia_pitch_debug_fx" :
            "oiia_pitch_debug_clean", source.samples, source.channels,
            source.frequency, false);
        if (clip.SetData(samples, 0)) return clip;
        UnityEngine.Object.DestroyImmediate(clip);
        return null;
    }

    private static VocalAnalysisSettings AnalysisSettings()
    {
        return new VocalAnalysisSettings
        {
            windowSeconds = .025f,
            hopSeconds = .008f,
            detectionThreshold = .04f,
            minimumRegionSeconds = .04f,
            mergeGapSeconds = .025f,
            enableRapEventSegmentation = true,
            rapMinimumEventSeconds = .08f,
            rapMaximumEventSeconds = .30f,
            rapFeatureWindowSeconds = .023f,
            rapFeatureHopSeconds = .005f,
            rapSpectralFluxThreshold = 1.45f,
            rapOnsetRiseThreshold = 1.30f,
            rapEnergyValleyThreshold = .18f,
            rapActivityThresholdScale = .55f,
            pitchFrameSizeSamples = 2048,
            pitchHopSizeSamples = 256,
            yinThreshold = .15f,
            minimumPitchConfidence = .80f,
            octaveCorrectionToleranceSemitones = 2.5f,
            medianSmoothingFrames = 5,
            minPitchHz = 70f,
            maxPitchHz = 350f,
            pitchWindowSeconds = .04f,
            pitchHopSeconds = .0075f,
            pitchSamplesPerRegion = 32,
            maximumPitchPointsPerRegion = 4096
        };
    }

    private static string BuildPitchCurveCsv(VocalAnalysisResult raw,
        VocalAnalysisResult events)
    {
        var csv = new StringBuilder();
        csv.AppendLine("frameIndex,timeSeconds,eventIndex,voiced,pitchHz," +
                       "midiNote,confidenceSrh,intensity");
        if (raw == null || raw.regions.Count == 0) return csv.ToString();
        var curve = raw.regions[0].pitchCurve;
        for (var index = 0; index < curve.Count; index++)
        {
            var point = curve[index];
            if (point == null) continue;
            var voiced = point.hasDetectedPitch &&
                         point.pitchConfidence >=
                         AudioPitchEstimatorForUnityOffline.ThresholdSrh &&
                         point.detectedPitchHz > 0f;
            var pitch = voiced ? point.detectedPitchHz : 0f;
            var midi = voiced ? PitchToMidi(pitch) : 0f;
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2},{3},{4:0.000},{5:0.000}," +
                "{6:0.000},{7:0.000000}", index, point.time,
                EventIndexAtTime(events, point.time), voiced ? 1 : 0,
                pitch, midi, point.pitchConfidence, point.intensity));
        }
        return csv.ToString();
    }

    private static string BuildEventPitchCsv(VocalAnalysisResult events)
    {
        var csv = new StringBuilder();
        csv.AppendLine("eventIndex,startTimeSeconds,endTimeSeconds," +
                       "durationSeconds,detectedEventPitchHz," +
                       "renderPitchHz,usedFallback,renderMidiNote," +
                       "relativeSemitone,validStableFrameCount," +
                       "minStablePitchHz,medianStablePitchHz," +
                       "maxStablePitchHz,meanConfidenceSrh,peakIntensity," +
                       "onsetTime,onsetStrength,energyValley,splitReason");
        if (events == null || events.regions.Count == 0)
            return csv.ToString();

        var eventMidis = new List<float>();
        foreach (var region in events.regions)
            if (region != null && region.pitchHz > 0f)
                eventMidis.Add(PitchToMidi(region.pitchHz));
        var referenceMidi = Median(eventMidis);
        var fallbackPitch = eventMidis.Count > 0
            ? 440f * Mathf.Pow(2f, (referenceMidi - 69f) / 12f)
            : 0f;

        for (var index = 0; index < events.regions.Count; index++)
        {
            var region = events.regions[index];
            if (region == null) continue;
            var pitches = new List<float>();
            var confidenceSum = 0f;
            var peakIntensity = region.intensity;
            foreach (var point in region.pitchCurve)
            {
                if (point == null || !point.hasDetectedPitch ||
                    point.pitchConfidence <
                    AudioPitchEstimatorForUnityOffline.ThresholdSrh ||
                    point.detectedPitchHz <= 0f) continue;
                pitches.Add(point.detectedPitchHz);
                confidenceSum += point.pitchConfidence;
                peakIntensity = Mathf.Max(peakIntensity, point.intensity);
            }
            pitches.Sort();
            var detectedPitch = region.pitchHz > 0f
                ? region.pitchHz
                : Median(pitches);
            var usedFallback = detectedPitch <= 0f && fallbackPitch > 0f;
            var renderPitch = usedFallback ? fallbackPitch : detectedPitch;
            var midi = renderPitch > 0f ? PitchToMidi(renderPitch) : 0f;
            var relative = renderPitch > 0f && eventMidis.Count > 0
                ? midi - referenceMidi
                : 0f;
            var minimum = pitches.Count > 0 ? pitches[0] : 0f;
            var median = Median(pitches);
            var maximum = pitches.Count > 0
                ? pitches[pitches.Count - 1]
                : 0f;
            var meanConfidence = pitches.Count > 0
                ? confidenceSum / pitches.Count
                : 0f;
            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:0.000000},{2:0.000000},{3:0.000000}," +
                "{4:0.000},{5:0.000},{6},{7:0.000},{8:0.000},{9}," +
                "{10:0.000},{11:0.000},{12:0.000},{13:0.000}," +
                "{14:0.000000},{15:0.000000},{16:0.000}," +
                "{17:0.000},{18}",
                index, region.startTime, region.startTime + region.duration,
                region.duration, detectedPitch, renderPitch,
                usedFallback ? 1 : 0, midi, relative, pitches.Count,
                minimum, median, maximum, meanConfidence, peakIntensity,
                region.startTime, region.onsetStrength,
                region.energyValley,
                region.splitReason ?? "activity_start"));
        }
        return csv.ToString();
    }

    private static int EventIndexAtTime(VocalAnalysisResult events,
        float time)
    {
        if (events == null) return -1;
        for (var index = 0; index < events.regions.Count; index++)
        {
            var region = events.regions[index];
            if (region != null && time >= region.startTime &&
                time <= region.startTime + region.duration)
                return index;
        }
        return -1;
    }

    private static float PitchToMidi(float pitchHz)
    {
        return 69f + 12f * Mathf.Log(pitchHz / 440f, 2f);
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

    private static string ProjectRoot()
    {
        return Directory.GetParent(Application.dataPath).FullName;
    }
}
