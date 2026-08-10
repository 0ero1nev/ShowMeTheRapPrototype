using System;
using System.Collections;
using System.Collections.Generic;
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
        public int lane;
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
    private readonly List<LyricRushCard> lyricRushCards =
        new List<LyricRushCard>();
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

    private bool UsesLyricPhraseBuilder()
    {
        // Phrase Rush is the normal Lyrics experience, including free sessions.
        // Diss battles keep their own purpose-built writing/recording flow.
        return !specialDissActive;
    }

    private void DrawLyrics()
    {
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
        lyricRushCards.Clear();
        lyricRushStateLine = -1;
        lyricRushStateDirection = -1;
        lyricRushLastUpdateAt = 0f;
        lyricRushNextSpawnAt = 0f;
        lyricRushMissedCards = 0;
        lyricBuilderThemeBriefIndex = -1;
        stillAliveLyricTheme = null;
        lyricsAiGenerating = false;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index] = new LyricLineSelection();
    }

    private void EnsureLyricBuilder()
    {
        var activeBrief = Mathf.Clamp(briefIndex, 0, briefTitles.Length - 1);
        if (stillAliveLyricTheme == null ||
            lyricBuilderThemeBriefIndex != activeBrief)
        {
            stillAliveLyricTheme = activeBrief == 0
                ? BuildStillAliveLyricTheme()
                : BuildTaskLyricTheme(activeBrief);
            lyricBuilderThemeBriefIndex = activeBrief;
            lyricBuilderInitialized = false;
        }
        if (lyricBuilderInitialized) return;
        lyricBuilderInitialized = true;
        lyricBuilderDirectionIndex = 0;
        lyricBuilderLineIndex = 0;
        lyricBuilderPolished = false;
        lyricBuilderAnalysis = null;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
            lyricBuilderLines[index] = new LyricLineSelection();
        lyrics = "";
        SetLyricBuilderBossFeedback(SettingsText(
            "抓住三块短语，拼出第一句。先顺着这次任务的情绪开口。",
            "Catch three phrases and build the first line. Start inside this job's emotion."));
        ResetLyricRushState();
    }

    private SongThemeData BuildTaskLyricTheme(int taskIndex)
    {
        taskIndex = Mathf.Clamp(taskIndex, 0, briefTitlesEnglish.Length - 1);
        return new SongThemeData
        {
            id = "brief_" + taskIndex,
            title = briefTitlesEnglish[taskIndex],
            description = briefsEnglish[taskIndex],
            directions = new[]
            {
                BuildTaskDirection(taskIndex, "underground", "RAW",
                    "Keep the details direct and believable.", "calm", 0),
                BuildTaskDirection(taskIndex, "comeback", "BOLD",
                    "Push the statement and make it memorable.", "confident", 1),
                BuildTaskDirection(taskIndex, "desperate", "LEFT FIELD",
                    "Let strange images and pressure into the line.", "angry", 2)
            }
        };
    }

    private RapDirectionData BuildTaskDirection(int taskIndex, string id,
        string displayName, string description, string mood, int rotation)
    {
        var sourceLines = suggestedVersesEnglish[taskIndex].Split(
            new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var verses = new VerseData[4];
        var purposes = new[]
        {
            "SET THE SCENE", "MAKE A MOVE", "RAISE THE PRESSURE", "LAND THE PUNCHLINE"
        };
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
            AddRushWildcard(verse.openings, "My toaster knows this feeling",
                "opening", id, verse.phase, "WEIRD", 24, 58, 92, 86);
            AddRushWildcard(verse.actions, "I argue with the ceiling",
                "action", id, verse.phase, "WEIRD", 20, 64, 94, 88);
            AddRushWildcard(verse.endings, "the group chat will remember",
                "ending", id, verse.phase, "WEIRD", 28, 62, 88, 92);
            verses[lineIndex] = verse;
        }
        return new RapDirectionData
        {
            id = id,
            displayName = displayName,
            description = description,
            mood = mood,
            keywords = new[] { keywordsEnglish[taskIndex],
                briefMoodsEnglish[taskIndex] },
            verses = verses
        };
    }

    private static string[] SplitTaskLineForRush(string source)
    {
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
        return new SongThemeData
        {
            id = "still_alive",
            title = "STILL ALIVE",
            description = "Tell everyone this label has not disappeared.",
            directions = new[]
            {
                BuildUndergroundDirection(),
                BuildComebackDirection(),
                BuildDesperateDirection()
            }
        };
    }

    private RapDirectionData BuildUndergroundDirection()
    {
        const string id = "underground";
        const string mood = "confident";
        return new RapDirectionData
        {
            id = id,
            displayName = "UNDERGROUND",
            description = "Keep it real. Small room, real sound, no spotlight.",
            mood = mood,
            keywords = new[] { "basement", "underground", "real sound", "small room", "no spotlight" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", "INTRODUCE THE PROBLEM",
                    new[] { "From this basement", "Nobody knows this place", "They forgot our name", "Down in the underground" },
                    new[] { "we keep making noise", "we keep creating", "we rebuild again", "we write our story" },
                    new[] { "they will hear us", "we are still here", "this is not the end", "remember our name" }),
                BuildVerse(id, mood, "action", "TAKE ACTION",
                    new[] { "In this broken room", "With no spotlight", "Hidden in the city", "Back in the shadows" },
                    new[] { "I keep working", "I make my music", "I fight through the night", "I build from nothing" },
                    new[] { "one day they'll know", "my voice gets louder", "we won't disappear", "this place survives" }),
                BuildVerse(id, mood, "resolve", "HOLD YOUR GROUND",
                    new[] { "Night after night", "When the power cuts", "Even with no crowd", "Through the dust and silence" },
                    new[] { "we keep the tapes rolling", "we guard this sound", "we push past the doubt", "we turn pain into rhythm" },
                    new[] { "the signal stays alive", "we refuse to fade", "our roots hold firm", "the room still shakes" }),
                BuildVerse(id, mood, "punchline", "LAND THE PUNCHLINE",
                    new[] { "Remember this basement", "When they call us finished", "Say the name UNDERGO", "From the place they forgot" },
                    new[] { "we turn the silence loud", "we bring the whole room back", "we carve it into history", "we make the city listen" },
                    new[] { "this is only the start", "UNDERGO survives", "remember our name", "we are still alive" })
            }
        };
    }

    private RapDirectionData BuildComebackDirection()
    {
        const string id = "comeback";
        const string mood = "hopeful";
        return new RapDirectionData
        {
            id = id,
            displayName = "COMEBACK",
            description = "Rebuild the label and make the city remember the name.",
            mood = mood,
            keywords = new[] { "comeback", "rise again", "legacy", "remember name" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", "INTRODUCE THE PROBLEM",
                    new[] { "Once we filled this room", "After the crowd moved on", "They left us in the dust", "When the lights went dark" },
                    new[] { "we counted every loss", "we watched the numbers fall", "we almost lost the sound", "we stood beside the ruins" },
                    new[] { "but the spark remained", "but the dream stayed close", "but we kept one mic", "but we never said goodbye" }),
                BuildVerse(id, mood, "action", "TAKE ACTION",
                    new[] { "Now we raise the shutters", "Piece by piece", "With every new take", "Starting from zero" },
                    new[] { "we rebuild the label", "we bring the speakers back", "we put the team together", "we turn losses into fuel" },
                    new[] { "the comeback begins", "the room wakes up again", "our name returns tonight", "the future starts right here" }),
                BuildVerse(id, mood, "resolve", "HOLD YOUR GROUND",
                    new[] { "Step by step", "Louder every night", "With the city watching", "When the old fans return" },
                    new[] { "we rise above the doubt", "we carry on the legacy", "we make the whole block move", "we prove the work was worth it" },
                    new[] { "no one can erase us", "the momentum won't stop", "they'll recognize the name", "we are stronger than before" }),
                BuildVerse(id, mood, "punchline", "LAND THE PUNCHLINE",
                    new[] { "Write it on the skyline", "Tell everybody listening", "Put UNDERGO in lights", "When they ask who came back" },
                    new[] { "we claim the next chapter", "we take our place again", "we turn survival into victory", "we make the city remember" },
                    new[] { "this label isn't done", "this is our return", "remember our name", "we are still alive" })
            }
        };
    }

    private RapDirectionData BuildDesperateDirection()
    {
        const string id = "desperate";
        const string mood = "angry";
        return new RapDirectionData
        {
            id = id,
            displayName = "DESPERATE",
            description = "One last chance. No money, no safety net, one shot.",
            mood = mood,
            keywords = new[] { "last chance", "no money", "one shot", "nothing left" },
            verses = new[]
            {
                BuildVerse(id, mood, "problem", "INTRODUCE THE PROBLEM",
                    new[] { "Rent is due tomorrow", "With the last light flickering", "No money in the drawer", "One mic left in the room" },
                    new[] { "we count what remains", "we hear the walls closing in", "we bet it all tonight", "we face the final warning" },
                    new[] { "nothing else is left", "this could be the end", "time is running out", "we have one shot" }),
                BuildVerse(id, mood, "action", "TAKE ACTION",
                    new[] { "Before the doors close", "With our last twenty yuan", "On the final night", "While the landlord calls again" },
                    new[] { "I press record", "we spend it on the sound", "I put my fear on tape", "we make one final track" },
                    new[] { "make every second count", "leave nothing in reserve", "let the whole truth out", "turn panic into fire" }),
                BuildVerse(id, mood, "resolve", "HOLD YOUR GROUND",
                    new[] { "Even if my hands shake", "When the room feels smaller", "With everything at stake", "If nobody comes back" },
                    new[] { "I keep my voice steady", "we hold the line together", "I rap through the pressure", "we refuse to go quiet" },
                    new[] { "I won't waste this chance", "we do not disappear", "the fear becomes the fuel", "the silence cannot win" }),
                BuildVerse(id, mood, "punchline", "LAND THE PUNCHLINE",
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
            target.Add(new LyricPhrase
            {
                text = source[index],
                type = type,
                theme = theme,
                mood = mood,
                tag = RegularLyricPhraseTag(theme, type),
                syllables = EstimateEnglishSyllables(source[index]),
                rhyme = LastLyricWord(source[index]),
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
        target.Add(new LyricPhrase
        {
            text = text,
            type = type,
            theme = theme,
            mood = "surreal",
            tag = tag,
            syllables = EstimateEnglishSyllables(text),
            rhyme = LastLyricWord(text),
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
        if (lyricPhraseRushPlateTexture != null)
            GUI.DrawTexture(plate, lyricPhraseRushPlateTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            GUI.color = new Color(.020f, .023f, .042f, 1f);
            GUI.DrawTexture(plate, whiteTexture);
            DrawLyricBuilderGrid(plate);
        }

        DrawLyricBuilderBoss();
        DrawLyricRushStream();
        DrawLyricRushCurrentLine();
        DrawLyricBuilderControls();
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
        GUI.color = beatIce;
        GUI.Label(LyricPlateRect(269f, 35f, 184f, 30f), "BOSS // LIVE",
            BuilderStyle(15, TextAnchor.MiddleLeft, false));
        GUI.color = new Color(.92f, .86f, .78f);
        GUI.Label(LyricPlateRect(269f, 67f, 190f, 86f),
            VisibleLyricBuilderBossFeedback(),
            BuilderStyle(10, TextAnchor.UpperLeft, true));

        GUI.color = beatIce;
        GUI.Label(LyricPlateRect(479f, 34f, 558f, 34f),
            "LYRIC RUSH // " + stillAliveLyricTheme.title,
            BuilderStyle(17, TextAnchor.MiddleLeft, false));
        GUI.color = new Color(.78f, .74f, .86f);
        GUI.Label(LyricPlateRect(479f, 70f, 558f, 64f),
            CurrentLyricVerse().purpose + "  //  CATCH 3 PARTS TO BUILD A LINE.",
            BuilderStyle(11, TextAnchor.UpperLeft, true));

        var directionStrip = LyricPlateRect(293f, 162f, 752f, 35f);
        var directionWidth = directionStrip.width / 3f;
        for (var index = 0; index < stillAliveLyricTheme.directions.Length; index++)
        {
            var direction = stillAliveLyricTheme.directions[index];
            var directionRect = new Rect(directionStrip.x + index * directionWidth,
                directionStrip.y, directionWidth - 2f, directionStrip.height);
            var locked = AnyLyricLineConfirmed() && index != lyricBuilderDirectionIndex;
            var directionClicked = DrawLyricPlateButton(directionRect, "",
                    beatIce, index == lyricBuilderDirectionIndex, !locked,
                    direction.description, 11);
            var directionStyle = BuilderStyle(11,
                TextAnchor.MiddleCenter, false);
            directionStyle.normal.textColor = locked
                ? new Color(.33f, .32f, .39f) : Color.white;
            GUI.color = index == lyricBuilderDirectionIndex
                ? beatIce : new Color(.78f, .76f, .84f);
            GUI.Label(directionRect, direction.displayName, directionStyle);
            GUI.color = Color.white;
            if (directionClicked)
                SelectLyricDirection(index);
        }

        DrawLyricTopReadout(LyricPlateRect(1090f, 48f, 130f, 55f),
            beatBpms[beatIndex] + " BPM");
        DrawLyricTopReadout(LyricPlateRect(1236f, 48f, 155f, 55f),
            beatNames[beatIndex].ToUpperInvariant());
        DrawLyricTopReadout(LyricPlateRect(1407f, 48f, 136f, 55f),
            CurrentLyricDirection().mood.ToUpperInvariant());

        var waveform = LyricPlateRect(1093f, 128f, 287f, 49f);
        GUI.BeginGroup(waveform);
        var barCount = 28;
        var barWidth = Mathf.Max(1f, waveform.width / (barCount * 2f));
        for (var index = 0; index < barCount; index++)
        {
            var phase = Time.unscaledTime * 3.2f + index * 1.73f;
            var height = waveform.height * (.16f + .48f * Mathf.Abs(Mathf.Sin(phase)));
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                index % 5 == 0 ? .92f : .58f);
            GUI.DrawTexture(new Rect(index * waveform.width / barCount,
                (waveform.height - height) * .5f, barWidth, height), whiteTexture);
        }
        GUI.EndGroup();
        GUI.color = LyricBuilderAllLinesConfirmed() ? acid : beatIce;
        GUI.Label(LyricPlateRect(1405f, 128f, 139f, 50f),
            LyricBuilderAllLinesConfirmed() ? "VERSE\nREADY" :
                "LINE " + (lyricBuilderLineIndex + 1) + " / 4",
            BuilderStyle(10, TextAnchor.MiddleCenter, true));
        GUI.color = Color.white;
    }

    private void DrawLyricTopReadout(Rect rect, string text)
    {
        GUI.color = new Color(.66f, .95f, .98f);
        GUI.Label(rect, text, BuilderFittedStyle(text, rect.width - 8f,
            rect.height - 8f));
    }

    private void DrawLyricRushStream()
    {
        GUI.color = beatIce;
        GUI.Label(LyricPlateRect(52f, 226f, 420f, 28f),
            "PHRASE STREAM // " + CurrentLyricVerse().purpose,
            BuilderStyle(13, TextAnchor.MiddleLeft, false));
        GUI.color = new Color(.72f, .58f, .84f);
        GUI.Label(LyricPlateRect(775f, 226f, 258f, 28f),
            "CLICK A CARD TO CATCH IT",
            BuilderStyle(9, TextAnchor.MiddleRight, false));

        var chute = LyricPlateRect(70f, 248f, 966f, 446f);
        tutorialLyricsTextRect = TutorialContentRect(chute);
        GUI.BeginGroup(chute);
        var local = new Rect(0f, 0f, chute.width, chute.height);
        const int laneCount = 5;
        var laneWidth = local.width / laneCount;

        for (var index = lyricRushCards.Count - 1; index >= 0; index--)
        {
            var card = lyricRushCards[index];
            var phrase = RushPhrase(card.phraseType, card.phraseIndex);
            if (phrase == null) continue;
            var cardWidth = laneWidth - 8f;
            const float cardHeight = 72f;
            var x = card.lane * laneWidth + 4f;
            var y = card.normalizedY * (local.height - cardHeight - 12f);
            var cardRect = new Rect(x, y, cardWidth, cardHeight);
            if (DrawLyricRushCard(cardRect, phrase, card.phraseType))
            {
                SelectLyricPhrase(card.phraseType, card.phraseIndex);
                lyricRushCards.RemoveAt(index);
                lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
                    Time.unscaledTime + .28f);
                break;
            }
        }
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .92f);
        GUI.Label(new Rect(0f, local.height - 18f, local.width, 18f),
            "MISS ZONE  //  LET IT GO OR CATCH IT",
            BuilderStyle(8, TextAnchor.MiddleCenter, false));
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    private bool DrawLyricRushCard(Rect rect, LyricPhrase phrase, int phraseType)
    {
        var accentColor = PhraseRushAccent(phrase);
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = hovered ? Color.white : new Color(.90f, .90f, .90f, 1f);
        if (lyricPhraseRushCardTexture != null)
            GUI.DrawTexture(rect, lyricPhraseRushCardTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            GUI.color = new Color(.87f, .82f, .70f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 6f,
            rect.width - 18f, hovered ? 3f : 2f), whiteTexture);

        var ink = BuilderStyle(10, TextAnchor.MiddleCenter, true);
        ink.normal.textColor = new Color(.055f, .045f, .065f);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 42f),
            phrase.text, ink);
        GUI.color = new Color(accentColor.r * .76f, accentColor.g * .76f,
            accentColor.b * .76f, 1f);
        var tagRect = new Rect(rect.x + 12f, rect.yMax - 22f,
            Mathf.Min(58f, rect.width * .44f), 15f);
        GUI.DrawTexture(tagRect, whiteTexture);
        var tagStyle = BuilderStyle(8, TextAnchor.MiddleCenter, false);
        tagStyle.fontStyle = FontStyle.Bold;
        tagStyle.normal.textColor = new Color(.035f, .025f, .040f);
        GUI.color = Color.white;
        GUI.Label(tagRect,
            string.IsNullOrWhiteSpace(phrase.tag) ? "RAW" : phrase.tag, tagStyle);
        if (ConfirmedLyricLineCount() == 0)
        {
            var typeText = phraseType == 0 ? "OPENING" : phraseType == 1 ? "ACTION" : "ENDING";
            GUI.Label(new Rect(rect.xMax - 69f, rect.yMax - 22f, 57f, 15f),
                typeText, tagStyle);
        }
        UseHandCursor(rect);
        GUI.color = Color.white;
        return GUI.Button(rect, new GUIContent("", phrase.tag), GUIStyle.none);
    }

    private void DrawLyricRushCurrentLine()
    {
        GUI.color = beatIce;
        GUI.Label(LyricPlateRect(1122f, 231f, 350f, 35f),
            "CURRENT LINE // " + (lyricBuilderLineIndex + 1) + " / 4",
            BuilderStyle(14, TextAnchor.MiddleLeft, false));
        GUI.color = beatLavender;
        GUI.Label(LyricPlateRect(1480f, 231f, 100f, 35f),
            SelectedRushSlotCount() + " / 3",
            BuilderStyle(11, TextAnchor.MiddleRight, false));

        DrawLyricRushSlot(LyricPlateRect(1105f, 306f, 82f, 92f),
            LyricPlateRect(1190f, 306f, 333f, 92f), "OPENING", 0, beatIce);
        DrawLyricRushSlot(LyricPlateRect(1105f, 455f, 82f, 92f),
            LyricPlateRect(1190f, 455f, 333f, 92f), "ACTION", 1,
            new Color(.92f, .72f, .28f));
        DrawLyricRushSlot(LyricPlateRect(1105f, 603f, 82f, 92f),
            LyricPlateRect(1190f, 603f, 333f, 92f), "ENDING", 2, beatRose);

        GUI.color = beatLavender;
        GUI.Label(LyricPlateRect(1120f, 708f, 472f, 57f),
            CurrentLineHasAllPhrases()
                ? BuildRushLineFeedback(lyricBuilderLineIndex)
                : "BOSS // CATCH ALL THREE PARTS.",
            BuilderStyle(9, TextAnchor.UpperLeft, true));

        var preview = LyricPlateRect(71f, 736f, 967f, 63f);
        GUI.color = beatIce;
        GUI.Label(new Rect(preview.x + 10f, preview.y + 2f,
            105f, preview.height - 4f), "LINE PREVIEW",
            BuilderStyle(9, TextAnchor.MiddleLeft, false));
        GUI.color = CurrentLineHasAllPhrases()
            ? new Color(.86f, .97f, .98f) : new Color(.56f, .72f, .76f);
        var previewText = BuildCurrentRushPreview();
        GUI.Label(new Rect(preview.x + 118f, preview.y + 2f,
                preview.width - 132f, preview.height - 4f), previewText,
            BuilderFittedStyle(previewText, preview.width - 140f,
                preview.height - 8f));
        GUI.color = Color.white;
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
            GUI.Label(slotRect, "CATCH A " + title + " CARD",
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
        var slotText = phrase.text;
        GUI.Label(new Rect(paper.x + 11f, paper.y + 7f,
                paper.width - 22f, paper.height - 14f), slotText,
            BuilderFittedStyle(slotText, paper.width - 26f,
                paper.height - 18f));
        GUI.color = accentColor;
        var removeRect = new Rect(slotRect.xMax - 27f,
            slotRect.center.y - 12f, 23f, 24f);
        if (DrawLyricPlateButton(removeRect, "X", beatRose, false, true,
                "Remove this phrase", 9))
            RemoveCurrentLyricPhrase(phraseType);
        GUI.color = Color.white;
    }

    private void DrawLyricBuilderControls()
    {
        var backRect = LyricPlateRect(70f, 822f, 198f, 100f);
        if (DrawLyricPlateButton(backRect, "<  BACK", beatLavender, false, true,
                "Return to the Beat page", 11))
        {
            NavigateBack();
            return;
        }
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        var clearRect = LyricPlateRect(324f, 822f, 201f, 100f);
        if (DrawLyricPlateButton(clearRect, "CLEAR LINE", beatLavender, false,
                line.openingIndex >= 0 || line.actionIndex >= 0 || line.endingIndex >= 0,
                "Clear this line and keep the stream moving", 10))
            ClearCurrentLyricLine();
        var confirmRect = LyricPlateRect(583f, 815f, 245f, 109f);
        tutorialLyricsGenerateRect = TutorialContentRect(confirmRect);
        if (DrawLyricPlateButton(confirmRect,
                "CONFIRM LINE\n" + ConfirmedLyricLineCount() + " / 4", beatIce,
                false, CurrentLineHasAllPhrases(),
                "Save this line and start the next rush", 11))
            ConfirmCurrentLyricLine();

        var recordRect = LyricPlateRect(878f, 822f, 250f, 100f);
        tutorialLyricsContinueRect = TutorialContentRect(recordRect);
        if (DrawLyricPlateButton(recordRect,
                LyricBuilderAllLinesConfirmed() ? "TO RECORD" : "VERSE NOT READY",
                acid, false, LyricBuilderAllLinesConfirmed(),
                "Record with the completed four-line guide", 11))
            EnterGuidedRecordingFromLyricBuilder();
        var freestyleRect = LyricPlateRect(1190f, 801f, 263f, 126f);
        if (DrawLyricPlateButton(freestyleRect, "FREESTYLE\nRECORD",
                beatRose, false, true,
                "Record without a lyric guide. Your Phrase Rush draft stays saved.",
                13))
            EnterFreestyleFromLyricBuilder();
        GUI.color = Color.white;
    }

    private bool DrawLyricPlateButton(Rect rect, string text, Color accentColor,
        bool selected, bool enabled, string tooltip, int fontSize)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
            Event.current.button == 0;
        if (selected || hovered)
        {
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
                selected ? .17f : .11f);
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f), whiteTexture);
        }
        GUI.color = enabled
            ? hovered ? Color.white : new Color(.78f, .76f, .84f)
            : new Color(.34f, .33f, .39f);
        var offset = pressed ? 2f : 0f;
        var buttonStyle = BuilderStyle(fontSize, TextAnchor.MiddleCenter, true);
        buttonStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(rect.x + 7f + offset, rect.y + 5f + offset,
            rect.width - 14f, rect.height - 10f), text, buttonStyle);
        if (selected)
        {
            GUI.color = accentColor;
            GUI.DrawTexture(new Rect(rect.x + 8f, rect.yMax - 5f,
                rect.width - 16f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
        if (!enabled) return false;
        UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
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
        var startingPositions = new[] { -.10f, .04f, .19f, .35f, .51f, .67f, .82f };
        for (var index = 0; index < startingPositions.Length; index++)
            SpawnLyricRushCard(startingPositions[index]);
    }

    private void UpdateLyricRushCards()
    {
        if (Event.current.type != EventType.Repaint || LyricBuilderAllLinesConfirmed())
            return;
        var now = Time.unscaledTime;
        var delta = Mathf.Clamp(now - lyricRushLastUpdateAt, 0f, .08f);
        lyricRushLastUpdateAt = now;
        for (var index = lyricRushCards.Count - 1; index >= 0; index--)
        {
            lyricRushCards[index].normalizedY += lyricRushCards[index].speed * delta;
            if (lyricRushCards[index].normalizedY <= 1.04f) continue;
            lyricRushCards.RemoveAt(index);
            lyricRushMissedCards++;
        }
        if (now < lyricRushNextSpawnAt && lyricRushCards.Count >= 5) return;
        if (lyricRushCards.Count < 8)
            SpawnLyricRushCard(-.16f);
        lyricRushNextSpawnAt = now + LyricRushRange(.72f, 1.18f);
        if (lyricRushMissedCards > 0 && lyricRushMissedCards % 6 == 0)
            SetLyricBuilderBossFeedback(SettingsText(
                "没抓到也没关系，下一块会继续掉下来。别只盯着看，凭感觉选。",
                "Missing one is fine. Another phrase is coming—choose by instinct, not certainty."));
    }

    private void SpawnLyricRushCard(float normalizedY)
    {
        if (lyricRushRandom == null)
            lyricRushRandom = new System.Random(Environment.TickCount);
        var phraseType = NextLyricRushPhraseType();
        var phrases = RushPhraseList(phraseType);
        if (phrases == null || phrases.Count == 0) return;
        var candidates = new List<int>();
        var selected = SelectedPhraseIndex(phraseType);
        for (var phraseIndex = 0; phraseIndex < phrases.Count; phraseIndex++)
        {
            if (phraseIndex == selected) continue;
            var alreadyActive = false;
            for (var cardIndex = 0; cardIndex < lyricRushCards.Count; cardIndex++)
            {
                var active = lyricRushCards[cardIndex];
                if (active.phraseType == phraseType &&
                    active.phraseIndex == phraseIndex)
                    alreadyActive = true;
            }
            if (!alreadyActive) candidates.Add(phraseIndex);
        }
        if (candidates.Count == 0)
            for (var phraseIndex = 0; phraseIndex < phrases.Count; phraseIndex++)
                if (phraseIndex != selected) candidates.Add(phraseIndex);
        if (candidates.Count == 0) return;

        var lane = lyricRushRandom.Next(0, 5);
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var candidateLane = lyricRushRandom.Next(0, 5);
            var crowded = false;
            for (var cardIndex = 0; cardIndex < lyricRushCards.Count; cardIndex++)
            {
                var active = lyricRushCards[cardIndex];
                if (active.lane == candidateLane &&
                    Mathf.Abs(active.normalizedY - normalizedY) < .19f)
                    crowded = true;
            }
            if (crowded) continue;
            lane = candidateLane;
            break;
        }
        lyricRushCards.Add(new LyricRushCard
        {
            id = ++lyricRushNextCardId,
            phraseType = phraseType,
            phraseIndex = candidates[lyricRushRandom.Next(0, candidates.Count)],
            lane = lane,
            normalizedY = normalizedY,
            // A shared speed keeps cards in one lane from overtaking and
            // visually merging into a single pasted-on block.
            speed = .084f
        });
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

    private int SelectedRushSlotCount()
    {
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
        line.confirmed = false;
        line.rawLine = "";
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
            Time.unscaledTime + .20f);
        SetLyricBuilderBossFeedback(SettingsText(
            "不合适就放掉，等下一块。你的句子不需要有标准答案。",
            "Drop what does not fit and catch the next one. Your line has no single correct answer."));
    }

    private string BuildCurrentRushPreview()
    {
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        var parts = new List<string>();
        if (line.openingIndex >= 0)
            parts.Add(RushPhrase(0, line.openingIndex).text);
        if (line.actionIndex >= 0)
            parts.Add(RushPhrase(1, line.actionIndex).text);
        if (line.endingIndex >= 0)
            parts.Add(RushPhrase(2, line.endingIndex).text);
        return parts.Count == 0 ? "CATCH A PHRASE..." : string.Join(", ", parts) +
            (parts.Count < 3 ? "..." : ".");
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
        for (var index = 0; index < selected.Length; index++)
        {
            story += selected[index].storyScore;
            emotion += selected[index].emotionScore;
            weird += selected[index].weirdScore;
            viral += selected[index].viralScore;
        }
        story /= selected.Length;
        emotion /= selected.Length;
        weird /= selected.Length;
        viral /= selected.Length;
        if (weird >= 55 || viral >= 72)
            return SettingsText("老板 // 我没完全听懂，但大家可能会记住。",
                "BOSS // I DON'T FULLY GET IT. PEOPLE MAY REMEMBER IT.");
        if (story >= 66)
            return SettingsText("老板 // 对，这听起来像我们的故事。",
                "BOSS // GOOD. THIS SOUNDS LIKE OUR STORY.");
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
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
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
        for (var line = 0; line < lyricBuilderLines.Length; line++)
            lyricBuilderLines[line] = new LyricLineSelection();
        lyricBuilderLineIndex = 0;
        InvalidateLyricBuilderPolish();
        SetLyricBuilderBossFeedback(DirectionIntroFeedback(CurrentLyricDirection().id));
        ResetLyricRushState();
        status = "LYRIC DIRECTION // " + CurrentLyricDirection().displayName;
    }

    private void SelectLyricPhrase(int phraseType, int phraseIndex)
    {
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        if (phraseType == 0) line.openingIndex = phraseIndex;
        else if (phraseType == 1) line.actionIndex = phraseIndex;
        else line.endingIndex = phraseIndex;
        line.confirmed = false;
        line.rawLine = "";
        InvalidateLyricBuilderPolish();
        if (CurrentLineHasAllPhrases())
            SetLyricBuilderBossFeedback(BuildRushLineFeedback(lyricBuilderLineIndex));
        SyncLyricsFromBuilder();
    }

    private void ClearCurrentLyricLine()
    {
        lyricBuilderLines[lyricBuilderLineIndex] = new LyricLineSelection();
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        lyricRushNextSpawnAt = Mathf.Min(lyricRushNextSpawnAt,
            Time.unscaledTime + .18f);
        status = "LINE " + (lyricBuilderLineIndex + 1).ToString("00") + " CLEARED";
    }

    private void ConfirmCurrentLyricLine()
    {
        if (!CurrentLineHasAllPhrases()) return;
        var line = lyricBuilderLines[lyricBuilderLineIndex];
        line.rawLine = BuildRawLyricLine(lyricBuilderLineIndex);
        line.confirmed = true;
        InvalidateLyricBuilderPolish();
        SyncLyricsFromBuilder();
        var completedLine = lyricBuilderLineIndex;
        for (var index = 1; index <= lyricBuilderLines.Length; index++)
        {
            var candidate = (completedLine + index) % lyricBuilderLines.Length;
            if (!lyricBuilderLines[candidate].confirmed)
            {
                lyricBuilderLineIndex = candidate;
                break;
            }
        }
        if (LyricBuilderAllLinesConfirmed())
        {
            lyricBuilderAnalysis = AnalyzeLyricBuilder();
            tutorialLyricsGenerated = true;
            SetLyricBuilderBossFeedback(BuildLyricBuilderBossReview());
            ResetLyricRushState();
            status = "VERSE COMPLETE // READY TO RECORD";
        }
        else
        {
            var next = CurrentLyricVerse();
            SetLyricBuilderBossFeedback(SettingsText(
                "这句留下。下一轮的词会重新掉下来，继续把故事往前推。",
                "Keep that line. A fresh stream is dropping—move the story forward.") +
                "  //  " + next.purpose);
            ResetLyricRushState();
            status = "LINE " + (completedLine + 1).ToString("00") + " CONFIRMED";
        }
    }

    private bool CurrentLineHasAllPhrases()
    {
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
        if (selection.openingIndex < 0 || selection.actionIndex < 0 || selection.endingIndex < 0)
            return "";
        return verse.openings[selection.openingIndex].text + ", " +
               verse.actions[selection.actionIndex].text + ", " +
               verse.endings[selection.endingIndex].text;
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
        status = "POLISH // WORKING";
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
        var prompt = "/no_think\n" +
            "Polish these four original rap lines. Output exactly four lines and nothing else. " +
            "Preserve the player's chosen meaning, images, point of view, and key phrases. " +
            "Do not replace the verse, add a title, number the lines, or introduce a new story. " +
            "Only improve grammar, cadence, punctuation, and transitions. Keep each line concise.\n" +
            "Theme: Still Alive. Direction: " + CurrentLyricDirection().displayName + ". " +
            "Beat: " + beatBpms[beatIndex] + " BPM, " + beatNames[beatIndex] + ".\n" +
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
            var line = (result[index] ?? "").Trim().TrimEnd(',', '.', '!', '?');
            if (index == result.Length - 1)
                result[index] = line + ".";
            else if (index == 2)
                result[index] = line + "—";
            else
                result[index] = line + ",";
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
        lyricBuilderAnalysis = AnalyzeLyricBuilder();
        tutorialLyricsGenerated = true;
        SyncLyricsFromBuilder();
        SetLyricBuilderBossFeedback(BuildLyricBuilderBossReview());
        status = usedLocalAi
            ? "POLISH COMPLETE // PLAYER CHOICES PRESERVED"
            : "POLISH COMPLETE // VERIFIED OFFLINE PASS";
    }

    private LyricAnalysisResult AnalyzeLyricBuilder()
    {
        var direction = CurrentLyricDirection();
        var moodHits = 0;
        var motifHits = new HashSet<string>();
        var rhymes = new List<string>();
        var storyTotal = 0f;
        var emotionTotal = 0f;
        var scoredPhrases = 0;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
        {
            var selection = lyricBuilderLines[index];
            if (!selection.confirmed) continue;
            var verse = direction.verses[index];
            var selected = new[]
            {
                verse.openings[selection.openingIndex],
                verse.actions[selection.actionIndex],
                verse.endings[selection.endingIndex]
            };
            for (var phrase = 0; phrase < selected.Length; phrase++)
            {
                if (selected[phrase].mood == direction.mood) moodHits++;
                if (!string.IsNullOrEmpty(selected[phrase].motifId))
                    motifHits.Add(selected[phrase].motifId);
                storyTotal += selected[phrase].storyScore;
                emotionTotal += selected[phrase].emotionScore;
                scoredPhrases++;
            }
            rhymes.Add(verse.endings[selection.endingIndex].rhyme);
        }
        var storyScore = scoredPhrases > 0
            ? storyTotal / scoredPhrases : 0f;
        if (LyricBuilderAllLinesConfirmed()) storyScore += 8f;
        var emotionScore = scoredPhrases > 0
            ? emotionTotal / scoredPhrases + moodHits * 2f + motifHits.Count * 2f
            : 0f;
        var rhymePairs = 0;
        for (var left = 0; left < rhymes.Count; left++)
        for (var right = left + 1; right < rhymes.Count; right++)
        {
            if (rhymes[left] == rhymes[right] || RhymesApproximately(rhymes[left], rhymes[right]))
                rhymePairs++;
        }
        var rhymeScore = Mathf.Clamp(42f + rhymePairs * 10f + motifHits.Count * 3f, 0f, 100f);
        return new LyricAnalysisResult
        {
            storyScore = Mathf.Clamp(storyScore, 0f, 100f),
            emotionScore = emotionScore,
            rhymeScore = rhymeScore,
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

    private string BuildLyricBuilderBossReview()
    {
        var direction = CurrentLyricDirection();
        var first = direction.verses[0].openings[lyricBuilderLines[0].openingIndex].text;
        var last = direction.verses[3].endings[lyricBuilderLines[3].endingIndex].text;
        var weirdTotal = 0;
        var viralTotal = 0;
        var phraseCount = 0;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length; lineIndex++)
        {
            var line = lyricBuilderLines[lineIndex];
            var verse = direction.verses[lineIndex];
            var chosen = new[]
            {
                verse.openings[line.openingIndex],
                verse.actions[line.actionIndex],
                verse.endings[line.endingIndex]
            };
            for (var phraseIndex = 0; phraseIndex < chosen.Length; phraseIndex++)
            {
                weirdTotal += chosen[phraseIndex].weirdScore;
                viralTotal += chosen[phraseIndex].viralScore;
                phraseCount++;
            }
        }
        var strangeVerse = phraseCount > 0 &&
                           (weirdTotal / phraseCount >= 40 || viralTotal / phraseCount >= 68);
        var core = strangeVerse
            ? SettingsText("我不敢说每一句都听懂了，但这里面有别人写不出来的东西。大家可能会记住。",
                "I cannot say I understood every line, but nobody else would have written this. People may remember it.")
            : lyricBuilderThemeBriefIndex != 0
                ? SettingsText("四句都顺着任务走，而且听得出是你自己选出来的，不是模板自动填的。",
                    "All four lines follow the brief, and they sound chosen—not auto-filled by a template.")
            : direction.id == "underground"
            ? SettingsText("这个方向对了，听得出这是从小房间里长出来的声音。",
                "This direction feels honest—the voice clearly comes from a small room with something to prove.")
            : direction.id == "comeback"
                ? SettingsText("这四句不是只说我们没倒下，而是在说我们怎么重新站起来。",
                    "These lines do more than say we survived; they show how the label gets back on its feet.")
                : SettingsText("压力是真的，所以每一步行动听起来都有分量。",
                    "The pressure feels real, so every action in the verse carries weight.");
        var advice = lyricBuilderAnalysis.rhymeScore < 70f
            ? SettingsText("韵脚还比较松，录的时候让四句落在同一个拍口，会更像一段完整 Verse。",
                "The end rhymes are loose. Land all four lines in the same pocket when you record, and the verse will hold together.")
            : SettingsText("结构已经稳了，录的时候把最后一句留一点空间，让 Punchline 落下去。",
                "The structure is solid. Leave a little space before the final line so the punchline can land.");
        return core + "  " + SettingsText("你从“", "You opened with \"") + first +
               SettingsText("”走到“", "\" and landed on \"") + last +
               SettingsText("”。", "\". ") + advice;
    }

    private string DirectionIntroFeedback(string directionId)
    {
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
            bpm = beatBpms[beatIndex],
            drumKit = beatNames[beatIndex]
        };
    }

    private int CurrentPhraseBuilderScore()
    {
        EnsureLyricBuilder();
        var analysis = lyricBuilderAnalysis ?? AnalyzeLyricBuilder();
        return Mathf.RoundToInt((analysis.storyScore + analysis.emotionScore + analysis.rhymeScore) / 3f);
    }
}
