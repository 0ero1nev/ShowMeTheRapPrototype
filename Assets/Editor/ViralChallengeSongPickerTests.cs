using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ViralChallengeSongPickerTests
{
    private const BindingFlags PrivateInstance =
        BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject host;
    private ShowMeTheRapDemo demo;
    private List<MusicFileData> library;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Viral song picker test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        library = Get<List<MusicFileData>>("firstChapterMusicLibrary");
        library.Clear();
        Set("firstChapterMusicLibraryLoaded", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void PickerReturnsEveryReleasedMasterIncludingSameTaskRemixes()
    {
        var firstMix = ReleasedMix("task-zero-a", 0);
        var secondMix = ReleasedMix("task-zero-b", 0);
        var freeMix = ReleasedMix("free-release", -1);
        library.Add(firstMix);
        library.Add(new MusicFileData
        {
            id = "draft",
            type = MusicFileType.FullMix,
            hasBeenReleased = false
        });
        library.Add(secondMix);
        library.Add(freeMix);

        var songs = Invoke<List<MusicFileData>>(
            "ViralReleasedSongsNewestFirst");

        CollectionAssert.AreEqual(
            new[] { freeMix, secondMix, firstMix }, songs);
    }

    [Test]
    public void SelectingSameTaskRemixesKeepsTheirFileIdentityDistinct()
    {
        var firstMix = ReleasedMix("task-zero-a", 0);
        var secondMix = ReleasedMix("task-zero-b", 0);
        library.Add(firstMix);
        library.Add(secondMix);
        var select = typeof(ShowMeTheRapDemo).GetMethod(
            "SelectViralSongAndPreview", PrivateInstance, null,
            new[] { typeof(MusicFileData) }, null);

        select.Invoke(demo, new object[] { firstMix });
        Assert.AreEqual(0, Get<int>("viralSelectedSong"));
        Assert.AreEqual(firstMix.id,
            Get<string>("viralSelectedMusicFileId"));

        select.Invoke(demo, new object[] { secondMix });
        Assert.AreEqual(0, Get<int>("viralSelectedSong"));
        Assert.AreEqual(secondMix.id,
            Get<string>("viralSelectedMusicFileId"));
    }

    [Test]
    public void FreeReleaseUsesPlayableTrackFiveBalanceSlot()
    {
        Assert.AreEqual(4, Invoke<int>("ViralSongSlotForPublishedSong",
            ReleasedMix("free-release", -1)));
    }

    [Test]
    public void SelectedSongCanStartWithoutFinishingPreview()
    {
        Set("viralSelectedSong", 0);
        Set("liveMusicPreviewCompletedSong", int.MinValue);

        Assert.IsTrue(Invoke<bool>("LiveMusicPreviewCanStart"));
    }

    private static MusicFileData ReleasedMix(string id, int task) =>
        new MusicFileData
        {
            id = id,
            displayName = id + ".wav",
            type = MusicFileType.FullMix,
            hasBeenReleased = true,
            lyricTaskIndex = task
        };

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, PrivateInstance).GetValue(demo);

    private void Set(string name, object value) =>
        typeof(ShowMeTheRapDemo).GetField(name, PrivateInstance)
            .SetValue(demo, value);

    private T Invoke<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, PrivateInstance)
            .Invoke(demo, args);
}
