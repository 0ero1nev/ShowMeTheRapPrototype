using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private LyricTemplate[] firstChapterLyricTemplates;
    private readonly string[] firstChapterTemplateInputs =
        { "", "", "", "" };
    private readonly string[] firstChapterDetectedRhymeKeys =
        { "", "", "", "" };

    private bool UsesFirstChapterGuidedLyrics()
    {
        return lyricBuilderThemeBriefIndex == 0 &&
               stillAliveLyricTheme != null &&
               stillAliveLyricTheme.id == "still_alive";
    }

    private static int FirstChapterPhraseType(int lineIndex)
    {
        if (lineIndex == 0) return 0;
        if (lineIndex == 3) return 2;
        return 1;
    }

    private string FirstChapterLineRole(int lineIndex)
    {
        if (lineIndex == 0) return SettingsText("开场", "OPENING");
        if (lineIndex == 3) return SettingsText("收尾", "ENDING");
        return lineIndex == 1
            ? SettingsText("行动", "ACTION")
            : SettingsText("冲突", "CONFLICT");
    }

    private string FirstChapterLineGoal(int lineIndex)
    {
        switch (Mathf.Clamp(lineIndex, 0, 3))
        {
            case 0: return SettingsText("告诉别人这里是什么地方",
                "TELL THEM WHAT THIS PLACE IS");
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
        switch (Mathf.Clamp(lineIndex, 0, 3))
        {
            case 0:
                return SettingsText(
                    "先别急着喊梦想。\n别人连这里是什么地方都不知道。\n告诉他们。\n我们在哪。",
                    "DON'T START WITH THE DREAM.\nTHEY DON'T EVEN KNOW WHAT THIS PLACE IS.\nTELL THEM.\nWHERE ARE WE?");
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
            firstChapterLyricTemplates[1].language == language) return;
        firstChapterLyricTemplates = new[]
        {
            null,
            new LyricTemplate
            {
                id = "still_alive_line_02",
                language = language,
                theme = "still_alive",
                sentenceStart = UsesEnglishContent()
                    ? "Nobody thought we'd survive the"
                    : "没人相信我们还能",
                blankType = "ending_word"
            },
            new LyricTemplate
            {
                id = "still_alive_line_03",
                language = language,
                theme = "still_alive",
                sentenceStart = UsesEnglishContent()
                    ? "Still we write until we see the"
                    : "可我们偏要把声音送到",
                blankType = "ending_word"
            },
            new LyricTemplate
            {
                id = "still_alive_line_04",
                language = language,
                theme = "still_alive",
                sentenceStart = "",
                blankType = "full_line"
            }
        };
    }

    private LyricTemplate CurrentFirstChapterLyricTemplate()
    {
        EnsureFirstChapterLyricTemplates();
        return lyricBuilderLineIndex > 0 && lyricBuilderLineIndex < 4
            ? firstChapterLyricTemplates[lyricBuilderLineIndex] : null;
    }

    private void ResetFirstChapterTemplateInputs()
    {
        for (var index = 0; index < firstChapterTemplateInputs.Length; index++)
        {
            firstChapterTemplateInputs[index] = "";
            firstChapterDetectedRhymeKeys[index] = "";
        }
        firstChapterLyricTemplates = null;
    }

    private string BuildFirstChapterTemplateLine(int lineIndex)
    {
        EnsureFirstChapterLyricTemplates();
        if (lineIndex <= 0 || lineIndex >= firstChapterLyricTemplates.Length)
            return "";
        var template = firstChapterLyricTemplates[lineIndex];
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
        if (level == RhymeLevel.None || lineIndex <= 0 ||
            lineIndex >= firstChapterTemplateInputs.Length) return line;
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
        return line.Substring(0, position) + "<b><color=#FF4FAE>" +
               line.Substring(position, token.Length) + "</color></b>" +
               line.Substring(position + token.Length);
    }

    private LyricPhrase FirstChapterScoredPhrase(int lineIndex)
    {
        if (lineIndex == 0) return FirstChapterSelectedPhrase(0);
        var input = lineIndex >= 0 && lineIndex < firstChapterTemplateInputs.Length
            ? (firstChapterTemplateInputs[lineIndex] ?? "").Trim() : "";
        if (string.IsNullOrWhiteSpace(input)) return null;
        var lower = input.ToLowerInvariant();
        var strange = lower.Contains("冰箱") || lower.Contains("泡面") ||
                      lower.Contains("马桶") || lower.Contains("烤面包") ||
                      lower.Contains("refrigerator") ||
                      lower.Contains("toaster") || lower.Contains("ramen") ||
                      lower.Contains("toilet");
        var rawLine = BuildFirstChapterTemplateLine(lineIndex);
        return new LyricPhrase
        {
            id = "player_fill_" + lineIndex + "_" + input,
            text = rawLine,
            english = UsesEnglishContent() ? rawLine : "",
            chinese = UsesEnglishContent() ? "" : rawLine,
            type = lineIndex == 3 ? "full_line" : "ending_word",
            theme = "still_alive",
            mood = "defiant",
            tag = strange ? "WEIRD" : "PLAYER",
            flavor = strange ? "ABSURD" : "NORMAL",
            themeMatch = !strange,
            syllables = ContainsCjk(rawLine)
                ? rawLine.Replace(" ", "").Length
                : EstimateEnglishSyllables(rawLine),
            rhyme = input,
            familyId = "player_fill_" + lineIndex,
            motifId = strange ? "weird" : "still_alive",
            storyScore = strange ? 58 : 82,
            emotionScore = strange ? 72 : 78,
            weirdScore = strange ? 88 : 18,
            viralScore = strange ? 92 : 48
        };
    }

    private bool FirstChapterHasWeirdInput()
    {
        for (var index = 1; index < firstChapterTemplateInputs.Length; index++)
        {
            var lower = (firstChapterTemplateInputs[index] ?? "")
                .ToLowerInvariant();
            if (lower.Contains("冰箱") || lower.Contains("泡面") ||
                lower.Contains("马桶") || lower.Contains("烤面包") ||
                lower.Contains("refrigerator") || lower.Contains("toaster") ||
                lower.Contains("ramen") || lower.Contains("toilet"))
                return true;
        }
        return false;
    }

    private SongThemeData BuildFirstChapterGuidedTheme()
    {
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

    private VerseData BuildFirstChapterVerse(string phase, string purpose,
        int phraseType, IList<LyricPhrase> phrases)
    {
        var verse = new VerseData
        {
            phase = phase,
            purpose = SettingsText(purpose,
                phase == "place" ? "DEFINE THE PLACE" :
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

    private void DrawFirstChapterFillStream()
    {
        var template = CurrentFirstChapterLyricTemplate();
        if (template == null) return;
        var chute = LyricPlateRect(75f, 293f, 960f, 420f);
        tutorialLyricsTextRect = TutorialContentRect(chute);
        DrawIntegratedLyricScreen(chute, beatRose);

        var previousLine = CompletedLyricLineText(lyricBuilderLineIndex - 1);
        var cleanPreviousLine = CleanRhymeText(previousLine);
        var previousEnding = ContainsCjk(cleanPreviousLine)
            ? cleanPreviousLine.Substring(Mathf.Max(0,
                cleanPreviousLine.Length - 2))
            : CleanEnglishLastWord(cleanPreviousLine);
        var targetRhymeKey = FirstChapterExpectedRhymeKey(
            lyricBuilderLineIndex);

        DrawPinnedLabel(new Rect(chute.x + 22f, chute.y + 12f,
                chute.width - 44f, 24f),
            SettingsText("接住上一句 // ", "CATCH THE LAST ENDING // ") +
            "LINE " + (lyricBuilderLineIndex + 1).ToString("00"),
            BuilderStyle(12, TextAnchor.MiddleLeft, false), beatIce);

        var previousRect = new Rect(chute.x + 22f, chute.y + 45f,
            chute.width - 220f, 66f);
        DrawIntegratedLyricScreen(previousRect, beatRose);
        DrawPinnedLabel(new Rect(previousRect.x + 12f, previousRect.y + 5f,
                90f, 17f), SettingsText("上一句", "LAST LINE"),
            BuilderStyle(8, TextAnchor.MiddleLeft, false), beatRose);
        var previousDisplay = previousLine;
        var endingPosition = string.IsNullOrEmpty(previousEnding) ? -1 :
            previousDisplay.LastIndexOf(previousEnding,
                System.StringComparison.OrdinalIgnoreCase);
        if (endingPosition >= 0)
            previousDisplay = previousDisplay.Substring(0, endingPosition) +
                "<b><color=#FF4FAE>" + previousDisplay.Substring(
                    endingPosition, previousEnding.Length) + "</color></b>" +
                previousDisplay.Substring(endingPosition + previousEnding.Length);
        var previousStyle = BuilderFittedStyle(previousDisplay,
            previousRect.width - 28f, 34f);
        previousStyle.richText = true;
        previousStyle.alignment = TextAnchor.MiddleCenter;
        DrawPinnedLabel(new Rect(previousRect.x + 12f, previousRect.y + 24f,
                previousRect.width - 24f, 35f), previousDisplay,
            previousStyle, new Color(.84f, .78f, .86f));

        var endingChip = new Rect(previousRect.xMax + 12f, previousRect.y + 7f,
            164f, 52f);
        DrawIntegratedLyricScreen(endingChip, beatRose);
        DrawPinnedLabel(endingChip,
            SettingsText("结尾  ", "ENDING  ") + previousEnding +
            (string.IsNullOrWhiteSpace(targetRhymeKey)
                ? "" : " · " + targetRhymeKey.ToUpperInvariant()),
            BuilderFittedStyle(previousEnding + targetRhymeKey,
                endingChip.width - 12f, endingChip.height - 10f), beatRose);

        var templateRect = new Rect(chute.x + 28f, chute.y + 126f,
            chute.width - 56f, 36f);
        DrawPinnedLabel(templateRect,
            template.blankType != "full_line"
                ? template.sentenceStart + SettingsText(" ______", "  ______")
                : SettingsText("最后一句，用你自己的话收尾。",
                    "LAST LINE—END IT IN YOUR OWN WORDS."),
            BuilderStyle(template.blankType == "full_line" ? 12 : 15,
                TextAnchor.MiddleLeft, true), new Color(.94f, .42f, .68f));

        var inputRect = new Rect(chute.x + 28f, chute.y + 166f,
            chute.width - 280f, template.blankType == "full_line" ? 88f : 76f);
        DrawIntegratedLyricScreen(inputRect, beatIce);
        var inputStyle = BuilderStyle(template.blankType == "full_line" ? 14 : 18,
            template.blankType == "full_line"
                ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, true);
        inputStyle.normal.background = null;
        inputStyle.focused.background = null;
        inputStyle.active.background = null;
        inputStyle.normal.textColor = new Color(.90f, .84f, .91f);
        inputStyle.focused.textColor = Color.white;
        inputStyle.padding = new RectOffset(18, 18, 12, 10);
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
        }

        var typedKey = FirstChapterInputRhymeKey(lyricBuilderLineIndex);
        var liveHit = !string.IsNullOrWhiteSpace(targetRhymeKey) &&
                      string.Equals(typedKey, targetRhymeKey,
                          System.StringComparison.OrdinalIgnoreCase);
        var typedValue = (firstChapterTemplateInputs[lyricBuilderLineIndex] ??
                          "").Trim();
        var typedEnding = ContainsCjk(typedValue)
            ? typedValue.Substring(Mathf.Max(0, typedValue.Length - 2))
            : CleanEnglishLastWord(typedValue);
        var signalX = previousRect.x + previousRect.width * .53f;
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .78f);
        GUI.DrawTexture(new Rect(signalX, previousRect.yMax - 2f, 2f, 19f),
            whiteTexture);
        GUI.DrawTexture(new Rect(signalX, previousRect.yMax + 15f,
            inputRect.x + inputRect.width * .56f - signalX, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(inputRect.x + inputRect.width * .56f,
            previousRect.yMax + 15f, 2f,
            inputRect.y - previousRect.yMax - 13f), whiteTexture);

        var liveStatus = new Rect(inputRect.xMax + 12f, inputRect.y,
            chute.xMax - inputRect.xMax - 40f, inputRect.height);
        DrawIntegratedLyricScreen(liveStatus, liveHit ? beatIce : beatRose);
        DrawPinnedLabel(new Rect(liveStatus.x + 8f, liveStatus.y + 6f,
                liveStatus.width - 16f, 24f),
            liveHit ? "RHYME +5" : SettingsText("等待尾音", "WAITING"),
            BuilderStyle(12, TextAnchor.MiddleCenter, false),
            liveHit ? beatIce : new Color(.48f, .33f, .46f));
        DrawPinnedLabel(new Rect(liveStatus.x + 8f, liveStatus.y + 31f,
                liveStatus.width - 16f, liveStatus.height - 36f),
            liveHit ? SettingsText("尾音接上", "ENDING CONNECTS") :
                SettingsText("写下你的结尾", "WRITE YOUR ENDING"),
            BuilderStyle(8, TextAnchor.MiddleCenter, true),
            liveHit ? acid : new Color(.48f, .40f, .49f));

        var compareRect = new Rect(chute.x + 60f, chute.y + 272f,
            chute.width - 120f, 60f);
        DrawIntegratedLyricScreen(compareRect, liveHit ? beatRose : beatLavender);
        var comparison = string.IsNullOrWhiteSpace(typedEnding)
            ? previousEnding + "   ↔   —"
            : previousEnding + "   ↔   " + typedEnding;
        DrawPinnedLabel(new Rect(compareRect.x + 12f, compareRect.y + 5f,
                compareRect.width - 24f, 27f), comparison,
            BuilderStyle(13, TextAnchor.MiddleCenter, false),
            liveHit ? beatRose : beatLavender);
        DrawPinnedLabel(new Rect(compareRect.x + 12f, compareRect.y + 31f,
                compareRect.width - 24f, 22f),
            liveHit ? SettingsText("尾音接上 // 确认后计分",
                    "ENDING CONNECTS // CONFIRM TO SCORE")
                : SettingsText("没有固定答案，只比较上一句结尾",
                    "NO FIXED TARGET—ONLY THE LAST LINE"),
            BuilderStyle(8, TextAnchor.MiddleCenter, false),
            liveHit ? acid : new Color(.52f, .44f, .54f));

        DrawPinnedLabel(new Rect(chute.x + 70f, chute.y + 347f,
                chute.width - 140f, 36f),
            SettingsText("写你想到的。押不上也能继续，主题和表达仍然更重要。",
                "WRITE YOUR WORDS. A MISS CAN CONTINUE—MEANING STILL MATTERS MORE."),
            BuilderStyle(8, TextAnchor.MiddleCenter, true),
            new Color(.55f, .46f, .57f));

        ClearLyricRhymePopupAnchor();
        GUI.BeginGroup(chute);
        DrawLyricRhymeBonusPopup(new Rect(0f, 0f,
            chute.width, chute.height));
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    private void DrawFirstChapterCurrentLine()
    {
        GUI.color = beatRose;
        GUI.Label(LyricPlateRect(1090f, 270f, 300f, 35f),
            SettingsText("歌词预览 // 四句", "VERSE PREVIEW // 4 LINES"),
            BuilderStyle(14, TextAnchor.MiddleLeft, false));
        DrawLyricRhymeChainBadge(LyricPlateRect(1384f, 270f, 190f, 31f));

        var panel = LyricPlateRect(1070f, 303f, 515f, 410f);
        DrawIntegratedLyricScreen(panel, beatRose);
        var routeX = panel.xMax - 21f;
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .52f);
        GUI.DrawTexture(new Rect(routeX, panel.y + 34f, 2f,
            panel.height - 67f), whiteTexture);
        var rowHeight = 91f;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length;
             lineIndex++)
        {
            var row = new Rect(panel.x + 12f,
                panel.y + 12f + lineIndex * 97f,
                panel.width - 24f, rowHeight);
            var confirmed = lyricBuilderLines[lineIndex].confirmed;
            var active = lineIndex == lyricBuilderLineIndex && !confirmed;
            var level = confirmed
                ? AdjacentRhymeLevelForLine(lineIndex) : RhymeLevel.None;
            var accent = level != RhymeLevel.None
                ? beatRose : active ? beatIce
                    : new Color(.32f, .45f, .50f);
            DrawIntegratedLyricScreen(row, accent);
            GUI.color = new Color(accent.r, accent.g, accent.b,
                confirmed || active ? .92f : .30f);
            GUI.DrawTexture(new Rect(row.x + 4f, row.y + 5f,
                4f, row.height - 10f), whiteTexture);
            DrawPinnedLabel(new Rect(row.x + 14f, row.y + 7f,
                    46f, row.height - 14f),
                (lineIndex + 1).ToString("00"),
                BuilderStyle(13, TextAnchor.MiddleCenter, false), accent);

            string text;
            if (confirmed)
            {
                text = CompletedLyricLineText(lineIndex);
                if (level != RhymeLevel.None)
                    text = HighlightFirstChapterTemplateInput(
                        lineIndex, text, level);
            }
            else if (active)
                text = SettingsText("选择一句……", "CHOOSE A LINE...");
            else
                text = "—";
            var textStyle = BuilderFittedStyle(text,
                row.width - 90f, row.height - 20f);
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
