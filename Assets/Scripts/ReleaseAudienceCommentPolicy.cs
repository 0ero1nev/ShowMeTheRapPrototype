using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Deterministic acceptance rules for locally generated release comments.
/// The model is allowed to write the joke, but it is not allowed to invent
/// story facts, merge several lyric lines, or leave a specialist's lane.
/// </summary>
public static class ReleaseAudienceCommentPolicy
{
    public static bool ClaimsNoVocal(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.ToLowerInvariant();
        foreach (var phrase in new[] { "没有人声", "没人声", "无人声", "人声都没有", "人声没来",
            "没录人声", "麦没开", "没开麦", "没听见你", "空拍", "no vocal", "zero vocal",
            "without vocals", "no voice", "empty beat", "forgot to record", "mic wasn't on",
            "was there supposed to be a vocal" })
            if (text.Contains(phrase)) return true;
        return false;
    }

    public static bool IsLikelyEnglishOnly(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var latinLetters = 0;
        var cjkCharacters = 0;
        foreach (var character in value)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z')
                latinLetters++;
            else if (character >= 0x3400 && character <= 0x9fff)
                cjkCharacters++;
        }
        // Numeric/emoji reactions such as "808????" and "😭😭😭" are
        // language-neutral. Three Latin letters are enough to catch short
        // accidental English posts such as "BRO".
        return cjkCharacters == 0 && latinLetters >= 3;
    }

    private static readonly string[] ChineseReportTerms =
    {
        "/100", "测试", "检测", "证据", "命中", "分析结果", "评分为", "BPM"
    };

    private static readonly string[] EnglishReportTerms =
    {
        "/100", " bpm", "score", "tested", "detected", "analysis result",
        "evidence shows"
    };

    // These are concrete people, places, and events that small local models
    // commonly invent while trying to turn four lyric lines into a story.
    // They remain valid when the term actually exists in the lyric evidence.
    private static readonly string[] ChineseGroundedNarrativeTerms =
    {
        "后台", "爷爷", "奶奶", "爸爸", "妈妈", "父亲", "母亲", "老婆",
        "老公", "妻子", "丈夫", "孩子", "儿子", "女儿", "婚礼", "葬礼",
        "医院", "警察", "监狱", "怀孕", "自杀", "车祸", "老师", "学校"
    };

    private static readonly string[] EnglishGroundedNarrativeTerms =
    {
        "backstage", "grandfather", "grandmother", "grandpa", "grandma",
        "father", "mother", "wife", "husband", "daughter", "son", "child",
        "wedding", "funeral", "hospital", "police", "prison", "pregnant",
        "suicide", "car crash", "teacher", "school"
    };

    private static readonly string[] ChineseLyricTerms =
    {
        "歌词", "唱词", "韵脚", "押韵", "句尾", "句子", "字词", "一行",
        "两行", "Punchline", "Bar"
    };

    private static readonly string[] EnglishLyricTerms =
    {
        "lyric", "bar", "rhyme", "wordplay", "line ending", "punchline"
    };

    private static readonly string[] ChineseFlowTerms =
    {
        "Flow", "flow", "Pocket", "pocket", "卡拍", "拍内", "落点", "唱法",
        "演唱", "人声", "咬字", "重音", "节奏感", "抢拍", "拖拍"
    };

    private static readonly string[] EnglishFlowTerms =
    {
        "flow", "pocket", "delivery", "vocal", "cadence", "timing", "enunciation"
    };

    private static readonly string[] ChineseBeatTerms =
    {
        "Beat", "beat", "鼓", "Kick", "kick", "Snare", "snare", "Hi-Hat",
        "hi-hat", "808", "低频", "鼓点", "底鼓", "军鼓", "空间"
    };

    private static readonly string[] EnglishBeatTerms =
    {
        "beat", "drum", "kick", "snare", "hi-hat", "808", "low end", "bass",
        "production", "space"
    };

    private static readonly string[] ChineseMelodyTerms =
    {
        "旋律", "和弦", "音高", "调式", "Hook", "hook", "副歌"
    };

    private static readonly string[] EnglishMelodyTerms =
    {
        "melody", "chord", "pitch", "key change", "hook", "chorus"
    };

    private static readonly HashSet<string> ChineseReferenceStopTerms =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "我们", "你们", "他们", "这个", "那个", "这里", "那里", "还是",
            "就是", "已经", "没有", "一个", "因为", "不过", "然后", "所以",
            "可是", "但是", "继续", "必须", "真的", "感觉", "现在", "前面",
            "后面", "故事", "歌词", "名字"
        };

    private static readonly HashSet<string> EnglishReferenceStopTerms =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "about", "after", "again", "before", "could", "every", "from",
            "have", "still", "their", "there", "these", "they", "this",
            "those", "through", "were", "with", "would", "your"
        };

    public static bool IsAcceptable(string author, string comment,
        bool englishMode, bool lyricEvidenceAllowed, string lyricEvidence,
        bool producerBeatRelease)
    {
        if (!HasNaturalShape(comment, englishMode))
            return false;

        var safeEvidence = lyricEvidence ?? string.Empty;
        if (ContainsUngroundedNarrative(comment, safeEvidence, englishMode))
            return false;

        // BASEMENT CHROME is the name of the supplied FEAT beat, not proof
        // that the player's verse is about a literal basement. Small local
        // models otherwise borrow the previous Street Story setting from the
        // game context and turn it into a fabricated lyric reaction.
        if (producerBeatRelease &&
            Contains(comment, englishMode ? "basement" : "地下室", true) &&
            !Contains(safeEvidence,
                englishMode ? "basement" : "地下室", true))
            return false;

        if (lyricEvidenceAllowed && ReferencesSeveralLyricLines(
                comment, safeEvidence, englishMode))
            return false;

        return SpecialistStaysInLane(author, comment, englishMode,
            lyricEvidenceAllowed, producerBeatRelease);
    }

    private static bool HasNaturalShape(string comment, bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(comment) ||
            comment.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            return false;

        var trimmed = comment.Trim();
        var maximumLength = englishMode ? 110 : 80;
        if (trimmed.Length < 2 || trimmed.Length > maximumLength)
            return false;
        if (CountSentenceGroups(trimmed) > 1)
            return false;

        var commaCount = CountCharacters(trimmed,
            englishMode ? new[] { ',', ';' } : new[] { '，', '；', ',', ';' });
        if (commaCount > 3)
            return false;

        return !ContainsAny(trimmed,
            englishMode ? EnglishReportTerms : ChineseReportTerms,
            true);
    }

    private static bool ContainsUngroundedNarrative(string comment,
        string evidence, bool englishMode)
    {
        var terms = englishMode
            ? EnglishGroundedNarrativeTerms
            : ChineseGroundedNarrativeTerms;
        foreach (var term in terms)
        {
            if (Contains(comment, term, true) &&
                !Contains(evidence, term, true))
                return true;
        }
        return false;
    }

    private static bool SpecialistStaysInLane(string author, string comment,
        bool englishMode, bool lyricEvidenceAllowed, bool producerBeatRelease)
    {
        if (string.Equals(author, "@barcounter_16",
                StringComparison.OrdinalIgnoreCase))
        {
            return lyricEvidenceAllowed &&
                   ContainsAny(comment,
                       englishMode ? EnglishLyricTerms : ChineseLyricTerms,
                       true) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishBeatTerms : ChineseBeatTerms,
                       true) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishMelodyTerms : ChineseMelodyTerms,
                       true);
        }

        if (string.Equals(author, "@pocketwatcher",
                StringComparison.OrdinalIgnoreCase))
        {
            return ContainsAny(comment,
                       englishMode ? EnglishFlowTerms : ChineseFlowTerms,
                       true) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishLyricTerms : ChineseLyricTerms,
                       true) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishMelodyTerms : ChineseMelodyTerms,
                       true);
        }

        if (string.Equals(author, "@808archive",
                StringComparison.OrdinalIgnoreCase))
        {
            var mentionsBeat = ContainsAny(comment,
                englishMode ? EnglishBeatTerms : ChineseBeatTerms, true);
            var mentionsAllowedVocal = producerBeatRelease &&
                                      ContainsAny(comment,
                                          englishMode
                                              ? EnglishFlowTerms
                                              : ChineseFlowTerms,
                                          true);
            return (mentionsBeat || mentionsAllowedVocal) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishLyricTerms : ChineseLyricTerms,
                       true) &&
                   !ContainsAny(comment,
                       englishMode ? EnglishMelodyTerms : ChineseMelodyTerms,
                       true);
        }

        return true;
    }

    private static bool ReferencesSeveralLyricLines(string comment,
        string evidence, bool englishMode)
    {
        var lines = evidence.Split(
            new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            return false;

        var referencedLines = 0;
        foreach (var line in lines)
        {
            var referenced = englishMode
                ? ReferencesEnglishLine(comment, line)
                : ReferencesChineseLine(comment, line);
            if (!referenced)
                continue;
            referencedLines++;
            if (referencedLines > 1)
                return true;
        }
        return false;
    }

    private static bool ReferencesChineseLine(string comment, string line)
    {
        var normalizedComment = NormalizeLettersAndDigits(comment);
        var normalizedLine = NormalizeLettersAndDigits(line);
        for (var length = Math.Min(6, normalizedLine.Length);
             length >= 2; length--)
        {
            for (var start = 0; start + length <= normalizedLine.Length; start++)
            {
                var candidate = normalizedLine.Substring(start, length);
                if (length == 2 && ChineseReferenceStopTerms.Contains(candidate))
                    continue;
                if (normalizedComment.IndexOf(candidate,
                        StringComparison.Ordinal) >= 0)
                    return true;
            }
        }
        return false;
    }

    private static bool ReferencesEnglishLine(string comment, string line)
    {
        var commentWords = EnglishWords(comment);
        foreach (var word in EnglishWords(line))
        {
            if (word.Length < 4 || EnglishReferenceStopTerms.Contains(word))
                continue;
            if (commentWords.Contains(word))
                return true;
        }
        return false;
    }

    private static HashSet<string> EnglishWords(string value)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        foreach (var character in value ?? string.Empty)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z')
            {
                builder.Append(char.ToLowerInvariant(character));
                continue;
            }
            if (builder.Length > 0)
            {
                words.Add(builder.ToString());
                builder.Length = 0;
            }
        }
        if (builder.Length > 0)
            words.Add(builder.ToString());
        return words;
    }

    private static string NormalizeLettersAndDigits(string value)
    {
        var builder = new StringBuilder();
        foreach (var character in value ?? string.Empty)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private static int CountSentenceGroups(string value)
    {
        var count = 0;
        var insideTerminator = false;
        foreach (var character in value)
        {
            var terminator = character == '.' || character == '!' ||
                             character == '?' || character == '。' ||
                             character == '！' || character == '？';
            if (terminator && !insideTerminator)
                count++;
            insideTerminator = terminator;
        }
        return count;
    }

    private static int CountCharacters(string value, char[] targets)
    {
        var count = 0;
        foreach (var character in value)
            if (Array.IndexOf(targets, character) >= 0)
                count++;
        return count;
    }

    private static bool ContainsAny(string value, string[] terms,
        bool ignoreCase)
    {
        foreach (var term in terms)
            if (Contains(value, term, ignoreCase))
                return true;
        return false;
    }

    private static bool Contains(string value, string term, bool ignoreCase)
    {
        return (value ?? string.Empty).IndexOf(term,
            ignoreCase ? StringComparison.OrdinalIgnoreCase :
                StringComparison.Ordinal) >= 0;
    }
}
