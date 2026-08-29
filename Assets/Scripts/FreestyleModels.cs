using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public enum FreestyleMode
{
    TimedWriting,
    LiveVoice
}

public enum FreestyleWordDifficulty
{
    Easy,
    Medium,
    Weird
}

public enum FreestyleHostReaction
{
    GoodHit,
    FireBar,
    WeakBar,
    MissedWord,
    TimeUp
}

[Serializable]
public sealed class FreestyleWord
{
    public string id;
    public string wordCN;
    public string wordEN;
    public FreestyleWordDifficulty difficulty;
    public string[] aliasesCN;
    public string[] aliasesEN;
    public string semanticConcept;
    public float scoreMultiplier;

    public FreestyleWord(string id, string wordCN, string wordEN,
        FreestyleWordDifficulty difficulty, float scoreMultiplier,
        string semanticConcept, string[] aliasesCN = null,
        string[] aliasesEN = null)
    {
        this.id = id;
        this.wordCN = wordCN;
        this.wordEN = wordEN;
        this.difficulty = difficulty;
        this.scoreMultiplier = scoreMultiplier;
        this.semanticConcept = semanticConcept;
        this.aliasesCN = aliasesCN ?? Array.Empty<string>();
        this.aliasesEN = aliasesEN ?? Array.Empty<string>();
    }

    public string DisplayText(bool english)
    {
        return english ? wordEN : wordCN;
    }
}

[Serializable]
public sealed class FreestyleBarAnalysis
{
    public string targetWordId;
    public string playerLine;
    public bool wordPresent;
    public bool meaningfulUse;
    public float wordUseScore;
    public float barQualityScore;
    public float wordplayScore;
    public float rhymeBonus;
    public bool creativeUse;
    public bool gibberish;
    public bool repetitiveSpam;
    public float totalScore;
    public string feedbackType;
    public string reason;
    public bool timedOut;
}

[Serializable]
public sealed class FreestyleScoreConfig
{
    public float maximumWordUse = 10f;
    public float maximumBarQuality = 20f;
    public float maximumWordplay = 20f;
    public float maximumRhymeBonus = 3f;
    public float maximumDifficultyBoost = 1.35f;
    public float wordCraftWeight = .35f;
    public float rhymeWeight = .20f;
    public float flowWeight = .30f;
    public float deliveryWeight = .15f;
    public float recoveryBonus = 10f;
    public float secondsPerBar = 60f;
    public int barsPerSession = 4;
}

public static class FreestyleWordCatalog
{
    public static List<FreestyleWord> CreateDefault()
    {
        return new List<FreestyleWord>
        {
            W("money", "钱", "MONEY", FreestyleWordDifficulty.Easy, 1f,
                "money or wealth", new[] { "现金", "钞票" }, new[] { "cash" }),
            W("rain", "雨", "RAIN", FreestyleWordDifficulty.Easy, 1f,
                "rain or rainfall", new[] { "下雨", "暴雨", "雨水" }, new[] { "raining", "rainy" }),
            W("night", "夜晚", "NIGHT", FreestyleWordDifficulty.Easy, 1f,
                "nighttime", new[] { "夜里", "深夜" }, new[] { "nighttime" }),
            W("city", "城市", "CITY", FreestyleWordDifficulty.Easy, 1f,
                "a city", new[] { "城里" }, new[] { "cities" }),
            W("dream", "梦想", "DREAM", FreestyleWordDifficulty.Easy, 1f,
                "a dream or ambition", new[] { "梦" }, new[] { "dreams", "dreaming" }),
            W("street", "街头", "STREET", FreestyleWordDifficulty.Easy, 1f,
                "the street", new[] { "街上", "街道" }, new[] { "streets" }),
            W("fire", "火", "FIRE", FreestyleWordDifficulty.Easy, 1f,
                "fire or heat", new[] { "火焰", "着火" }, new[] { "flame", "flames" }),
            W("time", "时间", "TIME", FreestyleWordDifficulty.Easy, 1f,
                "time", new[] { "时光" }, new[] { "times" }),

            W("mirror", "镜子", "MIRROR", FreestyleWordDifficulty.Medium, 1.2f,
                "a reflective mirror", new[] { "镜面" }, new[] { "mirrors" }),
            W("elevator", "电梯", "ELEVATOR", FreestyleWordDifficulty.Medium, 1.2f,
                "an elevator", null, new[] { "elevators", "lift" }),
            W("receipt", "小票", "RECEIPT", FreestyleWordDifficulty.Medium, 1.2f,
                "a purchase receipt", new[] { "收据" }, new[] { "receipts" }),
            W("battery", "电池", "BATTERY", FreestyleWordDifficulty.Medium, 1.2f,
                "an electric battery", null, new[] { "batteries" }),
            W("subway", "地铁", "SUBWAY", FreestyleWordDifficulty.Medium, 1.2f,
                "an underground train", null, new[] { "metro" }),
            W("key", "钥匙", "KEY", FreestyleWordDifficulty.Medium, 1.2f,
                "a key", null, new[] { "keys" }),
            W("fridge", "冰箱", "FRIDGE", FreestyleWordDifficulty.Medium, 1.2f,
                "a refrigerator", new[] { "冷藏柜" }, new[] { "refrigerator" }),
            W("signal", "信号", "SIGNAL", FreestyleWordDifficulty.Medium, 1.2f,
                "a signal or connection", null, new[] { "signals" }),

            W("microwave", "微波炉", "MICROWAVE", FreestyleWordDifficulty.Weird, 1.5f,
                "a microwave oven or heating something quickly", null, new[] { "microwaves" }),
            W("toothbrush", "牙刷", "TOOTHBRUSH", FreestyleWordDifficulty.Weird, 1.5f,
                "a toothbrush", null, new[] { "toothbrushes" }),
            W("cactus", "仙人掌", "CACTUS", FreestyleWordDifficulty.Weird, 1.5f,
                "a cactus plant", null, new[] { "cacti", "cactuses" }),
            W("printer", "打印机", "PRINTER", FreestyleWordDifficulty.Weird, 1.5f,
                "a printer", null, new[] { "printers" }),
            W("traffic_cone", "路障锥", "TRAFFIC CONE", FreestyleWordDifficulty.Weird, 1.5f,
                "a traffic cone", new[] { "交通锥" }, new[] { "traffic cones", "cone" }),
            W("remote", "遥控器", "REMOTE", FreestyleWordDifficulty.Weird, 1.5f,
                "a remote control", null, new[] { "remote control" }),
            W("vacuum", "吸尘器", "VACUUM", FreestyleWordDifficulty.Weird, 1.5f,
                "a vacuum cleaner", null, new[] { "vacuum cleaner" }),
            W("stapler", "订书机", "STAPLER", FreestyleWordDifficulty.Weird, 1.5f,
                "a stapler", null, new[] { "staplers" })
        };
    }

    public static List<FreestyleWord> BuildRound(int seed)
    {
        var random = new Random(seed);
        var catalog = CreateDefault();
        var result = new List<FreestyleWord>();
        AddRandom(result, catalog, FreestyleWordDifficulty.Easy, 2, random);
        AddRandom(result, catalog, FreestyleWordDifficulty.Medium, 1, random);
        AddRandom(result, catalog, FreestyleWordDifficulty.Weird, 1, random);
        Shuffle(result, random);
        return result;
    }

    public static FreestyleWord ReplacementFor(FreestyleWord current,
        ICollection<string> usedIds, int seed)
    {
        var candidates = CreateDefault().FindAll(word =>
            word.difficulty == current.difficulty &&
            (usedIds == null || !usedIds.Contains(word.id)));
        if (candidates.Count == 0)
            candidates = CreateDefault().FindAll(word =>
                usedIds == null || !usedIds.Contains(word.id));
        if (candidates.Count == 0) return current;
        return candidates[new Random(seed).Next(candidates.Count)];
    }

    private static FreestyleWord W(string id, string cn, string en,
        FreestyleWordDifficulty difficulty, float multiplier, string concept,
        string[] aliasesCn, string[] aliasesEn)
    {
        return new FreestyleWord(id, cn, en, difficulty, multiplier, concept,
            aliasesCn, aliasesEn);
    }

    private static void AddRandom(List<FreestyleWord> target,
        List<FreestyleWord> source, FreestyleWordDifficulty difficulty,
        int count, Random random)
    {
        var candidates = source.FindAll(word => word.difficulty == difficulty);
        Shuffle(candidates, random);
        for (var index = 0; index < count && index < candidates.Count; index++)
            target.Add(candidates[index]);
    }

    private static void Shuffle<T>(IList<T> values, Random random)
    {
        for (var index = values.Count - 1; index > 0; index--)
        {
            var other = random.Next(index + 1);
            var value = values[index];
            values[index] = values[other];
            values[other] = value;
        }
    }
}

public static class FreestyleFeedbackPolicy
{
    public static bool IsSuccessfulHit(FreestyleBarAnalysis analysis)
    {
        return analysis != null && analysis.wordPresent &&
               analysis.meaningfulUse;
    }

    public static FreestyleHostReaction SelectHostReaction(
        FreestyleBarAnalysis analysis, bool timedOut)
    {
        if (analysis == null) return FreestyleHostReaction.MissedWord;
        if (timedOut && string.IsNullOrWhiteSpace(analysis.playerLine))
            return FreestyleHostReaction.TimeUp;
        if (!IsSuccessfulHit(analysis))
            return FreestyleHostReaction.MissedWord;
        return analysis.creativeUse
            ? FreestyleHostReaction.FireBar
            : FreestyleHostReaction.GoodHit;
    }
}

public static class FreestyleBarAnalyzer
{
    private static readonly string[] ComparisonMarkers =
        { "像", "一样", "仿佛", "如同", "比", "like", " as ", "than" };
    private static readonly string[] ContrastMarkers =
        { "但是", "但", "却", "不是", "而是", "while", "but", "instead" };

    public static FreestyleBarAnalysis Analyze(FreestyleWord word,
        string playerLine, FreestyleScoreConfig config = null)
    {
        config = config ?? new FreestyleScoreConfig();
        var line = (playerLine ?? string.Empty).Trim();
        var aliases = AllAliases(word);
        var occurrences = CountAliasOccurrences(line, aliases);
        var wordPresent = occurrences > 0;
        var meaningfulCharacters = CountLettersAndDigits(line);
        var remainder = RemoveAliases(line, aliases);
        var remainingCharacters = CountLettersAndDigits(remainder);
        var repetitive = wordPresent && occurrences >= 3 && remainingCharacters < 6;
        var gibberish = LooksLikeGibberish(line, remainder, wordPresent);
        var meaningful = wordPresent && !repetitive && !gibberish &&
                         IsCoherentLength(line, remainingCharacters);

        var result = new FreestyleBarAnalysis
        {
            targetWordId = word.id,
            playerLine = line,
            wordPresent = wordPresent,
            meaningfulUse = meaningful,
            repetitiveSpam = repetitive,
            gibberish = gibberish,
            wordUseScore = !wordPresent ? 0f : meaningful ? config.maximumWordUse : 4f
        };

        if (meaningful)
        {
            var idealLength = ContainsCjk(line) ? 18f : 12f;
            var lengthValue = ContainsCjk(line)
                ? meaningfulCharacters
                : Regex.Matches(line, @"[A-Za-z']+").Count;
            result.barQualityScore = Math.Min(config.maximumBarQuality,
                7f + Math.Min(9f, lengthValue / idealLength * 9f) +
                (HasClauseShape(line) ? 3f : 0f));

            var comparison = ContainsAny(line, ComparisonMarkers);
            var contrast = ContainsAny(line, ContrastMarkers);
            result.wordplayScore = comparison
                ? Math.Min(config.maximumWordplay, 15f + (contrast ? 3f : 0f))
                : contrast ? 10f : Math.Min(6f, Math.Max(0f,
                    result.barQualityScore - 10f));
            result.creativeUse = result.wordplayScore >= 9f;
        }

        result.feedbackType = FeedbackType(result);
        result.reason = Reason(result);
        RecalculateTotal(result, word, config);
        return result;
    }

    public static void RecalculateTotal(FreestyleBarAnalysis result,
        FreestyleWord word, FreestyleScoreConfig config)
    {
        var raw = result.wordUseScore + result.barQualityScore +
                  result.wordplayScore + result.rhymeBonus;
        var multiplier = Math.Min(config.maximumDifficultyBoost,
            Math.Max(1f, word.scoreMultiplier));
        result.totalScore = (float)Math.Round(raw * multiplier, 1);
    }

    private static List<string> AllAliases(FreestyleWord word)
    {
        var result = new List<string> { word.wordCN, word.wordEN };
        if (word.aliasesCN != null) result.AddRange(word.aliasesCN);
        if (word.aliasesEN != null) result.AddRange(word.aliasesEN);
        result.RemoveAll(string.IsNullOrWhiteSpace);
        result.Sort((left, right) => right.Length.CompareTo(left.Length));
        return result;
    }

    private static int CountAliasOccurrences(string line, IList<string> aliases)
    {
        var count = 0;
        foreach (var alias in aliases)
        {
            if (ContainsCjk(alias))
            {
                for (var index = 0; index <= line.Length - alias.Length;)
                {
                    var found = line.IndexOf(alias, index,
                        StringComparison.OrdinalIgnoreCase);
                    if (found < 0) break;
                    count++;
                    index = found + Math.Max(1, alias.Length);
                }
            }
            else
            {
                count += Regex.Matches(line,
                    @"(?i)(?<![a-z])" + Regex.Escape(alias) + @"s?(?![a-z])").Count;
            }
        }
        return count;
    }

    private static string RemoveAliases(string line, IList<string> aliases)
    {
        var result = line;
        foreach (var alias in aliases)
        {
            result = ContainsCjk(alias)
                ? result.Replace(alias, string.Empty)
                : Regex.Replace(result,
                    @"(?i)(?<![a-z])" + Regex.Escape(alias) + @"s?(?![a-z])",
                    string.Empty);
        }
        return result;
    }

    private static bool LooksLikeGibberish(string line, string remainder,
        bool wordPresent)
    {
        if (!wordPresent) return false;
        var digitCount = Regex.Matches(line, @"\d").Count;
        var compactRemainder = Regex.Replace(remainder, @"[\s\p{P}]", string.Empty);
        if (Regex.IsMatch(compactRemainder, @"(?i)[a-z]+\d|\d+[a-z]") &&
            CountLettersAndDigits(compactRemainder) < 10)
            return true;
        var cjk = CountCjk(line);
        var latin = Regex.Matches(line, @"[A-Za-z]").Count;
        return digitCount >= 2 && cjk > 0 && latin > 0 &&
               CountLettersAndDigits(remainder) < 9;
    }

    private static bool IsCoherentLength(string line, int remainingCharacters)
    {
        if (ContainsCjk(line))
            return CountLettersAndDigits(line) >= 5 && remainingCharacters >= 2;
        var words = Regex.Matches(line, @"[A-Za-z']+").Count;
        return words >= 4 && remainingCharacters >= 4;
    }

    private static bool HasClauseShape(string line)
    {
        return line.IndexOfAny(new[] { '，', ',', '；', ';', '。', '!', '！' }) >= 0 ||
               ContainsAny(line, ComparisonMarkers) ||
               ContainsAny(line, ContrastMarkers);
    }

    private static bool ContainsAny(string line, IEnumerable<string> markers)
    {
        foreach (var marker in markers)
            if (line.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    private static string FeedbackType(FreestyleBarAnalysis result)
    {
        if (!result.wordPresent) return "WORD_MISSED";
        if (result.repetitiveSpam) return "REPETITIVE_SPAM";
        if (result.gibberish || !result.meaningfulUse) return "NO_BAR";
        return result.creativeUse ? "FIRE_BAR" : "WORD_HIT";
    }

    private static string Reason(FreestyleBarAnalysis result)
    {
        if (!result.wordPresent) return "Target word or an accepted alias was not used.";
        if (result.repetitiveSpam) return "The target word was repeated without forming a bar.";
        if (result.gibberish) return "The line mixes disconnected tokens and does not form a coherent idea.";
        if (!result.meaningfulUse) return "The word appears, but the line is too short to form a coherent expression.";
        if (result.creativeUse) return "The target word participates in a coherent comparison, contrast, or punchline.";
        return "The target word participates in a coherent, understandable bar.";
    }

    private static int CountLettersAndDigits(string value)
    {
        var count = 0;
        foreach (var character in value)
            if (char.IsLetterOrDigit(character)) count++;
        return count;
    }

    private static int CountCjk(string value)
    {
        var count = 0;
        foreach (var character in value)
            if (character >= 0x3400 && character <= 0x9fff) count++;
        return count;
    }

    private static bool ContainsCjk(string value)
    {
        return CountCjk(value) > 0;
    }
}
