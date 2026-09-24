using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public enum LocalAiState
{
    Disabled,
    Starting,
    Online,
    Offline,
    Error
}

public sealed partial class ShowMeTheRapDemo
{
    private string qwenLiveServerOwnerToken = "";

    private bool HandleApplicationWantsToQuit()
    {
        ShutdownAiRuntime("Application.wantsToQuit");
        return true;
    }

    private void HandleUnhandledException(object sender,
        UnhandledExceptionEventArgs exception)
    {
        if (!exception.IsTerminating) return;
        aiRuntimeShuttingDown = true;
        Debug.LogError("[Shutdown] Terminating AI runtime after an unhandled exception");
        aiRuntimeProcesses.ShutdownAll(0, 1200);
    }

    private void ShutdownAiRuntime(string reason)
    {
        if (aiRuntimeShutdownComplete) return;
        aiRuntimeShutdownComplete = true;
        aiRuntimeShuttingDown = true;
        Debug.Log($"[Shutdown] AI runtime cleanup started ({reason})");

        Application.wantsToQuit -= HandleApplicationWantsToQuit;
        AppDomain.CurrentDomain.UnhandledException -= HandleUnhandledException;

        // Prevent coroutine continuations from submitting another request while
        // the owned servers are being stopped.
        StopAllCoroutines();
        liveTranscriptionGeneration++;
        transcriptionGeneration++;
        liveTranscriptionBusy = false;
        isTranscribing = false;
        isPreparingRecordedTake = false;
        qwenLiveServerStarting = false;

        foreach (var request in activeOllamaRequests)
        {
            if (request == null) continue;
            try { request.Abort(); }
            catch { }
            try { request.Dispose(); }
            catch { }
        }
        activeOllamaRequests.Clear();
        beatBossActiveRequest = null;

        // Deleting the per-session owner token asks the persistent Qwen worker
        // to stop before the process timeout falls back to force termination.
        InvalidateQwenLiveServerOwner();
        liveWhisperProcess = null;
        finalWhisperProcess = null;
        qwenLiveServerProcess = null;
        ollamaServerProcess = null;

        var allExited = aiRuntimeProcesses.ShutdownAll(300, 1200);
        CleanupQwenLiveServerDirectory();
        if (allExited)
            Debug.Log("[Shutdown] All child processes terminated");
        else
            Debug.LogError("[Shutdown] One or more child processes could not be confirmed terminated");
    }

    private static int DetectInitialUiLanguage()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return 0;
            case SystemLanguage.Japanese:
                return 2;
            case SystemLanguage.Korean:
                return 3;
            default:
                return 1;
        }
    }

    private static int DetectInitialGameLanguage()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return 0;
            case SystemLanguage.English:
                return 1;
            case SystemLanguage.Japanese:
                return 2;
            case SystemLanguage.Korean:
                return 3;
            default:
                return 4;
        }
    }

    private string WhisperLanguageCode()
    {
        return whisperLanguageCodes[Mathf.Clamp(gameLanguageIndex, 0, whisperLanguageCodes.Length - 1)];
    }

    private string BuildWhisperPrompt(bool includeLyricGuide = true)
    {
        string prompt;
        switch (WhisperLanguageCode())
        {
            case "zh": prompt = "这是一段中文说唱录音，可能夹杂英文。中文请只使用简体中文汉字输出。"; break;
            case "en": prompt = "This is an English rap vocal recording and may contain other languages."; break;
            case "ja": prompt = "これは日本語のラップ録音で、ほかの言語が混ざる場合があります。"; break;
            case "ko": prompt = "이것은 한국어 랩 보컬 녹음이며 다른 언어가 섞일 수 있습니다."; break;
            default: prompt = "This is a multilingual rap vocal recording."; break;
        }

        if (dissBattleOpen)
        {
            var weaknessProfile =
                DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
            var weaknessNames = new string[weaknessProfile.weaknesses.Length];
            for (var index = 0; index < weaknessNames.Length; index++)
                weaknessNames[index] = UsesEnglishContent()
                    ? weaknessProfile.weaknesses[index].nameEN
                    : weaknessProfile.weaknesses[index].nameCN;
            return prompt + (UsesEnglishContent()
                ? $" This is a diss battle against {DissOpponent}. " +
                  $"Possible weakness concepts: {string.Join(", ", weaknessNames)}."
                : $" 这是对 {DissOpponent} 的说唱对战，可能攻击的弱点概念包括：" +
                  $"{string.Join("、", weaknessNames)}。");
        }

        if (!includeLyricGuide || !transcriptionUsesLyricGuide ||
            string.IsNullOrWhiteSpace(lyrics))
            return prompt;

        var guide = lyrics.Replace("\r", " ").Replace("\n", " ").Trim();
        if (guide.Length > 180) guide = guide.Substring(0, 180);
        return prompt + " Possible lyrics for recognition context only: " + guide;
    }

    private string BuildWhisperPromptArgument(bool includeLyricGuide)
    {
        // An unconstrained freestyle take must not be labelled as "rap vocal"
        // before speech is proven; that context makes ASR models invent words
        // from knocks and backing-track leakage.
        if (!transcriptionUsesLyricGuide && !dissBattleOpen)
            return "";
        return "--prompt " + QuoteProcessArgument(
            BuildWhisperPrompt(includeLyricGuide)) + " ";
    }

    private static string ResolveWhisperModelDirectory()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_WHISPER_MODELS");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env))
            return env;
        var bundled = Path.Combine(BundledRuntimeRoot(), "Whisper", "models");
        if (Directory.Exists(bundled))
            return bundled;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new[]
        {
            Path.Combine(home, "whisper-models"),
            "/opt/homebrew/share/whisper-models",
            "/usr/local/share/whisper-models"
        };
        foreach (var candidate in candidates)
            if (Directory.Exists(candidate))
                return candidate;
        // Return the home default even if it doesn't exist yet;
        // callers already handle missing files gracefully.
        return Path.Combine(home, "whisper-models");
    }

    private static string ResolveFinalWhisperModel()
    {
        var modelDirectory = ResolveWhisperModelDirectory();
        var preferredModels = new[]
        {
            "ggml-large-v3-turbo.bin",
            "ggml-large-v3-turbo-q5_0.bin",
            "ggml-large-v3-turbo-q8_0.bin",
            "ggml-base.bin"
        };
        foreach (var fileName in preferredModels)
        {
            var path = Path.Combine(modelDirectory, fileName);
            if (File.Exists(path)) return path;
        }
        return Path.Combine(modelDirectory, "ggml-large-v3-turbo.bin");
    }

    private static string ResolveLiveWhisperModel()
    {
        var modelDirectory = ResolveWhisperModelDirectory();
        var fastModels = new[]
        {
            "ggml-base.bin",
            "ggml-small-q5_1.bin",
            "ggml-small.bin"
        };
        foreach (var fileName in fastModels)
        {
            var path = Path.Combine(modelDirectory, fileName);
            if (File.Exists(path)) return path;
        }
        return ResolveFinalWhisperModel();
    }

    private static string ResolveWhisperCliPath()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_WHISPER_CLI");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return env;
        var bundledDirectory = Path.Combine(BundledRuntimeRoot(), "Whisper");
        var bundledCandidates = new[]
        {
            Path.Combine(bundledDirectory, "whisper-cli.exe"),
            Path.Combine(bundledDirectory, "whisper-cli")
        };
        foreach (var candidate in bundledCandidates)
            if (File.Exists(candidate))
                return candidate;
        var candidates = new[]
        {
            "/opt/homebrew/bin/whisper-cli",   // Apple Silicon Homebrew
            "/usr/local/bin/whisper-cli",       // Intel Homebrew
            "/opt/homebrew/bin/whisper",        // alternative name
            "/usr/local/bin/whisper"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static string ResolveQwenCondaExecutable()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_CONDA");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return overridePath;
        var candidates = new[]
        {
            "/opt/homebrew/bin/conda",
            "/usr/local/bin/conda",
            "/opt/homebrew/Caskroom/miniconda/base/bin/conda"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static string BundledRuntimeRoot()
    {
        var dataParent = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        var runtime = Path.Combine(dataParent, "Runtime");
        if (Directory.Exists(runtime)) return runtime;
        // Older packaged builds used Resources/AI. Keep them readable while
        // all new builds use the canonical Resources/Runtime layout.
        var legacyAi = Path.Combine(dataParent, "AI");
        return Directory.Exists(legacyAi) ? legacyAi : runtime;
    }

    private static string ResolveBundledQwenModel()
    {
        var path = Path.Combine(BundledRuntimeRoot(), "Qwen", "Qwen3-ASR-0.6B-hf");
        return Directory.Exists(path) ? path : "";
    }

    private static string ResolveQwenExperimentScript()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_QWEN_SCRIPT");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return env;
        var appBundledPath = Path.Combine(BundledRuntimeRoot(), "Qwen", "qwen3_asr_test.py");
        if (File.Exists(appBundledPath)) return appBundledPath;
        // Editor / in-project fallback
        var projectDirectory = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        var editorPath = Path.Combine(projectDirectory, "Tools", "Qwen3ASRExperiment", "qwen3_asr_test.py");
        if (File.Exists(editorPath)) return editorPath;
        // Built .app fallback: look alongside the .app bundle
        // e.g. if app is at .../Show Me The Rap.app,
        // look at .../Tools/Qwen3ASRExperiment/qwen3_asr_test.py
        var parentDir = Directory.GetParent(Application.dataPath)?.FullName;
        if (parentDir != null)
        {
            var bundledPath = Path.Combine(parentDir, "..", "Tools", "Qwen3ASRExperiment", "qwen3_asr_test.py");
            bundledPath = Path.GetFullPath(bundledPath);
            if (File.Exists(bundledPath)) return bundledPath;
        }
        return "";
    }

    private static string ResolveQwenPythonExecutable()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_QWEN_PYTHON");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return overridePath;
        var bundledPython = Path.Combine(BundledRuntimeRoot(), "QwenRuntime", "bin", "python");
        if (File.Exists(bundledPython)) return bundledPython;
        var candidates = new[]
        {
            "/opt/homebrew/Caskroom/miniconda/base/envs/qwen3-asr/bin/python",
            "/usr/local/Caskroom/miniconda/base/envs/qwen3-asr/bin/python",
            "/opt/homebrew/anaconda3/envs/qwen3-asr/bin/python",
            "/usr/local/anaconda3/envs/qwen3-asr/bin/python"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static void ConfigureQwenProcessEnvironment(
        System.Diagnostics.ProcessStartInfo startInfo)
    {
        startInfo.EnvironmentVariables["PYTHONNOUSERSITE"] = "1";
        startInfo.EnvironmentVariables["TOKENIZERS_PARALLELISM"] = "false";
        // A background recognizer must leave enough CPU for Unity's render,
        // audio and job threads. These also constrain libraries used below
        // PyTorch, which otherwise commonly claim every performance core.
        startInfo.EnvironmentVariables["OMP_NUM_THREADS"] = "2";
        startInfo.EnvironmentVariables["MKL_NUM_THREADS"] = "2";
        startInfo.EnvironmentVariables["VECLIB_MAXIMUM_THREADS"] = "2";
        var model = ResolveBundledQwenModel();
        if (string.IsNullOrWhiteSpace(model)) return;
        startInfo.EnvironmentVariables["HF_HUB_OFFLINE"] = "1";
        startInfo.EnvironmentVariables["TRANSFORMERS_OFFLINE"] = "1";
    }

    private void StartBundledOllamaServer()
    {
        if (aiRuntimeShuttingDown) return;
        var executable = ResolveBundledOllamaExecutable();
        var models = Path.Combine(BundledRuntimeRoot(), "Ollama", "models");
        if (!File.Exists(executable) || !Directory.Exists(models))
        {
            if (localAiEnabled) localAiState = LocalAiState.Offline;
            return;
        }
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = executable,
                Arguments = "serve",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            startInfo.EnvironmentVariables["OLLAMA_HOST"] = "127.0.0.1:11435";
            startInfo.EnvironmentVariables["OLLAMA_MODELS"] = models;
            startInfo.EnvironmentVariables["OLLAMA_ORIGINS"] = "*";
            startInfo.EnvironmentVariables["OLLAMA_NO_CLOUD"] = "1";
            ollamaServerProcess = aiRuntimeProcesses.Start(startInfo, "Ollama");
        }
        catch (Exception exception)
        {
            ollamaServerProcess = null;
            if (localAiEnabled) localAiState = LocalAiState.Error;
            Debug.LogError($"[AI Runtime] Ollama failed to start: {exception.Message}");
        }
    }

    private void StopBundledOllamaServer()
    {
        var process = ollamaServerProcess;
        ollamaServerProcess = null;
        TerminateProcessInBackground(process);
    }

    private static string QwenLiveServerDirectory()
    {
        // Application.temporaryCachePath is shared by every instance of the
        // same product. Scope the request queue to this game process so two
        // copies cannot consume each other's audio or run duplicate inference.
        var processId = System.Diagnostics.Process.GetCurrentProcess().Id;
        return Path.Combine(Application.temporaryCachePath,
            $"undergo-qwen-live-server-{processId}");
    }

    private static string QwenLiveServerOwnerPath(string serverDirectory)
    {
        return Path.Combine(serverDirectory, "owner.token");
    }

    private static bool QwenOwnerTokenMatches(string serverDirectory,
        string ownerToken)
    {
        if (string.IsNullOrWhiteSpace(ownerToken)) return false;
        try
        {
            var path = QwenLiveServerOwnerPath(serverDirectory);
            return File.Exists(path) &&
                   string.Equals(File.ReadAllText(path).Trim(), ownerToken,
                       StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private void InvalidateQwenLiveServerOwner()
    {
        var ownerToken = qwenLiveServerOwnerToken;
        qwenLiveServerOwnerToken = "";
        if (string.IsNullOrWhiteSpace(ownerToken)) return;
        var serverDirectory = QwenLiveServerDirectory();
        if (!QwenOwnerTokenMatches(serverDirectory, ownerToken)) return;
        try
        {
            File.Delete(QwenLiveServerOwnerPath(serverDirectory));
            var readyPath = Path.Combine(serverDirectory, "ready.json");
            if (File.Exists(readyPath)) File.Delete(readyPath);
            var busyPath = Path.Combine(serverDirectory, "busy.json");
            if (File.Exists(busyPath)) File.Delete(busyPath);
        }
        catch
        {
            // The worker also watches owner.token and will exit when it can no
            // longer prove ownership. Cleanup is best effort during shutdown.
        }
    }

    private static void CleanupQwenLiveServerDirectory()
    {
        var serverDirectory = QwenLiveServerDirectory();
        if (!Directory.Exists(serverDirectory)) return;
        try
        {
            foreach (var path in Directory.GetFiles(serverDirectory))
                File.Delete(path);
            Directory.Delete(serverDirectory, false);
        }
        catch
        {
            // The directory is session-scoped and will be ignored on the next
            // launch even if antivirus briefly retains one of its files.
        }
    }

    private void StartQwenLiveServer()
    {
        if (aiRuntimeShuttingDown) return;
        if (qwenLiveServerProcess != null)
        {
            try
            {
                if (!qwenLiveServerProcess.HasExited &&
                    QwenOwnerTokenMatches(QwenLiveServerDirectory(),
                        qwenLiveServerOwnerToken))
                    return;
            }
            catch { }
            TerminateProcessInBackground(qwenLiveServerProcess);
            qwenLiveServerProcess = null;
            InvalidateQwenLiveServerOwner();
        }

        var python = ResolveQwenPythonExecutable();
        var script = ResolveQwenExperimentScript();
        if (string.IsNullOrWhiteSpace(python) || !File.Exists(script))
        {
            qwenLiveServerStarting = false;
            return;
        }

        var serverDirectory = QwenLiveServerDirectory();
        Directory.CreateDirectory(serverDirectory);
        var ownerToken = Guid.NewGuid().ToString("N");
        qwenLiveServerOwnerToken = ownerToken;
        try
        {
            var readyPath = Path.Combine(serverDirectory, "ready.json");
            if (File.Exists(readyPath) &&
                QwenOwnerTokenMatches(QwenLiveServerDirectory(),
                    qwenLiveServerOwnerToken))
                File.Delete(readyPath);
            foreach (var stalePath in Directory.GetFiles(serverDirectory, "request-*.json"))
                File.Delete(stalePath);
            foreach (var stalePath in Directory.GetFiles(serverDirectory, "response-*.json"))
                File.Delete(stalePath);
            var staleBusyPath = Path.Combine(serverDirectory, "busy.json");
            if (File.Exists(staleBusyPath))
                File.Delete(staleBusyPath);
            // Publishing a new token invalidates a worker left behind by an
            // Editor domain reload before the replacement model starts.
            File.WriteAllText(QwenLiveServerOwnerPath(serverDirectory),
                ownerToken);
        }
        catch
        {
            qwenLiveServerOwnerToken = "";
            qwenLiveServerStarting = false;
            return;
        }

        try
        {
            var model = ResolveBundledQwenModel();
            // PyTorch MPS and Unity Metal share the Apple GPU. Model loading
            // and generation can stall presentation for seconds even though
            // Python is a child process, so keep ASR on two background CPU
            // threads on macOS. CUDA remains available on Windows builds.
            var deviceArgument =
                Application.platform == RuntimePlatform.OSXEditor ||
                Application.platform == RuntimePlatform.OSXPlayer
                    ? " --device cpu"
                    : "";
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = python,
                Arguments = $"-u {QuoteProcessArgument(script)} --server-dir " +
                            $"{QuoteProcessArgument(serverDirectory)} --language auto " +
                            $"--owner-token {QuoteProcessArgument(ownerToken)} " +
                            $"--parent-pid {System.Diagnostics.Process.GetCurrentProcess().Id}" +
                            deviceArgument +
                            (string.IsNullOrWhiteSpace(model)
                                ? "" : $" --model {QuoteProcessArgument(model)}"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            ConfigureQwenProcessEnvironment(startInfo);
            qwenLiveServerProcess = aiRuntimeProcesses.Start(startInfo,
                "Qwen ASR");
            qwenLiveServerStarting = qwenLiveServerProcess != null;
            if (qwenLiveServerStarting)
                StartCoroutine(WatchQwenLiveServerStartup(qwenLiveServerProcess));
        }
        catch (Exception exception)
        {
            qwenLiveServerProcess = null;
            qwenLiveServerStarting = false;
            InvalidateQwenLiveServerOwner();
            Debug.LogError($"[AI Runtime] Qwen ASR failed to start: {exception.Message}");
        }
    }

    private IEnumerator WatchQwenLiveServerStartup(System.Diagnostics.Process process)
    {
        var readyPath = Path.Combine(QwenLiveServerDirectory(), "ready.json");
        var startedAt = Time.realtimeSinceStartup;
        while (process != null && Time.realtimeSinceStartup - startedAt < 30f)
        {
            if (File.Exists(readyPath))
            {
                qwenLiveServerStarting = false;
                if (stage == Stage.Record && !isRecording)
                    liveTranscriptionStatus = transcriptionUsesLyricGuide
                        ? "歌词本辅助已开启 · 高精度识别就绪"
                        : "Freestyle 高精度识别已就绪";
                yield break;
            }
            try
            {
                if (process.HasExited)
                    break;
            }
            catch { break; }
            yield return null;
        }
        if (ReferenceEquals(qwenLiveServerProcess, process))
        {
            qwenLiveServerStarting = false;
            try
            {
                if (process.HasExited)
                {
                    aiRuntimeProcesses.Release(process);
                    qwenLiveServerProcess = null;
                    InvalidateQwenLiveServerOwner();
                }
            }
            catch { }
        }
    }

    private void StopQwenLiveServer()
    {
        var process = qwenLiveServerProcess;
        qwenLiveServerProcess = null;
        qwenLiveServerStarting = false;
        InvalidateQwenLiveServerOwner();
        TerminateProcessInBackground(process);
    }

    private bool QwenLiveServerIsReady()
    {
        if (qwenLiveServerProcess == null ||
            !QwenOwnerTokenMatches(QwenLiveServerDirectory(),
                qwenLiveServerOwnerToken) ||
            !File.Exists(Path.Combine(QwenLiveServerDirectory(), "ready.json")))
            return false;
        try { return !qwenLiveServerProcess.HasExited; }
        catch { return false; }
    }

    private bool QwenLiveServerCanAcceptFinalRequest()
    {
        if (!QwenLiveServerIsReady()) return false;
        var directory = QwenLiveServerDirectory();
        if (File.Exists(Path.Combine(directory, "busy.json"))) return false;
        try
        {
            return Directory.GetFiles(directory, "request-*.json").Length == 0;
        }
        catch
        {
            return false;
        }
    }

    private string QwenLanguageName()
    {
        switch (WhisperLanguageCode())
        {
            case "zh": return "Chinese";
            case "en": return "English";
            case "ja": return "Japanese";
            case "ko": return "Korean";
            default: return "auto";
        }
    }

    private string BuildQwenPrompt()
    {
        if (QwenLanguageName() == "Chinese")
        {
            if (transcriptionUsesLyricGuide)
                return BuildWhisperPrompt();
            return "中文请只使用简体中文汉字输出。";
        }
        return transcriptionUsesLyricGuide ? BuildWhisperPrompt() : "";
    }

}
