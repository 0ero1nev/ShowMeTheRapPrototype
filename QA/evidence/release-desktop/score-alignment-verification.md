# Release result score alignment

The BEAT SCORE and OVERALL SCORE rows now share one vertical center for their captions, segmented meters, and numeric values. Removed the caption's -27 and value's -10 vertical offsets. Reserved 30% of the row for the caption, then a 2% gap before the meter; the meter's right endpoint and score-value horizontal position remain unchanged.

Unity 6000.5.7f1 compiled the current workspace C# snapshot in an independent temporary project. ReleaseDesktopLayoutTests: **18 passed, 0 failed**, process exit 0. Coverage includes both score-row centerlines before/after the monitor transform, separate columns, English/Chinese caption and number dimensions, plus existing release desktop regressions. CJK glyph metrics are checked for fit; text cursor coordinates are not treated as glyph centers. No live game UI or microphone was operated.

Final log: /private/tmp/rap-two-line-layout.xlh0Dp/release-score-alignment-verified.log
