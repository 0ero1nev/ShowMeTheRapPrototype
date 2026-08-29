# Release CRT embedding — 2026-08-28

## Changes

- Reuse `UI/ReleaseForumPlate` and the existing monitor placement.
- Render the publisher, settlement and comments inside the monitor glass; keep the bezel, indicator lights and hardware controls visible.
- Apply one transform to the desktop's existing layout, fonts, scroll areas and IMGUI controls, with clipping at the screen boundary and GUI state restored afterward.
- Map tutorial result, comments and return targets through the same transform.
- Preserve the task-mode TIPS copy and removal of the three decorative taskbar app buttons.

## Verification

- Runtime and Editor scripts compiled in Unity 6000.5.7f1.
- All **9 Release Desktop checks passed**, including monitor/bezel bounds and transformed tutorial/control geometry with inverse pointer mapping.
- `git diff --check` passed.
- `publish.png`, `result.png` and `thread.png` show the actual game renderer inside an isolated Editor window, using synthetic in-memory files/comments and disabled career saving. The preview uses the same parent area and production background as the release screen.
- The computer-use tool failed when dispatching coordinate clicks, so live song selection and scrolling were not manually verified; pointer geometry was covered by the automated checks above.
- The temporary preview script was removed. No player career or scene data was modified by the preview.
