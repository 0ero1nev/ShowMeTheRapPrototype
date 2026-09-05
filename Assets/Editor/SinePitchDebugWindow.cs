using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public sealed class SinePitchDebugWindow : EditorWindow
{
    private const string RequestFileName = "pitch_debug_sine.request.json";
    private const string DefaultOutputName = "pitch_debug_sine.wav";

    [Serializable]
    private sealed class DebugRequest
    {
        public bool enableSinePitchDebug;
        public bool useOriginalEnvelope = true;
        public float outputGain = .28f;
        public string sourcePath = "";
        public string outputPath = "";
        public bool exportAbComparison;
        public string oldOutputPath = "";
        public string libraryOutputPath = "";
        public bool exportCatPreview;
        public string catOutputPath = "";
        public bool exportFixedCatPitchTest;
        public string fixedCatOutputDirectory = "";
        public bool completed;
        public string result = "";
    }

    [Serializable]
    private sealed class LibraryData
    {
        public LibraryFile[] files;
    }

    [Serializable]
    private sealed class LibraryFile
    {
        public string displayName;
        public string audioPath;
    }

    [SerializeField] private bool enableSinePitchDebug;
    [SerializeField] private bool useOriginalEnvelope = true;
    [SerializeField] private float outputGain = .28f;
    [SerializeField] private string sourceWavPath = "";
    [SerializeField] private string outputWavPath = "";
    [SerializeField] private string status = "";

    [MenuItem("Show Me The Rap/Pitch Debug/Sine Wave Debug")]
    private static void Open()
    {
        var window = GetWindow<SinePitchDebugWindow>(true,
            "Sine Pitch Debug", true);
        window.minSize = new Vector2(580f, 245f);
        window.Show();
    }

    [InitializeOnLoadMethod]
    private static void RunPendingRequestAfterCompile()
    {
        EditorApplication.delayCall += RunPendingRequest;
    }

    private void OnEnable()
    {
        if (string.IsNullOrWhiteSpace(outputWavPath))
            outputWavPath = DefaultOutputPath();
        if (string.IsNullOrWhiteSpace(sourceWavPath))
            sourceWavPath = FindLibraryVocal("vocal_01_3.wav");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("VocalPitchAnalyzer → YIN pitch → sine WAV",
            EditorStyles.boldLabel);
        enableSinePitchDebug = EditorGUILayout.Toggle(
            "Enable Sine Pitch Debug", enableSinePitchDebug);
        useOriginalEnvelope = EditorGUILayout.Toggle(
            "Use Original Envelope", useOriginalEnvelope);
        outputGain = EditorGUILayout.Slider("Safe Output Gain", outputGain,
            .05f, .35f);
        sourceWavPath = EditorGUILayout.TextField("Source WAV",
            sourceWavPath);
        outputWavPath = EditorGUILayout.TextField("Output WAV",
            outputWavPath);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Browse Vocal…"))
            {
                var selected = EditorUtility.OpenFilePanel(
                    "Select Vocal WAV", "", "wav");
                if (!string.IsNullOrWhiteSpace(selected))
                    sourceWavPath = selected;
            }
            using (new EditorGUI.DisabledScope(!enableSinePitchDebug))
                if (GUILayout.Button("Export pitch_debug_sine.wav"))
                    status = Export(sourceWavPath, outputWavPath,
                        useOriginalEnvelope, outputGain);
        }
        using (new EditorGUI.DisabledScope(!enableSinePitchDebug))
            if (GUILayout.Button("Export A/B: YIN vs Library SRH"))
                status = ExportAb(sourceWavPath,
                    Path.Combine(ProjectRoot(), "pitch_debug_old.wav"),
                    Path.Combine(ProjectRoot(), "pitch_debug_library.wav"),
                    useOriginalEnvelope, outputGain);
        using (new EditorGUI.DisabledScope(!enableSinePitchDebug))
            if (GUILayout.Button("Export Cat Preview: Current YIN"))
                status = ExportCatPreview(sourceWavPath,
                    Path.Combine(ProjectRoot(), "cat_pitch_debug.wav"));
        if (GUILayout.Button(
                "Export Stable Vowel Pitches: 220/330/440 Hz"))
            status = ExportFixedCatPitchTest(ProjectRoot());
        EditorGUILayout.HelpBox(string.IsNullOrWhiteSpace(status)
            ? "This is standalone diagnostics. Mixing Alchemy is unchanged."
            : status, MessageType.Info);
    }

    private static void RunPendingRequest()
    {
        var path = PendingRequestPath();
        if (!File.Exists(path)) return;
        try
        {
            var request = JsonUtility.FromJson<DebugRequest>(
                File.ReadAllText(path));
            if (request == null || request.completed ||
                !request.enableSinePitchDebug) return;
            request.result = request.exportFixedCatPitchTest
                ? ExportFixedCatPitchTest(
                    request.fixedCatOutputDirectory)
                : request.exportCatPreview
                ? ExportCatPreview(request.sourcePath,
                    request.catOutputPath)
                : request.exportAbComparison
                    ? ExportAb(request.sourcePath, request.oldOutputPath,
                    request.libraryOutputPath, request.useOriginalEnvelope,
                    request.outputGain)
                    : Export(request.sourcePath, request.outputPath,
                        request.useOriginalEnvelope, request.outputGain);
            request.completed = true;
            File.WriteAllText(path, JsonUtility.ToJson(request, true));
            Debug.Log(request.result);
        }
        catch (Exception exception)
        {
            Debug.LogError("Sine pitch debug request failed: " +
                           exception.Message);
        }
    }

    private static string Export(string sourcePath, string outputPath,
        bool useEnvelope, float gain)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) ||
            !File.Exists(sourcePath))
            return "Sine pitch debug failed: source WAV not found.";
        if (string.IsNullOrWhiteSpace(outputPath))
            outputPath = DefaultOutputPath();

        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        if (vocal == null)
            return "Sine pitch debug failed: source WAV is not readable PCM16.";
        AudioClip sine = null;
        try
        {
            var generated = SinePitchDebugGenerator.Generate(vocal,
                FinePitchAnalysisSettings(), new SinePitchDebugSettings
                {
                    enableSinePitchDebug = true,
                    useOriginalEnvelope = useEnvelope,
                    outputGain = gain
                });
            sine = generated.clip;
            if (sine == null)
                return "Sine pitch debug failed: " + generated.failureReason;
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            WavAudioFile.Write(sine, outputPath);
            AssetDatabase.Refresh();
            return string.Format(
                "Sine pitch debug exported {0} voiced points to {1}",
                generated.voicedPitchPointCount, outputPath);
        }
        finally
        {
            DestroyImmediate(vocal);
            if (sine != null) DestroyImmediate(sine);
        }
    }

    private static string ExportAb(string sourcePath, string oldOutputPath,
        string libraryOutputPath, bool useEnvelope, float gain)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) ||
            !File.Exists(sourcePath))
            return "Pitch A/B failed: source WAV not found.";
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        if (vocal == null)
            return "Pitch A/B failed: source WAV is not readable PCM16.";
        AudioClip oldSine = null;
        AudioClip librarySine = null;
        try
        {
            var debug = new SinePitchDebugSettings
            {
                enableSinePitchDebug = true,
                useOriginalEnvelope = useEnvelope,
                outputGain = gain
            };
            var oldResult = SinePitchDebugGenerator.Generate(vocal,
                FinePitchAnalysisSettings(), debug);
            oldSine = oldResult.clip;
            var libraryAnalysis =
                AudioPitchEstimatorForUnityOffline.Analyze(vocal);
            var libraryResult = SinePitchDebugGenerator.Generate(vocal,
                libraryAnalysis, debug);
            librarySine = libraryResult.clip;
            if (oldSine == null || librarySine == null)
                return "Pitch A/B failed: " +
                       (oldResult.failureReason ??
                        libraryResult.failureReason ?? "unknown error");
            WavAudioFile.Write(oldSine, oldOutputPath);
            WavAudioFile.Write(librarySine, libraryOutputPath);
            AssetDatabase.Refresh();
            return string.Format(
                "Pitch A/B exported: YIN {0} voiced points; library SRH {1} voiced points.",
                oldResult.voicedPitchPointCount,
                libraryResult.voicedPitchPointCount);
        }
        finally
        {
            DestroyImmediate(vocal);
            if (oldSine != null) DestroyImmediate(oldSine);
            if (librarySine != null) DestroyImmediate(librarySine);
        }
    }

    private static string ExportCatPreview(string sourcePath,
        string outputPath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) ||
            !File.Exists(sourcePath))
            return "Cat pitch preview failed: source WAV not found.";
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        if (vocal == null)
            return "Cat pitch preview failed: source WAV is not readable.";
        var cat = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/CatMeow");
        if (cat == null)
        {
            DestroyImmediate(vocal);
            return "Cat pitch preview failed: CatMeow resource is missing.";
        }

        AudioClip rendered = null;
        try
        {
            var generated = ReplacementEffectProcessor.Process(vocal, cat,
                CatOneShotAnalysisSettings(), CatPreviewSettings());
            rendered = generated.clip;
            if (rendered == null)
                return "Cat pitch preview failed: " +
                       generated.failureReason;
            WavAudioFile.Write(rendered, outputPath);
            var csvPath = Path.Combine(
                Path.GetDirectoryName(outputPath) ?? "",
                Path.GetFileNameWithoutExtension(outputPath) +
                "_pitch_regions.csv");
            if (!string.IsNullOrWhiteSpace(generated.pitchDebugCsv))
                File.WriteAllText(csvPath, generated.pitchDebugCsv);
            AssetDatabase.Refresh();
            return string.Format(
                "Cat pitch preview exported {0} Vocal regions to {1}; " +
                "pitch CSV: {2}", generated.renderedRegionCount,
                outputPath, csvPath);
        }
        finally
        {
            DestroyImmediate(vocal);
            if (rendered != null) DestroyImmediate(rendered);
        }
    }

    private static ReplacementEffectProcessingSettings CatPreviewSettings()
    {
        return new ReplacementEffectProcessingSettings
        {
            perRegionTrigger = true,
            matchRegionDuration = false,
            maximumOneShotSeconds = .30f,
            useAudioPitchEstimatorStableRegionPitch = true,
            stablePitchEdgeTrimSeconds = .025f,
            useRelativeMelodyPitchMapping = true,
            maximumRelativePitchSemitones = 9f,
            melodyExaggeration = 1.35f,
            followPitch = true,
            followPitchCurve = false,
            muteUnvoicedPitch = false,
            followRhythm = true,
            pitchFollowAmount = 1f,
            basePitchHz = 680f,
            outputGain = 1f,
            originalGain = 0f,
            useRegionOverallGain = true,
            regionGainCompensation = 4f,
            minimumRegionGain = .5f,
            maximumRegionGain = 1f,
            followIntensity = false,
            fadeSeconds = 0f,
            releaseSeconds = .008f,
            loopCrossfadeSeconds = 0f,
            loopReplacement = false,
            minimumPitchRatio = .5946036f,
            maximumPitchRatio = 1.681793f,
            maximumPitchJumpSemitones = 7f,
            trimSilenceThreshold = .002f
        };
    }

    private static VocalAnalysisSettings CatOneShotAnalysisSettings()
    {
        var settings = FinePitchAnalysisSettings();
        settings.minimumRegionSeconds = .04f;
        settings.mergeGapSeconds = .025f;
        return settings;
    }

    private static string ExportFixedCatPitchTest(string outputDirectory)
    {
        var cat = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/CatStableVowel");
        if (cat == null)
            return "Fixed cat pitch test failed: CatStableVowel is missing.";
        if (string.IsNullOrWhiteSpace(outputDirectory))
            outputDirectory = ProjectRoot();
        Directory.CreateDirectory(outputDirectory);

        var targets = new[] { 220f, 330f, 440f };
        foreach (var target in targets)
        {
            var rendered = RenderFixedPitchOneShot(cat, 462.3f, target);
            try
            {
                WavAudioFile.Write(rendered, Path.Combine(outputDirectory,
                    string.Format("cat_stable_{0:0}hz.wav", target)));
            }
            finally
            {
                if (rendered != null) DestroyImmediate(rendered);
            }
        }
        AssetDatabase.Refresh();
        return "Stable-vowel pitch test exported 220Hz, 330Hz, and 440Hz WAV files.";
    }

    private static AudioClip RenderFixedPitchOneShot(AudioClip source,
        float sourcePitchHz, float targetPitchHz)
    {
        if (source == null || source.samples <= 0 || source.channels <= 0 ||
            source.frequency <= 0)
            throw new InvalidOperationException("Cat sample is empty.");
        var input = new float[source.samples * source.channels];
        if (!source.GetData(input, 0))
            throw new InvalidOperationException("Cat sample is unreadable.");

        var playbackRatio = Mathf.Clamp(targetPitchHz / sourcePitchHz,
            .05f, 8f);
        var outputFrames = Mathf.Max(1, Mathf.CeilToInt(
            source.samples / playbackRatio));
        var output = new float[outputFrames * source.channels];
        for (var frame = 0; frame < outputFrames; frame++)
        {
            var sourcePosition = frame * playbackRatio;
            var firstFrame = Mathf.Clamp((int)sourcePosition, 0,
                source.samples - 1);
            var secondFrame = Mathf.Min(firstFrame + 1,
                source.samples - 1);
            var blend = sourcePosition - firstFrame;
            for (var channel = 0; channel < source.channels; channel++)
            {
                var first = input[firstFrame * source.channels + channel];
                var second = input[secondFrame * source.channels + channel];
                output[frame * source.channels + channel] =
                    Mathf.Lerp(first, second, blend);
            }
        }

        var clip = AudioClip.Create(string.Format("cat_{0:0}hz",
                targetPitchHz), outputFrames, source.channels,
            source.frequency, false);
        if (!clip.SetData(output, 0))
        {
            DestroyImmediate(clip);
            throw new InvalidOperationException(
                "Fixed cat pitch output could not be written.");
        }
        return clip;
    }

    private static VocalAnalysisSettings FinePitchAnalysisSettings()
    {
        return new VocalAnalysisSettings
        {
            windowSeconds = .025f,
            hopSeconds = .008f,
            detectionThreshold = .04f,
            minimumRegionSeconds = .06f,
            mergeGapSeconds = .07f,
            pitchWindowSeconds = .055f,
            pitchHopSeconds = .02f,
            envelopeWindowSeconds = .02f,
            pitchFrameSizeSamples = 2048,
            pitchHopSizeSamples = 256,
            yinThreshold = .15f,
            minimumPitchConfidence = .80f,
            octaveCorrectionToleranceSemitones = 2.5f,
            medianSmoothingFrames = 5,
            minPitchHz = 70f,
            maxPitchHz = 800f,
            pitchSamplesPerRegion = 5,
            maximumPitchPointsPerRegion = 2048
        };
    }

    private static string FindLibraryVocal(string displayName)
    {
        var metadata = Path.Combine(Application.persistentDataPath,
            CareerResetStorage.LibraryDirectoryName, "library.json");
        if (!File.Exists(metadata)) return "";
        try
        {
            var library = JsonUtility.FromJson<LibraryData>(
                File.ReadAllText(metadata));
            if (library?.files == null) return "";
            foreach (var file in library.files)
                if (file != null && string.Equals(file.displayName,
                        displayName, StringComparison.OrdinalIgnoreCase))
                    return file.audioPath ?? "";
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Pitch debug library lookup failed: " +
                             exception.Message);
        }
        return "";
    }

    private static string ProjectRoot()
    {
        return Directory.GetParent(Application.dataPath).FullName;
    }

    private static string DefaultOutputPath()
    {
        return Path.Combine(ProjectRoot(), DefaultOutputName);
    }

    private static string PendingRequestPath()
    {
        return Path.Combine(ProjectRoot(), "Temp", RequestFileName);
    }
}
