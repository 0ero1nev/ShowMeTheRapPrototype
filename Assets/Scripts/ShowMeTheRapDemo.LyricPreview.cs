using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private RhymeLevel lyricLastRhymeLevel;
    private int lyricLastRhymeSourceLine = -1;
    private int lyricLastRhymePhraseType = -1;
    private int lyricLastRhymeSourcePhraseType = -1;
    private float lyricRhymeFlashUntil;
    private const int LyricRhymeHitBonus = 5;
    private const int LyricRhymeMaxBonus = 20;
    private readonly RhymeLevel[] lyricAdjacentRhymeLevels =
        new RhymeLevel[4];
    private int lyricRhymeBonusScore;
    private int lyricRhymeChain;
    private float lyricRhymeBonusPopupUntil;
    private Vector2 lyricRhymePopupAnchor;
    private bool lyricRhymePopupAnchorValid;
    private bool lyricRhymeBonusReviewSfxPlayed;
    private float lyricRhymeBonusReviewStartedAt = -1f;
    private string lyricRhymePopupText = "RHYME +5";

    private void DrawCompletedLyricReview()
    {
        if (!lyricRhymeBonusReviewSfxPlayed && lyricRhymeBonusScore > 0 &&
            Event.current.type == EventType.Repaint)
        {
            lyricRhymeBonusReviewSfxPlayed = true;
            lyricRhymeBonusReviewStartedAt = Time.unscaledTime;
            PlayLyricRhymeBonusSfx();
        }
        if (UsesStudioConsoleLyricLayout())
        {
            DrawCompletedStudioLyricReview();
            DrawFirstChapterCurrentLine();
            return;
        }

        var previewPanel = LyricPlateRect(75f, 266f, 1510f, 507f);
        DrawIntegratedLyricScreen(previewPanel, beatIce);

        DrawPinnedLabel(new Rect(previewPanel.x + 18f, previewPanel.y + 10f,
                previewPanel.width - 240f, 26f),
            SettingsText("歌词预览 // 完整 VERSE",
                "LYRICS PREVIEW // COMPLETE VERSE"),
            BuilderStyle(13, TextAnchor.MiddleLeft, false), beatIce);
        DrawPinnedLabel(new Rect(previewPanel.xMax - 210f,
                previewPanel.y + 10f, 190f, 26f),
            "RHYME BONUS  +" + lyricRhymeBonusScore,
            BuilderStyle(10, TextAnchor.MiddleRight, false),
            lyricRhymeBonusScore > 0 ? beatIce : new Color(.40f, .48f, .52f));
        DrawLyricRhymeChainBadge(new Rect(previewPanel.xMax - 410f,
            previewPanel.y + 8f, 180f, 30f));

        var rowTop = previewPanel.y + 48f;
        var rowHeight = (previewPanel.height - 62f) / 4f;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length; lineIndex++)
        {
            var row = new Rect(previewPanel.x + 16f,
                rowTop + lineIndex * rowHeight,
                previewPanel.width - 32f, rowHeight - 9f);
            var level = AdjacentRhymeLevelForLine(lineIndex);
            var accent = RhymeLevelColor(level);
            DrawIntegratedLyricScreen(row,
                level == RhymeLevel.None ? beatIce : accent);
            GUI.color = new Color(accent.r, accent.g, accent.b,
                level == RhymeLevel.None ? .28f : .92f);
            GUI.DrawTexture(new Rect(row.x + 4f, row.y + 5f, 4f,
                row.height - 10f), whiteTexture);

            DrawPinnedLabel(new Rect(row.x + 14f, row.y + 7f, 42f,
                    row.height - 14f),
                (lineIndex + 1).ToString("00"),
                BuilderStyle(13, TextAnchor.MiddleCenter, false),
                level == RhymeLevel.None
                    ? new Color(.48f, .72f, .76f) : accent);

            var line = CompletedLyricLineText(lineIndex);
            var highlighted = level == RhymeLevel.None
                ? line : UsesFirstChapterGuidedLyrics()
                    ? HighlightFirstChapterTemplateInput(lineIndex, line, level)
                    : HighlightLyricRhyme(line, line, level);
            var lineStyle = BuilderFittedStyle(highlighted,
                row.width - 92f, row.height - 18f);
            lineStyle.alignment = TextAnchor.MiddleLeft;
            lineStyle.richText = true;
            DrawPinnedLabel(new Rect(row.x + 64f, row.y + 7f,
                    row.width - 82f, row.height - 14f),
                highlighted, lineStyle, new Color(.84f, .95f, .96f));
        }
        DrawCompletedLyricRhymePopup(new Rect(previewPanel.center.x - 76f,
            previewPanel.y + 43f, 152f, 32f));
        GUI.color = Color.white;
    }

    private void DrawCompletedStudioLyricReview()
    {
        var reviewTitleStyle = BuilderStyle(11,
            TextAnchor.MiddleLeft, false);
        reviewTitleStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(LyricPlateRect(75f, 268f, 840f, 22f),
            SettingsText("歌词完成 // 准备进棚", "VERSE READY // TAKE IT TO THE MIC"),
            reviewTitleStyle, acid);

        var readyScreen = LyricPlateRect(120f, 292f, 760f, 66f);
        DrawIntegratedLyricScreen(readyScreen, acid);
        var readyHeadingStyle = BuilderStyle(11,
            TextAnchor.MiddleLeft, false);
        readyHeadingStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(readyScreen.x + 18f, readyScreen.y + 8f,
                readyScreen.width - 36f, 24f),
            SettingsText("四句已经锁定", "ALL FOUR LINES LOCKED"),
            readyHeadingStyle, acid);
        var readyBodyStyle = BuilderStyle(12,
            TextAnchor.MiddleLeft, true);
        readyBodyStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(readyScreen.x + 18f, readyScreen.y + 31f,
                readyScreen.width - 36f, readyScreen.height - 39f),
            SettingsText("韵脚已在右侧标亮。准备好就进入录音。",
                "RHYME ENDINGS ARE LIT ON THE RIGHT. RECORD WHEN READY."),
            readyBodyStyle,
            new Color(.84f, .88f, .90f));

        var scorePanel = LyricPlateRect(100f, 395f, 785f, 300f);
        DrawIntegratedLyricScreen(scorePanel,
            lyricRhymeBonusScore > 0 ? lyricConsolePurple : beatLavender);
        var scoreHeadingStyle = BuilderStyle(10,
            TextAnchor.MiddleLeft, false);
        scoreHeadingStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawPinnedLabel(new Rect(scorePanel.x + 22f, scorePanel.y + 12f,
                scorePanel.width - 44f, 24f),
            SettingsText("本段押韵记录", "VERSE RHYME RECORD"),
            scoreHeadingStyle, lyricConsolePurpleBright);
        DrawStudioRhymeBonusAnimation(new Rect(scorePanel.x + 22f,
            scorePanel.y + 39f, scorePanel.width - 44f, 56f));
        DrawPinnedLabel(new Rect(scorePanel.x + 22f, scorePanel.y + 101f,
                scorePanel.width - 44f, 43f),
            SettingsText("主题和表达仍然占主要评分；押韵只提供轻微加成。",
                "THEME AND EXPRESSION STILL LEAD THE SCORE. RHYME IS A LIGHT BONUS."),
            BuilderStyle(9, TextAnchor.MiddleCenter, true),
            new Color(.62f, .55f, .66f));

        // These two readouts sit inside the small rose/cyan wells baked into
        // LyricStudioConsoleFullPageV7. The previous coordinates came from an
        // older plate: they were 90px too wide and about 30px too low, so the
        // runtime frames covered the metal dividers instead of the button faces.
        var hitWell = LyricPlateRect(125f, 704f, 278f, 46f);
        DrawIntegratedLyricScreen(hitWell, lyricConsolePurple);
        DrawPinnedLabel(hitWell,
            SettingsText("句尾押韵 ", "END RHYMES ") +
            LyricRhymeHitCount() + " / 4",
            BuilderStyle(10, TextAnchor.MiddleCenter, false),
            lyricConsolePurpleBright);
        var noteWell = LyricPlateRect(468f, 704f, 278f, 46f);
        DrawIntegratedLyricScreen(noteWell, beatIce);
        DrawPinnedLabel(noteWell,
            SettingsText("只比较每句最后一个词的尾音",
                "ONLY THE FINAL WORD OF EACH LINE IS SCORED"),
            BuilderStyle(9, TextAnchor.MiddleCenter, true), beatIce);
        GUI.color = Color.white;
    }

    private void DrawStudioRhymeBonusAnimation(Rect rewardRect)
    {
        var hasBonus = lyricRhymeBonusScore > 0;
        var elapsed = lyricRhymeBonusReviewStartedAt >= 0f
            ? Mathf.Max(0f, Time.unscaledTime - lyricRhymeBonusReviewStartedAt)
            : 1f;
        var animating = hasBonus && elapsed < .56f;
        var center = rewardRect.center;

        if (animating && elapsed < .07f)
        {
            var dim = 1f - Mathf.InverseLerp(0f, .07f, elapsed);
            GUI.color = new Color(0f, 0f, 0f, .40f * dim);
            GUI.DrawTexture(new Rect(rewardRect.x - 12f, rewardRect.y - 8f,
                rewardRect.width + 24f, rewardRect.height + 16f), whiteTexture);
        }

        if (animating)
        {
            DrawStudioRhymeBonusShockwaves(rewardRect, elapsed);
            DrawStudioRhymeBonusParticles(center, elapsed);
        }

        var scale = 1f;
        if (animating && elapsed < .07f)
            scale = .70f;
        else if (animating && elapsed < .16f)
            scale = Mathf.Lerp(1.25f, 1.11f,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(.07f, .16f, elapsed)));
        else if (animating && elapsed < .48f)
            scale = Mathf.Lerp(1.11f, 1f,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(.16f, .48f, elapsed)));

        var labelStyle = BuilderStyle(22, TextAnchor.MiddleCenter, false);
        labelStyle.padding = new RectOffset(0, 0, 0, 0);
        var bonusStyle = new GUIStyle(labelStyle)
        {
            fontSize = Mathf.Max(15, Mathf.RoundToInt(22f * scale)),
            fontStyle = FontStyle.Bold
        };
        const string label = "RHYME BONUS";
        var bonus = "+" + lyricRhymeBonusScore;
        var labelWidth = labelStyle.CalcSize(new GUIContent(label)).x;
        var bonusWidth = bonusStyle.CalcSize(new GUIContent(bonus)).x;
        var gap = 13f;
        var totalWidth = labelWidth + gap + bonusWidth;
        var startX = center.x - totalWidth * .5f;
        var labelRect = new Rect(startX, rewardRect.y, labelWidth,
            rewardRect.height);
        var bonusRect = new Rect(startX + labelWidth + gap,
            rewardRect.y, bonusWidth, rewardRect.height);

        var flash = animating
            ? 1f - Mathf.InverseLerp(.07f, .31f, elapsed) : 0f;
        var labelAlpha = animating && elapsed < .07f ? .36f : 1f;

        // At the second bell, briefly split cyan and magenta ghosts around the
        // number before the glyphs lock back onto the normal pixel grid.
        if (animating && elapsed >= .13f && elapsed <= .29f)
        {
            var ghostAlpha = Mathf.Sin(Mathf.InverseLerp(.13f, .29f,
                elapsed) * Mathf.PI) * .46f;
            var roseGhost = new Rect(bonusRect.x + 3f, bonusRect.y,
                bonusRect.width, bonusRect.height);
            var iceGhost = new Rect(bonusRect.x - 3f, bonusRect.y,
                bonusRect.width, bonusRect.height);
            DrawPinnedLabel(roseGhost, bonus, bonusStyle,
                new Color(beatRose.r, beatRose.g, beatRose.b, ghostAlpha));
            DrawPinnedLabel(iceGhost, bonus, bonusStyle,
                new Color(beatIce.r, beatIce.g, beatIce.b, ghostAlpha));
        }

        DrawPinnedLabel(new Rect(labelRect.x + 1f, labelRect.y + 2f,
                labelRect.width, labelRect.height), label, labelStyle,
            new Color(0f, 0f, 0f, .90f));
        DrawPinnedLabel(labelRect, label, labelStyle,
            hasBonus
                ? new Color(beatIce.r, beatIce.g, beatIce.b, labelAlpha)
                : new Color(.48f, .42f, .50f));
        DrawPinnedLabel(new Rect(bonusRect.x + 1f, bonusRect.y + 2f,
                bonusRect.width, bonusRect.height), bonus, bonusStyle,
            new Color(0f, 0f, 0f, .92f));
        DrawPinnedLabel(bonusRect, bonus, bonusStyle,
            hasBonus
                ? Color.Lerp(beatIce, Color.white, Mathf.Clamp01(flash))
                : new Color(.48f, .42f, .50f));
        GUI.color = Color.white;
    }

    private void DrawStudioRhymeBonusShockwaves(Rect rewardRect, float elapsed)
    {
        var center = rewardRect.center;
        var firstProgress = Mathf.InverseLerp(.07f, .29f, elapsed);
        if (firstProgress > 0f && firstProgress < 1f)
        {
            var fade = 1f - firstProgress;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                fade * .92f);
            GUI.DrawTexture(new Rect(center.x - 1f,
                center.y - 20f - firstProgress * 12f, 2f,
                40f + firstProgress * 24f), whiteTexture);
            GUI.DrawTexture(new Rect(center.x - 72f - firstProgress * 58f,
                center.y - 1f, 144f + firstProgress * 116f, 2f),
                whiteTexture);
        }

        var secondProgress = Mathf.InverseLerp(.15f, .43f, elapsed);
        if (secondProgress > 0f && secondProgress < 1f)
        {
            var eased = Mathf.SmoothStep(0f, 1f, secondProgress);
            var width = Mathf.Lerp(180f, rewardRect.width * .80f, eased);
            var height = Mathf.Lerp(30f, rewardRect.height + 16f, eased);
            var wave = new Rect(center.x - width * .5f,
                center.y - height * .5f, width, height);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
                (1f - secondProgress) * .88f);
            DrawOutline(wave, secondProgress < .38f ? 3f : 2f);

            var innerProgress = Mathf.Clamp01(secondProgress + .18f);
            var innerWidth = Mathf.Lerp(145f, rewardRect.width * .70f,
                innerProgress);
            var innerHeight = Mathf.Lerp(24f, rewardRect.height + 7f,
                innerProgress);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                (1f - secondProgress) * .76f);
            DrawOutline(new Rect(center.x - innerWidth * .5f,
                center.y - innerHeight * .5f, innerWidth, innerHeight), 1f);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioRhymeBonusParticles(Vector2 center, float elapsed)
    {
        var travel = Mathf.InverseLerp(.07f, .53f, elapsed);
        if (travel <= 0f || travel >= 1f) return;
        var fade = 1f - travel;
        for (var index = 0; index < 12; index++)
        {
            var angle = index * 2.3999632f + .28f;
            var speed = 38f + index % 4 * 13f;
            var distance = 9f + speed * travel;
            var x = center.x + Mathf.Cos(angle) * distance * 2.25f;
            var y = center.y + Mathf.Sin(angle) * distance * .52f +
                    travel * travel * 16f;
            var size = index % 3 == 0 ? 4f : 2f;
            var color = index % 3 == 0 ? beatRose : beatIce;
            GUI.color = new Color(color.r, color.g, color.b,
                fade * (index % 2 == 0 ? .88f : .62f));
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y),
                size, size), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawCompletedRhymePanel(Rect panel)
    {
        DrawPinnedLabel(new Rect(panel.x + 18f, panel.y + 10f,
                panel.width - 36f, 26f),
            SettingsText("押韵关系 // RHYME MAP", "RHYME MAP // END SOUNDS"),
            BuilderStyle(13, TextAnchor.MiddleLeft, false), beatRose);

        var scorePanel = new Rect(panel.x + 16f, panel.y + 44f,
            panel.width - 32f, 72f);
        DrawIntegratedLyricScreen(scorePanel, beatIce);
        var score = lyricBuilderAnalysis != null
            ? lyricBuilderAnalysis.rhymeScore : 0f;
        DrawPinnedLabel(new Rect(scorePanel.x + 12f, scorePanel.y + 7f,
                scorePanel.width - 24f, 20f),
            SettingsText("押韵命中", "RHYME HITS") +
            $"  {Mathf.RoundToInt(score):00}%",
            BuilderStyle(10, TextAnchor.MiddleLeft, false), beatIce);
        var scoreTrack = new Rect(scorePanel.x + 12f, scorePanel.y + 39f,
            scorePanel.width - 24f, 12f);
        GUI.color = new Color(.02f, .04f, .06f, .96f);
        GUI.DrawTexture(scoreTrack, whiteTexture);
        GUI.color = RhymeScoreColor(score);
        GUI.DrawTexture(new Rect(scoreTrack.x, scoreTrack.y,
            scoreTrack.width * Mathf.Clamp01(score / 100f), scoreTrack.height),
            whiteTexture);

        DrawPinnedLabel(new Rect(panel.x + 18f, panel.y + 127f,
                panel.width - 36f, 22f),
            SettingsText("已发现的连接", "DETECTED CONNECTIONS"),
            BuilderStyle(9, TextAnchor.MiddleLeft, false), beatLavender);
        var pairY = panel.y + 153f;
        var pairCount = 0;
        for (var left = 0;
             left < lyricBuilderLines.Length && pairCount < 4; left++)
        for (var right = left + 1;
             right < lyricBuilderLines.Length && pairCount < 4; right++)
        {
            var level = AnalyzeLyricRhyme(CompletedLyricLineText(left),
                CompletedLyricLineText(right));
            if (level == RhymeLevel.None) continue;
            var pair = new Rect(panel.x + 16f, pairY + pairCount * 31f,
                panel.width - 32f, 27f);
            var color = RhymeLevelColor(level);
            GUI.color = new Color(color.r, color.g, color.b, .10f);
            GUI.DrawTexture(pair, whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(pair.x, pair.y, 3f, pair.height),
                whiteTexture);
            DrawPinnedLabel(new Rect(pair.x + 12f, pair.y,
                    pair.width * .55f, pair.height),
                $"LINE {left + 1:00}   ↔   LINE {right + 1:00}",
                BuilderStyle(9, TextAnchor.MiddleLeft, false), color);
            DrawPinnedLabel(new Rect(pair.x + pair.width * .56f, pair.y,
                    pair.width * .40f, pair.height),
                RhymeLevelLabel(level),
                BuilderStyle(9, TextAnchor.MiddleRight, false), color);
            pairCount++;
        }
        if (pairCount == 0)
            DrawPinnedLabel(new Rect(panel.x + 18f, pairY,
                    panel.width - 36f, 54f),
                SettingsText("目前没有明显尾韵。录音时可以用 Flow 把四句黏在一起。",
                    "NO CLEAR END RHYME YET. USE FLOW TO GLUE THE FOUR LINES TOGETHER."),
                BuilderStyle(9, TextAnchor.MiddleLeft, true),
                new Color(.56f, .60f, .68f));

        var legendY = pairY + Mathf.Max(58f, pairCount * 31f + 14f);
        DrawPinnedLabel(new Rect(panel.x + 18f, legendY,
                panel.width - 36f, 22f),
            SettingsText("颜色：", "COLORS: ") +
            SettingsText("粉 = 完美   青 = 不错   紫 = 微弱",
                "PINK = PERFECT   CYAN = GOOD   PURPLE = WEAK"),
            BuilderStyle(8, TextAnchor.MiddleLeft, false),
            new Color(.68f, .68f, .76f));

        var bossPanel = new Rect(panel.x + 16f, panel.yMax - 118f,
            panel.width - 32f, 100f);
        DrawIntegratedLyricScreen(bossPanel, beatLavender);
        DrawPinnedLabel(new Rect(bossPanel.x + 12f, bossPanel.y + 6f,
                bossPanel.width - 24f, 18f),
            SettingsText("老板 // 录音提示", "BOSS // RECORDING NOTE"),
            BuilderStyle(8, TextAnchor.MiddleLeft, false), beatLavender);
        var note = lyricBuilderAnalysis != null &&
                   lyricBuilderAnalysis.rhymeScore >= 70f
            ? SettingsText("韵脚已经接上了。录的时候把相同尾音落在同一拍。",
                "THE RHYMES CONNECT. LAND MATCHING ENDINGS ON THE SAME POCKET.")
            : SettingsText("韵脚比较松。录的时候保持重音位置一致，歌词仍然能站住。",
                "THE RHYMES ARE LOOSE. KEEP THE ACCENTS CONSISTENT WHEN YOU RECORD.");
        DrawPinnedLabel(new Rect(bossPanel.x + 12f, bossPanel.y + 27f,
                bossPanel.width - 24f, bossPanel.height - 34f),
            note, BuilderStyle(9, TextAnchor.MiddleLeft, true),
            new Color(.80f, .88f, .94f));
        GUI.color = Color.white;
    }

    private string CompletedLyricLineText(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= lyricBuilderLines.Length) return "";
        var selection = lyricBuilderLines[lineIndex];
        if (lyricBuilderPolished &&
            !string.IsNullOrWhiteSpace(selection.polishedLine))
            return selection.polishedLine.Trim();
        if (!string.IsNullOrWhiteSpace(selection.rawLine))
            return selection.rawLine.Trim();
        return BuildRawLyricLine(lineIndex).Trim();
    }

    private void ResetLyricRhymeProgress()
    {
        for (var index = 0; index < lyricAdjacentRhymeLevels.Length; index++)
            lyricAdjacentRhymeLevels[index] = RhymeLevel.None;
        lyricRhymeBonusScore = 0;
        lyricRhymeChain = 0;
        lyricRhymeBonusPopupUntil = 0f;
        lyricRhymePopupAnchor = Vector2.zero;
        lyricRhymePopupAnchorValid = false;
        lyricRhymeBonusReviewSfxPlayed = false;
        lyricRhymeBonusReviewStartedAt = -1f;
        lyricRhymePopupText = "RHYME +5";
        ResetCurrentRhymeDiscovery();
    }

    private int LyricRhymeHitCount()
    {
        var hits = 0;
        // Score the same endings that the completed preview highlights. A
        // first rhyme pair therefore contains two successful endings (+10),
        // while every additional ending that continues the chain adds +5.
        for (var lineIndex = 0; lineIndex < lyricAdjacentRhymeLevels.Length;
             lineIndex++)
        {
            if (AdjacentRhymeLevelForLine(lineIndex) >= RhymeLevel.Good)
                hits++;
        }
        return hits;
    }

    private void RefreshLyricRhymeBonusScore()
    {
        lyricRhymeBonusScore = Mathf.Min(LyricRhymeMaxBonus,
            LyricRhymeHitCount() * LyricRhymeHitBonus);
    }

    private void RebuildLyricRhymeProgress()
    {
        for (var index = 0; index < lyricAdjacentRhymeLevels.Length; index++)
            lyricAdjacentRhymeLevels[index] = RhymeLevel.None;
        lyricRhymeBonusScore = 0;
        lyricRhymeChain = 0;
        if (UsesFirstChapterGuidedLyrics())
        {
            EnsureFirstChapterLyricTemplates();
            var currentChain = 0;
            for (var lineIndex = 1; lineIndex < lyricBuilderLines.Length;
                 lineIndex++)
            {
                if (!lyricBuilderLines[lineIndex - 1].confirmed ||
                    !lyricBuilderLines[lineIndex].confirmed)
                {
                    currentChain = 0;
                    continue;
                }
                var detected = FirstChapterInputRhymeKey(lineIndex);
                firstChapterDetectedRhymeKeys[lineIndex] = detected;
                var expected = FirstChapterExpectedRhymeKey(lineIndex);
                if (string.IsNullOrEmpty(expected) ||
                    !FirstChapterRhymeKeysMatch(detected, expected))
                {
                    currentChain = 0;
                    continue;
                }
                lyricAdjacentRhymeLevels[lineIndex] = RhymeLevel.Good;
                currentChain++;
                lyricRhymeChain = Mathf.Max(lyricRhymeChain, currentChain);
            }
            RefreshLyricRhymeBonusScore();
            return;
        }
        var currentAdjacentChain = 0;
        for (var lineIndex = 1; lineIndex < lyricBuilderLines.Length;
             lineIndex++)
        {
            if (!lyricBuilderLines[lineIndex - 1].confirmed ||
                !lyricBuilderLines[lineIndex].confirmed)
            {
                currentAdjacentChain = 0;
                continue;
            }
            var level = AnalyzeLyricRhyme(
                CompletedLyricLineText(lineIndex - 1),
                CompletedLyricLineText(lineIndex));
            if (level < RhymeLevel.Good)
            {
                currentAdjacentChain = 0;
                continue;
            }
            lyricAdjacentRhymeLevels[lineIndex] = level;
            currentAdjacentChain++;
            lyricRhymeChain = Mathf.Max(lyricRhymeChain,
                currentAdjacentChain);
        }
        RefreshLyricRhymeBonusScore();
    }

    private void RegisterConfirmedLineRhyme(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= lyricBuilderLines.Length) return;

        // A revised middle line can change both its incoming and outgoing
        // rhyme links. Rebuild the full four-line graph so the result never
        // depends on stale state from the earlier draft.
        var previousBonus = lyricRhymeBonusScore;
        RebuildLyricRhymeProgress();
        var awarded = lyricRhymeBonusScore - previousBonus;
        if (awarded <= 0 ||
            AdjacentRhymeLevelForLine(lineIndex) < RhymeLevel.Good)
            return;

        lyricRhymePopupText = "RHYME +" + awarded;
        lyricRhymeBonusPopupUntil = Time.unscaledTime + .9f;
        lyricRhymeFlashUntil = Time.unscaledTime + 1.1f;
        PlayLyricRhymeHitSfx();
    }

    private RhymeLevel AdjacentRhymeLevelForLine(int lineIndex)
    {
        var level = lineIndex >= 0 && lineIndex < lyricAdjacentRhymeLevels.Length
            ? lyricAdjacentRhymeLevels[lineIndex] : RhymeLevel.None;
        // A detected link belongs to both endings. This also lets the first
        // generated line show the rhyme that the following line answered.
        if (lineIndex + 1 < lyricAdjacentRhymeLevels.Length &&
            lyricAdjacentRhymeLevels[lineIndex + 1] > level)
            level = lyricAdjacentRhymeLevels[lineIndex + 1];
        return level;
    }

    private string FirstChapterInputRhymeKey(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= firstChapterTemplateInputs.Length)
            return "";
        var input = (firstChapterTemplateInputs[lineIndex] ?? "").Trim();
        // Theme-word continuation generates a complete opening sentence. Its
        // visible final word is the rhyme source; the seed can appear earlier
        // in the sentence and may have a completely different sound.
        if (lineIndex == 0 && UsesThemeWordContinuationLyrics() &&
            lyricBuilderLines[lineIndex].confirmed)
            return FirstChapterRhymeKeyFromText(
                CompletedLyricLineText(lineIndex));
        if (UsesFreeStoryPlanLyrics())
        {
            // Lines 2–3 can contain a middle blank. Compare the
            // completed line's real ending, not the seed or the inserted word.
            if (input.Length == 0) return "";
            return FirstChapterRhymeKeyFromText(BuildFirstChapterTemplateLine(lineIndex));
        }
        // Authored jobs choose line 01 from a card, so that line deliberately
        // has no typed input. Use the confirmed card text as its rhyme source;
        // otherwise line 02 would compare against an empty target and a clear
        // pair such as “倒下 / 地下” could never earn its +5.
        if (string.IsNullOrWhiteSpace(input))
        {
            if (lineIndex != 0 || !UsesFixedTaskOpeningChoice() ||
                !lyricBuilderLines[lineIndex].confirmed)
                return "";
            input = CompletedLyricLineText(lineIndex);
        }
        return FirstChapterRhymeKeyFromText(input);
    }

    private string FirstChapterExpectedRhymeKey(int lineIndex)
    {
        if (lineIndex <= 0 || lineIndex >= lyricBuilderLines.Length) return "";
        // Only rhyme feedback compares the preceding ending; it does not
        // generate story text. Authored jobs use the confirmed
        // opening card for line 01.
        return FirstChapterInputRhymeKey(lineIndex - 1);
    }

    private string FirstChapterRhymeKeyFromText(string value)
    {
        value = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(value)) return "";
        // Live rhyme rewards compare the actual Mandarin final / English
        // pronunciation. The matching step may then accept a reviewed slant
        // or near-rhyme relation without relying on spelling alone.
        var rhymeLine = BuildRhymeLine(value);
        return rhymeLine.exactUnits.Count > 0
            ? rhymeLine.exactUnits[0].ToUpperInvariant() : "";
    }

    private static bool FirstChapterRhymeKeysMatch(string left,
        string right)
    {
        if (string.IsNullOrWhiteSpace(left) ||
            string.IsNullOrWhiteSpace(right))
            return false;
        if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase))
            return true;
        return EnglishBackVowelSlantRhymeMatch(left, right) ||
               EnglishAssonanceRhymeMatch(left, right) ||
               EnglishNearRhymeMatch(left, right) ||
               MandarinSlantRhymeMatch(left, right) ||
               CrossLanguageRhymeMatcher.KeysMatch(left, right);
    }

    private static bool EnglishAssonanceRhymeMatch(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) ||
            string.IsNullOrWhiteSpace(right) ||
            left.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase) ||
            right.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase))
            return false;
        var leftPhones = left.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var rightPhones = right.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (leftPhones.Length == 0 || rightPhones.Length == 0)
            return false;
        // EnglishRhymeMap starts each key at the final stressed vowel. In rap,
        // matching that vowel is a usable end rhyme even when the release
        // consonant differs: room/move/truth/choose are UW M/V/TH/Z.
        return EnglishVowelFamily(leftPhones[0]) != leftPhones[0] &&
               string.Equals(leftPhones[0], rightPhones[0],
                   StringComparison.OrdinalIgnoreCase);
    }

    private static bool EnglishBackVowelSlantRhymeMatch(string left,
        string right)
    {
        if (string.IsNullOrWhiteSpace(left) ||
            string.IsNullOrWhiteSpace(right) ||
            left.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase) ||
            right.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase))
            return false;
        var leftPhones = left.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var rightPhones = right.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (leftPhones.Length < 2 || leftPhones.Length != rightPhones.Length)
            return false;
        var backVowelPair = leftPhones[0] == "AA" && rightPhones[0] == "AO" ||
                            leftPhones[0] == "AO" && rightPhones[0] == "AA";
        if (!backVowelPair) return false;
        for (var index = 1; index < leftPhones.Length; index++)
            if (leftPhones[index] != rightPhones[index]) return false;
        return true;
    }

    private static bool EnglishNearRhymeMatch(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) ||
            string.IsNullOrWhiteSpace(right) ||
            left.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase) ||
            right.StartsWith("SPELL:", StringComparison.OrdinalIgnoreCase))
            return false;
        var leftPhones = left.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var rightPhones = right.Trim().ToUpperInvariant().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (leftPhones.Length == 0 || rightPhones.Length == 0 ||
            EnglishVowelFamily(leftPhones[0]) == leftPhones[0] ||
            EnglishVowelFamily(rightPhones[0]) == rightPhones[0])
            return false;
        // Adjacent vowels with a compatible release are a useful rap near
        // rhyme: cat/bet, ship/deep, luck/rock, full/fool, thought/throat.
        // Requiring the complete normalized family (vowel + final consonant)
        // keeps this narrower than unrestricted assonance.
        return string.Equals(EnglishRhymeFamily(left.Trim().ToUpperInvariant()),
            EnglishRhymeFamily(right.Trim().ToUpperInvariant()),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool MandarinSlantRhymeMatch(string left, string right)
    {
        left = left.Trim().ToUpperInvariant();
        right = right.Trim().ToUpperInvariant();
        // In this rap ruleset, a front/back nasal distinction does not break
        // a rhyme when the nucleus is otherwise the same (in/ing, an/ang,
        // ian/iang, and so on).
        if (ChineseRhymeNormalizer.Relate(left, right) ==
            PhonemeRelation.NasalEquivalent)
            return true;
        // Keep the remaining slant pairs explicitly reviewed.
        return left == "IE" && right == "IAN" ||
               left == "IAN" && right == "IE" ||
               left == "VE" && right == "VAN" ||
               left == "VAN" && right == "VE" ||
               left == "UAN" && right == "IANG" ||
               left == "IANG" && right == "UAN";
    }

    private void SetLyricRhymePopupAnchor(Vector2 localCardCenter)
    {
        lyricRhymePopupAnchor = localCardCenter;
        lyricRhymePopupAnchorValid = true;
    }

    private void ClearLyricRhymePopupAnchor()
    {
        lyricRhymePopupAnchorValid = false;
    }

    private void DrawLyricRhymeBonusPopup(Rect localArea)
    {
        if (Time.unscaledTime >= lyricRhymeBonusPopupUntil) return;
        var remaining = Mathf.Clamp01((lyricRhymeBonusPopupUntil -
                                       Time.unscaledTime) / .9f);
        var center = lyricRhymePopupAnchorValid
            ? lyricRhymePopupAnchor
            : new Vector2(localArea.width * .5f, localArea.height * .44f);
        var rise = (1f - remaining) * 38f;
        var popupWidth = Mathf.Min(272f, localArea.width - 12f);
        const float popupHeight = 68f;
        var popup = new Rect(Mathf.Clamp(center.x - popupWidth * .5f, 6f,
                localArea.width - popupWidth - 6f),
            Mathf.Clamp(center.y - 92f - rise, 6f,
                localArea.height - popupHeight - 6f), popupWidth, popupHeight);
        var alpha = Mathf.Clamp01(remaining * 1.8f);
        var pulse = .82f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 16f)) * .18f;
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            alpha * .16f * pulse);
        GUI.DrawTexture(new Rect(popup.x - 7f, popup.y - 7f,
            popup.width + 14f, popup.height + 14f), whiteTexture);
        GUI.color = new Color(.10f, .012f, .075f, alpha * .90f);
        GUI.DrawTexture(popup, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, alpha * pulse);
        GUI.DrawTexture(new Rect(popup.x, popup.y, popup.width, 3f),
            whiteTexture);
        GUI.DrawTexture(new Rect(popup.x, popup.yMax - 3f,
            popup.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.x + 8f, popup.y + 9f,
            3f, popup.height - 18f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.xMax - 11f, popup.y + 9f,
            3f, popup.height - 18f), whiteTexture);
        var popupStyle = BuilderStyle(26, TextAnchor.MiddleCenter, false);
        popupStyle.fontStyle = FontStyle.Bold;
        popupStyle.wordWrap = false;
        popupStyle.clipping = TextClipping.Clip;
        var popupContent = new GUIContent(lyricRhymePopupText ?? "");
        while (popupStyle.fontSize > 14 &&
               popupStyle.CalcSize(popupContent).x > popup.width - 32f)
            popupStyle.fontSize--;
        DrawPinnedLabel(new Rect(popup.x + 14f, popup.y + 5f,
                popup.width - 28f, popup.height - 10f), lyricRhymePopupText,
            popupStyle,
            new Color(beatIce.r, beatIce.g, beatIce.b, alpha));
        GUI.color = Color.white;
    }

    private void DrawLyricRhymeChainBadge(Rect rect)
    {
        if (lyricRhymeChain < 2) return;
        var pulse = Time.unscaledTime < lyricRhymeFlashUntil
            ? .82f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 12f)) * .18f
            : .88f;
        var hot = lyricRhymeChain >= 3
            ? new Color(1f, .27f, .70f) : new Color(.92f, .34f, .72f);
        GUI.color = new Color(.10f, .012f, .075f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(hot.r, hot.g, hot.b, pulse);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f,
            rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 8f,
            4f, rect.height - 16f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 15f, rect.y + 5f,
            4f, rect.height - 10f), whiteTexture);
        DrawPinnedLabel(rect,
            "RHYME CHAIN ×" + lyricRhymeChain,
            BuilderStyle(9, TextAnchor.MiddleCenter, false), hot);
        GUI.color = Color.white;
    }

    private void DrawCompletedLyricRhymePopup(Rect rect)
    {
        if (Time.unscaledTime >= lyricRhymeBonusPopupUntil) return;
        var remaining = Mathf.Clamp01((lyricRhymeBonusPopupUntil -
                                       Time.unscaledTime) / .9f);
        var alpha = Mathf.Clamp01(remaining * 1.8f);
        GUI.color = new Color(.02f, .12f, .15f, alpha * .88f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, alpha);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f,
            rect.width, 2f), whiteTexture);
        DrawPinnedLabel(rect, lyricRhymePopupText,
            BuilderFittedStyle(lyricRhymePopupText, rect.width - 8f,
                rect.height - 4f),
            new Color(beatIce.r, beatIce.g, beatIce.b, alpha));
        GUI.color = Color.white;
    }

    private void DrawPreviousLyricRhymeChip(Rect rect)
    {
        var previousLine = lyricBuilderLineIndex - 1;
        if (previousLine < 0 ||
            !lyricBuilderLines[previousLine].confirmed) return;
        var line = CompletedLyricLineText(previousLine);
        var clean = CleanRhymeText(line);
        if (string.IsNullOrEmpty(clean)) return;
        var ending = LyricEndingText(line);
        string key;
        if (LanguageDetector.DetectEndingLanguage(line) == RhymeLanguage.Chinese)
        {
            key = UsesFirstChapterGuidedLyrics()
                ? FirstChapterRhymeKeyFromText(clean)
                : ChineseRhymeKey(clean).ToUpperInvariant();
        }
        else
        {
            key = GetEnglishRhymeKey(ending).ToUpperInvariant();
        }
        DrawIntegratedLyricScreen(rect, beatIce);
        DrawPinnedLabel(new Rect(rect.x + 8f, rect.y + 1f,
                rect.width - 16f, rect.height - 2f),
            SettingsText("上一句韵脚  ", "LAST RHYME  ") + ending +
            (string.IsNullOrEmpty(key) ? "" : " · " + key),
            BuilderFittedStyle(ending + key, rect.width - 20f,
                rect.height - 6f), beatIce);
        GUI.color = Color.white;
    }

    private RhymeLevel BestReviewRhymeForLine(int lineIndex,
        out int matchedLine)
    {
        matchedLine = -1;
        var source = CompletedLyricLineText(lineIndex);
        var best = RhymeLevel.None;
        for (var other = 0; other < lyricBuilderLines.Length; other++)
        {
            if (other == lineIndex) continue;
            var level = AnalyzeLyricRhyme(source,
                CompletedLyricLineText(other));
            if (level <= best) continue;
            best = level;
            matchedLine = other;
        }
        return best;
    }

    private static Color RhymeScoreColor(float score)
    {
        if (score >= 80f) return new Color(1f, .31f, .85f);
        if (score >= 65f) return new Color(.30f, .91f, 1f);
        return new Color(.69f, .58f, 1f);
    }

    private void DrawConfirmedLyricPreview(Rect rect)
    {
        var rowStyle = BuilderStyle(10, TextAnchor.MiddleLeft, false);
        rowStyle.richText = true;
        rowStyle.clipping = TextClipping.Clip;
        var numberStyle = BuilderStyle(9, TextAnchor.MiddleCenter, false);
        var visibleRow = 0;
        for (var lineIndex = 0; lineIndex < lyricBuilderLines.Length; lineIndex++)
        {
            if (!lyricBuilderLines[lineIndex].confirmed) continue;
            var row = new Rect(rect.x, rect.y + visibleRow * 25f,
                rect.width, 23f);
            GUI.color = visibleRow % 2 == 0
                ? new Color(.035f, .10f, .12f, .50f)
                : new Color(.025f, .060f, .080f, .40f);
            GUI.DrawTexture(row, whiteTexture);
            var level = BestRhymeForLine(lineIndex, out _);
            GUI.color = RhymeLevelColor(level);
            GUI.Label(new Rect(row.x + 2f, row.y, 28f, row.height),
                (lineIndex + 1).ToString("00"), numberStyle);
            GUI.color = new Color(.82f, .96f, .97f);
            var text = BuildSelectedPhrasePreview(lineIndex, false);
            GUI.Label(new Rect(row.x + 34f, row.y,
                row.width - 40f, row.height), text, rowStyle);
            visibleRow++;
        }
        GUI.color = Color.white;
    }

    private void DrawCurrentRhymeStatus(Rect rect)
    {
        var level = lyricLastRhymeLevel;
        if (level == RhymeLevel.None) return;
        var pulse = Time.unscaledTime < lyricRhymeFlashUntil
            ? .72f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f)) * .28f
            : .84f;
        var color = RhymeLevelColor(level);
        GUI.color = new Color(color.r, color.g, color.b, pulse);
        GUI.Label(rect, SettingsText("押韵 ", "RHYME ") +
            RhymeLevelLabel(level),
            BuilderStyle(9, TextAnchor.MiddleRight, false));
        GUI.color = Color.white;
    }

    private string LyricEndingTextAt(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= lyricBuilderLines.Length) return "";
        var selection = lyricBuilderLines[lineIndex];
        if (selection.endingIndex < 0) return "";
        var direction = CurrentLyricDirection();
        var verse = direction.verses[Mathf.Clamp(
            lineIndex, 0, direction.verses.Length - 1)];
        if (selection.endingIndex >= verse.endings.Count) return "";
        return DisplayedLyricPhraseText(verse.endings[selection.endingIndex],
            2, selection.endingIndex, lineIndex);
    }

    private RhymeLevel BestRhymeForLine(int lineIndex, out int matchedLine)
    {
        matchedLine = -1;
        var best = RhymeLevel.None;
        for (var phraseType = 0; phraseType < 3; phraseType++)
        {
            var level = BestRhymeForPhrase(lineIndex, phraseType,
                out var otherLine, out _);
            if (level <= best) continue;
            best = level;
            matchedLine = otherLine;
        }
        return best;
    }

    private void RegisterCurrentRhymeDiscovery(int phraseType)
    {
        lyricLastRhymePhraseType = phraseType;
        lyricLastRhymeLevel = BestRhymeForPhrase(
            lyricBuilderLineIndex, phraseType,
            out lyricLastRhymeSourceLine,
            out lyricLastRhymeSourcePhraseType);
        if (lyricLastRhymeLevel != RhymeLevel.None)
            lyricRhymeFlashUntil = Time.unscaledTime + 1.1f;
    }

    private void ResetCurrentRhymeDiscovery()
    {
        lyricLastRhymeLevel = RhymeLevel.None;
        lyricLastRhymeSourceLine = -1;
        lyricLastRhymePhraseType = -1;
        lyricLastRhymeSourcePhraseType = -1;
        lyricRhymeFlashUntil = 0f;
    }

    private string CurrentRhymeBossFeedback()
    {
        if (lyricLastRhymeSourceLine < 0 &&
            lyricLastRhymeLevel == RhymeLevel.None &&
            !HasOtherSelectedPhrase(lyricBuilderLineIndex,
                lyricLastRhymePhraseType)) return "";
        var lineNumber = lyricLastRhymeSourceLine + 1;
        if (lyricLastRhymeLevel == RhymeLevel.Perfect)
            return SettingsText(
                $"这个韵脚和第 {lineNumber} 句咬得很紧，听起来已经是一组了。",
                $"That ending locks tightly with line {lineNumber}. They sound like a pair.");
        if (lyricLastRhymeLevel == RhymeLevel.Good)
            return SettingsText(
                $"听到了，尾音和第 {lineNumber} 句接上了。",
                $"I hear it—the ending connects with line {lineNumber}.");
        if (lyricLastRhymeLevel == RhymeLevel.Weak)
            return SettingsText(
                $"尾音和第 {lineNumber} 句有一点关系，但还没完全咬住。",
                $"The ending brushes line {lineNumber}, but it does not fully lock yet.");
        return SettingsText(
            "这个 Phrase 的尾音暂时没和已选内容接上。不是错误，只是不会拿到押韵加成。",
            "This phrase ending does not connect with the current draft. It is not wrong, but it earns no rhyme bonus.");
    }

    private string CurrentLyricRhymeAwareFeedback()
    {
        var rhyme = CurrentRhymeBossFeedback();
        if (CurrentLineHasAllPhrases())
        {
            var line = BuildRushLineFeedback(lyricBuilderLineIndex);
            return string.IsNullOrWhiteSpace(rhyme)
                ? line : line + "  " + rhyme;
        }
        return string.IsNullOrWhiteSpace(rhyme)
            ? SettingsText("老板 // 把三块都抓齐。",
                "BOSS // CATCH ALL THREE PARTS.")
            : rhyme;
    }

    private int PhraseIndexAt(int lineIndex, int phraseType)
    {
        if (lineIndex < 0 || lineIndex >= lyricBuilderLines.Length) return -1;
        var line = lyricBuilderLines[lineIndex];
        if (phraseType == 0) return line.openingIndex;
        if (phraseType == 1) return line.actionIndex;
        return line.endingIndex;
    }

    private string SelectedPhraseTextAt(int lineIndex, int phraseType)
    {
        var phraseIndex = PhraseIndexAt(lineIndex, phraseType);
        if (phraseIndex < 0) return "";
        var direction = CurrentLyricDirection();
        var verse = direction.verses[Mathf.Clamp(
            lineIndex, 0, direction.verses.Length - 1)];
        var phrases = phraseType == 0 ? verse.openings :
            phraseType == 1 ? verse.actions : verse.endings;
        if (phraseIndex >= phrases.Count) return "";
        return DisplayedLyricPhraseText(phrases[phraseIndex], phraseType,
            phraseIndex, lineIndex);
    }

    private RhymeLevel BestRhymeForPhrase(int lineIndex, int phraseType,
        out int matchedLine, out int matchedPhraseType)
    {
        matchedLine = -1;
        matchedPhraseType = -1;
        // In the three-card builder only the ending card owns the line's
        // rhyme. Openings and actions must never create rhyme judgments.
        if (phraseType != 2) return RhymeLevel.None;
        var phrase = SelectedPhraseTextAt(lineIndex, phraseType);
        if (string.IsNullOrWhiteSpace(phrase)) return RhymeLevel.None;
        var best = RhymeLevel.None;
        for (var otherLine = 0; otherLine < lyricBuilderLines.Length; otherLine++)
        {
            // Rhyme feedback only connects different lines. Phrase pairs
            // inside the same line are deliberately ignored.
            if (otherLine == lineIndex) continue;
            var includeLine = lyricBuilderLines[otherLine].confirmed ||
                              otherLine == lyricBuilderLineIndex;
            if (!includeLine) continue;
            const int otherType = 2;
            var otherPhrase = SelectedPhraseTextAt(otherLine, otherType);
            if (string.IsNullOrWhiteSpace(otherPhrase)) continue;
            var level = AnalyzeLyricRhyme(phrase, otherPhrase);
            if (level <= best) continue;
            best = level;
            matchedLine = otherLine;
            matchedPhraseType = otherType;
        }
        return best;
    }

    private bool HasOtherSelectedPhrase(int lineIndex, int phraseType)
    {
        if (phraseType != 2) return false;
        for (var otherLine = 0; otherLine < lyricBuilderLines.Length; otherLine++)
        {
            if (otherLine == lineIndex) continue;
            var includeLine = lyricBuilderLines[otherLine].confirmed ||
                              otherLine == lyricBuilderLineIndex;
            if (!includeLine) continue;
            if (!string.IsNullOrWhiteSpace(
                    SelectedPhraseTextAt(otherLine, 2))) return true;
        }
        return false;
    }

    private string BuildSelectedPhrasePreview(int lineIndex, bool trailingHint)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (var phraseType = 0; phraseType < 3; phraseType++)
        {
            var phrase = SelectedPhraseTextAt(lineIndex, phraseType);
            if (string.IsNullOrWhiteSpace(phrase)) continue;
            var level = BestRhymeForPhrase(lineIndex, phraseType,
                out _, out _);
            parts.Add(level == RhymeLevel.None
                ? phrase
                : HighlightLyricRhyme(phrase, phrase, level));
        }
        if (parts.Count == 0)
            return SettingsText("抓一块词……", "CATCH A PHRASE...");
        var requiredParts = UsesFirstChapterGuidedLyrics() ? 1 : 3;
        var suffix = trailingHint && parts.Count < requiredParts
            ? "..." : SettingsText("。", ".");
        return string.Join(SettingsText("，", ", "), parts) + suffix;
    }

    private RhymeLevel AnalyzeLyricRhyme(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            return RhymeLevel.None;
        var leftLanguage = LanguageDetector.DetectEndingLanguage(left);
        var rightLanguage = LanguageDetector.DetectEndingLanguage(right);
        if (leftLanguage != rightLanguage)
        {
            var leftKey = FirstChapterRhymeKeyFromText(left);
            var rightKey = FirstChapterRhymeKeyFromText(right);
            return CrossLanguageRhymeMatcher.KeysMatch(leftKey, rightKey)
                ? RhymeLevel.Good : RhymeLevel.None;
        }
        if (leftLanguage == RhymeLanguage.Chinese)
            return AnalyzeChineseRhyme(left, right);
        return leftLanguage == RhymeLanguage.English
            ? AnalyzeEnglishRhyme(left, right) : RhymeLevel.None;
    }

    private RhymeLevel AnalyzeEnglishRhyme(string left, string right)
    {
        var leftWord = CleanEnglishLastWord(left);
        var rightWord = CleanEnglishLastWord(right);
        if (leftWord.Length == 0 || rightWord.Length == 0)
            return RhymeLevel.None;
        var leftLine = BuildRhymeLine(left);
        var rightLine = BuildRhymeLine(right);
        if (leftLine.exactUnits.Count > 0 && rightLine.exactUnits.Count > 0)
        {
            var leftPronunciation = leftLine.exactUnits[0];
            var rightPronunciation = rightLine.exactUnits[0];
            if (leftPronunciation == rightPronunciation)
                return leftWord == rightWord
                    ? RhymeLevel.Good : RhymeLevel.Perfect;
            if (EnglishBackVowelSlantRhymeMatch(leftPronunciation,
                    rightPronunciation) ||
                EnglishAssonanceRhymeMatch(leftPronunciation,
                    rightPronunciation) ||
                EnglishNearRhymeMatch(leftPronunciation,
                    rightPronunciation))
                return RhymeLevel.Good;
        }

        // Unknown words retain the deterministic spelling fallback.
        var leftKey = GetEnglishRhymeKey(leftWord);
        var rightKey = GetEnglishRhymeKey(rightWord);
        if (leftKey == rightKey && leftKey.Length >= 3)
            return leftWord == rightWord ? RhymeLevel.Good : RhymeLevel.Perfect;
        var commonSuffix = CommonSuffixLength(leftKey, rightKey);
        if (commonSuffix >= 2) return RhymeLevel.Good;
        var leftFamily = EnglishEndingFamily(leftWord);
        var rightFamily = EnglishEndingFamily(rightWord);
        if (leftFamily.Length > 0 && leftFamily == rightFamily)
            return RhymeLevel.Good;
        var distance = EditDistance(leftKey, rightKey);
        if (distance <= 1) return RhymeLevel.Good;
        if (commonSuffix == 1 || distance <= 2 ||
            EnglishFinalSoundFamily(leftWord) ==
            EnglishFinalSoundFamily(rightWord))
            return RhymeLevel.Weak;
        return RhymeLevel.None;
    }

    private RhymeLevel AnalyzeChineseRhyme(string left, string right)
    {
        var leftClean = CleanRhymeText(left);
        var rightClean = CleanRhymeText(right);
        if (leftClean.Length == 0 || rightClean.Length == 0)
            return RhymeLevel.None;
        var leftTail = leftClean.Substring(Mathf.Max(0, leftClean.Length - 2));
        var rightTail = rightClean.Substring(Mathf.Max(0, rightClean.Length - 2));
        if (leftTail == rightTail)
            return leftClean == rightClean ? RhymeLevel.Good : RhymeLevel.Perfect;
        // Use the complete offline final map here as well as in live scoring.
        // The old hand-authored tail table omitted valid characters such as
        // 近 and 静, so completed-lyric previews could disagree with input.
        var leftLine = BuildRhymeLine(leftClean);
        var rightLine = BuildRhymeLine(rightClean);
        var leftKey = leftLine.exactUnits.Count > 0
            ? leftLine.exactUnits[0].ToUpperInvariant() : "";
        var rightKey = rightLine.exactUnits.Count > 0
            ? rightLine.exactUnits[0].ToUpperInvariant() : "";
        if (leftKey.Length > 0 && leftKey == rightKey)
            return RhymeLevel.Good;
        if (ChineseRhymeNormalizer.Relate(leftKey, rightKey) ==
            PhonemeRelation.NasalEquivalent)
            return RhymeLevel.Perfect;
        return leftClean[leftClean.Length - 1] == rightClean[rightClean.Length - 1]
            ? RhymeLevel.Weak : RhymeLevel.None;
    }

    private static string LyricEndingText(string line)
    {
        // Keep English word boundaries until the final word is extracted.
        // CleanRhymeText removes spaces and would turn a whole line into one word.
        var language = LanguageDetector.DetectEndingLanguage(line);
        return TextNormalizer.ExtractEnding(line, language,
            language == RhymeLanguage.Chinese ? 2 : 1);
    }

    private GUIStyle LyricEndingLabelStyle(Rect rect, string text, int fontSize)
    {
        var style = BuilderStyle(fontSize, TextAnchor.MiddleCenter, false);
        style.padding = new RectOffset(0, 0, 0, 0);
        var content = new GUIContent(text);
        while (style.fontSize > 8 &&
               (style.CalcSize(content).x > rect.width ||
                style.CalcSize(content).y > rect.height))
            style.fontSize--;
        return style;
    }

    private static string CleanEnglishLastWord(string value)
    {
        var word = LastLyricWord(value ?? "").ToLowerInvariant();
        var start = 0;
        var end = word.Length - 1;
        while (start <= end && !char.IsLetterOrDigit(word[start])) start++;
        while (end >= start && !char.IsLetterOrDigit(word[end])) end--;
        return start <= end ? word.Substring(start, end - start + 1) : "";
    }

    private static string GetEnglishRhymeKey(string word)
    {
        if (string.IsNullOrEmpty(word)) return "";
        return word.Length <= 3 ? word : word.Substring(word.Length - 3);
    }

    private static int CommonSuffixLength(string left, string right)
    {
        var length = 0;
        while (length < left.Length && length < right.Length &&
               left[left.Length - 1 - length] ==
               right[right.Length - 1 - length])
            length++;
        return length;
    }

    private static int EditDistance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var column = 0; column <= right.Length; column++)
            previous[column] = column;
        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var cost = left[row - 1] == right[column - 1] ? 0 : 1;
                current[column] = Mathf.Min(
                    Mathf.Min(current[column - 1] + 1,
                        previous[column] + 1),
                    previous[column - 1] + cost);
            }
            var swap = previous;
            previous = current;
            current = swap;
        }
        return previous[right.Length];
    }

    private static string EnglishEndingFamily(string word)
    {
        if (word.EndsWith("ment") || word.EndsWith("ent") ||
            word.EndsWith("ing") || word.EndsWith("ink")) return "NASAL";
        if (word.EndsWith("ain") || word.EndsWith("ane") ||
            word.EndsWith("eign")) return "AIN";
        if (word.EndsWith("ight") || word.EndsWith("ite")) return "IGHT";
        if (word.EndsWith("air") || word.EndsWith("are")) return "AIR";
        if (word.EndsWith("own") || word.EndsWith("one")) return "OWN";
        if (word.EndsWith("all") || word.EndsWith("aw")) return "ALL";
        return "";
    }

    private static string EnglishFinalSoundFamily(string word)
    {
        if (string.IsNullOrEmpty(word)) return "";
        var last = word[word.Length - 1];
        if ("pb".IndexOf(last) >= 0) return "P";
        if ("td".IndexOf(last) >= 0) return "T";
        if ("kg".IndexOf(last) >= 0) return "K";
        if ("mn".IndexOf(last) >= 0 || word.EndsWith("ng")) return "N";
        if ("szx".IndexOf(last) >= 0) return "S";
        return last.ToString();
    }

    private static string CleanRhymeText(string value)
    {
        return (value ?? "").Trim().TrimEnd(',', '.', '!', '?',
            '，', '。', '！', '？').Replace(" ", "");
    }

    private static string ChineseRhymeKey(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var last = value[value.Length - 1];
        if ("事始失时志日诗是只知之直职制治至支纸指质织".IndexOf(last) >= 0)
            return "ir";
        if ("字子词次思四死私司丝似此辞刺".IndexOf(last) >= 0)
            return "iz";
        if ("里理力立离丽利地低提题米你起气记己几比期西喜习".IndexOf(last) >= 0)
            return "i";
        if ("去局续路住出书".IndexOf(last) >= 0) return "u";
        if ("着色了的歌河".IndexOf(last) >= 0) return "e";
        if ("在来败开白麦海爱".IndexOf(last) >= 0) return "ai";
        if ("见面边前天现年间线点变".IndexOf(last) >= 0) return "ian";
        if ("响想场墙亮样".IndexOf(last) >= 0) return "iang";
        if ("动中空梦痛".IndexOf(last) >= 0) return "ong";
        if ("名听声醒星命".IndexOf(last) >= 0) return "ing";
        if ("稳真门们人神深身尘根分问".IndexOf(last) >= 0) return "en";
        if ("灭别夜街写".IndexOf(last) >= 0) return "ie";
        if ("道掉到好笑叫".IndexOf(last) >= 0) return "ao";
        return "";
    }

    private static Color RhymeLevelColor(RhymeLevel level)
    {
        if (level == RhymeLevel.Perfect) return new Color(1f, .31f, .85f);
        if (level == RhymeLevel.Good) return new Color(.30f, .91f, 1f);
        if (level == RhymeLevel.Weak) return new Color(.69f, .58f, 1f);
        return new Color(.45f, .72f, .76f);
    }

    private static string RhymeLevelColorHex(RhymeLevel level)
    {
        if (level == RhymeLevel.Perfect) return "#FF4FD8";
        if (level == RhymeLevel.Good) return "#4DE8FF";
        return "#B094FF";
    }

    private string RhymeLevelLabel(RhymeLevel level)
    {
        if (level == RhymeLevel.Perfect)
            return SettingsText("完美", "PERFECT");
        if (level == RhymeLevel.Good)
            return SettingsText("不错", "GOOD");
        if (level == RhymeLevel.Weak)
            return SettingsText("微弱", "WEAK");
        return SettingsText("无", "NONE");
    }

    private static int RhymeScoreContribution(RhymeLevel level)
    {
        if (level == RhymeLevel.Perfect) return 16;
        if (level == RhymeLevel.Good) return 10;
        if (level == RhymeLevel.Weak) return 4;
        return 0;
    }

    private static string HighlightLyricRhyme(string line, string ending,
        RhymeLevel level)
    {
        if (level == RhymeLevel.None || string.IsNullOrWhiteSpace(line) ||
            string.IsNullOrWhiteSpace(ending)) return line;
        var cleanEnding = CleanRhymeText(ending);
        string suffix;
        if (ContainsCjk(cleanEnding))
        {
            var length = level == RhymeLevel.Weak ? 1 : 2;
            suffix = cleanEnding.Substring(Mathf.Max(0,
                cleanEnding.Length - length));
        }
        else
        {
            suffix = GetEnglishRhymeKey(CleanEnglishLastWord(ending));
        }
        if (string.IsNullOrEmpty(suffix)) return line;
        var position = line.LastIndexOf(suffix,
            StringComparison.OrdinalIgnoreCase);
        if (position < 0) return line;
        return line.Substring(0, position) + "<b><color=" +
               RhymeLevelColorHex(level) + ">" +
               line.Substring(position, suffix.Length) + "</color></b>" +
               line.Substring(position + suffix.Length);
    }
}
