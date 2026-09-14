using System;
using System.Collections.Generic;

public sealed class ChineseRhymeUnit
{
    public string Final = "";
    public string Medial = "";
    public string Nucleus = "";
    public string Coda = "";
}

public static class ChineseRhymeNormalizer
{
    private static readonly string[] Initials =
    {
        "zh", "ch", "sh", "b", "p", "m", "f", "d", "t", "n",
        "l", "g", "k", "h", "j", "q", "x", "r", "z", "c", "s"
    };

    private static readonly Dictionary<string, string> WrittenSyllableFinals =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "yi", "i" }, { "ya", "ia" }, { "yo", "io" },
            { "ye", "ie" }, { "yao", "iao" }, { "you", "iou" },
            { "yan", "ian" }, { "yin", "in" }, { "yang", "iang" },
            { "ying", "ing" }, { "yong", "iong" },
            { "yu", "v" }, { "yue", "ve" }, { "yuan", "van" },
            { "yun", "vn" },
            { "wu", "u" }, { "wa", "ua" }, { "wo", "uo" },
            { "wai", "uai" }, { "wei", "uei" }, { "wan", "uan" },
            { "wen", "uen" }, { "wang", "uang" }, { "weng", "ueng" }
        };

    private static readonly Dictionary<string, string> FinalAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ui", "uei" }, { "iu", "iou" }, { "un", "uen" },
            { "ue", "ve" }, { "u:e", "ve" }, { "u:an", "van" },
            { "u:n", "vn" }, { "ü", "v" }, { "üe", "ve" },
            { "üan", "van" }, { "ün", "vn" }
        };

    private static readonly HashSet<string> ExplicitSimilarPairs =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            PairKey("ie", "ian"),
            PairKey("ve", "van")
        };

    public static string StripTone(string pinyin, out int tone)
    {
        tone = 0;
        var value = (pinyin ?? "").Trim().ToLowerInvariant();
        if (value.Length > 0)
        {
            var last = value[value.Length - 1];
            if (last >= '1' && last <= '5')
            {
                tone = last - '0';
                value = value.Substring(0, value.Length - 1);
            }
        }
        return value.Replace("ü", "v");
    }

    public static string ExtractInitial(string pinyin)
    {
        var value = StripTone(pinyin, out _);
        if (WrittenSyllableFinals.ContainsKey(value)) return "";
        for (var index = 0; index < Initials.Length; index++)
            if (value.StartsWith(Initials[index],
                    StringComparison.OrdinalIgnoreCase))
                return Initials[index];
        return "";
    }

    public static string ExtractFinalFromPinyin(string pinyin)
    {
        var value = StripTone(pinyin, out _);
        if (WrittenSyllableFinals.TryGetValue(value, out var writtenFinal))
            return NormalizeFinal(writtenFinal);

        var initial = ExtractInitial(value);
        var final = initial.Length > 0 ? value.Substring(initial.Length) : value;
        // Orthographic pinyin calls all three of these finals "i", although
        // their rhyme nuclei differ: shi [retroflex apical], si [alveolar
        // apical], and li [ordinary i]. Preserve that distinction internally.
        if (final == "i" && (initial == "zh" || initial == "ch" ||
                             initial == "sh" || initial == "r"))
            return "ir";
        if (final == "i" && (initial == "z" || initial == "c" ||
                             initial == "s"))
            return "iz";
        if ((initial == "j" || initial == "q" || initial == "x") &&
            final.StartsWith("u", StringComparison.Ordinal))
            final = "v" + final.Substring(1);
        return NormalizeFinal(final);
    }

    public static string NormalizeFinal(string final)
    {
        var value = (final ?? "").Trim().ToLowerInvariant()
            .Replace("ü", "v");
        return FinalAliases.TryGetValue(value, out var normalized)
            ? normalized : value;
    }

    public static ChineseRhymeUnit Describe(string final)
    {
        var normalized = NormalizeFinal(final);
        var unit = new ChineseRhymeUnit { Final = normalized };
        var body = normalized;
        if (body.EndsWith("ng", StringComparison.Ordinal))
        {
            unit.Coda = "ng";
            body = body.Substring(0, body.Length - 2);
        }
        else if (body.EndsWith("n", StringComparison.Ordinal))
        {
            unit.Coda = "n";
            body = body.Substring(0, body.Length - 1);
        }

        if (body.Length > 1 && "iuv".IndexOf(body[0]) >= 0)
        {
            unit.Medial = body[0].ToString();
            body = body.Substring(1);
        }
        unit.Nucleus = body;
        return unit;
    }

    public static PhonemeRelation Relate(string leftFinal,
        string rightFinal)
    {
        var left = Describe(leftFinal);
        var right = Describe(rightFinal);
        if (string.IsNullOrWhiteSpace(left.Final) ||
            string.IsNullOrWhiteSpace(right.Final))
            return PhonemeRelation.Different;
        if (string.Equals(left.Final, right.Final,
                StringComparison.OrdinalIgnoreCase))
            return PhonemeRelation.Exact;
        if (left.Nucleus == right.Nucleus && left.Coda == right.Coda)
            return PhonemeRelation.Compatible;
        if (left.Nucleus == right.Nucleus && IsNasalNeighbor(
                left.Coda, right.Coda))
            return PhonemeRelation.NasalEquivalent;
        if (ExplicitSimilarPairs.Contains(PairKey(left.Final, right.Final)))
            return PhonemeRelation.Similar;
        return PhonemeRelation.Different;
    }

    private static bool IsNasalNeighbor(string left, string right)
    {
        return left == "n" && right == "ng" ||
               left == "ng" && right == "n";
    }

    private static string PairKey(string left, string right)
    {
        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase) <= 0
            ? left + "|" + right : right + "|" + left;
    }
}
