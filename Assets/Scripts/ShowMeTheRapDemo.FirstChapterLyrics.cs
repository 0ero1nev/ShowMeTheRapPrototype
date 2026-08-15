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

    private bool UsesProducerFeatContinuationLyrics()
    {
        return producerCollabActive && !specialDissActive;
    }

    private string ProducerFeatSeedWord()
    {
        return (firstChapterTemplateInputs[0] ?? "").Trim();
    }

    private bool UsesFirstChapterGuidedLyrics()
    {
        // Normal songs share the same guided console. Fixed jobs choose an
        // authored opening, while free sessions generate it from the player's
        // first end word. Diss events keep their dedicated battle writer.
        return UsesLyricPhraseBuilder() &&
               lyricBuilderThemeBriefIndex >= 0 &&
               stillAliveLyricTheme != null;
    }

    private bool UsesFixedTaskOpeningChoice()
    {
        // Authored jobs start with a deliberate choice so the mission can
        // establish its subject immediately. Only an uncommissioned/free
        // session asks the player for an end word and builds line 01 around
        // it. Producer continuation keeps its own seed-word flow.
        return UsesFirstChapterGuidedLyrics() && !freeSessionMode &&
               !UsesProducerFeatContinuationLyrics();
    }

    private static int FirstChapterPhraseType(int lineIndex)
    {
        if (lineIndex == 0) return 0;
        if (lineIndex == 3) return 2;
        return 1;
    }

    private string FirstChapterLineRole(int lineIndex)
    {
        if (UsesProducerFeatContinuationLyrics())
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
        if (UsesProducerFeatContinuationLyrics())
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
        if (UsesProducerFeatContinuationLyrics())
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
        var templateTheme = UsesProducerFeatContinuationLyrics()
            ? "producer_feat" : GuidedTaskThemeId(taskIndex);
        firstChapterLyricTemplates = new[]
        {
            new LyricTemplate
            {
                id = "guided_line_01",
                language = language,
                theme = templateTheme,
                sentenceStart = "",
                blankType = UsesProducerFeatContinuationLyrics()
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
        if (UsesProducerFeatContinuationLyrics())
            return GenerateProducerFeatOpeningLine(ending);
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

    private string GenerateProducerFeatOpeningLine(string seed)
    {
        seed = CompactLyricInput(seed);
        if (string.IsNullOrWhiteSpace(seed)) return "";
        var lower = seed.ToLowerInvariant();
        if (UsesEnglishContent())
        {
            if (HasLyricAction(seed))
                return "No hesitation on beat one, I choose to " + seed;
            if (ContainsAnyLyricToken(lower, new[]
                { "road", "street", "room", "city", "stage", "home",
                    "basement", "world", "sky", "block" }))
                return "This verse starts in the basement and heads toward " +
                       seed;
            if (ContainsAnyLyricToken(lower, new[]
                { "pain", "love", "fear", "anger", "hope", "lonely", "lost" }))
                return "When the beat drops, the first thing I admit is " + seed;
            return "I do not explain beat one, I give the opening to " + seed;
        }
        if (HasLyricAction(seed))
            return "第一拍没有犹豫，我选择" + seed;
        if (HasLyricDestination(seed))
            return "这段 Verse 从地下室出发走向" + seed;
        if (ContainsAnyLyricToken(lower, new[]
            { "痛", "爱", "怕", "怒", "希望", "孤独", "遗憾", "失去" }))
            return "Beat 一响，我最先承认的是" + seed;
        return "第一拍先不解释，我把开场交给" + seed;
    }

    private string AdaptiveFirstChapterStarter(int lineIndex,
        string previousLine)
    {
        if (UsesProducerFeatContinuationLyrics())
            return ProducerFeatContinuationStarter(lineIndex, previousLine);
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

    private string ProducerFeatContinuationStarter(int lineIndex,
        string previousLine)
    {
        var theme = CompactLyricInput(ProducerFeatSeedWord());
        if (string.IsNullOrWhiteSpace(theme))
            theme = SettingsText("这个主题", "this theme");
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
                if (HasLyricDestination(theme))
                    return "Past the edge of " + theme +
                           ", I keep moving toward";
                if (ContainsAnyLyricToken(theme.ToLowerInvariant(), new[]
                    { "pain", "love", "fear", "anger", "hope", "lonely", "lost" }))
                    return "I press " + theme +
                           " into the beat until all I hear is";
                if (HasLyricAction(theme))
                    return "I keep " + theme +
                           " in motion until it turns into";
                return "There is more to say about " + theme +
                       ", so the next bar holds";
            }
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
            if (HasLyricDestination(theme))
                return "越过" + theme + "的边界，我继续走向";
            if (ContainsAnyLyricToken(theme.ToLowerInvariant(), new[]
                { "痛", "爱", "怕", "怒", "希望", "孤独", "遗憾", "失去" }))
                return "把" + theme + "压进这一拍，我最先听见";
            if (HasLyricAction(theme))
                return "让" + theme + "继续往前，这一拍留下";
            return "关于" + theme + "还没说完，下一拍我写下";
        }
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
        for (var index = 0; index < firstChapterTemplateInputs.Length; index++)
        {
            firstChapterTemplateInputs[index] = "";
            firstChapterDetectedRhymeKeys[index] = "";
            lyricInternalRhymeHits[index] = false;
        }
        firstChapterLyricTemplates = null;
        firstChapterTemplateBriefIndex = -1;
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

    private bool TryGetFirstChapterInternalRhyme(int lineIndex,
        out string sourceToken, out string endingToken)
    {
        sourceToken = "";
        endingToken = "";
        if (lineIndex < 0 || lineIndex >= firstChapterTemplateInputs.Length)
            return false;
        EnsureFirstChapterLyricTemplates();
        var template = lineIndex < firstChapterLyricTemplates.Length
            ? firstChapterLyricTemplates[lineIndex] : null;
        // Lines 1-3 only ask the player for an ending word; their sentence
        // starters are generated by the game. Counting a rhyme found inside
        // that generated starter (for example 愿望 / 飞翔) awards the player
        // for words they did not write and can also mask a missed end rhyme.
        // Internal-rhyme credit is therefore reserved for the fully authored
        // final line. Guided lines are scored only by their ending against the
        // previous line's ending.
        if (template == null || !string.Equals(template.blankType, "full_line",
                System.StringComparison.OrdinalIgnoreCase))
            return false;
        var line = (BuildFirstChapterTemplateLine(lineIndex) ?? "").Trim()
            .TrimEnd(',', '.', '!', '?', '，', '。', '！', '？');
        if (string.IsNullOrWhiteSpace(line)) return false;

        var target = BuildRhymeLine(line);
        if (target.exactUnits.Count == 0) return false;
        if (ContainsCjk(line))
        {
            line = line.Replace(" ", "");
            endingToken = line.Substring(Mathf.Max(0, line.Length - 2));
            var endingStart = line.Length - endingToken.Length;
            var finalCharacter = line[line.Length - 1];
            const string ignoredCharacters =
                "的了啊呀吧吗呢嘛呐哦噢哟啦着过么哈诶欸喽";
            for (var index = 0; index < endingStart; index++)
            {
                var character = line[index];
                if (character < 0x3400 || character > 0x9fff ||
                    character == finalCharacter ||
                    ignoredCharacters.IndexOf(character) >= 0)
                    continue;
                var candidate = BuildRhymeLine(character.ToString());
                if (candidate.exactUnits.Count == 0 ||
                    CompareRhymeLines(candidate, target, out _) < .55f)
                    continue;
                var tokenStart = index > 0 && line[index - 1] >= 0x3400 &&
                                 line[index - 1] <= 0x9fff ? index - 1 : index;
                sourceToken = line.Substring(tokenStart,
                    index - tokenStart + 1);
                return !string.Equals(sourceToken, endingToken,
                    System.StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        var matches = System.Text.RegularExpressions.Regex.Matches(line,
            @"[A-Za-z][A-Za-z']*");
        if (matches.Count < 2) return false;
        endingToken = matches[matches.Count - 1].Value;
        for (var index = 0; index < matches.Count - 1; index++)
        {
            var candidateToken = matches[index].Value;
            if (string.Equals(candidateToken, endingToken,
                    System.StringComparison.OrdinalIgnoreCase))
                continue;
            var candidate = BuildRhymeLine(candidateToken);
            if (candidate.exactUnits.Count == 0 ||
                CompareRhymeLines(candidate, target, out _) < .55f)
                continue;
            sourceToken = candidateToken;
            return true;
        }
        return false;
    }

    private string HighlightFirstChapterTemplateInput(int lineIndex,
        string line, RhymeLevel level)
    {
        if (lineIndex < 0 || lineIndex >= firstChapterTemplateInputs.Length)
            return line;
        var internalSource = "";
        var hasInternalRhyme = lyricInternalRhymeHits[lineIndex] &&
            TryGetFirstChapterInternalRhyme(lineIndex,
                out internalSource, out _);
        if (level == RhymeLevel.None && !hasInternalRhyme) return line;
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
        if (!hasInternalRhyme || string.IsNullOrWhiteSpace(internalSource))
            return highlighted;
        var internalPosition = line.LastIndexOf(internalSource, position,
            System.StringComparison.OrdinalIgnoreCase);
        if (internalPosition < 0) return highlighted;
        return highlighted.Substring(0, internalPosition) +
               "<b><color=#4DE8FF>" +
               highlighted.Substring(internalPosition, internalSource.Length) +
               "</color></b>" +
               highlighted.Substring(internalPosition + internalSource.Length);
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
        // In FEAT mode line 01 is deliberately a seed, not a completed
        // thought. Any readable word is valid because the generated sentence
        // gives that word its grammatical job.
        if (UsesProducerFeatContinuationLyrics() && lineIndex == 0)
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
        var goalScreen = LyricPlateRect(108f, 317f, 744f, 66f);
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
            var cardRect = LyricPlateRect(112f,
                452f + index * 72f, 544f, 62f);
            if (!DrawLyricRushCard(cardRect, phrases[index], phraseType, index) ||
                bossLyricAiPending)
                continue;
            SetLyricRhymePopupAnchor(cardRect.center);
            SelectLyricPhrase(phraseType, index);
            break;
        }

        var countWell = LyricPlateRect(125f, 698f, 278f, 58f);
        DrawLyricBakedScreenContent(countWell, lyricConsolePurple);
        DrawPinnedLabel(countWell,
            SettingsText("三选一", "PICK 1 OF 3"),
            BuilderStyle(10, TextAnchor.MiddleCenter, false),
            lyricConsolePurpleBright);
        var noteWell = LyricPlateRect(459f, 698f, 280f, 58f);
        DrawLyricBakedScreenContent(noteWell, beatIce);
        DrawPinnedLabel(noteWell,
            SettingsText("点击后直接进入第二句", "CLICK TO CONTINUE TO LINE 02"),
            BuilderStyle(10, TextAnchor.MiddleCenter, true),
            new Color(.76f, .92f, .94f));
        tutorialLyricsTextRect = TutorialContentRect(
            LyricPlateRect(60f, 270f, 880f, 520f));
        GUI.color = Color.white;
    }

    private void DrawFirstChapterFillStream()
    {
        var template = CurrentFirstChapterLyricTemplate();
        if (template == null) return;
        var chute = LyricPlateRect(60f, 270f, 880f, 520f);
        tutorialLyricsTextRect = TutorialContentRect(chute);

        var settingFirstRhyme = lyricBuilderLineIndex == 0;
        var producerContinuationMode = UsesProducerFeatContinuationLyrics();
        var producerSeedLine = settingFirstRhyme && producerContinuationMode;
        var producerCueLine = producerContinuationMode &&
                              lyricBuilderLineIndex > 0 &&
                              lyricBuilderLineIndex < 3;
        var currentDraftInput = (firstChapterTemplateInputs[
            lyricBuilderLineIndex] ?? "").Trim();
        var generatedFirstLine = settingFirstRhyme
            ? GenerateFirstChapterOpeningLine(currentDraftInput) : "";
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

        var previousRect = LyricPlateRect(106f, 318f, 558f, 66f);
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

        var endingChip = LyricPlateRect(704f, 318f, 151f, 66f);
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
                ? (string.IsNullOrWhiteSpace(ProducerFeatSeedWord())
                    ? SettingsText("等待输入", "WAITING")
                    : ProducerFeatSeedWord())
                : settingFirstRhyme
                    ? (string.IsNullOrWhiteSpace(currentDraftInput)
                        ? SettingsText("等待输入", "WAITING")
                        : currentDraftInput)
                    : previousEnding,
            endingStyle, new Color(.86f, .75f, 1f));

        var templateRect = LyricPlateRect(111f, 400f, 544f, 31f);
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

        var inputPanel = LyricPlateRect(106f, 450f, 558f, 210f);
        DrawLyricBakedScreenContent(inputPanel, beatIce);
        var rhymePanel = LyricPlateRect(704f, 417f, 151f, 170f);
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
        var inputWell = new Rect(inputPanel.x + 14f, inputPanel.y + 34f,
            inputPanel.width - 28f, fullLineInput ? 88f : 72f);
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
        // Unity draws the empty TextField caret inside the style's content
        // rect. With zero vertical padding the caret hugged the top even
        // though the placeholder used MiddleLeft. Give the single-line field
        // a symmetric content box so caret, typed text, and placeholder share
        // the same optical centre.
        inputStyle.padding = fullLineInput
            ? new RectOffset(14, 14, 10, 8)
            : new RectOffset(14, 14, 10, 10);
        GUI.SetNextControlName("FIRST_CHAPTER_LYRIC_INPUT");
        var previous = firstChapterTemplateInputs[lyricBuilderLineIndex] ?? "";
        var updated = template.blankType == "full_line"
            ? GUI.TextArea(inputRect, previous, 72, inputStyle)
            : GUI.TextField(inputRect, previous, 24, inputStyle);
        updated = updated.Replace('\r', ' ').Replace('\n', ' ');
        if (!string.Equals(previous, updated))
        {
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
                             string.Equals(typedKey, targetRhymeKey,
                                 System.StringComparison.OrdinalIgnoreCase);
        var internalRhymeHit = TryGetFirstChapterInternalRhyme(
            lyricBuilderLineIndex, out var internalSourceToken,
            out var internalEndingToken);
        var liveHit = endingRhymeHit || internalRhymeHit;
        if (lyricLiveRhymeSoundLine != lyricBuilderLineIndex)
        {
            lyricLiveRhymeSoundLine = lyricBuilderLineIndex;
            lyricLiveRhymeSoundHit = false;
        }
        if (liveHit && !lyricLiveRhymeSoundHit)
        {
            lyricLiveRhymeSoundHit = true;
            lyricRhymePopupText = endingRhymeHit && internalRhymeHit
                ? "RHYME +5  ·  INTERNAL +3"
                : internalRhymeHit ? "INTERNAL RHYME +3" : "RHYME +5";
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

        var endingCompareY = inputWell.yMax + 5f;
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
        DrawPinnedLabel(new Rect(inputWell.x + 8f, endingCompareY + 22f,
                inputWell.width - 16f, 22f),
            settingFirstRhyme
                ? producerSeedLine
                    ? SettingsText("第二、三句自动续写，只填最后一个词",
                        "LINES 02 AND 03 CONTINUE; FILL ONLY THE FINAL WORD")
                    : internalRhymeHit ? SettingsText("内部押韵 +3",
                        "INTERNAL RHYME +3")
                        : SettingsText("设定后续韵脚", "SETS THE RHYME TARGET")
                : producerCueLine
                    ? endingRhymeHit ? SettingsText("尾音接上", "ENDING CONNECTS")
                        : SettingsText("填写最后一个词", "FILL THE FINAL WORD")
                : endingRhymeHit ? SettingsText("尾音接上", "ENDING CONNECTS") :
                    internalRhymeHit ? SettingsText("内部押韵 +3",
                        "INTERNAL RHYME +3") :
                    SettingsText("等待押韵", "WAITING FOR RHYME"),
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
                : internalRhymeHit ? "INTERNAL  +3"
                    : SettingsText("设定韵脚", "SET RHYME")
            : endingRhymeHit && internalRhymeHit ? "RHYME  +8"
                : endingRhymeHit ? "RHYME  +5"
                : internalRhymeHit ? "INTERNAL  +3"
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
                    : internalRhymeHit
                    ? internalSourceToken + " × " + internalEndingToken
                    : SettingsText("后面会跟着它押", "NEXT LINE FOLLOWS IT")
                : producerCueLine
                    ? endingRhymeHit
                        ? SettingsText("尾音接上", "ENDING CONNECTS")
                        : SettingsText("只填句尾", "FINAL WORD ONLY")
                : endingRhymeHit ? SettingsText("尾音接上", "ENDING CONNECTS")
                : internalRhymeHit
                    ? internalSourceToken + " × " + internalEndingToken
                    : SettingsText("写下你的结尾", "WRITE YOUR ENDING"),
            rhymeStatusStyle,
            liveHit ? new Color(.96f, .55f, .76f)
                : new Color(.68f, .61f, .70f));

        var endingWell = LyricPlateRect(111f, 668f, 544f, 24f);
        DrawLyricBakedScreenContent(endingWell, lyricConsolePurple);

        var chainWell = LyricPlateRect(708f, 603f, 145f, 55f);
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

        var inlineClear = LyricPlateRect(125f, 698f, 278f, 58f);
        if (DrawLyricPlateButton(inlineClear,
                SettingsText("清空重写", "CLEAR + REWRITE"), beatRose,
                false, !string.IsNullOrWhiteSpace(typedValue) &&
                       !bossLyricAiPending,
                SettingsText("清空当前输入", "Clear the current input"), 11))
            ClearCurrentLyricLine();
        var inlineConfirm = LyricPlateRect(459f, 698f, 280f, 58f);
        tutorialLyricsGenerateRect = TutorialContentRect(inlineConfirm);
        if (DrawLyricPlateButton(inlineConfirm,
                SettingsText("确认这一句  ▶", "CONFIRM LINE  ▶"), beatIce,
                false, CurrentLineHasAllPhrases() && !bossLyricAiPending,
                SettingsText("保存歌词并进入下一句",
                    "Save the line and continue"), 12))
            ConfirmCurrentLyricLine();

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
        DrawPinnedLabel(LyricPlateRect(970f, 282f, 430f, 28f),
            SettingsText("歌词预览 // 四句", "VERSE PREVIEW // 4 LINES"),
            previewTitleStyle,
            lyricConsolePurpleBright);

        var panel = LyricPlateRect(970f, 270f, 620f, 500f);
        var routeX = LyricPlateRect(1568f, 0f, 1f, 1f).x;
        GUI.color = new Color(lyricConsolePurple.r, lyricConsolePurple.g,
            lyricConsolePurple.b, .52f);
        GUI.DrawTexture(new Rect(routeX, panel.y + 35f, 2f,
            panel.height - 70f), whiteTexture);
        var rowHeight = LyricPlateRect(0f, 0f, 0f, 104f).height;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length;
             lineIndex++)
        {
            var row = LyricPlateRect(965f,
                317f + lineIndex * 108f, 565f, 88f);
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
                        ? UsesProducerFeatContinuationLyrics()
                            ? SettingsText("输入主题词，确认这段 Verse 的主题……",
                                "TYPE A THEME WORD TO SET THE VERSE...")
                            : SettingsText("输入结尾词，生成第一句……",
                                "TYPE AN END WORD TO BUILD LINE 01...")
                        : GenerateFirstChapterOpeningLine(
                            firstChapterTemplateInputs[0])
                    : lineIndex == 3
                        ? SettingsText("自由写下最后一句……", "WRITE THE LAST LINE...")
                        : UsesProducerFeatContinuationLyrics()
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
