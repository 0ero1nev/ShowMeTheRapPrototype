using System;

/// <summary>
/// Scores whether the words that were actually recorded answer the active
/// contract.  This deliberately does not measure rhyme, delivery, or audio
/// quality; those are scored elsewhere.
/// </summary>
public static class TaskLyricRelevancePolicy
{
    // A task theme is a collection of ideas, not a password. The first group
    // carries the central proposition while CueGroups describe the images,
    // actions and conflicts that develop it across the complete lyric.
    private static readonly string[][] CoreThemePhrases =
    {
        new[]
        {
            "还活着", "还在", "没有倒下", "没倒下", "还没死", "没死",
            "还没结束", "拒绝关门", "葬礼取消了",
            "still alive", "still here", "still standing", "not dead",
            "not finished", "refuse to shut down", "funeral is cancelled"
        },
        new[] { "地下室的故事", "basement story" },
        new[] { "梦想", "dream" },
        new[] { "留下的痕迹", "还留在原地", "仍留在原地", "还在原地",
            "traces left behind", "left behind", "stayed behind",
            "still remains", "still waits", "still there" },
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
            new[] { "灯还亮", "灯光", "旧的灯", "lights", "old lights", "light still" },
            new[] { "没有消失", "不会消失", "disappear" },
            new[] { "名字", "name", "知道我们来过", "know we were here",
                "knew we were here" },
            new[] { "声音", "听见我们", "sound", "voice", "hear us" },
            new[] { "生存", "survive", "survival", "still standing",
                "don't fall", "dont fall", "do not fall", "没有倒下", "没倒下",
                "还在", "we are still here" },
            new[] { "门还没关", "door is still open", "door stays open" },
            new[] { "继续创作", "整夜写歌", "麦克风", "录出新的歌",
                "keep creating", "write through the night", "mic", "record new songs" },
            new[] { "他们说我们完了", "房东", "葬礼", "finished", "landlord", "funeral" },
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
            new[] { "两手空空", "一无所有", "普通日子", "不甘平凡", "empty hands", "got nothing", "ordinary life", "ordinary days" },
            new[] { "以后", "未来", "future", "someday", "one day" },
            new[] { "拥有", "have it", "everything i choose" },
            new[] { "证明", "活出个样子", "出人头地", "prove", "make something of myself", "build the truth" },
            new[] { "名字", "name" }, new[] { "舞台", "stage" },
            new[] { "目标", "奖章", "goal", "success" },
            new[] { "地下室", "basement" }, new[] { "远方", "beyond" }
        },
        new[]
        {
            new[] { "离开", "人走了", "告别", "left", "gone", "goodbye",
                "said goodbye" },
            new[] { "回忆", "memory", "remember" },
            new[] { "放下", "收起来", "丢掉", "move on", "let go",
                "put it away", "pack it away" },
            new[] { "钥匙", "key" }, new[] { "外套", "coat" },
            new[] { "照片", "picture", "photo" },
            new[] { "门边", "房间", "door", "room" },
            new[] { "回来", "再遇见", "再见到", "return", "come back",
                "run into you", "see you again", "meet again" },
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

    private static readonly string[] ChineseDevelopmentHints =
    {
        "写清厂牌现在怎样，以及为什么还能继续活下去",
        "补进一个具体地点、旧物或当年发生的事",
        "再写清你想抵达哪里，以及准备怎样证明自己",
        "写清谁离开了、留下了什么，以及你怎样面对",
        "说明留白怎样服务人声、鼓或旋律",
        "补出你瞒着家人的处境，以及这句安慰背后的原因",
        "把外卖订单、迟到或挽回关系的动作写具体",
        "补出便利店停电时发生的具体动作或画面",
        "把闹钟、赖床和迟到之间的过程写出来",
        "写清二十元预算怎样被你包装成一次炫耀"
    };

    private static readonly string[] EnglishDevelopmentHints =
    {
        "say what state the label is in and why it can keep going",
        "add one concrete place, object, or event from that time",
        "name where you want to arrive and how you plan to prove yourself",
        "show who left, what remained, and how you face it",
        "show how the open space serves the vocal, drums, or melody",
        "show what you are hiding from your family and why you reassure them",
        "make the order, delay, or attempt to repair the relationship concrete",
        "show a specific action or image during the convenience-store blackout",
        "connect the alarm, sleeping in, and being late through a real sequence",
        "show how the twenty-yuan budget becomes a flex"
    };

    // Heartbreak's guided writer supplies strongly themed sentence starters.
    // Verify that the player's own endings/full line also add heartbreak
    // evidence instead of lending the starter's score to unrelated filler.
    private static readonly string[] HeartbreakPlayerSignals =
    {
        "失恋", "分手", "爱情", "爱过", "想你", "想念", "难过", "伤心",
        "心碎", "眼泪", "哭", "孤独", "寂寞", "沉默", "删掉", "删除",
        "消息", "号码", "床", "杯子", "卫衣", "椅子", "走散", "不再联系",
        "忘记", "忘不掉", "等你", "等不到", "不等", "放开", "倒带",
        "街角", "breakup", "broke up", "love", "loved", "miss you",
        "missing you", "heartbreak", "heartbroken", "hurt", "tears", "cry",
        "lonely", "silence", "message", "number", "bed", "mug", "hoodie",
        "chair", "forgot", "forget", "waiting", "move on"
    };

    public static int Score(int taskIndex, string performedLyrics)
    {
        if (taskIndex < 0 || taskIndex >= CoreThemePhrases.Length ||
            string.IsNullOrWhiteSpace(performedLyrics))
            return 0;

        var normalized = Normalize(performedLyrics);
        var coreThemeMatched = MatchesAny(normalized, CoreThemePhrases[taskIndex]);
        var groups = CueGroups[taskIndex];
        var matchedCueGroups = 0;
        for (var index = 0; index < groups.Length; index++)
            if (MatchesAny(normalized, groups[index]))
                matchedCueGroups++;
        return RelevanceScore(coreThemeMatched, matchedCueGroups);
    }

    /// <summary>
    /// Task relevance belongs to the completed lyric draft.  A partial editor
    /// state or a microphone transcript must not create a second, competing
    /// relevance result at release time.
    /// </summary>
    public static int ScoreCompletedDraft(int taskIndex, string completedLyrics)
    {
        if (!TaskReleaseReadinessPolicy.HasCompleteLyricDraft(completedLyrics))
            return -1;
        return ApplyDraftInputPenalty(Score(taskIndex, completedLyrics),
            completedLyrics);
    }

    /// <summary>
    /// Guided lyrics contain text supplied by the game, so theme matches in
    /// the finished lines are not enough by themselves. Player-authored
    /// blanks are checked separately and can cap the relevance result when
    /// they are only digits, symbols, repetition, or keyboard filler.
    /// </summary>
    public static int ScoreCompletedDraft(int taskIndex, string completedLyrics,
        string[] playerInputs)
    {
        if (!TaskReleaseReadinessPolicy.HasCompleteLyricDraft(completedLyrics))
            return -1;
        var relevance = Score(taskIndex, completedLyrics);
        var attemptedInputs = CountAttemptedInputs(playerInputs);
        return attemptedInputs > 0
            ? ApplyPlayerInputPenalty(taskIndex, relevance, playerInputs,
                attemptedInputs)
            : ApplyDraftInputPenalty(relevance, completedLyrics);
    }

    public static bool IsOnThemePlayerInput(int taskIndex, string value)
    {
        if (taskIndex < 0 || taskIndex >= CoreThemePhrases.Length ||
            string.IsNullOrWhiteSpace(value))
            return false;

        var normalized = Normalize(value);
        if (MatchesAny(normalized, CoreThemePhrases[taskIndex])) return true;
        var groups = CueGroups[taskIndex];
        for (var index = 0; index < groups.Length; index++)
            if (MatchesAny(normalized, groups[index])) return true;
        return taskIndex == 3 && MatchesAny(normalized,
            HeartbreakPlayerSignals);
    }

    public static bool IsLowEffortPlayerInput(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        var compact = new char[value.Length];
        var length = 0;
        var letterCount = 0;
        for (var index = 0; index < value.Length; index++)
        {
            var character = char.ToLowerInvariant(value[index]);
            if (!char.IsLetterOrDigit(character)) continue;
            compact[length++] = character;
            if (char.IsLetter(character)) letterCount++;
        }
        if (length == 0 || letterCount == 0) return true;

        var repeated = length >= 3;
        for (var index = 1; index < length && repeated; index++)
            repeated = compact[index] == compact[0];
        if (repeated) return true;

        var normalized = new string(compact, 0, length);
        var keyboardRuns = new[]
        {
            "asdf", "qwer", "zxcv", "hjkl", "jkljkl",
            "testtest", "测试测试", "随便随便"
        };
        for (var index = 0; index < keyboardRuns.Length; index++)
            if (normalized.IndexOf(keyboardRuns[index],
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    /// <summary>
    /// Selects text for legacy recording/audience paths. Release task
    /// relevance uses ScoreCompletedDraft instead, so a transcript can never
    /// replace the final written lyric result.
    /// </summary>
    public static string ScoringText(string transcript, string draft,
        bool guidedRecording)
    {
        if (!string.IsNullOrWhiteSpace(transcript))
            return transcript;
        return draft ?? "";
    }

    /// <summary>
    /// Turns the same evidence used for scoring into a producer note. The note
    /// quotes the performed transcript instead of treating a numeric band as a
    /// listening observation.
    /// </summary>
    public static string BuildProducerFeedback(int taskIndex,
        string performedLyrics, bool english)
    {
        return BuildProducerFeedback(taskIndex, performedLyrics, english, -1);
    }

    public static string BuildProducerFeedback(int taskIndex,
        string performedLyrics, bool english, int relevanceOverride)
    {
        if (!TryAnalyze(taskIndex, performedLyrics, english,
                out _, out var requiredMatched,
                out var cues, out var excerpt, out var score))
            return "";

        var quote = Quote(excerpt, english);
        var hint = english ? EnglishDevelopmentHints[taskIndex] :
            ChineseDevelopmentHints[taskIndex];
        var inputPenaltyApplied = relevanceOverride >= 0 &&
                                  relevanceOverride < score;
        if (inputPenaltyApplied)
            return english
                ? $"{quote} establishes the assigned theme, but the player-filled parts are not meaningful lyric choices; replace the numeric or filler entries with a real action or image."
                : $"{quote}带出了任务主题，但玩家填入的部分没有形成有效表达；把数字或占位内容换成一个真实动作或画面。";
        if (relevanceOverride >= 0) score = Clamp(relevanceOverride, 0, 100);
        if (score >= 60)
        {
            var evidence = JoinEvidence(cues, english, 2);
            return english
                ? $"{quote} gives the song a clear center, and {evidence} makes the idea concrete."
                : $"{quote}给整首歌立住了中心，{evidence}也让表达变得具体。";
        }
        if (requiredMatched)
        {
            var evidence = JoinEvidence(cues, english, 1);
            return cues.Length > 0
                ? english
                    ? $"{quote} states the central idea, but only {evidence} develops it; {hint}."
                    : $"{quote}说出了中心意思，但目前只有{evidence}在继续展开；{hint}。"
                : english
                    ? $"{quote} states the central idea, but the rest does not develop it; {hint}."
                    : $"{quote}说出了中心意思，但后面还没有继续展开；{hint}。";
        }
        if (cues.Length > 0)
        {
            var evidence = JoinEvidence(cues, english, 1);
            return english
                ? $"{quote} is the strongest detail. {evidence} points in the right direction; {hint}."
                : $"{quote}是目前最强的细节，{evidence}也指对了方向；{hint}。";
        }
        return english
            ? $"I heard {quote}, but the song still lacks a clear center; {hint}."
            : $"我听到的是{quote}，但整段还缺一个明确中心；{hint}。";
    }

    public static string BuildAudienceFeedback(int taskIndex,
        string performedLyrics, bool english)
    {
        return BuildAudienceFeedback(taskIndex, performedLyrics, english, -1);
    }

    public static string BuildAudienceFeedback(int taskIndex,
        string performedLyrics, bool english, int relevanceOverride)
    {
        if (!TryAnalyze(taskIndex, performedLyrics, english,
                out _, out var requiredMatched,
                out var cues, out var excerpt, out var score))
            return "";

        var quote = Quote(excerpt, english);
        if (relevanceOverride >= 0 && relevanceOverride < score)
            return english
                ? $"{quote} points at the brief, but the filled-in numbers still sound like placeholders rather than lyrics."
                : $"{quote}碰到了任务主题，但填进去的数字听起来还是占位符，不像真正的歌词。";
        if (relevanceOverride >= 0) score = Clamp(relevanceOverride, 0, 100);
        if (score >= 60)
        {
            var evidence = JoinEvidence(cues, english, 2);
            return english
                ? $"{quote} gives the song a center, and {evidence} keeps it from being just a slogan."
                : $"{quote}给歌立住了中心，{evidence}让它不只是一句口号。";
        }
        if (requiredMatched)
            return english
                ? $"{quote} has an idea, but it still needs one concrete action or image to become a verse."
                : $"{quote}有想法，但还差一个具体动作或画面，才能真正变成一段Verse。";
        if (cues.Length > 0)
            return english
                ? $"{quote} is heading somewhere; I wanted the next line to push that image further."
                : $"{quote}已经有方向了，可惜下一句没有继续推这个画面。";
        return english
            ? $"{quote} is the line I heard; I am still not sure what the song wants to say."
            : $"我听到的是{quote}，但还没听明白整首想说什么。";
    }

    public static string BestEvidenceExcerpt(int taskIndex,
        string performedLyrics, bool english)
    {
        return TryAnalyze(taskIndex, performedLyrics, english,
            out _, out _, out _, out var excerpt, out _)
            ? excerpt : "";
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

    private static int CountAttemptedInputs(string[] playerInputs)
    {
        if (playerInputs == null) return 0;
        var count = 0;
        for (var index = 0; index < playerInputs.Length; index++)
            if (!string.IsNullOrWhiteSpace(playerInputs[index])) count++;
        return count;
    }

    private static int ApplyPlayerInputPenalty(int taskIndex, int relevance,
        string[] playerInputs, int attemptedInputs)
    {
        var invalidInputs = 0;
        var relevantInputs = 0;
        for (var index = 0; index < playerInputs.Length; index++)
        {
            if (string.IsNullOrWhiteSpace(playerInputs[index])) continue;
            if (IsLowEffortPlayerInput(playerInputs[index]))
                invalidInputs++;
            else if (IsOnThemePlayerInput(taskIndex, playerInputs[index]))
                relevantInputs++;
        }
        var adjusted = ApplyLowEffortCap(relevance, invalidInputs,
            attemptedInputs);
        if (taskIndex != 3) return adjusted;

        var readableInputs = attemptedInputs - invalidInputs;
        if (readableInputs <= 0) return adjusted;
        if (relevantInputs <= 0) return Math.Min(adjusted, 39);
        if (readableInputs >= 3 && relevantInputs == 1)
            return Math.Min(adjusted, 57);
        return adjusted;
    }

    private static int ApplyDraftInputPenalty(int relevance, string lyrics)
    {
        // Legacy drafts do not retain the individual blank values. Two or
        // more lines ending in bare Arabic digits are a conservative signal
        // that numeric placeholders were submitted. A single legitimate
        // number such as a year or price is left untouched unless the whole
        // line is only that number.
        var lines = (lyrics ?? "").Replace("\r\n", "\n").Replace('\r', '\n')
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var numericEndings = 0;
        var numericOnlyLines = 0;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0) continue;
            var digitCount = 0;
            var letterCount = 0;
            for (var characterIndex = 0; characterIndex < line.Length;
                 characterIndex++)
            {
                if (char.IsDigit(line[characterIndex])) digitCount++;
                else if (char.IsLetter(line[characterIndex])) letterCount++;
            }
            if (digitCount > 0 && letterCount == 0)
            {
                numericOnlyLines++;
                numericEndings++;
                continue;
            }
            if (char.IsDigit(line[line.Length - 1])) numericEndings++;
        }
        var suspiciousLines = numericOnlyLines > 0 || numericEndings >= 2
            ? Math.Max(numericOnlyLines, numericEndings) : 0;
        return ApplyLowEffortCap(relevance, suspiciousLines,
            Math.Max(1, lines.Length));
    }

    private static int ApplyLowEffortCap(int relevance, int invalidInputs,
        int attemptedInputs)
    {
        relevance = Clamp(relevance, 0, 100);
        if (invalidInputs <= 0) return relevance;
        var adjusted = Math.Max(0, relevance - invalidInputs * 14);
        var maximum = invalidInputs >= attemptedInputs ? 15 :
            invalidInputs >= 2 ? 39 : 57;
        return Math.Min(adjusted, maximum);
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

    private static bool TryAnalyze(int taskIndex, string performedLyrics,
        bool english, out string required, out bool requiredMatched,
        out string[] cues, out string excerpt, out int score)
    {
        required = "";
        requiredMatched = false;
        cues = Array.Empty<string>();
        excerpt = "";
        score = 0;
        if (taskIndex < 0 || taskIndex >= CoreThemePhrases.Length ||
            string.IsNullOrWhiteSpace(performedLyrics))
            return false;

        required = CoreThemePhrases[taskIndex][english &&
            CoreThemePhrases[taskIndex].Length > 1 ? 1 : 0];
        var normalized = Normalize(performedLyrics);
        var requiredVariant = FindMatch(normalized, CoreThemePhrases[taskIndex]);
        requiredMatched = !string.IsNullOrWhiteSpace(requiredVariant);
        var matchedCues = new string[CueGroups[taskIndex].Length];
        var matchedCount = 0;
        foreach (var group in CueGroups[taskIndex])
        {
            var match = FindMatch(normalized, group);
            if (string.IsNullOrWhiteSpace(match)) continue;
            matchedCues[matchedCount++] = match;
        }
        cues = new string[matchedCount];
        Array.Copy(matchedCues, cues, matchedCount);
        score = RelevanceScore(requiredMatched, matchedCount);
        var anchor = requiredMatched ? requiredVariant :
            matchedCount > 0 ? cues[0] : "";
        excerpt = EvidenceExcerpt(performedLyrics, anchor, english);
        return !string.IsNullOrWhiteSpace(excerpt);
    }

    private static string FindMatch(string normalizedLyrics, string[] variants)
    {
        for (var index = 0; index < variants.Length; index++)
        {
            var cue = Normalize(variants[index]);
            if (cue.Length > 0 && normalizedLyrics.IndexOf(
                    cue, StringComparison.OrdinalIgnoreCase) >= 0)
                return variants[index];
        }
        return "";
    }

    private static int RelevanceScore(bool requiredMatched,
        int matchedCueGroups)
    {
        // Score the breadth of the meaning developed across the whole lyric.
        // A central phrase is one idea, equal to a concrete image or action;
        // repeating it cannot substitute for developing the theme.
        var themeIdeas = matchedCueGroups + (requiredMatched ? 1 : 0);
        switch (themeIdeas)
        {
            case 0: return 0;
            case 1: return 22;
            case 2: return 46;
            case 3: return 68;
            case 4: return 82;
            case 5: return 92;
            default: return 100;
        }
    }

    private static string EvidenceExcerpt(string lyrics, string anchor,
        bool english)
    {
        var separators = english
            ? new[] { '\r', '\n', '.', '!', '?', ',', ';' }
            : new[] { '\r', '\n', '。', '！', '？', '，', '；', ' ' };
        var pieces = lyrics.Split(separators,
            StringSplitOptions.RemoveEmptyEntries);
        var normalizedAnchor = Normalize(anchor);
        string fallback = "";
        foreach (var piece in pieces)
        {
            var trimmed = CollapseWhitespace(piece);
            if (trimmed.Length == 0) continue;
            if (fallback.Length == 0) fallback = trimmed;
            if (normalizedAnchor.Length > 0 && Normalize(trimmed).IndexOf(
                    normalizedAnchor, StringComparison.OrdinalIgnoreCase) >= 0)
                return LimitExcerpt(trimmed, english);
        }
        return LimitExcerpt(fallback, english);
    }

    private static string CollapseWhitespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = new char[value.Length];
        var length = 0;
        var previousWasSpace = true;
        foreach (var character in value.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                if (!previousWasSpace) result[length++] = ' ';
                previousWasSpace = true;
            }
            else
            {
                result[length++] = character;
                previousWasSpace = false;
            }
        }
        if (length > 0 && result[length - 1] == ' ') length--;
        return new string(result, 0, length);
    }

    private static string LimitExcerpt(string excerpt, bool english)
    {
        var maximum = english ? 72 : 24;
        if (excerpt.Length <= maximum) return excerpt;
        return excerpt.Substring(0, maximum).Trim() + "…";
    }

    private static string JoinEvidence(string[] cues, bool english,
        int maximum)
    {
        var count = Math.Min(maximum, cues.Length);
        if (count <= 0) return english ? "the surrounding bars" : "后面的表达";
        if (count == 1) return Quote(cues[0], english);
        return english
            ? $"{Quote(cues[0], true)} and {Quote(cues[1], true)}"
            : $"{Quote(cues[0], false)}和{Quote(cues[1], false)}";
    }

    private static string Quote(string value, bool english)
        => english ? $"\"{value}\"" : $"“{value}”";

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
