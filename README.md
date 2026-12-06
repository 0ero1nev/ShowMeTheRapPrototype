# Show Me The Rap — Tuanjie Prototype

A single-player, fully offline rap music production and record-label management game prototype built with Unity.

Players take over AFTERBLUE RECORDS, an underground record label on the verge of bankruptcy, and build their music careers by producing beats, recording tracks, releasing music, and growing their audience.

## Gameplay Loop

The prototype implements an end-to-end music production and publishing loop:

1. **Story Introduction:** A three-part narrative prologue introduces AFTERBLUE RECORDS, a struggling independent record label.
2. **Rapper Identity:** Players create a Rapper ID used throughout music releases and audience feedback.
3. **Creative Challenges:** Players receive randomized or selectable music production tasks.
4. **Beat Production:** A four-track, 16-step sequencer allows players to create beats using Kick, Snare, Hi-hat, and Melody.
5. **Genre System:** Trap, Boom Bap, and PluggnB patterns are available by default, with UK Drill and G-Funk unlockable through the in-game store.
6. **Lyrics Writing:** Players write four lines of original rap lyrics.
7. **Recording:** Players can record vocals through a microphone or use a simulated recording take.
8. **Mixing Simulation:** A local rhythm-correction and mixing simulation processes the recording.
9. **Music Release:** Each release receives a label rating, audience comments, simulated plays, revenue, and fan growth.
10. **Progression:** Earnings can be used to unlock drum kits, instrument sounds, and producer beats.

## AI Integration

### Local LLM Integration with Ollama

The prototype optionally integrates a locally hosted Qwen 2.5 3B model through Ollama to generate additional audience comments.

**Implementation highlights:**

- Uses Ollama as the local model runtime.
- Sends lyrics and structured gameplay data to generate context-dependent audience feedback.
- Displays predefined comments immediately while additional AI-generated comments are processed asynchronously.
- Adds four dynamic comments based on the current music release.
- Retains predefined comments when the local service is unavailable or a request times out.
- Processes text and gameplay metadata only; microphone recordings are never sent to the model.

### Running the Local AI Service

Install Ollama and download the model:

```sh
ollama pull qwen2.5:3b
```

Start Ollama locally before launching the game. The game performs a lightweight model warm-up when starting.

The AI comment feature is optional. The core gameplay prototype works without the local LLM service.

## Technical Highlights

- Four-track, 16-step procedural beat sequencing.
- Genre-dependent BPM, patterns, drum textures, bass, and melody sounds.
- Microphone recording with a simulated recording fallback.
- Asynchronous local LLM integration.
- Fallback handling for model service failures and request timeouts.
- Offline-first gameplay architecture.

## Running the Project

**Requirements:** Unity `6000.5.7f1`

1. Open the project using Unity Hub.
2. Wait for asset importing to finish.
3. Open `Assets/Scenes/ShowMeTheRapDemo.unity`.
4. Press Play in the Unity Editor.

On macOS, the Unity Editor may request microphone permission on first use.

For implementation details and code navigation, see [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md).

## Prototype Scope and Limitations

This project is a gameplay prototype. Some systems are intentionally simplified:

- Beat generation is currently procedural and intended to validate the gameplay loop.
- Automatic post-processing is currently a presentation layer built around a fixed audio-processing interface.
- Ratings and audience feedback combine structured gameplay data with predefined text templates.
- Player microphone recordings are processed locally and are never uploaded.

## Project Information

**Project Type:** Independent Game Development Prototype  
**Engine:** Unity 6  
**AI Runtime:** Ollama  
**Model:** Qwen 2.5 3B  
**Language:** C# (Unity implementation)
