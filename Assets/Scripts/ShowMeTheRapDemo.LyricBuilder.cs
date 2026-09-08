using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo
{
    private sealed class LyricRushCard
    {
        public int id;
        public int phraseType;
        public int phraseIndex;
        public float normalizedX;
        public float normalizedY;
        public float speed;
    }

    private SongThemeData stillAliveLyricTheme;
    private readonly LyricLineSelection[] lyricBuilderLines =
    {
        new LyricLineSelection(), new LyricLineSelection(),
        new LyricLineSelection(), new LyricLineSelection()
    };
    private readonly SongData[] taskSongData = new SongData[10];
    private LyricAnalysisResult lyricBuilderAnalysis;
    private int lyricBuilderDirectionIndex;
    private int lyricBuilderLineIndex;
    private bool lyricBuilderInitialized;
    private bool lyricBuilderPolished;
    private string lyricBuilderBossFeedback = "";
    private float lyricBuilderBossFeedbackChangedAt;
    private BossLyricsAnalysis bossLyricsAnalysis;
    private BossReactionRequest bossLyricReaction;
    private string bossLyricResponse = "";
    private int bossLyricReactionGeneration;
    private bool bossLyricAiPending;
    private int bossLyricAiPendingLine = -1;
    private string bossLyricAiTrace = "BOSS // IDLE";
    private readonly Queue<string> recentBossResponses = new Queue<string>();
    private readonly Queue<string> recentlyUsedTemplateIds = new Queue<string>();
    private const int RecentBossResponseLimit = 5;
    private const int RecentBossTemplateLimit = 10;
    private const float BossLyricAiVariationChance = .30f;
    private readonly List<LyricRushCard> lyricRushCards =
        new List<LyricRushCard>();
    private readonly Queue<string> lyricRushRecentPhraseKeys =
        new Queue<string>();
    private readonly HashSet<string> lyricRushRecentPhraseKeySet =
        new HashSet<string>();
    private const int LyricRushRecentPhraseLimit = 24;
    private readonly int[] lyricRushTypeBag = { 0, 1, 0, 1, 2 };
    private System.Random lyricRushRandom;
    private int lyricRushBagCursor;
    private int lyricRushNextCardId;
    private int lyricRushStateLine = -1;
    private int lyricRushStateDirection = -1;
    private float lyricRushLastUpdateAt;
    private float lyricRushNextSpawnAt;
    private int lyricRushMissedCards;
    private int lyricBuilderThemeBriefIndex = -1;
    private int lyricBuilderContentLanguage = -1;
    private PhraseDatabaseAsset phraseDatabase;
    private bool phraseDatabaseLoadAttempted;

    private static readonly string[] TaskPhraseThemeIds =
    {
        "still_alive", "street_story", "dream", "heartbreak", "heartbreak",
        "heartbreak", "heartbreak", "street_story", "dream", "dream"
    };

    private bool UsesLyricPhraseBuilder()
    {
        // The guided lyric console is the normal Lyrics experience, including
        // free sessions. Diss battles keep their purpose-built writer/recorder.
        return !specialDissActive;
    }

    private bool EnsurePhraseDatabaseLoaded()
    {
        if (phraseDatabase != null && phraseDatabase.phrases != null &&
            phraseDatabase.phrases.Length > 0)
            return true;
        if (phraseDatabaseLoadAttempted) return false;
        phraseDatabaseLoadAttempted = true;
        var source = Resources.Load<TextAsset>("Data/PhraseDatabase");
        if (source == null)
        {
            Debug.LogWarning("Phrase database asset was not found. Falling back to the built-in lyric pool.");
            return false;
        }
        try
        {
            phraseDatabase = JsonUtility.FromJson<PhraseDatabaseAsset>(source.text);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Phrase database could not be parsed: " + exception.Message);
            phraseDatabase = null;
        }
        return phraseDatabase != null && phraseDatabase.phrases != null &&
               phraseDatabase.phrases.Length > 0;
    }

    private SongThemeData BuildPhraseDatabaseTheme(string themeId, int taskIndex)
    {
        if (!EnsurePhraseDatabaseLoaded()) return null;
        var hasTheme = false;
        for (var index = 0; index < phraseDatabase.phrases.Length; index++)
            if (phraseDatabase.phrases[index].themeId == themeId)
            {
                hasTheme = true;
                break;
            }
        if (!hasTheme) return null;

        taskIndex = Mathf.Clamp(taskIndex, 0, briefTitles.Length - 1);
        return new SongThemeData
        {
            id = themeId,
            title = UsesEnglishContent()
                ? briefTitlesEnglish[taskIndex] : briefTitles[taskIndex],
            description = UsesEnglishContent()
                ? briefsEnglish[taskIndex] : briefs[taskIndex],
            directions = new[]
            {
                BuildPhraseDatabaseDirection(themeId, "underground",
                    SettingsText("真实", "RAW"),
                    SettingsText("自然、直接，优先保留主题里的真实细节。",
                        "Direct and grounded. Favor details that stay close to the theme."),
                    SettingsText("坚定", "confident"), 0),
                BuildPhraseDatabaseDirection(themeId, "comeback",
                    SettingsText("强硬", "BOLD"),
                    SettingsText("画面更重，态度更强，但仍然围绕任务。",
                        "Stronger images and attitude without leaving the brief."),
                    SettingsText("自信", "confident"), 1),
                BuildPhraseDatabaseDirection(themeId, "desperate",
                    SettingsText("野路", "LEFT FIELD"),
                    SettingsText("更容易遇到怪句和节目效果，也更容易跑题。",
                        "More strange phrases and viral accidents, with a higher risk of drifting."),
                    SettingsText("实验", "experimental"), 2)
            }
        };
    }

    private RapDirectionData BuildPhraseDatabaseDirection(string themeId,
        string id, string displayName, string description, string mood,
        int styleBias)
    {
        var purposes = UsesEnglishContent()
            ? new[] { "SET THE SCENE", "MAKE A MOVE", "RAISE THE PRESSURE", "LAND THE PUNCHLINE" }
            : new[] { "交代场景", "开始行动", "推高压力", "落下狠句" };
        var phases = new[] { "problem", "action", "resolve", "punchline" };
        var verses = new VerseData[4];
        for (var lineIndex = 0; lineIndex < verses.Length; lineIndex++)
        {
            var verse = new VerseData
            {
                phase = phases[lineIndex],
                purpose = purposes[lineIndex]
            };
            AddPhraseDatabaseRecords(verse.openings, themeId, "OPENING",
                mood, styleBias, lineIndex);
            AddPhraseDatabaseRecords(verse.actions, themeId, "ACTION",
                mood, styleBias, lineIndex);
            AddPhraseDatabaseRecords(verse.endings, themeId, "ENDING",
                mood, styleBias, lineIndex);
            verses[lineIndex] = verse;
        }
        return new RapDirectionData
        {
            id = id,
            displayName = displayName,
            description = description,
            mood = mood,
            keywords = ThemeKeywords(themeId),
            verses = verses
        };
    }

    private void AddPhraseDatabaseRecords(List<LyricPhrase> target,
        string themeId, string role, string mood, int styleBias, int lineIndex)
    {
        for (var index = 0; index < phraseDatabase.phrases.Length; index++)
        {
            var record = phraseDatabase.phrases[index];
            var roleMatches = record.role == role || record.role == "ANY";
            var poolMatches = record.themeId == themeId ||
                              record.themeId == "near_miss" ||
                              record.themeId == "abstract";
            if (record.themeId == "near_miss" &&
                SourceThemeMatches(record.sourceTheme, themeId))
                poolMatches = false;
            if (!roleMatches || !poolMatches) continue;
            target.Add(PhraseFromDatabaseRecord(record, role, mood,
                styleBias, lineIndex));
        }
    }

    private static bool SourceThemeMatches(string sourceTheme, string themeId)
    {
        var normalized = (sourceTheme ?? "").Trim().ToLowerInvariant()
            .Replace(" ", "_");
        if (normalized == "diss_challenge") normalized = "diss";
        return normalized == themeId;
    }

    private LyricPhrase PhraseFromDatabaseRecord(PhraseDatabaseRecord record,
        string role, string mood, int styleBias, int lineIndex)
    {
        var displayText = UsesEnglishContent() ? record.phraseEn : record.phraseZh;
        var flavor = string.IsNullOrWhiteSpace(record.flavor)
            ? "NORMAL" : record.flavor;
        var themeScore = record.themeMatch ?
            (flavor == "DEEP" ? 94 : 88) : 34;
        var qualityScore = record.hiddenQuality == "A" ? 82 :
            record.hiddenQuality == "B" ? 70 :
            record.hiddenQuality == "X" ? 58 : 44;
        return new LyricPhrase
        {
            id = record.id,
            text = displayText,
            english = record.phraseEn,
            chinese = record.phraseZh,
            type = role.ToLowerInvariant(),
            theme = record.themeId,
            mood = mood,
            tag = PhraseFlavorTag(flavor),
            flavor = flavor,
            hiddenQuality = record.hiddenQuality,
            themeMatch = record.themeMatch,
            sourceTheme = record.sourceTheme,
            syllables = ContainsCjk(displayText)
                ? displayText.Replace(" ", "").Length
                : EstimateEnglishSyllables(displayText),
            rhyme = LastLyricWord(displayText),
            familyId = record.id,
            motifId = string.IsNullOrWhiteSpace(record.sourceTheme)
                ? record.themeId : record.sourceTheme,
            storyScore = themeScore,
            emotionScore = qualityScore,
            weirdScore = record.weirdness,
            viralScore = record.viral
        };
    }

    private static string PhraseFlavorTag(string flavor)
    {
        if (flavor == "DEEP") return "DEEP";
        if (flavor == "WEIRD") return "WEIRD";
        if (flavor == "ABSURD") return "FUNNY";
        // A near miss should look plausible. Calling it a trap would remove
        // the player's judgment from the choice.
        return "REAL";
    }

    private string[] ThemeKeywords(string themeId)
    {
        if (themeId == "street_story")
            return UsesEnglishContent()
                ? new[] { "street", "block", "memory", "crew" }
                : new[] { "街头", "街区", "回忆", "兄弟" };
        if (themeId == "dream")
            return UsesEnglishContent()
                ? new[] { "future", "dream", "ambition", "prove" }
                : new[] { "未来", "梦想", "野心", "证明" };
        if (themeId == "heartbreak")
            return UsesEnglishContent()
                ? new[] { "memory", "lost", "heart", "let go" }
                : new[] { "回忆", "失去", "心", "放下" };
        if (themeId == "diss")
            return UsesEnglishContent()
                ? new[] { "bars", "battle", "name", "crown" }
                : new[] { "攻击", "对决", "名字", "皇冠" };
        return UsesEnglishContent()
            ? new[] { "basement", "label", "alive", "sound" }
            : new[] { "地下室", "厂牌", "活着", "声音" };
    }

    private void DrawLyrics()
    {
        if (chapterOneFlowDirectEntry && firstChapterLyricModeSelection < 0)
        {
            DrawFirstChapterLyricModePicker();
            return;
        }
        if (UsesLyricPhraseBuilder())
        {
            DrawLyricPhraseBuilder();
            return;
        }
        DrawLegacyLyrics();
    }

    private void ResetLyricBuilderSession()
    {
        lyricBuilderInitialized = false;
        lyricBuilderDirectionIndex = 0;
        lyricBuilderLineIndex = 0;
        lyricBuilderPolished = false;
        lyricBuilderAnalysis = null;
        lyricBuilderBossFeedback = "";
        bossLyricsAnalysis = null;
        bossLyricReaction = null;
        bossLyricResponse = "";
        bossLyricReactionGeneration++;
        bossLyricAiPending = false;
        bossLyricAiPendingLine = -1;
        bossLyricAiTrace = "BOSS // IDLE";
        lyricRushCards.Clear();
        ClearLyricRushPhraseHistory();
        lyricRushStateLine = -1;
        lyricRushStateDirection = -1;
        lyricRushLastUpdateAt = 0f;
        lyricRushNextSpawnAt = 0f;
        lyricRushMissedCards = 0;
        lyricBuilderThemeBriefIndex = -1;
        lyricBuilderContentLanguage = -1;
        stillAliveLyricTheme = null;
        lyricsAiGenerating = false;
        ResetFirstChapterTemplateInputs();
        ResetLyricRhymeProgress();
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index] = new LyricLineSelection();
    }

    private void EnsureLyricBuilder()
    {
        var activeBrief = Mathf.Clamp(briefIndex, 0, briefTitles.Length - 1);
        var activeLanguage = EffectiveContentLanguageIndex();
        var languageChanged = stillAliveLyricTheme != null &&
                              lyricBuilderContentLanguage != activeLanguage;
        if (stillAliveLyricTheme == null ||
            lyricBuilderThemeBriefIndex != activeBrief || languageChanged)
        {
            var previousDirectionId = languageChanged && lyricBuilderInitialized
                ? stillAliveLyricTheme.directions[Mathf.Clamp(
                    lyricBuilderDirectionIndex, 0,
                    stillAliveLyricTheme.directions.Length - 1)].id
                : "";
            stillAliveLyricTheme = activeBrief == 0
                ? BuildStillAliveLyricTheme()
                : BuildTaskLyricTheme(activeBrief);
            lyricBuilderThemeBriefIndex = activeBrief;
            lyricBuilderContentLanguage = activeLanguage;
            if (languageChanged && lyricBuilderInitialized)
            {
                for (var index = 0;
                     index < stillAliveLyricTheme.directions.Length; index++)
                    if (stillAliveLyricTheme.directions[index].id ==
                        previousDirectionId)
                        lyricBuilderDirectionIndex = index;
                lyricBuilderPolished = false;
                lyricBuilderAnalysis = null;
                for (var index = 0; index < lyricBuilderLines.Length; index++)
                {
                    lyricBuilderLines[index].polishedLine = "";
                    if (lyricBuilderLines[index].confirmed)
                        lyricBuilderLines[index].rawLine =
                            BuildRawLyricLine(index);
                }
                if (UsesFirstChapterGuidedLyrics())
                {
                    ResetFirstChapterTemplateInputs();
                    // Guided lines are authored in the active language. A
                    // language switch must restart the four-line draft;
                    // otherwise line 01 keeps a confirmed sentence while its
                    // player-written ending has just been cleared.
                    for (var index = 0; index < lyricBuilderLines.Length; index++)
                        lyricBuilderLines[index] = new LyricLineSelection();
                    lyricBuilderLineIndex = 0;
                }
                SyncLyricsFromBuilder();
                RebuildLyricRhymeProgress();
                SetLyricBuilderBossFeedback(
                    DirectionIntroFeedback(previousDirectionId));
                ResetLyricRushState();
                return;
            }
            lyricBuilderInitialized = false;
        }
        if (lyricBuilderInitialized) return;
        lyricBuilderInitialized = true;
        ClearLyricRushPhraseHistory();
        lyricBuilderDirectionIndex = 0;
        lyricBuilderLineIndex = 0;
        lyricBuilderPolished = false;
        lyricBuilderAnalysis = null;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index] = new LyricLineSelection();
        ResetFirstChapterTemplateInputs();
        ResetLyricRhymeProgress();
        lyrics = "";
        SetLyricBuilderBossFeedback(UsesFirstChapterGuidedLyrics()
            ? FirstChapterBossPrompt(0)
            : SettingsText(
                "抓住三块短语，拼出第一句。先顺着这次任务的情绪开口。",
                "Catch three phrases and build the first line. Start inside this job's emotion."));
        ResetLyricRushState();
    }

    private SongThemeData BuildTaskLyricTheme(int taskIndex)
    {
        if (producerCollabActive)
            return BuildProducerFeatLyricMode();
        if (LyricWritingModePolicy.IsStandaloneFreeSession(
                freeSessionMode, producerCollabActive, specialDissActive))
            return BuildFreeSessionLyricMode();
        return BuildFirstChapterGuidedTheme(taskIndex);
    }

    private SongThemeData BuildFreeSessionLyricMode()
    {
        var mode = BuildThemeContinuationLyricMode(
            "free_session",
            "FREE SESSION // OPEN VERSE");
        mode.description = SettingsText("输入主题，先确定故事路线；第二、三句填关键落点，最后一句整句自由写。",
            "SET A THEME AND STORY ROUTE; FILL LINES 2–3, THEN WRITE THE WHOLE LAST LINE.");
        var direction = mode.directions[0];
        direction.id = "story_plan";
        direction.displayName = SettingsText("四句故事", "FOUR-LINE STORY");
        direction.description = mode.description;
        direction.verses = new[]
        {
            BuildFirstChapterVerse("image", "建立画面", 0, new LyricPhrase[0]),
            BuildFirstChapterVerse("development", "回忆或小动作", 1, new LyricPhrase[0]),
            BuildFirstChapterVerse("turn", "改变走向", 1, new LyricPhrase[0]),
            BuildFirstChapterVerse("ending", "整句自由收尾", 2, new LyricPhrase[0])
        };
        return mode;
    }

    private SongThemeData BuildProducerFeatLyricMode()
    {
        return BuildThemeContinuationLyricMode(
            "producer_feat",
            "FEAT // BASEMENT CHROME");
    }

    private SongThemeData BuildThemeContinuationLyricMode(string id,
        string title)
    {
        var verses = new[]
        {
            BuildFirstChapterVerse("seed", "用玩家输入的词确认主题并展开开场",
                0, new LyricPhrase[0]),
            BuildFirstChapterVerse("continue_1", "系统续写第二句，玩家只填句尾",
                1, new LyricPhrase[0]),
            BuildFirstChapterVerse("continue_2", "系统续写第三句，玩家只填句尾",
                1, new LyricPhrase[0]),
            BuildFirstChapterVerse("ending", "用自己的整句话收尾",
                2, new LyricPhrase[0])
        };
        return new SongThemeData
        {
            // This is a writing-mode identifier, not a narrative theme.
            id = id,
            title = title,
            description = SettingsText(
                "输入一个词确认主题；第二、三句自动续写，你只填最后一个词。",
                "ENTER ONE WORD TO SET THE THEME; LINES 02 AND 03 CONTINUE AUTOMATICALLY, AND YOU FILL ONLY THE FINAL WORD."),
            directions = new[]
            {
                new RapDirectionData
                {
                    id = "seed_continuation",
                    displayName = SettingsText("主题续写", "THEME CONTINUATION"),
                    description = SettingsText(
                        "主题词展开第一句；第二、三句接着写，只把句尾留给你。",
                        "THE THEME WORD OPENS LINE 01; LINES 02 AND 03 CONTINUE IT AND LEAVE ONLY THE ENDING TO YOU."),
                    mood = SettingsText("由玩家的词决定", "DEFINED BY THE PLAYER'S WORD"),
                    keywords = new string[0],
                    verses = verses
                }
            }
        };
    }

    private RapDirectionData BuildTaskDirection(int taskIndex, string id,
        string displayName, string description, string mood, int rotation)
    {
        var sourceLines = (UsesEnglishContent()
                ? suggestedVersesEnglish[taskIndex] : suggestedVerses[taskIndex]).Split(
            new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var verses = new VerseData[4];
        var purposes = UsesEnglishContent()
            ? new[] { "SET THE SCENE", "MAKE A MOVE", "RAISE THE PRESSURE", "LAND THE PUNCHLINE" }
            : new[] { "交代场景", "开始行动", "推高压力", "落下狠句" };
        for (var lineIndex = 0; lineIndex < verses.Length; lineIndex++)
        {
            var verse = new VerseData
            {
                phase = lineIndex == 0 ? "problem" : lineIndex == 1
                    ? "action" : lineIndex == 2 ? "emotion" : "punchline",
                purpose = purposes[lineIndex]
            };
            for (var option = 0; option < 4; option++)
            {
                var sourceIndex = (lineIndex + option + rotation) % sourceLines.Length;
                var parts = SplitTaskLineForRush(sourceLines[sourceIndex]);
                verse.openings.Add(TaskRushPhrase(parts[0], "opening", id,
                    mood, option, lineIndex));
                verse.actions.Add(TaskRushPhrase(parts[1], "action", id,
                    mood, option, lineIndex));
                verse.endings.Add(TaskRushPhrase(parts[2], "ending", id,
                    mood, option, lineIndex));
            }
            AddRushWildcard(verse.openings, SettingsText(
                    "烤面包机也懂这种感觉", "My toaster knows this feeling"),
                "opening", id, verse.phase, "WEIRD", 24, 58, 92, 86);
            AddRushWildcard(verse.actions, SettingsText(
                    "我跟天花板争个不停", "I argue with the ceiling"),
                "action", id, verse.phase, "WEIRD", 20, 64, 94, 88);
            AddRushWildcard(verse.endings, SettingsText(
                    "群聊会记住这一幕", "the group chat will remember"),
                "ending", id, verse.phase, "WEIRD", 28, 62, 88, 92);
            verses[lineIndex] = verse;
        }
        return new RapDirectionData
        {
            id = id,
            displayName = displayName,
            description = description,
            mood = mood,
            keywords = UsesEnglishContent()
                ? new[] { keywordsEnglish[taskIndex], briefMoodsEnglish[taskIndex] }
                : new[] { keywords[taskIndex], briefMoods[taskIndex] },
            verses = verses
        };
    }

    private static string[] SplitTaskLineForRush(string source)
    {
        if (ContainsCjk(source))
        {
            var compact = (source ?? "").Replace(" ", "").Trim();
            if (compact.Length < 3)
                return new[] { compact, "继续往前", "让它落下" };
            var cjkFirstBreak = Mathf.Clamp(Mathf.CeilToInt(compact.Length / 3f),
                1, compact.Length - 2);
            var cjkSecondBreak = Mathf.Clamp(Mathf.CeilToInt(compact.Length * 2f / 3f),
                cjkFirstBreak + 1, compact.Length - 1);
            return new[]
            {
                compact.Substring(0, cjkFirstBreak),
                compact.Substring(cjkFirstBreak, cjkSecondBreak - cjkFirstBreak),
                compact.Substring(cjkSecondBreak)
            };
        }
        var words = (source ?? "").Trim().TrimEnd(',', '.', '!', '?')
            .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 3)
            return new[] { source ?? "", "keep it moving", "let it land" };
        var firstBreak = Mathf.Clamp(Mathf.CeilToInt(words.Length / 3f), 1,
            words.Length - 2);
        var secondBreak = Mathf.Clamp(Mathf.CeilToInt(words.Length * 2f / 3f),
            firstBreak + 1, words.Length - 1);
        return new[]
        {
            string.Join(" ", words, 0, firstBreak),
            string.Join(" ", words, firstBreak, secondBreak - firstBreak),
            string.Join(" ", words, secondBreak, words.Length - secondBreak)
        };
    }

    private static LyricPhrase TaskRushPhrase(string text, string type,
        string theme, string mood, int option, int lineIndex)
    {
        return new LyricPhrase
        {
            text = text,
            type = type,
            theme = theme,
            mood = mood,
            tag = option == 0 ? "CORE" : option == 1 ? "REAL" :
                option == 2 ? "TURN" : "WILD",
            syllables = Mathf.Max(2, (text ?? "").Split(' ').Length * 2),
            rhyme = type == "ending" ? LastLyricWord(text) : "",
            familyId = "brief_" + lineIndex + "_" + option,
            motifId = theme,
            storyScore = option < 2 ? 78 : 62,
            emotionScore = mood == "angry" ? 78 : 68,
            weirdScore = option == 3 ? 32 : 6,
            viralScore = option == 3 ? 62 : 42
        };
    }

    private SongThemeData BuildStillAliveLyricTheme()
    {
        return BuildFirstChapterGuidedTheme(0);
    }

    private RapDirectionData BuildUndergroundDirection()
    {
        const string id = "underground";
        var mood = SettingsText("坚定", "confident");
        return new RapDirectionData
        {
            id = id,
            displayName = SettingsText("地下精神", "UNDERGROUND"),
            description = SettingsText("小房间，真声音，不需要聚光灯。",
                "Keep it real. Small room, real sound, no spotlight."),
            mood = mood,
            keywords = UsesEnglishContent()
                ? new[] { "basement", "underground", "real sound", "small room", "no spotlight" }
                : new[] { "地下室", "地下精神", "真实声音", "小房间", "没有聚光灯" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", SettingsText("交代困境", "INTRODUCE THE PROBLEM"),
                    new[] { "From this basement", "Nobody knows this place", "They forgot our name", "Down in the underground" },
                    new[] { "we keep making noise", "we keep creating", "we rebuild again", "we write our story" },
                    new[] { "they will hear us", "we are still here", "this is not the end", "remember our name" }),
                BuildVerse(id, mood, "action", SettingsText("开始行动", "TAKE ACTION"),
                    new[] { "In this broken room", "With no spotlight", "Hidden in the city", "Back in the shadows" },
                    new[] { "I keep working", "I make my music", "I fight through the night", "I build from nothing" },
                    new[] { "one day they'll know", "my voice gets louder", "we won't disappear", "this place survives" }),
                BuildVerse(id, mood, "resolve", SettingsText("站稳立场", "HOLD YOUR GROUND"),
                    new[] { "Night after night", "When the power cuts", "Even with no crowd", "Through the dust and silence" },
                    new[] { "we keep the tapes rolling", "we guard this sound", "we push past the doubt", "we turn pain into rhythm" },
                    new[] { "the signal stays alive", "we refuse to fade", "our roots hold firm", "the room still shakes" }),
                BuildVerse(id, mood, "punchline", SettingsText("落下狠句", "LAND THE PUNCHLINE"),
                    new[] { "Remember this basement", "When they call us finished", "Say the name UNDERGO", "From the place they forgot" },
                    new[] { "we turn the silence loud", "we bring the whole room back", "we carve it into history", "we make the city listen" },
                    new[] { "this is only the start", "UNDERGO survives", "remember our name", "we are still alive" })
            }
        };
    }

    private RapDirectionData BuildComebackDirection()
    {
        const string id = "comeback";
        var mood = SettingsText("振作", "hopeful");
        return new RapDirectionData
        {
            id = id,
            displayName = SettingsText("重新出发", "COMEBACK"),
            description = SettingsText("重建厂牌，让整座城重新记住名字。",
                "Rebuild the label and make the city remember the name."),
            mood = mood,
            keywords = UsesEnglishContent()
                ? new[] { "comeback", "rise again", "legacy", "remember name" }
                : new[] { "回归", "重新站起", "传承", "记住名字" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", SettingsText("交代困境", "INTRODUCE THE PROBLEM"),
                    new[] { "Once we filled this room", "After the crowd moved on", "They left us in the dust", "When the lights went dark" },
                    new[] { "we counted every loss", "we watched the numbers fall", "we almost lost the sound", "we stood beside the ruins" },
                    new[] { "but the spark remained", "but the dream stayed close", "but we kept one mic", "but we never said goodbye" }),
                BuildVerse(id, mood, "action", SettingsText("开始行动", "TAKE ACTION"),
                    new[] { "Now we raise the shutters", "Piece by piece", "With every new take", "Starting from zero" },
                    new[] { "we rebuild the label", "we bring the speakers back", "we put the team together", "we turn losses into fuel" },
                    new[] { "the comeback begins", "the room wakes up again", "our name returns tonight", "the future starts right here" }),
                BuildVerse(id, mood, "resolve", SettingsText("站稳立场", "HOLD YOUR GROUND"),
                    new[] { "Step by step", "Louder every night", "With the city watching", "When the old fans return" },
                    new[] { "we rise above the doubt", "we carry on the legacy", "we make the whole block move", "we prove the work was worth it" },
                    new[] { "no one can erase us", "the momentum won't stop", "they'll recognize the name", "we are stronger than before" }),
                BuildVerse(id, mood, "punchline", SettingsText("落下狠句", "LAND THE PUNCHLINE"),
                    new[] { "Write it on the skyline", "Tell everybody listening", "Put UNDERGO in lights", "When they ask who came back" },
                    new[] { "we claim the next chapter", "we take our place again", "we turn survival into victory", "we make the city remember" },
                    new[] { "this label isn't done", "this is our return", "remember our name", "we are still alive" })
            }
        };
    }

    private RapDirectionData BuildDesperateDirection()
    {
        const string id = "desperate";
        var mood = SettingsText("紧迫", "angry");
        return new RapDirectionData
        {
            id = id,
            displayName = SettingsText("最后一搏", "DESPERATE"),
            description = SettingsText("没钱，没有退路，只剩这一次。",
                "One last chance. No money, no safety net, one shot."),
            mood = mood,
            keywords = UsesEnglishContent()
                ? new[] { "last chance", "no money", "one shot", "nothing left" }
                : new[] { "最后机会", "没有钱", "孤注一掷", "一无所有" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", SettingsText("交代困境", "INTRODUCE THE PROBLEM"),
                    new[] { "Rent is due tomorrow", "With the last light flickering", "No money in the drawer", "One mic left in the room" },
                    new[] { "we count what remains", "we hear the walls closing in", "we bet it all tonight", "we face the final warning" },
                    new[] { "nothing else is left", "this could be the end", "time is running out", "we have one shot" }),
                BuildVerse(id, mood, "action", SettingsText("开始行动", "TAKE ACTION"),
                    new[] { "Before the doors close", "With our last twenty yuan", "On the final night", "While the landlord calls again" },
                    new[] { "I press record", "we spend it on the sound", "I put my fear on tape", "we make one final track" },
                    new[] { "make every second count", "leave nothing in reserve", "let the whole truth out", "turn panic into fire" }),
                BuildVerse(id, mood, "resolve", SettingsText("站稳立场", "HOLD YOUR GROUND"),
                    new[] { "Even if my hands shake", "When the room feels smaller", "With everything at stake", "If nobody comes back" },
                    new[] { "I keep my voice steady", "we hold the line together", "I rap through the pressure", "we refuse to go quiet" },
                    new[] { "I won't waste this chance", "we do not disappear", "the fear becomes the fuel", "the silence cannot win" }),
                BuildVerse(id, mood, "punchline", SettingsText("落下狠句", "LAND THE PUNCHLINE"),
                    new[] { "If this is the last song", "When the final light goes out", "Tell them what happened here", "With one breath remaining" },
                    new[] { "we scream into the city", "I leave my name on tape", "we give the room a heartbeat", "we turn the ending around" },
                    new[] { "this is not the end", "our last shot lands", "remember our name", "we are still alive" })
            }
        };
    }

    private VerseData BuildVerse(string theme, string mood, string phase,
        string purpose, string[] openings, string[] actions, string[] endings)
    {
        var verse = new VerseData { phase = phase, purpose = purpose };
        AddPhrases(verse.openings, openings, "opening", theme, mood, phase);
        AddPhrases(verse.actions, actions, "action", theme, mood, phase);
        AddPhrases(verse.endings, endings, "ending", theme, mood, phase);
        AddRushWildcard(verse.openings, "My toaster knows my pain", "opening",
            theme, phase, "WEIRD", 18, 54, 96, 88);
        AddRushWildcard(verse.actions, "I fight the purple chicken", "action",
            theme, phase, "WEIRD", 12, 62, 100, 94);
        AddRushWildcard(verse.endings, "the vending machine remembers us", "ending",
            theme, phase, "ODD", 30, 48, 82, 78);
        return verse;
    }

    private void AddPhrases(List<LyricPhrase> target, string[] source,
        string type, string theme, string mood, string phase)
    {
        for (var index = 0; index < source.Length; index++)
        {
            var localizedText = LocalizedStillAlivePhrase(
                theme, phase, type, index, source[index]);
            target.Add(new LyricPhrase
            {
                text = localizedText,
                type = type,
                theme = theme,
                mood = mood,
                tag = RegularLyricPhraseTag(theme, type),
                syllables = ContainsCjk(localizedText)
                    ? localizedText.Replace(" ", "").Length
                    : EstimateEnglishSyllables(localizedText),
                rhyme = LastLyricWord(localizedText),
                familyId = phase + "_" + type + "_" + index,
                motifId = DetectLyricMotif(source[index]),
                storyScore = 62 + index * 4,
                emotionScore = 54 + (index % 3) * 8,
                weirdScore = 4 + index * 2,
                viralScore = 28 + index * 6
            });
        }
    }

    private static string RegularLyricPhraseTag(string theme, string type)
    {
        if (theme == "comeback")
            return type == "action" ? "COMEBACK" : type == "ending" ? "RISE" : "LEGACY";
        if (theme == "desperate")
            return type == "action" ? "ONE SHOT" : type == "ending" ? "PRESSURE" : "RAW";
        return type == "opening" ? "UNDERGROUND" : type == "action" ? "REAL" : "DEFIANT";
    }

    private void AddRushWildcard(List<LyricPhrase> target, string text,
        string type, string theme, string phase, string tag, int story,
        int emotion, int weird, int viral)
    {
        var localizedText = LocalizedLyricWildcard(text);
        target.Add(new LyricPhrase
        {
            text = localizedText,
            type = type,
            theme = theme,
            mood = "surreal",
            tag = tag,
            syllables = ContainsCjk(localizedText)
                ? localizedText.Replace(" ", "").Length
                : EstimateEnglishSyllables(localizedText),
            rhyme = LastLyricWord(localizedText),
            familyId = phase + "_wild_" + type,
            motifId = "weird",
            storyScore = story,
            emotionScore = emotion,
            weirdScore = weird,
            viralScore = viral
        });
    }

    private static int EstimateEnglishSyllables(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var count = 0;
        var previousVowel = false;
        var lower = value.ToLowerInvariant();
        for (var index = 0; index < lower.Length; index++)
        {
            var vowel = "aeiouy".IndexOf(lower[index]) >= 0;
            if (vowel && !previousVowel) count++;
            previousVowel = vowel;
        }
        return Mathf.Max(1, count);
    }

    private static string LastLyricWord(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var parts = value.Trim().Split(' ');
        return parts[parts.Length - 1].Trim('\'', ',', '.', '!', '?').ToLowerInvariant();
    }

    private static string DetectLyricMotif(string value)
    {
        var lower = (value ?? "").ToLowerInvariant();
        if (lower.Contains("basement") || lower.Contains("room")) return "place";
        if (lower.Contains("name") || lower.Contains("undergo")) return "name";
        if (lower.Contains("alive") || lower.Contains("survive")) return "alive";
        if (lower.Contains("sound") || lower.Contains("noise") || lower.Contains("music")) return "sound";
        return "";
    }

    private RapDirectionData CurrentLyricDirection()
    {
        EnsureLyricBuilder();
        return stillAliveLyricTheme.directions[Mathf.Clamp(
            lyricBuilderDirectionIndex, 0, stillAliveLyricTheme.directions.Length - 1)];
    }

    private VerseData CurrentLyricVerse()
    {
        return CurrentLyricDirection().verses[Mathf.Clamp(
            lyricBuilderLineIndex, 0, lyricBuilderLines.Length - 1)];
    }

    private void DrawLyricPhraseBuilder()
    {
        EnsureLyricBuilder();
        EnsureLyricRushState();
        UpdateLyricRushCards();
        var plate = LyricPlateLocalRect();
        GUI.color = Color.white;
        var pageTexture = UsesStudioConsoleLyricLayout()
            ? lyricStudioConsoleFullPageV8Texture
            : lyricPhraseRushFullPageV2Texture != null
                ? lyricPhraseRushFullPageV2Texture
                : lyricPhraseRushPlateTexture;
        if (pageTexture != null)
        {
            GUI.DrawTexture(plate, pageTexture,
                ScaleMode.StretchToFill, true);
            if (UsesStudioConsoleLyricLayout())
            {
                // Pull the baked rose hardware into the same deep-violet family
                // as the Beat desk. Runtime rhyme hits can still use rose as a
                // semantic reward color instead of tinting the whole workstation.
                GUI.color = new Color(.15f, .055f, .34f, .13f);
                GUI.DrawTexture(plate, whiteTexture);
                GUI.color = Color.white;
            }
        }
        else
        {
            GUI.color = new Color(.020f, .023f, .042f, 1f);
            GUI.DrawTexture(plate, whiteTexture);
            DrawLyricBuilderGrid(plate);
        }

        if (UsesStudioConsoleLyricLayout())
            DrawStudioLyricHeaderStrip();

        DrawLyricBuilderBoss();
        if (LyricBuilderAllLinesConfirmed())
            DrawCompletedLyricReview();
        else
        {
            DrawLyricRushStream();
            DrawLyricRushCurrentLine();
        }
        DrawLyricBuilderControls();
        GUI.color = Color.white;
    }

    private bool UsesStudioConsoleLyricLayout()
    {
        return UsesFirstChapterGuidedLyrics() &&
               lyricStudioConsoleFullPageV8Texture != null;
    }

    private void DrawStudioLyricHeaderStrip()
    {
        DrawLyricHardwareCaption(LyricPlateRect(76f, 13f, 430f, 34f),
            "UNDERGO // LYRIC CONSOLE", lyricConsolePurpleBright,
            TextAnchor.MiddleLeft, 11);
        DrawLyricHardwareCaption(LyricPlateRect(1240f, 13f, 310f, 34f),
            stillAliveLyricTheme.title.ToUpperInvariant() +
            SettingsText("  //  第一段", "  //  FIRST VERSE"),
            new Color(.56f, .70f, .72f), TextAnchor.MiddleRight, 9);
    }

    private void DrawLyricHardwareCaption(Rect rect, string text,
        Color accentColor, TextAnchor alignment, int fontSize)
    {
        // A narrow screwed-in legend plate. Dynamic text must feel printed on
        // the console instead of floating over the painted hardware texture.
        GUI.color = new Color(.001f, .001f, .004f, .74f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 3f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.060f, .046f, .071f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.18f, .13f, .20f, .72f);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            rect.width - 2f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            1f, rect.height - 2f), whiteTexture);
        GUI.color = new Color(.008f, .008f, .014f, .96f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);

        var lampOnRight = alignment == TextAnchor.MiddleRight ||
                          alignment == TextAnchor.UpperRight ||
                          alignment == TextAnchor.LowerRight;
        var lampX = lampOnRight ? rect.xMax - 12f : rect.x + 7f;
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .90f);
        GUI.DrawTexture(new Rect(lampX, rect.center.y - 2f, 4f, 4f),
            whiteTexture);
        var lineWidth = Mathf.Min(76f, rect.width * .23f);
        var lineX = lampOnRight ? rect.xMax - 17f - lineWidth : rect.x + 16f;
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .58f);
        GUI.DrawTexture(new Rect(lineX, rect.yMax - 4f, lineWidth, 1f),
            whiteTexture);

        var textRect = new Rect(rect.x + (lampOnRight ? 10f : 18f),
            rect.y + 1f, rect.width - 28f, rect.height - 2f);
        var labelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = fontSize,
            alignment = alignment,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontStyle = FontStyle.Normal
        };
        DrawPinnedLabel(new Rect(textRect.x + 1f, textRect.y + 1f,
                textRect.width, textRect.height), text, labelStyle,
            new Color(0f, 0f, 0f, .92f));
        DrawPinnedLabel(textRect, text, labelStyle,
            new Color(.72f + accentColor.r * .12f,
                .70f + accentColor.g * .10f,
                .72f + accentColor.b * .08f));
        GUI.color = Color.white;
    }

    private void DrawLyricBuilderGrid(Rect rect)
    {
        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .035f);
        for (var x = rect.x; x < rect.xMax; x += 24f)
            GUI.DrawTexture(new Rect(x, rect.y, 1f, rect.height), whiteTexture);
        for (var y = rect.y; y < rect.yMax; y += 24f)
            GUI.DrawTexture(new Rect(rect.x, y, rect.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawLyricBuilderBoss()
    {
        var studioLayout = UsesStudioConsoleLyricLayout();
        // Match the Beat page: the mentor occupies one 134 px status strip.
        // Stage navigation belongs to the writing deck below that strip.
        var portraitImage = studioLayout
            // Beat draws the phone boss in a 103 px square. Use the same
            // source-space footprint here so changing pages no longer makes
            // the character jump in size.
            ? LyricPlateRect(49f, 108f, 105f, 105f)
            : LyricPlateRect(113f, 68f, 154f, 145f);
        DrawBeatBossPortrait(portraitImage);
        if (!studioLayout)
            DrawPinnedLabel(LyricPlateRect(101f, 48f, 178f, 22f),
                SettingsText("老板 // 在线", "BOSS // LIVE"),
                BuilderStyle(9, TextAnchor.MiddleCenter, false), beatIce);

        var feedback = studioLayout
            ? LyricPlateRect(208f, 102f, 650f, 105f)
            : LyricPlateRect(386f, 48f, 632f, 132f);
        if (studioLayout)
            DrawLyricBakedScreenContent(feedback, beatIce);
        else
            DrawIntegratedLyricScreen(feedback, beatIce);
        var headerStyle = studioLayout
            ? new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 11
            }
            : BuilderStyle(9, TextAnchor.MiddleLeft, false);
        var lineStyle = studioLayout
            ? new GUIStyle(beatHardwareSmallLabelStyle)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 11
            }
            : BuilderStyle(9, TextAnchor.MiddleRight, false);
        var hasConfirmedLines = ConfirmedLyricLineCount() > 0;
        var allLinesConfirmed = LyricBuilderAllLinesConfirmed();
        // The studio console already frames this as the boss feedback screen.
        // Its former 19 px metadata strip was nearly invisible against the
        // baked hardware and left the actual response floating too low.
        if (!studioLayout)
        {
            DrawPinnedLabel(new Rect(feedback.x + 10f, feedback.y + 3f,
                    feedback.width - 190f, 16f),
                allLinesConfirmed
                    ? SettingsText("老板点评 // 最终审阅",
                        "BOSS REVIEW // FINAL CHECK")
                    : hasConfirmedLines
                    ? SettingsText("老板反应 // 刚确认的第 ",
                        "BOSS REACTION // CONFIRMED LINE ") +
                      Mathf.Clamp(ConfirmedLyricLineCount(), 1, 4).ToString("00")
                    : SettingsText("老板反馈 // 写词室",
                        "BOSS RESPONSE // LYRIC LAB"),
                headerStyle, beatIce);
            DrawPinnedLabel(new Rect(feedback.xMax - 180f, feedback.y + 3f,
                    170f, 16f),
                stillAliveLyricTheme.title + " // " +
                (allLinesConfirmed ? 4 : lyricBuilderLineIndex + 1) + " / 4",
                lineStyle,
                new Color(.65f, .90f, .91f));
        }
        var visibleFeedback = VisibleLyricBuilderBossFeedback();
        var feedbackBody = studioLayout
            ? new Rect(feedback.x + 14f, feedback.y + 5f,
                feedback.width - 28f, feedback.height - 10f)
            : new Rect(feedback.x + 8f, feedback.y + 21f,
                feedback.width - 16f, feedback.height - 26f);
        var feedbackStyle = studioLayout
            ? new GUIStyle(smallStyle)
            {
                fontSize = 13,
                wordWrap = true,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 4, 1, 2)
            }
            : BuilderStyle(allLinesConfirmed ? 10 : 12,
                TextAnchor.MiddleCenter, true);
        if (studioLayout)
        {
            var feedbackContent = new GUIContent(visibleFeedback ?? "");
            while (feedbackStyle.fontSize > 8 &&
                   feedbackStyle.CalcHeight(feedbackContent,
                       feedbackBody.width) > feedbackBody.height)
                feedbackStyle.fontSize--;
        }
        if (!studioLayout)
            feedbackStyle.padding = new RectOffset(8, 8, 2, 2);
        DrawPinnedLabel(feedbackBody, visibleFeedback, feedbackStyle,
            studioLayout ? Color.white : new Color(.76f, .94f, .96f));

        var bpm = studioLayout
            ? LyricPlateRect(890f, 102f, 102f, 79f)
            : LyricPlateRect(1119f, 52f, 141f, 51f);
        var style = studioLayout
            ? LyricPlateRect(1007f, 102f, 102f, 79f)
            : LyricPlateRect(1282f, 52f, 139f, 51f);
        var mood = studioLayout
            ? LyricPlateRect(1124f, 102f, 102f, 79f)
            : LyricPlateRect(1445f, 52f, 136f, 51f);
        DrawIntegratedLyricReadout(bpm, beatBpms[beatIndex] + " BPM");
        DrawIntegratedLyricReadout(style, LyricBeatStyleReadout());
        DrawIntegratedLyricReadout(mood,
            CurrentLyricDirection().mood.ToUpperInvariant());

        var waveform = studioLayout
            ? LyricPlateRect(1253f, 102f, 292f, 106f)
            : LyricPlateRect(1119f, 137f, 282f, 82f);
        DrawIntegratedLyricWaveform(waveform);
        var line = studioLayout
            ? LyricPlateRect(1454f, 211f, 91f, 24f)
            : LyricPlateRect(1447f, 139f, 131f, 79f);
        if (!studioLayout)
            DrawIntegratedLyricScreen(line,
                LyricBuilderAllLinesConfirmed() ? acid : beatIce);
        DrawPinnedLabel(line,
            LyricBuilderAllLinesConfirmed()
                ? SettingsText("歌词完成", "VERSE READY")
                : SettingsText("第 ", "LINE ") +
                  (lyricBuilderLineIndex + 1) + " / 4",
            BuilderStyle(studioLayout ? 8 : 10,
                TextAnchor.MiddleCenter, !studioLayout),
            LyricBuilderAllLinesConfirmed() ? acid : beatIce);

        if (UsesFirstChapterGuidedLyrics())
        {
            var stageLabels = UsesFreeStoryPlanLyrics()
                ? new[]
                {
                    SettingsText("01 画面", "01 IMAGE"),
                    SettingsText("02 展开", "02 DEVELOP"),
                    SettingsText("03 转折", "03 TURN"),
                    SettingsText("04 收尾", "04 ENDING")
                }
                : lyricBuilderThemeBriefIndex == 0
                ? new[]
                {
                    SettingsText("01 地点", "01 PLACE"),
                    SettingsText("02 行动", "02 ACTION"),
                    SettingsText("03 冲突", "03 CONFLICT"),
                    SettingsText("04 收尾", "04 ENDING")
                }
                : new[]
                {
                    SettingsText("01 开场", "01 OPENING"),
                    SettingsText("02 推进", "02 MOVE"),
                    SettingsText("03 压力", "03 PRESSURE"),
                    SettingsText("04 收尾", "04 ENDING")
                };
            for (var index = 0; index < stageLabels.Length; index++)
            {
                var stageRect = studioLayout
                    ? LyricPlateRect(210f + index * 160f,
                        210f, 158f, 44f)
                    : LyricPlateRect(415f + index * 143f,
                        211f, 130f, 38f);
                var locked = index > 0 &&
                             !lyricBuilderLines[index - 1].confirmed;
                var tooltip = locked
                    ? SettingsText("先确认上一句，再进入这一步",
                        "CONFIRM THE PREVIOUS LINE TO UNLOCK THIS STEP")
                    : FirstChapterLineGoal(index) +
                      SettingsText("\n点击修改这句",
                          "\nCLICK TO EDIT THIS LINE");
                if (DrawIntegratedLyricDirectionTab(stageRect,
                        stageLabels[index], index == lyricBuilderLineIndex,
                        locked, tooltip))
                    SelectLyricBuilderLine(index);
            }
            GUI.color = Color.white;
            return;
        }

        var directionTabs = new[]
        {
            LyricPlateRect(415f, 211f, 161f, 38f),
            LyricPlateRect(608f, 211f, 170f, 38f),
            LyricPlateRect(818f, 211f, 171f, 38f)
        };
        for (var index = 0; index < stillAliveLyricTheme.directions.Length;
             index++)
        {
            var direction = stillAliveLyricTheme.directions[index];
            var locked = AnyLyricLineConfirmed() &&
                         index != lyricBuilderDirectionIndex;
            if (DrawIntegratedLyricDirectionTab(directionTabs[index],
                    direction.displayName,
                    index == lyricBuilderDirectionIndex, locked,
                    direction.description))
                SelectLyricDirection(index);
        }
        GUI.color = Color.white;
    }

    private void DrawIntegratedLyricScreen(Rect rect, Color accentColor)
    {
        // Lyrics screens share the same grounded mixer construction as the
        // studio hardware: a recessed graphite well, hard bevels and a dim
        // smoked CRT. Accent colors behave like lamps, not painted panels.
        GUI.color = new Color(.002f, .002f, .006f, .78f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f,
            rect.width - 1f, rect.height - 1f), whiteTexture);
        GUI.color = new Color(.055f, .041f, .070f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.16f, .12f, .19f, .88f);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            rect.width - 2f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f,
            2f, rect.height - 2f), whiteTexture);
        GUI.color = new Color(.003f, .006f, .013f, .98f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, rect.height - 8f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .26f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f,
            rect.width - 10f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 6f,
            rect.width - 10f, 1f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .045f);
        for (var y = rect.y + 7f; y < rect.yMax - 6f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 6f, y,
                rect.width - 12f, 1f), whiteTexture);
        GUI.color = new Color(.34f, .27f, .39f, .65f);
        GUI.DrawTexture(new Rect(rect.xMax - 3f, rect.y + 3f,
            2f, rect.height - 6f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 3f,
            rect.width - 6f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawLyricBakedScreenContent(Rect rect, Color accentColor)
    {
        // V5 already contains the metal bezel and recessed CRT frame. This
        // helper adds only glass/scanline content so the runtime UI cannot
        // create a second, misaligned frame on top of the baked one.
        GUI.color = new Color(.002f, .005f, .010f, .62f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .20f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
            whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .035f);
        for (var y = rect.y + 3f; y < rect.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x, y, rect.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawIntegratedLyricReadout(Rect rect, string text)
    {
        var studioLayout = UsesStudioConsoleLyricLayout();
        var displayText = text ?? "";
        if (!studioLayout)
            DrawIntegratedLyricScreen(rect, beatRose);
        // The studio-console texture already contains the recessed glass,
        // bevel, shadow and scanlines for these three readouts. Painting an
        // additional black screen here creates a second rectangular edge and
        // makes the value look like a label floating above the hardware.
        // Studio mode therefore draws only the live text into the baked glass.
        var readoutStyle = studioLayout
            ? new GUIStyle(beatHardwareLabelStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = true,
                padding = new RectOffset(0, 0, 0, 0)
            }
            : BuilderFittedStyle(displayText, rect.width - 8f,
                rect.height - 8f);
        var labelRect = rect;
        if (studioLayout)
        {
            // Centre the actual one-line glyph box instead of asking IMGUI to
            // centre the font's much taller line metrics. This pixel font has
            // asymmetric ascent/descent data, which made all three readouts
            // look pinned to the upper half of their glass despite using
            // MiddleCenter.
            labelRect = new Rect(rect.x + 3f, rect.y + 3f,
                rect.width - 6f, rect.height - 6f);
            var content = new GUIContent(displayText);
            var hasWrapPoint = displayText.IndexOf(' ') >= 0 ||
                               displayText.IndexOf('\n') >= 0 ||
                               ContainsCjk(displayText);
            // These CRTs are tall enough for two lines. Wrapping a preset such
            // as BOOM BAP is much more legible than shrinking the entire value
            // until it fits on one line.
            while (readoutStyle.fontSize > 11 &&
                   (readoutStyle.CalcHeight(content,
                        labelRect.width - 6f) > labelRect.height - 4f ||
                    !hasWrapPoint &&
                    readoutStyle.CalcSize(content).x >
                        labelRect.width - 6f))
                readoutStyle.fontSize--;
            var glyphHeight = Mathf.Ceil(readoutStyle.CalcHeight(content,
                labelRect.width));
            // The visible pixels sit above the metric baseline in this font.
            // Apply a deliberate optical offset, then clamp the result inside
            // the glass so neither Chinese nor Latin glyphs can touch a bezel.
            var opticalY = Mathf.Round(rect.center.y - glyphHeight * .5f + 7f);
            opticalY = Mathf.Clamp(opticalY, rect.y + 7f,
                rect.yMax - glyphHeight - 5f);
            labelRect = new Rect(labelRect.x, opticalY,
                labelRect.width, glyphHeight);
        }
        DrawPinnedLabel(labelRect, displayText,
            readoutStyle,
            lyricConsolePurpleBright);
    }

    private string LyricBeatStyleReadout()
    {
        // These small CRTs identify the production family. The full preset
        // name remains available elsewhere, but cannot fit this physical
        // display without being clipped and appearing off-centre.
        switch (Mathf.Clamp(beatIndex, 0, beatNames.Length - 1))
        {
            case 0: return "TRAP";
            case 1: return "BOOM BAP";
            case 2: return "PLUGGNB";
            case 3: return "UK DRILL";
            case 4: return "G-FUNK";
            case 5: return "CHROME";
            case 6: return "Y2K";
            default: return "BEAT";
        }
    }

    private void DrawIntegratedLyricWaveform(Rect rect)
    {
        if (UsesStudioConsoleLyricLayout())
            DrawLyricBakedScreenContent(rect, lyricConsolePurple);
        else
            DrawIntegratedLyricScreen(rect, lyricConsolePurple);
        GUI.BeginGroup(new Rect(rect.x + 5f, rect.y + 4f,
            rect.width - 10f, rect.height - 8f));
        var width = rect.width - 10f;
        var height = rect.height - 8f;
        const int barCount = 28;
        var barWidth = Mathf.Max(1f, width / (barCount * 2f));
        for (var index = 0; index < barCount; index++)
        {
            var phase = Time.unscaledTime * 3.2f + index * 1.73f;
            var barHeight = height * (.16f +
                .48f * Mathf.Abs(Mathf.Sin(phase)));
            GUI.color = new Color(lyricConsolePurpleBright.r,
                lyricConsolePurpleBright.g, lyricConsolePurpleBright.b,
                index % 5 == 0 ? .92f : .58f);
            GUI.DrawTexture(new Rect(index * width / barCount,
                (height - barHeight) * .5f, barWidth, barHeight),
                whiteTexture);
        }
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    private bool DrawIntegratedLyricDirectionTab(Rect rect, string text,
        bool selected, bool locked, string tooltip)
    {
        var hovered = !locked && rect.Contains(Event.current.mousePosition);
        if (UsesStudioConsoleLyricLayout())
        {
            // The physical tabs are already baked into the console texture.
            // Only light the glass, status lamp and underline here; repainting
            // the whole tab is what made the label look pasted on.
            var inner = new Rect(rect.x + 8f, rect.y + 8f,
                rect.width - 16f, rect.height - 15f);
            if (selected || hovered)
            {
                GUI.color = selected
                    ? new Color(beatIce.r, beatIce.g, beatIce.b, .075f)
                    : new Color(beatIce.r, beatIce.g, beatIce.b, .028f);
                GUI.DrawTexture(inner, whiteTexture);
            }
            var accent = selected ? beatIce : new Color(.28f, .23f, .32f);
            GUI.color = new Color(accent.r, accent.g, accent.b,
                selected ? .95f : .46f);
            GUI.DrawTexture(new Rect(rect.x + 12f, rect.yMax - 7f,
                rect.width - 24f, selected ? 2f : 1f), whiteTexture);
            var tabStyle = new GUIStyle(smallStyle)
            {
                fontSize = UsesEnglishContent() ? 12 : 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };

            // Centre the lamp and caption as one unit. A fixed lamp at the
            // far-left plus a separately centred caption made every label
            // look shifted, especially on the short Chinese stage names.
            const float lampSize = 4f;
            const float lampGap = 6f;
            var captionContent = new GUIContent(text ?? "");
            var maximumCaptionWidth = rect.width - 28f;
            // CONFLICT/PRESSURE and the Japanese/Korean labels can be wider
            // than the glass opening. Clamping only the label rectangle made
            // Unity clip the first or last glyph. Fit the font before laying
            // out the centred lamp+caption group instead.
            while (tabStyle.fontSize > 9 &&
                   tabStyle.CalcSize(captionContent).x > maximumCaptionWidth)
                tabStyle.fontSize--;
            var captionWidth = Mathf.Min(
                tabStyle.CalcSize(captionContent).x,
                maximumCaptionWidth);
            var groupWidth = lampSize + lampGap + captionWidth;
            var groupX = Mathf.Round(rect.center.x - groupWidth * .5f);
            var groupCenterY = Mathf.Round(rect.center.y + 1f);
            GUI.DrawTexture(new Rect(groupX,
                groupCenterY - lampSize * .5f, lampSize, lampSize),
                whiteTexture);
            // GUI.color multiplies every label color. Reset after drawing the
            // dim lamp, otherwise inactive captions are tinted almost black.
            GUI.color = Color.white;
            var labelRect = new Rect(groupX + lampSize + lampGap,
                rect.y + 2f, captionWidth, rect.height - 2f);
            DrawPinnedLabel(new Rect(labelRect.x + 1f, labelRect.y + 1f,
                    labelRect.width, labelRect.height), text, tabStyle,
                new Color(0f, 0f, 0f, .94f));
            DrawPinnedLabel(labelRect, text, tabStyle,
                locked ? new Color(.46f, .43f, .50f)
                    : selected ? new Color(.86f, .98f, 1f)
                        : hovered ? new Color(1f, .91f, .72f)
                            : new Color(.84f, .78f, .86f));
            if (hovered) UseHandCursor(rect);
            var studioPreviousEnabled = GUI.enabled;
            GUI.enabled = studioPreviousEnabled && !locked;
            var studioClicked = UiButton(rect,
                new GUIContent("", tooltip), GUIStyle.none);
            GUI.enabled = studioPreviousEnabled;
            GUI.color = Color.white;
            return studioClicked;
        }

        GUI.color = locked
            ? new Color(.012f, .012f, .018f, .96f)
            : selected
                ? new Color(.055f, .26f, .31f, .96f)
                : hovered
                    ? new Color(.055f, .09f, .12f, .96f)
                    : new Color(.018f, .022f, .030f, .96f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        GUI.color = selected ? beatIce : new Color(.29f, .24f, .34f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 2f,
            rect.width - 6f, 2f), whiteTexture);
        if (selected)
            GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 4f,
                rect.width - 10f, 2f), whiteTexture);
        DrawPinnedLabel(rect, text,
            BuilderStyle(10, TextAnchor.MiddleCenter, false),
            locked ? new Color(.31f, .30f, .35f) : Color.white);
        if (hovered) UseHandCursor(rect);
        var previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !locked;
        var clicked = UiButton(rect, new GUIContent("", tooltip),
            GUIStyle.none);
        GUI.enabled = previousEnabled;
        GUI.color = Color.white;
        return clicked;
    }

    private void DrawLyricTopReadout(Rect rect, string text)
    {
        GUI.color = new Color(.66f, .95f, .98f);
        GUI.Label(rect, text, BuilderFittedStyle(text, rect.width - 8f,
            rect.height - 8f));
    }

    private void DrawLyricRushStream()
    {
        if (UsesStudioConsoleLyricLayout())
        {
            if (lyricBuilderLineIndex == 0 && UsesFixedTaskOpeningChoice())
                DrawFirstChapterChoiceStream();
            else
                DrawFirstChapterFillStream();
            return;
        }

        var firstChapterFillMode = UsesFirstChapterGuidedLyrics();
        GUI.color = firstChapterFillMode ? beatRose : beatIce;
        GUI.Label(LyricPlateRect(75f, 266f, 420f, 28f),
            (firstChapterFillMode
                ? SettingsText("填词 // ", "FILL THE LINE // ")
                : SettingsText("词块流 // ", "PHRASE STREAM // ")) +
            CurrentLyricVerse().purpose,
            BuilderStyle(13, TextAnchor.MiddleLeft, false));
        if (!firstChapterFillMode && lyricBuilderLineIndex > 0)
            DrawPreviousLyricRhymeChip(LyricPlateRect(500f, 266f, 264f, 28f));
        GUI.color = new Color(.72f, .58f, .84f);
        GUI.Label(LyricPlateRect(775f, 266f, 258f, 28f),
            firstChapterFillMode
                ? SettingsText("输入后确认", "TYPE, THEN CONFIRM")
                : SettingsText("点击卡片抓住它", "CLICK A CARD TO CATCH IT"),
            BuilderStyle(9, TextAnchor.MiddleRight, false));
        if (firstChapterFillMode)
        {
            if (lyricBuilderLineIndex == 0 && UsesFixedTaskOpeningChoice())
                DrawFirstChapterChoiceStream();
            else
                DrawFirstChapterFillStream();
            return;
        }

        var chute = LyricPlateRect(75f, 293f, 960f, 420f);
        tutorialLyricsTextRect = TutorialContentRect(chute);
        GUI.BeginGroup(chute);
        var local = new Rect(0f, 0f, chute.width, chute.height);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .025f);
        GUI.DrawTexture(local, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .68f);
        GUI.DrawTexture(new Rect(8f, 22f, local.width - 16f, 2f), whiteTexture);
        GUI.Label(new Rect(8f, 1f, local.width - 16f, 20f),
            SettingsText("混合掉落 // 点击后自动归位",
                "MIXED DROP // CLICK TO AUTO-SLOT"),
            BuilderStyle(9, TextAnchor.MiddleCenter, false));
        GUI.color = Color.white;

        var cardArea = new Rect(0f, 25f, local.width, local.height - 25f);
        GUI.BeginGroup(cardArea);

        for (var index = lyricRushCards.Count - 1; index >= 0; index--)
        {
            var card = lyricRushCards[index];
            var phrase = RushPhrase(card.phraseType, card.phraseIndex);
            if (phrase == null) continue;
            var cardWidth = Mathf.Min(270f, cardArea.width * .30f);
            const float cardHeight = 72f;
            var x = Mathf.Clamp01(card.normalizedX) *
                    (cardArea.width - cardWidth);
            var y = card.normalizedY * (cardArea.height - cardHeight - 12f);
            var cardRect = new Rect(x, y, cardWidth, cardHeight);
            if (DrawLyricRushCard(cardRect, phrase, card.phraseType,
                    card.phraseIndex))
            {
                SetLyricRhymePopupAnchor(cardRect.center);
                lyricRushCards.RemoveAt(index);
                SelectLyricPhrase(card.phraseType, card.phraseIndex);
                if (!UsesFirstChapterGuidedLyrics())
                    lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
                        Time.unscaledTime + .28f);
                break;
            }
        }
        DrawLyricRhymeBonusPopup(cardArea);
        GUI.EndGroup();
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .92f);
        GUI.Label(new Rect(0f, local.height - 18f, local.width, 18f),
            SettingsText("漏接区 // 放掉，或者抓住它",
                "MISS ZONE  //  LET IT GO OR CATCH IT"),
            BuilderStyle(8, TextAnchor.MiddleCenter, false));
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    private bool DrawLyricRushCard(Rect rect, LyricPhrase phrase, int phraseType,
        int phraseIndex)
    {
        var accentColor = PhraseRushAccent(phrase);
        var typeColor = PhraseRushTypeAccent(phraseType);
        var hovered = rect.Contains(Event.current.mousePosition);
        if (UsesFirstChapterGuidedLyrics())
        {
            var hardwareAccent = hovered ? beatIce : beatRose;
            DrawIntegratedLyricScreen(rect, hardwareAccent);
            GUI.color = new Color(hardwareAccent.r, hardwareAccent.g,
                hardwareAccent.b, hovered ? .18f : .075f);
            GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 7f,
                rect.width - 14f, rect.height - 14f), whiteTexture);
            GUI.color = hardwareAccent;
            GUI.DrawTexture(new Rect(rect.x + 10f, rect.y + 9f,
                6f, 6f), whiteTexture);
            var text = DisplayedLyricPhraseText(phrase, phraseType,
                phraseIndex, lyricBuilderLineIndex);
            if (lyricBuilderLineIndex == 0 &&
                !UsesFixedTaskOpeningChoice())
                text = FirstChapterOpeningStarter(phrase) +
                       SettingsText(" ______", " ______");
            var textRect = new Rect(rect.x + 18f, rect.y + 6f,
                rect.width - 36f, rect.height - 22f);
            var keyStyle = BuilderStyle(16,
                TextAnchor.MiddleCenter, true);
            keyStyle.padding = new RectOffset(0, 0, 0, 0);
            var keyContent = new GUIContent(text ?? "");
            while (keyStyle.fontSize > 12 &&
                   keyStyle.CalcHeight(keyContent, textRect.width) >
                   textRect.height)
                keyStyle.fontSize--;
            keyStyle.alignment = TextAnchor.MiddleCenter;
            DrawPinnedLabel(textRect, text, keyStyle,
                new Color(.96f, .70f, .84f));
            DrawPinnedLabel(new Rect(rect.x + 14f, rect.yMax - 23f,
                    rect.width - 28f, 16f),
                LocalizedLyricTag(phrase.tag) + "  //  " +
                FirstChapterLineRole(lyricBuilderLineIndex),
                BuilderStyle(7, TextAnchor.MiddleCenter, false),
                new Color(.86f, .46f, .68f));
            UseHandCursor(rect);
            GUI.color = Color.white;
            return UiButton(rect,
                new GUIContent("", LocalizedLyricTag(phrase.tag)),
                GUIStyle.none);
        }
        GUI.color = hovered ? Color.white : new Color(.90f, .90f, .90f, 1f);
        if (lyricPhraseRushCardTexture != null)
            GUI.DrawTexture(rect, lyricPhraseRushCardTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            GUI.color = new Color(.87f, .82f, .70f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = typeColor;
        GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 6f,
            rect.width - 18f, hovered ? 3f : 2f), whiteTexture);

        var ink = BuilderStyle(10, TextAnchor.MiddleCenter, true);
        ink.normal.textColor = new Color(.055f, .045f, .065f);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 42f),
            DisplayedLyricPhraseText(phrase, phraseType, phraseIndex,
                lyricBuilderLineIndex), ink);
        GUI.color = new Color(accentColor.r * .76f, accentColor.g * .76f,
            accentColor.b * .76f, 1f);
        var tagRect = new Rect(rect.x + 11f, rect.yMax - 26f,
            ShowLyricRoleHints() ? Mathf.Min(78f, rect.width * .42f)
                : rect.width - 22f, 19f);
        GUI.DrawTexture(tagRect, whiteTexture);
        var tagText = LocalizedLyricTag(phrase.tag);
        DrawLyricRushBadgeText(tagRect, tagText);
        if (ShowLyricRoleHints())
        {
            var typeText = UsesFirstChapterGuidedLyrics()
                ? FirstChapterLineRole(lyricBuilderLineIndex)
                : LyricPhraseTypeLabel(phraseType);
            var typeRect = new Rect(rect.xMax - 92f, rect.yMax - 26f, 81f, 19f);
            GUI.color = new Color(typeColor.r * .76f, typeColor.g * .76f,
                typeColor.b * .76f, 1f);
            GUI.DrawTexture(typeRect, whiteTexture);
            DrawLyricRushBadgeText(typeRect, typeText);
        }
        UseHandCursor(rect);
        GUI.color = Color.white;
        return UiButton(rect, new GUIContent("", LocalizedLyricTag(phrase.tag)),
            GUIStyle.none);
    }

    private void DrawLyricRushBadgeText(Rect rect, string text)
    {
        var badgeStyle = BuilderStyle(9, TextAnchor.MiddleCenter, false);
        badgeStyle.fontStyle = FontStyle.Bold;
        DrawPinnedLabel(new Rect(rect.x + 1f, rect.y + 1f,
                rect.width, rect.height), text, badgeStyle,
            new Color(.01f, .012f, .018f, .88f));
        DrawPinnedLabel(rect, text, badgeStyle, Color.white);
        GUI.color = Color.white;
    }

    private void DrawLyricRushCurrentLine()
    {
        if (UsesFirstChapterGuidedLyrics())
        {
            DrawFirstChapterCurrentLine();
            return;
        }
        GUI.color = beatIce;
        GUI.Label(LyricPlateRect(1117f, 270f, 350f, 35f),
            SettingsText("当前句 // ", "CURRENT LINE // ") +
            (lyricBuilderLineIndex + 1) + " / 4",
            BuilderStyle(14, TextAnchor.MiddleLeft, false));
        GUI.color = beatLavender;
        GUI.Label(LyricPlateRect(1480f, 270f, 95f, 35f),
            SelectedRushSlotCount() + " / 3",
            BuilderStyle(11, TextAnchor.MiddleRight, false));
        DrawLyricRhymeChainBadge(LyricPlateRect(1300f, 270f, 170f, 31f));

        DrawLyricRushSlot(LyricPlateRect(1082f, 325f, 84f, 90f),
            LyricPlateRect(1168f, 325f, 345f, 90f),
            LyricSlotLabel(0), 0, beatIce);
        DrawLyricRushSlot(LyricPlateRect(1082f, 439f, 84f, 90f),
            LyricPlateRect(1168f, 439f, 345f, 90f),
            LyricSlotLabel(1), 1,
            new Color(.92f, .72f, .28f));
        DrawLyricRushSlot(LyricPlateRect(1082f, 553f, 84f, 90f),
            LyricPlateRect(1168f, 553f, 345f, 90f),
            LyricSlotLabel(2), 2, beatRose);

        GUI.color = beatLavender;
        GUI.Label(LyricPlateRect(1168f, 666f, 345f, 77f),
            CurrentLineHasAllPhrases()
                ? SettingsText("三块已经就位。确认后进入下一句。",
                    "ALL THREE PARTS ARE IN. CONFIRM TO CONTINUE.")
                : SettingsText("继续抓卡，把这一句拼完整。",
                    "KEEP CATCHING CARDS TO COMPLETE THE LINE."),
            BuilderStyle(9, TextAnchor.UpperLeft, true));

        var preview = LyricPlateRect(90f, 726f, 928f, 47f);
        GUI.color = beatIce;
        GUI.Label(new Rect(preview.x + 10f, preview.y + 2f,
            105f, preview.height - 4f),
            SettingsText("句子预览", "LINE PREVIEW"),
            BuilderStyle(9, TextAnchor.MiddleLeft, false));
        GUI.color = CurrentLineHasAllPhrases()
            ? new Color(.86f, .97f, .98f) : new Color(.56f, .72f, .76f);
        var previewText = BuildCurrentRushPreview();
        var previewStyle = BuilderFittedStyle(previewText,
            preview.width - 140f, preview.height - 8f);
        previewStyle.richText = true;
        GUI.Label(new Rect(preview.x + 118f, preview.y + 2f,
            preview.width - 132f, preview.height - 4f), previewText,
            previewStyle);
        GUI.color = Color.white;
    }

    private bool ShowLyricRoleHints()
    {
        // All standard songs now use the same guided writing grammar.
        return UsesFirstChapterGuidedLyrics();
    }

    private string LyricSlotLabel(int phraseType)
    {
        return ShowLyricRoleHints()
            ? LyricPhraseTypeLabel(phraseType)
            : (phraseType + 1).ToString("00");
    }

    private void DrawLyricRushSlot(Rect labelRect, Rect slotRect, string title,
        int phraseType, Color accentColor)
    {
        GUI.color = accentColor;
        GUI.Label(labelRect, title,
            BuilderStyle(8, TextAnchor.MiddleCenter, false));
        var selectedIndex = SelectedPhraseIndex(phraseType);
        if (selectedIndex < 0)
        {
            GUI.color = new Color(.42f, .39f, .49f);
            GUI.Label(slotRect, SettingsText("抓一张“" + title + "”卡",
                    "CATCH A " + title + " CARD"),
                BuilderStyle(9, TextAnchor.MiddleCenter, false));
            return;
        }
        var phrase = RushPhrase(phraseType, selectedIndex);
        if (phrase == null) return;
        var paper = new Rect(slotRect.x + 5f, slotRect.y + 5f,
            slotRect.width - 38f, slotRect.height - 10f);
        GUI.color = Color.white;
        if (lyricPhraseRushCardTexture != null)
            GUI.DrawTexture(paper, lyricPhraseRushCardTexture,
                ScaleMode.StretchToFill, true);
        GUI.color = new Color(.08f, .055f, .075f);
        var slotText = DisplayedLyricPhraseText(phrase, phraseType,
            selectedIndex, lyricBuilderLineIndex);
        GUI.Label(new Rect(paper.x + 11f, paper.y + 7f,
                paper.width - 22f, paper.height - 14f), slotText,
            BuilderFittedStyle(slotText, paper.width - 26f,
                paper.height - 18f));
        GUI.color = accentColor;
        var removeRect = new Rect(slotRect.xMax - 27f,
            slotRect.center.y - 12f, 23f, 24f);
        if (DrawLyricPlateButton(removeRect, "X", beatRose, false, true,
                SettingsText("移除这个词块", "Remove this phrase"), 9))
            RemoveCurrentLyricPhrase(phraseType);
        GUI.color = Color.white;
    }

    private void DrawLyricBuilderControls()
    {
        var studioLayout = UsesStudioConsoleLyricLayout();
        if (studioLayout)
        {
            DrawStudioLyricBuilderControls();
            return;
        }
        var backRect = studioLayout
            ? LyricPlateRect(15f, 806f, 240f, 125f)
            : LyricPlateRect(67f, 815f, 204f, 104f);
        if (DrawLyricPlateButton(backRect, SettingsText("<  返回", "<  BACK"),
                beatLavender, false, true,
                SettingsText("返回 Beat 页面", "Return to the Beat page"), 11))
        {
            NavigateBack();
            return;
        }
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        var canClearLine = UsesFirstChapterGuidedLyrics()
            ? !string.IsNullOrWhiteSpace(
                firstChapterTemplateInputs[lyricBuilderLineIndex])
            : line.openingIndex >= 0 || line.actionIndex >= 0 ||
              line.endingIndex >= 0;
        var clearRect = studioLayout
            ? LyricPlateRect(258f, 806f, 245f, 125f)
            : LyricPlateRect(327f, 815f, 204f, 104f);
        if (DrawLyricPlateButton(clearRect, SettingsText("清空这句", "CLEAR LINE"),
                beatLavender, false,
                canClearLine && !bossLyricAiPending,
                SettingsText("清空这句，词块继续下落",
                    "Clear this line and keep the stream moving"), 10))
            ClearCurrentLyricLine();
        var confirmRect = studioLayout
            ? LyricPlateRect(510f, 806f, 375f, 125f)
            : LyricPlateRect(589f, 813f, 245f, 106f);
        var firstChapterPhraseLine = false;
        if (studioLayout)
        {
            DrawLyricPlateButton(confirmRect,
                SettingsText("完成 ", "COMPLETED ") +
                ConfirmedLyricLineCount() + " / 4", beatIce,
                false, false,
                SettingsText("已完成的歌词数量",
                    "Number of completed lyric lines"), 12);
        }
        else if (DrawLyricPlateButton(confirmRect,
                firstChapterAiOpeningPending
                    ? SettingsText("厂牌写手正在构思……", "LABEL WRITER WORKING...")
                    : firstChapterPhraseLine
                    ? SettingsText("选卡自动确认\n", "AUTO SAVE ON PICK\n") +
                      ConfirmedLyricLineCount() + " / 4"
                    : SettingsText("确认这句\n", "CONFIRM LINE\n") +
                      ConfirmedLyricLineCount() + " / 4", beatIce,
                false, !firstChapterPhraseLine && CurrentLineHasAllPhrases(),
                firstChapterPhraseLine
                    ? SettingsText("点击任意一张 Phrase 卡后自动保存",
                        "Picking a Phrase card saves the line automatically")
                    : UsesFirstChapterGuidedLyrics()
                        ? SettingsText("保存你填写的歌词并进入下一句",
                            "Save your words and continue")
                        : SettingsText("保存这句并开始下一轮",
                            "Save this line and start the next rush"), 11))
            ConfirmCurrentLyricLine();

        var recordRect = studioLayout
            ? LyricPlateRect(898f, 806f, 290f, 125f)
            : LyricPlateRect(872f, 815f, 246f, 104f);
        tutorialLyricsContinueRect = TutorialContentRect(recordRect);
        if (DrawLyricPlateButton(recordRect,
                LyricBuilderAllLinesConfirmed()
                    ? SettingsText("进入录音", "TO RECORD")
                    : SettingsText("歌词未完成", "VERSE NOT READY"),
                acid, false, LyricBuilderAllLinesConfirmed(),
                SettingsText("带着完成的四句歌词进入录音",
                    "Record with the completed four-line guide"), 11))
            EnterGuidedRecordingFromLyricBuilder();
        var freestyleRect = studioLayout
            ? LyricPlateRect(1195f, 806f, 330f, 125f)
            : LyricPlateRect(1179f, 814f, 269f, 105f);
        if (DrawLyricPlateButton(freestyleRect,
                SettingsText("即兴\n录音", "FREESTYLE\nRECORD"),
                lyricConsolePurpleBright, false, true,
                SettingsText("不带歌词引导录音，当前草稿会保留。",
                    "Record without a lyric guide. Your Phrase Rush draft stays saved."),
                13))
            EnterFreestyleFromLyricBuilder();
        GUI.color = Color.white;
    }

    private void DrawStudioLyricBuilderControls()
    {
        // V8 follows the approved six-key footer. Confirmation is a primary
        // hardware action here—not a small duplicate button inside the writing
        // screen—so every stage keeps the same bottom navigation rhythm.
        var backRect = LyricPlateRect(16f, 776f, 199f, 132f);
        if (DrawLyricPlateButton(backRect,
                SettingsText("<  返回", "<  BACK"), beatLavender,
                false, true,
                SettingsText("返回 Beat 页面", "Return to the Beat page"), 11))
        {
            NavigateBack();
            return;
        }

        var line = lyricBuilderLines[lyricBuilderLineIndex];
        var canClearLine = UsesFirstChapterGuidedLyrics()
            ? !string.IsNullOrWhiteSpace(
                firstChapterTemplateInputs[lyricBuilderLineIndex])
            : line.openingIndex >= 0 || line.actionIndex >= 0 ||
              line.endingIndex >= 0;
        var clearRect = LyricPlateRect(218f, 776f, 229f, 132f);
        if (DrawLyricPlateButton(clearRect,
                SettingsText("清空这句", "CLEAR LINE"), beatRose,
                false, canClearLine && !bossLyricAiPending,
                SettingsText("清空当前句并重新填写",
                    "Clear the current line and rewrite it"), 11))
            ClearCurrentLyricLine();

        var confirmRect = LyricPlateRect(450f, 776f, 258f, 132f);
        tutorialLyricsGenerateRect = TutorialContentRect(confirmRect);
        if (DrawLyricPlateButton(confirmRect,
                firstChapterAiOpeningPending
                    ? SettingsText("厂牌写手正在构思……", "LABEL WRITER WORKING...")
                    : SettingsText("确认这一句  ▶", "CONFIRM LINE  ▶"), beatIce,
                false, CurrentLineHasAllPhrases(),
                SettingsText("保存歌词并进入下一句",
                    "Save the line and continue"), 11))
            ConfirmCurrentLyricLine();

        var progressRect = LyricPlateRect(711f, 776f, 222f, 132f);
        DrawLyricPlateButton(progressRect,
            SettingsText("完成 ", "COMPLETED ") +
            ConfirmedLyricLineCount() + " / 4", beatLavender,
            false, false,
            SettingsText("已完成的歌词数量",
                "Number of completed lyric lines"), 11);

        var recordRect = LyricPlateRect(936f, 776f, 279f, 132f);
        tutorialLyricsContinueRect = TutorialContentRect(recordRect);
        if (DrawLyricPlateButton(recordRect,
                LyricBuilderAllLinesConfirmed()
                    ? SettingsText("进入录音", "TO RECORD")
                    : SettingsText("歌词未完成", "VERSE NOT READY"),
                acid, false, LyricBuilderAllLinesConfirmed(),
                SettingsText("带着完成的四句歌词进入录音",
                    "Record with the completed four-line guide"), 11,
                LyricPlateRect(982f, 785f, 214f, 104f)))
            EnterGuidedRecordingFromLyricBuilder();

        var freestyleRect = LyricPlateRect(1218f, 776f, 278f, 132f);
        if (DrawLyricPlateButton(freestyleRect,
                SettingsText("即兴录音", "FREESTYLE RECORD"),
                lyricConsolePurpleBright, false, true,
                SettingsText("不带歌词引导录音，当前草稿会保留。",
                    "Record without a lyric guide. Your draft stays saved."),
                12, LyricPlateRect(1231f, 785f, 235f, 104f)))
            EnterFreestyleFromLyricBuilder();
        GUI.color = Color.white;
    }

    private bool DrawLyricPlateButton(Rect rect, string text, Color accentColor,
        bool selected, bool enabled, string tooltip, int fontSize,
        Rect studioFaceOverride = default(Rect))
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
            Event.current.button == 0;
        var offset = pressed ? 2f : 0f;
        if (UsesStudioConsoleLyricLayout())
        {
            // V9 already contains correctly positioned footer bezels. Drawing
            // a second shell sampled from the recording page produced a
            // visibly offset double frame. Only tint the baked inner face.
            // Footer cells have different bezel widths in the V9 artwork.
            // The two recording actions pass their measured inner-face bounds
            // so the tint membrane and its highlight stay inside the metal.
            var bakedFace = studioFaceOverride.width > 0f
                ? new Rect(studioFaceOverride.x,
                    studioFaceOverride.y + offset,
                    studioFaceOverride.width, studioFaceOverride.height)
                : new Rect(rect.x + rect.width * .07f,
                    rect.y + rect.height * .17f + offset,
                    rect.width * .86f, rect.height * .66f);
            GUI.color = new Color(accentColor.r, accentColor.g,
                accentColor.b, enabled
                    ? pressed ? .15f : hovered ? .09f : .025f
                    : .015f);
            GUI.DrawTexture(bakedFace, whiteTexture);
            GUI.color = new Color(accentColor.r, accentColor.g,
                accentColor.b, enabled ? hovered ? .92f : .42f : .08f);
            GUI.DrawTexture(new Rect(bakedFace.x + 5f, bakedFace.y + 4f,
                bakedFace.width - 10f, pressed ? 2f : 1f), whiteTexture);
            GUI.color = Color.white;
            var bakedButtonStyle = BuilderStyle(fontSize,
                TextAnchor.MiddleCenter, true);
            bakedButtonStyle.padding = new RectOffset(8, 8, 4, 4);
            DrawPinnedLabel(bakedFace, text, bakedButtonStyle,
                enabled ? new Color(.91f, .86f, .93f)
                    : new Color(.35f, .32f, .38f));
            if (!enabled) return false;
            UseHandCursor(rect);
            return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
        }
        var face = new Rect(rect.x + 10f + offset, rect.y + 10f + offset,
            rect.width - 20f, rect.height - 22f);
        GUI.color = new Color(.002f, .002f, .006f, .86f);
        GUI.DrawTexture(new Rect(face.x + 3f, face.y + 5f,
            face.width, face.height), whiteTexture);
        var lamp = enabled ? (hovered ? .30f : selected ? .25f : .15f) : .025f;
        GUI.color = new Color(
            .025f + accentColor.r * lamp,
            .020f + accentColor.g * lamp,
            .032f + accentColor.b * lamp, 1f);
        GUI.DrawTexture(face, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            enabled ? hovered ? .95f : .56f : .12f);
        GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f,
            face.width - 4f, 2f), whiteTexture);
        GUI.color = new Color(.30f, .22f, .34f, enabled ? .82f : .30f);
        GUI.DrawTexture(new Rect(face.x + 2f, face.yMax - 4f,
            face.width - 4f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(face.xMax - 4f, face.y + 3f,
            3f, face.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
            enabled ? .90f : .18f);
        GUI.DrawTexture(new Rect(face.x + 8f, face.y + 8f, 5f, 5f),
            whiteTexture);

        var buttonStyle = BuilderStyle(fontSize, TextAnchor.MiddleCenter, true);
        buttonStyle.normal.textColor = enabled
            ? new Color(.88f, .82f, .90f) : new Color(.31f, .29f, .34f);
        GUI.Label(new Rect(face.x + 8f, face.y + 4f,
            face.width - 16f, face.height - 8f), text, buttonStyle);
        GUI.color = Color.white;
        if (!enabled) return false;
        UseHandCursor(rect);
        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void EnsureLyricRushState()
    {
        if (lyricRushStateLine == lyricBuilderLineIndex &&
            lyricRushStateDirection == lyricBuilderDirectionIndex) return;
        ResetLyricRushState();
    }

    private void ResetLyricRushState()
    {
        lyricRushCards.Clear();
        lyricRushStateLine = lyricBuilderLineIndex;
        lyricRushStateDirection = lyricBuilderDirectionIndex;
        lyricRushRandom = new System.Random(unchecked(Environment.TickCount +
            lyricBuilderDirectionIndex * 977 + lyricBuilderLineIndex * 131));
        lyricRushBagCursor = lyricRushRandom.Next(0, lyricRushTypeBag.Length);
        lyricRushLastUpdateAt = Time.unscaledTime;
        lyricRushNextSpawnAt = Time.unscaledTime + 1.1f;
        lyricRushMissedCards = 0;
        if (LyricBuilderAllLinesConfirmed()) return;
        if (UsesFirstChapterGuidedLyrics())
            return;
        // Seed every internal role, but mix their screen positions. Clicking
        // a card still routes it to the correct sentence slot automatically.
        for (var phraseType = 0; phraseType < 3; phraseType++)
        {
            SpawnLyricRushCard(phraseType, .04f);
            SpawnLyricRushCard(phraseType, .32f);
        }
    }

    private void UpdateLyricRushCards()
    {
        if (Event.current.type != EventType.Repaint || LyricBuilderAllLinesConfirmed())
            return;
        var now = Time.unscaledTime;
        var delta = Mathf.Clamp(now - lyricRushLastUpdateAt, 0f, .08f);
        lyricRushLastUpdateAt = now;
        // The first teaching line is a deliberate three-choice console, not a
        // falling-card stream. Keeping the choices fixed makes the authored
        // progression legible and matches the approved studio layout.
        if (UsesStudioConsoleLyricLayout() && lyricBuilderLineIndex == 0)
            return;
        for (var index = lyricRushCards.Count - 1; index >= 0; index--)
        {
            lyricRushCards[index].normalizedY += lyricRushCards[index].speed * delta;
            if (lyricRushCards[index].normalizedY <= 1.04f) continue;
            lyricRushCards.RemoveAt(index);
            lyricRushMissedCards++;
        }
        if (UsesFirstChapterGuidedLyrics())
            return;
        // Always respect the timer. The old count check bypassed this delay
        // whenever the player caught several cards quickly, which could add a
        // new card on every repaint and stack them at the top of the chute.
        if (now < lyricRushNextSpawnAt) return;
        var spawned = lyricRushCards.Count < 8 && SpawnLyricRushCard(-.16f);
        lyricRushNextSpawnAt = now + (spawned
            ? LyricRushRange(.62f, .94f)
            : .18f);
        if (lyricRushMissedCards > 0 && lyricRushMissedCards % 6 == 0)
            SetLyricBuilderBossFeedback(SettingsText(
                "没抓到也没关系，下一块会继续掉下来。别只盯着看，凭感觉选。",
                "Missing one is fine. Another phrase is coming—choose by instinct, not certainty."));
    }

    private bool SpawnLyricRushCard(float normalizedY)
    {
        if (lyricRushRandom == null)
            lyricRushRandom = new System.Random(Environment.TickCount);
        return SpawnLyricRushCard(NextLyricRushPhraseType(), normalizedY);
    }

    private bool SpawnLyricRushCard(int phraseType, float normalizedY)
    {
        if (lyricRushRandom == null)
            lyricRushRandom = new System.Random(Environment.TickCount);
        phraseType = Mathf.Clamp(phraseType, 0, 2);
        var phrases = RushPhraseList(phraseType);
        if (phrases == null || phrases.Count == 0) return false;
        if (!TryChooseLyricRushNormalizedX(normalizedY, out var normalizedX))
            return false;
        var candidates = new List<int>();
        var selected = SelectedPhraseIndex(phraseType);
        for (var phraseIndex = 0; phraseIndex < phrases.Count; phraseIndex++)
        {
            if (phraseIndex == selected) continue;
            var phraseKey = LyricPhraseUniqueKey(phrases[phraseIndex]);
            if (IsLyricPhraseActive(phraseKey) ||
                IsLyricPhraseUsedInVerse(phraseKey) ||
                lyricRushRecentPhraseKeySet.Contains(phraseKey))
                continue;
            candidates.Add(phraseIndex);
        }
        // A very slow player can exhaust the 24-card recent window for one
        // role. Relax only the recent-history rule; never duplicate a card
        // that is visible now or already used in the four-line verse.
        if (candidates.Count == 0)
            for (var phraseIndex = 0; phraseIndex < phrases.Count; phraseIndex++)
            {
                if (phraseIndex == selected) continue;
                var phraseKey = LyricPhraseUniqueKey(phrases[phraseIndex]);
                if (IsLyricPhraseActive(phraseKey) ||
                    IsLyricPhraseUsedInVerse(phraseKey))
                    continue;
                candidates.Add(phraseIndex);
            }
        if (candidates.Count == 0) return false;

        var chosenPhraseIndex = WeightedLyricRushCandidate(candidates, phrases);
        RememberLyricRushPhrase(phrases[chosenPhraseIndex]);
        lyricRushCards.Add(new LyricRushCard
        {
            id = ++lyricRushNextCardId,
            phraseType = phraseType,
            phraseIndex = chosenPhraseIndex,
            normalizedX = normalizedX,
            normalizedY = normalizedY,
            // From the top of the chute to the miss zone this is about four
            // seconds: long enough to read, short enough to require a choice.
            speed = .25f
        });
        return true;
    }

    private bool TryChooseLyricRushNormalizedX(float normalizedY,
        out float normalizedX)
    {
        // Three lanes keep cards readable while still allowing a mixed falling
        // order. A lane is unavailable until its previous card has moved by a
        // full card height plus a small breathing gap.
        var lanes = new[] { .02f, .50f, .98f };
        var start = lyricRushRandom != null ? lyricRushRandom.Next(0, lanes.Length) : 0;
        var direction = lyricRushRandom != null && lyricRushRandom.Next(0, 2) == 0
            ? -1 : 1;
        for (var offset = 0; offset < lanes.Length; offset++)
        {
            var laneIndex = (start + direction * offset + lanes.Length) % lanes.Length;
            var candidate = lanes[laneIndex];
            var blocked = false;
            for (var index = 0; index < lyricRushCards.Count; index++)
            {
                var active = lyricRushCards[index];
                // Horizontal normalized positions map across the card's travel
                // width; .42 is slightly wider than one 270px card.
                if (Mathf.Abs(active.normalizedX - candidate) >= .42f)
                    continue;
                if (Mathf.Abs(active.normalizedY - normalizedY) >= .27f)
                    continue;
                blocked = true;
                break;
            }
            if (!blocked)
            {
                normalizedX = candidate;
                return true;
            }
        }
        normalizedX = .5f;
        return false;
    }

    private static string LyricPhraseUniqueKey(LyricPhrase phrase)
    {
        if (phrase == null) return "";
        if (!string.IsNullOrWhiteSpace(phrase.id))
            return "ID:" + phrase.id.Trim().ToUpperInvariant();
        var text = !string.IsNullOrWhiteSpace(phrase.english)
            ? phrase.english : !string.IsNullOrWhiteSpace(phrase.chinese)
                ? phrase.chinese : phrase.text;
        return "TEXT:" + (text ?? "").Trim().ToUpperInvariant();
    }

    private bool IsLyricPhraseActive(string phraseKey)
    {
        if (string.IsNullOrEmpty(phraseKey)) return false;
        for (var index = 0; index < lyricRushCards.Count; index++)
        {
            var card = lyricRushCards[index];
            if (LyricPhraseUniqueKey(RushPhrase(card.phraseType,
                    card.phraseIndex)) == phraseKey)
                return true;
        }
        return false;
    }

    private bool IsLyricPhraseUsedInVerse(string phraseKey)
    {
        if (string.IsNullOrEmpty(phraseKey)) return false;
        var direction = CurrentLyricDirection();
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length; lineIndex++)
        {
            var selection = lyricBuilderLines[lineIndex];
            var verse = direction.verses[Mathf.Clamp(lineIndex, 0,
                direction.verses.Length - 1)];
            if (selection.openingIndex >= 0 &&
                selection.openingIndex < verse.openings.Count &&
                LyricPhraseUniqueKey(verse.openings[selection.openingIndex]) == phraseKey)
                return true;
            if (selection.actionIndex >= 0 &&
                selection.actionIndex < verse.actions.Count &&
                LyricPhraseUniqueKey(verse.actions[selection.actionIndex]) == phraseKey)
                return true;
            if (selection.endingIndex >= 0 &&
                selection.endingIndex < verse.endings.Count &&
                LyricPhraseUniqueKey(verse.endings[selection.endingIndex]) == phraseKey)
                return true;
        }
        return false;
    }

    private void RememberLyricRushPhrase(LyricPhrase phrase)
    {
        var phraseKey = LyricPhraseUniqueKey(phrase);
        if (string.IsNullOrEmpty(phraseKey) ||
            lyricRushRecentPhraseKeySet.Contains(phraseKey))
            return;
        lyricRushRecentPhraseKeys.Enqueue(phraseKey);
        lyricRushRecentPhraseKeySet.Add(phraseKey);
        while (lyricRushRecentPhraseKeys.Count > LyricRushRecentPhraseLimit)
            lyricRushRecentPhraseKeySet.Remove(
                lyricRushRecentPhraseKeys.Dequeue());
    }

    private void ClearLyricRushPhraseHistory()
    {
        lyricRushRecentPhraseKeys.Clear();
        lyricRushRecentPhraseKeySet.Clear();
    }

    private int WeightedLyricRushCandidate(List<int> candidates,
        List<LyricPhrase> phrases)
    {
        if (candidates == null || candidates.Count == 0) return -1;
        var normalWeight = 70;
        var deepWeight = 15;
        var weirdWeight = 10;
        if (lyricBuilderDirectionIndex == 1)
        {
            normalWeight = 60;
            deepWeight = 22;
            weirdWeight = 13;
        }
        else if (lyricBuilderDirectionIndex == 2)
        {
            normalWeight = 43;
            deepWeight = 20;
            weirdWeight = 27;
        }
        var roll = lyricRushRandom.Next(0, 100);
        var wanted = roll < normalWeight ? "NORMAL" :
            roll < normalWeight + deepWeight ? "DEEP" :
            roll < normalWeight + deepWeight + weirdWeight ? "WEIRD" : "SPECIAL";
        var matching = new List<int>();
        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            var flavor = phrases[candidate].flavor ?? "NORMAL";
            var matches = wanted == "SPECIAL"
                ? flavor == "ABSURD" || flavor == "NEAR_MISS"
                : flavor == wanted;
            if (matches) matching.Add(candidate);
        }
        var pool = matching.Count > 0 ? matching : candidates;
        return pool[lyricRushRandom.Next(0, pool.Count)];
    }

    private int NextLyricRushPhraseType()
    {
        var endingMissing = SelectedPhraseIndex(2) < 0;
        var endingVisible = false;
        for (var index = 0; index < lyricRushCards.Count; index++)
            if (lyricRushCards[index].phraseType == 2) endingVisible = true;
        if (endingMissing && !endingVisible && lyricRushCards.Count >= 4)
            return 2;
        var type = lyricRushTypeBag[lyricRushBagCursor % lyricRushTypeBag.Length];
        lyricRushBagCursor++;
        return type;
    }

    private float LyricRushRange(float minimum, float maximum)
    {
        return Mathf.Lerp(minimum, maximum,
            lyricRushRandom != null ? (float)lyricRushRandom.NextDouble() : .5f);
    }

    private List<LyricPhrase> RushPhraseList(int phraseType)
    {
        var verse = CurrentLyricVerse();
        if (phraseType == 0) return verse.openings;
        if (phraseType == 1) return verse.actions;
        return verse.endings;
    }

    private LyricPhrase RushPhrase(int phraseType, int phraseIndex)
    {
        var phrases = RushPhraseList(phraseType);
        return phraseIndex >= 0 && phraseIndex < phrases.Count
            ? phrases[phraseIndex] : null;
    }

    private Color PhraseRushAccent(LyricPhrase phrase)
    {
        if (phrase != null && phrase.weirdScore >= 60) return beatRose;
        if (phrase != null && (phrase.tag == "COMEBACK" || phrase.tag == "RISE"))
            return acid;
        return phrase != null && phrase.tag == "RAW" ? beatLavender : beatIce;
    }

    private Color PhraseRushTypeAccent(int phraseType)
    {
        if (phraseType == 1) return new Color(.92f, .72f, .28f);
        if (phraseType == 2) return beatRose;
        return beatIce;
    }

    private int SelectedRushSlotCount()
    {
        if (UsesFirstChapterGuidedLyrics())
            return SelectedPhraseIndex(
                FirstChapterPhraseType(lyricBuilderLineIndex)) >= 0 ? 1 : 0;
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        var count = 0;
        if (line.openingIndex >= 0) count++;
        if (line.actionIndex >= 0) count++;
        if (line.endingIndex >= 0) count++;
        return count;
    }

    private void RemoveCurrentLyricPhrase(int phraseType)
    {
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        if (phraseType == 0) line.openingIndex = -1;
        else if (phraseType == 1) line.actionIndex = -1;
        else line.endingIndex = -1;
        ResetCurrentRhymeDiscovery();
        line.confirmed = false;
        line.rawLine = "";
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        RebuildLyricRhymeProgress();
        lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
            Time.unscaledTime + .20f);
        SetLyricBuilderBossFeedback(SettingsText(
            "不合适就放掉，等下一块。你的句子不需要有标准答案。",
            "Drop what does not fit and catch the next one. Your line has no single correct answer."));
    }

    private string BuildCurrentRushPreview()
    {
        return BuildSelectedPhrasePreview(lyricBuilderLineIndex, true);
    }

    private string BuildRushLineFeedback(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= lyricBuilderLines.Length) return "";
        var line = lyricBuilderLines[lineIndex];
        if (line.openingIndex < 0 || line.actionIndex < 0 || line.endingIndex < 0)
            return SettingsText("老板 // 再抓几块。", "BOSS // CATCH THE REST.");
        var selected = new[]
        {
            CurrentLyricDirection().verses[lineIndex].openings[line.openingIndex],
            CurrentLyricDirection().verses[lineIndex].actions[line.actionIndex],
            CurrentLyricDirection().verses[lineIndex].endings[line.endingIndex]
        };
        var story = 0;
        var emotion = 0;
        var weird = 0;
        var viral = 0;
        var hasAbsurd = false;
        for (var index = 0; index < selected.Length; index++)
        {
            story += selected[index].storyScore;
            emotion += selected[index].emotionScore;
            weird += selected[index].weirdScore;
            viral += selected[index].viralScore;
            hasAbsurd |= selected[index].flavor == "ABSURD";
        }
        story /= selected.Length;
        emotion /= selected.Length;
        weird /= selected.Length;
        viral /= selected.Length;
        if (hasAbsurd || weird >= 82)
            return SettingsText("老板 // 我不知道这是 Rap 还是冰箱纪录片，但这句很可能会被转发。",
                "BOSS // I DON'T KNOW IF THIS IS RAP OR A FRIDGE DOCUMENTARY, BUT PEOPLE MAY SHARE IT.");
        if (weird >= 55 || viral >= 72)
            return SettingsText("老板 // 我没完全听懂，但这个画面别人写不出来。先留着。",
                "BOSS // I DON'T FULLY GET IT, BUT NOBODY ELSE WOULD WRITE THAT IMAGE. KEEP IT FOR NOW.");
        if (story < 55)
            return SettingsText("老板 // 句子能通，但它正在往另一个主题拐。下一句把故事拉回来。",
                "BOSS // THE LINE WORKS, BUT IT IS DRIFTING INTO ANOTHER THEME. PULL THE NEXT ONE BACK.");
        if (story >= 82 && stillAliveLyricTheme.id == "still_alive")
            return SettingsText("老板 // 这才像我们厂牌的声音。具体，而且没有装。",
                "BOSS // THAT SOUNDS LIKE OUR LABEL: SPECIFIC, AND NOT PRETENDING.");
        if (story >= 82 && stillAliveLyricTheme.id == "heartbreak")
            return SettingsText("老板 // 第一次感觉你没有在装。别把这句唱得太漂亮。",
                "BOSS // FOR ONCE, IT DOESN'T SOUND LIKE YOU'RE PRETENDING. DON'T SING IT TOO PRETTY.");
        if (story >= 82 && stillAliveLyricTheme.id == "street_story")
            return SettingsText("老板 // 街区的细节对了，这句有人味，不是空喊。",
                "BOSS // THE BLOCK DETAILS LAND. THIS FEELS LIVED-IN, NOT LIKE AN EMPTY SLOGAN.");
        if (story >= 82 && stillAliveLyricTheme.id == "dream")
            return SettingsText("老板 // 野心有了，而且听起来像计划，不像许愿。",
                "BOSS // THE AMBITION IS THERE, AND IT SOUNDS LIKE A PLAN INSTEAD OF A WISH.");
        if (story >= 66)
            return SettingsText("老板 // 主题没跑，下一句再给我一个更具体的画面。",
                "BOSS // THE THEME HOLDS. GIVE ME ONE MORE CONCRETE IMAGE IN THE NEXT LINE.");
        if (emotion >= 62)
            return SettingsText("老板 // 意思到了。录的时候把情绪顶出来。",
                "BOSS // THE FEELING IS THERE. PUSH IT WHEN YOU RECORD.");
        return SettingsText("老板 // 有点散，但它有自己的声音。",
            "BOSS // IT IS LOOSE, BUT IT HAS ITS OWN VOICE.");
    }

    private void DrawLyricBuilderPanel(Rect rect, Color fill, Color edge)
    {
        GUI.color = new Color(.001f, .002f, .006f, .94f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f, rect.width, rect.height), whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(edge.r, edge.g, edge.b, .58f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private bool DrawLyricBuilderButton(Rect rect, string text, Color accentColor,
        bool selected, bool enabled, string tooltip)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var edge = selected ? accentColor : hovered
            ? new Color(accentColor.r, accentColor.g, accentColor.b, .86f)
            : new Color(accentColor.r, accentColor.g, accentColor.b, .30f);
        DrawLyricBuilderPanel(rect,
            selected ? new Color(accentColor.r * .10f, accentColor.g * .10f, accentColor.b * .10f)
                     : new Color(.020f, .020f, .038f), edge);
        GUI.color = enabled
            ? selected ? new Color(.90f, .98f, 1f) : new Color(.76f, .73f, .82f)
            : new Color(.34f, .32f, .39f);
        var compact = rect.height < 32f;
        var labelRect = compact
            ? new Rect(rect.x + 5f, rect.y, rect.width - 10f, rect.height)
            : new Rect(rect.x + 8f, rect.y + 4f, rect.width - 16f, rect.height - 8f);
        var labelStyle = compact
            ? BuilderStyle(8, TextAnchor.MiddleCenter, false)
            : BuilderFittedStyle(text, rect.width - 16f, rect.height - 8f);
        GUI.Label(labelRect, text, labelStyle);
        if (selected)
        {
            GUI.color = accentColor;
            GUI.DrawTexture(new Rect(rect.x + 5f, rect.center.y - 3f, 6f, 6f), whiteTexture);
        }
        GUI.color = Color.white;
        if (!enabled) return false;
        UseHandCursor(rect);
        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private GUIStyle BuilderStyle(int fontSize, TextAnchor alignment, bool wordWrap)
    {
        return new GUIStyle(smallStyle)
        {
            fontSize = fontSize,
            alignment = alignment,
            wordWrap = wordWrap,
            clipping = TextClipping.Clip
        };
    }

    private GUIStyle BuilderFittedStyle(string text, float width, float height)
    {
        var style = BuilderStyle(11, TextAnchor.MiddleCenter, true);
        var content = new GUIContent(text ?? "");
        while (style.fontSize > 8 && style.CalcHeight(content, width) > height)
            style.fontSize--;
        return style;
    }

    private int SelectedPhraseIndex(int phraseType)
    {
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        if (phraseType == 0) return line.openingIndex;
        if (phraseType == 1) return line.actionIndex;
        return line.endingIndex;
    }

    private void SelectLyricDirection(int index)
    {
        if (index == lyricBuilderDirectionIndex || AnyLyricLineConfirmed()) return;
        lyricBuilderDirectionIndex = Mathf.Clamp(index, 0,
            stillAliveLyricTheme.directions.Length - 1);
        ClearLyricRushPhraseHistory();
        for (var line = 0; line < lyricBuilderLines.Length; line++)
            lyricBuilderLines[line] = new LyricLineSelection();
        lyricBuilderLineIndex = 0;
        ResetLyricRhymeProgress();
        InvalidateLyricBuilderPolish();
        SetLyricBuilderBossFeedback(DirectionIntroFeedback(CurrentLyricDirection().id));
        ResetLyricRushState();
        status = SettingsText("歌词方向 // ", "LYRIC DIRECTION // ") +
                 CurrentLyricDirection().displayName;
    }

    private void SelectLyricBuilderLine(int index)
    {
        index = Mathf.Clamp(index, 0, lyricBuilderLines.Length - 1);
        if (index == lyricBuilderLineIndex) return;

        // Leaving line 01 while its generated opening is still pending must
        // cancel that request. Otherwise the global pending flag would keep
        // the editor controls in their loading state on the newly selected
        // line until the request eventually times out.
        if (lyricBuilderLineIndex == 0 && firstChapterAiOpeningPending)
            InvalidateFirstChapterAiOpening();

        lyricBuilderLineIndex = index;
        ResetCurrentRhymeDiscovery();
        ResetLyricRushState();
        status = SettingsText("正在修改第 ", "EDITING LINE ") +
                 (index + 1).ToString("00") +
                 SettingsText(" 句", "");
    }

    private void SelectLyricPhrase(int phraseType, int phraseIndex)
    {
        if (UsesFirstChapterGuidedLyrics() &&
            phraseType != FirstChapterPhraseType(lyricBuilderLineIndex))
            return;
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        if (phraseType == 0) line.openingIndex = phraseIndex;
        else if (phraseType == 1) line.actionIndex = phraseIndex;
        else line.endingIndex = phraseIndex;
        line.confirmed = false;
        line.rawLine = "";
        InvalidateLyricBuilderPolish();
        RebuildLyricRhymeProgress();
        if (UsesFirstChapterGuidedLyrics() && lyricBuilderLineIndex == 0)
            PlayLyricFirstLineLockSfx();
        else
            PlayLyricPhraseSelectSfx(phraseType);
        if (UsesFirstChapterGuidedLyrics())
        {
            if (lyricBuilderLineIndex == 0)
            {
                firstChapterTemplateInputs[0] = "";
                firstChapterDetectedRhymeKeys[0] = "";
                if (UsesFixedTaskOpeningChoice())
                {
                    ConfirmCurrentLyricLine();
                    return;
                }
                SetLyricBuilderBossFeedback(SettingsText(
                    "开头定了。现在用你自己的词把第一句收住。这个结尾会成为后面的押韵目标。",
                    "STARTER LOCKED. WRITE YOUR OWN ENDING. THAT SOUND BECOMES THE RHYME TARGET FOR THE NEXT LINE."));
                ResetCurrentRhymeDiscovery();
                SyncLyricsFromBuilder();
                return;
            }
            ConfirmCurrentLyricLine();
            return;
        }
        if (CurrentLineHasAllPhrases())
            SetLyricBuilderBossFeedback(
                BuildRushLineFeedback(lyricBuilderLineIndex));
        SyncLyricsFromBuilder();
    }

    private void PlayLyricPhraseSelectSfx(int phraseType)
    {
        if (lyricPhraseSfxSource == null)
            lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        ConfigureLyricPhraseSfxSource();
        if (lyricPhraseSelectClip == null)
            lyricPhraseSelectClip = BuildLyricPhraseSelectClip();

        // Give each slot a slightly different note so the three-part line
        // feels like it is being assembled instead of repeating one UI click.
        var pitch = phraseType == 0 ? .92f : phraseType == 1 ? 1.05f : 1.18f;
        lyricPhraseSfxSource.pitch = pitch;
        lyricPhraseSfxSource.PlayOneShot(lyricPhraseSelectClip, .92f);
    }

    private void ConfigureLyricPhraseSfxSource()
    {
        if (lyricPhraseSfxSource == null) return;
        lyricPhraseSfxSource.enabled = true;
        lyricPhraseSfxSource.playOnAwake = false;
        lyricPhraseSfxSource.mute = false;
        lyricPhraseSfxSource.loop = false;
        lyricPhraseSfxSource.spatialBlend = 0f;
        lyricPhraseSfxSource.volume = .88f;
    }

    private static AudioClip BuildLyricPhraseSelectClip()
    {
        const int sampleRate = 44100;
        const float duration = .18f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        uint noiseState = 0x5F3759DFu;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var progress = index / (float)sampleCount;
            var attack = Mathf.Clamp01(time / .0035f);
            var bodyEnvelope = attack * Mathf.Exp(-time * 22f);
            var clickEnvelope = Mathf.Exp(-time * 95f);
            var frequency = Mathf.Lerp(245f, 390f, progress);
            var body = Mathf.Sin(time * frequency * Mathf.PI * 2f) * .58f;
            var overtone = Mathf.Sin(time * frequency * 2.03f *
                                     Mathf.PI * 2f) * .20f;
            noiseState = noiseState * 1664525u + 1013904223u;
            var noise = ((noiseState >> 9) / 8388607f * 2f - 1f) *
                        clickEnvelope * .28f;
            samples[index] = Mathf.Clamp((body + overtone) * bodyEnvelope + noise,
                -.82f, .82f);
        }

        var clip = AudioClip.Create("Lyric Phrase Slot Click", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayLyricLineConfirmSfx()
    {
        if (lyricPhraseSfxSource == null)
            lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        ConfigureLyricPhraseSfxSource();
        if (lyricLineConfirmClip == null)
            lyricLineConfirmClip = BuildLyricLineConfirmClip();
        lyricPhraseSfxSource.pitch = 1f;
        lyricPhraseSfxSource.PlayOneShot(lyricLineConfirmClip, .94f);
    }

    private static AudioClip BuildLyricLineConfirmClip()
    {
        const int sampleRate = 44100;
        const float duration = .22f;
        const float lightAt = .052f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        uint noiseState = 0xC01F1A4Du;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var pressEnvelope = Mathf.Exp(-time * 78f);
            noiseState = noiseState * 1664525u + 1013904223u;
            var click = ((noiseState >> 9) / 8388607f * 2f - 1f) *
                        pressEnvelope * .24f;
            var latch = Mathf.Sin(time * 205f * Mathf.PI * 2f) *
                        pressEnvelope * .34f;

            var lightTime = time - lightAt;
            var light = 0f;
            if (lightTime >= 0f)
            {
                var lightEnvelope = Mathf.Clamp01(lightTime / .003f) *
                                    Mathf.Exp(-lightTime * 18f);
                light = (Mathf.Sin(lightTime * 659.25f * Mathf.PI * 2f) * .38f +
                         Mathf.Sin(lightTime * 987.77f * Mathf.PI * 2f) * .13f) *
                        lightEnvelope;
            }

            samples[index] = Mathf.Clamp(click + latch + light, -.86f, .86f);
        }

        var clip = AudioClip.Create("Lyric Line Confirm", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayLyricFirstLineLockSfx()
    {
        if (lyricPhraseSfxSource == null)
            lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        ConfigureLyricPhraseSfxSource();
        if (lyricFirstLineLockClip == null)
            lyricFirstLineLockClip = BuildLyricFirstLineLockClip();
        lyricPhraseSfxSource.pitch = 1f;
        lyricPhraseSfxSource.PlayOneShot(lyricFirstLineLockClip, 1f);
    }

    private static AudioClip BuildLyricFirstLineLockClip()
    {
        const int sampleRate = 44100;
        const float duration = .28f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        uint noiseState = 0x51A7C0DEu;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var pressEnvelope = Mathf.Exp(-time * 55f);
            var lampTime = Mathf.Max(0f, time - .072f);
            var lampEnvelope = time >= .072f
                ? Mathf.Clamp01(lampTime / .004f) * Mathf.Exp(-lampTime * 13f)
                : 0f;
            noiseState = noiseState * 1664525u + 1013904223u;
            var mechanicalNoise = ((noiseState >> 9) / 8388607f * 2f - 1f) *
                                  pressEnvelope * .30f;
            var press = Mathf.Sin(time * 172f * Mathf.PI * 2f) *
                        pressEnvelope * .42f;
            var confirm = (Mathf.Sin(lampTime * 523.25f * Mathf.PI * 2f) * .48f +
                           Mathf.Sin(lampTime * 784.88f * Mathf.PI * 2f) * .20f) *
                          lampEnvelope;
            samples[index] = Mathf.Clamp(mechanicalNoise + press + confirm,
                -.90f, .90f);
        }

        var clip = AudioClip.Create("Lyric First Line Lock", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayLyricRhymeHitSfx(int chainLevel = -1)
    {
        if (lyricPhraseSfxSource == null)
            lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        ConfigureLyricPhraseSfxSource();
        if (lyricRhymeHitClip == null)
            lyricRhymeHitClip = BuildLyricRhymeHitClip();

        // Continued rhyme chains rise slightly so ×2 and ×3 feel stronger,
        // while keeping the cue short enough not to interrupt the beat.
        var audibleChain = chainLevel > 0 ? chainLevel : lyricRhymeChain;
        lyricPhraseSfxSource.pitch = 1f +
            Mathf.Clamp(audibleChain - 1, 0, 3) * .08f;
        lyricPhraseSfxSource.PlayOneShot(lyricRhymeHitClip,
            audibleChain >= 3 ? 1f : .90f);
    }

    private static AudioClip BuildLyricRhymeHitClip()
    {
        const int sampleRate = 44100;
        const float duration = .34f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        uint noiseState = 0xA17E5EEDu;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var attack = Mathf.Clamp01(time / .004f);
            var envelope = attack * Mathf.Exp(-time * 9.5f);
            var secondNote = Mathf.Clamp01((time - .075f) / .012f);
            var root = Mathf.Sin(time * 392f * Mathf.PI * 2f) * .42f;
            var fifth = Mathf.Sin((time - .075f) * 587.33f *
                                  Mathf.PI * 2f) * .34f * secondNote;
            var sparkle = Mathf.Sin(time * 1174.66f * Mathf.PI * 2f) *
                          .12f * Mathf.Exp(-time * 16f);
            noiseState = noiseState * 1664525u + 1013904223u;
            var noise = ((noiseState >> 9) / 8388607f * 2f - 1f) *
                        .055f * Mathf.Exp(-time * 48f);
            samples[index] = Mathf.Clamp(
                (root + fifth + sparkle) * envelope + noise, -.88f, .88f);
        }

        var clip = AudioClip.Create("Lyric Rhyme Hit", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayLyricRhymeBonusSfx()
    {
        if (lyricPhraseSfxSource == null)
            lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        ConfigureLyricPhraseSfxSource();
        if (lyricRhymeBonusClip == null)
            lyricRhymeBonusClip = BuildLyricRhymeBonusClip();
        lyricPhraseSfxSource.pitch = 1f;
        lyricPhraseSfxSource.PlayOneShot(lyricRhymeBonusClip, 1f);
    }

    private static AudioClip BuildLyricRhymeBonusClip()
    {
        const int sampleRate = 44100;
        const float duration = .62f;
        const float secondNoteAt = .09f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;

            // A small glassy bell followed by a brighter, higher bell: the
            // two attacks read as “bi-ling” without becoming a long jingle.
            var firstAttack = Mathf.Clamp01(time / .0025f);
            var firstEnvelope = firstAttack * Mathf.Exp(-time * 8.2f);
            var first = (Mathf.Sin(time * 880f * Mathf.PI * 2f) * .34f +
                         Mathf.Sin(time * 1768.8f * Mathf.PI * 2f) * .16f +
                         Mathf.Sin(time * 3511.2f * Mathf.PI * 2f) * .07f) *
                        firstEnvelope;

            var secondTime = time - secondNoteAt;
            var second = 0f;
            if (secondTime >= 0f)
            {
                var secondAttack = Mathf.Clamp01(secondTime / .0022f);
                var secondEnvelope = secondAttack *
                                     Mathf.Exp(-secondTime * 6.8f);
                second = (Mathf.Sin(secondTime * 1318.51f * Mathf.PI * 2f) * .40f +
                          Mathf.Sin(secondTime * 2649.4f * Mathf.PI * 2f) * .18f +
                          Mathf.Sin(secondTime * 5260f * Mathf.PI * 2f) * .065f) *
                         secondEnvelope;
            }

            // A very quiet high tail gives the reward a polished sparkle but
            // leaves room for the beat and the next screen interaction.
            var sparkle = Mathf.Sin(time * 7040f * Mathf.PI * 2f) * .025f *
                          Mathf.Exp(-time * 13f);
            samples[index] = Mathf.Clamp(first + second + sparkle,
                -.92f, .92f);
        }

        var clip = AudioClip.Create("Lyric Rhyme Bonus Bling", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void ClearCurrentLyricLine()
    {
        if (UsesFirstChapterGuidedLyrics())
        {
            if (lyricBuilderLineIndex == 0)
                InvalidateFirstChapterAiOpening();
            firstChapterTemplateInputs[lyricBuilderLineIndex] = "";
            firstChapterDetectedRhymeKeys[lyricBuilderLineIndex] = "";
        }
        lyricBuilderLines[lyricBuilderLineIndex] = new LyricLineSelection();
        ResetCurrentRhymeDiscovery();
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        RebuildLyricRhymeProgress();
        lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
            Time.unscaledTime + .18f);
        status = SettingsText("第 ", "LINE ") +
                 (lyricBuilderLineIndex + 1).ToString("00") +
                 SettingsText(" 句已清空", " CLEARED");
    }

    private void ConfirmCurrentLyricLine()
    {
        if (!CurrentLineHasAllPhrases()) return;
        if (TryBeginFirstChapterAiOpening()) return;
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        line.rawLine = BuildRawLyricLine(lyricBuilderLineIndex);
        line.confirmed = true;
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        var completedLine = lyricBuilderLineIndex;
        // Keep the exact submitted sentence before advancing the editor to
        // the next slot. Boss feedback must react to this completed line, not
        // to the next input field or only the one-word blank the player filled.
        var completedLineSnapshot = line.rawLine;
        PlayLyricLineConfirmSfx();
        if (UsesFirstChapterGuidedLyrics() && completedLine == 0 &&
            !UsesFixedTaskOpeningChoice())
            PlayLyricFirstLineLockSfx();
        RegisterConfirmedLineRhyme(completedLine);
        for (var index = 1; index <= lyricBuilderLines.Length; index++)
        {
            var candidate = (completedLine + index) % lyricBuilderLines.Length;
            if (!lyricBuilderLines[candidate].confirmed)
            {
                lyricBuilderLineIndex = candidate;
                break;
            }
        }
        ResetCurrentRhymeDiscovery();
        if (LyricBuilderAllLinesConfirmed())
        {
            lyricBuilderAnalysis = AnalyzeLyricBuilder();
            tutorialLyricsGenerated = true;
            RequestBossLyricReaction();
            ResetLyricRushState();
            status = SettingsText("歌词完成 // 可以录音",
                "VERSE COMPLETE // READY TO RECORD");
        }
        else
        {
            RequestBossLyricReaction(completedLine, completedLineSnapshot);
            ResetLyricRushState();
            status = SettingsText("第 ", "LINE ") +
                     (completedLine + 1).ToString("00") +
                     SettingsText(" 句已确认", " CONFIRMED");
        }
    }

    private bool CurrentLineHasAllPhrases()
    {
        if (UsesFirstChapterGuidedLyrics())
        {
            if (firstChapterAiOpeningPending && lyricBuilderLineIndex == 0 &&
                UsesThemeWordContinuationLyrics())
                return false;
            if (lyricBuilderLineIndex == 0 && UsesFixedTaskOpeningChoice())
                return FirstChapterSelectedPhrase(0) != null;
            return !string.IsNullOrWhiteSpace(
                       firstChapterTemplateInputs[lyricBuilderLineIndex]);
        }
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        return line.openingIndex >= 0 && line.actionIndex >= 0 && line.endingIndex >= 0;
    }

    private bool AnyLyricLineConfirmed()
    {
        return ConfirmedLyricLineCount() > 0;
    }

    private int ConfirmedLyricLineCount()
    {
        var count = 0;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            if (lyricBuilderLines[index].confirmed) count++;
        return count;
    }

    private bool LyricBuilderAllLinesConfirmed()
    {
        return ConfirmedLyricLineCount() == lyricBuilderLines.Length;
    }

    private string BuildRawLyricLine(int lineIndex)
    {
        var direction = CurrentLyricDirection();
        var verse = direction.verses[Mathf.Clamp(lineIndex, 0, direction.verses.Length - 1)];
        var selection = lyricBuilderLines[lineIndex];
        if (UsesFirstChapterGuidedLyrics())
            return BuildFirstChapterTemplateLine(lineIndex);
        if (selection.openingIndex < 0 || selection.actionIndex < 0 || selection.endingIndex < 0)
            return "";
        var separator = SettingsText("，", ", ");
        return DisplayedLyricPhraseText(
                   verse.openings[selection.openingIndex], 0,
                   selection.openingIndex, lineIndex) + separator +
               DisplayedLyricPhraseText(
                   verse.actions[selection.actionIndex], 1,
                   selection.actionIndex, lineIndex) + separator +
               DisplayedLyricPhraseText(
                   verse.endings[selection.endingIndex], 2,
                   selection.endingIndex, lineIndex);
    }

    private void InvalidateLyricBuilderPolish()
    {
        lyricBuilderPolished = false;
        lyricBuilderAnalysis = null;
        tutorialLyricsGenerated = false;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index].polishedLine = "";
    }

    private void SyncLyricsFromBuilder()
    {
        var builder = new StringBuilder();
        for (var index = 0; index < lyricBuilderLines.Length; index++)
        {
            var line = lyricBuilderLines[index];
            if (!line.confirmed) continue;
            if (builder.Length > 0) builder.Append('\n');
            builder.Append(lyricBuilderPolished && !string.IsNullOrWhiteSpace(line.polishedLine)
                ? line.polishedLine : line.rawLine);
        }
        lyrics = builder.ToString();
    }

    private void RequestLyricBuilderPolish()
    {
        if (!LyricBuilderAllLinesConfirmed() || lyricsAiGenerating) return;
        var generation = ++lyricsGeneration;
        lyricsAiGenerating = true;
        SetLyricBuilderBossFeedback(SettingsText(
            "我在听四句之间怎么衔接。你的选择会保留，只整理表达。",
            "I'm listening for how the four lines connect. Your choices stay; I'm only tightening the delivery."));
        status = SettingsText("润色 // 处理中", "POLISH // WORKING");
        if (!localAiEnabled)
        {
            ApplyLyricBuilderPolish(BuildDeterministicPolishLines(), false);
            lyricsAiGenerating = false;
            return;
        }
        StartCoroutine(PolishLyricBuilderLines(generation));
    }

    private IEnumerator PolishLyricBuilderLines(int generation)
    {
        var rawLines = RawLyricBuilderLines();
        var writingContextEnglish = UsesThemeWordContinuationLyrics()
            ? UsesFreeStoryPlanLyrics()
                ? "Keep the planned image/development/turn/ending and one speaker. Preserve the player's filled phrases exactly. Do not echo preceding end words or add references to writing lyrics. "
                : "The player's first word is the theme. Preserve that theme word and the logical continuation from each line into the next. "
            : "Theme: " + stillAliveLyricTheme.title + ". ";
        var writingContextChinese = UsesThemeWordContinuationLyrics()
            ? UsesFreeStoryPlanLyrics()
                ? "保留既定的画面、展开、转折、收尾，保持同一个人在说话。玩家填写的关键短语必须原样保留，不要捡上一句尾词续写，不要谈论写歌词这件事。"
                : "玩家输入的第一个词就是主题。保留主题词，并保持每一句对上一句的逻辑续写。"
            : "主题：" + stillAliveLyricTheme.title + "。";
        var prompt = UsesEnglishContent()
            ? "/no_think\n" +
              "Polish these four original rap lines. Output exactly four lines and nothing else. " +
              "Preserve the player's chosen meaning, images, point of view, and key phrases. " +
              "Do not replace the verse, add a title, number the lines, translate them, or introduce a new story. " +
              "Only improve grammar, cadence, punctuation, and transitions. Keep each line concise.\n" +
              writingContextEnglish + "Direction: " + CurrentLyricDirection().displayName + ". " +
              "Beat: " + beatBpms[beatIndex] + " BPM, " + beatNames[beatIndex] + ".\n" +
              string.Join("\n", rawLines)
            : "/no_think\n" +
              "润色下面四句中文 Rap。只输出四行歌词，不要输出其他内容。" +
              "保留玩家选择的意思、画面、视角和关键短语，不要重写整段，不要加标题或编号，" +
              "不要翻译成英文，也不要引入新的故事。只调整语序、节奏、标点和句子衔接。\n" +
              writingContextChinese + "方向：" + CurrentLyricDirection().displayName + "。" +
              "Beat：" + beatBpms[beatIndex] + " BPM，" + beatNames[beatIndex] + "。\n" +
              string.Join("\n", rawLines);
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions { temperature = .34f, num_predict = 140 }
        };
        using (var request = CreateOllamaRequest(requestData, 30))
        {
            yield return request.SendWebRequest();
            if (generation != lyricsGeneration) yield break;
            var result = new List<string>();
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
                    result = CleanAiLines(response != null ? response.response : "");
                }
                catch
                {
                    result.Clear();
                }
            }
            var accepted = result.Count >= 4 && PolishPreservesPlayerLines(result, rawLines);
            ApplyLyricBuilderPolish(accepted
                ? result.GetRange(0, 4).ToArray()
                : BuildDeterministicPolishLines(), accepted);
        }
        lyricsAiGenerating = false;
    }

    private string[] RawLyricBuilderLines()
    {
        var result = new string[lyricBuilderLines.Length];
        for (var index = 0; index < result.Length; index++)
            result[index] = lyricBuilderLines[index].rawLine;
        return result;
    }

    private string[] BuildDeterministicPolishLines()
    {
        var result = RawLyricBuilderLines();
        for (var index = 0; index < result.Length; index++)
        {
            var line = (result[index] ?? "").Trim()
                .TrimEnd(',', '.', '!', '?', '，', '。', '！', '？');
            if (index == result.Length - 1)
                result[index] = line + SettingsText("。", ".");
            else if (index == 2)
                result[index] = line + "—";
            else
                result[index] = line + SettingsText("，", ",");
        }
        return result;
    }

    private static bool PolishPreservesPlayerLines(IList<string> polished,
        IList<string> raw)
    {
        if (polished.Count < 4 || raw.Count < 4) return false;
        for (var line = 0; line < 4; line++)
        {
            var rawTokens = MeaningfulLyricTokens(raw[line]);
            var polishedLower = (polished[line] ?? "").ToLowerInvariant();
            var matches = 0;
            for (var index = 0; index < rawTokens.Count; index++)
                if (polishedLower.Contains(rawTokens[index])) matches++;
            if (matches < Mathf.Min(3, rawTokens.Count)) return false;
        }
        return true;
    }

    private static List<string> MeaningfulLyricTokens(string value)
    {
        var tokens = new List<string>();
        var pieces = (value ?? "").ToLowerInvariant().Split(
            new[] { ' ', ',', '.', '!', '?', ';', ':', '\'', '—' },
            StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < pieces.Length; index++)
        {
            var token = pieces[index];
            if (token.Length < 4 || token == "this" || token == "that" ||
                token == "with" || token == "from" || token == "they" || token == "will")
                continue;
            if (!tokens.Contains(token)) tokens.Add(token);
        }
        return tokens;
    }

    private void ApplyLyricBuilderPolish(string[] polishedLines, bool usedLocalAi)
    {
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index].polishedLine = polishedLines[index].Trim();
        lyricBuilderPolished = true;
        tutorialLyricsGenerated = true;
        SyncLyricsFromBuilder();
        RebuildLyricRhymeProgress();
        lyricBuilderAnalysis = AnalyzeLyricBuilder();
        RequestBossLyricReaction();
        status = usedLocalAi
            ? SettingsText("润色完成 // 已保留你的选择",
                "POLISH COMPLETE // PLAYER CHOICES PRESERVED")
            : SettingsText("润色完成 // 本地校验通过",
                "POLISH COMPLETE // VERIFIED OFFLINE PASS");
    }

    private LyricAnalysisResult AnalyzeLyricBuilder()
    {
        var direction = CurrentLyricDirection();
        var lineSyllables = new List<int>();
        var selectedIds = new HashSet<string>();
        var themeTotal = 0f;
        var originalityTotal = 0f;
        var weirdTotal = 0f;
        var viralTotal = 0f;
        var scoredPhrases = 0;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
        {
            var selection = lyricBuilderLines[index];
            if (!selection.confirmed) continue;
            var verse = direction.verses[index];
            var selected = new List<LyricPhrase>();
            if (UsesFirstChapterGuidedLyrics())
            {
                var guided = FirstChapterScoredPhrase(index);
                if (guided != null) selected.Add(guided);
            }
            else
            {
                selected.Add(verse.openings[selection.openingIndex]);
                selected.Add(verse.actions[selection.actionIndex]);
                selected.Add(verse.endings[selection.endingIndex]);
            }
            var syllableTotal = 0;
            for (var phrase = 0; phrase < selected.Count; phrase++)
            {
                var item = selected[phrase];
                themeTotal += item.storyScore;
                weirdTotal += item.weirdScore;
                viralTotal += item.viralScore;
                originalityTotal += 42f + item.weirdScore * .36f +
                                    item.viralScore * .22f +
                                    (item.flavor == "DEEP" ? 8f : 0f) +
                                    (item.flavor == "ABSURD" ? 12f : 0f);
                syllableTotal += item.syllables;
                if (!string.IsNullOrWhiteSpace(item.id))
                    selectedIds.Add(item.id);
                scoredPhrases++;
            }
            lineSyllables.Add(syllableTotal);
        }
        // Only adjacent line endings are compared. Each highlighted ending in
        // a confirmed rhyme relationship is +5.
        var rhymeHits = LyricRhymeHitCount();
        var rhymePoints = Mathf.Min(LyricRhymeMaxBonus,
            rhymeHits * LyricRhymeHitBonus);
        var rhymeScore = Mathf.Clamp01(rhymePoints /
                                       (float)LyricRhymeMaxBonus) * 100f;
        var averageSyllables = 0f;
        for (var index = 0; index < lineSyllables.Count; index++)
            averageSyllables += lineSyllables[index];
        if (lineSyllables.Count > 0) averageSyllables /= lineSyllables.Count;
        var syllableDeviation = 0f;
        for (var index = 0; index < lineSyllables.Count; index++)
            syllableDeviation += Mathf.Abs(lineSyllables[index] - averageSyllables);
        if (lineSyllables.Count > 0) syllableDeviation /= lineSyllables.Count;

        var themeScore = scoredPhrases > 0 ? themeTotal / scoredPhrases : 0f;
        var weirdnessScore = scoredPhrases > 0 ? weirdTotal / scoredPhrases : 0f;
        var viralScore = scoredPhrases > 0 ? viralTotal / scoredPhrases : 0f;
        var originalityScore = scoredPhrases > 0
            ? originalityTotal / scoredPhrases + selectedIds.Count * .7f : 0f;
        var flowScore = Mathf.Clamp(72f - syllableDeviation * 2.2f +
                                    rhymePoints, 30f, 100f);
        var weirdnessBonus = Mathf.Clamp(45f + weirdnessScore * .36f +
                                         viralScore * .16f, 0f, 100f);
        var meaningCheck = UsesFirstChapterGuidedLyrics()
            ? AnalyzeFirstChapterMeaning() : null;
        var meaningScore = meaningCheck != null
            ? meaningCheck.averageScore : 82f;
        var overallScore = themeScore * .30f + flowScore * .20f +
                           originalityScore * .20f + weirdnessBonus * .10f +
                           meaningScore * .20f;
        return new LyricAnalysisResult
        {
            // Keep the legacy fields populated for release and career systems.
            storyScore = Mathf.Clamp(themeScore, 0f, 100f),
            emotionScore = Mathf.Clamp(originalityScore, 0f, 100f),
            // Rhyme and flow are intentionally separate. Each highlighted
            // ending in a confirmed adjacent rhyme relationship contributes
            // +5; line-length variation still affects flow only.
            rhymeScore = rhymeScore,
            themeScore = Mathf.Clamp(themeScore, 0f, 100f),
            flowScore = flowScore,
            originalityScore = Mathf.Clamp(originalityScore, 0f, 100f),
            weirdnessScore = Mathf.Clamp(weirdnessScore, 0f, 100f),
            viralScore = Mathf.Clamp(viralScore, 0f, 100f),
            meaningScore = Mathf.Clamp(meaningScore, 0f, 100f),
            overallScore = Mathf.Clamp(overallScore, 0f, 100f),
            nonsenseLines = meaningCheck != null ? meaningCheck.brokenCount : 0,
            rhymeHits = rhymeHits,
            rhymeBonus = rhymePoints,
            style = direction.displayName
        };
    }

    private static bool RhymesApproximately(string left, string right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right)) return false;
        var length = Mathf.Min(3, Mathf.Min(left.Length, right.Length));
        return length >= 2 && left.Substring(left.Length - length) ==
               right.Substring(right.Length - length);
    }

    private string[] BossReactionLyricLines(int focusLineIndex,
        string focusedLineSnapshot = null)
    {
        var result = new string[lyricBuilderLines.Length];
        for (var index = 0; index < result.Length; index++)
            result[index] = CompletedLyricLineText(index);
        // The UI advances lyricBuilderLineIndex immediately after a submit.
        // Pin the reaction to the sentence captured at confirmation time so a
        // line-02 request can never fall back to line 01 or the new line-03
        // editor state. The analyzer still detects placeholder tokens (such
        // as "uu") inside a complete generated sentence.
        if (focusLineIndex >= 0 && focusLineIndex < result.Length &&
            !string.IsNullOrWhiteSpace(focusedLineSnapshot))
            result[focusLineIndex] = focusedLineSnapshot.Trim();
        return result;
    }

    private void RequestBossLyricReaction(int focusLineIndex = -1,
        string focusedLineSnapshot = null)
    {
        var lines = BossReactionLyricLines(focusLineIndex,
            focusedLineSnapshot);
        var theme = stillAliveLyricTheme != null
            ? stillAliveLyricTheme.id : "still_alive";
        var knownRhyme = focusLineIndex < 0 && lyricBuilderAnalysis != null
            ? lyricBuilderAnalysis.rhymeScore / 100f : -1f;
        bossLyricsAnalysis = BossLyricsAnalyzer.Analyze(lines, theme,
            knownRhyme, focusLineIndex);
        bossLyricReaction = BossReactionPool.Select(bossLyricsAnalysis,
            UsesEnglishContent(), recentlyUsedTemplateIds,
            bossLyricReactionGeneration + 1);
        bossLyricResponse = bossLyricReaction.fallback;
        SetLyricBuilderBossFeedback(bossLyricResponse);
        LogBossLyricAnalysis(bossLyricsAnalysis, bossLyricReaction);

        var generation = ++bossLyricReactionGeneration;
        var useAiVariation = localAiEnabled &&
                             UnityEngine.Random.value < BossLyricAiVariationChance;
        if (!useAiVariation)
        {
            bossLyricAiPending = false;
            bossLyricAiPendingLine = -1;
            bossLyricAiTrace = localAiEnabled
                ? "BOSS // CURATED RESPONSE"
                : "BOSS // LOCAL RESPONSE";
            RememberBossResponse(bossLyricResponse,
                bossLyricReaction.templateId);
            LogBossLyricResponse("CuratedTemplate", true,
                localAiEnabled ? "curated response branch" : "dynamic writing disabled",
                bossLyricResponse);
            return;
        }
        bossLyricAiPending = true;
        bossLyricAiPendingLine = focusLineIndex;
        bossLyricAiTrace = "BOSS // REVIEWING // LINE " +
                           (focusLineIndex >= 0
                               ? (focusLineIndex + 1).ToString("00") : "ALL");
        Debug.Log($"[BOSS DYNAMIC REQUEST]\nLine: " +
                  (focusLineIndex >= 0 ? (focusLineIndex + 1).ToString() : "ALL") +
                  $"\nEndpoint: {ResolveOllamaRequestUrl()}\nFocus: {bossLyricReaction.focus}");
        StartCoroutine(GenerateBossLyricReaction(generation,
            bossLyricsAnalysis, bossLyricReaction));
    }

    private IEnumerator GenerateBossLyricReaction(int generation,
        BossLyricsAnalysis analysis, BossReactionRequest reaction)
    {
        var prompt = BuildBossLyricReactionPrompt(analysis, reaction);
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions { temperature = .72f, num_predict = 64 }
        };
        using (var request = CreateOllamaRequest(requestData, 8))
        {
            yield return request.SendWebRequest();
            if (generation != bossLyricReactionGeneration) yield break;
            bossLyricAiPending = false;
            bossLyricAiPendingLine = -1;
            var candidate = "";
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(
                        request.downloadHandler.text);
                    candidate = CleanBossLyricResponse(
                        response != null ? response.response : "");
                }
                catch
                {
                    candidate = "";
                }
            }

            if (ValidateBossLyricResponse(candidate, analysis, reaction,
                    out var rejectReason))
            {
                bossLyricAiTrace = "BOSS // FRESH RESPONSE // " +
                                   (analysis.focusLineIndex >= 0
                                       ? "LINE " + (analysis.focusLineIndex + 1).ToString("00")
                                       : "FINAL");
                bossLyricResponse = candidate;
                SetLyricBuilderBossFeedback(candidate);
                RememberBossResponse(candidate, reaction.templateId);
                LogBossLyricResponse("Ollama", true, "", candidate);
            }
            else
            {
                bossLyricAiTrace = request.result == UnityWebRequest.Result.Success
                    ? "BOSS // CURATED FALLBACK"
                    : "BOSS // LOCAL FALLBACK";
                bossLyricResponse = reaction.fallback;
                SetLyricBuilderBossFeedback(bossLyricResponse);
                RememberBossResponse(bossLyricResponse, reaction.templateId);
                if (request.result != UnityWebRequest.Result.Success)
                    rejectReason = "Dynamic writing request failed: " + request.error;
                LogBossLyricResponse("Fallback", false, rejectReason,
                    bossLyricResponse);
            }
        }
    }

    private string BuildBossLyricReactionPrompt(BossLyricsAnalysis analysis,
        BossReactionRequest reaction)
    {
        var recent = recentBossResponses.Count == 0
            ? "none" : string.Join("\n", recentBossResponses.ToArray());
        var recentTemplates = recentlyUsedTemplateIds.Count == 0
            ? "none" : string.Join(", ", recentlyUsedTemplateIds.ToArray());
        var lines = string.Join("\n", analysis.lines);
        var categoryInstruction = BossReactionCategoryInstruction(
            reaction.category, UsesEnglishContent());
        if (UsesEnglishContent())
            return "/no_think\n" +
                "You are the blunt, funny owner of an underground rap label. " +
                "You react; you do not grade fairly and you never sound like a customer-service assistant.\n" +
                $"PRIMARY FEATURE: {analysis.primaryFeature}\n" +
                $"REACTION CATEGORY: {reaction.category}\n" +
                $"FOCUS: {reaction.focus}\n" +
                $"SOURCE LINE: {reaction.sourceLine}\n" +
                $"CURATED TEMPLATE ID: {reaction.templateId}\n" +
                $"CURATED BASE RESPONSE: {reaction.fallback}\n" +
                $"WEIRD TOKENS: {string.Join(", ", analysis.weirdTokens.ToArray())}\n" +
                $"REQUIRED REACTION BEHAVIOR: {categoryInstruction}\n" +
                $"PLAYER LYRICS:\n{lines}\n" +
                $"RECENT RESPONSES TO AVOID:\n{recent}\n" +
                $"RECENT TEMPLATE IDS: {recentTemplates}\n" +
                "Make only a small, natural variation of CURATED BASE RESPONSE. " +
                "Write 1-2 short sentences and preserve the same event, judgment, focus, and boss voice. " +
                (reaction.requiresFocusMention
                    ? "You MUST quote or unmistakably repeat FOCUS. " : "") +
                "Do not introduce a second criticism or praise. Be specific and funny, not cruel. " +
                "Do not explain analysis. " +
                "Never say: good feeling, nice emotion, keep trying, lots of potential, " +
                "improve the rhythm, overall, theme match, or emotional expression. " +
                "Output only the boss response.";
        return "/no_think\n" +
            "你是一个地下说唱厂牌老板。嘴损、直接、有幽默感，绝不能说得像客服助手。" +
            "老板不负责公平打分，只负责抓住一件最值得说的事并产生反应。\n" +
            $"主要特征：{analysis.primaryFeature}\n" +
            $"反应类别：{reaction.category}\n" +
            $"焦点原词：{reaction.focus}\n" +
            $"所在原句：{reaction.sourceLine}\n" +
            $"预制模板ID：{reaction.templateId}\n" +
            $"预制基础台词：{reaction.fallback}\n" +
            $"异常词：{string.Join("、", analysis.weirdTokens.ToArray())}\n" +
            $"这次反应必须表现为：{categoryInstruction}\n" +
            $"玩家四句歌词：\n{lines}\n" +
            $"最近用过的老板回复，禁止重复句式或笑点：\n{recent}\n" +
            $"最近使用过的模板ID：{recentTemplates}\n" +
            "只对“预制基础台词”做一点自然润色，不能换事件、不能换判断、不能换焦点。" +
            "只写1到2句短句。只回应主要特征。" +
            (reaction.requiresFocusMention ? "必须直接引用或清楚复述焦点原词。" : "") +
            "不能再增加第二个批评点或表扬点。可以吐槽但不能恶意辱骂。不要解释分析过程。" +
            "禁止使用：很有感觉、情绪表达不错、继续努力、很有潜力、可以加强节奏、" +
            "整体、主题符合、表达不错。只输出老板台词。";
    }

    private static string BossReactionCategoryInstruction(
        BossReactionCategory category, bool english)
    {
        switch (category)
        {
            case BossReactionCategory.RoastWeirdToken:
                return english
                    ? "sound confused by the exact token and roast what it could possibly mean"
                    : "对这个原词明确表示困惑，并吐槽它到底是什么";
            case BossReactionCategory.CallOutLazy:
                return english
                    ? "directly call out how little or repetitive the player wrote"
                    : "直接指出玩家写得太短、太省字或明显重复";
            case BossReactionCategory.ReactUnexpectedTurn:
                return english
                    ? "react to the sudden detour and say how the focus hijacked the story"
                    : "指出这个词突然闯进故事，并抢走了整句注意力";
            case BossReactionCategory.NoticeRepetition:
                return english
                    ? "explicitly notice that the focus keeps appearing"
                    : "明确指出这个词反复出现，而且戏份过多";
            case BossReactionCategory.CallOutTopic:
                return english
                    ? "say specifically how this line walked away from the task brief"
                    : "具体指出这句怎样离开了当前任务主题";
            case BossReactionCategory.PraiseSpecificRhyme:
                return english
                    ? "quote the rhyme chain and react as if the player planned those endings"
                    : "引用这串韵脚，并指出这些尾音像是刻意设计的";
            case BossReactionCategory.PraiseSpecificLine:
                return english
                    ? "quote the exact line and say this is the detail that sticks"
                    : "引用这句具体歌词，并说出它为什么能被记住";
            case BossReactionCategory.CallOutForcedRhyme:
                return english
                    ? "say that the off-topic word was dragged in only to force the rhyme"
                    : "指出这个跑题词只是为了硬押韵才被拖进来";
            case BossReactionCategory.CallOutTooShort:
                return english
                    ? "react to this line ending before it really started"
                    : "指出这一句短得像还没开始就结束了";
            case BossReactionCategory.CallOutTooLong:
                return english
                    ? "connect the crowded line to breath and the upcoming recording"
                    : "把句子太长和之后录音时的呼吸问题联系起来";
            case BossReactionCategory.ReactAbstract:
                return english
                    ? "admit the line is hard to understand without dismissing its confidence"
                    : "承认这句很难听懂，但不要武断地把抽象等同于垃圾";
            case BossReactionCategory.PlayAlongGrandiose:
                return english
                    ? "play along with the huge boast, then challenge the delivery to match it"
                    : "顺着夸张野心一起玩，再要求演唱气势配得上它";
            case BossReactionCategory.CallOutNoRhyme:
                return english
                    ? "say the four endings do not sound connected and give one useful direction"
                    : "指出四个句尾彼此不认识，并给一个简短可执行方向";
            case BossReactionCategory.ApproveVerse:
                return english
                    ? "briefly approve the verse and send the player to the microphone"
                    : "简短认可这一版，并把玩家送去拿麦录音";
            default:
                return english
                    ? "quote the concrete detail and react to only that detail"
                    : "引用最具体的细节，只围绕这个细节产生反应";
        }
    }

    private static string CleanBossLyricResponse(string raw)
    {
        var value = (raw ?? "").Replace("\r", " ").Replace("\n", " ")
            .Trim().Trim('"', '“', '”', '\'', ' ');
        var prefixes = new[] { "BOSS|", "BOSS:", "BOSS：", "老板：", "老板:" };
        for (var index = 0; index < prefixes.Length; index++)
            if (value.StartsWith(prefixes[index], StringComparison.OrdinalIgnoreCase))
                value = value.Substring(prefixes[index].Length).Trim();
        // Never cut a generated sentence at an arbitrary character. Oversized
        // responses are rejected below and replaced by the complete curated
        // fallback instead.
        return value;
    }

    private bool ValidateBossLyricResponse(string response,
        BossLyricsAnalysis analysis, BossReactionRequest reaction,
        out string rejectReason)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            rejectReason = "empty response";
            return false;
        }
        var maximumLength = UsesEnglishContent() ? 190 : 120;
        if (response.Length > maximumLength)
        {
            rejectReason = "response too long for the boss display";
            return false;
        }
        if (reaction.requiresFocusMention &&
            !BossResponseMentionsFocus(response, reaction.focus))
        {
            rejectReason = $"response did not mention focus '{reaction.focus}'";
            return false;
        }
        var banned = new[]
        {
            "很有感觉", "情绪表达不错", "继续努力", "很有潜力", "可以加强节奏",
            "整体完成度", "主题符合", "表达不错", "good feeling", "nice emotion",
            "keep trying", "lots of potential", "improve the rhythm", "overall"
        };
        for (var index = 0; index < banned.Length; index++)
            if (response.IndexOf(banned[index], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                rejectReason = "generic banned phrase: " + banned[index];
                return false;
            }
        if (BossSentenceCount(response) > 2)
        {
            rejectReason = "more than two sentences";
            return false;
        }
        if (!BossResponseMatchesCategory(response, reaction.category))
        {
            rejectReason = "response did not behave like " + reaction.category;
            return false;
        }
        foreach (var recent in recentBossResponses)
            if (BossResponseSimilarity(response, recent) >= .72f)
            {
                rejectReason = "too similar to a recent boss response";
                return false;
            }
        rejectReason = "";
        return true;
    }

    private static bool BossResponseMatchesCategory(string response,
        BossReactionCategory category)
    {
        switch (category)
        {
            case BossReactionCategory.RoastWeirdToken:
                return ContainsBossCue(response, "什么", "怎么", "到底", "谁教",
                    "新艺名", "验证码", "键盘", "出场", "加入厂牌", "what",
                    "why", "keyboard", "stage name", "verification", "?") ||
                       response.IndexOf('？') >= 0;
            case BossReactionCategory.CallOutLazy:
                return ContainsBossCue(response, "四句", "按字", "一段", "偷懒",
                    "麦", "只写", "写完", "提交", "放弃", "密码", "极简",
                    "four", "letter", "lazy", "one word", "finish", "submit",
                    "gave up", "password", "minimal", "microphone");
            case BossReactionCategory.ReactUnexpectedTurn:
                return ContainsBossCue(response, "突然", "直到", "进来", "闯进",
                    "劫走", "踹门", "只记得", "转弯", "换节目", "剧情",
                    "then", "until", "walked in", "turn", "program", "story",
                    "kicked", "hostage", "remember");
            case BossReactionCategory.NoticeRepetition:
                return ContainsBossCue(response, "一直", "又", "再来", "重复",
                    "署名", "戏份", "次数", "keeps", "again", "repeat",
                    "credit", "more lines");
            case BossReactionCategory.CallOutTopic:
                return ContainsBossCue(response, "主题", "任务", "跑题", "离开",
                    "三条街", "末班车", "brief", "topic", "left", "train");
            case BossReactionCategory.PraiseSpecificRhyme:
                return ContainsBossCue(response, "押", "韵", "一串", "扣得",
                    "能留", "别动", "chain", "rhyme", "planned", "keep",
                    "locked");
            case BossReactionCategory.PraiseSpecificLine:
                return ContainsBossCue(response, "这句", "一句", "记得", "围着",
                    "站住", "留下", "line", "remember", "build around");
            case BossReactionCategory.CallOutForcedRhyme:
                return ContainsBossCue(response, "押", "韵", "尾音", "硬拖",
                    "没必要", "故事", "rhyme", "ending", "drag", "story",
                    "meaning");
            case BossReactionCategory.CallOutTooShort:
                return ContainsBossCue(response, "短", "两个字", "关键词", "后半句",
                    "留白", "省", "short", "keyword", "rest of the line",
                    "spare", "cheap");
            case BossReactionCategory.CallOutTooLong:
                return ContainsBossCue(response, "一口气", "肺活量", "段落", "呼吸",
                    "吸气", "Beat", "删", "breath", "lung", "paragraph",
                    "beat", "cut");
            case BossReactionCategory.ReactAbstract:
                return ContainsBossCue(response, "不确定", "不认识", "意思", "谜",
                    "理解", "深", "玄", "没听懂", "not sure", "meaning",
                    "riddle", "understand", "deep", "mystical");
            case BossReactionCategory.PlayAlongGrandiose:
                return ContainsBossCue(response, "世界", "麦克风", "野心", "统治",
                    "征服", "登基", "众生", "底气", "world", "microphone",
                    "ambition", "rule", "conquer", "throne", "confidence");
            case BossReactionCategory.CallOutNoRhyme:
                return ContainsBossCue(response, "韵", "句尾", "尾音", "四句话",
                    "四个人", "rhyme", "ending", "four lines", "four people");
            case BossReactionCategory.ApproveVerse:
                return ContainsBossCue(response, "能录", "拿麦", "留着", "状态",
                    "录吧", "真正的歌", "record", "mic", "keep", "real song",
                    "locked in");
            default:
                return true;
        }
    }

    private static bool ContainsBossCue(string source, params string[] cues)
    {
        for (var index = 0; index < cues.Length; index++)
            if (source.IndexOf(cues[index],
                    StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    private static bool BossResponseMentionsFocus(string response, string focus)
    {
        if (string.IsNullOrWhiteSpace(focus)) return true;
        var pieces = focus.Split(new[] { '/', '／', ',', '，' },
            StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < pieces.Length; index++)
        {
            var piece = pieces[index].Trim();
            if (piece.Length > 0 && response.IndexOf(piece,
                    StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    private static int BossSentenceCount(string value)
    {
        var count = 0;
        for (var index = 0; index < value.Length; index++)
            if ("。！？!?".IndexOf(value[index]) >= 0) count++;
        return Mathf.Max(1, count);
    }

    private static float BossResponseSimilarity(string left, string right)
    {
        var leftTokens = BossResponseTokens(left);
        var rightTokens = BossResponseTokens(right);
        if (leftTokens.Count == 0 || rightTokens.Count == 0)
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase)
                ? 1f : 0f;
        var common = 0;
        foreach (var token in leftTokens)
            if (rightTokens.Contains(token)) common++;
        return common / (float)Mathf.Max(leftTokens.Count, rightTokens.Count);
    }

    private static HashSet<string> BossResponseTokens(string value)
    {
        var result = new HashSet<string>(MeaningfulLyricTokens(value),
            StringComparer.OrdinalIgnoreCase);
        var cjk = new StringBuilder();
        var source = value ?? "";
        for (var index = 0; index < source.Length; index++)
            if (source[index] >= 0x3400 && source[index] <= 0x9FFF)
                cjk.Append(source[index]);
        for (var index = 0; index + 1 < cjk.Length; index++)
            result.Add(cjk.ToString(index, 2));
        return result;
    }

    private void RememberBossResponse(string response, string templateId)
    {
        if (!string.IsNullOrWhiteSpace(response))
        {
            recentBossResponses.Enqueue(response);
            while (recentBossResponses.Count > RecentBossResponseLimit)
                recentBossResponses.Dequeue();
        }
        if (!string.IsNullOrWhiteSpace(templateId))
        {
            recentlyUsedTemplateIds.Enqueue(templateId);
            while (recentlyUsedTemplateIds.Count > RecentBossTemplateLimit)
                recentlyUsedTemplateIds.Dequeue();
        }
        DemoPreferences.SaveBossResponseMemory(recentBossResponses.ToArray(),
            recentlyUsedTemplateIds.ToArray());
    }

    private void LoadBossReactionMemory()
    {
        DemoPreferences.LoadBossResponseMemory(out var responses,
            out var templateIds);
        recentBossResponses.Clear();
        recentlyUsedTemplateIds.Clear();
        var responseStart = Mathf.Max(0,
            responses.Length - RecentBossResponseLimit);
        for (var index = responseStart; index < responses.Length; index++)
            if (!string.IsNullOrWhiteSpace(responses[index]))
                recentBossResponses.Enqueue(responses[index]);
        var templateStart = Mathf.Max(0,
            templateIds.Length - RecentBossTemplateLimit);
        for (var index = templateStart; index < templateIds.Length; index++)
            if (!string.IsNullOrWhiteSpace(templateIds[index]))
                recentlyUsedTemplateIds.Enqueue(templateIds[index]);
    }

    private static void LogBossLyricAnalysis(BossLyricsAnalysis analysis,
        BossReactionRequest reaction)
    {
        Debug.Log($"[BOSS]\nFeature: {analysis.primaryFeature}" +
                  $"\nFocus: {reaction.focus}" +
                  $"\nTemplate: {reaction.templateId}" +
                  $"\nResult:\n“{reaction.fallback}”\n\n" +
                  $"[BOSS ANALYSIS]\nPrimary: {analysis.primaryFeature}" +
                  $"\nFocus: {analysis.standoutText}" +
                  $"\nNonsense: {analysis.nonsenseScore:0.00}" +
                  $"\nRepetition: {analysis.repetitionScore:0.00}" +
                  $"\nRhyme: {analysis.rhymeScore:0.00}" +
                  $"\nTopicMismatch: {analysis.topicMismatchScore:0.00}" +
                  $"\nReason: {analysis.debugReason}\n\n" +
                  $"[BOSS REACTION]\nCategory: {reaction.category}" +
                  $"\nIntensity: {reaction.intensity:0.00}");
    }

    private static void LogBossLyricResponse(string source, bool accepted,
        string rejectReason, string response)
    {
        Debug.Log($"[BOSS RESPONSE]\nSource: {source}\nAccepted: {accepted}" +
                  (string.IsNullOrWhiteSpace(rejectReason)
                      ? "" : $"\nRejectReason: {rejectReason}") +
                  $"\n“{response}”");
    }

    private string BuildLyricBuilderBossReview()
    {
        var direction = CurrentLyricDirection();
        var first = UsesFirstChapterGuidedLyrics()
            ? lyricBuilderLines[0].rawLine
            : DisplayedLyricPhraseText(
                direction.verses[0].openings[lyricBuilderLines[0].openingIndex], 0,
                lyricBuilderLines[0].openingIndex, 0);
        var last = UsesFirstChapterGuidedLyrics()
            ? lyricBuilderLines[3].rawLine
            : DisplayedLyricPhraseText(
                direction.verses[3].endings[lyricBuilderLines[3].endingIndex], 2,
                lyricBuilderLines[3].endingIndex, 3);
        var weirdTotal = 0;
        var viralTotal = 0;
        var phraseCount = 0;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length; lineIndex++)
        {
            var line = lyricBuilderLines[lineIndex];
            var verse = direction.verses[lineIndex];
            var chosen = new List<LyricPhrase>();
            if (UsesFirstChapterGuidedLyrics())
            {
                var guided = FirstChapterScoredPhrase(lineIndex);
                if (guided != null) chosen.Add(guided);
            }
            else
            {
                chosen.Add(verse.openings[line.openingIndex]);
                chosen.Add(verse.actions[line.actionIndex]);
                chosen.Add(verse.endings[line.endingIndex]);
            }
            for (var phraseIndex = 0; phraseIndex < chosen.Count; phraseIndex++)
            {
                weirdTotal += chosen[phraseIndex].weirdScore;
                viralTotal += chosen[phraseIndex].viralScore;
                phraseCount++;
            }
        }
        var hasPlayerWeirdInput = UsesFirstChapterGuidedLyrics() &&
                                  FirstChapterHasWeirdInput();
        var meaningCheck = UsesFirstChapterGuidedLyrics()
            ? AnalyzeFirstChapterMeaning() : null;
        var hasBrokenMeaning = meaningCheck != null &&
                               meaningCheck.brokenCount > 0;
        var strangeVerse = hasPlayerWeirdInput || phraseCount > 0 &&
                           (weirdTotal / phraseCount >= 40 ||
                            viralTotal / phraseCount >= 68);
        var core = hasBrokenMeaning
            ? BuildFirstChapterMeaningRoast(meaningCheck.firstProblemLine,
                meaningCheck.firstProblemInput,
                meaningCheck.firstProblemReason, true)
            : strangeVerse
            ? hasPlayerWeirdInput || lyricBuilderAnalysis.weirdnessScore >= 65f
                ? SettingsText("我不知道这是 Rap 还是一部家电纪录片。但它够怪，也够像你，已经有人会想转发了。",
                    "I DON'T KNOW IF THIS IS RAP OR AN APPLIANCE DOCUMENTARY. IT IS STRANGE, IT SOUNDS LIKE YOU, AND PEOPLE WILL WANT TO SHARE IT.")
                : SettingsText("我不敢说每一句都听懂了，但这里面有别人写不出来的东西。大家可能会记住。",
                    "I cannot say I understood every line, but nobody else would have written this. People may remember it.")
            : UsesFirstChapterGuidedLyrics()
                ? UsesFreeStoryPlanLyrics()
                    ? SettingsText("四句有了画面、转折和最后的决定。把这个人的口气唱出来。",
                        "THE SCENE, TURN AND FINAL DECISION ARE SET. SING IT IN THIS PERSON'S VOICE.")
                    : UsesThemeWordContinuationLyrics()
                    ? SettingsText(
                        "四句围绕你定下的主题词，一句接一句走到收尾。逻辑接住了，可以录。",
                        "ALL FOUR LINES STAY WITH THE THEME WORD YOU SET AND MOVE ONE LINE AT A TIME. THE LOGIC HELD. READY TO RECORD.")
                    : lyricBuilderThemeBriefIndex == 0
                    ? SettingsText(
                        "这四句已经把地点、行动、冲突和态度接起来了。听得出这是我们自己的开场。",
                        "The four lines now move through place, action, conflict, and attitude. This sounds like our opening statement.")
                    : SettingsText(
                        "四句把开场、推进、压力和收尾接起来了，而且没有离开这次任务。可以录了。",
                        "THE OPENING, MOVEMENT, PRESSURE, AND ENDING HOLD TOGETHER WITHOUT LEAVING THE JOB. READY TO RECORD.")
            : lyricBuilderThemeBriefIndex != 0
                ? stillAliveLyricTheme.id == "heartbreak"
                    ? SettingsText("第一次感觉你没有在装。四句都在往同一段失去里走，别把它唱得太漂亮。",
                        "FOR ONCE, IT DOESN'T SOUND LIKE YOU'RE PRETENDING. ALL FOUR LINES LIVE IN THE SAME LOSS—DON'T PERFORM IT TOO PRETTY.")
                    : SettingsText("四句都顺着任务走，而且听得出是你自己选出来的，不是模板自动填的。",
                        "All four lines follow the brief, and they sound chosen—not auto-filled by a template.")
            : direction.id == "underground"
            ? SettingsText("这个方向对了，听得出这是从小房间里长出来的声音。",
                "This direction feels honest—the voice clearly comes from a small room with something to prove.")
            : direction.id == "comeback"
                ? SettingsText("这四句不是只说我们没倒下，而是在说我们怎么重新站起来。",
                    "These lines do more than say we survived; they show how the label gets back on its feet.")
                : SettingsText("压力是真的，所以每一步行动听起来都有分量。",
                    "The pressure feels real, so every action in the verse carries weight.");
        string advice;
        if (hasBrokenMeaning)
        {
            advice = lyricBuilderAnalysis.rhymeHits > 0
                ? SettingsText(
                    "韵脚接上了也照样是空话。先让这句说得通，再考虑 Rhyme Chain。",
                    "THE END SOUND CONNECTS, BUT THE LINE STILL SAYS NOTHING. MAKE IT MEAN SOMETHING BEFORE YOU CHASE THE RHYME CHAIN.")
                : SettingsText(
                    "先把这句改成一个完整的动作或画面。押韵可以晚一点，意思不能缺席。",
                    "TURN IT INTO A COMPLETE ACTION OR IMAGE FIRST. RHYME CAN WAIT; MEANING CANNOT.");
            return core + "  " + advice;
        }
        switch (lyricBuilderAnalysis.rhymeHits)
        {
            case 3:
                advice = SettingsText(
                    "三个韵脚都接住了，Rhyme Chain 已经完整。录的时候把重音落稳，让最后一句留一点空间。",
                    "ALL THREE RHYME TARGETS CONNECT. THE CHAIN IS COMPLETE—LAND THE ACCENTS AND LEAVE SPACE FOR THE LAST LINE.");
                break;
            case 2:
                advice = SettingsText(
                    "三个位置押中了两个，韵脚已经有方向。还有一句没接上，但不会盖过你写的内容。",
                    "TWO OF THREE RHYME TARGETS CONNECT. THE VERSE HAS A CLEAR SOUND; ONE LINE BREAKS THE CHAIN WITHOUT ERASING THE WRITING.");
                break;
            case 1:
                advice = SettingsText(
                    "有一句接上了韵脚，另外两句更像自由表达。录的时候可以靠重音把它们黏起来。",
                    "ONE RHYME TARGET CONNECTS; THE OTHER TWO READ MORE FREELY. USE ACCENTS TO GLUE THEM TOGETHER WHEN YOU RECORD.");
                break;
            default:
                advice = SettingsText(
                    "这次没有接上目标韵脚，不过歌词仍然成立。录的时候用 Flow 把四句连起来。",
                    "THE TARGET RHYME DID NOT CONNECT THIS TIME, BUT THE LYRICS STILL STAND. USE FLOW TO LINK THE FOUR LINES WHEN YOU RECORD.");
                break;
        }
        return core + "  " + SettingsText("你从“", "You opened with \"") + first +
               SettingsText("”走到“", "\" and landed on \"") + last +
               SettingsText("”。", "\". ") + advice;
    }

    private string DirectionIntroFeedback(string directionId)
    {
        if (UsesFirstChapterGuidedLyrics())
            return FirstChapterBossPrompt(lyricBuilderLineIndex);
        if (lyricBuilderThemeBriefIndex != 0)
            return SettingsText(
                "方向定了。先抓具体的画面，再抓动作，最后让结果落下来。",
                "Direction locked. Catch a concrete image, then an action, then let the result land.");
        if (directionId == "comeback")
            return SettingsText("好，别只喊口号。第一句先让人看见我们失去了什么。",
                "Good. Do not start with a slogan—let the first line show what we lost.");
        if (directionId == "desperate")
            return SettingsText("可以，把最后机会写具体。钱、时间、房间，越具体越有压力。",
                "Good. Make the last chance concrete—money, time, the room. Specific details create pressure.");
        return SettingsText("就从地下室的真实感开始。第一句先交代这个地方为什么被忘了。",
            "Start with the truth of the basement. Let the first line show why this place was forgotten.");
    }

    private void SetLyricBuilderBossFeedback(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value == lyricBuilderBossFeedback) return;
        lyricBuilderBossFeedback = value;
        lyricBuilderBossFeedbackChangedAt = Time.unscaledTime;
    }

    private string VisibleLyricBuilderBossFeedback()
    {
        var value = lyricBuilderBossFeedback ?? "";
        var visible = Mathf.Clamp(Mathf.FloorToInt(
            Mathf.Max(0f, Time.unscaledTime - lyricBuilderBossFeedbackChangedAt) * 42f), 0, value.Length);
        return value.Substring(0, visible);
    }

    private void EnterGuidedRecordingFromLyricBuilder()
    {
        if (!LyricBuilderAllLinesConfirmed()) return;
        CommitLyricBuilderSongData();
        EnterRecordingStudio(true);
    }

    private void EnterFreestyleFromLyricBuilder()
    {
        if (lyricsAiGenerating)
        {
            lyricsGeneration++;
            lyricsAiGenerating = false;
        }
        EnterRecordingStudio(false);
    }

    private void CommitLyricBuilderSongData()
    {
        if (lyricBuilderAnalysis == null)
            lyricBuilderAnalysis = AnalyzeLyricBuilder();
        var direction = CurrentLyricDirection();
        taskSongData[Mathf.Clamp(briefIndex, 0, taskSongData.Length - 1)] = new SongData
        {
            theme = stillAliveLyricTheme.id,
            style = direction.id,
            lyrics = SplitLyricEditorLines(lyrics),
            keywords = direction.keywords,
            storyScore = lyricBuilderAnalysis.storyScore,
            emotionScore = lyricBuilderAnalysis.emotionScore,
            rhymeScore = lyricBuilderAnalysis.rhymeScore,
            themeScore = lyricBuilderAnalysis.themeScore,
            flowScore = lyricBuilderAnalysis.flowScore,
            originalityScore = lyricBuilderAnalysis.originalityScore,
            weirdnessScore = lyricBuilderAnalysis.weirdnessScore,
            viralScore = lyricBuilderAnalysis.viralScore,
            taskRelevanceScore = UsesFirstChapterGuidedLyrics()
                ? TaskLyricRelevancePolicy.ScoreCompletedDraft(
                    briefIndex, lyrics, firstChapterTemplateInputs)
                : TaskLyricRelevancePolicy.ScoreCompletedDraft(
                    briefIndex, lyrics),
            melodyGroove = melodyGrooveScore,
            melodyEmotion = melodyEmotionScore,
            melodyCatchy = melodyCatchyScore,
            melodyDirection = MelodyProductionDirection(),
            bpm = beatBpms[beatIndex],
            drumKit = ActiveDrumKitName()
        };
    }

    private int CurrentPhraseBuilderScore()
    {
        EnsureLyricBuilder();
        var analysis = lyricBuilderAnalysis ?? AnalyzeLyricBuilder();
        return Mathf.RoundToInt(analysis.overallScore);
    }
}
