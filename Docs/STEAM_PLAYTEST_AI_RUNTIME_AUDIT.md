# Steam Playtest AI Runtime and Shutdown Audit

Date: 2026-09-09  
Affected review build: BuildID 25020456  
Target: Windows x64 Steam Playtest

## Result

Rap Or Die intentionally ships its AI stack in `Runtime/`. The Windows player
does not install an Ollama service, does not use a machine-wide Ollama model
directory, and does not require the player to install an AI model manually.
Ollama listens only on `127.0.0.1:11435`, uses the bundled model directory, and
is started with cloud features disabled. Whisper reads the bundled model file
directly. Steam should configure the Microsoft Visual C++ 2015-2022 x64 Common
Redistributable because the supplied whisper.cpp DLLs import that runtime; this
is an automatic Steam prerequisite, not a separate AI installation.

The shutdown defect was caused by asynchronous root-process-only termination.
The old code queued `Process.Kill()` on a thread-pool thread and allowed Unity to
exit immediately. It neither waited for termination nor owned Ollama's later
`llama-server.exe` child. Every AI root process now has a tracked PID/handle. On
Windows it is immediately placed in a private kill-on-close Job Object, which
also owns all descendants created by that process.

## Runtime contents for the next Windows package

### Executables

| File | Purpose | Launched directly by the game |
| --- | --- | --- |
| `Runtime/Ollama/ollama.exe` | Private loopback Ollama API server | Yes, at game startup |
| `Runtime/Ollama/lib/ollama/llama-server.exe` | Qwen inference worker selected and launched by Ollama | No; child of `ollama.exe` |
| `Runtime/Whisper/whisper-cli.exe` | Compatibility live/final speech-to-text | Yes, when Whisper fallback is needed |
| `UnityCrashHandler64.exe` | Unity engine crash reporter | Started/managed by Unity, not AI gameplay code |

The required Ollama and Whisper DLLs remain. CPU-specific GGML DLLs are runtime
dispatch targets used to support different Windows processors and must not be
reduced to the build machine's instruction set.

### Models

| File(s) | Size | Purpose |
| --- | ---: | --- |
| `Runtime/Whisper/models/ggml-base.bin` | 141.1 MiB | Fast compatibility transcription for live snapshots and final takes |
| `Runtime/Ollama/models/manifests/registry.ollama.ai/library/qwen2.5/1.5b` plus its five referenced blobs | 940.4 MiB model blob plus small config/template/license blobs | Qwen2.5 1.5B local text generation |

All five Ollama blob hashes copied by `BuildScript.CopyOllamaCommentModel` are
referenced by the bundled manifest: model, config, system prompt, template, and
license. None is removable without making the local model incomplete.

- `sha256-183715c435899236895da3869489cc30ac241476b4971a20285b1a462818a5b4`
  — 986,048,512-byte model weights;
- `sha256-377ac4d7aeefd5b870c9fccff9a6d4df36901d99fe3277c2f755bc401601ba1c`
  — model config;
- `sha256-66b9ea09bd5b7099cbb4fc820f31b575c0366fa439b08245566692c6784e281e`
  — system layer;
- `sha256-eb4402837c7829a690fa845de4d7f3fd842c2adee476d5341da8a46ea9255175`
  — prompt template;
- `sha256-832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e`
  — model license.

`Qwen3-ASR-0.6B-hf` and its Python runtime are part of the macOS local runtime
path only. `BundleWindowsRuntime` does not copy them, and the Windows resolver
does not find a bundled Python executable. Therefore the Steam Windows build
does not launch Python or Qwen3-ASR.

## Feature dependency map

### Ollama / Qwen2.5 1.5B

- dynamic release comments and audience reactions;
- lyric polish and guided lyric/boss feedback;
- free-lyric story text;
- beat-boss reactions;
- diss-battle AI reactions.

All features have curated/local deterministic fallbacks when the private server
is unavailable. Only text and gameplay facts are sent to this loopback service;
microphone audio is not sent to Ollama.

### Whisper CLI / ggml-base

- compatibility transcription of live microphone snapshots;
- compatibility final-take transcription;
- displayed recording transcript;
- flow/rhyme and delivery feedback derived from recognized text;
- lyric-accuracy and task-relevance scoring;
- release-comment grounding in what the player actually performed.

Microphone WAV files and inference remain local.

### macOS-only Qwen3-ASR / Python

- warmed high-accuracy live transcription;
- high-accuracy final-take transcription before Whisper fallback.

This component is not included in the Windows Steam depot.

## Process audit

All `Process.Start` call sites in gameplay source now route through
`AiRuntimeProcessRegistry`:

| Root process | Launch site | Termination |
| --- | --- | --- |
| Ollama | `StartBundledOllamaServer` in `ShowMeTheRapDemo.LocalAI.cs` | Abort loopback requests, wait 300 ms, terminate its Job Object (including `llama-server.exe`), wait up to 1.2 s, dispose process/job handles |
| Whisper live CLI | `TranscribeLiveSnapshot` in `ShowMeTheRapDemo.Recording.cs` | Cancel generation, wait briefly during application shutdown, force its owned job if needed, dispose handle |
| Whisper final CLI | `TranscribeFinalTakeRoutine` in `ShowMeTheRapDemo.Recording.cs` | Same as live Whisper |
| Qwen3-ASR persistent Python | `StartQwenLiveServer` in `ShowMeTheRapDemo.LocalAI.cs` | Delete per-session owner token, stop request queue, wait briefly, force owned process/job if needed, remove per-session IPC files |
| Qwen3-ASR one-shot Python | `TranscribeWithQwenRoutine` in `ShowMeTheRapDemo.Recording.cs` | Cancel generation, wait briefly, force owned process/job if needed, dispose handle |

No gameplay code launches `cmd.exe`, PowerShell, a shell, ffmpeg, or any other
helper executable. An unused `dissOpponentVoiceProcess` legacy field and its
dead cleanup block were removed; current opponent voice playback is Unity audio.

Shutdown runs from `Application.wantsToQuit`, `OnApplicationQuit`, and
`OnDestroy`, and has an emergency handler for a terminating unhandled managed
exception. The Windows Job Object's kill-on-close policy is the final safeguard
if normal managed shutdown does not execute. It affects only PIDs launched and
registered by this Rap Or Die instance; it never enumerates or kills unrelated
Ollama, Whisper, or Python processes on the player's computer.

Expected diagnostic sequence:

```text
[AI Runtime] Starting Ollama PID: <pid>
[AI Runtime] Starting Whisper PID: <pid>
[Shutdown] Terminating Ollama PID: <pid>
[Shutdown] Ollama exited
[Shutdown] Terminating Whisper PID: <pid>
[Shutdown] Whisper exited
[Shutdown] All child processes terminated
```

## Files removed as unused

The clean build pipeline removes these files, and they were also removed from
the current `Builds/Windows` output and Steam ContentBuilder staging directory:

- `Runtime/Whisper/models/ggml-large-v3-turbo.bin` (1,549.3 MiB): unreachable
  in the packaged configuration because both live and final compatibility paths
  select `ggml-base.bin` first;
- `Runtime/Whisper/SDL2.dll` (2.3 MiB): used by whisper.cpp interactive examples,
  not imported by `whisper-cli.exe` or its required DLL chain;
- `Runtime/Whisper/parakeet.dll` (0.5 MiB): alternate ASR backend not imported by
  the Whisper CLI path;
- `Runtime/Ollama/lib/ollama/llama-quantize.exe` and
  `libllama-quantize-impl.dll` (about 0.1 MiB): model-development quantization
  tools not used by `ollama serve` or `llama-server.exe` inference.

Approximate reduction: 1,552 MiB. Ollama, Whisper, their required inference
libraries, `ggml-base.bin`, and the complete Qwen2.5 model remain.

## Verification status

- Unity script compilation: passed in Unity 6000.5.7f1 after the changes.
- Static process-launch audit: passed; all gameplay `Process.Start` sites are
  routed through the ownership registry.
- Windows PE import audit: confirmed the removed Whisper DLLs are not in the
  `whisper-cli.exe` dependency chain and the removed Ollama files belong only to
  the quantizer.
- Automated ownership tests: added in
  `Assets/Editor/AiRuntimeProcessRegistryTests.cs` for termination and refusing
  starts after shutdown. The same registry behavior passed a standalone macOS
  process harness (`sleep` was terminated, disposed, and a later start was
  refused).
- Windows-player C# compile simulation: passed with `UNITY_STANDALONE_WIN`
  enabled and editor-only defines removed, including the Job Object P/Invoke
  path.
- Native Windows/Steam launch-stop-relaunch test: still required on a Windows
  Steam test machine. It cannot be truthfully completed from the current macOS
  development host.

### Required Windows sign-off

Run each route at least three times on the newly built depot:

1. Launch from Steam, use recording/transcription and an Ollama-backed feature,
   then quit from the in-game menu.
2. Confirm Steam changes from **Stopping** to **Play** and Task Manager contains
   no Rap Or Die-owned `ollama.exe`, `llama-server.exe`, or `whisper-cli.exe`.
3. Relaunch immediately and repeat.
4. Repeat once with the window close button.
5. Repeat once with Steam's **Stop** action.
6. Repeat without using any AI feature.
7. Preserve `Player.log` from each route and confirm every started PID has a
   matching termination/exited line followed by `All child processes terminated`.

Do not submit the depot for another review until this Windows sign-off passes.
