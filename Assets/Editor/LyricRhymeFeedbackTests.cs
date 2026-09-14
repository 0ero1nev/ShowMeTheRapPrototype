using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class LyricRhymeFeedbackTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Lyric rhyme feedback test");
        host.SetActive(false); // Never run Awake or touch the player's save.
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("lyricBuilderThemeBriefIndex", 0);
        Set("stillAliveLyricTheme", new SongThemeData());
        var first = Get<LyricLineSelection[]>("lyricBuilderLines")[0];
        first.confirmed = true;
        first.rawLine = "我还没有倒下";
        Get<string[]>("firstChapterTemplateInputs")[1] = "地下";
        Set("lyricBuilderLineIndex", 1);
    }

    [TearDown]
    public void TearDown()
    {
        var clip = Get<AudioClip>("lyricRhymeHitClip");
        Object.DestroyImmediate(host);
        if (clip != null) Object.DestroyImmediate(clip);
    }

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);
    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private | BindingFlags.Static).Invoke(demo, args);

    private void PrepareLayoutFont() => Set("smallStyle", new GUIStyle
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
        fontSize = 14,
        padding = new RectOffset(8, 8, 8, 8)
    });

    private Rect ContextPanel(bool hasHeader) => hasHeader
        ? (Rect)Call("LyricPlateRect", 50f, 290f, 580f, 90f)
        : (Rect)Call("FirstChapterStarterScreenRect");

    [TestCase(true, "BACK THEN, AS SOON AS MIDNIGHT CAME, we wake up")]
    [TestCase(true, "BACK THEN, AS SOON AS MIDNIGHT CAME, we wake up and step into the street")]
    [TestCase(false, "THEY REPLACED THE SIGN, BUT THEY COULD NOT ERASE ______")]
    [TestCase(true, "BACK THEN, AS SOON AS MIDNIGHT CAME, <color=#FF5EAD><b>we wake up</b></color>")]
    [TestCase(false, "他们换掉了门口的招牌，却没能抹去我们在地下室里留下的名字和回声。")]
    public void ContextCaptionsUseTwoRowsOnlyWhenNeeded(bool hasHeader, string text)
    {
        PrepareLayoutFont();
        var panel = ContextPanel(hasHeader);
        var rect = (Rect)Call("FirstChapterContextTextRect", panel, hasHeader);
        var style = (GUIStyle)Call("FirstChapterContextTextStyle", rect, text,
            hasHeader ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
        var height = style.CalcHeight(new GUIContent(text), rect.width);
        var singleLineHeight = style.CalcSize(new GUIContent(text)).y;
        var original = new GUIStyle(style) { fontSize = 15, wordWrap = false };
        if (original.CalcSize(new GUIContent(text)).x > rect.width)
            Assert.Greater(height, singleLineHeight, text);
        else
            Assert.AreEqual(15, style.fontSize);
        Assert.LessOrEqual(height, Mathf.Ceil(singleLineHeight) * 2f + .01f);
        Assert.LessOrEqual(height, rect.height + .01f);
        Assert.GreaterOrEqual(style.fontSize, 13, "Wrap before making normal lyrics tiny.");
        Assert.GreaterOrEqual(rect.yMin, panel.yMin + (hasHeader ? 22f : 2f));
        Assert.Less(rect.yMax, panel.yMax);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ShortContextCaptionsKeepOneRowAtNormalSize(bool hasHeader)
    {
        PrepareLayoutFont();
        var rect = (Rect)Call("FirstChapterContextTextRect", ContextPanel(hasHeader), hasHeader);
        var style = (GUIStyle)Call("FirstChapterContextTextStyle", rect,
            "The lights stayed on", TextAnchor.MiddleCenter);
        Assert.AreEqual(15, style.fontSize);
        Assert.AreEqual(style.CalcHeight(new GUIContent("Ag"), rect.width),
            style.CalcHeight(new GUIContent("The lights stayed on"), rect.width));
    }

    [Test]
    public void ExpandedStarterScreenStaysAboveWritingPanel()
    {
        var previous = ContextPanel(true);
        var starter = ContextPanel(false);
        var input = (Rect)Call("LyricPlateRect", 50f, 443f, 580f, 287f);
        Assert.Greater(starter.yMin, previous.yMax);
        Assert.Less(starter.yMax, input.yMin);
    }

    [Test]
    public void EndingComparisonRowsStayInsideTheirScreen()
    {
        PrepareLayoutFont();
        var well = (Rect)Call("LyricPlateRect", 50f, 671f, 580f, 59f);
        var endings = (Rect)Call("FirstChapterEndingComparisonRow", well,
            false);
        var status = (Rect)Call("FirstChapterEndingComparisonRow", well,
            true);

        Assert.GreaterOrEqual(endings.yMin, well.yMin + 1f);
        Assert.LessOrEqual(endings.yMax, status.yMin);
        Assert.LessOrEqual(status.yMax, well.yMax - 1f);
        var style = (GUIStyle)Call("LyricEndingLabelStyle", status,
            "尾音接上", 12);
        Assert.LessOrEqual(style.CalcSize(new GUIContent("尾音接上")).y,
            status.height);
    }

    [TestCase("we wake up")]
    [TestCase("<color=#FF5EAD><b>we wake up</b></color>")]
    public void RhymeCableTracksSecondRowAndStaysBelowBothRows(string lastRow)
    {
        PrepareLayoutFont();
        var panel = ContextPanel(true);
        var rect = (Rect)Call("FirstChapterContextTextRect", panel, true);
        var text = "BACK THEN, AS SOON AS MIDNIGHT CAME,\n" + lastRow;
        var style = (GUIStyle)Call("FirstChapterContextTextStyle", rect, text,
            TextAnchor.MiddleCenter);
        var anchor = (Vector2)Call("FirstChapterPreviousEndingAnchor", rect, text, "up", style);
        var expectedX = rect.center.x + style.CalcSize(new GUIContent(lastRow)).x * .5f -
            style.CalcSize(new GUIContent("up")).x * .5f;
        Assert.That(anchor.x, Is.EqualTo(expectedX).Within(2f));
        Assert.Greater(anchor.y, rect.yMax, "The connector must not strike through row two.");
        Assert.Less(anchor.y, panel.yMax);
    }

    [TestCase("Back in the basement, the lights stayed on", "on")]
    [TestCase("Back in the basement, the lights stayed ON!", "on")]
    [TestCase("The lights\tstayed\non...", "on")]
    [TestCase("I still know I can’t.", "can't")]
    [TestCase("我依然留在地下。", "地下")]
    [TestCase("这条街 belongs to us", "us")]
    [TestCase("this beat 属于月光", "月光")]
    [TestCase("", "")]
    [TestCase(null, "")]
    public void EndingReadoutExtractsOnlyThePreviousLinesEnding(string line, string ending)
    {
        Assert.AreEqual(ending, Call("LyricEndingText", line));
    }

    [TestCase("Back in the basement, the lights stayed on", "on")]
    [TestCase("I take responsibility", "responsibility")]
    [TestCase("It landed uncharacteristically", "uncharacteristically")]
    [TestCase("我依然留在地下", "地下")]
    public void EndingFitsBothReadoutsWithoutClipping(string line, string ending)
    {
        PrepareLayoutFont();
        Assert.AreEqual(ending, Call("LyricEndingText", line));
        var chip = (Rect)Call("LyricPlateRect", 645f, 299f, 188f, 108f);
        var inputPanel = (Rect)Call("LyricPlateRect", 50f, 443f, 580f, 287f);
        var readouts = new[]
        {
            new Rect(0f, 0f, chip.width - 18f, 24f),
            new Rect(0f, 0f, (inputPanel.width - 52f) * .32f, 23f)
        };
        for (var index = 0; index < readouts.Length; index++)
        {
            var rect = readouts[index];
            var style = (GUIStyle)Call("LyricEndingLabelStyle", rect, ending,
                index == 0 ? 11 : 13);
            var size = style.CalcSize(new GUIContent(ending));
            Assert.LessOrEqual(size.x, rect.width, "The complete ending must fit.");
            Assert.LessOrEqual(size.y, rect.height);
            Assert.GreaterOrEqual(style.fontSize, 8);
        }
    }

    [Test]
    public void ShortEnglishEndingHighlightsOnlyThatWord()
    {
        var highlighted = (string)Call("HighlightLyricRhyme",
            "The lights stayed on", "The lights stayed on",
            RhymeLevel.Good);
        Assert.That(highlighted, Does.StartWith("The lights stayed <b><color="));
        Assert.That(highlighted, Does.EndWith(">on</color></b>"));
    }

    [Test]
    public void OnAndDawnCountAsAnEnglishSlantRhyme()
    {
        var on = (string)Call("FirstChapterRhymeKeyFromText",
            "Back in the basement, the lights stayed on");
        var dawn = (string)Call("FirstChapterRhymeKeyFromText",
            "BACK THEN, AS SOON AS MIDNIGHT CAME, we kept the music on till dawn");
        var down = (string)Call("FirstChapterRhymeKeyFromText",
            "the whole room came down");

        Assert.AreEqual("AA N", on);
        Assert.AreEqual("AO N", dawn);
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch", on, dawn));
        Assert.IsFalse((bool)Call("FirstChapterRhymeKeysMatch", on, down));
    }

    [Test]
    public void RoomAndMoveCountAsEnglishAssonanceAcrossLyricPaths()
    {
        const string roomLine = "Empty hands, but I can see beyond this room";
        const string moveLine = "One day our name will make these old walls move";
        var room = (string)Call("FirstChapterRhymeKeyFromText", roomLine);
        var move = (string)Call("FirstChapterRhymeKeyFromText", moveLine);

        Assert.AreEqual("UW M", room);
        Assert.AreEqual("UW V", move);
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch", room, move));
        Assert.AreEqual(RhymeLevel.Good,
            Call("AnalyzeLyricRhyme", roomLine, moveLine));
        Assert.IsTrue((bool)Call("FreestyleLinesRhyme", roomLine, moveLine));

        var analysis = Call("AnalyzeRecordedRhymes",
            roomLine + "\n" + moveLine, false);
        var analysisType = analysis.GetType();
        Assert.AreEqual(1,
            analysisType.GetField("pairCount").GetValue(analysis));
        Assert.AreEqual(5,
            analysisType.GetField("bonus").GetValue(analysis));
    }

    [Test]
    public void MatchingInputDoesNotAwardOrAnnouncePoints()
    {
        var typed = Call("FirstChapterInputRhymeKey", 1);
        var expected = Call("FirstChapterExpectedRhymeKey", 1);
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch", typed, expected));
        Call("RebuildLyricRhymeProgress");
        Assert.AreEqual(0, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual(0f, Get<float>("lyricRhymeBonusPopupUntil"));
        Assert.IsNull(Get<AudioSource>("lyricPhraseSfxSource"));
    }

    [Test]
    public void SubmittedRhymePairAwardsAndAnnouncesTenPoints()
    {
        var line = Get<LyricLineSelection[]>("lyricBuilderLines")[1];
        line.confirmed = true;
        line.rawLine = "我依然留在地下";
        Call("RegisterConfirmedLineRhyme", 1);
        Assert.AreEqual(10, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual(1, Get<int>("lyricRhymeChain"));
        Assert.AreEqual("RHYME +10", Get<string>("lyricRhymePopupText"));
        Assert.Greater(Get<float>("lyricRhymeBonusPopupUntil"), Time.unscaledTime);
        Assert.IsNotNull(Get<AudioClip>("lyricRhymeHitClip"));
    }

    [Test]
    public void NonRhymingSubmissionDoesNotAnnounceBonus()
    {
        Get<string[]>("firstChapterTemplateInputs")[1] = "乌云";
        Call("RegisterConfirmedLineRhyme", 1);
        Assert.AreEqual(0, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual(0f, Get<float>("lyricRhymeBonusPopupUntil"));
        Assert.IsNull(Get<AudioSource>("lyricPhraseSfxSource"));
    }

    [Test]
    public void TwoHighlightedEndingsAwardTenPoints()
    {
        var levels = Get<RhymeLevel[]>("lyricAdjacentRhymeLevels");
        levels[2] = RhymeLevel.Good;

        Call("RefreshLyricRhymeBonusScore");

        Assert.AreEqual(2, Call("LyricRhymeHitCount"));
        Assert.AreEqual(10, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual(RhymeLevel.Good,
            Call("AdjacentRhymeLevelForLine", 1));
        Assert.AreEqual(RhymeLevel.Good,
            Call("AdjacentRhymeLevelForLine", 2));
    }

    [Test]
    public void RevisedMiddleLineRecomputesItsOutgoingRhyme()
    {
        var lines = Get<LyricLineSelection[]>("lyricBuilderLines");
        var inputs = Get<string[]>("firstChapterTemplateInputs");
        lines[0].confirmed = true;
        lines[0].rawLine = "天空只剩乌云";
        lines[1].confirmed = true;
        lines[1].rawLine = "THE PAINT PEELS OFF THE WALL, BUT WE DON'T FALL";
        inputs[1] = "fall";
        lines[2].confirmed = true;
        lines[2].rawLine = "IT DOES NOT MATTER, WE'LL GIVE IT OUR ALL";
        inputs[2] = "all";

        Call("RebuildLyricRhymeProgress");
        Assert.AreEqual(2, Call("LyricRhymeHitCount"));
        Assert.AreEqual(10, Get<int>("lyricRhymeBonusScore"));

        // Going back to line 02 invalidates both relationships until that
        // edited line is submitted again.
        lines[1].confirmed = false;
        Call("RebuildLyricRhymeProgress");
        Assert.AreEqual(0, Call("LyricRhymeHitCount"));
        Assert.AreEqual(0, Get<int>("lyricRhymeBonusScore"));

        lines[1].confirmed = true;
        Call("RegisterConfirmedLineRhyme", 1);
        Assert.AreEqual(2, Call("LyricRhymeHitCount"));
        Assert.AreEqual(10, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual("RHYME +10", Get<string>("lyricRhymePopupText"));
    }

    [Test]
    public void ChineseFeatStoryPlanUsesTheVisibleLineEndingsForRhyme()
    {
        Set("producerCollabActive", true);
        Get<string[]>("firstChapterTemplateInputs")[0] = "未来方向";
        Get<string[]>("firstChapterTemplateInputs")[1] = "闪烁";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(
            "未来方向，星辰指引我\n" +
            "旧灯管忽明忽暗，我抬头仍然看见{blank}\n" +
            "风从空楼穿过去，我决定继续{blank}",
            FreeLyricStoryPlanner.Build("未来方向", 0), false,
            out var plan));
        Set("firstChapterFreeStoryPlan", plan);
        var lines = Get<LyricLineSelection[]>("lyricBuilderLines");
        lines[0].confirmed = true;
        lines[0].rawLine = "未来方向，星辰指引我";
        lines[1].confirmed = true;
        lines[1].rawLine = "旧灯管忽明忽暗，我抬头仍然看见闪烁";

        Assert.IsTrue((bool)Call("UsesThemeWordContinuationLyrics"));
        Assert.IsTrue((bool)Call("UsesFreeStoryPlanLyrics"));
        Assert.AreEqual("UO", Call("FirstChapterInputRhymeKey", 0));
        Assert.AreEqual("UO", Call("FirstChapterInputRhymeKey", 1));
        Call("RebuildLyricRhymeProgress");

        Assert.AreEqual(10, Get<int>("lyricRhymeBonusScore"));
        Assert.AreEqual(RhymeLevel.Good,
            Call("AdjacentRhymeLevelForLine", 0));
        Assert.AreEqual(RhymeLevel.Good,
            Call("AdjacentRhymeLevelForLine", 1));
        var first = (string)Call("HighlightFirstChapterTemplateInput",
            0, lines[0].rawLine, RhymeLevel.Good);
        var second = (string)Call("HighlightFirstChapterTemplateInput",
            1, lines[1].rawLine, RhymeLevel.Good);
        StringAssert.Contains(">引我</color></b>", first);
        StringAssert.Contains(">闪烁</color></b>", second);
    }

    [Test]
    public void StoryAndHereDoNotProduceAFalseRhymeHit()
    {
        Assert.AreNotEqual(Call("FirstChapterRhymeKeyFromText",
                "那个声音让我想起，当时我们的故事"),
            Call("FirstChapterRhymeKeyFromText",
                "原来我以为忘掉的东西，还会重新回到这里"));
        Assert.AreEqual(RhymeLevel.None, Call("AnalyzeLyricRhyme",
            "那个声音让我想起，当时我们的故事",
            "原来我以为忘掉的东西，还会重新回到这里"));
        Assert.Greater((RhymeLevel)Call("AnalyzeLyricRhyme",
                "那个声音让我想起，当时我们的故事",
                "照片翻到最后，那些都成了往事"),
            RhymeLevel.None);
    }

    [Test]
    public void FrontAndBackNasalEndingsProduceARhymeHit()
    {
        var dream = Call("FirstChapterRhymeKeyFromText",
            "我知道这听起来有点蠢，但这是我的梦想");
        var highPoint = Call("FirstChapterRhymeKeyFromText",
            "一定要到最高点");
        Assert.AreEqual("IANG", dream);
        Assert.AreEqual("IAN", highPoint);
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch",
            dream, highPoint));

        var analysis = Call("AnalyzeRecordedRhymes",
            "我知道这听起来有点蠢，但这是我的梦想\n一定要到最高点",
            false);
        var analysisType = analysis.GetType();
        Assert.AreEqual(1, analysisType.GetField("pairCount").GetValue(analysis));
        Assert.AreEqual(5, analysisType.GetField("bonus").GetValue(analysis));
        var matchedTokens = analysisType.GetField("matchedTokens")
            .GetValue(analysis);
        Assert.AreEqual(2, matchedTokens.GetType().GetProperty("Count")
            .GetValue(matchedTokens));
    }

    [Test]
    public void NearAndQuietCountAsAFirstChapterRhymeHit()
    {
        var near = Call("FirstChapterRhymeKeyFromText",
            "我分不清你是不是想离开还是想靠近");
        var quiet = Call("FirstChapterRhymeKeyFromText",
            "房间安静下来，我终于决定打破这篇宁静");

        Assert.AreEqual("IN", near);
        Assert.AreEqual("ING", quiet);
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch", near, quiet));
        Assert.AreEqual(RhymeLevel.Perfect, Call("AnalyzeLyricRhyme",
            "我分不清你是不是想离开还是想靠近",
            "房间安静下来，我终于决定打破这篇宁静"));
    }

    [TestCase("路障锥在对面的街角", "雨一直下 希望遇到你在转角")]
    [TestCase("我还站在街角", "你仍然等在街角")]
    public void FreestyleCountsMatchingRepeatedEndingsAsRhymes(
        string previousLine, string currentLine)
    {
        Assert.IsTrue((bool)Call("FreestyleLinesRhyme", previousLine,
            currentLine));
    }

    [Test]
    public void FreestyleNearRhymeHighlightsOnlyTheMatchingFinalSyllable()
    {
        const string previous = "我阳台上的仙人掌 你走了就没人管";
        const string current = "雨水打湿它的叶子 好像";

        Assert.IsTrue((bool)Call("FreestyleLinesRhyme", previous, current));
        var analyses = Get<List<FreestyleBarAnalysis>>("freestyleAnalyses");
        analyses.Add(new FreestyleBarAnalysis { playerLine = previous });
        analyses.Add(new FreestyleBarAnalysis
        {
            playerLine = current,
            rhymeBonus = 3f
        });
        Set("freestyleRound", 1);

        var previousUnits = (int)Call("FreestyleBarRhymeMatchingUnits", 0);
        var currentUnits = (int)Call("FreestyleBarRhymeMatchingUnits", 1);
        Assert.AreEqual(1, previousUnits);
        Assert.AreEqual(1, currentUnits);
        Assert.AreEqual("管", Call("FreestyleRhymeHighlightToken",
            previous, previousUnits));
        Assert.AreEqual("像", Call("FreestyleRhymeHighlightToken",
            current, currentUnits));
        Assert.IsTrue((bool)Call("FreestyleLineUsesNearRhyme", current, 1));
        var highlighted = (string)Call("HighlightFreestyleRhymeTokenWithUnits",
            current, true, currentUnits);
        StringAssert.Contains(">像</color></b>", highlighted);
        StringAssert.DoesNotContain(">好像</color></b>", highlighted);
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Lyric Rhyme Feedback")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(LyricRhymeFeedbackTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new LyricRhymeFeedbackTests();
                try
                {
                    tests.SetUp();
                    method.Invoke(tests, args);
                    count++;
                }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[LYRIC RHYME FEEDBACK TESTS] {count} checks passed.");
    }
}
