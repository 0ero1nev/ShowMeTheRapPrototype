using NUnit.Framework;

public sealed class BossLyricsAnalyzerTests
{
    [Test]
    public void WeirdNumberAlwaysBeatsComebackTheme()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "没人记得我们的名字",
            "没人相信我们还能55",
            "可我们偏要把声音送到55",
            "55"
        }, "still_alive");

        Assert.AreEqual(BossLyricFeature.WeirdNumber, analysis.primaryFeature);
        Assert.AreEqual("55", analysis.standoutText);
        Assert.Contains("55", analysis.weirdTokens);
        Assert.GreaterOrEqual(analysis.nonsenseScore, .80f);
        StringAssert.Contains("55",
            BossLyricsAnalyzer.SelectReaction(analysis, false).fallback);
    }

    [Test]
    public void FourAhLinesDetectLowEffortAndRepetition()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[] { "啊", "啊", "啊", "啊" },
            "still_alive");

        Assert.AreEqual(BossLyricFeature.LowEffort, analysis.primaryFeature);
        Assert.Contains(BossLyricFeature.RepeatedWord,
            analysis.secondaryFeatures);
        Assert.GreaterOrEqual(analysis.repetitionScore, .90f);
        StringAssert.Contains("啊",
            BossLyricsAnalyzer.SelectReaction(analysis, false).fallback);
    }

    [Test]
    public void StrongRhymeQuotesConcreteEndings()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "他们都等着看我倒下",
            "总有一天名字响彻天下",
            "没人能让我停下步伐",
            "现在轮到我们把这里拿下"
        }, "still_alive");

        Assert.AreEqual(BossLyricFeature.StrongRhyme, analysis.primaryFeature);
        StringAssert.Contains("倒下", analysis.standoutText);
        StringAssert.Contains("天下", analysis.standoutText);
        StringAssert.Contains("拿下", analysis.standoutText);
    }

    [Test]
    public void OffTopicProduceUsedForMatchingEndingDetectsForcedRhyme()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "我失去了工作",
            "今天想吃西瓜",
            "老板没有找我",
            "明天去买黄瓜"
        }, "dream");

        Assert.AreEqual(BossLyricFeature.ForcedRhyme, analysis.primaryFeature);
        StringAssert.Contains("西瓜", analysis.standoutText);
        StringAssert.Contains("黄瓜", analysis.standoutText);
        StringAssert.Contains("西瓜",
            BossLyricsAnalyzer.SelectReaction(analysis, false).fallback);
    }

    [Test]
    public void CuratedPoolsContainEnoughTemplatesToProtectRecentTen()
    {
        var features = new[]
        {
            BossLyricFeature.WeirdToken, BossLyricFeature.RepeatedWord,
            BossLyricFeature.LowEffort, BossLyricFeature.StrongRhyme,
            BossLyricFeature.ForcedRhyme, BossLyricFeature.TopicMismatch,
            BossLyricFeature.StrongLine, BossLyricFeature.Cliche,
            BossLyricFeature.VeryShortLine, BossLyricFeature.VeryLongLine,
            BossLyricFeature.Abstract, BossLyricFeature.Grandiose,
            BossLyricFeature.NoRhyme, BossLyricFeature.StrongVerse
        };
        foreach (var feature in features)
            Assert.GreaterOrEqual(BossReactionPool.TemplateCount(feature), 11,
                feature + " needs more templates than the recent-ID window");
    }

    [Test]
    public void RecentlyUsedTemplateIdsAreNeverSelectedAgainWithinTenUses()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "55", "", "", ""
        }, "still_alive", -1f, 0);
        var recent = new System.Collections.Generic.List<string>();
        var allFirstEleven = new System.Collections.Generic.HashSet<string>();
        for (var index = 0; index < 11; index++)
        {
            var request = BossReactionPool.Select(analysis, false, recent, index);
            Assert.IsFalse(recent.Contains(request.templateId));
            StringAssert.StartsWith("weird_", request.templateId);
            StringAssert.Contains("55", request.fallback);
            allFirstEleven.Add(request.templateId);
            recent.Add(request.templateId);
            if (recent.Count > 10) recent.RemoveAt(0);
        }
        Assert.AreEqual(11, allFirstEleven.Count);
    }

    [Test]
    public void DetectsClicheGrandioseAbstractAndNoRhymeAsDifferentEvents()
    {
        var cliche = BossLyricsAnalyzer.Analyze(new[]
        {
            "我不会放弃", "我要努力", "坚持梦想", "走向胜利"
        }, "dream");
        Assert.AreEqual(BossLyricFeature.Cliche, cliche.primaryFeature);

        var grandiose = BossLyricsAnalyzer.Analyze(new[]
        {
            "我要整个世界跪下", "让所有人听见回答", "我的未来不是神话", "今晚从地下出发"
        }, "dream");
        Assert.AreEqual(BossLyricFeature.Grandiose, grandiose.primaryFeature);

        var abstractLine = BossLyricsAnalyzer.Analyze(new[]
        {
            "名字坠进虚无维度", "", "", ""
        }, "still_alive", -1f, 0);
        Assert.AreEqual(BossLyricFeature.Abstract, abstractLine.primaryFeature);

        var noRhyme = BossLyricsAnalyzer.Analyze(new[]
        {
            "地下室灯光还亮", "旧厂牌欠下一笔债",
            "我的名字写在墙边", "我们把声音送到远方"
        }, "still_alive");
        Assert.AreEqual(BossLyricFeature.NoRhyme, noRhyme.primaryFeature);
    }

    [Test]
    public void VeryLongLineGetsBreathAndRecordingReaction()
    {
        var line = "我把这些年所有没有说出口的话和每一次失败以后重新站起来的理由全部挤进这一句里面";
        var analysis = BossLyricsAnalyzer.Analyze(new[] { line, "", "", "" },
            "still_alive", -1f, 0);
        Assert.AreEqual(BossLyricFeature.VeryLongLine,
            analysis.primaryFeature);
        var reaction = BossLyricsAnalyzer.SelectReaction(analysis, false);
        StringAssert.StartsWith("long_", reaction.templateId);
    }

    [Test]
    public void RepeatedLetterPlaceholderInsideEnglishLineIsNotPraised()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "EVEN WHEN REALITY CATCHES US, WE uu", "", "", ""
        }, "dream", -1f, 0);

        Assert.AreEqual(BossLyricFeature.WeirdToken, analysis.primaryFeature);
        Assert.AreEqual("uu", analysis.standoutText);
        Assert.Contains("uu", analysis.weirdTokens);
        Assert.GreaterOrEqual(analysis.nonsenseScore, .88f);
        var reaction = BossLyricsAnalyzer.SelectReaction(analysis, true);
        StringAssert.StartsWith("weird_", reaction.templateId);
        StringAssert.Contains("uu", reaction.fallback.ToLowerInvariant());
    }

    [Test]
    public void NormalShortEnglishWordsAreNotPlaceholderTokens()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "EVEN WHEN REALITY CATCHES US, WE KEEP MOVING", "", "", ""
        }, "dream", -1f, 0);

        Assert.AreNotEqual(BossLyricFeature.WeirdToken,
            analysis.primaryFeature);
        Assert.IsEmpty(analysis.weirdTokens);
    }

    [Test]
    public void EnglishContractionsAreNotRepeatedLetterPlaceholders()
    {
        var analysis = BossLyricsAnalyzer.Analyze(new[]
        {
            "Your key by the door still waits every night",
            "I tried to put it away, but it never felt right",
            "There is less of you left there, but your voice is all I hear",
            "Maybe one day, you'll disappear; I know what you’ll become"
        }, "heartbreak");

        Assert.AreNotEqual(BossLyricFeature.WeirdToken,
            analysis.primaryFeature);
        Assert.IsEmpty(analysis.weirdTokens);
    }

    [Test]
    public void PerLineReactionDoesNotReuseAnOlderLinesAnomaly()
    {
        var lines = new[]
        {
            "55",
            "可我们偏要把声音送到整条街",
            "",
            ""
        };

        var first = BossLyricsAnalyzer.Analyze(lines, "still_alive", -1f, 0);
        var second = BossLyricsAnalyzer.Analyze(lines, "still_alive", -1f, 1);

        Assert.AreEqual(BossLyricFeature.WeirdNumber, first.primaryFeature);
        Assert.AreNotEqual(BossLyricFeature.WeirdNumber, second.primaryFeature);
        StringAssert.DoesNotContain("55", second.standoutText);
        StringAssert.Contains("声音送到整条街", second.standoutText);

        var reaction = BossReactionPool.Select(second, false, null, 7);
        Assert.AreEqual(1, reaction.lineIndex);
        Assert.AreEqual(lines[1], reaction.sourceLine);
        StringAssert.DoesNotContain(lines[0], reaction.sourceLine);
    }
}
