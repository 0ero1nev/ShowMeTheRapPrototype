using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class MicrophoneNoiseDebugExporter
{
    [MenuItem("Tools/Show Me The Rap/Export Latest Mic Denoise + Pitch Preview")]
    public static void ExportLatestPreview()
    {
        var library = Path.Combine(Application.persistentDataPath,
            "music_library");
        var sourcePath = Directory.Exists(library)
            ? Directory.GetFiles(library, "vocal_*.wav")
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
        if (string.IsNullOrEmpty(sourcePath))
        {
            Debug.LogWarning("No recorded microphone vocal was found.");
            return;
        }

        var clip = WavAudioFile.Read(sourcePath, "Mic Denoise V2 Source");
        if (clip == null)
        {
            Debug.LogWarning("Latest microphone vocal could not be read.");
            return;
        }
        try
        {
            var samples = WavAudioFile.CopySamples(clip);
            MicrophoneNoiseReducer.Process(samples, clip.channels,
                clip.frequency);
            var analysisClip = AudioClip.Create("Mic Denoise V2 Analysis",
                clip.samples, clip.channels, clip.frequency, false);
            analysisClip.SetData(samples, 0);
            var analysis = VocalPitchAnalyzer.Analyze(analysisClip,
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
                });
            var effect = new HyperVocalEffect(clip.frequency, clip.channels,
                samples.Length);
            effect.SetControls(0f, .8571429f, 0f, 0f);
            effect.SetPitchAnalysis(analysis);
            effect.Reset();
            effect.ProcessAudio(samples);
            var outputDirectory = Path.Combine(Directory.GetCurrentDirectory(),
                "Exports/HyperVocal/MicrophoneDenoiseV2");
            Directory.CreateDirectory(outputDirectory);
            var outputPath = Path.Combine(outputDirectory,
                "LatestMic_DenoiseV2_PitchPlus6.wav");
            WavAudioFile.WriteSamples(samples, clip.channels, clip.frequency,
                outputPath);
            UnityEngine.Object.DestroyImmediate(analysisClip);
            Debug.Log("Exported microphone denoise V2 preview: " + outputPath);
            AssetDatabase.Refresh();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}
