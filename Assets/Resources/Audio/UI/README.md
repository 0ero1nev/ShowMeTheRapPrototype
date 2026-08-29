# UI audio sources and routing

The UI sounds in this folder are runtime resources for `ShowMeTheRapDemo`.

- `DialogueChoiceConfirm.wav` is the short, neutral button transient.
- `StudioProductionFlowClick.mp3` is the longer primary/navigation cue.
- `MixAlchemyComplete.mp3` is a legacy scrambled download, not a standard
  playable MP3. It is retained but no longer loaded by the mixer. Completion
  now uses a locally synthesized 400 ms soft double chime (C5/G5), on a
  dedicated AudioSource at fixed pitch. It plays only after the result and
  naming dialog are ready, with the processing tick tail stopped first.
- Mixer slot placement uses a locally synthesized 75 ms dry contact tap,
  with a damped low body and softened surface transient, at reduced gain.
  It replaces the rising electronic chirp. A cached dedicated AudioSource
  restarts the cue on successful drops, without layering repeated instances.
  The 240 ms descending trash cue and mix-completion chime are unchanged.

The imported cues were downloaded from Splice; the synthesized completion
chime does not use those recordings. The current button routing was
selected against Epic Stock Media's **Advanced UI** pack and its official
16-bit content list:

- UI Perfect App Button Small Metallic Simple Tap
- UI Play Button Continue Back Foley Smooth Tonal Tap
- UI Menu Digital Switch Slider Option Clicked
- UI Menu Positive Choice Popped Tonal Bell Ding
- UI Holographic Error / Negative Action

All `GUI.Button` calls in the demo go through `UiButton`, which provides a
short click for neutral controls, a fuller cue for primary actions, and a
lower-pitched click for back/cancel/destructive actions. Page-specific result
sounds still layer on top and can suppress the generic transient when needed.

Source pack:
https://splice.com/sounds/packs/epic-stock-media/esm-advanced-ui/samples

Before a commercial build ships, confirm that every bundled Splice cue appears
in the project's licensed Splice library and archive its license receipt with
the release records.
