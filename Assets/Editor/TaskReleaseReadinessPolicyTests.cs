using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class TaskReleaseReadinessPolicyTests
{
    [Test]
    public void TaskReleaseRequiresLyricsAndRecording()
    {
        Assert.That(TaskReleaseReadinessPolicy.Evaluate(true, false, false),
            Is.EqualTo(TaskReleaseReadiness.MissingLyricsAndRecording));
        Assert.That(TaskReleaseReadinessPolicy.Evaluate(true, false, true),
            Is.EqualTo(TaskReleaseReadiness.MissingLyrics));
        Assert.That(TaskReleaseReadinessPolicy.Evaluate(true, true, false),
            Is.EqualTo(TaskReleaseReadiness.MissingRecording));
        Assert.That(TaskReleaseReadinessPolicy.Evaluate(true, true, true),
            Is.EqualTo(TaskReleaseReadiness.Ready));
    }

    [Test]
    public void FreeReleaseDoesNotRequireTaskWork()
    {
        Assert.That(TaskReleaseReadinessPolicy.Evaluate(false, false, false),
            Is.EqualTo(TaskReleaseReadiness.Ready));
    }

    [Test]
    public void CompleteTaskLyricsRequireFourWrittenLines()
    {
        Assert.IsFalse(TaskReleaseReadinessPolicy.HasCompleteLyricDraft(""));
        Assert.IsFalse(TaskReleaseReadinessPolicy.HasCompleteLyricDraft(
            "只有一句占位词"));
        Assert.IsFalse(TaskReleaseReadinessPolicy.HasCompleteLyricDraft(
            "第一句\n第二句\n\n第三句"));
        Assert.IsTrue(TaskReleaseReadinessPolicy.HasCompleteLyricDraft(
            "第一句\n第二句\n第三句\n第四句"));
    }
}

public sealed class TaskReleaseGateTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string CompleteDraft = "第一句\n第二句\n第三句\n第四句";
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Task release gate test");
        host.SetActive(false); // No Awake, microphone or player-save writes.
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("releaseRouteSelection", 0);
        Set("briefIndex", 2);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private).Invoke(demo, args);
    private TaskReleaseReadiness Readiness(MusicFileData master) =>
        (TaskReleaseReadiness)Call("TaskReleaseReadinessFor", master);
    private static MusicFileData Master(int task, string draft = CompleteDraft) =>
        new MusicFileData
        {
            id = "test_master", type = MusicFileType.FullMix,
            lyricTaskIndex = task, lyricDraft = draft
        };

    [Test]
    public void InstrumentalCannotBorrowWorkspaceLyrics()
    {
        Set("lyrics", CompleteDraft);
        Set("tutorialLyricsGenerated", true);
        Assert.AreEqual(TaskReleaseReadiness.MissingLyricsAndRecording,
            Readiness(Master(-1, "")));
    }

    [Test]
    public void PreviousTaskMasterCannotCompleteCurrentTask()
    {
        Assert.AreEqual(TaskReleaseReadiness.MissingLyricsAndRecording,
            Readiness(Master(1)));
    }

    [Test]
    public void CurrentTaskSavedVocalAndLyricsCanBeReleased()
    {
        Assert.AreEqual(TaskReleaseReadiness.Ready, Readiness(Master(2)));
    }

    [Test]
    public void ExistingSfxMasterCanRecoverTaskVocalFromSourceSnapshot()
    {
        var vocal = new MusicFileData
        {
            id = "task_vocal", type = MusicFileType.Vocal,
            lyricTaskIndex = 2, lyricDraft = CompleteDraft
        };
        var master = new MusicFileData
        {
            id = "sfx_master", type = MusicFileType.FullMix,
            tags = new List<string> { "inserted-sfx" },
            sourceFileIds = new List<string> { vocal.id }
        };
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(vocal);

        Assert.AreEqual(TaskReleaseReadiness.Ready, Readiness(master));
    }

    [Test]
    public void PartialLyricsDoNotCountAsCompletedWriting()
    {
        Assert.AreEqual(TaskReleaseReadiness.MissingLyrics,
            Readiness(Master(2, "只有一句")));
    }

    [Test]
    public void FreeRouteDoesNotRequireCurrentTaskEvidence()
    {
        Set("releaseRouteSelection", 1);
        Assert.AreEqual(TaskReleaseReadiness.Ready, Readiness(Master(-1, "")));
    }

    [Test]
    public void LegacyRouteWithLyricsStillRequiresRecording()
    {
        Set("lyrics", CompleteDraft);
        Set("tutorialLyricsGenerated", true);
        Assert.AreEqual(TaskReleaseReadiness.MissingRecording, Readiness(null));
    }

    [Test]
    public void AuthoritativeGuardRejectsBeforeRewardsOrProgressChange()
    {
        var master = Master(-1, "");
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(master);
        Set("selectedReleaseMusicFileId", master.id);
        var previousCash = Get<int>("cash");
        var previousCount = Get<int>("releaseCount");
        Assert.IsFalse((bool)Call("GenerateRelease"));
        Assert.AreEqual(previousCash, Get<int>("cash"));
        Assert.AreEqual(previousCount, Get<int>("releaseCount"));
        Assert.IsNotEmpty(Get<string>("status"));
    }
}
