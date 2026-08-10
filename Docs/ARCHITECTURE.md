# Show Me The Rap Architecture

## Runtime shape

The prototype is a single-scene Unity application. The scene contains a camera
and one `ShowMeTheRapDemo` component. `EnsureInstance` also creates the component
at runtime when a scene does not already contain it.

The main production loop is represented by the `Stage` enum:

```text
Prologue -> Brief/Studio -> Beat -> Lyrics -> Record -> Mix -> Release
                         ^                                  |
                         +----------------------------------+
```

Most screens use Unity IMGUI and draw against a 1180-pixel reference width.
Production hardware pages use a 708-pixel reference height; the studio and
overlays use 760 pixels.

## Source ownership

| File | Responsibility |
| --- | --- |
| `ShowMeTheRapDemo.cs` | Shared state, startup/shutdown, `Update`, `OnGUI`, and top-level stage dispatch |
| `ShowMeTheRapDemo.CommonUI.cs` | Settings, background/header, prologue, tutorial overlay, styles, and tooltips |
| `ShowMeTheRapDemo.Studio.cs` | Studio hub, phone, contacts, store, career map, and diss battle |
| `ShowMeTheRapDemo.Beat.cs` | Beat hardware UI, sequencer editing, melody sampler UI, and rhythm interaction |
| `ShowMeTheRapDemo.Beatbox.cs` | Live beat-pad capture, beat analysis, and boss feedback |
| `ShowMeTheRapDemo.Audio.cs` | Drum/sample loading, pattern generation, beat synthesis, and pitch correction |
| `ShowMeTheRapDemo.Lyrics.cs` | Legacy/free-form lyric editor and lyric hardware UI |
| `ShowMeTheRapDemo.LyricBuilder.cs` | Guided phrase builder, lyric analysis, and lyric polishing |
| `ShowMeTheRapDemo.Recording.cs` | Microphone lifecycle, live/final transcription, recording UI, flow and rhyme scoring |
| `ShowMeTheRapDemo.RecordingDNA.cs` | Recording-energy, rhythm, delivery, and text-accuracy analysis |
| `ShowMeTheRapDemo.Mixing.cs` | Mix page, processing sequence, take preview, and mix status |
| `ShowMeTheRapDemo.Release.cs` | Release animation, rating, comments, economy, career progression, and run reset |
| `LyricBuilderModels.cs` | Serializable lyric-builder and song-transfer models |
| `Services/DemoPreferences.cs` | Stable boundary around `PlayerPrefs` keys and persistence |
| `Services/WavAudioFile.cs` | PCM WAV serialization for transcription tools |

The `ShowMeTheRapDemo.*.cs` files are parts of one C# `partial` class. This keeps
changes local and reduces the amount of source that must be loaded for routine
work, but it does not isolate shared state at runtime.

## Local AI and native audio

- Qwen3-ASR is used through the bundled Python experiment/server path when it is
  available.
- Whisper CLI remains a transcription fallback.
- Ollama with Qwen2.5 generates release comments and lyric polish; deterministic
  offline content remains available when the server is absent.
- Signalsmith provides native pitch correction. The managed audio path remains
  the compatibility fallback.
- Microphone recordings remain local. Only text and gameplay data are sent to
  the local language-model endpoint.

Build-time bundling for these dependencies lives in `Assets/Editor/BuildScript.cs`.
Developer-side AI utilities live under `Tools/` and native Signalsmith sources
live under `Native/Signalsmith/`.

## Where to make a change

- Change navigation or lifecycle behavior in `ShowMeTheRapDemo.cs`.
- Change a screen in the partial file that owns that screen.
- Change synthesis or sample playback in `ShowMeTheRapDemo.Audio.cs`, not in the
  Beat UI file.
- Change recognition orchestration in `ShowMeTheRapDemo.Recording.cs`; change
  executable/model discovery in `ShowMeTheRapDemo.LocalAI.cs`.
- Add persistent settings through `DemoPreferences` instead of introducing new
  `PlayerPrefs` calls in UI code.
- Add reusable file encoding through a service rather than a `MonoBehaviour`
  method.

## Rules for new modules

1. Put UI drawing and pointer handling in the owning feature partial.
2. Put reusable, state-independent work in a small service class without
   `MonoBehaviour` inheritance.
3. Keep top-level stage dispatch in the main controller.
4. Do not move unrelated methods while implementing a gameplay change.
5. Preserve offline fallbacks for every local-AI integration.
6. Run a C# compile check after moving methods between partial files.

## Remaining extraction candidates

This structure is an incremental boundary, not the final architecture. The
highest-value future extractions are:

1. `TranscriptionService`: Qwen/Whisper process lifecycle and request files.
2. `BeatRenderer`: sample banks and offline beat generation.
3. `RecordingSession`: microphone state and immutable analysis results.
4. `CareerState`: cash, fans, label health, objectives, and release history.
5. Screen presenters for Studio, Diss Battle, and Release once their shared
   state can be passed explicitly.

Extract these one at a time with behavior-preserving tests or play-mode checks;
moving them all at once would make regression diagnosis unnecessarily difficult.
