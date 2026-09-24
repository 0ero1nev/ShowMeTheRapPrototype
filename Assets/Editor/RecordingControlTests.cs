using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class RecordingControlTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private GameObject audioHost;
    private ShowMeTheRapDemo demo;
    private AudioClip take;
    private RecordingControlTestWindow window;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Recording control test");
        host.SetActive(false); // No Awake, microphone access, or player-save writes.
        demo = host.AddComponent<ShowMeTheRapDemo>();
        audioHost = new GameObject("Recording test audio");
        Set("beatSource", audioHost.AddComponent<AudioSource>());
        Set("vocalSource", audioHost.AddComponent<AudioSource>());
        Set("suppressCareerSaveForTitleReload", true);
        Set("lastUiButtonSfxAt", float.PositiveInfinity);
        Set("uiLanguageIndex", 1);
        Set("stage", Enum.Parse(typeof(ShowMeTheRapDemo)
            .GetField("stage", Private).FieldType, "Record"));
        Set("beatButtonLabelStyle", new GUIStyle { fontSize = 18 });
        Set("beatSaveButtonStyle", new GUIStyle { fontSize = 14 });
    }

    [TearDown]
    public void TearDown()
    {
        if (window != null) window.Close();
        Object.DestroyImmediate(host);
        Object.DestroyImmediate(audioHost);
        if (take != null) Object.DestroyImmediate(take);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private | BindingFlags.Static).Invoke(demo, args);

    private void PrepareTake(bool hasTake)
    {
        if (!hasTake) return;
        take = AudioClip.Create("Previous take", 4410, 1, 44100, false);
        Set("vocalClip", take);
    }

    private void OpenControls(bool enabled = true)
    {
        window = ScriptableObject.CreateInstance<RecordingControlTestWindow>();
        window.draw = () =>
        {
            GUI.enabled = enabled;
            Call("DrawRecordingControls", enabled);
        };
        window.ShowUtility();
        window.position = new Rect(0f, 0f, 1180f, 720f);
        window.SendEvent(new Event { type = EventType.Layout });
        window.SendEvent(new Event { type = EventType.Repaint });
        Assert.Greater(window.drawCount, 0, "Exercise a real IMGUI context.");
    }

    private void Click(float x, float y, float width, float height)
    {
        var rect = (Rect)Call("RecordPlateRect", x, y, width, height);
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            window.SendEvent(new Event { type = type,
                mousePosition = rect.center, button = 0 });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RemovedRetakeAreaDoesNotStartRecording(bool hasTake)
    {
        PrepareTake(hasTake);
        OpenControls();
        Click(1005f, 735f, 175f, 175f);
        Assert.IsFalse(Get<bool>("isArmingRecording"));
        Assert.IsFalse(Get<bool>("isRecording"));
        Assert.AreSame(take, Get<AudioClip>("vocalClip"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RecordButtonArmsBothFirstAndReplacementTakes(bool hasTake)
    {
        PrepareTake(hasTake);
        OpenControls();
        // Intentionally stop before the asynchronous microphone/count-in work:
        // the inactive test host cannot run coroutines, but StartRecording must
        // still enter its arming state through the actual primary button.
        LogAssert.Expect(LogType.Error, new Regex("Coroutine couldn't be started.*inactive"));
        Click(675f, 710f, 290f, 205f);
        Assert.IsTrue(Get<bool>("isArmingRecording"));
        Assert.IsFalse(Get<bool>("isRecording"));
        Assert.AreSame(take, Get<AudioClip>("vocalClip"),
            "Keep the previous take until the next recording actually begins.");
    }

    [Test]
    public void DissVoiceInputArmsRecordingAndReplacesTheTypedDraft()
    {
        PrepareTake(true);
        Set("dissBattleOpen", true);
        Set("dissBattlePhase", 0);
        Set("dissBattleBars", "old typed attack");
        Set("dissTranscriptReady", true);
        Set("liveTranscript", "old live transcript");
        Set("transcribedLyrics", "old final transcript");

        // The inactive test host cannot run the asynchronous mic warmup, but
        // the Diss action must enter the shared recording state immediately.
        LogAssert.Expect(LogType.Error, new Regex(
            "Coroutine couldn't be started.*inactive"));
        Call("BeginDissRecording");

        Assert.IsTrue(Get<bool>("isArmingRecording"));
        Assert.IsFalse(Get<bool>("isRecording"));
        Assert.IsFalse(Get<bool>("dissTranscriptReady"));
        Assert.IsEmpty(Get<string>("dissBattleBars"));
        Assert.IsEmpty(Get<string>("liveTranscript"));
        Assert.IsEmpty(Get<string>("transcribedLyrics"));
        Assert.IsNull(Get<AudioClip>("vocalClip"));
    }

    [Test]
    public void GuidedRecordingShowsStablePlainLyricsInsteadOfDetectionColors()
    {
        Set("transcriptionUsesLyricGuide", true);
        Set("lyrics", "Our old photo stays by the bed\n" +
            "I leave your side untouched\nI could not pack it\nI play our favorite track");
        Set("isRecording", true);
        Set("guidedLyricProgress", .82f);
        Set("guidedConfirmedProgress", .46f);

        var rows = (string[])Call("BuildRecordLyricRows");
        Assert.AreEqual("Our old photo stays by the bed", rows[0]);
        Assert.AreEqual("I leave your side untouched", rows[1]);
        Assert.AreEqual("I could not pack it", rows[2]);
        Assert.AreEqual("I play our favorite track", rows[3]);
        foreach (var row in rows)
        {
            StringAssert.DoesNotContain("<color=", row);
            StringAssert.DoesNotContain("#78DCEC", row);
            StringAssert.DoesNotContain("#EF4A86", row);
        }
    }

    [Test]
    public void FinishedTakeReplacesTheGuideWithPlainRecognizedLyrics()
    {
        PrepareTake(true);
        Set("transcriptionUsesLyricGuide", true);
        Set("lyrics", "AUTHORED GUIDE ONE\nAUTHORED GUIDE TWO");
        Set("transcribedLyrics", "recognized one\nrecognized two");
        Set("isRecording", false);
        Set("isArmingRecording", false);
        Set("isTranscribing", false);

        var rows = (string[])Call("BuildRecordLyricRows");
        Assert.AreEqual("recognized one", rows[0]);
        Assert.AreEqual("recognized two", rows[1]);
        StringAssert.DoesNotContain("AUTHORED GUIDE", string.Join("\n", rows));
        StringAssert.DoesNotContain("<color=", string.Join("\n", rows));
    }

    [Test]
    public void PressingRecordAgainImmediatelyRestoresTheLyricGuide()
    {
        PrepareTake(true);
        Set("transcriptionUsesLyricGuide", true);
        Set("lyrics", "GUIDE RETURNS ON RECORD\nSECOND GUIDE LINE");
        Set("transcribedLyrics", "old recognized result");
        Set("transcriptViewportStart", 3);
        OpenControls();

        LogAssert.Expect(LogType.Error, new Regex("Coroutine couldn't be started.*inactive"));
        Click(675f, 710f, 290f, 205f);

        var rows = (string[])Call("BuildRecordLyricRows");
        Assert.IsTrue(Get<bool>("isArmingRecording"));
        Assert.AreEqual(0, Get<int>("transcriptViewportStart"));
        Assert.AreEqual("GUIDE RETURNS ON RECORD", rows[0]);
        Assert.AreEqual("SECOND GUIDE LINE", rows[1]);
        StringAssert.DoesNotContain("old recognized result", string.Join("\n", rows));
    }

    [Test]
    public void TranscriptPagerMovesFourLinesAndStopsAtTheLastPage()
    {
        Set("transcriptViewportTotalRows", 10);
        Set("transcriptViewportStart", 0);

        Call("MoveTranscriptViewportPage", 1);
        Assert.AreEqual(4, Get<int>("transcriptViewportStart"));
        Assert.IsFalse(Get<bool>("transcriptViewportFollowsLatest"));

        Call("MoveTranscriptViewportPage", 1);
        Assert.AreEqual(8, Get<int>("transcriptViewportStart"));
        Assert.IsTrue(Get<bool>("transcriptViewportFollowsLatest"));
        StringAssert.Contains("PAGE 3/3",
            (string)Call("TranscriptViewportRangeLabel"));

        Call("MoveTranscriptViewportPage", 1);
        Assert.AreEqual(8, Get<int>("transcriptViewportStart"));
    }

    [Test]
    public void StoppedTakeCanShowTheLatestRecognitionWhileFinalAnalysisRuns()
    {
        PrepareTake(true);
        Set("transcriptionUsesLyricGuide", true);
        Set("lyrics", "THE GUIDE SHOULD BE GONE");
        Set("liveTranscript", "latest recorded recognition");
        Set("transcribedLyrics", "");
        Set("isTranscribing", true);

        var rows = (string[])Call("BuildRecordLyricRows");
        Assert.AreEqual("latest recorded recognition", rows[0]);
        StringAssert.DoesNotContain("THE GUIDE", string.Join("\n", rows));
    }

    [Test]
    public void ReturningFromLyricsStartsWithAFreshActiveTake()
    {
        PrepareTake(true);
        Set("transcribedLyrics", "previous recognized result");
        Set("liveTranscript", "previous live result");
        Set("isTranscribing", true);
        Set("isPreparingRecordedTake", true);
        Set("currentVocalMusicFileId", "previous-vocal");

        Call("ResetActiveRecordingTakeForEntry");

        Assert.IsNull(Get<AudioClip>("vocalClip"));
        Assert.IsEmpty(Get<string>("transcribedLyrics"));
        Assert.IsEmpty(Get<string>("liveTranscript"));
        Assert.IsEmpty(Get<string>("currentVocalMusicFileId"));
        Assert.IsFalse(Get<bool>("isTranscribing"));
        Assert.IsFalse(Get<bool>("isPreparingRecordedTake"));
    }

    [Test]
    public void FastDissTranscriptReleasesFinalRecognitionLock()
    {
        PrepareTake(true);
        Set("dissBattleOpen", true);
        Set("dissBattlePhase", 0);
        Set("transcriptionGeneration", 7);
        Set("isTranscribing", true);
        Set("flowDetectedVoiceSeconds", 1f);
        Set("liveTranscript", "你自称街头之王其实每天都在流浪");

        var routine = (System.Collections.IEnumerator)Call(
            "TranscribeDissVocalRoutine", 7);
        while (routine.MoveNext()) { }

        Assert.IsFalse(Get<bool>("isTranscribing"));
        Assert.IsNotEmpty(Get<string>("dissBattleBars"));
        Assert.IsTrue(Get<bool>("dissTranscriptReady"));
    }

    [Test]
    public void PartialFinalTranscriptDoesNotReplaceMoreCompleteLiveResult()
    {
        var selected = (string)Call("SelectMostCompleteTakeTranscript",
            "third line\nfourth line",
            "first line\nsecond line\nthird line\nfourth line");

        Assert.AreEqual(
            "first line second line third line fourth line", selected);
    }

    [Test]
    public void ChineseTranscriptIsNormalizedToSimplifiedCharacters()
    {
        Set("gameLanguageIndex", 0);

        var cleaned = (string)Call("NormalizeRecognizedTranscript",
            "我覺得特別愛你，為什麼你會落淚？");

        Assert.AreEqual("我觉得特别爱你，为什么你会落泪？", cleaned);
    }

    [Test]
    public void FreestyleStillUsesTheSelectedChineseRecognitionLanguage()
    {
        Set("gameLanguageIndex", 0);
        Set("transcriptionUsesLyricGuide", false);

        Assert.AreEqual("Chinese", (string)Call("QwenLanguageName"));
        StringAssert.Contains("简体中文", (string)Call("BuildQwenPrompt"));
    }

    [Test]
    public void CompatibilityTranscriptCannotReplaceSubstantialLiveQwenText()
    {
        Set("gameLanguageIndex", 0);
        var selected = (string)Call("SelectMostCompleteTakeTranscript",
            "我覺得特別愛你為什麼你會蘿淚我答應不再蘿淚",
            "我真的特别爱你，为什么你会落泪？答应我不再流泪。");

        Assert.AreEqual(
            "我真的特别爱你，为什么你会落泪？答应我不再流泪。",
            selected);
    }

    [Test]
    public void FinishedTakeWithoutAUsableTranscriptShowsAResultMessageNotTheGuide()
    {
        PrepareTake(true);
        Set("transcriptionUsesLyricGuide", true);
        Set("lyrics", "DO NOT PRETEND THIS GUIDE WAS RECOGNIZED");
        Set("liveTranscript", "");
        Set("transcribedLyrics", "");
        Set("isTranscribing", false);

        var rows = (string[])Call("BuildRecordLyricRows");
        Assert.AreEqual("NO CLEAR LYRICS RECOGNIZED · PRESS RECORD TO TRY AGAIN", rows[0]);
        StringAssert.DoesNotContain("DO NOT PRETEND", string.Join("\n", rows));
        StringAssert.DoesNotContain("<color=", rows[0]);
    }

    [TestCase(0, "任务关键词 // 还活着", "任务主题相关度")]
    [TestCase(1, "TASK KEYWORD // STILL ALIVE", "TASK RELEVANCE")]
    public void TaskFreestyleExplainsKeywordAndRelevanceBeforeRecording(
        int language, string expectedKeyword, string expectedRule)
    {
        Set("uiLanguageIndex", language);
        Set("gameLanguageIndex", language);
        Set("transcriptionUsesLyricGuide", false);
        Set("briefIndex", 0);

        var rows = (string[])Call("BuildRecordLyricRows");

        Assert.AreEqual(expectedKeyword, rows[0]);
        StringAssert.Contains(expectedRule, rows[1]);
    }

    [Test]
    public void DisabledPageDoesNotArmAReplacementTake()
    {
        PrepareTake(true);
        OpenControls(false);
        Click(675f, 710f, 290f, 205f);
        Assert.IsFalse(Get<bool>("isArmingRecording"));
        Assert.AreSame(take, Get<AudioClip>("vocalClip"));
    }

    [Test]
    public void SaveTakeControlIsLockedWhileFullTranscriptIsRunning()
    {
        PrepareTake(true);
        Set("isTranscribing", true);
        OpenControls();

        Click(1418f, 735f, 182f, 175f);

        Assert.IsEmpty(Get<string>("currentVocalMusicFileId"));
        Assert.IsNull(Get<MusicFileData>("pendingMusicFileNameTarget"));
    }

    [Test]
    public void PurchasedStoreBeatsAppearInTheRecordingBackingSelector()
    {
        var purchased = Get<bool[]>("storePurchased");
        purchased[12] = true; // Backboard Beat.
        purchased[13] = true; // Night Crate 01.
        Set("firstChapterMusicLibraryLoaded", true);

        var files = (List<MusicFileData>)Call("RecordingBackingFiles");

        Assert.IsTrue(files.Exists(file =>
            file != null && file.id == "store_backboard_beat"));
        Assert.IsTrue(files.Exists(file =>
            file != null && file.id == "store_mixer_beat_01"));

        Call("CycleRecordingBacking", 1);
        var selectedId = Get<string>("recordingBackingMusicFileId");
        Assert.IsTrue(selectedId == "store_backboard_beat" ||
                      selectedId == "store_mixer_beat_01");
        Assert.IsNotNull(Get<AudioSource>("beatSource").clip);
    }

    [Test]
    public void EmptyLibraryDoesNotResurfaceRetiredBuiltInBeats()
    {
        Set("firstChapterMusicLibraryLoaded", true);
        Set("beatIndex", 2); // The retired 154 BPM PluggnB preset.
        take = AudioClip.Create("Retired built-in beat", 4410, 1, 44100, false);
        Get<AudioSource>("beatSource").clip = take;

        Call("PrepareRecordingBackingSelection");

        Assert.IsEmpty(Get<string>("recordingBackingMusicFileId"));
        Assert.IsNull(Get<AudioSource>("beatSource").clip);
        Assert.AreEqual(0f, (float)Call("CurrentRecordingBackingBpm"));

        Call("CycleRecordingBacking", 1);

        Assert.AreEqual(2, Get<int>("beatIndex"),
            "The selector must not cycle through the legacy preset array.");
        Assert.IsNull(Get<AudioSource>("beatSource").clip);
    }

    [Test]
    public void SelectedBackingRequiresPlayOptInBeforeRecording()
    {
        take = AudioClip.Create("Selected backing", 4410, 1, 44100, false);
        Get<AudioSource>("beatSource").clip = take;

        Assert.IsFalse((bool)Call("ShouldRecordWithSelectedBacking"));

        Call("EnableSelectedBackingForRecording");

        Assert.IsTrue(Get<bool>("recordingBackingEnabled"));
        Assert.IsTrue((bool)Call("ShouldRecordWithSelectedBacking"));
    }

    [TestCase(GameUiLanguage.Chinese)]
    [TestCase(GameUiLanguage.English)]
    [TestCase(GameUiLanguage.Japanese)]
    [TestCase(GameUiLanguage.Korean)]
    public void ReadyHintNamesRecordAsTheRerecordControl(GameUiLanguage language)
    {
        var hint = GameLocalization.Get(language, "record.status.take_ready");
        StringAssert.Contains("RECORD", hint);
        StringAssert.DoesNotContain("RETAKE", hint);
    }

    [Test]
    public void UpdatedHardwareBackgroundIsAvailableToThePlayer()
    {
        var texture = Resources.Load<Texture2D>("UI/RecordHardwarePlateV4");
        Assert.IsNotNull(texture);
        Assert.That((float)texture.width / texture.height,
            Is.EqualTo(1672f / 941f).Within(.002f));
        Assert.AreEqual(FilterMode.Point, texture.filterMode);
    }

    [Test]
    public void OfflineRecognitionLeavesCpuHeadroomForTheGame()
    {
        var threads = (int)Call("OfflineRecognitionThreadCount");
        Assert.That(threads, Is.InRange(2, 4));
        Assert.That(threads, Is.LessThanOrEqualTo(
            Mathf.Max(2, SystemInfo.processorCount)));
    }

    [TestCase("UI/RecordHardwarePlateV3")]
    [TestCase("UI/RecordHardwarePlateV4")]
    public void HotReloadUsesTheBackgroundWithoutRetake(string previousResource)
    {
        var previous = Resources.Load<Texture2D>(previousResource);
        Assert.IsNotNull(previous);
        Set("recordHardwarePlateTexture", previous);
        Call("EnsureRecordHardwarePlateVisualResource");
        Assert.AreSame(Resources.Load<Texture2D>("UI/RecordHardwarePlateV4"),
            Get<Texture2D>("recordHardwarePlateTexture"));
    }
}

public sealed class RecordingControlTestWindow : EditorWindow
{
    public Action draw;
    public int drawCount;
    private void OnGUI()
    {
        drawCount++;
        draw?.Invoke();
    }
}
