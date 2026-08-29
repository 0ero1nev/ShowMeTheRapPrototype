# Publisher file-info cover — 2026-08-28

- Added the selected song's existing album artwork to the left of File Info; moved the six metadata rows to the right without shrinking typography.
- Uses the same cover service/cache as the library and release result. Texture scaling compensates for the CRT transform so the displayed cover remains square.
- No selection shows SELECT A SONG / 未选择作品; an artwork failure shows a placeholder without blocking audio or publishing.
- Unity compiled runtime and Editor assemblies; all 10 Release Desktop checks passed. New coverage checks square screen-space artwork, panel/header/caption separation and room for metadata.
- `file-info-cover.png` shows the actual production panel renderer in an isolated Editor window at 145% zoom, with synthetic in-memory song data and career writes suppressed. Empty selection was also inspected in the actual publisher. No upload or career transition was performed.
- `git diff --check` passed. Temporary preview code removed and window closed.
