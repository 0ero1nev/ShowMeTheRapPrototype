# Enlarged CRT release UI — 2026-08-28

Supersedes the small embedded layout in `../release-crt`.

## Changes

- Zoom/crop the original CRT artwork around its glass. The background now covers the production canvas with no empty top band.
- Enlarge the software viewport from about 934 × 510 to 1140 × 624, occupying 96.6% of canvas width and 88.1% of canvas height. Keep a narrow bezel and leave the global Settings launcher unobstructed.
- Increase body text from 10 to 14, table/button text from 12 to 16, headings from 14 to 18. Body text's effective height is about 71% larger than the previous embedded version.
- Widen table metadata columns and Refresh, shorten redundant English headings/actions, wrap forum information and boss reviews, and use REP in compact reward cells.
- Keep label colors stable on hover; darken score and author text against pale panels while retaining colored meters/avatars.
- Continue using the same screen transform for rendering and tutorial targets. Publishing and career logic are unchanged.

## Verification

- Unity 6000.5.7f1 compiled runtime and Editor assemblies.
- All 9 Release Desktop checks passed, including canvas coverage, precise artwork/UI alignment, Settings clearance, transformed input/tutorial geometry, minimum effective body text size, and English column-heading fit.
- Actual runtime renderer inspected in an isolated Editor preview for Publish, Result and Thread in Chinese and English. The six PNGs are computer-use screenshots from that preview, including the Settings launcher. Synthetic in-memory state only; career saving disabled.
- `git diff --check` passed. Temporary preview code removed and its window closed.
- No live upload or career transition was performed. Pointer geometry was tested; file selection/scrolling were not manually exercised in this pass.
