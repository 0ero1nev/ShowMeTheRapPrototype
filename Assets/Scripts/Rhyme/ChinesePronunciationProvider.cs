using System;
using System.Collections.Generic;
using UnityEngine;

public interface IChinesePronunciationProvider
{
    bool TryGetEnding(string text, int maximumSyllables,
        out ChinesePronunciation pronunciation);
}

public sealed class ChinesePronunciationProvider :
    IChinesePronunciationProvider
{
    private readonly Dictionary<char, string> characterFinals =
        new Dictionary<char, string>();
    private readonly Dictionary<string, ChineseSyllablePronunciation[]>
        phraseOverrides =
            new Dictionary<string, ChineseSyllablePronunciation[]>(
                StringComparer.Ordinal);

    public ChinesePronunciationProvider(string characterFinalData,
        string phraseOverrideData)
    {
        LoadCharacterFinals(characterFinalData);
        LoadPhraseOverrides(phraseOverrideData);
    }

    public static ChinesePronunciationProvider CreateDefault()
    {
        var finalAsset = Resources.Load<TextAsset>(
            "RhymeData/MandarinRhymeMap");
        var overrideAsset = Resources.Load<TextAsset>(
            "RhymeData/MandarinPronunciationOverrides");
        return new ChinesePronunciationProvider(
            finalAsset != null ? finalAsset.text : "",
            overrideAsset != null ? overrideAsset.text : "");
    }

    public bool TryGetEnding(string text, int maximumSyllables,
        out ChinesePronunciation pronunciation)
    {
        pronunciation = new ChinesePronunciation
        {
            Ending = TextNormalizer.ExtractEnding(text,
                RhymeLanguage.Chinese, maximumSyllables)
        };
        if (string.IsNullOrWhiteSpace(pronunciation.Ending)) return false;

        var offset = 0;
        while (offset < pronunciation.Ending.Length)
        {
            if (TryReadPhrase(pronunciation.Ending, offset,
                    out var matchedLength, out var syllables))
            {
                for (var index = 0; index < syllables.Length; index++)
                    pronunciation.Syllables.Add(syllables[index]);
                offset += matchedLength;
                continue;
            }

            var character = pronunciation.Ending[offset];
            pronunciation.Syllables.Add(characterFinals.TryGetValue(character,
                    out var final)
                ? new ChineseSyllablePronunciation
                {
                    Character = character,
                    Pinyin = "",
                    Initial = "",
                    Final = ChineseRhymeNormalizer.NormalizeFinal(final),
                    Tone = 0,
                    Source = ChinesePronunciationSource.CharacterFinalFallback
                }
                : new ChineseSyllablePronunciation
                {
                    Character = character,
                    Source = ChinesePronunciationSource.Unknown
                });
            offset++;
        }
        return pronunciation.HasUsableFinals;
    }

    private bool TryReadPhrase(string ending, int offset,
        out int matchedLength, out ChineseSyllablePronunciation[] syllables)
    {
        var remaining = ending.Length - offset;
        for (var length = Math.Min(3, remaining); length >= 1; length--)
        {
            var phrase = ending.Substring(offset, length);
            if (!phraseOverrides.TryGetValue(phrase, out syllables)) continue;
            matchedLength = length;
            return true;
        }
        matchedLength = 0;
        syllables = null;
        return false;
    }

    private void LoadCharacterFinals(string data)
    {
        foreach (var rawLine in (data ?? "").Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length < 3 || line[1] != '\t') continue;
            var final = ChineseRhymeNormalizer.NormalizeFinal(
                line.Substring(2));
            if (final.Length > 0) characterFinals[line[0]] = final;
        }
    }

    private void LoadPhraseOverrides(string data)
    {
        foreach (var rawLine in (data ?? "").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var separator = line.IndexOf('\t');
            if (separator <= 0) continue;
            var phrase = line.Substring(0, separator).Trim();
            var readings = line.Substring(separator + 1).Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (phrase.Length == 0 || readings.Length != phrase.Length)
                continue;

            var syllables = new ChineseSyllablePronunciation[readings.Length];
            for (var index = 0; index < readings.Length; index++)
            {
                var pinyin = readings[index].Trim().ToLowerInvariant();
                ChineseRhymeNormalizer.StripTone(pinyin, out var tone);
                syllables[index] = new ChineseSyllablePronunciation
                {
                    Character = phrase[index],
                    Pinyin = pinyin,
                    Initial = ChineseRhymeNormalizer.ExtractInitial(pinyin),
                    Final = ChineseRhymeNormalizer.ExtractFinalFromPinyin(
                        pinyin),
                    Tone = tone,
                    Source = ChinesePronunciationSource.PhraseOverride
                };
            }
            phraseOverrides[phrase] = syllables;
        }
    }
}
