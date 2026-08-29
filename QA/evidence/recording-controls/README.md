# Recording controls: remove RETAKE

The recording page now has one entry point for starting a take: RECORD. Its existing first-take and replacement-take flow is unchanged. The separate RETAKE caption, hotspot, and baked hardware key have been removed. Ready-state and tutorial text point to RECORD for recording again. The V4 background replaces cached V3 references after script hot reload.

## Verification

Unity 6000.5.7f1 compiled the changed source in an independent temporary project. Final run: **39 passed, 0 failed**, process exit 0.

- 12 RecordingControlTests cases, including actual IMGUI mouse events for RECORD with/without an existing take, the removed RETAKE region, and disabled-page input; four localized hints; asset loading; and V3/V4 hot reload.
- 27 LyricRhymeFeedbackTests cases retained from the preceding text-layout fixes.
- Recording-start cases deliberately use an inactive host, assert the arming transition and preserved previous clip, and expect Unity's inactive-coroutine diagnostic. They do not open a microphone or run a full audio recording session.
- The custom isolated runner creates Unity Test Framework log scopes and validates expected/unexpected errors for each case. Its source is in RecordingBatch.cs.txt. The final pass summary is in test-results.txt.
- Generated background visually inspected: the RETAKE hardware key is absent; neighboring controls stay in place. This is asset inspection, not a screenshot of the player's current session.
- Scoped git diff --check passed. The live game window was not operated.

## Background asset

Mode: built-in imagegen edit (no CLI/API fallback).

Input: Assets/Resources/UI/RecordHardwarePlateV3.png

Saved project asset: Assets/Resources/UI/RecordHardwarePlateV4.png (1671 × 941; point-filtered, uncompressed, no mipmaps). Loaded by the recording screen; the original V3 asset remains available as a fallback.

Final prompt:

> Use case: precise-object-edit. Asset type: existing game recording console background texture, edit target is the attached 1672x941 texture. Remove ONLY the small purple square hardware key immediately to the RIGHT of the large central red RECORD key (the key occupying x=1000..1173, y=719..890 in the original). Remove its entire raised frame, face, purple corner lights, bevels and shadow, replacing it with the same continuous near-black subtly textured flat metal chassis surrounding it. This creates an empty chassis area between the large red key and the next purple key. Preserve the next purple key at x=1205..1375 and the far right red key. Preserve ALL other screens, buttons, screws, frame edges, textures, colors and positions unchanged. No new labels, controls, symbols or text. Keep original 1672x941 framing and aspect ratio. Output the complete texture, not a crop. This is a localized deletion only.
