using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ReleaseDesktopLayoutTests
{
    private static Rect R(float x, float y, float w, float h) =>
        (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopRect",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
            new object[] { x, y, w, h });

    private static Rect Cell(string method, Rect row) =>
        (Rect)typeof(ShowMeTheRapDemo).GetMethod(method,
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { row });

    private static string LocalizedAuthor(string author, bool english) =>
        (string)typeof(ShowMeTheRapDemo).GetMethod(
            "ReleaseCommentAuthorDisplayName",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
            new object[] { author, english });

    [TestCase("@scrollingpast", "@随手划过")]
    [TestCase("@hook_stuck", "@副歌卡住了")]
    [TestCase("@808archive", "@808档案")]
    [TestCase("@basementangel", "@地下室天使")]
    [TestCase("@busstop.wav", "@公交站.wav")]
    [TestCase("@nightbus.mp3", "@夜班车.mp3")]
    [TestCase("@barcounter_16", "@小节计数器_16")]
    [TestCase("@pocketwatcher", "@节奏观察员")]
    public void ForumAuthorsHaveChineseDisplayNames(string author,
        string expected)
    {
        Assert.AreEqual(expected, LocalizedAuthor(author, false));
        Assert.AreEqual(author, LocalizedAuthor(author, true));
    }

    [Test]
    public void ForumBrandUsesForumInChineseAndBbsInEnglish()
    {
        var method = typeof(ShowMeTheRapDemo).GetMethod("ReleaseForumBrand",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.AreEqual("UNDERGO 论坛", method.Invoke(null,
            new object[] { false }));
        Assert.AreEqual("UNDERGO BBS", method.Invoke(null,
            new object[] { true }));
    }

    [Test]
    public void FullDesktopAndTaskbarFitProductionCanvas()
    {
        Assert.AreEqual(new Rect(0, 0, 1180, 708), R(0, 0, 1600, 900));
        var taskbar = R(0, 850, 1600, 50);
        Assert.AreEqual(708f, taskbar.yMax, .01f);
        Assert.Greater(taskbar.height, 36f);
    }

    [Test]
    public void DesktopFitsInsideOriginalMonitorAndPreservesBezel()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var plate = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopMonitorRect", flags)
            .Invoke(null, null);
        var screen = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopScreenRect", flags)
            .Invoke(null, null);
        var desktop = Cell("ReleaseDesktopContentRect", R(0, 0, 1600, 900));
        Assert.AreEqual(screen.x, desktop.x, .01f);
        Assert.AreEqual(screen.y, desktop.y, .01f);
        Assert.AreEqual(screen.xMax, desktop.xMax, .01f);
        Assert.AreEqual(screen.yMax, desktop.yMax, .01f);
        Assert.Greater(screen.xMin - plate.xMin, 80f);
        Assert.Greater(plate.xMax - screen.xMax, 140f);
        Assert.Greater(screen.yMin - plate.yMin, 60f);
        Assert.Greater(plate.yMax - screen.yMax, 70f);
        // The zoomed artwork must cover the canvas, without the old top gap.
        Assert.LessOrEqual(plate.xMin, 0f);
        Assert.LessOrEqual(plate.yMin, 0f);
        Assert.GreaterOrEqual(plate.xMax, 1180f);
        Assert.GreaterOrEqual(plate.yMax, 708f);
        Assert.GreaterOrEqual(screen.width / 1180f, .96f);
        Assert.GreaterOrEqual(screen.height / 708f, .88f);
        var settings = (Rect)typeof(ShowMeTheRapDemo).GetMethod("SettingsButtonRect", flags)
            .Invoke(null, null);
        Assert.IsFalse(screen.Overlaps(settings));
        // The baked glass and the live UI still share exactly the same edges.
        Assert.AreEqual(screen.x, plate.x + 134f / 1672f * plate.width, .01f);
        Assert.AreEqual(screen.y, plate.y + 102f / 941f * plate.height, .01f);
        Assert.AreEqual(screen.width, 1324f / 1672f * plate.width, .01f);
        Assert.AreEqual(screen.height, 724f / 941f * plate.height, .01f);
    }

    [Test]
    public void EmbeddedControlsAndTutorialTargetsShareTheRenderTransform()
    {
        var matrix = (Matrix4x4)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopScreenMatrix",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        foreach (var rect in new[]
                 {
                     R(1027, 677, 528, 93), R(927, 752, 330, 48),
                     R(405, 254, 890, 500), R(1328, 652, 214, 56),
                     R(1560, 31, 24, 27), R(0, 850, 1600, 50)
                 })
        {
            var target = Cell("ReleaseDesktopContentRect", rect);
            var center = (Vector2)matrix.MultiplyPoint3x4(rect.center);
            Assert.Less(Vector2.Distance(target.center, center), .01f);
            var pointer = (Vector2)matrix.inverse.MultiplyPoint3x4(target.center);
            Assert.IsTrue(rect.Contains(pointer), "Screen-space pointer must hit the original control.");
        }
    }

    [Test]
    public void PublishPanelsAreSeparateAndAboveTaskbar()
    {
        var list = R(31, 137, 655, 515);
        var info = R(707, 137, 848, 300);
        var settings = R(707, 450, 848, 202);
        var tips = R(32, 677, 870, 93);
        var upload = R(1027, 677, 528, 93);
        Assert.IsFalse(list.Overlaps(info));
        Assert.IsFalse(list.Overlaps(settings));
        Assert.IsFalse(info.Overlaps(settings));
        Assert.IsFalse(tips.Overlaps(upload));
        Assert.Less(tips.yMax, R(0, 850, 1600, 50).y);
    }

    [Test]
    public void PublishCoverIsSquareOnScreenAndDoesNotCrowdFileInfo()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var cover = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopPublishCoverRect", flags)
            .Invoke(null, null);
        var rows = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopPublishInfoRowsRect", flags)
            .Invoke(null, null);
        var panel = R(707, 137, 848, 300);
        var heading = R(724, 143, 790, 38);
        var caption = R(727, 408, 240, 24);
        Assert.IsTrue(panel.Contains(cover.min) && panel.Contains(cover.max));
        Assert.IsTrue(panel.Contains(rows.min) && panel.Contains(rows.max));
        Assert.IsTrue(panel.Contains(caption.min) && panel.Contains(caption.max));
        Assert.IsFalse(cover.Overlaps(rows));
        Assert.IsFalse(cover.Overlaps(heading));
        Assert.IsFalse(cover.Overlaps(caption));
        var visible = Cell("ReleaseDesktopContentRect", cover);
        Assert.AreEqual(visible.width, visible.height, .01f);
        Assert.GreaterOrEqual(visible.width, 140f);
        Assert.GreaterOrEqual(rows.width - 115f, 270f,
            "Keep readable metadata space after the label column.");
    }

    [Test]
    public void ResultAndThreadActionsStayInsideWindow()
    {
        var resultAction = R(927, 752, 330, 48);
        var backAction = R(1275, 752, 280, 48);
        var threadAction = R(1328, 652, 214, 56);
        var window = R(10, 17, 1580, 827);
        Assert.IsTrue(window.Contains(resultAction.min) && window.Contains(resultAction.max));
        Assert.IsTrue(window.Contains(backAction.min) && window.Contains(backAction.max));
        Assert.IsTrue(window.Contains(threadAction.min) && window.Contains(threadAction.max));
    }

    [Test]
    public void LegacyNestedRepliesDoNotAffectTheVisibleCommentWindow()
    {
        var style = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 14,
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.UpperLeft
        };
        var method = typeof(ShowMeTheRapDemo).GetMethod(
            "ReleaseDesktopFirstVisibleForLatest",
            BindingFlags.Static | BindingFlags.NonPublic);
        var comments = new[] { "first", "second", "third" };
        var emptyReplies = new[] { "", "", "" };
        var legacyReplies = new[]
        {
            "@one: old nested reply that should be ignored",
            "@two: another old nested reply that should be ignored",
            "@three: a final old nested reply that should be ignored"
        };
        var withoutReplies = (int)method.Invoke(null,
            new object[] { comments, emptyReplies, 3, style, 150f });
        var withLegacyReplies = (int)method.Invoke(null,
            new object[] { comments, legacyReplies, 3, style, 150f });

        Assert.AreEqual(withoutReplies, withLegacyReplies,
            "Nested reply data must not change release comment layout.");
    }

    [Test]
    public void ResultContinueOpensThreadInOneAction()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = new GameObject("Release desktop transition test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            typeof(ShowMeTheRapDemo).GetField("releaseSequenceStartedAt", flags).SetValue(demo, Time.unscaledTime - 20f);
            typeof(ShowMeTheRapDemo).GetField("releaseScoreAcknowledged", flags).SetValue(demo, true);
            typeof(ShowMeTheRapDemo).GetMethod("OpenReleaseDesktopThread", flags).Invoke(demo, null);
            Assert.IsTrue((bool)typeof(ShowMeTheRapDemo).GetField("releaseScoreAcknowledged", flags).GetValue(demo));
            Assert.IsTrue((bool)typeof(ShowMeTheRapDemo).GetField("releaseResultAcknowledged", flags).GetValue(demo));
        }
        finally { Object.DestroyImmediate(host); }
    }

    [Test]
    public void SongTableUsesAlignedNonOverlappingColumns()
    {
        var row = new Rect(0f, 0f, R(49, 222, 615, 364).width - 20f, 36f);
        var name = Cell("ReleaseDesktopSongNameCell", row);
        var duration = Cell("ReleaseDesktopSongDurationCell", row);
        var modified = Cell("ReleaseDesktopSongModifiedCell", row);
        Assert.AreEqual(row.y, name.y);
        Assert.AreEqual(row.height, name.height);
        Assert.LessOrEqual(name.xMax, duration.x);
        Assert.LessOrEqual(duration.xMax, modified.x);
        Assert.AreEqual(row.xMax, modified.xMax, .01f);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SwitchingReleaseModesPreservesSongAndRechecksEligibility(bool songSelected)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = new GameObject("Release mode selection test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        var selected = type.GetField("selectedReleaseMusicFileId", flags);
        var id = songSelected ? "selected-master" : "";
        selected.SetValue(demo, id);
        var master = new MusicFileData { id = "selected-master", type = MusicFileType.FullMix, lyricTaskIndex = -1, lyricDraft = "" };
        try
        {
            foreach (var route in new[] { 0, 1, 1, 0, 1, 0 })
            {
                type.GetMethod("SelectReleaseRoute", flags).Invoke(demo, new object[] { route });
                Assert.AreEqual(id, selected.GetValue(demo), "Mode changes must not clear or auto-select a song.");
                Assert.AreEqual(route, type.GetField("releaseRouteSelection", flags).GetValue(demo));
                Assert.AreEqual(route == 1, type.GetField("freeSessionMode", flags).GetValue(demo));
                var readiness = (TaskReleaseReadiness)type.GetMethod("TaskReleaseReadinessFor", flags)
                    .Invoke(demo, new object[] { master });
                Assert.AreEqual(route == 1 ? TaskReleaseReadiness.Ready : TaskReleaseReadiness.MissingLyricsAndRecording,
                    readiness, "Keeping the master must not bypass task requirements.");
            }
        }
        finally { Object.DestroyImmediate(host); }
    }

    [Test]
    public void TitleBarLabelsShareTheTitleBarCenterline()
    {
        var bar = R(17, 25, 1566, 45);
        var title = R(32, 25, 720, 45);
        var status = R(760, 25, 360, 45);
        var clock = R(1328, 25, 190, 45);
        Assert.AreEqual(bar.center.y, title.center.y, .01f);
        Assert.AreEqual(bar.center.y, status.center.y, .01f);
        Assert.AreEqual(bar.center.y, clock.center.y, .01f);
    }

    [TestCase(494f)]
    [TestCase(548f)]
    [TestCase(602f)]
    [TestCase(484f)]
    [TestCase(527f)]
    [TestCase(570f)]
    [TestCase(613f)]
    public void ScoreRowColumnsShareACenterlineWithoutOverlap(float y)
    {
        var row = R(612, y, 805, 31);
        var label = Cell("ReleaseDesktopScoreLabelRect", row);
        var meter = Cell("ReleaseDesktopScoreMeterRect", row);
        var value = Cell("ReleaseDesktopScoreValueRect", row);
        foreach (var rect in new[] { label, meter, value })
        {
            Assert.AreEqual(row.center.y, rect.center.y, .01f);
            var visible = Cell("ReleaseDesktopContentRect", rect);
            Assert.AreEqual(Cell("ReleaseDesktopContentRect", row).center.y,
                visible.center.y, .01f, "Keep alignment after the monitor transform.");
        }
        Assert.Greater(meter.x - label.xMax, 8f);
        Assert.Greater(value.x - meter.xMax, 8f);
        Assert.LessOrEqual(value.xMax, R(10, 17, 1580, 827).xMax);
    }

    [TestCase("BEAT SCORE")]
    [TestCase("EXPERIMENTAL")]
    [TestCase("LYRIC RELEVANCE")]
    [TestCase("OVERALL SCORE")]
    [TestCase("BEAT 评分")]
    [TestCase("实验性")]
    [TestCase("歌词相关度")]
    [TestCase("综合评分")]
    public void ScoreRowCaptionsAndNumbersFitTheirColumns(string caption)
    {
        var style = (GUIStyle)typeof(ShowMeTheRapDemo)
            .GetMethod("CreateReleaseDesktopTextStyle", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { new GUIStyle
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                fontStyle = FontStyle.Bold
            }, 18 });
        var row = R(612, 494, 805, 31);
        var label = Cell("ReleaseDesktopScoreLabelRect", row);
        var value = Cell("ReleaseDesktopScoreValueRect", row);
        var text = new GUIContent(caption);
        var number = new GUIContent("055 / 100");
        Assert.LessOrEqual(style.CalcSize(text).x, label.width);
        Assert.LessOrEqual(style.CalcSize(number).x, value.width);
        Assert.LessOrEqual(style.CalcSize(text).y, label.height);
        Assert.LessOrEqual(style.CalcSize(number).y, value.height);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void MissingPerformanceExplanationFitsWithoutOverlappingGrade(int language)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        var host = new GameObject("Incomplete grade layout test"); host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            void Set(string name, object value) => type.GetField(name, flags).SetValue(demo, value);
            Set("suppressCareerSaveForTitleReload", true);
            Set("firstChapterMusicLibraryLoaded", true);
            Set("stage", System.Enum.Parse(type.GetField("stage", flags).FieldType, "Release"));
            Set("uiLanguageIndex", language); Set("gameLanguageIndex", language);
            var master = new MusicFileData { id = "legacy", type = MusicFileType.FullMix,
                vocalEvidence = new MusicVocalEvidence { version = 1, unknown = true } };
            ((System.Collections.Generic.List<MusicFileData>)type.GetField("firstChapterMusicLibrary", flags)
                .GetValue(demo)).Add(master);
            Set("selectedReleaseMusicFileId", master.id);
            var grade = (Rect)type.GetMethod("ReleaseDesktopGradeValueRect", statics).Invoke(null, null);
            var note = (Rect)type.GetMethod("ReleaseDesktopGradeNoteRect", statics).Invoke(null, null);
            var panel = R(420, 177, 330, 270);
            Assert.IsFalse(grade.Overlaps(note));
            Assert.IsTrue(panel.Contains(note.min) && panel.Contains(note.max));
            var style = new GUIStyle { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                fontSize = 14, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            var caption = (string)type.GetProperty("ReleaseOverallGradeNote", flags).GetValue(demo);
            Assert.LessOrEqual(style.CalcHeight(new GUIContent(caption), note.width), note.height);
            style.fontSize = 12;
            var hint = (string)type.GetProperty("ReleaseMissingPerformanceHint", flags).GetValue(demo);
            var hintRect = R(798, 401, 730, 34);
            Assert.LessOrEqual(style.CalcHeight(new GUIContent(hint), hintRect.width), hintRect.height);
            Assert.Greater(hintRect.y, R(798, 316, 165, 70).yMax);
            Assert.AreEqual("--", type.GetMethod("ReleaseScoreText", statics).Invoke(null, new object[] { -1 }));
        }
        finally { Object.DestroyImmediate(host); }
    }

    [TestCase(0, "已根据完成歌词整体评定", "限制综合等级")]
    [TestCase(1, "COMPLETED LYRIC REVIEWED", "CAPS THE GRADE")]
    public void TaskRelevanceHintExplainsWholeLyricReviewAndGradeCap(
        int language, string expectedReview, string expectedConsequence)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        var host = new GameObject("Task relevance result hint test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            type.GetField("uiLanguageIndex", flags).SetValue(demo, language);
            type.GetField("gameLanguageIndex", flags).SetValue(demo, language);
            type.GetField("briefIndex", flags).SetValue(demo, 0);
            type.GetField("releaseTaskRelevanceScore", flags).SetValue(demo, 12);
            type.GetField("lyrics", flags).SetValue(demo,
                language == 0 ? "今天只是天气很好" : "the weather is nice today");
            var hint = (string)type.GetMethod("ReleaseTaskRelevanceHint", flags)
                .Invoke(demo, null);
            StringAssert.Contains(expectedReview, hint);
            StringAssert.Contains(expectedConsequence, hint);
        }
        finally { Object.DestroyImmediate(host); }
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Release Desktop")]
    public static void RunChecks()
    {
        var suite = new ReleaseDesktopLayoutTests();
        suite.FullDesktopAndTaskbarFitProductionCanvas();
        suite.DesktopFitsInsideOriginalMonitorAndPreservesBezel();
        suite.EmbeddedControlsAndTutorialTargetsShareTheRenderTransform();
        suite.PublishPanelsAreSeparateAndAboveTaskbar();
        suite.PublishCoverIsSquareOnScreenAndDoesNotCrowdFileInfo();
        suite.ResultAndThreadActionsStayInsideWindow();
        suite.ResultContinueOpensThreadInOneAction();
        suite.SongTableUsesAlignedNonOverlappingColumns();
        suite.TitleBarLabelsShareTheTitleBarCenterline();
        suite.SettingsTextCentersDespiteInheritedPhoneLayout();
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(494f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(548f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(602f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(484f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(527f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(570f);
        suite.ScoreRowColumnsShareACenterlineWithoutOverlap(613f);
        foreach (var caption in new[]
                 { "BEAT SCORE", "EXPERIMENTAL", "LYRIC RELEVANCE", "OVERALL SCORE",
                     "BEAT 评分", "实验性", "歌词相关度", "综合评分" })
            suite.ScoreRowCaptionsAndNumbersFitTheirColumns(caption);
        suite.SwitchingReleaseModesPreservesSongAndRechecksEligibility(false);
        suite.SwitchingReleaseModesPreservesSongAndRechecksEligibility(true);
        Debug.Log("[RELEASE DESKTOP TESTS] 18 checks passed.");
    }

    [Test]
    public void SettingsTextCentersDespiteInheritedPhoneLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = new GameObject("Release settings style reload test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var inherited = new GUIStyle
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                alignment = TextAnchor.UpperLeft,
                fixedHeight = 16f,
                fixedWidth = 80f,
                padding = new RectOffset(8, 8, 1, 16),
                contentOffset = new Vector2(0f, -8f)
            };
            typeof(ShowMeTheRapDemo).GetField("phoneNavStyle", flags).SetValue(demo, inherited);
            // Reproduce an Editor reload with all old style fields still present.
            foreach (var field in typeof(ShowMeTheRapDemo).GetFields(flags))
                if (field.FieldType == typeof(GUIStyle) && field.Name.StartsWith("releaseDesktop"))
                    field.SetValue(demo, new GUIStyle(inherited));
            typeof(ShowMeTheRapDemo).GetMethod("EnsureReleaseDesktopStyles", flags).Invoke(demo, null);
            var actual = (GUIStyle)typeof(ShowMeTheRapDemo).GetField("releaseDesktopSmall", flags).GetValue(demo);
            var expected = new GUIStyle
            {
                font = inherited.font, fontSize = 14, alignment = TextAnchor.MiddleLeft
            };
            var text = new GUIContent("UNDERGO BBS");
            foreach (var height in new[] { 34f, 42f, 60f })
            {
                var rect = R(1135, 526, 385, height);
                Assert.AreEqual(expected.GetCursorPixelPosition(rect, text, 0).y,
                    actual.GetCursorPixelPosition(rect, text, 0).y, .01f);
            }
            Assert.AreEqual(expected.CalcSize(text), actual.CalcSize(text));
            var screen = (Rect)typeof(ShowMeTheRapDemo).GetMethod("ReleaseDesktopScreenRect",
                BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.GreaterOrEqual(actual.fontSize * screen.height / 708f, 12f,
                "Body text must remain readable after the monitor transform.");
            var header = (GUIStyle)typeof(ShowMeTheRapDemo).GetField("releaseDesktopTableHeader", flags).GetValue(demo);
            var row = new Rect(0, 0, R(49, 222, 615, 364).width - 20f, 36f);
            Assert.LessOrEqual(header.CalcSize(new GUIContent("DURATION")).x,
                Cell("ReleaseDesktopSongDurationCell", row).width);
            Assert.LessOrEqual(header.CalcSize(new GUIContent("MODIFIED")).x,
                Cell("ReleaseDesktopSongModifiedCell", row).width);
        }
        finally { Object.DestroyImmediate(host); }
    }
}
