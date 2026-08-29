using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public static class BossLyricsAnalyzer
{
    private sealed class Candidate
    {
        public BossLyricFeature feature;
        public string focus = "";
        public int line = -1;
        public float score;
        public string reason = "";
    }

    private static readonly Regex NumericToken =
        new Regex(@"\d{2,}", RegexOptions.Compiled);
    private static readonly Regex LatinToken =
        new Regex(@"\b[A-Za-z]{1,4}\b", RegexOptions.Compiled);
    private static readonly Regex TokenRegex =
        new Regex(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
    private static readonly Regex SymbolOnly =
        new Regex(@"^[\p{P}\p{S}_]+$", RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedShortEnglish =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "rap", "beat", "flow", "trap", "hip", "hop", "dj", "mc",
            "real", "love", "live", "crew", "name", "go", "no", "we"
        };
    private static readonly HashSet<string> EnglishContractionSuffixes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ll", "re", "ve", "d", "m", "s", "t"
        };

    private static readonly Dictionary<string, string[]> ThemeTerms =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "still_alive", new[] { "地下", "厂牌", "活", "声音", "名字", "忘", "basement", "label", "alive", "sound", "name" } },
            { "street_story", new[] { "街", "区", "路", "回忆", "兄弟", "street", "block", "road", "memory", "crew" } },
            { "dream", new[] { "梦", "未来", "野心", "证明", "dream", "future", "ambition", "prove" } },
            { "heartbreak", new[] { "失去", "回忆", "心", "离开", "放下", "lost", "memory", "heart", "leave" } },
            { "diss", new[] { "攻击", "对决", "名字", "皇冠", "battle", "bars", "name", "crown" } }
        };

    private static readonly string[] UnexpectedTerms =
    {
        "西瓜", "黄瓜", "冰箱", "微波炉", "烤面包机", "三明治", "蟑螂",
        "watermelon", "cucumber", "fridge", "refrigerator", "microwave",
        "toaster", "sandwich", "cockroach"
    };

    private static readonly string[] ClichePhrases =
    {
        "不会放弃", "永不放弃", "我要努力", "继续努力", "坚持梦想", "追逐梦想",
        "走向胜利", "走向成功", "一定成功", "相信自己", "勇往直前",
        "never give up", "keep trying", "chase my dream", "follow my dream",
        "believe in myself", "work hard", "victory is mine"
    };

    private static readonly string[] GrandiosePhrases =
    {
        "世界跪下", "整个世界", "统治世界", "征服世界", "俯瞰众生", "众生臣服",
        "天下无敌", "无人能敌", "我要登基", "我就是神", "站在顶峰", "世界之王",
        "rule the world", "conquer the world", "whole world bow", "I am a god",
        "king of the world", "invincible", "everyone will kneel"
    };

    private static readonly string[] AbstractPhrases =
    {
        "虚无", "维度", "意识流", "灵魂裂缝", "宇宙尽头", "时间吞噬", "梦境折叠",
        "量子", "混沌", "平行宇宙", "虚空", "意识边缘", "灵魂量子",
        "void", "dimension", "quantum soul", "edge of consciousness",
        "folded dream", "time devours"
    };

    public static BossLyricsAnalysis Analyze(string[] sourceLines, string theme,
        float knownRhymeScore = -1f, int focusLineIndex = -1)
    {
        var lines = NormalizeLines(sourceLines);
        focusLineIndex = focusLineIndex >= 0 && focusLineIndex < lines.Length
            ? focusLineIndex : -1;
        var featureLines = focusLineIndex >= 0
            ? FocusedLines(lines, focusLineIndex) : lines;
        var result = new BossLyricsAnalysis
        {
            lines = lines,
            theme = theme ?? "",
            focusLineIndex = focusLineIndex,
            rhymeScore = knownRhymeScore >= 0f
                ? Clamp01(knownRhymeScore) : EstimateRhyme(lines)
        };
        var candidates = new List<Candidate>();
        var tokenCounts = CountTokens(featureLines);

        DetectWeirdTokens(featureLines, tokenCounts, result, candidates);
        DetectEffortAndRepetition(featureLines, tokenCounts, result, candidates);
        DetectUnexpectedTurns(featureLines, theme, result, candidates);
        DetectLineQuality(featureLines, result, candidates);
        DetectStyleSignals(featureLines, result, candidates, focusLineIndex);

        result.topicMismatchScore = Math.Max(result.topicMismatchScore,
            EstimateTopicMismatch(featureLines, theme));
        // A single line rarely carries the whole brief by itself. During
        // per-line reactions, only explicit anomalies should interrupt the
        // boss; topic mismatch is reserved for the completed four-line verse.
        if (focusLineIndex < 0 && result.topicMismatchScore >= .68f)
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.TopicMismatch,
                focus = BestOffTopicLine(featureLines, theme),
                line = BestOffTopicLineIndex(featureLines, theme),
                score = 60f + result.topicMismatchScore * 14f,
                reason = "few theme terms across four lines"
            });
        DetectRhyme(lines, result, candidates, focusLineIndex);
        DetectStrongVerse(lines, result, candidates, focusLineIndex);

        result.nonsenseScore = Clamp01(Math.Max(result.nonsenseScore,
            result.weirdTokens.Count * .18f +
            (result.repetitionScore >= .85f ? .34f : 0f)));

        var selected = candidates.OrderByDescending(item => item.score)
            .ThenBy(item => item.line < 0 ? int.MaxValue : item.line)
            .FirstOrDefault();
        if (selected == null)
        {
            selected = new Candidate
            {
                feature = BossLyricFeature.GenericLine,
                focus = FirstNonEmpty(featureLines),
                line = FirstNonEmptyIndex(featureLines),
                score = 10f, reason = "no stronger reaction trigger"
            };
        }

        result.primaryFeature = selected.feature;
        result.standoutText = selected.focus;
        result.primaryLineIndex = selected.line;
        result.primaryConfidence = Clamp01(selected.score / 100f);
        result.debugReason = selected.reason;
        if (selected.feature == BossLyricFeature.WeirdNumber ||
            selected.feature == BossLyricFeature.WeirdToken ||
            selected.feature == BossLyricFeature.LowEffort ||
            selected.feature == BossLyricFeature.Nonsense ||
            selected.feature == BossLyricFeature.UnexpectedTurn ||
            selected.feature == BossLyricFeature.ForcedRhyme ||
            selected.feature == BossLyricFeature.Abstract)
            result.weirdestLineIndex = selected.line;

        foreach (var candidate in candidates.OrderByDescending(item => item.score))
        {
            if (candidate.feature == result.primaryFeature ||
                result.secondaryFeatures.Contains(candidate.feature)) continue;
            result.secondaryFeatures.Add(candidate.feature);
            if (result.secondaryFeatures.Count >= 4) break;
        }
        result.bestLineIndex = focusLineIndex >= 0
            ? focusLineIndex : BestLineIndex(lines, result.weirdestLineIndex);
        return result;
    }

    public static BossReactionRequest SelectReaction(BossLyricsAnalysis analysis,
        bool english)
    {
        return BossReactionPool.Select(analysis, english);
    }

    private static void DetectWeirdTokens(string[] lines,
        Dictionary<string, int> counts, BossLyricsAnalysis result,
        List<Candidate> candidates)
    {
        for (var line = 0; line < lines.Length; line++)
        {
            foreach (Match match in NumericToken.Matches(lines[line]))
            {
                var token = match.Value;
                AddUnique(result.weirdTokens, token);
                var standalone = lines[line].Trim() == token;
                var repeated = CountTextOccurrences(lines, token);
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.WeirdNumber,
                    focus = token, line = line,
                    score = 106f + repeated * 5f + (standalone ? 18f : 0f),
                    reason = standalone
                        ? $"standalone numeric line + repeated {repeated} times"
                        : $"numeric token repeated {repeated} times"
                });
                result.nonsenseScore = Math.Max(result.nonsenseScore,
                    standalone ? .86f : .50f + repeated * .10f);
            }

            var trimmed = lines[line].Trim();
            if (trimmed.Length > 0 && SymbolOnly.IsMatch(trimmed))
            {
                AddUnique(result.weirdTokens, trimmed);
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.WeirdToken,
                    focus = trimmed, line = line, score = 114f,
                    reason = "line contains symbols only"
                });
                result.nonsenseScore = Math.Max(result.nonsenseScore, .92f);
            }

            foreach (Match match in LatinToken.Matches(lines[line]))
            {
                var token = match.Value;
                // The short-token regex sees the suffix in "you'll" as a
                // separate "ll" match. Do not mistake a valid English
                // contraction for repeated-letter placeholder input.
                if (IsEnglishContractionSuffix(lines[line], match)) continue;
                // Short repeated-letter input such as "uu", "aaa" or
                // "xxxx" is almost always a placeholder/key mash. In an
                // English guided line the authored fragment used to inherit
                // enough length from the supplied sentence starter to be
                // praised as a StrongLine.
                if (LooksLikeRepeatedLetterPlaceholder(token))
                {
                    AddUnique(result.weirdTokens, token);
                    candidates.Add(new Candidate
                    {
                        feature = BossLyricFeature.WeirdToken,
                        focus = token, line = line, score = 112f,
                        reason = "repeated-letter placeholder token"
                    });
                    result.nonsenseScore = Math.Max(result.nonsenseScore, .88f);
                    continue;
                }
                if (AllowedShortEnglish.Contains(token)) continue;
                if (!ContainsCjk(lines[line]) && token.Length > 1) continue;
                AddUnique(result.weirdTokens, token);
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.RandomEnglish,
                    focus = token, line = line, score = 92f,
                    reason = "short unexplained Latin token inside a CJK line"
                });
            }
        }
    }

    private static void DetectEffortAndRepetition(string[] lines,
        Dictionary<string, int> counts, BossLyricsAnalysis result,
        List<Candidate> candidates)
    {
        var normalizedLines = lines.Where(line => line.Length > 0).ToArray();
        var identical = normalizedLines.Length > 1 &&
                        normalizedLines.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;
        var shortLines = lines.Count(line => VisibleLength(line) > 0 &&
                                            VisibleLength(line) <= 2);
        var repeated = counts.Where(pair => pair.Key.Length > 1 ||
                lines.Any(line => line.Trim().Equals(pair.Key,
                    StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(pair => pair.Value)
            .ThenByDescending(pair => pair.Key.Length).FirstOrDefault();
        var totalTokens = Math.Max(1, counts.Values.Sum());
        result.repetitionScore = Clamp01(Math.Max(
            repeated.Value / (float)totalTokens,
            identical ? 1f : 0f));

        if (identical || normalizedLines.Length > 0 &&
            shortLines == normalizedLines.Length)
        {
            var focus = identical ? normalizedLines[0] :
                lines.FirstOrDefault(line => VisibleLength(line) <= 2) ?? "";
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.LowEffort,
                focus = focus, line = Array.FindIndex(lines, item => item == focus),
                score = 103f + (identical ? 8f : 0f),
                reason = identical ? "all analyzed lines are identical" :
                    $"{shortLines} analyzed lines contain two or fewer characters"
            });
            result.nonsenseScore = Math.Max(result.nonsenseScore,
                identical ? .90f : .76f);
        }
        if (repeated.Value >= 3 && repeated.Key.Length > 0)
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.RepeatedWord,
                focus = repeated.Key, line = FirstLineContaining(lines, repeated.Key),
                score = 80f + repeated.Value * 4f,
                reason = $"token repeated {repeated.Value} times"
            });
    }

    private static void DetectUnexpectedTurns(string[] lines, string theme,
        BossLyricsAnalysis result, List<Candidate> candidates)
    {
        var found = new List<string>();
        var foundLine = -1;
        for (var line = 0; line < lines.Length; line++)
        for (var index = 0; index < UnexpectedTerms.Length; index++)
            if (lines[line].IndexOf(UnexpectedTerms[index],
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (!found.Contains(UnexpectedTerms[index]))
                    found.Add(UnexpectedTerms[index]);
                if (foundLine < 0) foundLine = line;
            }
        if (found.Count == 0) return;
        var focus = string.Join(" / ", found.ToArray());
        var forcedRhyme = result.rhymeScore >= .60f &&
                          UnexpectedTermSharesEnding(lines, foundLine);
        candidates.Add(new Candidate
        {
            feature = forcedRhyme
                ? BossLyricFeature.ForcedRhyme
                : BossLyricFeature.UnexpectedTurn,
            focus = focus, line = foundLine,
            score = (forcedRhyme ? 108f : 98f) + Math.Min(8f, found.Count * 3f),
            reason = forcedRhyme
                ? "off-brief object appears to have been pulled in for its ending"
                : "concrete off-brief object creates an abrupt turn"
        });
        result.topicMismatchScore = Math.Max(result.topicMismatchScore, .72f);
    }

    private static void DetectLineQuality(string[] lines,
        BossLyricsAnalysis result, List<Candidate> candidates)
    {
        for (var index = 0; index < lines.Length; index++)
        {
            var length = VisibleLength(lines[index]);
            if (length == 0) continue;
            if (length <= 2)
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.VeryShortLine,
                    focus = lines[index], line = index, score = 76f,
                    reason = "very short line"
                });
            else if (length >= 30)
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.VeryLongLine,
                    focus = Shorten(lines[index], 28), line = index, score = 89f,
                    reason = "very long line"
                });
            else if (length >= 8)
                candidates.Add(new Candidate
                {
                    feature = BossLyricFeature.StrongLine,
                    focus = Shorten(lines[index], 30), line = index,
                    score = 46f + Math.Min(10f, length * .25f),
                    reason = "specific complete line"
                });
        }
    }

    private static void DetectStyleSignals(string[] lines,
        BossLyricsAnalysis result, List<Candidate> candidates, int focusLineIndex)
    {
        var cliche = FirstPhraseMatch(lines, ClichePhrases, out var clicheLine);
        if (cliche.Length > 0)
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.Cliche,
                focus = cliche, line = clicheLine,
                score = focusLineIndex >= 0 ? 62f : 73f,
                reason = "recognizable motivational lyric cliche"
            });

        var grandiose = FirstPhraseMatch(lines, GrandiosePhrases,
            out var grandioseLine);
        if (grandiose.Length > 0)
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.Grandiose,
                focus = Shorten(lines[grandioseLine], 30), line = grandioseLine,
                score = 78f,
                reason = "deliberately oversized boast"
            });

        var abstractPhrase = FirstPhraseMatch(lines, AbstractPhrases,
            out var abstractLine);
        if (abstractPhrase.Length > 0)
        {
            var abstractMatches = AbstractPhrases.Count(phrase =>
                lines[abstractLine].IndexOf(phrase,
                    StringComparison.OrdinalIgnoreCase) >= 0);
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.Abstract,
                focus = Shorten(lines[abstractLine], 30), line = abstractLine,
                score = 68f + Math.Min(8f, abstractMatches * 3f),
                reason = "dense abstract imagery needs a meaning check"
            });
            result.nonsenseScore = Math.Max(result.nonsenseScore,
                .30f + abstractMatches * .12f);
        }
    }

    private static void DetectRhyme(string[] lines, BossLyricsAnalysis result,
        List<Candidate> candidates, int focusLineIndex)
    {
        var completed = lines.Count(line => !string.IsNullOrWhiteSpace(line));
        if (focusLineIndex < 0 && completed == 4 && result.rhymeScore <= .10f)
        {
            candidates.Add(new Candidate
            {
                feature = BossLyricFeature.NoRhyme,
                focus = string.Join(" / ", lines.Select(ExtractEnding)
                    .Where(item => item.Length > 0).Take(4).ToArray()),
                line = BestLineIndex(lines, -1), score = 63f,
                reason = "four completed lines share no detectable ending"
            });
            return;
        }
        if (focusLineIndex >= 0) return;
        if (result.rhymeScore < .60f) return;
        var endings = StrongRhymeFocusTerms(lines);
        if (endings.Count < 2) return;
        candidates.Add(new Candidate
        {
            feature = BossLyricFeature.StrongRhyme,
            focus = string.Join(" / ", endings.Take(4).ToArray()),
            line = focusLineIndex >= 0 ? focusLineIndex : 0,
            score = 66f + result.rhymeScore * 10f,
            reason = "multiple concrete endings form a strong rhyme chain"
        });
    }

    private static void DetectStrongVerse(string[] lines,
        BossLyricsAnalysis result, List<Candidate> candidates,
        int focusLineIndex)
    {
        if (focusLineIndex >= 0 || lines.Any(string.IsNullOrWhiteSpace)) return;
        var averageLength = lines.Average(VisibleLength);
        if (averageLength < 6f || averageLength > 30f ||
            result.rhymeScore < .35f || result.topicMismatchScore >= .68f) return;
        candidates.Add(new Candidate
        {
            feature = BossLyricFeature.StrongVerse,
            focus = Shorten(lines[BestLineIndex(lines, -1)], 30),
            line = BestLineIndex(lines, -1), score = 59f,
            reason = "four complete, focused lines have a usable rhyme shape"
        });
    }

    private static bool UnexpectedTermSharesEnding(string[] lines,
        int unexpectedLine)
    {
        if (unexpectedLine < 0 || unexpectedLine >= lines.Length) return false;
        var ending = ExtractEnding(lines[unexpectedLine]);
        if (ending.Length == 0) return false;
        for (var index = 0; index < lines.Length; index++)
        {
            if (index == unexpectedLine) continue;
            var other = ExtractEnding(lines[index]);
            if (other.Length > 0 && (SuffixMatch(ending, other) ||
                char.ToLowerInvariant(ending[ending.Length - 1]) ==
                char.ToLowerInvariant(other[other.Length - 1]))) return true;
        }
        return false;
    }

    private static string FirstPhraseMatch(string[] lines, string[] phrases,
        out int lineIndex)
    {
        for (var line = 0; line < lines.Length; line++)
        for (var phrase = 0; phrase < phrases.Length; phrase++)
            if (lines[line].IndexOf(phrases[phrase],
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                lineIndex = line;
                return phrases[phrase];
            }
        lineIndex = -1;
        return "";
    }

    private static string[] NormalizeLines(string[] source)
    {
        var result = new string[4];
        for (var index = 0; index < result.Length; index++)
            result[index] = source != null && index < source.Length
                ? (source[index] ?? "").Trim() : "";
        return result;
    }

    private static string[] FocusedLines(string[] source, int focusLineIndex)
    {
        var result = new string[source.Length];
        for (var index = 0; index < result.Length; index++) result[index] = "";
        result[focusLineIndex] = source[focusLineIndex];
        return result;
    }

    private static Dictionary<string, int> CountTokens(string[] lines)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        foreach (Match match in TokenRegex.Matches(line))
        {
            var token = match.Value.ToLowerInvariant();
            if (ContainsCjk(token) && token.Length > 1)
            {
                for (var index = 0; index < token.Length; index++)
                    Increment(counts, token[index].ToString());
            }
            Increment(counts, token);
        }
        return counts;
    }

    private static void Increment(Dictionary<string, int> counts, string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        counts[token] = counts.TryGetValue(token, out var count) ? count + 1 : 1;
    }

    private static float EstimateRhyme(string[] lines)
    {
        var endings = lines.Select(ExtractEnding).Where(value => value.Length > 0)
            .ToArray();
        var finalSoundGroup = endings.GroupBy(value =>
                value[value.Length - 1].ToString(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Count()).DefaultIfEmpty(0).Max();
        if (finalSoundGroup >= 3) return 1f;
        if (finalSoundGroup == 2) return .67f;
        var hits = 0;
        var pairs = 0;
        for (var index = 1; index < lines.Length; index++)
        {
            var left = ExtractEnding(lines[index - 1]);
            var right = ExtractEnding(lines[index]);
            if (left.Length == 0 || right.Length == 0) continue;
            pairs++;
            if (SuffixMatch(left, right)) hits++;
        }
        return pairs == 0 ? 0f : hits / (float)pairs;
    }

    private static List<string> StrongRhymeFocusTerms(string[] lines)
    {
        var raw = lines.Select(ExtractEnding).Where(value => value.Length > 0)
            .ToArray();
        var largestGroup = raw.GroupBy(value => value[value.Length - 1].ToString(),
                StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count()).FirstOrDefault();
        if (largestGroup != null && largestGroup.Count() >= 2)
            return largestGroup.Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4).ToList();
        return raw.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();
    }

    private static string LastToken(string line)
    {
        var tokens = TokenRegex.Matches(line ?? "");
        return tokens.Count == 0 ? "" : tokens[tokens.Count - 1].Value;
    }

    private static int CountTextOccurrences(string[] lines, string token)
    {
        var count = 0;
        for (var line = 0; line < lines.Length; line++)
        {
            var start = 0;
            while (start < lines[line].Length)
            {
                var found = lines[line].IndexOf(token, start,
                    StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                count++;
                start = found + Math.Max(1, token.Length);
            }
        }
        return Math.Max(1, count);
    }

    private static string ExtractEnding(string line)
    {
        var token = LastToken(line);
        if (token.Length == 0) return "";
        if (ContainsCjk(token)) return token.Length <= 2
            ? token : token.Substring(token.Length - 2);
        return token.Length <= 5 ? token : token.Substring(token.Length - 5);
    }

    private static bool SuffixMatch(string left, string right)
    {
        if (left.Equals(right, StringComparison.OrdinalIgnoreCase)) return true;
        var length = Math.Min(2, Math.Min(left.Length, right.Length));
        return length > 0 && left.EndsWith(right.Substring(right.Length - length),
            StringComparison.OrdinalIgnoreCase);
    }

    private static float EstimateTopicMismatch(string[] lines, string theme)
    {
        if (!ThemeTerms.TryGetValue(theme ?? "", out var terms)) return 0f;
        var joined = string.Join(" ", lines);
        var matches = terms.Count(term => joined.IndexOf(term,
            StringComparison.OrdinalIgnoreCase) >= 0);
        return Clamp01(1f - matches / 2f);
    }

    private static int BestOffTopicLineIndex(string[] lines, string theme)
    {
        if (!ThemeTerms.TryGetValue(theme ?? "", out var terms)) return 0;
        for (var line = lines.Length - 1; line >= 0; line--)
            if (lines[line].Length > 0 && !terms.Any(term => lines[line].IndexOf(term,
                    StringComparison.OrdinalIgnoreCase) >= 0)) return line;
        return FirstNonEmptyIndex(lines);
    }

    private static string BestOffTopicLine(string[] lines, string theme)
    {
        var index = BestOffTopicLineIndex(lines, theme);
        return index >= 0 && index < lines.Length ? Shorten(lines[index], 30) : "";
    }

    private static int BestLineIndex(string[] lines, int excluded)
    {
        var best = -1;
        var bestLength = -1;
        for (var index = 0; index < lines.Length; index++)
        {
            if (index == excluded) continue;
            var length = VisibleLength(lines[index]);
            if (length <= bestLength) continue;
            bestLength = length;
            best = index;
        }
        return best;
    }

    private static int FirstLineContaining(string[] lines, string token)
    {
        for (var index = 0; index < lines.Length; index++)
            if (lines[index].IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                return index;
        return -1;
    }

    private static string FirstNonEmpty(string[] lines)
    {
        var index = FirstNonEmptyIndex(lines);
        return index >= 0 ? Shorten(lines[index], 30) : "这四句";
    }

    private static int FirstNonEmptyIndex(string[] lines)
    {
        for (var index = 0; index < lines.Length; index++)
            if (!string.IsNullOrWhiteSpace(lines[index])) return index;
        return -1;
    }

    private static int VisibleLength(string value)
    {
        return TokenRegex.Matches(value ?? "").Cast<Match>()
            .Sum(match => match.Value.Length);
    }

    private static bool ContainsCjk(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        for (var index = 0; index < value.Length; index++)
            if (value[index] >= 0x3400 && value[index] <= 0x9FFF) return true;
        return false;
    }

    private static bool LooksLikeRepeatedLetterPlaceholder(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length < 2) return false;
        var first = char.ToLowerInvariant(token[0]);
        for (var index = 1; index < token.Length; index++)
            if (!char.IsLetter(token[index]) ||
                char.ToLowerInvariant(token[index]) != first)
                return false;
        return char.IsLetter(token[0]);
    }

    private static bool IsEnglishContractionSuffix(string source, Match match)
    {
        if (string.IsNullOrEmpty(source) || match == null || match.Index < 2)
            return false;
        var separator = source[match.Index - 1];
        if (separator != '\'' && separator != '\u2019') return false;
        if (!char.IsLetter(source[match.Index - 2])) return false;
        return EnglishContractionSuffixes.Contains(match.Value);
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (!values.Any(item => item.Equals(value,
            StringComparison.OrdinalIgnoreCase))) values.Add(value);
    }

    private static string Shorten(string value, int max)
    {
        value = (value ?? "").Trim();
        return value.Length <= max ? value : value.Substring(0, max) + "…";
    }

    private static float Clamp01(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }
}
