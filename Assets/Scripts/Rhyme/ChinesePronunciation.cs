using System.Collections.Generic;

public enum ChinesePronunciationSource
{
    PhraseOverride,
    CharacterFinalFallback,
    Unknown
}

public sealed class ChineseSyllablePronunciation
{
    public char Character;
    public string Pinyin = "";
    public string Initial = "";
    public string Final = "";
    public int Tone;
    public ChinesePronunciationSource Source;

    public bool HasFullPinyin =>
        Source == ChinesePronunciationSource.PhraseOverride &&
        !string.IsNullOrWhiteSpace(Pinyin);
}

public sealed class ChinesePronunciation
{
    public string Ending = "";
    public readonly List<ChineseSyllablePronunciation> Syllables =
        new List<ChineseSyllablePronunciation>();

    public bool HasUsableFinals
    {
        get
        {
            if (Syllables.Count == 0) return false;
            for (var index = 0; index < Syllables.Count; index++)
                if (string.IsNullOrWhiteSpace(Syllables[index].Final))
                    return false;
            return true;
        }
    }

    public string PronunciationText()
    {
        var parts = new List<string>();
        for (var index = 0; index < Syllables.Count; index++)
        {
            var syllable = Syllables[index];
            parts.Add(syllable.HasFullPinyin
                ? syllable.Pinyin
                : "[" + (syllable.Final ?? "?") + "]");
        }
        return string.Join(" ", parts);
    }

    public string RhymeUnitText()
    {
        var parts = new List<string>();
        for (var index = 0; index < Syllables.Count; index++)
            parts.Add(ChineseRhymeNormalizer.NormalizeFinal(
                Syllables[index].Final).ToUpperInvariant());
        return string.Join(" ", parts);
    }
}
