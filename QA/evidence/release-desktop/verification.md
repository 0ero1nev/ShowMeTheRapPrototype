# Release desktop verification — 2026-08-28

## Implemented

- Rebuilt the release flow as three Windows 2000 / Y2K desktop views matching the supplied reference: **Publish**, **Release Result**, and **UNDERGO BBS Release Thread**.
- Publish keeps the real FullMix library, task/free route selection, task readiness rules, producer Beat requirement, clip readability check and `GenerateRelease` path.
- Result uses the real grade, vocal DNA, Beat score, overall rating, fan gain, reputation and traffic values. Enter or the visible action opens the thread in one step; Escape and the title-bar close return through the existing release checkpoint path.
- Thread keeps the existing boss review, audience personas/avatars, incremental comment reveal, replies, scroll state, tutorial acknowledgement and completion rules.
- Updated tutorial spotlight rectangles and actions to match the new layout.
- Replaced space-padded song-table headers with shared column geometry, centered the duration/modified columns, and visually centered every row label inside its selection bar.
- Gave the title-bar program name, offline status, and clock a dedicated middle-aligned style and the full title-bar height, removing the inherited vertical offset.
- Normalized shared label metrics (fixed size, padding, margin, border, overflow and content offset). Rebuild cached styles after Editor reload. Publish settings values now use their containing frame's exact height; both release-route labels align to their selection indicators.

## Verification

- Unity compiled runtime and Editor assemblies successfully on Unity 6000.5.7f1.
- Standalone runtime C# compiler pass succeeded; only pre-existing obsolete API and unused-field warnings remain.
- `git diff --check` passed.
- **7 Release Desktop checks passed**: production canvas/taskbar fit, publish panel separation, action hit targets, one-action result-to-thread transition, aligned song-table columns, a shared title-bar centerline, and inherited/cached style regression coverage using Unity's text layout at 34/42/60-unit control heights.
- **32 Mixing Desktop checks passed**, including the new distinct slot/trash drop cues.
- `publish.png`, `result.png`, and `thread.png` are screenshots from the actual game renderer in an isolated Unity Editor window with synthetic in-memory state. Persistence was disabled; the temporary preview script was removed.
- `settings-task-aligned.jpg` verifies the actual publish-settings renderer at 150% scale in an isolated inactive instance with saving suppressed. Selected task and unselected free-release labels, destination and visibility are centered. The preview window was closed and its script removed.

No player career, audio archive, or scene state was changed during visual verification.
