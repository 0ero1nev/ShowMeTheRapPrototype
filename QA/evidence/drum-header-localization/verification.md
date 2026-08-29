# Drum header localization

Verified on 2026-08-28 with Unity 6000.5.7f1.

- The existing drum rack now renders localized labels at runtime: 底鼓 / 军鼓 / 踩镲 and KICK / SNARE / HI-HAT.
- Baked English lettering is covered using an unlettered crop from the same hardware rail; icons and borders remain unchanged. No bitmap assets were edited.
- Chinese appearance was inspected in the actual Unity Game view (`chinese.png`): no overlapping English text or covered icons.
- 18 EditMode cases passed in an isolated test project, including all three drum labels switching Chinese → English → Chinese without reload and existing localization regressions (`test-results.xml`).
- English switching was verified by automated tests; an English Game-view screenshot was not captured.
