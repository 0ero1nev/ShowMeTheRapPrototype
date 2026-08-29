# Album cover inheritance — 2026-08-29

## Behavior

- A new mix keeps a valid source cover's subject, palette and composition. Subject placement, dimensions and angle blend 80% of the original value with 20% of the newly generated value; orientation, tint and opacity remain intact.
- With multiple source covers, a second source contributes its background. Texture and single-source background inheritance retain the catalog's 80% probability. Decorations, lettering and effects follow the new mix.
- Missing legacy FullMix ancestor recipes are prepared before the child without rendering all ancestor PNGs. Missing, duplicate, self-referencing and cyclic ancestry is handled. Existing saved covers are not automatically regenerated; existing first-publication finalization remains unchanged.
- Source layers are not shared with the child. Saved children remain usable after the parent files are removed.

## Verification

- Unity 6000.5.7f1 compiled the runtime and Editor scripts.
- All 15 existing and extended AlbumCoverGeneratorTests checks passed in an isolated temporary project, including the game bridge test with a parent initially missing artwork. Batch process exit code: 0.
- Tests cover deterministic generation, single-source resemblance, two-source contribution, invalid source fallback, lazy ancestor preparation, cyclic references, immutable snapshots, legacy saves, published-cover stability, PNG regeneration and render-target cleanup.
- The six PNGs here were rendered with the production AlbumCoverRenderer, not illustrative replacements. Source recipes are saved alongside each image.
- Visually inspected every image: remix-a retains A's angel/city layout; remix-b retains B's hand-held microphone/subway; both A+B remixes retain A's angel over B's subway, with new decorations and treatment.
- No real song was mixed, published or deleted during validation. No test writes were made to the user's career or music library.
- `git diff --check` passed.

## Image key

| Source | Single-source remix | Two-source remix |
| --- | --- | --- |
| parent-a.png | remix-a.png | remix-ab-1.png |
| parent-b.png | remix-b.png | remix-ab-2.png |
