using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

public enum ReleaseAudienceCommentPurpose
{
    HaterShort,
    LyricReaction,
    Meme,
    LoyalFan,
    BeatReaction,
    VocalReaction,
    EmotionalReaction,
    PreviousSongComparison,
    HookReaction,
    MixReaction,
    WeirdSoundReaction,
    RandomNonSequitur,
    LyricInterpretation,
    SelfProjection,
    MemorableMoment,
    CommunityInteraction,
    ProductionInsight
}

public enum ReleaseAudienceLengthBand
{
    Short,
    Medium,
    Long,
    // Appended to preserve the serialized values of the existing bands.
    Micro
}

/// <summary>
/// Deterministic acceptance rules for locally generated release comments.
/// The model is allowed to write the joke, but it is not allowed to invent
/// story facts, merge several lyric lines, or leave a specialist's lane.
/// </summary>
public static class ReleaseAudienceCommentPolicy
{
    public static bool LooksLikeObviousMetaphor(string comment,
        bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        if (englishMode)
        {
            var lower = comment.ToLowerInvariant();
            return lower.Contains(" like a ") ||
                   lower.Contains(" like an ") ||
                   lower.Contains(" as if ") ||
                   lower.Contains(" sounds like ") ||
                   lower.Contains(" feels like ") ||
                   lower.Contains("trying to get through the same door") ||
                   lower.Contains("moved everyone else's chair") ||
                   lower.Contains("moved into my head") ||
                   lower.Contains("missing the same train") ||
                   lower.Contains("knocking on a door") ||
                   lower.Contains("opened the door");
        }
        return comment.Contains("像一") || comment.Contains("像个") ||
               comment.Contains("像是") || comment.Contains("好像") ||
               comment.Contains("仿佛") || comment.Contains("如同") ||
               comment.Contains("站C位") || comment.Contains("抢同一扇门") ||
               comment.Contains("没交房租") || comment.Contains("同一班车") ||
               comment.Contains("推开门") || comment.Contains("敲一扇") ||
               comment.Contains("松了一口气") ||
               comment.Contains("挪了") && comment.Contains("椅子");
    }

    public static bool HasRepeatedStancePrefix(string comment,
        bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        if (englishMode)
        {
            var lower = comment.ToLowerInvariant();
            var replayMarkers = CountOccurrences(lower, "second listen") +
                                CountOccurrences(lower, "on replay") +
                                CountOccurrences(lower, "played it again") +
                                CountOccurrences(lower, "listen again");
            return replayMarkers > 1 ||
                   CountOccurrences(lower, "feels like") > 1 ||
                   CountOccurrences(lower, "is it just me") > 1 ||
                   CountOccurrences(lower, "i think") > 1 ||
                   CountOccurrences(lower, "wait") > 1;
        }
        var replay = CountOccurrences(comment, "第二遍") +
                     CountOccurrences(comment, "回去再听") +
                     CountOccurrences(comment, "倒回去") +
                     CountOccurrences(comment, "又放了一遍") +
                     CountOccurrences(comment, "再听一次");
        return replay > 1 || CountOccurrences(comment, "是不是") > 1 ||
               CountOccurrences(comment, "我反而") > 1 ||
               CountOccurrences(comment, "我觉得") > 1 ||
               CountOccurrences(comment, "感觉") > 1 ||
               CountOccurrences(comment, "等下") > 1;
    }

    private static int CountOccurrences(string value, string marker)
    {
        var count = 0;
        var start = 0;
        while (start < value.Length)
        {
            var index = value.IndexOf(marker, start,
                StringComparison.OrdinalIgnoreCase);
            if (index < 0) break;
            count++;
            start = index + marker.Length;
        }
        return count;
    }

    private static readonly string[] ChineseSystemTerms =
    {
        "任务", "简报", "必须词", "关键词", "要求词", "主题匹配",
        "命中率", "命中", "评分", "分数", "提示词", "系统判断",
        "后台判断", "目标要求", "游戏", "玩家", "NPC", "系统要求",
        "创作委托", "关卡", "作业"
    };

    private static readonly string[] EnglishSystemPhrases =
    {
        "required phrase", "theme match", "system judgment",
        "system analysis", "prompt instruction"
    };

    private static readonly HashSet<string> EnglishSystemWords =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "task", "tasks", "brief", "briefs", "keyword", "keywords",
            "score", "scores", "requirement", "requirements", "required",
            "prompt", "prompts", "objective", "objectives", "game", "player",
            "npc", "system", "assignment", "assignments", "mission", "missions",
            "quest", "quests"
        };

    private static readonly string[] EnglishFanPurposeTerms =
    {
        "still here", "support", "defend", "day one", "we move",
        "not that bad", "yall hating", "you all hating"
    };

    private static readonly string[] ChineseFanPurposeTerms =
    {
        "还在", "支持", "护", "老粉", "没那么差", "继续走", "你们在黑"
    };

    private static readonly string[] EnglishEmotionPurposeTerms =
    {
        "felt", "feel", "hurt", "sad", "cry", "heart", "chills", "pain"
    };

    private static readonly string[] ChineseEmotionPurposeTerms =
    {
        "疼", "难受", "想哭", "心里", "破防", "听哭", "有感觉", "扎心"
    };

    private static readonly string[] EnglishPreviousPurposeTerms =
    {
        "last song", "last one", "previous", "before", "this time"
    };

    private static readonly string[] ChinesePreviousPurposeTerms =
    {
        "上一首", "上次", "以前", "这次"
    };

    public static bool ContainsSystemLanguage(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        if (ContainsAny(comment, ChineseSystemTerms, true) ||
            ContainsAny(comment, EnglishSystemPhrases, true))
            return true;
        var words = EnglishWords(comment);
        foreach (var word in EnglishSystemWords)
            if (words.Contains(word)) return true;
        return false;
    }

    public static bool FitsLengthBand(string comment,
        ReleaseAudienceLengthBand band, bool englishMode)
    {
        var length = AudienceUnitCount(comment, englishMode);
        if (englishMode)
        {
            switch (band)
            {
                case ReleaseAudienceLengthBand.Micro:
                    return length >= 1 && length <= 4;
                case ReleaseAudienceLengthBand.Short:
                    return length >= 3 && length <= 9;
                case ReleaseAudienceLengthBand.Medium:
                    return length >= 7 && length <= 16;
                default:
                    return length >= 12 && length <= 28;
            }
        }
        switch (band)
        {
            case ReleaseAudienceLengthBand.Micro:
                return length >= 1 && length <= 4;
            case ReleaseAudienceLengthBand.Short:
                return length >= 2 && length <= 7;
            case ReleaseAudienceLengthBand.Medium:
                return length >= 8 && length <= 15;
            default:
                return length >= 16 && length <= 30;
        }
    }

    public static bool LooksLikeMeaninglessEnglishNounNumber(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment) || comment.Contains(":"))
            return false;
        var words = Regex.Matches(comment.Trim(), @"[A-Za-z]+|\d+");
        return words.Count == 2 &&
               Regex.IsMatch(words[0].Value, @"^[A-Za-z]+$") &&
               Regex.IsMatch(words[1].Value, @"^\d+$");
    }

    public static bool UsesOnlyTrustedTimestamp(string comment,
        string trustedTimestamp)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var matches = Regex.Matches(comment, @"\b\d{1,2}:\d{2}\b");
        if (matches.Count == 0) return true;
        if (string.IsNullOrWhiteSpace(trustedTimestamp)) return false;
        foreach (Match match in matches)
            if (!string.Equals(match.Value, trustedTimestamp.Trim(),
                    StringComparison.Ordinal))
                return false;
        return true;
    }

    public static int EnglishSlangCount(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return 0;
        var count = 0;
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ngl", "tho", "fr", "nah", "bro", "yall", "kinda", "lowkey",
            "idk", "rn"
        };
        foreach (Match word in Regex.Matches(comment, @"[A-Za-z]+"))
            if (allowed.Contains(word.Value)) count++;
        return count;
    }

    public static int EmojiCount(string comment)
    {
        if (string.IsNullOrEmpty(comment)) return 0;
        var count = 0;
        foreach (var emoji in new[] { "😭", "🔥", "💀", "😵‍💫" })
            count += CountOccurrences(comment, emoji);
        return count;
    }

    public static bool IsHighGenericnessEnglish(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return true;
        var normalized = Regex.Replace(comment.ToLowerInvariant(),
            @"[^a-z]+", " ").Trim();
        switch (normalized)
        {
            case "i like this":
            case "i like this one":
            case "interesting":
            case "not really for me":
            case "yeah not for me":
            case "this is good":
            case "this is pretty good":
            case "pretty good":
            case "hook stayed with me":
            case "nice song":
            case "good track":
            case "good song":
            case "nice track":
            case "i enjoyed this":
            case "i enjoyed this one":
            case "this is interesting":
                return true;
            default:
                return Regex.IsMatch(normalized,
                    @"^(i think )?(this|it)( is|s)? (really )?(good|nice|interesting)$");
        }
    }

    public static bool IsPurposeCompatible(ReleaseAudienceCommentPurpose purpose,
        string comment, bool englishMode, bool lyricEvidenceAllowed,
        string lyricEvidence)
    {
        if (string.IsNullOrWhiteSpace(comment) || ContainsSystemLanguage(comment))
            return false;
        var referencesLyrics = lyricEvidenceAllowed &&
                               ReferencesAnyLyricLine(comment,
                                   lyricEvidence ?? "", englishMode);
        switch (purpose)
        {
            case ReleaseAudienceCommentPurpose.LyricReaction:
                return lyricEvidenceAllowed && referencesLyrics &&
                       !ContainsAny(comment,
                           englishMode ? EnglishBeatTerms : ChineseBeatTerms,
                           true);
            case ReleaseAudienceCommentPurpose.LyricInterpretation:
                return lyricEvidenceAllowed && !referencesLyrics &&
                       ContainsAny(comment, englishMode
                           ? new[] { "feels like", "sounds like", "means", "about", "not the", "himself" }
                           : new[] { "感觉", "像在", "说的", "写的", "不是", "自己", "其实" }, true) &&
                       !ContainsAny(comment,
                           englishMode ? EnglishBeatTerms : ChineseBeatTerms,
                           true);
            case ReleaseAudienceCommentPurpose.SelfProjection:
                return !referencesLyrics && ContainsAny(comment, englishMode
                    ? new[] { "I ", "me", "myself", "sometimes", "we " }
                    : new[] { "我", "自己", "有时候", "我们" }, true);
            case ReleaseAudienceCommentPurpose.MemorableMoment:
                return !referencesLyrics && ContainsAny(comment, englishMode
                    ? new[] { "that moment", "came in", "entrance", "at 0:", "opening", "right there" }
                    : new[] { "那一下", "一进来", "一出来", "开头", "那一段", "这一段", "0:" }, true);
            case ReleaseAudienceCommentPurpose.CommunityInteraction:
                return !referencesLyrics && ContainsAny(comment, englishMode
                    ? new[] { "anyone else", "just me", "replies", "who else", "come back", "?" }
                    : new[] { "有人", "我一个人", "评论区", "集合", "谁也", "回来", "吗", "？" }, true);
            case ReleaseAudienceCommentPurpose.ProductionInsight:
                return !referencesLyrics &&
                       (ContainsAny(comment,
                            englishMode ? EnglishBeatTerms : ChineseBeatTerms,
                            true) || ContainsAny(comment,
                            englishMode ? EnglishFlowTerms : ChineseFlowTerms,
                            true) || ContainsAny(comment,
                            englishMode ? EnglishMelodyTerms : ChineseMelodyTerms,
                            true));
            case ReleaseAudienceCommentPurpose.BeatReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? EnglishBeatTerms : ChineseBeatTerms, true);
            case ReleaseAudienceCommentPurpose.VocalReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? EnglishFlowTerms : ChineseFlowTerms, true);
            case ReleaseAudienceCommentPurpose.LoyalFan:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? EnglishFanPurposeTerms :
                        ChineseFanPurposeTerms, true);
            case ReleaseAudienceCommentPurpose.EmotionalReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? EnglishEmotionPurposeTerms :
                        ChineseEmotionPurposeTerms, true);
            case ReleaseAudienceCommentPurpose.PreviousSongComparison:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? EnglishPreviousPurposeTerms :
                        ChinesePreviousPurposeTerms, true);
            case ReleaseAudienceCommentPurpose.HookReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? new[] { "hook", "chorus", "loop", "stuck", "head" }
                        : new[] { "Hook", "hook", "副歌", "循环", "脑子", "记住" }, true);
            case ReleaseAudienceCommentPurpose.MixReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? new[] { "mix", "layer", "loud", "compressed", "space", "crowded" }
                        : new[] { "混音", "层", "响", "压", "空间", "挤", "撞" }, true);
            case ReleaseAudienceCommentPurpose.WeirdSoundReaction:
                return !referencesLyrics && ContainsAny(comment,
                    englishMode ? new[] { "sound", "voice", "vocal", "weird", "noise", "sample" }
                        : new[] { "声音", "人声", "怪", "动静", "什么鬼", "Sample", "sample" }, true);
            default:
                // A non-lyric compatibility check may not smuggle lyric text
                // into an unrelated subject. Topic-driven lyric perspectives
                // do not use this legacy purpose validator.
                return !referencesLyrics;
        }
    }

    public static bool IsReactionCompatible(AudienceReactionType reaction,
        string comment, bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        switch (reaction)
        {
            case AudienceReactionType.Confused:
                return ContainsAny(comment, englishMode
                    ? new[] { "what", "don't get", "confused", "???", "wait" }
                    : new[] { "什么", "没懂", "看不懂", "？？", "等等" }, true);
            case AudienceReactionType.Surprised:
                return ContainsAny(comment, englishMode
                    ? new[] { "wait", "whoa", "actually", "suddenly", "where" }
                    : new[] { "等等", "居然", "突然", "这下", "哪来", "有点",
                        "那一下", "一进来", "一出来", "抓住", "感觉" }, true);
            case AudienceReactionType.Impressed:
                return ContainsAny(comment, englishMode
                    ? new[] { "hard", "solid", "clean", "good", "something", "works", "bold" }
                    : new[] { "狠", "稳", "顺", "舒服", "有东西", "可以", "真行", "大胆" }, true);
            case AudienceReactionType.Laughing:
                return ContainsAny(comment, englishMode
                    ? new[] { "lol", "lmao", "bro", "😭", "funny", "joke" }
                    : new[] { "笑", "哥们", "😭", "绷不住", "节目效果" }, true);
            case AudienceReactionType.Addicted:
                return ContainsAny(comment, englishMode
                    ? new[] { "again", "loop", "stuck", "replay", "listen" }
                    : new[] { "又听", "循环", "上头", "遍", "脑子", "重播" }, true);
            case AudienceReactionType.Defensive:
                return ContainsAny(comment, englishMode
                    ? EnglishFanPurposeTerms : ChineseFanPurposeTerms, true);
            case AudienceReactionType.Critical:
                return ContainsAny(comment, englishMode
                    ? new[] { "bad", "nah", "why", "needed", "again", "fighting", "miss" }
                    : new[] { "不好", "不行", "真觉得", "重录", "还差", "打架", "没跟上", "太", "抢" }, true);
            case AudienceReactionType.Curious:
                return ContainsAny(comment, englishMode
                    ? new[] { "what", "who", "how", "where", "need to know", "anyone", "?" }
                    : new[] { "什么", "谁", "怎么", "哪", "想知道", "有人", "一个人", "吗", "？" }, true);
            default:
                return true;
        }
    }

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

    public static bool RequiresAudibleVocal(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.ToLowerInvariant();
        foreach (var phrase in new[]
                 {
                     "人声被盖", "盖住人声", "人声没位置", "人声没有位置",
                     "人声得从", "人声和鼓打架", "人声跟鼓打架", "唱得",
                     "唱法", "唱到", "人声一停", "鼓和人声", "人声形状",
                     "人声拐", "人声总落", "人声的位置", "人声情绪",
                     "flow", "delivery", "vocal is buried",
                     "vocal gets buried", "vocal has no room",
                     "vocal and drums are fighting", "vocal fights the beat",
                     "voice is buried", "drums and vocal", "the vocal keeps",
                     "when the vocal stops", "delivery keeps", "flow keeps"
                 })
            if (text.Contains(phrase)) return true;
        return false;
    }

    public static bool DescribesBeatInternalCollision(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.ToLowerInvariant();
        var hasDrum = text.Contains("kick") || text.Contains("snare") ||
                      text.Contains("鼓") || text.Contains("底鼓") ||
                      text.Contains("军鼓");
        var hasOtherBeatLayer = text.Contains("bass") ||
                                text.Contains("808") ||
                                text.Contains("低频") ||
                                text.Contains("sample") ||
                                text.Contains("采样") ||
                                text.Contains("伴奏");
        return hasDrum && hasOtherBeatLayer ||
               text.Contains("伴奏声部") ||
               text.Contains("两层伴奏") ||
               text.Contains("instrumental layer");
    }

    public static bool ClaimsUnverifiedMissingVocalCause(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.ToLowerInvariant();
        foreach (var phrase in new[]
                 {
                     "忘记录音", "忘了录", "录音没录进去", "麦克风坏",
                     "麦坏了", "麦没开", "没开麦", "forgot to record",
                     "forgot the vocal", "mic wasn't on", "mic was not on",
                     "broken mic", "microphone broke"
                 })
            if (text.Contains(phrase)) return true;
        return false;
    }

    public static bool ClaimsUnverifiedLayerCollision(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.ToLowerInvariant();
        foreach (var phrase in new[]
                 {
                     "几层声音", "所有声音都", "所有东西挤", "所有东西都挤",
                     "每条轨", "互相抢空间", "都在抢空间", "一起往前挤",
                     "鼓和人声都被推到", "鼓和人声都在抢最前面",
                     "谁也没给谁留位置", "空间一直不够",
                     "都在抢门", "挤在一起", "混音拥挤", "混音挤得",
                     "several layers", "every layer", "all the sounds",
                     "everything is crowded", "everything packed together",
                     "fighting for space", "layers competing",
                     "every track", "all fighting", "pushed to the front",
                     "not making room", "fighting for the door",
                     "mix feels packed", "mix is packed"
                 })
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
        "两行", "这句", "那句", "Punchline", "Bar"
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
        "hi-hat", "808", "低频", "鼓点", "底鼓", "军鼓", "空间", "混音",
        "层次", "压缩", "Sample", "sample"
    };

    private static readonly string[] EnglishBeatTerms =
    {
        "beat", "drum", "kick", "snare", "hi-hat", "808", "low end", "bass",
        "production", "space", "mix", "layer", "compressed", "sample"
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
        if (!HasNaturalShape(comment, englishMode) ||
            ContainsSystemLanguage(comment) ||
            HasDanglingSongComparison(comment, englishMode))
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

    private static bool HasDanglingSongComparison(string comment,
        bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var text = comment.Trim().ToLowerInvariant();
        if (englishMode)
        {
            var englishPointsAtCurrentSong = text.Contains("than this song") ||
                                             text.Contains("than this one") ||
                                             text.Contains("still hits harder");
            if (!englishPointsAtCurrentSong) return false;
            return !ContainsAny(text, new[]
            {
                "last song", "last one", "previous song", "previous one",
                "earlier song", "older song"
            }, true);
        }

        var pointsAtCurrentSong = text.Contains("比这首") ||
                                  text.StartsWith("还是比", StringComparison.Ordinal) ||
                                  text.StartsWith("依然比", StringComparison.Ordinal);
        if (!pointsAtCurrentSong) return false;
        return !ContainsAny(text, new[]
        {
            "上一首", "前一首", "上首", "上次", "以前", "之前",
            "旧作", "老歌", "《"
        }, true);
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

    private static bool ReferencesAnyLyricLine(string comment,
        string evidence, bool englishMode)
    {
        var lines = evidence.Split(
            new[] { '\r', '\n', '。', '！', '？', '.', '!', '?', '，', ',' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
            if (englishMode
                    ? ReferencesEnglishLine(comment, line)
                    : ReferencesChineseLine(comment, line))
                return true;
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

    private static int AudienceUnitCount(string value, bool englishMode)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        if (!englishMode)
        {
            var count = 0;
            foreach (var character in value)
                if (char.IsLetterOrDigit(character) ||
                    character >= 0x3400 && character <= 0x9fff)
                    count++;
            return count;
        }

        var units = 0;
        var insideWord = false;
        foreach (var character in value.Trim())
        {
            if (char.IsLetterOrDigit(character))
            {
                if (!insideWord) units++;
                insideWord = true;
            }
            else
            {
                // Emoji decorate an English reaction; they are not words and
                // must not push a micro comment into another length band.
                insideWord = false;
            }
        }
        // Emoji-only reactions are a legitimate English-feed micro shape.
        // Treat the whole reaction as one unit instead of padding it with a
        // fake English word merely to satisfy the length validator.
        return units == 0 && EmojiCount(value) > 0 ? 1 : units;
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
