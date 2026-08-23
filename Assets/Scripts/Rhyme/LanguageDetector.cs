public enum RhymeLanguage
{
    Unknown,
    Chinese,
    English
}

public static class LanguageDetector
{
    public static RhymeLanguage DetectEndingLanguage(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return RhymeLanguage.Unknown;

        // Lyrics may mix languages. Route by the final pronounceable token,
        // because that is the sound that actually closes the bar.
        for (var index = text.Length - 1; index >= 0; index--)
        {
            var character = text[index];
            if (IsCjk(character)) return RhymeLanguage.Chinese;
            if (IsLatinLetter(character)) return RhymeLanguage.English;
        }
        return RhymeLanguage.Unknown;
    }

    public static bool IsCjk(char character)
    {
        return character >= 0x3400 && character <= 0x9fff;
    }

    private static bool IsLatinLetter(char character)
    {
        character = char.ToLowerInvariant(character);
        return character >= 'a' && character <= 'z';
    }
}
