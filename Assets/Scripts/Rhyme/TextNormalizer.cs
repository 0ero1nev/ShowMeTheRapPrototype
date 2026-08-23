using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

public static class TextNormalizer
{
    private static readonly Regex EnglishWordPattern = new Regex(
        @"[A-Za-z]+(?:'[A-Za-z]+)?", RegexOptions.CultureInvariant);

    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var source in text.Trim())
        {
            var character = source == '’' ? '\'' : source;
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(character);
        }
        return builder.ToString().Trim().TrimEnd(
            ',', '.', '!', '?', ';', ':',
            '，', '。', '！', '？', '；', '：', '、');
    }

    public static string ExtractEnding(string text, RhymeLanguage language,
        int maximumUnits)
    {
        maximumUnits = maximumUnits < 1 ? 1 : maximumUnits > 3 ? 3 :
            maximumUnits;
        var normalized = Normalize(text);
        if (language == RhymeLanguage.Chinese)
            return ExtractChineseEnding(normalized, maximumUnits);
        if (language == RhymeLanguage.English)
            return ExtractEnglishEnding(normalized, maximumUnits);
        return "";
    }

    private static string ExtractChineseEnding(string text, int maximumUnits)
    {
        var ending = new StringBuilder(maximumUnits);
        for (var index = text.Length - 1;
             index >= 0 && ending.Length < maximumUnits; index--)
        {
            if (!LanguageDetector.IsCjk(text[index])) continue;
            ending.Insert(0, text[index]);
        }
        return ending.ToString();
    }

    private static string ExtractEnglishEnding(string text, int maximumUnits)
    {
        var matches = EnglishWordPattern.Matches(text);
        if (matches.Count == 0) return "";
        var words = new List<string>();
        var first = matches.Count - maximumUnits;
        if (first < 0) first = 0;
        for (var index = first; index < matches.Count; index++)
            words.Add(matches[index].Value.ToLowerInvariant());
        return string.Join(" ", words);
    }
}
