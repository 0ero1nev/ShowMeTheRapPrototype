using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class BackboardBeatMixerTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Backboard Beat Mixer test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        if (demo != null)
            Set("suppressCareerSaveForTitleReload", true);
        ClearHotReloadSession();
        Object.DestroyImmediate(host);
    }

    [Test]
    public void PurchaseImmediatelyAddsBackboardBeatToMixerLibrary()
    {
        Set("cash", 1000);

        Call("BuyStoreItem", 12);

        Assert.IsTrue(Get<bool[]>("storePurchased")[12]);
        var file = Library().Find(entry =>
            entry != null && entry.id == "store_backboard_beat");
        Assert.IsNotNull(file);
        Assert.AreEqual(MusicFileType.Beat, file.type);
        Assert.AreEqual("Backboard Beat.wav", file.displayName);
        Assert.AreEqual(114f, file.bpm);
        Assert.IsNotNull(file.clip);
    }

    [Test]
    public void PurchasedBackboardBeatIsAlsoARecordingBacking()
    {
        Get<bool[]>("storePurchased")[12] = true;
        Set("firstChapterMusicLibraryLoaded", true);

        var files = (List<MusicFileData>)typeof(ShowMeTheRapDemo)
            .GetMethod("RecordingBackingFiles", Private).Invoke(demo, null);

        Assert.IsTrue(files.Exists(file =>
            file != null && file.id == "store_backboard_beat"));
    }

    [Test]
    public void ExistingPurchaseRepairsMissingBackboardMixerFile()
    {
        Get<bool[]>("storePurchased")[12] = true;
        Set("firstChapterMusicLibraryLoaded", true);

        Call("EnsureFirstChapterMusicLibrary");
        Call("EnsureFirstChapterMusicLibrary");

        Assert.AreEqual(1, Library().FindAll(entry =>
            entry != null && entry.id == "store_backboard_beat").Count);
    }

    [Test]
    public void HotReloadSnapshotRestoresEveryPurchasedBeatBeforeAutosave()
    {
        Set("suppressCareerSaveForTitleReload", false);
        Set("showingPrologue", false);
        Set("playerId", "HOT-RELOAD-TEST");
        var purchased = Get<bool[]>("storePurchased");
        purchased[12] = true;
        purchased[22] = true;

        Assert.IsTrue(Call<bool>("CaptureCareerHotReloadSnapshot"));
        purchased[12] = false;
        purchased[22] = false;

        Assert.IsTrue(Call<bool>("TryApplyCareerHotReloadSnapshot"));
        Assert.IsTrue(purchased[12]);
        Assert.IsTrue(purchased[22]);
    }

    private List<MusicFileData> Library() =>
        Get<List<MusicFileData>>("firstChapterMusicLibrary");

    private void Set(string name, object value) =>
        typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private void Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    private static void ClearHotReloadSession()
    {
        SessionState.EraseBool("ShowMeTheRap.CareerHotReloadPending");
        SessionState.EraseString("ShowMeTheRap.CareerHotReloadSnapshot");
    }
}
