using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class FreeLyricStoryIntegrationTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private string[] Inputs => Get<string[]>("firstChapterTemplateInputs");

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Free story test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("freeSessionMode", true);
        Set("producerCollabActive", false);
        Set("specialDissActive", false);
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("lyricBuilderThemeBriefIndex", 0);
        Set("localAiEnabled", false);
        Inputs[0] = "时间";
        FreeLyricStoryPlanner.TryParse("时间在这流淌，方向模糊\n" +
            "墙上的钟停了，我却还在{blank}\n他们说错过的东西不会{blank}", FreeLyricStoryPlanner.Build("时间", 0),
            false, out var plan);
        Set("firstChapterFreeStoryPlan", plan);
        var lines = Get<LyricLineSelection[]>("lyricBuilderLines");
        for (var index = 0; index < lines.Length; index++) lines[index] = new LyricLineSelection();
        Set("stillAliveLyricTheme", Call("BuildFreeSessionLyricMode"));
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo).GetField(name, Private).GetValue(demo);
    private void Set(string name, object value) => typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);

    [Test]
    public void RuntimeKeepsTheStoryButLeavesTheWholeFourthLineToThePlayer()
    {
        Inputs[1] = "等你";
        Inputs[2] = "回来";
        Inputs[3] = "天亮之前，我想再见你一次";
        Assert.AreEqual("天亮之前，我想再见你一次", Call("BuildFirstChapterTemplateLine", 3));
        Set("lyricBuilderLineIndex", 3);
        var template = (LyricTemplate)Call("CurrentFirstChapterLyricTemplate");
        Assert.AreEqual("full_line", template.blankType);
        Assert.IsEmpty(template.sentenceStart);
        Assert.IsEmpty(template.sentenceEnd);
        var third = Call("BuildFirstChapterTemplateLine", 2);
        Inputs[1] = "诗歌";
        Assert.AreEqual(third, Call("BuildFirstChapterTemplateLine", 2));
        Assert.AreEqual(Call("AdaptiveFirstChapterStarter", 2, "随便一行"),
            Call("AdaptiveFirstChapterStarter", 2, "诗歌"));
    }

    [Test]
    public void FourthLineIsScoredAsACompleteSentence()
    {
        object[] args = { 3, "见你", null };
        Assert.Less((int)Call("FirstChapterInputMeaningScore", args), 45);
        args = new object[] { 3, "天亮之前，我想再见你一次", null };
        Assert.GreaterOrEqual((int)Call("FirstChapterInputMeaningScore", args), 45);
    }

    [Test]
    public void HeartbreakReadableFillUsesTheSameMeaningCheckAsEarlierTasks()
    {
        Set("freeSessionMode", false);
        Set("lyricBuilderThemeBriefIndex", 3);
        object[] args = { 1, "今天吃面", null };

        Assert.That((int)Call("FirstChapterInputMeaningScore", args),
            Is.EqualTo(84));
        Assert.That(args[2], Is.EqualTo(""));
    }

    [Test]
    public void RhymeUsesTheEndingOfThePlayersWholeLine()
    {
        Inputs[3] = "天亮之前，我想再见你一次";
        Assert.AreEqual(Call("FirstChapterRhymeKeyFromText", "一次"), Call("FirstChapterInputRhymeKey", 3));
    }

    [Test]
    public void ThemeChangeReopensLaterLinesWithoutDeletingPlayerWords()
    {
        Inputs[1] = "等你";
        var lines = Get<LyricLineSelection[]>("lyricBuilderLines");
        lines[1].confirmed = lines[2].confirmed = lines[3].confirmed = true;
        Call("InvalidateFirstChapterAiOpening");
        Inputs[0] = "梦想";
        Assert.IsFalse(lines[1].confirmed);
        Assert.IsFalse(lines[2].confirmed);
        Assert.IsFalse(lines[3].confirmed);
        Assert.AreEqual("等你", Inputs[1]);
        Assert.AreEqual("dream", ((FreeLyricStoryPlan)Call("CurrentFreeLyricStoryPlan")).kind);
    }

    [Test]
    public void OldRequestsCannotOverwriteANewThemeOrLanguage()
    {
        Set("stage", Enum.Parse(typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, "Lyrics"));
        Set("firstChapterAiOpeningGeneration", 7);
        Assert.IsTrue((bool)Call("CanApplyFreeLyricStoryPlan", 7, "时间", false));
        Assert.IsFalse((bool)Call("CanApplyFreeLyricStoryPlan", 6, "时间", false));
        Assert.IsFalse((bool)Call("CanApplyFreeLyricStoryPlan", 7, "梦想", false));
        Assert.IsFalse((bool)Call("CanApplyFreeLyricStoryPlan", 7, "时间", true));
    }

    private void ConfigureEnglishFeat()
    {
        Set("freeSessionMode", false);
        Set("producerCollabActive", true);
        Set("uiLanguageIndex", 1);
        Set("gameLanguageIndex", 1);
        Set("lyricBuilderThemeBriefIndex", 3);
        Set("lyricBuilderLineIndex", 0);
        Inputs[0] = "me and you";
        Set("firstChapterFreeStoryPlan", null);
    }

    private void ConfigureChineseFeat()
    {
        Set("freeSessionMode", false);
        Set("producerCollabActive", true);
        Set("uiLanguageIndex", 0);
        Set("gameLanguageIndex", 0);
        Set("lyricBuilderThemeBriefIndex", 3);
        Set("lyricBuilderLineIndex", 0);
        Inputs[0] = "未来方向";
        Set("firstChapterFreeStoryPlan", null);
    }

    [Test]
    public void OfflineEnglishFeatUsesOneStoryWithoutBecomingAFreeSession()
    {
        ConfigureEnglishFeat();
        Assert.IsTrue((bool)Call("UsesFreeStoryPlanLyrics"));
        Assert.IsFalse((bool)Call("TryBeginFirstChapterAiOpening"));
        var plan = Get<FreeLyricStoryPlan>("firstChapterFreeStoryPlan");
        Assert.IsNotNull(plan);
        Assert.AreEqual("relationship", plan.kind);
        Assert.AreEqual(plan.Opening(true), Call("BuildFirstChapterTemplateLine", 0));
        Assert.AreEqual(plan.Opening(true), Get<string>("firstChapterAiOpeningLine"));
        Assert.IsFalse(FreeLyricStoryPlanner.HasEnglishWritingScaffold(plan.Opening(true)));
        Assert.IsFalse(Get<bool>("freeSessionMode"));
        Assert.IsTrue(Get<bool>("producerCollabActive"));

        Set("lyricBuilderLineIndex", 1);
        var template = (LyricTemplate)Call("CurrentFirstChapterLyricTemplate");
        Assert.AreEqual("story_moment", template.blankType);
        Assert.AreEqual(plan.Starter(1, true), template.sentenceStart);
        Assert.AreEqual(Call("AdaptiveFirstChapterStarter", 2, "speaker wall"),
            Call("AdaptiveFirstChapterStarter", 2, "me and you"));
        Inputs[3] = "I still reach for you before I turn out the light";
        Assert.AreEqual(Inputs[3], Call("BuildFirstChapterTemplateLine", 3));
    }

    [Test]
    public void OfflineChineseFeatGeneratesTheOpeningAndContinuationsAsOneStory()
    {
        ConfigureChineseFeat();
        Assert.IsTrue((bool)Call("UsesFreeStoryPlanLyrics"));
        Assert.IsFalse((bool)Call("TryBeginFirstChapterAiOpening"));
        var plan = Get<FreeLyricStoryPlan>("firstChapterFreeStoryPlan");
        Assert.IsNotNull(plan);
        Assert.AreEqual("dream", plan.kind);
        Assert.AreEqual(plan.Opening(false),
            Call("BuildFirstChapterTemplateLine", 0));
        Assert.AreEqual(plan.Opening(false),
            Get<string>("firstChapterAiOpeningLine"));

        Set("lyricBuilderLineIndex", 1);
        var template = (LyricTemplate)Call("CurrentFirstChapterLyricTemplate");
        Assert.AreEqual("story_moment", template.blankType);
        Assert.AreEqual(plan.Starter(1, false), template.sentenceStart);
        Assert.That(template.sentenceStart,
            Does.Not.Contain("音箱震落墙上的灰"));
        Assert.AreEqual(Call("AdaptiveFirstChapterStarter", 2, "第一句甲"),
            Call("AdaptiveFirstChapterStarter", 2, "第一句乙"));
        Assert.IsFalse(Get<bool>("freeSessionMode"));
        Assert.IsTrue(Get<bool>("producerCollabActive"));
    }

    [Test]
    public void ReconfirmingScreenshotOpeningReplacesItButKeepsThePlayersWords()
    {
        ConfigureEnglishFeat();
        Set("firstChapterAiOpeningSeed", "me and you");
        Set("firstChapterAiOpeningLine", "The recording light comes on; I leave the first line with me and you");
        Inputs[1] = "call";
        Inputs[2] = "the wall";
        Inputs[3] = "I thought I was over you until you called";
        var lines = Get<LyricLineSelection[]>("lyricBuilderLines");
        lines[1].confirmed = lines[2].confirmed = lines[3].confirmed = true;
        Assert.IsFalse((bool)Call("TryBeginFirstChapterAiOpening"));
        Assert.IsFalse(FreeLyricStoryPlanner.HasEnglishWritingScaffold(Get<string>("firstChapterAiOpeningLine")));
        Assert.AreEqual("call", Inputs[1]);
        Assert.AreEqual("the wall", Inputs[2]);
        Assert.AreEqual("I thought I was over you until you called", Inputs[3]);
        Assert.IsFalse(lines[1].confirmed);
        Assert.IsFalse(lines[2].confirmed);
        Assert.IsFalse(lines[3].confirmed);
    }

    [TestCase(false, true, false, 0, true)]
    [TestCase(false, true, false, 1, true)]
    [TestCase(false, false, false, 1, false)]
    [TestCase(false, true, true, 1, false)]
    [TestCase(true, false, false, 1, true)]
    public void FeatStoryRoutingLeavesOtherTaskModesAlone(bool free, bool feat, bool diss,
        int language, bool storyMode)
    {
        Set("freeSessionMode", free);
        Set("producerCollabActive", feat);
        Set("specialDissActive", diss);
        Set("uiLanguageIndex", language);
        Set("gameLanguageIndex", language);
        Assert.AreEqual(storyMode, Call("UsesFreeStoryPlanLyrics"));
    }

    [TestCase(false, false, false, 0)]
    [TestCase(false, false, false, 1)]
    [TestCase(false, false, false, 2)]
    [TestCase(false, false, false, 3)]
    [TestCase(true, false, false, 0)]
    [TestCase(true, true, false, 0)]
    [TestCase(false, true, false, 0)]
    [TestCase(true, false, true, 0)]
    public void EveryModeUsesAFullLineEnding(bool free, bool feat, bool diss, int task)
    {
        Set("freeSessionMode", free);
        Set("producerCollabActive", feat);
        Set("specialDissActive", diss);
        Set("lyricBuilderThemeBriefIndex", task);
        Set("lyricBuilderLineIndex", 3);
        Set("firstChapterLyricTemplates", null);
        var template = (LyricTemplate)Call("CurrentFirstChapterLyricTemplate");
        Assert.AreEqual("full_line", template.blankType);
        Assert.IsEmpty(template.sentenceStart);
        Assert.IsEmpty(template.sentenceEnd);
        Assert.AreEqual("", Call("BuildFirstChapterTemplateLine", 3));
        Assert.AreEqual("", Call("AdaptiveFirstChapterStarter", 3, "任意一句"));
        Inputs[3] = "我会留下这首歌";
        Assert.AreEqual(Inputs[3], Call("BuildFirstChapterTemplateLine", 3));
    }
}
