using System;

/// <summary>
/// Scores whether the words that were actually recorded answer the active
/// contract.  This deliberately does not measure rhyme, delivery, or audio
/// quality; those are scored elsewhere.
/// </summary>
public static class TaskLyricRelevancePolicy
{
    private static readonly string[][] RequiredPhrases =
    {
        new[] { "还活着", "still alive" },
        new[] { "地下室的故事", "basement story" },
        new[] { "梦想", "dream" },
        new[] { "留下的痕迹", "traces left behind" },
        new[] { "留空间", "leave space" },
        new[] { "别担心", "don't worry", "dont worry" },
        new[] { "不要香菜", "no cilantro" },
        new[] { "最后一根", "last one" },
        new[] { "再睡五分钟", "five more minutes" },
        new[] { "现金还是扫码", "cash or scan" }
    };

    // Each inner group is one idea with Chinese and English variants. A
    // concept is counted once even if the performer says both variants.
    private static readonly string[][][] CueGroups =
    {
        new[]
        {
            new[] { "厂牌", "label" }, new[] { "地下室", "basement" },
            new[] { "灯还亮", "灯光", "lights", "light still" },
            new[] { "没有消失", "不会消失", "disappear" },
            new[] { "名字", "name" }, new[] { "声音", "sound", "voice" },
            new[] { "生存", "survive", "survival" },
            new[] { "门还没关", "door is still open", "door stays open" },
            new[] { "undergo" }
        },
        new[]
        {
            new[] { "地下室", "basement" }, new[] { "街区", "block" },
            new[] { "过去", "往事", "以前", "past", "back then" },
            new[] { "旧墙", "old walls" }, new[] { "新人", "new kids", "new people" },
            new[] { "经历", "experience", "scar" },
            new[] { "灯光", "lights" }, new[] { "故事", "story" },
            new[] { "那年", "those days" }
        },
        new[]
        {
            new[] { "两手空空", "一无所有", "empty hands", "got nothing" },
            new[] { "以后", "未来", "future", "someday", "one day" },
            new[] { "拥有", "have it", "everything i choose" },
            new[] { "证明", "prove", "build the truth" },
            new[] { "名字", "name" }, new[] { "舞台", "stage" },
            new[] { "目标", "奖章", "goal", "success" },
            new[] { "地下室", "basement" }, new[] { "远方", "beyond" }
        },
        new[]
        {
            new[] { "离开", "人走了", "left", "gone" },
            new[] { "回忆", "memory", "remember" },
            new[] { "放下", "move on", "let go" },
            new[] { "钥匙", "key" }, new[] { "外套", "coat" },
            new[] { "照片", "picture", "photo" },
            new[] { "门边", "房间", "door", "room" },
            new[] { "回来", "return", "come back" },
            new[] { "尘埃", "dust" }
        },
        new[]
        {
            new[] { "简单", "simple" }, new[] { "鼓别塞满", "sparse drums" },
            new[] { "旋律", "melody" }, new[] { "少即是多", "less is more" },
            new[] { "呼吸", "breathing room" }
        },
        new[]
        {
            new[] { "妈妈", "母亲", "mom", "mother" },
            new[] { "房租", "欠租", "rent" }, new[] { "冰箱", "fridge" },
            new[] { "挺好", "很好", "doing fine", "i am fine" },
            new[] { "坏消息", "bad news" }, new[] { "成功", "success" },
            new[] { "家人", "family" }, new[] { "没说出口", "didn't send" }
        },
        new[]
        {
            new[] { "外卖员", "delivery driver" }, new[] { "拉黑", "blocked" },
            new[] { "回来", "别走", "come back" }, new[] { "订单", "这单", "order" },
            new[] { "迟到", "超时", "late" }, new[] { "门口", "doorstep" },
            new[] { "电话", "called" }, new[] { "挽回", "win them back" },
            new[] { "香菜", "cilantro" }
        },
        new[]
        {
            new[] { "便利店", "convenience store" },
            new[] { "停电", "power cut", "lost power" },
            new[] { "凌晨", "午夜", "midnight" }, new[] { "烤肠", "hot dog" },
            new[] { "滚烫", "heater", "burned" }, new[] { "发光", "light" },
            new[] { "史诗", "epic" }, new[] { "告别", "farewell", "last rite" }
        },
        new[]
        {
            new[] { "闹钟", "alarm" }, new[] { "早晨", "早上", "morning" },
            new[] { "睡觉", "睡醒", "bed", "sleep", "wake" },
            new[] { "迟到", "late" }, new[] { "太阳", "sun" },
            new[] { "房间", "room" }, new[] { "时钟", "clock" },
            new[] { "敌人", "fight", "problem" }
        },
        new[]
        {
            new[] { "二十元", "20元", "twenty yuan" },
            new[] { "预算", "budget" }, new[] { "很贵", "昂贵", "expensive" },
            new[] { "炫耀", "排面", "flex" }, new[] { "logo", "标志" },
            new[] { "品牌", "厂牌", "brand", "label" },
            new[] { "现金", "cash" }, new[] { "扫码", "scan" },
            new[] { "报销", "reimburse" }
        }
    };

    public static int Score(int taskIndex, string performedLyrics)
    {
        if (taskIndex < 0 || taskIndex >= RequiredPhrases.Length ||
            string.IsNullOrWhiteSpace(performedLyrics))
            return 0;

        var normalized = Normalize(performedLyrics);
        var score = MatchesAny(normalized, RequiredPhrases[taskIndex]) ? 40 : 0;
        var groups = CueGroups[taskIndex];
        for (var index = 0; index < groups.Length; index++)
            if (MatchesAny(normalized, groups[index]))
                score += 12;
        return Math.Min(100, score);
    }

    /// <summary>
    /// Relevance influences the number, then sets the highest grade the song
    /// can receive. Great engineering cannot turn an off-brief task song into
    /// a passing submission.
    /// </summary>
    public static int ApplyToTaskRating(int audioRating, int relevance)
    {
        audioRating = Clamp(audioRating, 0, 100);
        relevance = Clamp(relevance, 0, 100);
        var blended = (int)Math.Floor(audioRating * .72f + relevance * .28f + .5f);

        var maximum = relevance < 16 ? 34 :
            relevance < 40 ? 49 :
            relevance < 60 ? 57 :
            relevance < 75 ? 74 :
            relevance < 88 ? 87 : 100;
        return Math.Min(blended, maximum);
    }

    private static bool MatchesAny(string normalizedLyrics, string[] variants)
    {
        for (var index = 0; index < variants.Length; index++)
        {
            var cue = Normalize(variants[index]);
            if (cue.Length > 0 && normalizedLyrics.IndexOf(
                    cue, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var characters = new char[value.Length];
        var length = 0;
        var previousWasSpace = true;
        for (var index = 0; index < value.Length; index++)
        {
            var character = char.ToLowerInvariant(value[index]);
            if (char.IsLetterOrDigit(character))
            {
                characters[length++] = character;
                previousWasSpace = false;
            }
            else if (!previousWasSpace)
            {
                characters[length++] = ' ';
                previousWasSpace = true;
            }
        }
        if (length > 0 && characters[length - 1] == ' ') length--;
        return new string(characters, 0, length);
    }

    private static int Clamp(int value, int minimum, int maximum)
    {
        return value < minimum ? minimum : value > maximum ? maximum : value;
    }
}
