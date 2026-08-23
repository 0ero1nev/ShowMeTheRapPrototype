# Offline bilingual rhyme system

## Current migration boundary

The existing project has three rhyme paths: the lyric builder, freestyle, and
recording analysis. They currently mix spelling heuristics, pronunciation
resources, and numeric thresholds. The new module becomes the single source of
linguistic classification, while gameplay rewards remain outside it.

Phase one adds the stable contract, configuration, ending-language routing,
normalization, and analyzer interface. Phase two installs the offline Chinese
provider and analyzer. Neither phase replaces a live gameplay path yet.

## Target dependency flow

```text
RhymeDetector
  -> LanguageDetector (language of the final pronounceable token)
  -> TextNormalizer (last one to three units)
  -> ChineseRhymeAnalyzer
       -> ChinesePronunciationProvider
       -> ChineseRhymeNormalizer
  -> EnglishRhymeAnalyzer
       -> EnglishPronunciationProvider
       -> EnglishPhonemeSimilarity
  -> RhymeResult (None / Near / Rhyme / Perfect)
```

No analyzer may return a numeric similarity. Relationships between finals,
phonemes, tones, and stress are represented by named discrete relations. The
game decides whether `Near` succeeds through `RhymeConfig.AcceptNearRhyme`.

## Planned migration order

1. Completed: implement the Chinese provider and analyzer using the existing
   offline Mandarin-final resource plus phrase overrides for polyphonic words.
2. Implement the English provider and analyzer using the existing offline CMU data.
   Unknown words use a deterministic pronunciation provider and never compare
   spelling suffixes directly.
3. Add one-to-three-syllable comparison and named phoneme relations.
4. Shadow-run the new detector beside the old paths and log disagreements.
5. Replace lyric-builder, freestyle, and recording calls one at a time. Map the
   legacy display enum only at the UI boundary.
6. Remove the old spelling tables and floating-point rhyme thresholds after all
   gameplay regression tests pass.
