using System;
using System.Collections.Generic;
using UnityEngine;

public static class CrossLanguageRhymeMatcher
{
    private static readonly HashSet<string> MandarinFinals =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a", "ia", "ua", "o", "e", "uo", "ie", "ve", "i", "v",
            "er", "u", "ai", "uai", "ei", "uei", "ao", "iao", "ou",
            "iou", "an", "ian", "uan", "van", "en", "in", "uen", "vn",
            "ang", "iang", "uang", "eng", "ueng", "ing", "ong", "iong"
        };

    private static readonly HashSet<string> EnglishVowels =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AA", "AE", "AH", "AO", "AW", "AY", "EH", "ER", "EY",
            "IH", "IY", "OW", "OY", "UH", "UW"
        };

    private static Dictionary<string, string> englishPronunciations;

    public static bool KeysMatch(string left, string right)
    {
        return TryMandarinFamily(left, out var mandarinFamily) &&
               TryEnglishFamily(right, out var englishFamily) &&
               mandarinFamily == englishFamily ||
               TryMandarinFamily(right, out mandarinFamily) &&
               TryEnglishFamily(left, out englishFamily) &&
               mandarinFamily == englishFamily;
    }

    public static RhymeResult Compare(string text1, RhymeLanguage language1,
        string text2, RhymeLanguage language2, RhymeConfig config)
    {
        config = config ?? new RhymeConfig();
        var limit = config.ClampedEndingSyllableLimit();
        var ending1 = TextNormalizer.ExtractEnding(text1, language1, limit);
        var ending2 = TextNormalizer.ExtractEnding(text2, language2, limit);
        if (language1 == language2 ||
            language1 == RhymeLanguage.Unknown ||
            language2 == RhymeLanguage.Unknown)
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "跨语言检测需要一个中文句尾和一个英文句尾。");

        var chineseText = language1 == RhymeLanguage.Chinese ? text1 : text2;
        var englishText = language1 == RhymeLanguage.English ? text1 : text2;
        var provider = ChinesePronunciationProvider.CreateDefault();
        if (!provider.TryGetEnding(chineseText, limit, out var chinese))
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "中文句尾缺少可用的离线发音数据。");

        var englishWord = TextNormalizer.ExtractEnding(englishText,
            RhymeLanguage.English, 1);
        var englishPronunciation = EnglishPronunciation(englishWord);
        var chineseFinal = chinese.Syllables[
            chinese.Syllables.Count - 1].Final;
        var match = KeysMatch(chineseFinal, englishPronunciation);
        var result = RhymeResult.Create(match ? RhymeType.Rhyme :
            RhymeType.None, ending1, ending2, match
                ? "中文韵母与英文句尾落在同一个跨语言 Rap 音尾家族。"
                : "中文韵母与英文句尾没有形成兼容的跨语言音尾。");
        if (language1 == RhymeLanguage.Chinese)
        {
            result.Pronunciation1 = chinese.PronunciationText();
            result.Pronunciation2 = englishPronunciation;
            result.RhymeUnit1 = chineseFinal.ToUpperInvariant();
            result.RhymeUnit2 = englishPronunciation;
        }
        else
        {
            result.Pronunciation1 = englishPronunciation;
            result.Pronunciation2 = chinese.PronunciationText();
            result.RhymeUnit1 = englishPronunciation;
            result.RhymeUnit2 = chineseFinal.ToUpperInvariant();
        }
        return result;
    }

    private static bool TryMandarinFamily(string value, out string family)
    {
        var final = ChineseRhymeNormalizer.NormalizeFinal(value);
        family = "";
        if (!MandarinFinals.Contains(final)) return false;
        switch (final)
        {
            case "a": case "ia": case "ua": family = "A_OPEN"; break;
            case "o": case "e": case "uo": family = "O_OPEN"; break;
            case "ie": case "ve": family = "E_OPEN"; break;
            case "i": case "v": case "er": family = "I_OPEN"; break;
            case "u": family = "U_OPEN"; break;
            case "ai": case "uai": family = "AI"; break;
            case "ei": case "uei": family = "EI"; break;
            case "ao": case "iao": family = "AU"; break;
            case "ou": case "iou": family = "OU"; break;
            case "an": case "ian": case "uan": case "van":
            case "ang": case "iang": case "uang":
                family = "A_NASAL"; break;
            case "en": case "in": case "uen": case "vn":
            case "eng": case "ueng": case "ing":
                family = "E_NASAL"; break;
            case "ong": case "iong": family = "O_NASAL"; break;
        }
        return family.Length > 0;
    }

    private static bool TryEnglishFamily(string pronunciation,
        out string family)
    {
        family = "";
        if (string.IsNullOrWhiteSpace(pronunciation) ||
            pronunciation.StartsWith("SPELL:",
                StringComparison.OrdinalIgnoreCase)) return false;
        var phones = pronunciation.ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var vowel = "";
        var vowelIndex = -1;
        for (var index = 0; index < phones.Length; index++)
        {
            var phone = StripStress(phones[index]);
            if (!EnglishVowels.Contains(phone)) continue;
            vowel = phone;
            vowelIndex = index;
            break;
        }
        if (vowelIndex < 0) return false;
        var nasal = false;
        for (var index = vowelIndex + 1; index < phones.Length; index++)
        {
            var phone = StripStress(phones[index]);
            if (phone == "N" || phone == "NG") nasal = true;
        }

        if (vowel == "AY") family = "AI";
        else if (vowel == "EY") family = "EI";
        else if (vowel == "AW") family = nasal ? "A_NASAL" : "AU";
        else if (vowel == "OW") family = nasal ? "O_NASAL" : "OU";
        else if (vowel == "AA" || vowel == "AE" || vowel == "AH")
            family = nasal ? "A_NASAL" : "A_OPEN";
        else if (vowel == "EH")
            family = nasal ? "E_NASAL" : "E_OPEN";
        else if (vowel == "IH" || vowel == "IY" || vowel == "ER")
            family = nasal ? "E_NASAL" : "I_OPEN";
        else if (vowel == "AO")
            family = nasal ? "O_NASAL" : "O_OPEN";
        else if (vowel == "UH" || vowel == "UW")
            family = nasal ? "O_NASAL" : "U_OPEN";
        return family.Length > 0;
    }

    private static string StripStress(string phone)
    {
        if (string.IsNullOrEmpty(phone)) return "";
        var last = phone[phone.Length - 1];
        return last >= '0' && last <= '2'
            ? phone.Substring(0, phone.Length - 1) : phone;
    }

    private static string EnglishPronunciation(string word)
    {
        EnsureEnglishPronunciations();
        return englishPronunciations != null &&
               englishPronunciations.TryGetValue(word ?? "", out var value)
            ? value : "";
    }

    private static void EnsureEnglishPronunciations()
    {
        if (englishPronunciations != null) return;
        englishPronunciations = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        var asset = Resources.Load<TextAsset>("RhymeData/EnglishRhymeMap");
        if (asset == null) return;
        foreach (var rawLine in asset.text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var separator = line.IndexOf('\t');
            if (separator <= 0) continue;
            englishPronunciations[line.Substring(0, separator)] =
                line.Substring(separator + 1).Trim();
        }
    }
}
