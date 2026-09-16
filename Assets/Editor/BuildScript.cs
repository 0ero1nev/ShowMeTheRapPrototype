using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;

public static class BuildScript
{
    public static void Build()
    {
        BuildPlayer("macOS", false);
    }

    public static void BuildFirstDemo()
    {
        BuildPlayer("FirstDemo-macOS", false);
    }

    public static void BuildIntel()
    {
        BuildPlayer("macOS-Intel", true);
    }

    [MenuItem("Build/Rap Or Die/Windows itch.io Package")]
    public static void BuildWindows()
    {
        var scenes = new[] { "Assets/Scenes/ShowMeTheRapDemo.unity" };
        var projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var outputDir = Path.Combine(projectRoot, "Builds", "Windows");
        ConfigureDesktopWindow();
        // A Windows player is a group of sibling files and directories. Clear
        // the previous group first so renamed Unity/Tuanjie binaries or stale
        // managed assemblies cannot leak into the new test package.
        if (Directory.Exists(outputDir))
            Directory.Delete(outputDir, true);
        Directory.CreateDirectory(outputDir);
        var path = Path.Combine(outputDir, "RAP OR DIE.exe");

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone,
            ScriptingImplementation.Mono2x);
        var report = BuildPipeline.BuildPlayer(
            scenes, path, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(
                $"Windows x64 build failed: {report.summary.result} ({report.summary.totalErrors} errors)");

        RemoveDebugInformationDirectories(outputDir);
        BundleWindowsRuntime(outputDir);
        Debug.Log($"Windows build complete: {path} ({report.summary.totalSize} bytes)");
    }

    private static void BuildPlayer(string outputFolder, bool intelRuntime)
    {
        var scenes = new[] { "Assets/Scenes/ShowMeTheRapDemo.unity" };
        var projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var outputDir = Path.Combine(projectRoot, "Builds", outputFolder);
        ConfigureDesktopWindow();
        if (Directory.Exists(outputDir))
            Directory.Delete(outputDir, true);
        Directory.CreateDirectory(outputDir);
        var path = Path.Combine(outputDir, "RAP OR DIE.app");
        var report = BuildPipeline.BuildPlayer(
            scenes, path, BuildTarget.StandaloneOSX, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(
                $"macOS build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
        RemoveDebugInformationDirectories(outputDir);
        if (intelRuntime)
            BundleIntelRuntime(path);
        else
            BundleLocalRuntime(path);
        Debug.Log($"Build complete: {path} ({report.summary.totalSize} bytes)");
    }

    private static void ConfigureDesktopWindow()
    {
        // The game owns Alt+Enter/F11 so the shortcut works from every modal
        // without Unity's native switch also toggling it a second time.
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = false;
    }

    private static void BundleIntelRuntime(string appPath)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        // The optional Signalsmith plug-in currently ships as ARM64 only.
        // Intel builds use the existing managed DSP fallback instead of
        // carrying a binary that dyld cannot load on x86_64.
        var armOnlySignalsmith = Path.Combine(appPath, "Contents", "PlugIns",
            "libSignalsmithUnity.dylib");
        if (File.Exists(armOnlySignalsmith))
            File.Delete(armOnlySignalsmith);
        var resources = Path.Combine(appPath, "Contents", "Resources");
        var runtimeRoot = Path.Combine(resources, "Runtime");
        if (Directory.Exists(runtimeRoot))
            Directory.Delete(runtimeRoot, true);
        Directory.CreateDirectory(runtimeRoot);

        var whisperRoot = Path.Combine(runtimeRoot, "Whisper");
        CopyDirectory(Path.Combine(home, ".rapordie-ai", "whisper-x86_64"),
            whisperRoot);
        var whisperModels = Path.Combine(whisperRoot, "models");
        RecreateDirectory(whisperModels);
        var sourceWhisperModels = Path.Combine(home, "whisper-models");
        CopyFileCreatingDirectory(
            Path.Combine(sourceWhisperModels, "ggml-base.bin"),
            Path.Combine(whisperModels, "ggml-base.bin"));

        var ollamaRoot = Path.Combine(runtimeRoot, "Ollama");
        var ollamaModels = Path.Combine(ollamaRoot, "models");
        CopyDirectory("/Applications/Ollama.app/Contents/Resources", ollamaRoot);
        RecreateDirectory(ollamaModels);
        CopyOllamaCommentModel(home, ollamaModels);

        File.WriteAllText(Path.Combine(runtimeRoot, "THIRD_PARTY_NOTICES.txt"),
            "RapOrDie private Intel test runtime bundle\n\n" +
            "Whisper and whisper.cpp are licensed under the MIT License. https://github.com/ggml-org/whisper.cpp\n" +
            "Qwen2.5-1.5B-Instruct is licensed under Apache License 2.0.\n" +
            "Qwen copyright Alibaba Cloud. https://github.com/QwenLM\n" +
            "Ollama is licensed under the MIT License. https://github.com/ollama/ollama\n" +
            "This package is for private testing; complete dependency notices must be audited before public distribution.\n");
    }

    private static void BundleWindowsRuntime(string outputDir)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var runtimeRoot = Path.Combine(outputDir, "Runtime");
        if (Directory.Exists(runtimeRoot))
            Directory.Delete(runtimeRoot, true);
        Directory.CreateDirectory(runtimeRoot);

        var whisperRoot = Path.Combine(runtimeRoot, "Whisper");
        CopyDirectory(Path.Combine(home, ".rapordie-ai", "whisper-windows-x86_64"),
            whisperRoot);
        PruneWindowsWhisperRuntime(whisperRoot);
        var whisperModels = Path.Combine(whisperRoot, "models");
        RecreateDirectory(whisperModels);
        var sourceWhisperModels = Path.Combine(home, "whisper-models");
        CopyFileCreatingDirectory(
            Path.Combine(sourceWhisperModels, "ggml-base.bin"),
            Path.Combine(whisperModels, "ggml-base.bin"));

        var ollamaRoot = Path.Combine(runtimeRoot, "Ollama");
        CopyDirectory(Path.Combine(home, ".rapordie-ai", "ollama-windows-x86_64"),
            ollamaRoot);
        PruneWindowsOllamaRuntime(ollamaRoot);
        var ollamaModels = Path.Combine(ollamaRoot, "models");
        RecreateDirectory(ollamaModels);
        CopyOllamaCommentModel(home, ollamaModels);

        File.WriteAllText(Path.Combine(runtimeRoot, "THIRD_PARTY_NOTICES.txt"),
            "RapOrDie private Windows x64 test runtime bundle\r\n\r\n" +
            "Whisper and whisper.cpp are licensed under the MIT License. https://github.com/ggml-org/whisper.cpp\r\n" +
            "Qwen2.5-1.5B-Instruct is licensed under Apache License 2.0.\r\n" +
            "Qwen copyright Alibaba Cloud. https://github.com/QwenLM\r\n" +
            "Ollama is licensed under the MIT License. https://github.com/ollama/ollama\r\n" +
            "This package is for private testing; complete dependency notices must be audited before public distribution.\r\n");
    }

    private static void BundleLocalRuntime(string appPath)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var resources = Path.Combine(appPath, "Contents", "Resources");
        var runtimeRoot = Path.Combine(resources, "Runtime");
        if (Directory.Exists(runtimeRoot))
            Directory.Delete(runtimeRoot, true);
        Directory.CreateDirectory(runtimeRoot);

        var qwenRoot = Path.Combine(runtimeRoot, "Qwen");
        Directory.CreateDirectory(qwenRoot);
        CopyDirectory(
            "/opt/homebrew/Caskroom/miniconda/base/envs/qwen3-asr",
            Path.Combine(runtimeRoot, "QwenRuntime"));
        File.Copy(
            Path.Combine(Application.dataPath, "..", "Tools", "Qwen3ASRExperiment", "qwen3_asr_test.py"),
            Path.Combine(qwenRoot, "qwen3_asr_test.py"), true);
        var qwenCache = Path.Combine(home, ".cache", "huggingface", "hub",
            "models--Qwen--Qwen3-ASR-0.6B-hf");
        var revision = File.ReadAllText(Path.Combine(qwenCache, "refs", "main")).Trim();
        CopyDirectory(Path.Combine(qwenCache, "snapshots", revision),
            Path.Combine(qwenRoot, "Qwen3-ASR-0.6B-hf"));

        var ollamaRoot = Path.Combine(runtimeRoot, "Ollama");
        var ollamaModels = Path.Combine(ollamaRoot, "models");
        CopyDirectory("/Applications/Ollama.app/Contents/Resources", ollamaRoot);
        RecreateDirectory(ollamaModels);
        CopyOllamaCommentModel(home, ollamaModels);

        File.WriteAllText(Path.Combine(runtimeRoot, "THIRD_PARTY_NOTICES.txt"),
            "RapOrDie private test runtime bundle\n\n" +
            "Qwen3-ASR-0.6B-hf and Qwen2.5-1.5B-Instruct are licensed under Apache License 2.0.\n" +
            "Qwen copyright Alibaba Cloud. https://github.com/QwenLM\n" +
            "Ollama is licensed under the MIT License. https://github.com/ollama/ollama\n" +
            "The bundled Python runtime contains third-party open-source dependencies.\n" +
            "This package is for private testing; complete dependency notices must be audited before public distribution.\n");
    }

    private static void CopyOllamaCommentModel(string home, string ollamaModels)
    {
        var sourceModels = Path.Combine(home, ".ollama", "models");
        var manifestRelative = Path.Combine("manifests", "registry.ollama.ai",
            "library", "qwen2.5", "1.5b");
        CopyFileCreatingDirectory(Path.Combine(sourceModels, manifestRelative),
            Path.Combine(ollamaModels, manifestRelative));
        var qwen25Blobs = new[]
        {
            "sha256-377ac4d7aeefd5b870c9fccff9a6d4df36901d99fe3277c2f755bc401601ba1c",
            "sha256-183715c435899236895da3869489cc30ac241476b4971a20285b1a462818a5b4",
            "sha256-66b9ea09bd5b7099cbb4fc820f31b575c0366fa439b08245566692c6784e281e",
            "sha256-eb4402837c7829a690fa845de4d7f3fd842c2adee476d5341da8a46ea9255175",
            "sha256-832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e"
        };
        foreach (var blob in qwen25Blobs)
            CopyFileCreatingDirectory(Path.Combine(sourceModels, "blobs", blob),
                Path.Combine(ollamaModels, "blobs", blob));
    }

    private static void PruneWindowsWhisperRuntime(string whisperRoot)
    {
        // whisper-cli imports whisper.dll and ggml.dll. SDL2 is used by the
        // interactive examples and parakeet.dll belongs to a different ASR
        // backend; neither is loaded by Rap Or Die's CLI path.
        DeleteFileIfPresent(Path.Combine(whisperRoot, "SDL2.dll"));
        DeleteFileIfPresent(Path.Combine(whisperRoot, "parakeet.dll"));
    }

    private static void PruneWindowsOllamaRuntime(string ollamaRoot)
    {
        // Rap Or Die serves an existing model. Quantization is a developer tool
        // and is not part of either `ollama serve` or llama-server inference.
        var library = Path.Combine(ollamaRoot, "lib", "ollama");
        DeleteFileIfPresent(Path.Combine(library, "llama-quantize.exe"));
        DeleteFileIfPresent(Path.Combine(library,
            "libllama-quantize-impl.dll"));
    }

    private static void DeleteFileIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static void RecreateDirectory(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, true);
        Directory.CreateDirectory(path);
    }

    private static void CopyFileCreatingDirectory(string source, string destination)
    {
        if (!File.Exists(source))
            throw new BuildFailedException($"Required runtime dependency is missing: {source}");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        File.Copy(source, destination, true);
    }

    private static void RemoveDebugInformationDirectories(string outputDir)
    {
        foreach (var directory in Directory.GetDirectories(outputDir,
                     "*_BurstDebugInformation_DoNotShip", SearchOption.TopDirectoryOnly))
            Directory.Delete(directory, true);
    }

    private static void CopyDirectory(string source, string destination)
    {
        if (!Directory.Exists(source))
            throw new BuildFailedException($"Required runtime directory is missing: {source}");
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(directory.Replace(source, destination));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            CopyFileCreatingDirectory(file, file.Replace(source, destination));
    }
}
