using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class DogVocalizerDebugExporter
{
    public static void ExportPendingFromCommandLine()
    {
        var arguments = Environment.GetCommandLineArgs();
        string source = null;
        string output = null;
        for (var index = 0; index < arguments.Length - 1; index++)
        {
            if (arguments[index] == "-dogSource")
                source = arguments[index + 1];
            else if (arguments[index] == "-dogOutput")
                output = arguments[index + 1];
        }
        if (string.IsNullOrWhiteSpace(source) ||
            string.IsNullOrWhiteSpace(output))
        {
            Debug.LogError("Dog export requires -dogSource and -dogOutput.");
            return;
        }
        Debug.Log(Export(source, output));
    }

    private static string Export(string sourcePath, string outputPath)
    {
        if (!File.Exists(sourcePath))
            return "Dog Vocalizer export failed: Vocal WAV not found.";
        var vocal = WavAudioFile.Read(sourcePath,
            Path.GetFileNameWithoutExtension(sourcePath));
        var dog = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/DogHuskyBarkHowl");
        if (vocal == null || dog == null)
        {
            if (vocal != null) UnityEngine.Object.DestroyImmediate(vocal);
            return "Dog Vocalizer export failed: unreadable Vocal or Dog asset.";
        }

        AudioClip rendered = null;
        try
        {
            var generated = ReplacementEffectProcessor.Process(vocal, dog,
                RapAnalysisSettings(), DogSettings());
            rendered = generated.clip;
            if (rendered == null)
                return "Dog Vocalizer export failed: " +
                       generated.failureReason;
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            WavAudioFile.Write(rendered, outputPath);
            var csvPath = Path.Combine(directory ?? "",
                Path.GetFileNameWithoutExtension(outputPath) +
                "_events.csv");
            File.WriteAllText(csvPath, generated.pitchDebugCsv ?? "");
            AssetDatabase.Refresh();
            return string.Format(
                "Dog Vocalizer exported {0} Rap events to {1}; CSV: {2}",
                generated.renderedRegionCount, outputPath, csvPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(vocal);
            if (rendered != null)
                UnityEngine.Object.DestroyImmediate(rendered);
        }
    }

    private static VocalAnalysisSettings RapAnalysisSettings()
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
            maxPitchHz = 800f,
            pitchSamplesPerRegion = 5,
            maximumPitchPointsPerRegion = 2048
        };
    }

    private static ReplacementEffectProcessingSettings DogSettings()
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
            basePitchHz = 440f,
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
}
