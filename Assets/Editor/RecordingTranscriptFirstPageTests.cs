using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RecordingTranscriptFirstPageTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Recorded transcript first-page test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    private void Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [Test]
    public void CompletedRecordingStartsTranscriptOnFirstPage()
    {
        Set("vocalClip", AudioClip.Create("Completed take", 4410, 1,
            44100, false));
        Set("transcribedLyrics",
            "第一行。\n第二行。\n第三行。\n第四行。\n第五行。\n第六行。");
        Set("transcriptViewportStart", 4);
        Set("transcriptViewportFollowsLatest", true);

        Call("ShowRecordedTranscriptFirstPage");
        var rows = Call<string[]>("BuildRecordLyricRows");

        Assert.AreEqual(0, Get<int>("transcriptViewportStart"));
        Assert.IsFalse(Get<bool>("transcriptViewportFollowsLatest"));
        Assert.AreEqual("第一行。", rows[0]);
        Assert.AreEqual("第四行。", rows[3]);
        StringAssert.Contains("PAGE 1/2",
            Call<string>("TranscriptViewportRangeLabel"));
    }
}
