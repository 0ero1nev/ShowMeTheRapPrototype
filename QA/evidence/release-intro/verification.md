# Desktop release animation verification — 2026-08-28

## Implemented

- Publishing routes through the animated desktop result before the final result/actions.
- The animation uses the same purple/gray window, cover, file information, typography, performance cards, segmented score bars and reward cards as the desktop result. It does not call the legacy dark cinematic renderer.
- Grade pop starts at 0.30s, eight performance grades reveal from 0.92s, Beat counts at 2.02–2.92s, overall score at 3.12–4.02s, rewards at 4.30–5.38s, then chart ranks reveal to 6.55s. The original synthesized sound cues follow the same timeline.
- Space/Enter or Skip during the intro finishes at the result, without opening comments. A separate result action opens comments.
- Missing runtime audio clips/sources are rebuilt on release after an Editor reload.

## Checks

- Unity 6000.5.7f1 compiled the changes.
- `Tools/Show Me The Rap/Tests/Release Intro`: **8 checks passed**. Covers both routes, reset, non-silent finite audio samples, twelve cue flags, automatic chart continuation, result hold, comment gating, two skip phases, idle/upload exclusions, layout and counter interpolation.
- `Tools/Show Me The Rap/Tests/Release Desktop`: **10 checks passed**.
- An isolated, inactive demo with separate active AudioSources played the runtime sequence in an Editor preview. Log: `source playback=True; cues=4095; intro=False; commentsOpened=False`. This verifies playback state, not the user's speaker/output settings.
- Visually inspected desktop score/reward and chart frames at 1180×708. Screenshots show synthetic fixture values and the fallback cover (no song loaded), not the user's career data.
- Preview-only UI click audio warning occurred because the fixture demo was inactive; the release audio used the separate active sources and completed successfully.
- Temporary preview and objects removed. No publish/save operation was performed on the user's career by this QA fixture.
- `git diff --check` passed.

## Screenshots

- `desktop-scores.jpg`: animated rewards at 5.25 seconds.
- `desktop-chart.jpg`: chart reveal at 6.40 seconds, same desktop panels and fixed cover/info.
