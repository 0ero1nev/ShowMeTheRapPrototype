using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class HyperVocalDebugExporter
{
    private const string DefaultSource =
        "/Users/axis/Library/Application Support/AFTERBLUE RECORDS/" +
        "Show Me The Rap/music_library/builtin_rap_vocal.wav";

    [MenuItem("Tools/Show Me The Rap/Export Signalsmith Child Tests")]
    public static void ExportFromMenu()
    {
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "Exports/HyperVocal/SignalsmithTests");
        Debug.Log(Export(LatestRecordedVocal() ?? DefaultSource, output,
            "C# minor"));
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Show Me The Rap/Export Signalsmith Buzz Tests")]
    public static void ExportBuzzFromMenu()
    {
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "Exports/HyperVocal/BuzzTests");
        Debug.Log(ExportBuzz(LatestRecordedVocal() ?? DefaultSource, output));
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Show Me The Rap/Export Clean Child Tests")]
    public static void ExportCleanChildFromMenu()
    {
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "Exports/HyperVocal/CleanChildTests");
        Debug.Log(ExportCleanChild(LatestRecordedVocal() ?? DefaultSource,
            output));
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Show Me The Rap/Export Voice FX Texture Tests")]
    public static void ExportTextureMacrosFromMenu()
    {
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "exports/HyperVocal/TextureMacroTests");
        var source = File.Exists(DefaultSource)
            ? DefaultSource : LatestRecordedVocal();
        Debug.Log(ExportTextureMacros(source, output, "C# minor"));
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Show Me The Rap/Export Voice FX Texture A-B")]
    public static void ExportTextureAbFromMenu()
    {
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "exports/HyperVocal/TextureAB");
        var source = File.Exists(DefaultSource)
            ? DefaultSource : LatestRecordedVocal();
        Debug.Log(ExportTextureAb(source, output));
        AssetDatabase.Refresh();
    }

    public static void ExportTextureAbFromCommandLine()
    {
        var arguments = Environment.GetCommandLineArgs();
        var source = File.Exists(DefaultSource)
            ? DefaultSource : LatestRecordedVocal();
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "exports/HyperVocal/TextureAB");
        for (var index = 0; index < arguments.Length - 1; index++)
        {
            if (arguments[index] == "-hyperSource") source = arguments[index + 1];
            if (arguments[index] == "-hyperOutput") output = arguments[index + 1];
        }
        Debug.Log(ExportTextureAb(source, output));
    }

    [MenuItem("Tools/Show Me The Rap/Export Macrath Clean Child B Mix")]
    public static void ExportMacrathCleanChildBFromMenu()
    {
        var root = Directory.GetCurrentDirectory();
        var source = Path.Combine(root,
            "Exports/HyperVocal/MacrathCleanMix/Macrath_Source_PCM.wav");
        var output = Path.Combine(root,
            "Exports/HyperVocal/MacrathCleanMix/Macrath_CleanChild_B.wav");
        Debug.Log(ExportSingleCleanChild(source, output, 2.4f, 4f));
        AssetDatabase.Refresh();
    }

    public static void ExportFromCommandLine()
    {
        var arguments = Environment.GetCommandLineArgs();
        var source = DefaultSource;
        var output = Path.Combine(Directory.GetCurrentDirectory(),
            "Exports/HyperVocal/SignalsmithTests");
        var key = "C# minor";
        for (var index = 0; index < arguments.Length - 1; index++)
        {
            if (arguments[index] == "-hyperSource") source = arguments[index + 1];
            if (arguments[index] == "-hyperOutput") output = arguments[index + 1];
            if (arguments[index] == "-hyperKey") key = arguments[index + 1];
        }
        Debug.Log(Export(source, output, key));
    }

    private static string Export(string sourcePath, string outputDirectory,
        string keyAndScale)
    {
        if (!File.Exists(sourcePath))
            return "Hyper Vocal debug export failed: source Vocal not found.";
        var clip = WavAudioFile.Read(sourcePath, "Hyper Vocal Debug Source");
        if (clip == null)
            return "Hyper Vocal debug export failed: unreadable source WAV.";
        try
        {
            // Keep this diagnostic raw and controlled.  The effect's expander
            // is the only input cleanup stage; the separate microphone
            // denoiser would make A-D harder to compare.
            var monoOrStereo = WavAudioFile.CopySamples(clip);
            var testFrames = Mathf.Min(clip.samples,
                Mathf.RoundToInt(10f * clip.frequency));
            var tenSecondSource = new float[testFrames * clip.channels];
            Array.Copy(monoOrStereo, tenSecondSource,
                tenSecondSource.Length);
            monoOrStereo = tenSecondSource;
            var analysisClip = AudioClip.Create("Plastic Child Analysis",
                testFrames, clip.channels, clip.frequency, false);
            analysisClip.SetData(monoOrStereo, 0);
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
            UnityEngine.Object.DestroyImmediate(analysisClip);
            // Preserve mono input so Signalsmith is initialized with one
            // channel, exactly as requested for a mono vocal.
            var channels = clip.channels;
            Directory.CreateDirectory(outputDirectory);
            var tests = new (string name, float pitch, float formant)[]
            {
                ("Signalsmith_A", 3f, 4f),
                ("Signalsmith_B", 3f, 6f),
                ("Signalsmith_C", 3f, 8f),
                ("Signalsmith_D", 3f, 10f)
            };
            var manifest = new StringBuilder();
            manifest.AppendLine("Signalsmith Stretch child-voice diagnostics");
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine($"Signalsmith version: {SignalsmithStretchProcessor.Version}");
            manifest.AppendLine($"Signalsmith commit: {SignalsmithStretchProcessor.Commit}");
            manifest.AppendLine($"Sample rate: {clip.frequency} Hz");
            manifest.AppendLine($"Channels: {channels}");
            manifest.AppendLine($"Frames: {testFrames}");
            manifest.AppendLine("Audible chain: Pitch Correction -> Signalsmith Pitch/Formant -> Compressor -> Limiter");
            manifest.AppendLine("Distortion/Bitcrusher/Doubler/Chorus/Reverb/Air Exciter/EQ: bypassed");
            manifest.AppendLine();
            float[] trueB = null;
            foreach (var test in tests)
            {
                var samples = (float[])monoOrStereo.Clone();
                var effect = new HyperVocalEffect(clip.frequency, channels,
                    samples.Length);
                effect.SetTuning(keyAndScale);
                effect.SetPitchAnalysis(analysis);
                effect.SetSignalsmithDiagnostic(test.pitch, test.formant,
                    true);
                effect.Reset();
                effect.ProcessAudio(samples);
                Debug.Log($"{test.name}: Signalsmith={SignalsmithStretchProcessor.Version} " +
                          $"commit={SignalsmithStretchProcessor.Commit}, " +
                          $"Pitch={effect.LastPitchShiftSemitones:F2} st, " +
                          $"PitchFormantPreserve={effect.PitchProcessorFormantPreserve}, " +
                          $"Formant={effect.LastFormantShiftSemitones:F2} st, " +
                          $"FormantRatio={effect.LastFormantRatio:F4}, " +
                          $"FormantBase={effect.LastFormantBaseHz:F1} Hz, " +
                          $"CompensatePitch={effect.SignalsmithCompensatePitch}, " +
                          $"FormantInvocations={effect.FormantInvocationCount}, " +
                          $"NativeResult={effect.LastSignalsmithResultCode}");
                var path = Path.Combine(outputDirectory, test.name + ".wav");
                WavAudioFile.WriteSamples(samples, channels, clip.frequency,
                    path);
                manifest.AppendLine($"{test.name}.wav: " +
                    $"Pitch={effect.LastPitchShiftSemitones:F2} st, " +
                    $"Formant={effect.LastFormantShiftSemitones:F2} st, " +
                    $"FormantBase={effect.LastFormantBaseHz:F1} Hz, " +
                    $"compensatePitch={effect.SignalsmithCompensatePitch}, " +
                    $"nativeResult={effect.LastSignalsmithResultCode}");
                if (test.name == "Signalsmith_B") trueB = samples;
            }

            // Exercise the alternate API semantic without adding a fifth
            // deliverable.  This proves both compensate modes run on the same
            // B settings while A-D remain a clean true-mode comparison.
            var falseB = (float[])monoOrStereo.Clone();
            var falseEffect = new HyperVocalEffect(clip.frequency, channels,
                falseB.Length);
            falseEffect.SetTuning(keyAndScale);
            falseEffect.SetPitchAnalysis(analysis);
            falseEffect.SetSignalsmithDiagnostic(3f, 6f, false);
            falseEffect.Reset();
            falseEffect.ProcessAudio(falseB);
            var differenceSquared = 0d;
            for (var index = 0; index < falseB.Length; index++)
            {
                var difference = falseB[index] - trueB[index];
                differenceSquared += difference * difference;
            }
            Debug.Log($"Signalsmith compensatePitch A/B semantic check: " +
                      $"true-vs-false RMS={Math.Sqrt(differenceSquared / falseB.Length):F6}, " +
                      $"falseResult={falseEffect.LastSignalsmithResultCode}");
            manifest.AppendLine();
            manifest.AppendLine("compensatePitch semantic check at Pitch=+3, Formant=+6:");
            manifest.AppendLine($"true-vs-false RMS={Math.Sqrt(differenceSquared / falseB.Length):F6}, " +
                $"false nativeResult={falseEffect.LastSignalsmithResultCode}");
            File.WriteAllText(Path.Combine(outputDirectory,
                "Signalsmith_Test_Manifest.txt"), manifest.ToString());
            return "Exported four Signalsmith child tests to " +
                   outputDirectory;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportBuzz(string sourcePath, string outputDirectory)
    {
        if (!File.Exists(sourcePath))
            return "Signalsmith buzz export failed: source Vocal not found.";
        var clip = WavAudioFile.Read(sourcePath, "Signalsmith Buzz Source");
        if (clip == null)
            return "Signalsmith buzz export failed: unreadable source WAV.";
        try
        {
            var source = WavAudioFile.CopySamples(clip);
            var frames = Mathf.Min(clip.samples,
                Mathf.RoundToInt(10f * clip.frequency));
            var fixedSource = new float[frames * clip.channels];
            Array.Copy(source, fixedSource, fixedSource.Length);
            source = fixedSource;
            var current = HyperVocalEffect.Parameters.ForControls(
                HyperVocalEffect.DefaultTune, HyperVocalEffect.DefaultChild,
                HyperVocalEffect.DefaultCrush, HyperVocalEffect.DefaultWidth);
            var tests = new (string name, float pitch, float formant)[]
            {
                ("BuzzTest_A", current.pitch, current.formant),
                ("BuzzTest_B", 0f, current.formant),
                ("BuzzTest_C", current.pitch, 0f)
            };
            Directory.CreateDirectory(outputDirectory);
            var manifest = new StringBuilder();
            manifest.AppendLine("Signalsmith Buzz Isolation Diagnostics");
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine($"Signalsmith: {SignalsmithStretchProcessor.Version}");
            manifest.AppendLine($"Commit: {SignalsmithStretchProcessor.Commit}");
            manifest.AppendLine($"Input/output frames: {frames}/{frames}");
            manifest.AppendLine($"Sample rate/channels: {clip.frequency}/{clip.channels}");
            manifest.AppendLine("Chain: Original -> Signalsmith -> Gain -6 dB -> Limiter -1 dBFS");
            manifest.AppendLine("Formant Base: Signalsmith default (setFormantBase is not called)");
            manifest.AppendLine("All other FX including Pitch Correction: bypassed");
            manifest.AppendLine();

            foreach (var test in tests)
            {
                var samples = (float[])source.Clone();
                var effect = new HyperVocalEffect(clip.frequency,
                    clip.channels, samples.Length);
                effect.SetBuzzDiagnostic(test.pitch, test.formant);
                effect.Reset();
                effect.ProcessAudio(samples);
                var finalPeak = 0f;
                var finalSumSquares = 0d;
                for (var index = 0; index < samples.Length; index++)
                {
                    finalPeak = Mathf.Max(finalPeak, Mathf.Abs(samples[index]));
                    finalSumSquares += samples[index] * samples[index];
                }
                var finalRms = Mathf.Sqrt((float)(finalSumSquares /
                    samples.Length));
                var diagnostics = effect.LastSignalsmithDiagnostics;
                var maxAdjacentJump = 0f;
                var maxBoundaryJump = 0f;
                var boundaryJumpSum = 0d;
                var boundaryJumpCount = 0;
                for (var frame = 1; frame < frames; frame++)
                for (var channel = 0; channel < clip.channels; channel++)
                {
                    var index = frame * clip.channels + channel;
                    var jump = Mathf.Abs(samples[index] -
                        samples[index - clip.channels]);
                    maxAdjacentJump = Mathf.Max(maxAdjacentJump, jump);
                    if (diagnostics.intervalSamples > 0 &&
                        frame % diagnostics.intervalSamples == 0)
                    {
                        maxBoundaryJump = Mathf.Max(maxBoundaryJump, jump);
                        boundaryJumpSum += jump;
                        boundaryJumpCount++;
                    }
                }
                var path = Path.Combine(outputDirectory, test.name + ".wav");
                WavAudioFile.WriteSamples(samples, clip.channels,
                    clip.frequency, path);
                var line = $"{test.name}.wav: Pitch={test.pitch:F2} st, " +
                    $"Formant={test.formant:F2} st, " +
                    $"Base=DEFAULT, instance/preset/transpose/formant calls=" +
                    $"{diagnostics.instanceCreations}/{diagnostics.presetCalls}/" +
                    $"{diagnostics.transposeCalls}/{diagnostics.formantCalls}, " +
                    $"block={diagnostics.blockSamples}, " +
                    $"interval={diagnostics.intervalSamples}, " +
                    $"inputLatency={diagnostics.inputLatency}, " +
                    $"outputLatency={diagnostics.outputLatency}, " +
                    $"SignalsmithPeak={diagnostics.peak:F6}, " +
                    $"SignalsmithRMS={diagnostics.rms:F6}, " +
                    $">1={diagnostics.abovePositiveOne}, " +
                    $"<-1={diagnostics.belowNegativeOne}, " +
                    $"nonFinite={diagnostics.nonFinite}, " +
                    $"FinalPeak={finalPeak:F6}, FinalRMS={finalRms:F6}, " +
                    $"MaxAdjacentJump={maxAdjacentJump:F6}, " +
                    $"MaxBlockBoundaryJump={maxBoundaryJump:F6}, " +
                    $"MeanBlockBoundaryJump=" +
                    $"{(boundaryJumpCount > 0 ? boundaryJumpSum / boundaryJumpCount : 0):F6}, " +
                    $"nativeResult={effect.LastSignalsmithResultCode}";
                manifest.AppendLine(line);
                Debug.Log(line);
            }
            File.WriteAllText(Path.Combine(outputDirectory,
                "BuzzTest_Manifest.txt"), manifest.ToString());
            return "Exported three Signalsmith buzz isolation tests to " +
                   outputDirectory;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportCleanChild(string sourcePath,
        string outputDirectory)
    {
        if (!File.Exists(sourcePath))
            return "Clean Child export failed: source Vocal not found.";
        var clip = WavAudioFile.Read(sourcePath, "Clean Child Source");
        if (clip == null)
            return "Clean Child export failed: unreadable source WAV.";
        try
        {
            var completeSource = WavAudioFile.CopySamples(clip);
            var frames = Mathf.Min(clip.samples,
                Mathf.RoundToInt(10f * clip.frequency));
            var source = new float[frames * clip.channels];
            Array.Copy(completeSource, source, source.Length);

            // Read the authored values which produced BuzzTest_A.  The four
            // variants derive from these values rather than duplicating or
            // guessing their numeric values in the exporter.
            var buzzA = HyperVocalEffect.Parameters.ForControls(
                HyperVocalEffect.DefaultTune, HyperVocalEffect.DefaultChild,
                HyperVocalEffect.DefaultCrush, HyperVocalEffect.DefaultWidth);
            var tests = new (string name, float pitch, float formant)[]
            {
                ("CleanChild_A", buzzA.pitch * .70f, buzzA.formant * .70f),
                ("CleanChild_B", buzzA.pitch * .80f, buzzA.formant * .80f),
                ("CleanChild_C", buzzA.pitch * .90f, buzzA.formant * .75f),
                ("CleanChild_D", buzzA.pitch * .75f, buzzA.formant * .90f)
            };
            Directory.CreateDirectory(outputDirectory);
            var manifest = new StringBuilder();
            manifest.AppendLine("Clean Child Signalsmith Diagnostics");
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine($"Signalsmith: {SignalsmithStretchProcessor.Version}");
            manifest.AppendLine($"Commit: {SignalsmithStretchProcessor.Commit}");
            manifest.AppendLine($"BuzzTest_A actual Pitch: {buzzA.pitch:F2} semitones");
            manifest.AppendLine($"BuzzTest_A actual Formant: {buzzA.formant:F2} semitones");
            manifest.AppendLine("BuzzTest_A compensatePitch: true");
            manifest.AppendLine("BuzzTest_A Formant Base: DEFAULT");
            manifest.AppendLine("Chain: Original -> Signalsmith -> Gain -6 dB -> Limiter -1 dBFS");
            manifest.AppendLine("Pitch/Formant are fixed for the complete file; all other FX are bypassed.");
            manifest.AppendLine();

            foreach (var test in tests)
            {
                var samples = (float[])source.Clone();
                var effect = new HyperVocalEffect(clip.frequency,
                    clip.channels, samples.Length);
                effect.SetBuzzDiagnostic(test.pitch, test.formant);
                effect.Reset();
                effect.ProcessAudio(samples);
                var diagnostics = effect.LastSignalsmithDiagnostics;
                var finalPeak = 0f;
                var finalSumSquares = 0d;
                for (var index = 0; index < samples.Length; index++)
                {
                    finalPeak = Mathf.Max(finalPeak, Mathf.Abs(samples[index]));
                    finalSumSquares += samples[index] * samples[index];
                }
                var finalRms = Mathf.Sqrt((float)(finalSumSquares /
                    samples.Length));
                var path = Path.Combine(outputDirectory, test.name + ".wav");
                WavAudioFile.WriteSamples(samples, clip.channels,
                    clip.frequency, path);
                var line = $"{test.name}.wav: Pitch={test.pitch:F2} st, " +
                    $"Formant={test.formant:F2} st, " +
                    $"compensatePitch={effect.SignalsmithCompensatePitch}, " +
                    $"FormantBase=DEFAULT, block={diagnostics.blockSamples}, " +
                    $"interval={diagnostics.intervalSamples}, " +
                    $"instance/preset/transpose/formant=" +
                    $"{diagnostics.instanceCreations}/{diagnostics.presetCalls}/" +
                    $"{diagnostics.transposeCalls}/{diagnostics.formantCalls}, " +
                    $"SignalsmithPeak={diagnostics.peak:F6}, " +
                    $"SignalsmithRMS={diagnostics.rms:F6}, " +
                    $">1={diagnostics.abovePositiveOne}, " +
                    $"<-1={diagnostics.belowNegativeOne}, " +
                    $"nonFinite={diagnostics.nonFinite}, " +
                    $"FinalPeak={finalPeak:F6}, FinalRMS={finalRms:F6}, " +
                    $"nativeResult={effect.LastSignalsmithResultCode}";
                manifest.AppendLine(line);
                Debug.Log(line);
            }
            File.WriteAllText(Path.Combine(outputDirectory,
                "CleanChild_Manifest.txt"), manifest.ToString());
            return "Exported four Clean Child tests to " + outputDirectory;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportSingleCleanChild(string sourcePath,
        string outputPath, float pitch, float formant)
    {
        var clip = WavAudioFile.Read(sourcePath, "Macrath Clean Child Source");
        if (clip == null)
            return "Macrath Clean Child export failed: unreadable source.";
        try
        {
            var original = WavAudioFile.CopySamples(clip);
            var samples = (float[])original.Clone();
            var effect = new HyperVocalEffect(clip.frequency, clip.channels,
                samples.Length);
            effect.SetBuzzDiagnostic(pitch, formant);
            effect.Reset();
            effect.ProcessAudio(samples);

            // Verify that the actual game defaults now render sample-for-
            // sample like the approved clean diagnostic path.
            var productionSamples = (float[])original.Clone();
            var production = new HyperVocalEffect(clip.frequency,
                clip.channels, productionSamples.Length);
            production.SetControls(HyperVocalEffect.DefaultTune,
                HyperVocalEffect.DefaultChild, HyperVocalEffect.DefaultCrush,
                HyperVocalEffect.DefaultWidth);
            production.Reset();
            production.ProcessAudio(productionSamples);
            var maximumDifference = 0f;
            var differenceSquared = 0d;
            for (var index = 0; index < samples.Length; index++)
            {
                var difference = productionSamples[index] - samples[index];
                maximumDifference = Mathf.Max(maximumDifference,
                    Mathf.Abs(difference));
                differenceSquared += difference * difference;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            WavAudioFile.WriteSamples(samples, clip.channels, clip.frequency,
                outputPath);
            var diagnostics = effect.LastSignalsmithDiagnostics;
            var manifest = new StringBuilder();
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine("Preset: CleanChild_B single clean mix");
            manifest.AppendLine($"Pitch: {pitch:F2} semitones");
            manifest.AppendLine($"Formant: {formant:F2} semitones");
            manifest.AppendLine("compensatePitch: true");
            manifest.AppendLine("Formant Base: DEFAULT");
            manifest.AppendLine("Chain: Original -> Signalsmith -> Gain -6 dB -> Limiter -1 dBFS");
            manifest.AppendLine("Pitch Correction/Compression/EQ/Distortion/Denoise/Width/Reverb: bypassed");
            manifest.AppendLine($"Signalsmith instance/preset/transpose/formant calls: " +
                $"{diagnostics.instanceCreations}/{diagnostics.presetCalls}/" +
                $"{diagnostics.transposeCalls}/{diagnostics.formantCalls}");
            manifest.AppendLine($"Peak/RMS before gain: " +
                $"{diagnostics.peak:F6}/{diagnostics.rms:F6}");
            manifest.AppendLine($">1/<-1/nonFinite: " +
                $"{diagnostics.abovePositiveOne}/" +
                $"{diagnostics.belowNegativeOne}/{diagnostics.nonFinite}");
            manifest.AppendLine($"Native result: {effect.LastSignalsmithResultCode}");
            manifest.AppendLine($"Production-default comparison max/RMS difference: " +
                $"{maximumDifference:F9}/" +
                $"{Math.Sqrt(differenceSquared / samples.Length):F9}");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(outputPath),
                "Macrath_CleanChild_B_Manifest.txt"), manifest.ToString());
            return "Exported Macrath CleanChild_B mix to " + outputPath;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportTextureMacros(string sourcePath,
        string outputDirectory, string keyAndScale)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return "Voice FX texture export failed: source Vocal not found.";
        var clip = WavAudioFile.Read(sourcePath, "Voice FX Texture Source");
        if (clip == null)
            return "Voice FX texture export failed: unreadable source WAV.";
        try
        {
            var allSamples = WavAudioFile.CopySamples(clip);
            var frames = Mathf.Min(clip.samples,
                Mathf.RoundToInt(10f * clip.frequency));
            var source = new float[frames * clip.channels];
            Array.Copy(allSamples, source, source.Length);
            var analysisClip = AudioClip.Create("Voice FX Texture Analysis",
                frames, clip.channels, clip.frequency, false);
            analysisClip.SetData(source, 0);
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
            UnityEngine.Object.DestroyImmediate(analysisClip);

            Directory.CreateDirectory(outputDirectory);
            var tests = new (string suffix, float texture)[]
            {
                ("0", 0f), ("30", .30f), ("50", .50f),
                ("70", .70f), ("85", .85f), ("97", .97f), ("100", 1f)
            };
            var manifest = new StringBuilder();
            manifest.AppendLine("Voice FX Texture Macro Diagnostics");
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine("Correction Macro: 65");
            manifest.AppendLine("Space Macro: 70");
            manifest.AppendLine("Only Texture Macro changes between files.");
            manifest.AppendLine("Texture uses pre-drive, slow compression, warm saturation, asymmetric soft clipping and a parallel band-limited dirty layer.");
            manifest.AppendLine("Noise is envelope-gated and limited to 3% at Texture 100; Bit Crush only enters above 90% and peaks at 0.5%.");
            manifest.AppendLine();
            float[] cleanTextureReference = null;
            float[] cleanReferenceEnvelope = null;
            foreach (var test in tests)
            {
                var samples = (float[])source.Clone();
                var effect = new HyperVocalEffect(clip.frequency,
                    clip.channels, samples.Length);
                effect.SetTuning(keyAndScale);
                effect.SetPitchAnalysis(analysis);
                effect.SetMacroControls(.65f, test.texture, .70f);
                effect.Reset();
                effect.ProcessAudio(samples);
                if (cleanTextureReference == null)
                {
                    cleanTextureReference = (float[])samples.Clone();
                    cleanReferenceEnvelope = BuildEnvelope(
                        cleanTextureReference, clip.channels, clip.frequency);
                }
                var peak = 0f;
                var energy = 0d;
                var textureDeltaEnergy = 0d;
                var activeDeltaEnergy = 0d;
                var activeDeltaCount = 0;
                var highBandActivity = 0d;
                var quietDeltaPeak = 0f;
                for (var index = 0; index < samples.Length; index++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
                    energy += samples[index] * samples[index];
                    var textureDelta = samples[index] -
                                       cleanTextureReference[index];
                    textureDeltaEnergy += textureDelta * textureDelta;
                    var referenceLevel = cleanReferenceEnvelope[
                        index / clip.channels];
                    if (referenceLevel > .02f)
                    {
                        activeDeltaEnergy += textureDelta * textureDelta;
                        activeDeltaCount++;
                    }
                    else if (referenceLevel < .0005f)
                        quietDeltaPeak = Mathf.Max(quietDeltaPeak,
                            Mathf.Abs(textureDelta));
                    if (index >= clip.channels)
                        highBandActivity += Mathf.Abs(samples[index] -
                            samples[index - clip.channels]);
                }
                var fileName = $"voicefx_texture_{test.suffix}.wav";
                WavAudioFile.WriteSamples(samples, clip.channels,
                    clip.frequency, Path.Combine(outputDirectory, fileName));
                manifest.AppendLine($"{fileName}: peak={peak:F6}, " +
                    $"rms={Math.Sqrt(energy / samples.Length):F6}, " +
                    $"textureDeltaRms={Math.Sqrt(textureDeltaEnergy / samples.Length):F6}, " +
                    $"activeTextureDeltaRms={Math.Sqrt(activeDeltaEnergy / Mathf.Max(1, activeDeltaCount)):F6}, " +
                    $"adjacentActivity={highBandActivity / samples.Length:F6}, " +
                    $"quietReferenceDeltaPeak={quietDeltaPeak:F6}");
            }
            File.WriteAllText(Path.Combine(outputDirectory,
                "voicefx_texture_manifest.txt"), manifest.ToString());
            return "Exported seven Voice FX texture tests to " +
                   outputDirectory;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static string ExportTextureAb(string sourcePath,
        string outputDirectory)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return "Voice FX texture A/B export failed: source Vocal not found.";
        var clip = WavAudioFile.Read(sourcePath, "Voice FX Texture A-B Source");
        if (clip == null)
            return "Voice FX texture A/B export failed: unreadable source WAV.";
        AudioClip analysisClip = null;
        AudioClip targetSpace0 = null;
        AudioClip targetSpace90 = null;
        try
        {
            var allSamples = WavAudioFile.CopySamples(clip);
            var frames = Mathf.Min(clip.samples,
                Mathf.RoundToInt(10f * clip.frequency));
            var source = new float[frames * clip.channels];
            Array.Copy(allSamples, source, source.Length);
            Directory.CreateDirectory(outputDirectory);
            var stages = new[]
            {
                ("A_Raw", HyperVocalTextureDebugStage.Raw),
                ("B_Compression", HyperVocalTextureDebugStage.CompressionOnly),
                ("C_Compression_Saturation", HyperVocalTextureDebugStage.CompressionSaturation),
                ("D_Compression_Saturation_SoftClip", HyperVocalTextureDebugStage.CompressionSaturationSoftClip),
                ("E_Full_New_Texture", HyperVocalTextureDebugStage.FullNewTexture),
                ("F_Old_Texture", HyperVocalTextureDebugStage.OldTexture)
            };
            var manifest = new StringBuilder();
            manifest.AppendLine("Voice FX Texture A/B Diagnostics");
            manifest.AppendLine($"Source: {sourcePath}");
            manifest.AppendLine("A-F use Texture 97, Correction 0, Space 0 and RMS-matched debug gain.");
            manifest.AppendLine("Target_17_97_0 and Target_17_97_90 use the production mixer path; only Space changes.");
            manifest.AppendLine();
            foreach (var stage in stages)
            {
                var samples = (float[])source.Clone();
                var effect = new HyperVocalEffect(clip.frequency,
                    clip.channels, samples.Length);
                effect.SetTextureDebugStage(stage.Item2);
                effect.Reset();
                effect.ProcessAudio(samples);
                var path = Path.Combine(outputDirectory, stage.Item1 + ".wav");
                WavAudioFile.WriteSamples(samples, clip.channels,
                    clip.frequency, path);
                manifest.AppendLine($"{stage.Item1}.wav: rms={Rms(samples):F6}, " +
                    $"peak={Peak(samples):F6}, makeup={effect.LastMakeupGainDb:F2} dB");
            }

            analysisClip = AudioClip.Create("Texture 17 97 90 Source", frames,
                clip.channels, clip.frequency, false);
            analysisClip.SetData(source, 0);
            var file = new MusicFileData
            {
                id = "texture-17-97-90-vocal", type = MusicFileType.Vocal,
                clip = analysisClip
            };
            var mixAnalysis = new MixAnalysisResult
            {
                anchorIndex = 0, archetype = MixArchetype.Clean,
                fileName = "Texture 17 97 90"
            };
            mixAnalysis.inputInfluences.Add(1f);
            targetSpace0 = AudioMixProcessor.Render(new[] { file }, mixAnalysis,
                179790, hyperVocalEnabled: true, correctionMacro: .17f,
                textureMacro: .97f, spaceMacro: 0f);
            targetSpace90 = AudioMixProcessor.Render(new[] { file }, mixAnalysis,
                179790, hyperVocalEnabled: true, correctionMacro: .17f,
                textureMacro: .97f, spaceMacro: .90f);
            if (targetSpace0 != null)
            {
                var targetSamples = WavAudioFile.CopySamples(targetSpace0);
                WavAudioFile.WriteSamples(targetSamples, targetSpace0.channels,
                    targetSpace0.frequency, Path.Combine(outputDirectory,
                        "Target_17_97_0.wav"));
                manifest.AppendLine($"Target_17_97_0.wav: channels={targetSpace0.channels}, " +
                    $"rms={Rms(targetSamples):F6}, peak={Peak(targetSamples):F6}");
            }
            if (targetSpace90 != null)
            {
                var targetSamples = WavAudioFile.CopySamples(targetSpace90);
                WavAudioFile.WriteSamples(targetSamples, targetSpace90.channels,
                    targetSpace90.frequency, Path.Combine(outputDirectory,
                        "Target_17_97_90.wav"));
                manifest.AppendLine($"Target_17_97_90.wav: channels={targetSpace90.channels}, " +
                    $"rms={Rms(targetSamples):F6}, peak={Peak(targetSamples):F6}");
            }
            File.WriteAllText(Path.Combine(outputDirectory,
                "Texture_AB_Manifest.txt"), manifest.ToString());
            return "Exported Texture A-F plus production 17/97/90 to " +
                   outputDirectory;
        }
        finally
        {
            if (targetSpace0 != null)
                UnityEngine.Object.DestroyImmediate(targetSpace0);
            if (targetSpace90 != null)
                UnityEngine.Object.DestroyImmediate(targetSpace90);
            if (analysisClip != null)
                UnityEngine.Object.DestroyImmediate(analysisClip);
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    private static float Rms(float[] samples)
    {
        if (samples == null || samples.Length == 0) return 0f;
        double energy = 0d;
        for (var index = 0; index < samples.Length; index++)
            energy += samples[index] * samples[index];
        return Mathf.Sqrt((float)(energy / samples.Length));
    }

    private static float Peak(float[] samples)
    {
        var peak = 0f;
        if (samples == null) return peak;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        return peak;
    }

    private static string LatestRecordedVocal()
    {
        var library = Path.Combine(Application.persistentDataPath,
            "music_library");
        return Directory.Exists(library)
            ? Directory.GetFiles(library, "vocal_*.wav")
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
    }

    private static float[] BuildEnvelope(float[] samples, int channels,
        int sampleRate)
    {
        var frames = samples.Length / channels;
        var result = new float[frames];
        var attack = 1f - Mathf.Exp(-1f / (.003f * sampleRate));
        var release = 1f - Mathf.Exp(-1f / (.080f * sampleRate));
        var envelope = 0f;
        for (var frame = 0; frame < frames; frame++)
        {
            var level = 0f;
            for (var channel = 0; channel < channels; channel++)
                level = Mathf.Max(level, Mathf.Abs(
                    samples[frame * channels + channel]));
            envelope += (level - envelope) *
                        (level > envelope ? attack : release);
            result[frame] = envelope;
        }
        return result;
    }
}
