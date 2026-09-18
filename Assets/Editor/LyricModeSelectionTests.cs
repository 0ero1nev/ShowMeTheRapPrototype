using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class LyricModeSelectionTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Lyric mode selection test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [Test]
    public void TaskModeIsRejectedBeforeTaskAcceptance()
    {
        Assert.IsFalse(Call<bool>("CanSelectFirstChapterTaskMode"));
        Assert.IsFalse(Call<bool>("TrySelectFirstChapterLyricMode", 0));
        Assert.AreEqual(-1, Get<int>("firstChapterLyricModeSelection"));
        Assert.IsFalse(Get<bool>("freeSessionMode"));
    }

    [Test]
    public void AcceptedIncompleteTaskUnlocksTaskMode()
    {
        Set("studioTaskAccepted", true);
        Set("briefIndex", 0);
        Get<bool[]>("completedTasks")[0] = false;

        Assert.IsTrue(Call<bool>("CanSelectFirstChapterTaskMode"));
        Assert.IsTrue(Call<bool>("TrySelectFirstChapterLyricMode", 0));
        Assert.AreEqual(0, Get<int>("firstChapterLyricModeSelection"));
        Assert.IsFalse(Get<bool>("freeSessionMode"));
    }

    [Test]
    public void CompletedTaskCannotReuseTaskModeEvenWithStaleAcceptanceFlag()
    {
        Set("studioTaskAccepted", true);
        Set("briefIndex", 0);
        Get<bool[]>("completedTasks")[0] = true;

        Assert.IsFalse(Call<bool>("CanSelectFirstChapterTaskMode"));
        Assert.IsFalse(Call<bool>("TrySelectFirstChapterLyricMode", 0));
    }

    [Test]
    public void FreeModeRemainsAvailableWithoutTask()
    {
        Assert.IsTrue(Call<bool>("TrySelectFirstChapterLyricMode", 1));
        Assert.AreEqual(1, Get<int>("firstChapterLyricModeSelection"));
        Assert.IsTrue(Get<bool>("freeSessionMode"));
    }

    [TestCase("producerCollabActive")]
    [TestCase("specialDissActive")]
    public void AuthoredSpecialTasksKeepTaskModeAvailable(string taskFlag)
    {
        Set(taskFlag, true);
        Assert.IsTrue(Call<bool>("CanSelectFirstChapterTaskMode"));
    }

    [Test]
    public void Track05DisablesTaskModeAndSteersToFreeMode()
    {
        Set("studioTaskAccepted", true);
        Set("track05MissionAccepted", true);
        Set("briefIndex", 4);
        Get<bool[]>("completedTasks")[4] = false;

        Assert.IsFalse(Call<bool>("CanSelectFirstChapterTaskMode"));
        Assert.IsFalse(Call<bool>("TrySelectFirstChapterLyricMode", 0));
        Assert.AreEqual(-1, Get<int>("firstChapterLyricModeSelection"));
        Assert.IsTrue(Call<bool>("TrySelectFirstChapterLyricMode", 1));
        Assert.AreEqual(1, Get<int>("firstChapterLyricModeSelection"));
        Assert.IsTrue(Get<bool>("freeSessionMode"));
    }
}
