using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private LyricTemplate[] firstChapterLyricTemplates;
    private int firstChapterTemplateBriefIndex = -1;
    private readonly string[] firstChapterTemplateInputs =
        { "", "", "", "" };
    private readonly string[] firstChapterDetectedRhymeKeys =
        { "", "", "", "" };
    private string firstChapterAiOpeningLine = "";
    private string firstChapterAiOpeningSeed = "";
    private bool firstChapterAiOpeningPending;
    private int firstChapterAiOpeningGeneration;
    // -1 = choose a mode, 0 = current task, 1 = free writing.
    private int firstChapterLyricModeSelection = -1;

    private void DrawFirstChapterLyricModePicker()
    {
        var full = new Rect(18f, 50f, 1144f, 640f);
        DrawBeatChassisPanel(full, true);
        GUI.color = new Color(.006f, .009f, .018f, .98f);
        GUI.DrawTexture(new Rect(full.x + 12f, full.y + 12f,
            full.width - 24f, full.height - 24f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(52f, 76f, 620f, 42f),
            SettingsText("写词 + 录音 // 选择创作模式",
                "WRITE + RECORD // CHOOSE A MODE"), beatHeaderStyle);
        var task = new Rect(92f, 190f, 470f, 330f);
        var free = new Rect(618f, 190f, 470f, 330f);
        DrawFirstChapterLyricModeCard(task, 0, beatRose,
            SettingsText("任务模式", "TASK MODE"),
            SettingsText($"当前任务：{CurrentBriefTitle()}",
                $"CURRENT TASK: {CurrentBriefTitle()}"),
            SettingsText("围绕任务主题写词\n录音会作为任务曲素材\n选择“发行任务曲”后推进任务",
                "WRITE TO THE ACTIVE BRIEF\nTHE VOCAL BELONGS TO THE TASK SONG\nTASK RELEASE ADVANCES THE JOB"));
        DrawFirstChapterLyricModeCard(free, 1, beatIce,
            SettingsText("自由模式", "FREE MODE"),
            SettingsText("不绑定当前任务", "NOT TIED TO THE CURRENT TASK"),
            SettingsText("自由选择主题和表达\n录音保存为独立人声素材\n适合之后选择“自由发行”",
                "CHOOSE YOUR OWN THEME\nSAVE AN INDEPENDENT VOCAL TAKE\nDESIGNED FOR A FREE RELEASE"));
    }

    private void DrawFirstChapterLyricModeCard(Rect rect, int mode,
        Color accent, string title, string subtitle, string description)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = hovered
            ? new Color(accent.r, accent.g, accent.b, .15f)
            : new Color(.012f, .010f, .025f, .99f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = hovered ? accent :
            new Color(accent.r, accent.g, accent.b, .58f);
        DrawOutline(rect, hovered ? 3f : 2f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 5f), whiteTexture);
        GUI.color = Color.white;

        var titleStyle = new GUIStyle(beatHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25
        };
        var subtitleStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            wordWrap = true
        };
        var actionStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 16,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 24f, rect.y + 40f,
            rect.width - 48f, 50f), title, titleStyle);
        GUI.Label(new Rect(rect.x + 24f, rect.y + 102f,
            rect.width - 48f, 34f), subtitle, subtitleStyle);
        GUI.Label(new Rect(rect.x + 42f, rect.y + 150f,
            rect.width - 84f, 96f), description, body);
        GUI.Label(new Rect(rect.x + 80f, rect.yMax - 62f,
                rect.width - 160f, 38f),
            hovered ? SettingsText("点击进入", "CLICK TO ENTER") :
                SettingsText("选择模式", "SELECT MODE"), actionStyle);
        if (hovered) UseHandCursor(rect);
        if (!GUI.Button(rect, GUIContent.none, GUIStyle.none)) return;

        firstChapterLyricModeSelection = mode;
        freeSessionMode = mode == 1;
        ResetLyricBuilderSession();
        status = mode == 0
            ? SettingsText($"任务模式 · {CurrentBriefTitle()}",
                $"TASK MODE · {CurrentBriefTitle()}")
            : SettingsText("自由模式 · 输入你自己的主题开始创作",
                "FREE MODE · START WITH YOUR OWN THEME");
    }

    private bool UsesThemeWordContinuationLyrics()
    {
        // Free writing deliberately shares FEAT's authoring interaction, but
        // this predicate carries no producer, beat, or career-state meaning.
        return LyricWritingModePolicy.UsesThemeWordContinuation(
            freeSessionMode, producerCollabActive, specialDissActive);
    }

    private string ThemeContinuationSeedWord()
    {
        return (firstChapterTemplateInputs[0] ?? "").Trim();
    }

    private bool UsesFirstChapterGuidedLyrics()
    {
        // Normal songs share the same guided console. Fixed jobs choose an
        // authored opening, while free sessions use the player's first word
        // as a theme. Diss events keep their dedicated battle writer.
        return UsesLyricPhraseBuilder() &&
               lyricBuilderThemeBriefIndex >= 0 &&
               stillAliveLyricTheme != null;
    }

    private bool UsesFixedTaskOpeningChoice()
    {
        // Authored jobs start with a deliberate choice so the mission can
        // establish its subject immediately. Only an uncommissioned/free
        // session asks the player for a theme word and builds line 01 around
        // it. Theme-word continuation keeps its own seed-word flow.
        return UsesFirstChapterGuidedLyrics() && !freeSessionMode &&
               !UsesThemeWordContinuationLyrics();
    }

    private static int FirstChapterPhraseType(int lineIndex)
    {
        if (lineIndex == 0) return 0;
        if (lineIndex == 3) return 2;
        return 1;
    }

    private string FirstChapterLineRole(int lineIndex)
    {
        if (UsesThemeWordContinuationLyrics())
        {
            if (lineIndex == 0) return SettingsText("主题", "THEME");
            if (lineIndex == 3) return SettingsText("收尾", "ENDING");
            return SettingsText("续写", "CONTINUE");
        }
        if (lineIndex == 0) return SettingsText("开场", "OPENING");
        if (lineIndex == 3) return SettingsText("收尾", "ENDING");
        return lineIndex == 1
            ? SettingsText("行动", "ACTION")
            : SettingsText("冲突", "CONFLICT");
    }

    private string FirstChapterLineGoal(int lineIndex)
    {
        if (UsesThemeWordContinuationLyrics())
        {
            switch (Mathf.Clamp(lineIndex, 0, 3))
            {
                case 0: return SettingsText("输入一个词，确认这段 Verse 的主题",
                    "ENTER ONE WORD TO SET THIS VERSE'S THEME");
                case 1: return SettingsText("第二句已续写，只填最后一个词",
                    "LINE 02 IS READY; FILL ONLY THE FINAL WORD");
                case 2: return SettingsText("第三句已续写，只填最后一个词",
                    "LINE 03 IS READY; FILL ONLY THE FINAL WORD");
                default: return SettingsText("用自己的整句话收尾",
                    "END IT IN YOUR OWN WORDS");
            }
        }
        if (lineIndex == 0 && UsesFixedTaskOpeningChoice())
            return SettingsText("选择一句贴合任务的开场",
                "CHOOSE AN OPENING FOR THE JOB");
        if (lyricBuilderThemeBriefIndex > 0)
        {
            switch (Mathf.Clamp(lineIndex, 0, 3))
            {
                case 0: return UsesFixedTaskOpeningChoice()
                    ? SettingsText("选择一句贴合任务的开场",
                        "CHOOSE AN OPENING FOR THE JOB")
                    : SettingsText("写下第一句的结尾词",
                        "WRITE THE END WORD FOR LINE 01");
                case 1: return SettingsText("顺着开场把故事往前推",
                    "MOVE THE STORY FORWARD");
                case 2: return SettingsText("把这首歌的压力说出来",
                    "RAISE THE SONG'S PRESSURE");
                default: return SettingsText("用自己的整句收尾",
                    "END IT IN YOUR OWN WORDS");
            }
        }
        switch (Mathf.Clamp(lineIndex, 0, 3))
        {
            case 0: return SettingsText("先决定第一句落在哪个词上",
                "CHOOSE THE END WORD FOR LINE 01");
            case 1: return SettingsText("告诉他们这里正在发生什么",
                "SHOW THEM WHAT HAPPENS HERE");
            case 2: return SettingsText("说出我们遇到的阻力",
                "GIVE THE VERSE SOME CONFLICT");
            default: return SettingsText("留下一句能被记住的态度",
                "LEAVE THEM WITH A LINE TO REMEMBER");
        }
    }

    private string FirstChapterBossPrompt(int lineIndex)
    {
        if (UsesThemeWordContinuationLyrics())
        {
            switch (Mathf.Clamp(lineIndex, 0, 3))
            {
                case 0:
                    return SettingsText(
                        "给我一个词。\n这个词会确认这段 Verse 的主题。",
                        "GIVE ME ONE WORD.\nTHAT WORD SETS THE THEME FOR THIS VERSE.");
                case 1:
                    return SettingsText(
                        "我已经顺着主题接好第二句。\n你只填最后一个词。",
                        "I CONTINUED LINE 02 FROM THE THEME.\nYOU ONLY FILL THE FINAL WORD.");
                case 2:
                    return SettingsText(
                        "第三句也接上了。\n选一个能收住句尾的词。",
                        "LINE 03 IS CONNECTED TOO.\nPICK A WORD THAT LANDS THE ENDING.");
                default:
                    return SettingsText(
                        "最后一句你自己写。\n把前面三句收住。",
                        "WRITE THE LAST LINE YOURSELF.\nLAND THE THREE LINES BEFORE IT.");
            }
        }
        if (lineIndex == 0 && UsesFixedTaskOpeningChoice())
            return lyricBuilderThemeBriefIndex == 0
                ? SettingsText(
                    "第一句先把这里说清楚。\n从三句里选一个，告诉他们我们在哪。",
                    "SET THE PLACE FIRST.\nCHOOSE ONE LINE TO TELL THEM WHERE WE ARE.")
                : SettingsText(
                    "先把任务的方向立住。\n从三句里选一个，作为这首歌的开场。",
                    "SET THE JOB'S DIRECTION FIRST.\nCHOOSE ONE LINE TO OPEN THE SONG.");
        if (lyricBuilderThemeBriefIndex > 0)
        {
            switch (Mathf.Clamp(lineIndex, 0, 3))
            {
                case 0:
                    return SettingsText(
                        "先给我一个结尾词。\n我会顺着这次任务，把第一句搭出来。",
                        "GIVE ME AN END WORD FIRST.\nI'LL BUILD LINE 01 AROUND THIS JOB.");
                case 1:
                    return SettingsText(
                        "顺着第一句往下写。\n句尾留给你。",
                        "FOLLOW THE OPENING.\nYOU WRITE THE ENDING.");
                case 2:
                    return SettingsText(
                        "把压力再推高一点。\n别丢掉前面的韵脚。",
                        "RAISE THE PRESSURE.\nKEEP THE RHYME SOUND MOVING.");
                default:
                    return SettingsText(
                        "最后一句。整句你自己写。\n让它像这首歌的结论。",
                        "LAST LINE. WRITE THE WHOLE THING.\nMAKE IT THE SONG'S CONCLUSION.");
            }
        }
        switch (Mathf.Clamp(lineIndex, 0, 3))
        {
            case 0:
                return SettingsText(
                    "先想好第一句最后落在哪个词。\n把它写下来，我来把前面接上。\n这个词会定下后面的韵脚。",
                    "CHOOSE THE WORD LINE 01 LANDS ON.\nTYPE IT, AND I'LL BUILD THE START.\nTHAT WORD SETS THE RHYME.");
            case 1:
                return SettingsText(
                    "这一句，说说你为什么还没放弃。\n句尾留给你。",
                    "TELL ME WHY YOU HAVEN'T QUIT.\nYOU WRITE THE ENDING.");
            case 2:
                return SettingsText(
                    "再来一句。\n别换韵脚，把它接下去。",
                    "ONE MORE LINE.\nKEEP THE RHYME SOUND GOING.");
            default:
                return SettingsText(
                    "最后一句。整句你自己写。\n给他们一句记得住的。",
                    "LAST LINE. WRITE THE WHOLE THING.\nMAKE IT STICK.");
        }
    }

    private void EnsureFirstChapterLyricTemplates()
    {
        var language = UsesEnglishContent() ? "en" : "zh";
        if (firstChapterLyricTemplates != null &&
            firstChapterLyricTemplates.Length == 4 &&
            firstChapterLyricTemplates[1] != null &&
            firstChapterLyricTemplates[1].language == language &&
            firstChapterTemplateBriefIndex == lyricBuilderThemeBriefIndex)
            return;
        var taskIndex = Mathf.Clamp(lyricBuilderThemeBriefIndex, 0,
            briefTitles.Length - 1);
        var templateTheme = UsesThemeWordContinuationLyrics()
            ? "theme_continuation" : GuidedTaskThemeId(taskIndex);
        firstChapterLyricTemplates = new[]
        {
            new LyricTemplate
            {
                id = "guided_line_01",
                language = language,
                theme = templateTheme,
                sentenceStart = "",
                blankType = UsesThemeWordContinuationLyrics()
                    ? "seed_word" : "ending_word"
            },
            new LyricTemplate
            {
                id = "guided_line_02",
                language = language,
                theme = templateTheme,
                sentenceStart = "",
                blankType = "ending_word"
            },
            new LyricTemplate
            {
                id = "guided_line_03",
                language = language,
                theme = templateTheme,
                sentenceStart = "",
                blankType = "ending_word"
            },
            new LyricTemplate
            {
                id = "still_alive_line_04",
                language = language,
                theme = templateTheme,
                sentenceStart = "",
                blankType = "full_line"
            }
        };
        firstChapterTemplateBriefIndex = taskIndex;
    }

    private string GuidedTaskTemplateStart(int taskIndex, int lineIndex)
    {
        var sourceLines = GuidedTaskSourceLines(taskIndex);
        var source = sourceLines[Mathf.Clamp(lineIndex, 0,
            sourceLines.Length - 1)].Trim();
        var endings = UsesEnglishContent()
            ? taskRhymeEndingsEnglish[taskIndex]
            : taskRhymeEndings[taskIndex];
        var ending = endings[Mathf.Clamp(lineIndex, 0, endings.Length - 1)];
        if (!string.IsNullOrWhiteSpace(ending) &&
            source.EndsWith(ending, System.StringComparison.OrdinalIgnoreCase))
            source = source.Substring(0, source.Length - ending.Length)
                .TrimEnd(' ', ',', '.', '!', '?', '\u3002', '\uff0c');
        if (string.IsNullOrWhiteSpace(source))
            return UsesEnglishContent() ? "Keep the story moving toward"
                : "把这一段继续写到";
        return source;
    }

    private string FirstChapterOpeningStarter(LyricPhrase phrase)
    {
        if (phrase == null) return "";
        if (lyricBuilderThemeBriefIndex == 0)
        {
            switch (phrase.id)
            {
                case "sa_place_real":
                    return SettingsText("这个地下室还没有", "THIS BASEMENT IS STILL");
                case "sa_place_story":
                    return SettingsText("没人记得我们的", "NOBODY REMEMBERS OUR");
                case "sa_place_abstract":
                    return SettingsText("旧的灯光还在", "THE OLD LIGHTS KEEP");
            }
        }

        var text = DisplayedGuidedPhraseText(phrase).Trim()
            .TrimEnd(',', '.', '!', '?', '\u3002', '\uff0c');
        if (!ContainsCjk(text))
        {
            var split = text.LastIndexOf(' ');
            return split > 0 ? text.Substring(0, split).TrimEnd() : text;
        }
        // Authored Chinese task lines do not contain spaces. Reserve their
        // final two characters as the player's first ending while keeping a
        // readable starter on the card.
        return text.Length > 4 ? text.Substring(0, text.Length - 2) : text;
    }

    private string GenerateFirstChapterOpeningLine(string ending)
    {
        ending = (ending ?? "").Trim();
        if (string.IsNullOrWhiteSpace(ending)) return "";
        if (UsesThemeWordContinuationLyrics())
            return GenerateThemeContinuationOpeningLine(ending);
        var lower = ending.ToLowerInvariant();
        var taskIndex = Mathf.Clamp(lyricBuilderThemeBriefIndex, 0,
            briefTitles.Length - 1);

        if (taskIndex == 0)
        {
            if (ContainsAnyLyricToken(lower, new[]
                { "倒下", "消失", "结束", "关门", "死", "fall", "fade",
                    "end", "close", "die", "dead" }))
                return SettingsText("他们都以为这个地下室会",
                           "THEY ALL THOUGHT THIS BASEMENT WOULD ") + ending;
            if (ContainsAnyLyricToken(lower, new[]
                { "名", "故事", "声音", "招牌", "name", "story", "voice" }))
                return SettingsText("从这个地下室开始，我们要留下",
                           "FROM THIS BASEMENT, WE LEAVE OUR ") + ending;
            if (ContainsAnyLyricToken(lower, new[]
                { "发光", "活着", "回来", "崛起", "燃烧", "shine", "live",
                    "alive", "return", "rise", "burn" }))
                return SettingsText("没人相信这个地下室还能",
                           "NOBODY THOUGHT THIS BASEMENT COULD ") + ending;
            if (ContainsAnyLyricToken(lower, new[]
                { "光", "梦", "希望", "未来", "light", "dream", "hope",
                    "future" }))
                return SettingsText("旧灯还亮着，我们仍然守着",
                           "THE OLD LIGHTS GLOW WHILE WE HOLD ONTO ") + ending;
            if (HasLyricAction(ending))
                return SettingsText("从这个地下室开始，我们还要",
                           "FROM THIS BASEMENT, WE STILL ") + ending;
            return SettingsText("这间地下室的第一句话留给",
                       "THIS BASEMENT'S FIRST LINE BELONGS TO ") + ending;
        }

        var theme = GuidedTaskThemeId(taskIndex);
        if (theme == "street_story")
            return SettingsText("这条街留下的第一段故事叫",
                       "THE FIRST STORY THIS BLOCK LEFT US IS ") + ending;
        if (theme == "heartbreak")
            return SettingsText("这段关系最后留给我的只有",
                       "ALL THIS LOVE LEFT ME WAS ") + ending;
        if (theme == "dream")
            return SettingsText("我从这间小屋望见的未来是",
                       "THE FUTURE I SEE FROM THIS ROOM IS ") + ending;
        return SettingsText("这首歌的第一句话落在",
                   "THIS SONG'S FIRST LINE LANDS ON ") + ending;
    }

    private string GenerateThemeContinuationOpeningLine(string seed)
    {
        seed = CompactLyricInput(seed);
        if (string.IsNullOrWhiteSpace(seed)) return "";
        if (string.Equals(firstChapterAiOpeningSeed, seed,
                System.StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(firstChapterAiOpeningLine))
            return firstChapterAiOpeningLine;
        return GenerateThemeContinuationOpeningFallback(seed);
    }

    private string GenerateThemeContinuationOpeningFallback(string seed)
    {
        var flavor = ThemeContinuationFlavor(seed);
        if (UsesEnglishContent())
        {
            if (flavor == 1)
                return "Shutters down, neon and bass wake up in " + seed;
            if (flavor == 2)
                return "The beat leaves the basement and follows the rails toward " +
                       seed;
            if (flavor == 3)
                return "The drums cut through the noise in my chest; I finally admit " +
                       seed;
            if (flavor == 4)
                return "The old light flickers twice, but I am still chasing " + seed;
            if (flavor == 5)
                return "Beat one lands; I do not look back, I keep moving to " + seed;
            return "The recording light comes on; I leave the first line with " +
                   seed;
        }
        if (flavor == 1)
            return "卷帘门落下，霓虹和鼓点一起醒在" + seed;
        if (flavor == 2)
            return "鼓点从地下室出发，沿着铁轨撞向" + seed;
        if (flavor == 3)
            return "鼓点压过胸口的杂音，我终于承认" + seed;
        if (flavor == 4)
            return "旧灯管闪了两下，我还在追着" + seed;
        if (flavor == 5)
            return "第一拍落下，我没有回头，继续" + seed;
        return "录音灯刚亮，我把第一句话留给" + seed;
    }

    private string PreviewThemeContinuationOpeningLine(string seed)
    {
        seed = CompactLyricInput(seed);
        if (string.IsNullOrWhiteSpace(seed)) return "";
        if (string.Equals(firstChapterAiOpeningSeed, seed,
                System.StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(firstChapterAiOpeningLine))
            return firstChapterAiOpeningLine;
        if (firstChapterAiOpeningPending)
            return SettingsText("正在根据主题生成第一句……",
                "WRITING LINE 01 FROM THE THEME...");
        return SettingsText($"确认后，模型会围绕“{seed}”生成第一句",
            $"CONFIRM TO WRITE LINE 01 AROUND “{seed}”");
    }

    private bool TryBeginFirstChapterAiOpening()
    {
        if (lyricBuilderLineIndex != 0 ||
            !UsesThemeWordContinuationLyrics())
            return false;
        var seed = CompactLyricInput(ThemeContinuationSeedWord());
        if (string.IsNullOrWhiteSpace(seed)) return false;
        if (string.Equals(firstChapterAiOpeningSeed, seed,
                System.StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(firstChapterAiOpeningLine))
            return false;
        if (firstChapterAiOpeningPending) return true;
        if (!localAiEnabled)
        {
            firstChapterAiOpeningSeed = seed;
            firstChapterAiOpeningLine =
                GenerateThemeContinuationOpeningFallback(seed);
            return false;
        }

        var generation = ++firstChapterAiOpeningGeneration;
        firstChapterAiOpeningPending = true;
        firstChapterAiOpeningSeed = seed;
        firstChapterAiOpeningLine = "";
        status = SettingsText("正在根据主题生成第一句……",
            "WRITING LINE 01 FROM THE THEME...");
        SetLyricBuilderBossFeedback(SettingsText(
            $"主题是“{seed}”。等写手把它变成一句能唱的开场。",
            $"THE THEME IS “{seed}.” LET THE WRITER TURN IT INTO A PERFORMABLE OPENING."));
        StartCoroutine(GenerateFirstChapterAiOpening(generation, seed));
        return true;
    }

    private System.Collections.IEnumerator GenerateFirstChapterAiOpening(
        int generation, string seed)
    {
        var englishMode = UsesEnglishContent();
        var prompt = englishMode
            ? "/no_think\n" +
              "Write exactly one original English rap opening line and nothing else. " +
              "The player's unpredictable theme phrase must appear exactly as written and feel natural in the sentence. " +
              "Use one concrete image or action, conversational language, and a performable cadence. " +
              "Keep it to one short sentence with no more than two short clauses. " +
              "Do not add a title, label, quotation marks, numbering, explanation, or a second line. " +
              "Avoid generic phrases about a recording light, starting a verse, or leaving the first line to the theme.\n" +
              $"THEME PHRASE (copy exactly): {seed}\n" +
              $"DIRECTION: {CurrentLyricDirection().displayName}\n" +
              $"BEAT: {beatBpms[beatIndex]} BPM, {beatNames[beatIndex]}\n" +
              "Length: 5 to 14 words. Output the lyric line only."
            : "/no_think\n" +
              "只写一句原创中文 Rap 开场歌词，不要输出任何其他内容。" +
              "玩家输入的主题不可预测，必须原样保留主题词，并让它自然地成为句子的一部分。" +
              "句子要有一个具体画面或动作，口语化、能唱，不要像说明文字。" +
              "整句最多两个短分句，只能有一个逗号，不要重复任何分句。" +
              "不要标题、标签、引号、编号、解释或第二行。" +
              "不要使用“录音灯刚亮”“第一句话留给”“这首歌写的是”这类通用模板。\n" +
              $"主题词（必须原样出现）：{seed}\n" +
              $"方向：{CurrentLyricDirection().displayName}\n" +
              $"Beat：{beatBpms[beatIndex]} BPM，{beatNames[beatIndex]}\n" +
              "长度：10到22个汉字。只输出歌词本身。";
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions
            {
                temperature = .78f,
                num_predict = 48
            }
        };
        using (var request = CreateOllamaRequest(requestData, 20))
        {
            yield return request.SendWebRequest();
            if (generation != firstChapterAiOpeningGeneration) yield break;
            firstChapterAiOpeningPending = false;
            if (stage != Stage.Lyrics || lyricBuilderLineIndex != 0 ||
                !UsesThemeWordContinuationLyrics() ||
                !string.Equals(CompactLyricInput(
                        ThemeContinuationSeedWord()), seed,
                    System.StringComparison.OrdinalIgnoreCase))
                yield break;

            var candidate = "";
            if (request.result ==
                UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(
                        request.downloadHandler.text);
                    candidate = CleanFirstChapterAiOpening(
                        response != null ? response.response : "", seed,
                        englishMode);
                }
                catch
                {
                    candidate = "";
                }
            }

            var accepted = !string.IsNullOrWhiteSpace(candidate);
            firstChapterAiOpeningSeed = seed;
            firstChapterAiOpeningLine = accepted
                ? candidate
                : GenerateThemeContinuationOpeningFallback(seed);
            Debug.Log($"[LYRIC OPENING AI] " +
                      $"{(accepted ? "ACCEPTED" : "FALLBACK")} // " +
                      $"THEME: {seed} // LINE: {firstChapterAiOpeningLine}");
            ConfirmCurrentLyricLine();
            status = accepted
                ? SettingsText("模型已生成第一句 · 主题词已保留",
                    "AI OPENING READY · THEME PRESERVED")
                : SettingsText("模型未返回合格句子 · 已使用安全开场",
                    "AI OPENING REJECTED · USING SAFE FALLBACK");
        }
    }

    private static string CleanFirstChapterAiOpening(string raw, string seed,
        bool englishMode)
    {
        var lines = CleanAiLines(raw, 4, englishMode ? 110 : 44);
        foreach (var source in lines)
        {
            var candidate = StripFirstChapterAiOpeningPrefix(source);
            candidate = LimitFirstChapterAiOpeningClauses(candidate, seed,
                englishMode);
            if (string.IsNullOrWhiteSpace(candidate) ||
                candidate.IndexOf(seed,
                    System.StringComparison.OrdinalIgnoreCase) < 0 ||
                !GeneratedTextMatchesLanguage(candidate, englishMode))
                continue;
            if (englishMode)
            {
                var wordCount = candidate.Split(new[] { ' ', '\t' },
                    System.StringSplitOptions.RemoveEmptyEntries).Length;
                if (wordCount < 5 || wordCount > 14) continue;
            }
            else
            {
                var compactLength = candidate.Replace(" ", "").Length;
                var maxLength = Mathf.Max(24,
                    seed.Replace(" ", "").Length + 10);
                if (compactLength < 8 || compactLength > maxLength) continue;
            }
            if (string.Equals(candidate.Trim(), seed.Trim(),
                    System.StringComparison.OrdinalIgnoreCase))
                continue;
            return candidate.Trim();
        }
        return "";
    }

    private static string LimitFirstChapterAiOpeningClauses(string value,
        string seed, bool englishMode)
    {
        var candidate = (value ?? "").Trim();
        if (englishMode || string.IsNullOrWhiteSpace(candidate))
            return candidate;

        var rawClauses = candidate.Split(new[]
        {
            '，', '。', '！', '？', '；', ',', '.', '!', '?', ';'
        }, System.StringSplitOptions.RemoveEmptyEntries);
        var clauses = new System.Collections.Generic.List<string>();
        foreach (var rawClause in rawClauses)
        {
            var clause = rawClause.Trim();
            if (string.IsNullOrWhiteSpace(clause)) continue;
            var repeated = false;
            foreach (var existing in clauses)
                if (string.Equals(existing, clause,
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    repeated = true;
                    break;
                }
            if (!repeated) clauses.Add(clause);
        }
        if (clauses.Count == 0) return "";
        if (clauses.Count <= 2) return string.Join("，", clauses);

        var themeClause = clauses.FindIndex(clause =>
            clause.IndexOf(seed, System.StringComparison.OrdinalIgnoreCase) >= 0);
        var start = themeClause < 0 ? 0 : Mathf.Clamp(themeClause - 1, 0,
            clauses.Count - 2);
        return clauses[start] + "，" + clauses[start + 1];
    }

    private static string StripFirstChapterAiOpeningPrefix(string value)
    {
        var candidate = (value ?? "").Trim();
        var prefixes = new[]
        {
            "第一句：", "第一句:", "歌词：", "歌词:", "开场：", "开场:",
            "LINE 01:", "LINE 1:", "LINE:", "LYRIC:"
        };
        foreach (var prefix in prefixes)
            if (candidate.StartsWith(prefix,
                    System.StringComparison.OrdinalIgnoreCase))
                return candidate.Substring(prefix.Length).Trim();
        return candidate;
    }

    private int ThemeContinuationFlavor(string theme)
    {
        var lower = (theme ?? "").ToLowerInvariant();
        if (ContainsAnyLyricToken(lower, new[]
            { "夜", "晚", "凌晨", "午夜", "霓虹", "night", "midnight",
                "neon", "dawn" }))
            return 1;
        if (ContainsAnyLyricToken(lower, new[]
            { "路", "街", "城", "房间", "舞台", "家", "地下室", "天台",
                "road", "street", "room", "city", "stage", "home",
                "basement", "block", "rooftop" }))
            return 2;
        if (ContainsAnyLyricToken(lower, new[]
            { "痛", "爱", "怕", "怒", "孤独", "遗憾", "失去", "心",
                "pain", "love", "fear", "anger", "lonely", "lost",
                "heart", "regret" }))
            return 3;
        if (ContainsAnyLyricToken(lower, new[]
            { "光", "梦", "希望", "未来", "明天", "light", "dream",
                "hope", "future", "tomorrow", "shine" }))
            return 4;
        if (HasLyricAction(theme)) return 5;
        return 0;
    }

    private string AdaptiveFirstChapterStarter(int lineIndex,
        string previousLine)
    {
        if (UsesThemeWordContinuationLyrics())
            return ThemeContinuationStarter(lineIndex, previousLine);
        var taskIndex = Mathf.Clamp(lyricBuilderThemeBriefIndex, 0,
            briefTitles.Length - 1);
        var lower = (previousLine ?? "").ToLowerInvariant();
        if (taskIndex != 0)
        {
            var theme = GuidedTaskThemeId(taskIndex);
            if (lineIndex == 1)
            {
                if (ContainsAnyLyricToken(lower, new[]
                    { "名", "记得", "忘", "name", "remember", "forgot" }))
                    return SettingsText("沿着这个名字我们继续",
                        "CARRYING THAT NAME, WE KEEP");
                if (ContainsAnyLyricToken(lower, new[]
                    { "光", "梦", "light", "shine", "dream" }))
                    return SettingsText("守着刚才那点光我们还要",
                        "HOLDING ONTO THAT LIGHT, WE STILL");
                if (theme == "street_story")
                    return SettingsText("顺着这段往事我们继续",
                        "FOLLOWING THAT MEMORY, WE KEEP");
                if (theme == "heartbreak")
                    return SettingsText("说到这段回忆我们还是",
                        "INSIDE THAT MEMORY, WE STILL");
                if (theme == "dream")
                    return SettingsText("顺着刚才的愿望我们开始",
                        "FOLLOWING THAT DREAM, WE START TO");
            }
            else
            {
                if (ContainsAnyLyricToken(lower, new[]
                    { "声", "歌", "音乐", "sound", "voice", "song", "music" }))
                    return SettingsText("就算没人听见这声音也要",
                        "EVEN IF NOBODY HEARS THAT SOUND, WE");
                if (ContainsAnyLyricToken(lower, new[]
                    { "街", "城", "地下室", "street", "city", "basement" }))
                    return SettingsText("这地方变了但我们仍会",
                        "THIS PLACE HAS CHANGED, BUT WE STILL");
                if (theme == "street_story")
                    return SettingsText("可街区已经变了我们还要",
                        "THE BLOCK HAS CHANGED, BUT WE STILL");
                if (theme == "heartbreak")
                    return SettingsText("可故事走到这里我们必须",
                        "NOW THE STORY HAS REACHED THIS POINT, WE MUST");
                if (theme == "dream")
                    return SettingsText("就算现实追上来我们也会",
                        "EVEN WHEN REALITY CATCHES US, WE");
            }
            return GuidedTaskTemplateStart(taskIndex, lineIndex);
        }

        if (lineIndex == 1)
        {
            if (ContainsAnyLyricToken(lower, new[]
                { "光", "亮", "灯", "light", "shine" }))
                return SettingsText("守着这点旧灯光我们继续",
                    "UNDER THESE OLD LIGHTS WE KEEP");
            if (ContainsAnyLyricToken(lower, new[]
                { "名", "记得", "忘", "name", "remember", "forgot" }))
                return SettingsText("就算没人记得我们也要",
                    "EVEN IF THEY FORGOT US, WE STILL");
            var opening = FirstChapterSelectedPhrase(0);
            if (opening != null && opening.id == "sa_place_story")
                return SettingsText("就算没人记得我们也要",
                    "EVEN IF THEY FORGOT US, WE STILL");
            if (opening != null && opening.id == "sa_place_abstract")
                return SettingsText("守着这点旧灯光我们继续",
                    "UNDER THESE OLD LIGHTS WE KEEP");
            return SettingsText("在这间旧房里我们还要",
                "INSIDE THIS OLD ROOM WE STILL");
        }

        if (ContainsAnyLyricToken(lower, new[]
            { "光", "亮", "梦想", "light", "shine", "dream" }))
            return SettingsText("就算整座城市熄灯我们也会",
                "EVEN WHEN THE WHOLE CITY GOES DARK, WE");
        if (ContainsAnyLyricToken(lower, new[]
            { "声", "唱", "歌", "音乐", "sound", "voice", "sing", "music" }))
            return SettingsText("就算他们堵住门我们还要",
                "EVEN IF THEY BLOCK THE DOOR, WE STILL");
        if (ContainsAnyLyricToken(lower, new[]
            { "名", "记得", "忘", "name", "remember", "forgot" }))
            return SettingsText("被忘掉这么久我们偏要",
                "AFTER BEING FORGOTTEN THIS LONG, WE");
        return SettingsText("他们都说这里完了但我们要",
            "THEY SAY THIS PLACE IS DONE, BUT WE");
    }

    private string ThemeContinuationStarter(int lineIndex,
        string previousLine)
    {
        var theme = CompactLyricInput(ThemeContinuationSeedWord());
        if (string.IsNullOrWhiteSpace(theme))
            theme = SettingsText("这个主题", "this theme");
        var flavor = ThemeContinuationFlavor(theme);
        var previous = (previousLine ?? "").ToLowerInvariant();
        var cleanPrevious = CleanRhymeText(previousLine);
        var previousEnding = ContainsCjk(cleanPrevious)
            ? cleanPrevious.Substring(Mathf.Max(0, cleanPrevious.Length - 2))
            : CleanEnglishLastWord(cleanPrevious);
        if (string.IsNullOrWhiteSpace(previousEnding))
            previousEnding = SettingsText("上一句", "the last line");
        if (UsesEnglishContent())
        {
            if (lineIndex == 1)
            {
                if (flavor == 1)
                    return "Neon breaks in the puddles; I cross the empty block toward";
                if (flavor == 2)
                    return "Gravel turns under my shoes; every street sign points to";
                if (flavor == 3)
                    return "I lower the words I never said and turn my breathing into";
                if (flavor == 4)
                    return "The old lights stutter above me; I still look up and see";
                if (flavor == 5)
                    return "The kick keeps pushing my steps past the doorway toward";
                return "Dust falls from the speaker wall; I shape the next bar into";
            }
            if (flavor == 1)
                return "The last train disappears; the bass stays on the wall until";
            if (flavor == 2)
                return "I turn the final corner and hear the whole city answer with";
            if (flavor == 3)
                return "Dawn gets closer, but the feeling stays; I can only choose";
            if (flavor == 4)
                return "The rooftop wind cuts hard; I keep my eyes fixed on";
            if (flavor == 5)
                return "Footsteps gather outside; I turn the motion into";
            if (ContainsAnyLyricToken(previous, new[]
                { "but", "never", "can't", "cannot", "lost", "fear" }))
                return "Even after the last line landed on " + previousEnding +
                       ", I answer with";
            if (HasLyricDestination(theme))
                return "The last line landed on " + previousEnding +
                       "; the road through " + theme + " now points to";
            if (ContainsAnyLyricToken(theme.ToLowerInvariant(), new[]
                { "pain", "love", "fear", "anger", "hope", "lonely", "lost" }))
                return "From " + previousEnding + ", I go one layer deeper into " +
                       theme + " until only";
            if (HasLyricAction(theme))
                return "After " + previousEnding + ", I push " + theme +
                       " one step further and choose";
            return "The last line left me with " + previousEnding + "; " +
                   theme + " keeps moving until it becomes";
        }
        if (lineIndex == 1)
        {
            if (flavor == 1)
                return "霓虹碎在积水里，我踩着空街走向";
            if (flavor == 2)
                return "鞋底碾过碎石，每块路牌都指向";
            if (flavor == 3)
                return "把没说出口的话压低，我让呼吸变成";
            if (flavor == 4)
                return "旧灯管忽明忽暗，我抬头仍然看见";
            if (flavor == 5)
                return "鼓点推着脚步越过门口，我继续选择";
            return "音箱震落墙上的灰，我把下一句写成";
        }
        if (flavor == 1)
            return "末班车开远，低音还贴着墙面直到";
        if (flavor == 2)
            return "转过最后一个路口，我听见整座城回答";
        if (flavor == 3)
            return "天快亮了情绪还没散，我只能继续选择";
        if (flavor == 4)
            return "天台的风很硬，我还是把目光放在";
        if (flavor == 5)
            return "门外脚步越来越近，我把动作做成";
        if (ContainsAnyLyricToken(previous, new[]
            { "但", "不能", "没有", "挡", "失去", "结束" }))
            return "上一句停在" + previousEnding + "，压力还在，我还是回答";
        if (HasLyricDestination(theme))
            return "上一句停在" + previousEnding + "，这条路绕着" + theme +
                   "最后通向";
        if (ContainsAnyLyricToken(theme.ToLowerInvariant(), new[]
            { "痛", "爱", "怕", "怒", "希望", "孤独", "遗憾", "失去" }))
            return "从" + previousEnding + "继续往" + theme + "深处写，最后只剩";
        if (HasLyricAction(theme))
            return "接住" + previousEnding + "，顺着" + theme + "的方向我继续选择";
        return "上一句留下" + previousEnding + "，围着" + theme +
               "接着往下写，最后只剩";
    }

    private string[] GuidedTaskSourceLines(int taskIndex)
    {
        return GuidedTaskSourceLines(taskIndex, UsesEnglishContent());
    }

    private string[] GuidedTaskSourceLines(int taskIndex, bool english)
    {
        taskIndex = Mathf.Clamp(taskIndex, 0, briefTitles.Length - 1);
        var source = english
            ? suggestedVersesEnglish[taskIndex]
            : suggestedVerses[taskIndex];
        var lines = source.Split(new[] { '\r', '\n' },
            System.StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 0 ? lines : new[] { source };
    }

    private string GuidedTaskThemeId(int taskIndex)
    {
        taskIndex = Mathf.Clamp(taskIndex, 0, TaskPhraseThemeIds.Length - 1);
        return TaskPhraseThemeIds[taskIndex];
    }

    private LyricTemplate CurrentFirstChapterLyricTemplate()
    {
        EnsureFirstChapterLyricTemplates();
        if (lyricBuilderLineIndex < 0 || lyricBuilderLineIndex >= 4)
            return null;
        var template = firstChapterLyricTemplates[lyricBuilderLineIndex];
        if (lyricBuilderLineIndex == 0)
            template.sentenceStart = "";
        else if (lyricBuilderLineIndex < 3)
        {
            template.sentenceStart = AdaptiveFirstChapterStarter(
                lyricBuilderLineIndex,
                CompletedLyricLineText(lyricBuilderLineIndex - 1));
        }
        return template;
    }

    private void ResetFirstChapterTemplateInputs()
    {
        InvalidateFirstChapterAiOpening();
        for (var index = 0; index < firstChapterTemplateInputs.Length; index++)
        {
            firstChapterTemplateInputs[index] = "";
            firstChapterDetectedRhymeKeys[index] = "";
        }
        firstChapterLyricTemplates = null;
        firstChapterTemplateBriefIndex = -1;
    }

    private void InvalidateFirstChapterAiOpening()
    {
        firstChapterAiOpeningGeneration++;
        firstChapterAiOpeningPending = false;
        firstChapterAiOpeningLine = "";
        firstChapterAiOpeningSeed = "";
    }

    private string BuildFirstChapterTemplateLine(int lineIndex)
    {
        EnsureFirstChapterLyricTemplates();
        if (lineIndex < 0 || lineIndex >= firstChapterLyricTemplates.Length)
            return "";
        var template = firstChapterLyricTemplates[lineIndex];
        if (lineIndex == 0 && UsesFixedTaskOpeningChoice())
        {
            var selected = FirstChapterSelectedPhrase(0);
            return selected == null ? "" : DisplayedGuidedPhraseText(selected);
        }
        if (lineIndex == 0)
            return GenerateFirstChapterOpeningLine(
                firstChapterTemplateInputs[lineIndex]);
        if (lineIndex < 3)
            template.sentenceStart = AdaptiveFirstChapterStarter(lineIndex,
                CompletedLyricLineText(lineIndex - 1));
        var input = (firstChapterTemplateInputs[lineIndex] ?? "").Trim();
        if (template == null || string.IsNullOrWhiteSpace(input)) return "";
        if (template.blankType == "full_line") return input;
        return UsesEnglishContent()
            ? template.sentenceStart.TrimEnd() + " " + input
            : template.sentenceStart + input;
    }

    private string HighlightFirstChapterTemplateInput(int lineIndex,
        string line, RhymeLevel level)
    {
        if (lineIndex < 0 || lineIndex >= firstChapterTemplateInputs.Length)
            return line;
        if (level == RhymeLevel.None) return line;
        var input = (firstChapterTemplateInputs[lineIndex] ?? "").Trim();
        if (string.IsNullOrWhiteSpace(input)) return line;
        var token = input;
        if (lineIndex == 3)
        {
            var rhymeLine = BuildRhymeLine(input);
            token = string.IsNullOrWhiteSpace(rhymeLine.highlightToken)
                ? input : rhymeLine.highlightToken;
        }
        var position = line.LastIndexOf(token,
            System.StringComparison.OrdinalIgnoreCase);
        if (position < 0) return line;
        var highlighted = line.Substring(0, position) +
            "<b><color=#FF4FAE>" + line.Substring(position, token.Length) +
            "</color></b>" + line.Substring(position + token.Length);
        return highlighted;
    }

    private LyricPhrase FirstChapterScoredPhrase(int lineIndex)
    {
        if (lineIndex == 0 && UsesFixedTaskOpeningChoice())
            return FirstChapterSelectedPhrase(0);
        var input = lineIndex >= 0 && lineIndex < firstChapterTemplateInputs.Length
            ? (firstChapterTemplateInputs[lineIndex] ?? "").Trim() : "";
        if (string.IsNullOrWhiteSpace(input)) return null;
        var lower = input.ToLowerInvariant();
        string meaningReason;
        var meaningScore = FirstChapterInputMeaningScore(lineIndex, input,
            out meaningReason);
        var nonsense = meaningScore < 45;
        var absurdImage = ContainsAbsurdLyricImage(lower);
        // A strange image only earns Weird/Viral credit when it still forms a
        // readable thought. Dropping a lone object into a blank is broken
        // syntax, not originality.
        var strange = absurdImage && !nonsense;
        var rawLine = BuildFirstChapterTemplateLine(lineIndex);
        var themeId = stillAliveLyricTheme != null
            ? stillAliveLyricTheme.id
            : GuidedTaskThemeId(Mathf.Max(0, lyricBuilderThemeBriefIndex));
        return new LyricPhrase
        {
            id = "player_fill_" + lyricBuilderThemeBriefIndex + "_" +
                 lineIndex + "_" + input,
            text = rawLine,
            english = UsesEnglishContent() ? rawLine : "",
            chinese = UsesEnglishContent() ? "" : rawLine,
            type = lineIndex == 3 ? "full_line" : "ending_word",
            theme = themeId,
            mood = CurrentLyricDirection().mood,
            tag = nonsense ? "BROKEN" : strange ? "WEIRD" : "PLAYER",
            flavor = nonsense ? "BROKEN" : strange ? "ABSURD" : "NORMAL",
            themeMatch = meaningScore >= 55,
            syllables = ContainsCjk(rawLine)
                ? rawLine.Replace(" ", "").Length
                : EstimateEnglishSyllables(rawLine),
            rhyme = input,
            familyId = "player_fill_" + lyricBuilderThemeBriefIndex + "_" +
                       lineIndex,
            motifId = nonsense ? "broken" : strange ? "weird" : themeId,
            storyScore = nonsense ? 12 : strange ? 58 :
                Mathf.RoundToInt(Mathf.Lerp(64f, 86f, meaningScore / 100f)),
            emotionScore = nonsense ? 20 : strange ? 72 : 78,
            weirdScore = nonsense ? 8 : strange ? 88 : 18,
            viralScore = nonsense ? 6 : strange ? 92 : 48
        };
    }

    private bool FirstChapterHasWeirdInput()
    {
        for (var index = 0; index < firstChapterTemplateInputs.Length; index++)
        {
            var lower = (firstChapterTemplateInputs[index] ?? "")
                .ToLowerInvariant();
            string reason;
            if (ContainsAbsurdLyricImage(lower) &&
                FirstChapterInputMeaningScore(index,
                    firstChapterTemplateInputs[index], out reason) >= 45)
                return true;
        }
        return false;
    }

    private sealed class FirstChapterMeaningCheck
    {
        public int brokenCount;
        public int weakCount;
        public int firstProblemLine = -1;
        public string firstProblemInput = "";
        public string firstProblemReason = "";
        public float averageScore = 100f;
    }

    private FirstChapterMeaningCheck AnalyzeFirstChapterMeaning()
    {
        var result = new FirstChapterMeaningCheck();
        var scoreTotal = 0f;
        var scored = 0;
        for (var lineIndex = 0; lineIndex < firstChapterTemplateInputs.Length;
             lineIndex++)
        {
            var input = (firstChapterTemplateInputs[lineIndex] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(input)) continue;
            string reason;
            var score = FirstChapterInputMeaningScore(lineIndex, input,
                out reason);
            scoreTotal += score;
            scored++;
            if (score < 45)
            {
                result.brokenCount++;
                if (result.firstProblemLine < 0)
                {
                    result.firstProblemLine = lineIndex;
                    result.firstProblemInput = input;
                    result.firstProblemReason = reason;
                }
            }
            else if (score < 62)
            {
                result.weakCount++;
                if (result.firstProblemLine < 0)
                {
                    result.firstProblemLine = lineIndex;
                    result.firstProblemInput = input;
                    result.firstProblemReason = reason;
                }
            }
        }
        if (scored > 0) result.averageScore = scoreTotal / scored;
        return result;
    }

    private int FirstChapterInputMeaningScore(int lineIndex, string input,
        out string reason)
    {
        reason = "";
        var compact = CompactLyricInput(input);
        if (string.IsNullOrEmpty(compact))
        {
            reason = "empty";
            return 0;
        }
        if (LooksLikeRepeatedLyricInput(compact))
        {
            reason = "repeated";
            return 5;
        }
        if (LooksLikeKeyboardMash(compact))
        {
            reason = "keyboard";
            return 5;
        }

        var lower = compact.ToLowerInvariant();
        var objectOnly = IsStandaloneAbsurdObject(lower);
        // In theme-word continuation mode line 01 is deliberately a seed, not
        // a completed thought. Any readable word is valid because the
        // generated sentence gives that word its grammatical job.
        if (UsesThemeWordContinuationLyrics() && lineIndex == 0)
            return 88;
        if (lineIndex == 3)
        {
            var length = ContainsCjk(compact)
                ? compact.Length : CountLyricWords(compact);
            if (objectOnly || length < (ContainsCjk(compact) ? 4 : 3))
            {
                reason = objectOnly ? "object" : "too_short";
                return 22;
            }
            if (HasLyricAction(compact)) return 88;
            if (length >= (ContainsCjk(compact) ? 8 : 5))
            {
                reason = "vague";
                return 60;
            }
            reason = "no_action";
            return 38;
        }

        if (objectOnly)
        {
            reason = "object";
            return 18;
        }

        if (!ContainsCjk(compact) && CountLyricWords(compact) <= 2 &&
            !HasEnglishVowel(compact))
        {
            reason = "keyboard";
            return 8;
        }
        if (lyricBuilderThemeBriefIndex > 0 && lineIndex < 3)
            return 84;
        return 74;
    }

    private string FirstChapterLineMeaningFeedback(int lineIndex)
    {
        if (lineIndex < 0) return "";
        var input = (firstChapterTemplateInputs[lineIndex] ?? "").Trim();
        string reason;
        if (FirstChapterInputMeaningScore(lineIndex, input, out reason) >= 45)
            return "";
        return BuildFirstChapterMeaningRoast(lineIndex, input, reason, false);
    }

    private string BuildFirstChapterMeaningRoast(int lineIndex, string input,
        string reason, bool finalReview)
    {
        var quoted = ShortLyricQuote(input);
        string roast;
        switch (reason)
        {
            case "repeated":
                roast = SettingsText(
                    "同一个字按很多遍，也不会自己长出故事。",
                    "REPEATING ONE KEY DOESN'T MAKE IT GROW A STORY.");
                break;
            case "keyboard":
                roast = SettingsText(
                    "键盘可能有情绪，但这串字还不是歌词。",
                    "THE KEYBOARD MAY HAVE FEELINGS. THAT STRING ISN'T A LYRIC YET.");
                break;
            case "object":
                roast = SettingsText(
                    "“" + quoted + "”可以进歌里，但你得先告诉我它来干什么。现在只是被塞进了空格。",
                    "\"" + quoted.ToUpperInvariant() +
                    "\" CAN BE IN THE SONG, BUT GIVE IT A JOB. RIGHT NOW IT IS JUST STUCK IN THE BLANK.");
                break;
            case "too_short":
                roast = SettingsText(
                    "“" + quoted + "”还不是一句话。至少让我听见谁在做什么。",
                    "\"" + quoted.ToUpperInvariant() +
                    "\" ISN'T A LINE YET. LET ME HEAR WHO IS DOING WHAT.");
                break;
            default:
                roast = SettingsText(
                    "第" + (lineIndex + 1) + "句接不上前半句。你是在填空，不是在表达。",
                    "LINE " + (lineIndex + 1) +
                    " DOESN'T CONNECT TO ITS START. YOU FILLED A BLANK WITHOUT SAYING ANYTHING.");
                break;
        }
        if (!finalReview) return roast;
        return SettingsText("停一下。", "HOLD UP. ") + roast;
    }

    private static bool ContainsAbsurdLyricImage(string value)
    {
        return ContainsAnyLyricToken(value, new[]
        {
            "冰箱", "泡面", "马桶", "烤面包", "微波炉", "洗衣机",
            "refrigerator", "fridge", "toaster", "ramen", "toilet",
            "microwave", "washingmachine"
        });
    }

    private static bool IsStandaloneAbsurdObject(string value)
    {
        var compact = CompactLyricInput(value).ToLowerInvariant();
        var objects = new[]
        {
            "冰箱", "泡面", "马桶", "烤面包机", "微波炉", "洗衣机",
            "香蕉", "牙刷", "袜子", "土豆", "桌子",
            "refrigerator", "fridge", "toaster", "ramen", "toilet",
            "microwave", "banana", "toothbrush", "sock", "potato", "table"
        };
        for (var index = 0; index < objects.Length; index++)
            if (compact == objects[index]) return true;
        return false;
    }

    private static bool HasLyricAction(string value)
    {
        return ContainsAnyLyricToken(value.ToLowerInvariant(), new[]
        {
            "发光", "活着", "坚持", "创作", "唱", "写", "战斗", "回来",
            "站", "继续", "重来", "翻身", "听见", "走下去", "撑下去",
            "开口", "呼吸", "存在", "醒来", "证明", "拒绝", "守", "取消",
            "赢", "变", "爱", "说", "吼", "跳", "跑", "烧", "冲", "闯",
            "做", "让", "看", "等", "熬", "扛", "长大", "成功", "留下",
            "shine", "live", "survive", "create", "write", "fight", "rise",
            "return", "stand", "keep", "sing", "breathe", "prove", "refuse",
            "hold", "cancel", "make", "build", "hear"
        });
    }

    private static bool HasLyricDestination(string value)
    {
        var lower = value.ToLowerInvariant();
        if (ContainsAnyLyricToken(lower, new[]
        {
            "远方", "街头", "街上", "耳边", "耳朵", "人群", "城市", "门外",
            "世界", "天亮", "明天", "舞台", "地下", "所有人", "他们", "你们",
            "心里", "夜里", "尽头", "角落", "四方", "现场", "每个地方",
            "月亮", "天空", "宇宙", "星空", "云端", "未来", "家乡", "屋顶", "巷口", "电台",
            "屏幕", "海边", "山顶", "对岸",
            "world", "space", "universe", "galaxy", "street", "crowd", "city", "stage", "outside", "ears",
            "people", "everyone", "tomorrow", "night", "basement", "room"
        })) return true;
        if (!ContainsCjk(value)) return CountLyricWords(value) > 0;
        var last = value[value.Length - 1];
        return "里外上下边方处间前后中旁口头".IndexOf(last) >= 0;
    }

    private static string CompactLyricInput(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = "";
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (char.IsLetterOrDigit(character) || ContainsCjk(character.ToString()))
                result += character;
            else if (char.IsWhiteSpace(character) && result.Length > 0 &&
                     result[result.Length - 1] != ' ')
                result += ' ';
        }
        return result.Trim();
    }

    private static bool LooksLikeRepeatedLyricInput(string value)
    {
        var compact = value.Replace(" ", "");
        if (compact.Length < 3) return false;
        var first = compact[0];
        for (var index = 1; index < compact.Length; index++)
            if (compact[index] != first) return false;
        return true;
    }

    private static bool LooksLikeKeyboardMash(string value)
    {
        var lower = value.ToLowerInvariant().Replace(" ", "");
        return ContainsAnyLyricToken(lower, new[]
        {
            "asdf", "qwer", "zxcv", "hjkl", "jkljkl", "12345",
            "测试测试", "随便随便"
        });
    }

    private static bool ContainsAnyLyricToken(string value, string[] tokens)
    {
        for (var index = 0; index < tokens.Length; index++)
            if (value.Contains(tokens[index])) return true;
        return false;
    }

    private static int CountLyricWords(string value)
    {
        return (value ?? "").Split(new[] { ' ', '\t' },
            System.StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static bool HasEnglishVowel(string value)
    {
        var lower = value.ToLowerInvariant();
        return lower.IndexOfAny(new[] { 'a', 'e', 'i', 'o', 'u', 'y' }) >= 0;
    }

    private static string ShortLyricQuote(string value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length <= 16 ? trimmed : trimmed.Substring(0, 16) + "…";
    }

    private SongThemeData BuildFirstChapterGuidedTheme(int taskIndex)
    {
        taskIndex = Mathf.Clamp(taskIndex, 0, briefTitles.Length - 1);
        if (taskIndex > 0) return BuildGuidedTaskLyricTheme(taskIndex);
        var verses = new[]
        {
            BuildFirstChapterVerse("place", "告诉别人这里是什么地方",
                0, new[]
                {
                    GuidedPhrase("sa_place_real", "This basement is still standing",
                        "这个地下室还没有倒下", "REAL", 88, 64, 8, 48),
                    GuidedPhrase("sa_place_story", "Nobody remembers our name",
                        "没人记得我们的名字", "STORY", 92, 68, 12, 54),
                    GuidedPhrase("sa_place_abstract", "The old lights are still waiting",
                        "旧的灯光还在等待", "ABSTRACT", 84, 76, 44, 70)
                }),
            BuildFirstChapterVerse("action", "告诉他们这里正在发生什么",
                1, new[]
                {
                    GuidedPhrase("sa_action_persist", "We keep creating",
                        "我们继续创作", "PERSIST", 92, 70, 6, 46),
                    GuidedPhrase("sa_action_work", "I write through the night",
                        "我整夜写歌", "WORK", 88, 76, 12, 54),
                    GuidedPhrase("sa_action_abstract", "I feed the mic ramen",
                        "我给麦克风喂泡面", "ABSTRACT", 64, 68, 84, 92)
                }),
            BuildFirstChapterVerse("conflict", "说出我们遇到的阻力",
                1, new[]
                {
                    GuidedPhrase("sa_conflict_real", "They said we were finished",
                        "他们说我们完了", "REAL", 92, 78, 8, 52),
                    GuidedPhrase("sa_conflict_defiant", "We refuse to shut down",
                        "我们拒绝关门", "DEFIANT", 90, 86, 14, 64),
                    GuidedPhrase("sa_conflict_funny", "The landlord wants a feature",
                        "房东想来 Feat", "FUNNY", 72, 72, 78, 94)
                }),
            BuildFirstChapterVerse("ending", "留下一句能被记住的态度",
                2, new[]
                {
                    GuidedPhrase("sa_end_fire", "We are still here",
                        "我们还在", "FIRE", 94, 88, 5, 56),
                    GuidedPhrase("sa_end_challenge", "They will hear us",
                        "他们会听见我们", "CHALLENGE", 92, 84, 10, 66),
                    GuidedPhrase("sa_end_abstract", "The funeral is cancelled",
                        "葬礼取消了", "ABSTRACT", 86, 84, 66, 94)
                })
        };

        return new SongThemeData
        {
            id = "still_alive",
            title = SettingsText("还活着", "STILL ALIVE"),
            description = SettingsText("证明这个厂牌还没死。",
                "Prove this label is not dead."),
            directions = new[]
            {
                new RapDirectionData
                {
                    id = "guided",
                    displayName = SettingsText("厂牌复活", "LABEL REVIVAL"),
                    description = SettingsText("地点、行动、冲突、态度。",
                        "Place, action, conflict, attitude."),
                    mood = SettingsText("坚定", "DEFIANT"),
                    keywords = UsesEnglishContent()
                        ? new[] { "basement", "label", "alive", "sound" }
                        : new[] { "地下室", "厂牌", "活着", "声音" },
                    verses = verses
                }
            }
        };
    }

    private SongThemeData BuildGuidedTaskLyricTheme(int taskIndex)
    {
        taskIndex = Mathf.Clamp(taskIndex, 1, briefTitles.Length - 1);
        var themeId = TaskPhraseThemeIds[Mathf.Clamp(taskIndex, 0,
            TaskPhraseThemeIds.Length - 1)];
        var mood = UsesEnglishContent()
            ? briefMoodsEnglish[taskIndex] : briefMoods[taskIndex];
        var openings = new List<LyricPhrase>
        {
            GuidedTaskSourcePhrase(taskIndex, 0, "CORE", 92, 8, 52)
        };

        // Keep the opening choices connected to the task's broad theme while
        // ensuring the first card always quotes this job's own reference
        // verse. The database supplies alternate angles, just as it did in the
        // old Phrase Rush flow.
        if (EnsurePhraseDatabaseLoaded())
        {
            for (var index = 0; index < phraseDatabase.phrases.Length &&
                 openings.Count < 3; index++)
            {
                var record = phraseDatabase.phrases[index];
                if (record.themeId != themeId || record.role != "OPENING" ||
                    !record.themeMatch) continue;
                var phrase = PhraseFromDatabaseRecord(record, "OPENING",
                    mood, openings.Count - 1, 0);
                if (openings.Exists(item =>
                        string.Equals(item.id, phrase.id,
                            System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(DisplayedGuidedPhraseText(item),
                            DisplayedGuidedPhraseText(phrase),
                            System.StringComparison.OrdinalIgnoreCase)))
                    continue;
                phrase.theme = GuidedTaskThemeId(taskIndex);
                phrase.motifId = phrase.theme;
                openings.Add(phrase);
            }
        }
        for (var sourceLine = 1; openings.Count < 3 && sourceLine < 4;
             sourceLine++)
            openings.Add(GuidedTaskSourcePhrase(taskIndex, sourceLine,
                sourceLine == 1 ? "STORY" : "TURN",
                86 - sourceLine * 2, 12 + sourceLine * 6,
                50 + sourceLine * 8));

        var verses = new[]
        {
            BuildFirstChapterVerse("opening", "选择一个属于这次任务的开场",
                0, openings),
            BuildFirstChapterVerse("action", "顺着开场把故事往前推",
                1, new LyricPhrase[0]),
            BuildFirstChapterVerse("conflict", "把这首歌的压力说出来",
                1, new LyricPhrase[0]),
            BuildFirstChapterVerse("ending", "用自己的整句收尾",
                2, new LyricPhrase[0])
        };
        return new SongThemeData
        {
            id = GuidedTaskThemeId(taskIndex),
            title = UsesEnglishContent()
                ? briefTitlesEnglish[taskIndex] : briefTitles[taskIndex],
            description = UsesEnglishContent()
                ? briefsEnglish[taskIndex] : briefs[taskIndex],
            directions = new[]
            {
                new RapDirectionData
                {
                    id = "guided_task_" + taskIndex,
                    displayName = SettingsText("任务写作", "GUIDED JOB"),
                    description = SettingsText(
                        "开场、推进、压力、收尾。",
                        "Opening, movement, pressure, ending."),
                    mood = mood,
                    keywords = UsesEnglishContent()
                        ? new[] { keywordsEnglish[taskIndex],
                            briefMoodsEnglish[taskIndex] }
                        : new[] { keywords[taskIndex], briefMoods[taskIndex] },
                    verses = verses
                }
            }
        };
    }

    private LyricPhrase GuidedTaskSourcePhrase(int taskIndex,
        int sourceLineIndex, string tag, int story, int weird, int viral)
    {
        var englishLines = GuidedTaskSourceLines(taskIndex, true);
        var chineseLines = GuidedTaskSourceLines(taskIndex, false);
        var english = englishLines[Mathf.Clamp(sourceLineIndex, 0,
            englishLines.Length - 1)].Trim();
        var chinese = chineseLines[Mathf.Clamp(sourceLineIndex, 0,
            chineseLines.Length - 1)].Trim();
        var displayed = UsesEnglishContent() ? english : chinese;
        var themeId = GuidedTaskThemeId(taskIndex);
        return new LyricPhrase
        {
            id = "guided_task_" + taskIndex + "_line_" + sourceLineIndex,
            text = displayed,
            english = english,
            chinese = chinese,
            type = "line",
            theme = themeId,
            mood = UsesEnglishContent()
                ? briefMoodsEnglish[taskIndex] : briefMoods[taskIndex],
            tag = tag,
            flavor = "NORMAL",
            themeMatch = true,
            syllables = ContainsCjk(displayed)
                ? displayed.Replace(" ", "").Length
                : EstimateEnglishSyllables(displayed),
            rhyme = LastLyricWord(displayed),
            familyId = "guided_task_" + taskIndex + "_" + sourceLineIndex,
            motifId = themeId,
            storyScore = story,
            emotionScore = 76,
            weirdScore = weird,
            viralScore = viral
        };
    }

    private string DisplayedGuidedPhraseText(LyricPhrase phrase)
    {
        if (phrase == null) return "";
        return UsesEnglishContent()
            ? string.IsNullOrWhiteSpace(phrase.english)
                ? phrase.text : phrase.english
            : string.IsNullOrWhiteSpace(phrase.chinese)
                ? phrase.text : phrase.chinese;
    }

    private VerseData BuildFirstChapterVerse(string phase, string purpose,
        int phraseType, IList<LyricPhrase> phrases)
    {
        var verse = new VerseData
        {
            phase = phase,
            purpose = SettingsText(purpose,
                phase == "place" ? "DEFINE THE PLACE" :
                phase == "opening" ? "CHOOSE THE OPENING" :
                phase == "action" ? "SHOW THE ACTION" :
                phase == "conflict" ? "ADD CONFLICT" : "LAND THE ENDING")
        };
        var target = phraseType == 0 ? verse.openings :
            phraseType == 1 ? verse.actions : verse.endings;
        for (var index = 0; index < phrases.Count; index++)
            target.Add(phrases[index]);
        return verse;
    }

    private static LyricPhrase GuidedPhrase(string id, string english,
        string chinese, string tag, int story, int emotion, int weird, int viral)
    {
        return new LyricPhrase
        {
            id = id,
            text = english,
            english = english,
            chinese = chinese,
            type = "line",
            theme = "still_alive",
            mood = "defiant",
            tag = tag,
            flavor = tag == "ABSTRACT" || tag == "FUNNY" ? "ABSURD" : "NORMAL",
            themeMatch = true,
            syllables = EstimateEnglishSyllables(english),
            rhyme = LastLyricWord(english),
            familyId = id,
            motifId = "still_alive",
            storyScore = story,
            emotionScore = emotion,
            weirdScore = weird,
            viralScore = viral
        };
    }

    private List<LyricPhrase> FirstChapterPhraseList(int lineIndex)
    {
        var verse = CurrentLyricDirection().verses[Mathf.Clamp(lineIndex, 0, 3)];
        var phraseType = FirstChapterPhraseType(lineIndex);
        return phraseType == 0 ? verse.openings :
            phraseType == 1 ? verse.actions : verse.endings;
    }

    private LyricPhrase FirstChapterSelectedPhrase(int lineIndex)
    {
        var phraseType = FirstChapterPhraseType(lineIndex);
        var phraseIndex = PhraseIndexAt(lineIndex, phraseType);
        var phrases = FirstChapterPhraseList(lineIndex);
        return phraseIndex >= 0 && phraseIndex < phrases.Count
            ? phrases[phraseIndex] : null;
    }

    private void SpawnFirstChapterChoiceCards()
    {
        lyricRushCards.Clear();
        if (LyricBuilderAllLinesConfirmed()) return;
        var phraseType = FirstChapterPhraseType(lyricBuilderLineIndex);
        var phrases = FirstChapterPhraseList(lyricBuilderLineIndex);
        var lanes = new[] { .02f, .50f, .98f };
        for (var index = 0; index < Mathf.Min(3, phrases.Count); index++)
        {
            lyricRushCards.Add(new LyricRushCard
            {
                id = ++lyricRushNextCardId,
                phraseType = phraseType,
                phraseIndex = index,
                normalizedX = lanes[index],
                normalizedY = .02f,
                speed = .105f
            });
        }
    }

    private void DrawFirstChapterChoiceStream()
    {
        // V8's opening-choice content belongs to the large left CRT
        // (source X 50..630). The previous V7 coordinates extended through
        // the adjacent status wells and across the hardware knob.
        var goalScreen = LyricPlateRect(50f, 317f, 580f, 66f);
        DrawLyricBakedScreenContent(goalScreen, beatIce);
        DrawPinnedLabel(new Rect(goalScreen.x + 18f, goalScreen.y + 10f,
                goalScreen.width - 36f, 22f),
            lyricBuilderThemeBriefIndex == 0
                ? SettingsText("这一句怎么开始？ // 交代地点",
                    "HOW DOES THE VERSE BEGIN? // SET THE PLACE")
                : SettingsText("这一句怎么开始？ // 任务开场",
                    "HOW DOES THE VERSE BEGIN? // JOB OPENING"),
            BuilderStyle(9, TextAnchor.MiddleLeft, false), beatIce);
        DrawPinnedLabel(new Rect(goalScreen.x + 18f, goalScreen.y + 31f,
                goalScreen.width - 36f, goalScreen.height - 40f),
            SettingsText("从三句里选一个，直接作为这次任务的第一句。",
                "CHOOSE ONE OF THREE AS THIS JOB'S OPENING LINE."),
            BuilderStyle(12, TextAnchor.MiddleLeft, true),
            new Color(.86f, .80f, .88f));

        var phrases = FirstChapterPhraseList(0);
        var phraseType = FirstChapterPhraseType(0);
        for (var index = 0; index < Mathf.Min(3, phrases.Count); index++)
        {
            var cardRect = LyricPlateRect(70f,
                452f + index * 72f, 540f, 62f);
            if (!DrawLyricRushCard(cardRect, phrases[index], phraseType, index) ||
                bossLyricAiPending)
                continue;
            SetLyricRhymePopupAnchor(cardRect.center);
            SelectLyricPhrase(phraseType, index);
            break;
        }

        var countWell = LyricPlateRect(70f, 698f, 250f, 58f);
        DrawLyricBakedScreenContent(countWell, lyricConsolePurple);
        DrawPinnedLabel(countWell,
            SettingsText("三选一", "PICK 1 OF 3"),
            BuilderStyle(10, TextAnchor.MiddleCenter, false),
            lyricConsolePurpleBright);
        var noteWell = LyricPlateRect(335f, 698f, 275f, 58f);
        DrawLyricBakedScreenContent(noteWell, beatIce);
        DrawPinnedLabel(noteWell,
            SettingsText("点击后直接进入第二句", "CLICK TO CONTINUE TO LINE 02"),
            BuilderStyle(10, TextAnchor.MiddleCenter, true),
            new Color(.76f, .92f, .94f));
        tutorialLyricsTextRect = TutorialContentRect(
            LyricPlateRect(50f, 270f, 580f, 520f));
        GUI.color = Color.white;
    }

    private void DrawFirstChapterFillStream()
    {
        var template = CurrentFirstChapterLyricTemplate();
        if (template == null) return;
        var chute = LyricPlateRect(35f, 270f, 820f, 500f);
        tutorialLyricsTextRect = TutorialContentRect(chute);

        var settingFirstRhyme = lyricBuilderLineIndex == 0;
        var producerContinuationMode = UsesThemeWordContinuationLyrics();
        var producerSeedLine = settingFirstRhyme && producerContinuationMode;
        var producerCueLine = producerContinuationMode &&
                              lyricBuilderLineIndex > 0 &&
                              lyricBuilderLineIndex < 3;
        var currentDraftInput = (firstChapterTemplateInputs[
            lyricBuilderLineIndex] ?? "").Trim();
        var generatedFirstLine = settingFirstRhyme
            ? producerSeedLine
                ? PreviewThemeContinuationOpeningLine(currentDraftInput)
                : GenerateFirstChapterOpeningLine(currentDraftInput)
            : "";
        var previousLine = settingFirstRhyme
            ? (string.IsNullOrWhiteSpace(generatedFirstLine)
                ? producerSeedLine
                    ? SettingsText("先输入一个词，确认这段 Verse 的主题",
                        "TYPE ONE WORD TO SET THIS VERSE'S THEME")
                    : SettingsText("先输入一个结尾词，第一句会在这里生成",
                        "TYPE AN END WORD — LINE 01 WILL APPEAR HERE")
                : generatedFirstLine)
            : CompletedLyricLineText(lyricBuilderLineIndex - 1);
        var cleanPreviousLine = CleanRhymeText(previousLine);
        var previousEnding = ContainsCjk(cleanPreviousLine)
            ? cleanPreviousLine.Substring(Mathf.Max(0,
                cleanPreviousLine.Length - 2))
            : CleanEnglishLastWord(cleanPreviousLine);
        var targetRhymeKey = FirstChapterExpectedRhymeKey(
            lyricBuilderLineIndex);

        var previousRect = LyricPlateRect(50f, 290f, 580f, 90f);
        DrawLyricBakedScreenContent(previousRect, lyricConsolePurple);
        var previousHeaderStyle = BuilderStyle(13,
            TextAnchor.MiddleLeft, false);
        previousHeaderStyle.padding = new RectOffset(0, 0, 0, 0);
        previousHeaderStyle.fontStyle = FontStyle.Bold;
        DrawPinnedLabel(new Rect(previousRect.x + 14f, previousRect.y + 4f,
                180f, 22f), settingFirstRhyme
                ? producerSeedLine
                    ? SettingsText("主题确认", "THEME LOCKED")
                    : SettingsText("已选句头", "SELECTED STARTER")
                : SettingsText("上一句", "LAST LINE"),
            previousHeaderStyle,
            lyricConsolePurpleBright);
        var previousDisplay = previousLine;
        var previousStyle = BuilderStyle(15, TextAnchor.MiddleCenter, false);
        previousStyle.padding = new RectOffset(0, 0, 0, 0);
        previousStyle.alignment = TextAnchor.MiddleCenter;
        previousStyle.richText = true;
        if (!settingFirstRhyme)
        {
            var previousLineIndex = lyricBuilderLineIndex - 1;
            previousDisplay = HighlightFirstChapterTemplateInput(
                previousLineIndex, previousLine,
                AdjacentRhymeLevelForLine(previousLineIndex));
        }
        else
        {
            var endingPosition = string.IsNullOrWhiteSpace(previousEnding) ? -1 :
                previousDisplay.LastIndexOf(previousEnding,
                    System.StringComparison.OrdinalIgnoreCase);
            if (endingPosition >= 0)
                previousDisplay = previousDisplay.Substring(0, endingPosition) +
                    "<color=#FF5EAD><b>" + previousDisplay.Substring(
                        endingPosition, previousEnding.Length) + "</b></color>" +
                    previousDisplay.Substring(endingPosition +
                                              previousEnding.Length);
        }
        DrawPinnedLabel(new Rect(previousRect.x + 14f, previousRect.y + 26f,
                previousRect.width - 28f, 25f), previousDisplay,
            previousStyle, new Color(.95f, .92f, .96f));

        // Locate the visible centre of the final word inside the centred
        // previous-line label. The rhyme cable must grow from that word—not
        // from the separate LAST ENDING readout on the right.
        var previousTextWidth = previousStyle.CalcSize(
            new GUIContent(cleanPreviousLine)).x;
        var previousEndingWidth = previousStyle.CalcSize(
            new GUIContent(previousEnding)).x;
        var previousEndingAnchorX = Mathf.Clamp(
            previousRect.center.x + previousTextWidth * .5f -
            previousEndingWidth * .5f,
            previousRect.x + 32f, previousRect.xMax - 32f);
        var previousEndingAnchorY = previousRect.y + 52f;

        var endingChip = LyricPlateRect(645f, 299f, 188f, 108f);
        DrawLyricBakedScreenContent(endingChip, lyricConsolePurple);
        GUI.color = new Color(lyricConsolePurple.r, lyricConsolePurple.g,
            lyricConsolePurple.b, .38f);
        GUI.DrawTexture(new Rect(endingChip.x - 5f, endingChip.y + 6f,
            1f, endingChip.height - 12f), whiteTexture);
        GUI.color = Color.white;
        var endingHeaderStyle = BuilderStyle(8, TextAnchor.MiddleCenter, false);
        endingHeaderStyle.wordWrap = false;
        endingHeaderStyle.clipping = TextClipping.Clip;
        endingHeaderStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(endingChip.x + 9f, endingChip.y + 7f,
            endingChip.width - 18f, 13f),
            producerContinuationMode
                ? SettingsText("主题词", "THEME WORD")
                : settingFirstRhyme
                    ? SettingsText("你的结尾词", "YOUR END WORD")
                    : SettingsText("上一韵脚", "LAST ENDING"),
            endingHeaderStyle,
            lyricConsolePurpleBright);
        var endingStyle = BuilderStyle(11, TextAnchor.MiddleCenter, false);
        endingStyle.wordWrap = false;
        endingStyle.clipping = TextClipping.Clip;
        endingStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(endingChip.x + 9f, endingChip.y + 28f,
                endingChip.width - 18f, 24f),
            producerContinuationMode
                ? (string.IsNullOrWhiteSpace(ThemeContinuationSeedWord())
                    ? SettingsText("等待输入", "WAITING")
                    : ThemeContinuationSeedWord())
                : settingFirstRhyme
                    ? (string.IsNullOrWhiteSpace(currentDraftInput)
                        ? SettingsText("等待输入", "WAITING")
                        : currentDraftInput)
                    : previousEnding,
            endingStyle, new Color(.86f, .75f, 1f));

        var templateRect = LyricPlateRect(50f, 383f, 580f, 45f);
        DrawLyricBakedScreenContent(templateRect, lyricConsolePurple);
        var templateText = settingFirstRhyme
            ? producerSeedLine
                ? SettingsText("输入一个词，确认这段 Verse 的主题",
                    "ENTER ONE WORD TO SET THIS VERSE'S THEME")
                : SettingsText("输入句尾词，系统将围绕它生成完整第一句",
                    "ENTER THE END WORD — LINE 01 WILL BE BUILT AROUND IT")
            : producerCueLine
                ? AdaptiveFirstChapterStarter(lyricBuilderLineIndex,
                      CompletedLyricLineText(lyricBuilderLineIndex - 1)) +
                  SettingsText("  ______", "  ______")
            : template.blankType != "full_line"
                ? template.sentenceStart + SettingsText("  ______", "  ______")
            : SettingsText("最后一句，用你自己的话收尾。",
                "LAST LINE—END IT IN YOUR OWN WORDS.");
        var templateStyle = BuilderStyle(15, TextAnchor.MiddleLeft, false);
        templateStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(templateRect.x + 14f, templateRect.y + 2f,
                templateRect.width - 28f, templateRect.height - 4f), templateText,
            templateStyle, new Color(.89f, .82f, 1f));

        var inputPanel = LyricPlateRect(50f, 443f, 580f, 287f);
        DrawLyricBakedScreenContent(inputPanel, beatIce);
        var rhymePanel = LyricPlateRect(645f, 443f, 188f, 160f);
        // Give the Chinese pixel font a full line box. The previous 18 px
        // source-height became too short after the page scale and clipped the
        // lower strokes of characters such as “最” and “句”.
        DrawPinnedLabel(new Rect(inputPanel.x + 14f, inputPanel.y + 3f,
                inputPanel.width - 28f, 28f),
            template.blankType == "full_line"
                ? SettingsText("你的最后一句", "YOUR LAST LINE")
                : settingFirstRhyme
                    ? producerSeedLine
                        ? SettingsText("主题词", "THEME WORD")
                        : SettingsText("第一句结尾词", "LINE 01 END WORD")
                    : producerCueLine
                        ? SettingsText("填写最后一个词", "FILL THE FINAL WORD")
                        : SettingsText("写下你的结尾", "WRITE YOUR ENDING"),
            BuilderStyle(11, TextAnchor.MiddleLeft, false),
            new Color(.92f, .52f, .73f));

        // Build a real inset writing slot inside the large CRT. Keeping the
        // editable control separate from the surrounding screen gives the
        // player a clear place to type and restores the layered console detail
        // from the visual design.
        var fullLineInput = template.blankType == "full_line";
        var inputWell = new Rect(inputPanel.x + 26f, inputPanel.y + 58f,
            inputPanel.width - 52f, 100f);
        var inputFocused = GUI.GetNameOfFocusedControl() ==
                           "FIRST_CHAPTER_LYRIC_INPUT";
        DrawFirstChapterInputWell(inputWell, inputFocused, false);
        DrawFirstChapterRhymeConnector(previousEndingAnchorX,
            previousEndingAnchorY, inputWell,
            !settingFirstRhyme && !string.IsNullOrWhiteSpace(previousEnding));

        var inputRect = new Rect(inputWell.x + 8f, inputWell.y + 7f,
            inputWell.width - 16f, inputWell.height - 14f);
        var inputStyle = BuilderStyle(template.blankType == "full_line" ? 20 : 24,
            template.blankType == "full_line"
                ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft,
            fullLineInput);
        inputStyle.normal.background = null;
        inputStyle.focused.background = null;
        inputStyle.active.background = null;
        inputStyle.normal.textColor = new Color(.90f, .84f, .91f);
        inputStyle.focused.textColor = Color.white;
        // An empty Unity TextField positions its caret from padding.top, while
        // entered text honours MiddleLeft. Derive the vertical padding from
        // the actual field and font heights so both states use one baseline.
        var inputLineHeight = Mathf.Max(inputStyle.lineHeight,
            inputStyle.fontSize + 2f);
        var centeredInputPadding = Mathf.Max(0, Mathf.RoundToInt(
            (inputRect.height - inputLineHeight) * .5f));
        inputStyle.padding = fullLineInput
            ? new RectOffset(14, 14, 10, 8)
            : new RectOffset(14, 14, centeredInputPadding,
                centeredInputPadding);
        GUI.SetNextControlName("FIRST_CHAPTER_LYRIC_INPUT");
        var inputEventType = Event.current.type;
        var inputEventCharacter = Event.current.character;
        var previous = firstChapterTemplateInputs[lyricBuilderLineIndex] ?? "";
        var updated = template.blankType == "full_line"
            ? GUI.TextArea(inputRect, previous, 72, inputStyle)
            : GUI.TextField(inputRect, previous, 24, inputStyle);
        updated = updated.Replace('\r', ' ').Replace('\n', ' ');
        if (!string.Equals(previous, updated))
        {
            if (lyricBuilderLineIndex == 0 &&
                UsesThemeWordContinuationLyrics())
                InvalidateFirstChapterAiOpening();
            firstChapterTemplateInputs[lyricBuilderLineIndex] = updated;
            firstChapterDetectedRhymeKeys[lyricBuilderLineIndex] = "";
            var line = lyricBuilderLines[lyricBuilderLineIndex];
            line.confirmed = false;
            line.rawLine = "";
            InvalidateLyricBuilderPolish();
            SyncLyricsFromBuilder();
            RebuildLyricRhymeProgress();
        }

        var typedKey = FirstChapterInputRhymeKey(lyricBuilderLineIndex);
        var endingRhymeHit = !string.IsNullOrWhiteSpace(targetRhymeKey) &&
                             FirstChapterRhymeKeysMatch(typedKey,
                                 targetRhymeKey);
        var liveHit = endingRhymeHit;
        DrawReactiveInputFx("FIRST_CHAPTER_LYRIC_INPUT", inputRect,
            inputStyle, previous, updated, inputEventType,
            inputEventCharacter, beatIce, liveHit);
        if (lyricLiveRhymeSoundLine != lyricBuilderLineIndex)
        {
            lyricLiveRhymeSoundLine = lyricBuilderLineIndex;
            lyricLiveRhymeSoundHit = false;
        }
        if (liveHit && !lyricLiveRhymeSoundHit)
        {
            lyricLiveRhymeSoundHit = true;
            lyricRhymePopupText = "RHYME +5";
            lyricRhymeBonusPopupUntil = Time.unscaledTime + .9f;
            PlayLyricRhymeHitSfx(Mathf.Max(1, lyricRhymeChain + 1));
        }
        else if (!liveHit)
            lyricLiveRhymeSoundHit = false;
        var typedValue = (firstChapterTemplateInputs[lyricBuilderLineIndex] ??
                          "").Trim();
        var typedEnding = producerContinuationMode &&
                          lyricBuilderLineIndex < 3
            ? typedValue : ContainsCjk(typedValue)
            ? typedValue.Substring(Mathf.Max(0, typedValue.Length - 2))
            : CleanEnglishLastWord(typedValue);
        inputFocused = GUI.GetNameOfFocusedControl() ==
                       "FIRST_CHAPTER_LYRIC_INPUT";
        DrawFirstChapterInputWellAccent(inputWell, inputFocused, liveHit);
        if (string.IsNullOrWhiteSpace(typedValue))
        {
            var placeholder = fullLineInput
                ? SettingsText("在这里写下最后一句……",
                    "WRITE YOUR LAST LINE HERE...")
                : settingFirstRhyme
                    ? producerSeedLine
                        ? SettingsText("输入一个主题词……",
                            "TYPE ONE THEME WORD...")
                        : SettingsText("输入一个词，例如：发光 / 名字……",
                            "TYPE ONE WORD, FOR EXAMPLE: LIGHT / NAME...")
                    : producerCueLine
                        ? SettingsText("输入这句最后的词……",
                            "TYPE THIS LINE'S FINAL WORD...")
                        : SettingsText("在这里填入尾词……",
                            "TYPE YOUR ENDING HERE...");
            DrawPinnedLabel(new Rect(inputRect.x + 13f, inputRect.y,
                    inputRect.width - 26f, inputRect.height), placeholder,
                BuilderStyle(fullLineInput ? 13 : 15,
                    fullLineInput ? TextAnchor.UpperLeft :
                        TextAnchor.MiddleLeft, true),
                inputFocused
                    ? new Color(.56f, .50f, .60f)
                    : new Color(.46f, .40f, .50f));
        }

        // The comparison strip is a baked well beneath the editor. Draw its
        // background before its live labels; the previous order painted the
        // well over the text. Keep the editor height identical on every line
        // so the full-line TextArea cannot push this strip downward.
        var endingWell = LyricPlateRect(50f, 671f, 580f, 45f);
        DrawLyricBakedScreenContent(endingWell, lyricConsolePurple);
        var endingCompareY = inputWell.yMax + 6f;
        var compareLabelStyle = BuilderStyle(13,
            TextAnchor.MiddleCenter, false);
        var compareHalfWidth = inputWell.width * .32f;
        DrawPinnedLabel(new Rect(inputWell.x + 8f, endingCompareY,
                compareHalfWidth, 23f), settingFirstRhyme
                ? producerSeedLine
                    ? SettingsText("确认主题", "SET THEME")
                    : SettingsText("生成第一句", "BUILD LINE 01")
                : producerCueLine
                    ? previousEnding
                    : previousEnding,
            compareLabelStyle, new Color(.91f, .50f, .72f));
        DrawPinnedLabel(new Rect(inputWell.center.x - 23f, endingCompareY,
                46f, 23f), "↔", BuilderStyle(16,
                TextAnchor.MiddleCenter, false),
            new Color(1f, .46f, .72f));
        DrawPinnedLabel(new Rect(inputWell.xMax - compareHalfWidth - 8f,
                endingCompareY, compareHalfWidth, 23f),
            string.IsNullOrWhiteSpace(typedEnding) ? "—" : typedEnding,
            compareLabelStyle,
            liveHit ? new Color(1f, .64f, .82f)
                : new Color(.78f, .55f, .70f));
        if (!settingFirstRhyme || !producerSeedLine)
            DrawPinnedLabel(new Rect(inputWell.x + 8f,
                    endingCompareY + 22f, inputWell.width - 16f, 22f),
                settingFirstRhyme
                    ? SettingsText("设定后续韵脚", "SETS THE RHYME TARGET")
                    : producerCueLine
                        ? endingRhymeHit
                            ? SettingsText("尾音接上", "ENDING CONNECTS")
                            : SettingsText("填写最后一个词",
                                "FILL THE FINAL WORD")
                        : endingRhymeHit
                            ? SettingsText("尾音接上", "ENDING CONNECTS")
                            : SettingsText("等待押韵", "WAITING FOR RHYME"),
                BuilderStyle(12, TextAnchor.MiddleCenter, false),
                liveHit ? new Color(1f, .58f, .78f)
                    : new Color(.58f, .45f, .56f));
        // This circular hardware readout needs one consistent compact pixel
        // face. The generic builder body style made RHYME +5 too wide and mixed
        // several unrelated weights inside a very small instrument.
        var rhymeHeaderStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var rhymeScoreStyle = new GUIStyle(rhymeHeaderStyle)
        {
            fontSize = settingFirstRhyme ? 12 : 14
        };
        var rhymeEndingStyle = new GUIStyle(rhymeHeaderStyle)
        {
            fontSize = 12
        };
        var rhymeStatusStyle = new GUIStyle(rhymeHeaderStyle)
        {
            fontSize = 9
        };
        var rhymeScoreText = settingFirstRhyme
            ? producerSeedLine ? SettingsText("主题已定", "THEME SET")
                : SettingsText("设定韵脚", "SET RHYME")
            : endingRhymeHit ? "RHYME  +5"
                : SettingsText("等待尾音", "WAITING");
        while (rhymeScoreStyle.fontSize > 8 &&
               rhymeScoreStyle.CalcSize(new GUIContent(rhymeScoreText)).x >
               rhymePanel.width - 18f)
            rhymeScoreStyle.fontSize--;
        DrawPinnedLabel(new Rect(rhymePanel.x + 8f, rhymePanel.y + 15f,
                rhymePanel.width - 16f, 26f),
            producerSeedLine
                ? SettingsText("主题确认", "THEME LOCK")
                : SettingsText("押韵检测", "RHYME CHECK"),
            rhymeHeaderStyle,
            new Color(.84f, .60f, .77f));
        DrawPinnedLabel(new Rect(rhymePanel.x + 8f, rhymePanel.y + 44f,
                rhymePanel.width - 16f, 43f),
            rhymeScoreText,
            rhymeScoreStyle,
            liveHit ? new Color(1f, .62f, .80f)
                : new Color(.76f, .58f, .72f));
        if (!string.IsNullOrWhiteSpace(typedEnding))
            DrawPinnedLabel(new Rect(rhymePanel.x + 10f,
                    rhymePanel.y + 91f, rhymePanel.width - 20f, 26f),
                typedEnding, rhymeEndingStyle,
                liveHit ? new Color(1f, .54f, .76f)
                    : new Color(.57f, .48f, .59f));
        DrawPinnedLabel(new Rect(rhymePanel.x + 10f, rhymePanel.y + 120f,
                rhymePanel.width - 20f, 25f),
            settingFirstRhyme
                ? producerSeedLine
                    ? SettingsText("后续只填句尾", "NEXT: FINAL WORD ONLY")
                    : SettingsText("后面会跟着它押", "NEXT LINE FOLLOWS IT")
                : producerCueLine
                    ? endingRhymeHit
                        ? SettingsText("尾音接上", "ENDING CONNECTS")
                        : SettingsText("只填句尾", "FINAL WORD ONLY")
                : endingRhymeHit ? SettingsText("尾音接上", "ENDING CONNECTS")
                    : SettingsText("写下你的结尾", "WRITE YOUR ENDING"),
            rhymeStatusStyle,
            liveHit ? new Color(.96f, .55f, .76f)
                : new Color(.68f, .61f, .70f));

        var chainWell = LyricPlateRect(645f, 617f, 188f, 55f);
        DrawLyricBakedScreenContent(chainWell,
            lyricRhymeChain >= 2 ? beatRose : lyricConsolePurple);
        // The full-page artwork still contains an obsolete prompt inside this
        // small status well. Clear only the glass inset (leaving its metal
        // bezel intact) before drawing the live chain state, otherwise the
        // baked prompt and runtime caption overlap.
        var chainGlass = new Rect(chainWell.x + 5f, chainWell.y + 5f,
            chainWell.width - 10f, chainWell.height - 10f);
        GUI.color = new Color(.006f, .004f, .012f, .99f);
        GUI.DrawTexture(chainGlass, whiteTexture);
        GUI.color = new Color(lyricConsolePurple.r, lyricConsolePurple.g,
            lyricConsolePurple.b, .035f);
        for (var y = chainGlass.y + 3f; y < chainGlass.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(chainGlass.x, y,
                chainGlass.width, 1f), whiteTexture);
        GUI.color = Color.white;
        if (producerSeedLine)
            DrawPinnedLabel(chainWell,
                SettingsText("主题起点", "THEME START"),
                rhymeStatusStyle,
                new Color(.62f, .50f, .65f));
        else if (settingFirstRhyme)
            DrawPinnedLabel(chainWell, SettingsText("首个韵脚",
                    "FIRST RHYME"),
                rhymeHeaderStyle,
                new Color(.65f, .50f, .65f));
        else if (lyricRhymeChain >= 2)
            DrawLyricRhymeChainBadge(chainWell);
        else
            DrawPinnedLabel(chainWell, SettingsText("押韵连击  × 1",
                    "RHYME CHAIN  × 1"),
                rhymeStatusStyle,
                new Color(.55f, .43f, .55f));

        ClearLyricRhymePopupAnchor();
        GUI.BeginGroup(chute);
        DrawLyricRhymeBonusPopup(new Rect(0f, 0f,
            chute.width, chute.height));
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    private void DrawFirstChapterInputWell(Rect rect, bool focused,
        bool rhymeHit)
    {
        // Purple is the console's structural color. Rose appears only when the
        // typed ending actually creates a rhyme hit.
        var accent = rhymeHit
            ? new Color(1f, .36f, .68f)
            : focused ? lyricConsolePurpleBright : lyricConsolePurple;
        GUI.color = new Color(0f, 0f, 0f, .90f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.18f, .105f, .20f, 1f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.43f, .25f, .43f, .92f);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            rect.width - 2f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            3f, rect.height - 2f), whiteTexture);
        GUI.color = new Color(.05f, .035f, .075f, 1f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f,
            rect.width - 10f, rect.height - 10f), whiteTexture);
        GUI.color = new Color(.20f, .12f, .22f, .82f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 7f,
            rect.width - 10f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 7f, rect.y + 5f,
            2f, rect.height - 10f), whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            focused || rhymeHit ? .68f : .40f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f,
            rect.width - 10f, 2f), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .055f);
        for (var y = rect.y + 11f; y < rect.yMax - 7f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 6f, y,
                rect.width - 12f, 1f), whiteTexture);

        // Four bright corner brackets make this read as an editable device
        // slot even when the whole page is displayed at a reduced scale.
        GUI.color = new Color(accent.r, accent.g, accent.b,
            focused || rhymeHit ? .88f : .58f);
        const float corner = 12f;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            corner, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            2f, corner), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - corner - 3f, rect.y + 3f,
            corner, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 5f, rect.y + 3f,
            2f, corner), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 5f,
            corner, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - corner - 3f,
            2f, corner), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - corner - 3f, rect.yMax - 5f,
            corner, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 5f, rect.yMax - corner - 3f,
            2f, corner), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFirstChapterInputWellAccent(Rect rect, bool focused,
        bool rhymeHit)
    {
        var accent = rhymeHit
            ? new Color(1f, .36f, .68f)
            : focused ? lyricConsolePurpleBright : lyricConsolePurple;
        GUI.color = new Color(accent.r, accent.g, accent.b,
            rhymeHit ? .96f : focused ? .82f : .46f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            2f, rect.height - 6f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 5f, rect.y + 3f,
            2f, rect.height - 6f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 4f,
            rect.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFirstChapterRhymeConnector(float sourceX,
        float sourceY, Rect target, bool active)
    {
        if (!active) return;
        // Leave the previous line horizontally, travel down through the empty
        // gutter beside the writing panel, then return along the input bezel.
        // The old sourceY + 10 elbow crossed the generated sentence starter.
        var targetX = target.center.x;
        var gutterX = target.xMax + 18f;
        var bezelY = target.y - 1f;
        var color = new Color(lyricConsolePurpleBright.r,
            lyricConsolePurpleBright.g, lyricConsolePurpleBright.b, .86f);
        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(Mathf.Min(sourceX, gutterX) + 2f,
            sourceY + 2f, Mathf.Abs(gutterX - sourceX) + 2f, 2f),
            whiteTexture);
        GUI.DrawTexture(new Rect(gutterX + 2f, sourceY + 2f,
            2f, Mathf.Max(2f, bezelY - sourceY + 2f)), whiteTexture);
        GUI.DrawTexture(new Rect(Mathf.Min(targetX, gutterX) + 2f,
            bezelY + 2f, Mathf.Abs(gutterX - targetX) + 2f, 2f), whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(Mathf.Min(sourceX, gutterX), sourceY,
            Mathf.Abs(gutterX - sourceX) + 2f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(gutterX, sourceY, 2f,
            Mathf.Max(2f, bezelY - sourceY + 1f)), whiteTexture);
        GUI.DrawTexture(new Rect(Mathf.Min(targetX, gutterX), bezelY,
            Mathf.Abs(gutterX - targetX) + 2f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(sourceX - 2f, sourceY - 2f,
            6f, 6f), whiteTexture);
        GUI.DrawTexture(new Rect(targetX - 2f, target.y - 3f,
            6f, 6f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFirstChapterCurrentLine()
    {
        var previewTitleStyle = BuilderStyle(13,
            TextAnchor.MiddleLeft, false);
        previewTitleStyle.padding = new RectOffset(0, 0, 0, 0);
        // Keep the cap height below the baked metal lip. The old 26 px label
        // began too close to that lip, so uppercase glyphs were visibly cut.
        DrawPinnedLabel(LyricPlateRect(914f, 298f, 500f, 28f),
            SettingsText("歌词预览 // 四句", "VERSE PREVIEW // 4 LINES"),
            previewTitleStyle,
            lyricConsolePurpleBright);

        var panel = LyricPlateRect(890f, 286f, 700f, 474f);
        var routeX = LyricPlateRect(1582f, 0f, 1f, 1f).x;
        GUI.color = new Color(lyricConsolePurple.r, lyricConsolePurple.g,
            lyricConsolePurple.b, .52f);
        GUI.DrawTexture(new Rect(routeX, panel.y + 35f, 2f,
            panel.height - 70f), whiteTexture);
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length;
             lineIndex++)
        {
            var row = LyricPlateRect(895f,
                340f + lineIndex * 96f, 650f, 83f);
            var confirmed = lyricBuilderLines[lineIndex].confirmed;
            var active = lineIndex == lyricBuilderLineIndex && !confirmed;
            var level = confirmed
                ? AdjacentRhymeLevelForLine(lineIndex) : RhymeLevel.None;
            var accent = level != RhymeLevel.None
                ? beatRose : active ? beatIce
                    : new Color(.32f, .45f, .50f);
            DrawLyricBakedScreenContent(row, accent);
            GUI.color = new Color(accent.r, accent.g, accent.b,
                confirmed || active ? .92f : .30f);
            GUI.DrawTexture(new Rect(row.x + 4f, row.y + 5f,
                4f, row.height - 10f), whiteTexture);
            GUI.color = Color.white;
            DrawPinnedLabel(new Rect(row.x + 14f, row.y + 7f,
                    46f, row.height - 14f),
                (lineIndex + 1).ToString("00"),
                BuilderStyle(16, TextAnchor.MiddleCenter, false), accent);

            string text;
            if (confirmed)
            {
                text = CompletedLyricLineText(lineIndex);
                if (level != RhymeLevel.None)
                    text = HighlightFirstChapterTemplateInput(
                        lineIndex, text, level);
            }
            else if (active)
                text = lineIndex == 0
                    ? UsesFixedTaskOpeningChoice()
                        ? SettingsText("从左侧选择第一句……",
                            "CHOOSE THE OPENING LINE ON THE LEFT...")
                        : string.IsNullOrWhiteSpace(firstChapterTemplateInputs[0])
                        ? UsesThemeWordContinuationLyrics()
                            ? SettingsText("输入主题词，确认这段 Verse 的主题……",
                                "TYPE A THEME WORD TO SET THE VERSE...")
                            : SettingsText("输入结尾词，生成第一句……",
                                "TYPE AN END WORD TO BUILD LINE 01...")
                        : UsesThemeWordContinuationLyrics()
                            ? PreviewThemeContinuationOpeningLine(
                                firstChapterTemplateInputs[0])
                            : GenerateFirstChapterOpeningLine(
                                firstChapterTemplateInputs[0])
                    : lineIndex == 3
                        ? SettingsText("自由写下最后一句……", "WRITE THE LAST LINE...")
                        : UsesThemeWordContinuationLyrics()
                            ? SettingsText("填写最后一个词……",
                                "FILL THE FINAL WORD...")
                            : SettingsText("填写结尾……", "WRITE THE ENDING...");
            else
                text = "—";
            var textStyle = BuilderFittedStyle(text,
                row.width - 90f, row.height - 20f);
            textStyle.fontSize = Mathf.Max(13, textStyle.fontSize);
            textStyle.alignment = TextAnchor.MiddleLeft;
            textStyle.richText = true;
            DrawPinnedLabel(new Rect(row.x + 72f, row.y + 8f,
                    row.width - 116f, row.height - 16f),
                text, textStyle,
                confirmed ? new Color(.86f, .95f, .96f)
                    : active ? new Color(.66f, .86f, .89f)
                        : new Color(.28f, .34f, .38f));
            GUI.color = new Color(accent.r, accent.g, accent.b,
                confirmed || active ? .94f : .28f);
            GUI.DrawTexture(new Rect(routeX - 4f, row.center.y - 4f,
                9f, 9f), whiteTexture);
        }
        GUI.color = Color.white;
    }
}
