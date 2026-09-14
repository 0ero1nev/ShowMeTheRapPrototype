using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class BeatKeyboardGuideTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Beat keyboard guide test");
        host.SetActive(false); // Never run Awake or touch the player's save/audio.
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("showingPrologue", false);
        Set("titleScreenOpen", false);
        SetStage("Beat");
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private).Invoke(demo, args);
    private bool Visible => (bool)Call("ShouldShowBeatKeyboardGuide");
    private bool RecordingHintVisible => (bool)Call("ShouldShowBeatRecordingGuide");
    private bool StopHintVisible => (bool)Call("ShouldShowBeatStopRecordingGuide");
    private bool MelodyHintVisible => (bool)Call("ShouldShowBeatMelodyGuide");
    private bool MelodyRecordingHintVisible => (bool)Call("ShouldShowBeatMelodyRecordingGuide");
    private bool MelodyStopHintVisible => (bool)Call("ShouldShowBeatMelodyStopRecordingGuide");
    private bool SoundHintVisible => (bool)Call("ShouldShowBeatSoundGuide");
    private bool SampleHintVisible => (bool)Call("ShouldShowBeatSampleGuide");
    private void SetStage(string name) => Set("stage", Enum.Parse(
        typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, name));
    private Event Pointer(EventType type, int button = 0) => new Event
    {
        type = type, mousePosition = new Vector2(500f, 400f), button = button
    };
    private bool Handle(Event input) => (bool)Call("HandleBeatKeyboardGuideInput", input);

    [TestCase(0, "底鼓", "KICK")]
    [TestCase(1, "军鼓", "SNARE")]
    [TestCase(2, "踩镲", "HI-HAT")]
    public void DrumHeaderNamesFollowLanguageSwitchWithoutReload(
        int track, string chinese, string english)
    {
        Set("uiLanguageIndex", 0);
        Assert.AreEqual(chinese, Call("BeatDrumDisplayName", track));
        Set("uiLanguageIndex", 1);
        Assert.AreEqual(english, Call("BeatDrumDisplayName", track));
        Set("uiLanguageIndex", 0);
        Assert.AreEqual(chinese, Call("BeatDrumDisplayName", track));
    }

    [TestCase(0, "5 高", "5 AIRY")]
    [TestCase(1, "4 次高", "4 BRIGHT")]
    [TestCase(2, "3 标准", "3 STEADY")]
    [TestCase(3, "2 次低", "2 DARK")]
    [TestCase(4, "1 低", "1 DEEP")]
    public void MelodyPitchRowsFollowLanguageSwitchInHighToLowOrder(
        int row, string chinese, string english)
    {
        Set("uiLanguageIndex", 0);
        Assert.AreEqual(chinese, Call("MelodyPitchRowLabel", row));
        Set("uiLanguageIndex", 1);
        Assert.AreEqual(english, Call("MelodyPitchRowLabel", row));
        Set("uiLanguageIndex", 0);
        Assert.AreEqual(chinese, Call("MelodyPitchRowLabel", row));
    }

    [TestCase(false, "SAMPLE SOUND")]
    [TestCase(false, "采样声音")]
    [TestCase(true, "SAMPLE SOUND")]
    [TestCase(true, "采样声音")]
    [TestCase(true, "STOP & SAVE")]
    [TestCase(true, "停止并保存")]
    public void SamplerCaptionFitsInsideKeyWithoutClipping(bool modal, string label)
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var rect = modal
            ? (Rect)typeof(ShowMeTheRapDemo).GetMethod("CustomSamplerRect", flags)
                .Invoke(null, new object[] { new Rect(150f, 2f, 880f, 660f),
                    160f, 881f, 438f, 142f })
            : (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSampleSoundButtonRect", flags)
                .Invoke(null, null);
        var labelRect = (Rect)typeof(ShowMeTheRapDemo)
            .GetMethod("CustomSamplerRecordLabelRect", flags)
            .Invoke(null, new object[] { rect });
        var originalStyle = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 14
        };
        Set("beatButtonLabelStyle", originalStyle);
        var fitted = (GUIStyle)Call("CustomSamplerRecordLabelStyle", rect, label);
        var size = fitted.CalcSize(new GUIContent(label));
        Assert.LessOrEqual(size.x, labelRect.width, "The whole caption must fit.");
        Assert.LessOrEqual(size.y, labelRect.height);
        Assert.GreaterOrEqual(labelRect.xMin, rect.x + rect.width * .30f,
            "Keep the record lamp clear.");
        Assert.LessOrEqual(labelRect.xMax, rect.xMax - rect.width * .09f,
            "Keep the lettering off the raised rim.");
        Assert.GreaterOrEqual(fitted.fontSize, 8);
        Assert.AreEqual(14, originalStyle.fontSize, "Do not shrink other Beat buttons.");
    }

    [Test]
    public void RecordedSampleNamingUsesPlayerNameInMelodySelector()
    {
        Call("BeginCustomMelodySampleNaming", 0);
        Assert.IsTrue(Get<bool>("customMelodySampleNamingOpen"));
        Assert.AreEqual("MY SAMPLE", Get<string>("customMelodySampleNameInput"));
        Set("customMelodySampleNameInput", "  Alley   Glass  ");

        Call("CommitCustomMelodySampleName", false);

        Assert.IsFalse(Get<bool>("customMelodySampleNamingOpen"));
        Assert.AreEqual("Alley Glass", Get<string[]>("melodyInstrumentNames")[6]);
        Set("melodyInstrument", 6);
        Assert.AreEqual("Alley Glass", Call("MelodyInstrumentPanelName"));
    }

    [Test]
    public void EmptyRecordedSampleNameFallsBackToSafeDefault()
    {
        Call("BeginCustomMelodySampleNaming", 0);
        Set("customMelodySampleNameInput", " \t\n ");

        Call("CommitCustomMelodySampleName", false);

        Assert.AreEqual("MY SAMPLE", Get<string[]>("melodyInstrumentNames")[6]);
    }

    [Test]
    public void CancelRecordedSampleNameReturnsToSamplerWithoutApplyingInput()
    {
        Set("customMelodyRecorderOpen", true);
        Call("BeginCustomMelodySampleNaming", 0);
        Set("customMelodySampleNameInput", "Discard This Name");

        Call("CancelCustomMelodySampleNaming");

        Assert.IsFalse(Get<bool>("customMelodySampleNamingOpen"));
        Assert.IsTrue(Get<bool>("customMelodyRecorderOpen"));
        Assert.AreEqual("MY SAMPLE", Get<string[]>("melodyInstrumentNames")[6]);
    }

    [Test]
    public void ChapterOneMelodySwitchSkipsChapterTwoBellTimbres()
    {
        SetStage("Brief");
        var unlocked = Get<bool[]>("melodyInstrumentUnlocked");
        unlocked[6] = true;
        Set("melodyInstrument", 5);

        Call("CycleMelodyInstrument");
        Assert.AreEqual(6, Get<int>("melodyInstrument"));

        Call("CycleMelodyInstrument");
        Assert.AreEqual(0, Get<int>("melodyInstrument"));
    }

    [Test]
    public void TinyBellShipsAsAChapterTwoIndependentMelodyTimbre()
    {
        var clip = Resources.Load<AudioClip>(
            "Audio/Instruments/MOTinyBellC");

        Assert.NotNull(clip);
        Assert.AreEqual(44100, clip.frequency);
        Assert.Greater(clip.length, 3f);
        Assert.IsFalse(Get<bool[]>("melodyInstrumentUnlocked")[7]);
        Assert.AreEqual("微光铃", Get<string[]>("melodyInstrumentNames")[7]);
        Set("melodyInstrument", 7);
        Assert.AreEqual("TINY BELL", Call("MelodyInstrumentPanelName"));

        var isCustom = typeof(ShowMeTheRapDemo)
            .GetMethod("IsCustomMelodyInstrument",
                BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(isCustom);
        Assert.IsTrue((bool)isCustom.Invoke(null, new object[] { 6 }));
        Assert.IsFalse((bool)isCustom.Invoke(null, new object[] { 7 }));
    }

    [Test]
    public void CutestBellPresetIsChapterTwoAndRendersAudibleAudio()
    {
        Assert.IsFalse(Get<bool[]>("melodyInstrumentUnlocked")[8]);
        Assert.AreEqual("可爱拨弦铃", Get<string[]>("melodyInstrumentNames")[8]);
        Set("melodyInstrument", 8);
        Assert.AreEqual("CUTEST BELL", Call("MelodyInstrumentPanelName"));
        Assert.AreEqual(4, Call("RecordedMelodyLengthSteps"));

        var render = typeof(ShowMeTheRapDemo).GetMethod(
            "RenderPrimaryMelodySample", Private, null,
            new[]
            {
                typeof(int), typeof(int), typeof(float), typeof(float),
                typeof(float), typeof(int), typeof(float)
            }, null);
        Assert.NotNull(render);
        var peak = 0f;
        for (var sample = 1; sample <= 256; sample++)
        {
            var seconds = sample / 44100f;
            var value = (float)render.Invoke(demo, new object[]
            {
                0, 2, seconds / .13f, 4f, seconds, 0, 1f
            });
            Assert.IsFalse(float.IsNaN(value));
            peak = Mathf.Max(peak, Mathf.Abs(value));
        }
        Assert.Greater(peak, .001f);

        var isCustom = typeof(ShowMeTheRapDemo).GetMethod(
            "IsCustomMelodyInstrument",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsFalse((bool)isCustom.Invoke(null, new object[] { 8 }));
    }

    [Test]
    public void ChapterTwoUnlocksBothBellTimbresTogether()
    {
        var unlocked = Get<bool[]>("melodyInstrumentUnlocked");
        Assert.IsFalse(unlocked[7]);
        Assert.IsFalse(unlocked[8]);

        Call("SetChapterTwoStudioMelodyInstrumentsUnlocked", true);

        Assert.IsTrue(unlocked[7]);
        Assert.IsTrue(unlocked[8]);
    }

    [Test]
    public void OverlappingRecordedMelodyNotesDoNotCutEarlierSample()
    {
        const int sampleRate = 44100;
        var recorded = new float[sampleRate];
        for (var index = 22050 - 440; index < 22050 + 440; index++)
            recorded[index] = Mathf.Sin(2f * Mathf.PI * 440f *
                                        index / sampleRate) * .82f;
        Get<float[][]>("customMelodySamples")[0] = recorded;
        // Style 0, lane 1 target pitch: keep the delayed pulse at 0.5 sec.
        var root = Get<float[]>("melodyRoots")[0];
        var semitones = Get<int[]>("safeMelodyDegrees")[1];
        Get<float[]>("customMelodySampleRoots")[0] =
            root * Mathf.Pow(2f, semitones / 12f) * 2f;
        Set("melodyInstrument", 6);

        var pattern = Get<bool[,]>("pattern");
        Array.Clear(pattern, 0, pattern.Length);
        pattern[3, 0] = true;
        pattern[3, 4] = true;
        var lanes = Get<int[,]>("melodyLaneLengths");
        Array.Clear(lanes, 0, lanes.Length);
        lanes[1, 0] = 16;
        lanes[4, 4] = 12;
        Get<int[]>("melodyPitches")[0] = 1;
        Get<int[]>("melodyPitches")[4] = 4;
        Get<int[]>("melodyLengths")[0] = 16;
        Get<int[]>("melodyLengths")[4] = 12;
        var volumes = Get<float[]>("trackVolumes");
        volumes[0] = volumes[1] = volumes[2] = volumes[4] = 0f;
        volumes[3] = 1.35f;

        var clip = (AudioClip)Call("CreateBeat", 140, 0, pattern);
        try
        {
            var rendered = new float[clip.samples];
            Assert.IsTrue(clip.GetData(rendered, 0));
            var firstVoiceTailPeak = 0f;
            for (var index = Mathf.RoundToInt(.49f * sampleRate);
                 index < Mathf.RoundToInt(.51f * sampleRate); index++)
                firstVoiceTailPeak = Mathf.Max(firstVoiceTailPeak,
                    Mathf.Abs(rendered[index]));
            Assert.Greater(firstVoiceTailPeak, .04f,
                "A later note on another Melody row must not cut the earlier sampled voice.");
        }
        finally
        {
            Object.DestroyImmediate(clip);
        }
    }

    [Test]
    public void FirstBeatVisitShowsHintWithoutRequiringFirstTask()
    {
        Assert.IsTrue(Visible);
        Set("briefIndex", 3);
        Set("firstSongTutorialComplete", true);
        Assert.IsTrue(Visible, "Existing careers also need to discover the keys once.");
    }

    [TestCase("Brief")]
    [TestCase("Lyrics")]
    [TestCase("Record")]
    [TestCase("Mix")]
    [TestCase("Release")]
    [TestCase("Freestyle")]
    public void OtherPagesDoNotShowOrDismissHint(string stage)
    {
        SetStage(stage);
        Assert.IsFalse(Visible);
        Call("AcknowledgeBeatKeyboardGuide");
        Assert.IsFalse(Get<bool>("beatKeyboardGuideDismissed"));
        Set("beatKeyboardGuideDismissed", true);
        Assert.IsFalse(RecordingHintVisible);
        PrepareMelodyHint();
        Set("beatMelodyGuideCompleted", true);
        Assert.IsFalse(MelodyRecordingHintVisible);
        PrepareMelodyStopHint();
        Assert.IsFalse(MelodyStopHintVisible);
        PrepareSoundHint();
        Assert.IsFalse(SoundHintVisible);
        Call("AcknowledgeBeatSoundGuide");
        Assert.IsFalse(Get<bool>("beatSoundGuideCompleted"));
    }

    [TestCase("showingPrologue")]
    [TestCase("titleScreenOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("phoneOpen")]
    [TestCase("storeOpen")]
    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("notebookOpen")]
    [TestCase("microphoneInspectOpen")]
    [TestCase("cityMapOpen")]
    [TestCase("dissBattleOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("viralChallengeOpen")]
    public void OtherOverlaysTemporarilyHideHint(string field)
    {
        Set(field, true);
        Assert.IsFalse(Visible);
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown)));
        Set(field, false);
        Assert.IsTrue(Visible);
        Call("AcknowledgeBeatKeyboardGuide");
        Assert.IsTrue(RecordingHintVisible);
        Set(field, true);
        Assert.IsFalse(RecordingHintVisible);
        Set(field, false);
        Assert.IsTrue(RecordingHintVisible);
    }

    [Test]
    public void DismissConsumesDownDragAndUpWithoutEditingBeat()
    {
        var down = Pointer(EventType.MouseDown);
        Assert.IsTrue(Handle(down));
        Assert.AreEqual(EventType.Used, down.type);
        Assert.IsFalse(Visible);
        Assert.IsTrue(RecordingHintVisible);
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        Assert.IsFalse(Get<bool>("beatKeyboardGuidePointerCaptured"));
        Assert.AreEqual("Beat", Get<object>("stage").ToString());
        Assert.IsFalse(Get<bool>("beatboxMode"));
        Assert.IsFalse(Get<bool>("melodyPadMode"));
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown)));
    }

    [Test]
    public void EntryMouseUpRightClickAndScrollDoNotDismiss()
    {
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDown, 1)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp, 1)));
        Assert.IsTrue(Handle(Pointer(EventType.ScrollWheel)));
        Assert.IsTrue(Visible);
    }

    [Test]
    public void LayoutRepaintAndKeysRemainAvailableToDrawAndPlay()
    {
        Assert.IsFalse(Handle(Pointer(EventType.Layout)));
        Assert.IsFalse(Handle(Pointer(EventType.Repaint)));
        Assert.IsFalse(Handle(null));
        foreach (var key in new[] { KeyCode.J, KeyCode.K, KeyCode.L,
                     KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
                     KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Keypad1, KeyCode.Keypad5 })
        {
            var input = new Event { type = EventType.KeyDown, keyCode = key };
            Assert.IsFalse(Handle(input), "The first note must reach the pad handler.");
            Assert.AreEqual(EventType.KeyDown, input.type);
        }
        Assert.IsTrue(Visible);
    }

    [Test]
    public void ReturningToBeatDoesNotReplayAcknowledgedHint()
    {
        Call("AcknowledgeBeatKeyboardGuide");
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(Visible);
        Assert.IsFalse(Get<bool>("firstSongTutorialComplete"));
        Assert.IsFalse(Get<bool>("firstSongProductionGuideDismissed"));
    }

    [TestCase(false, false, false, false, false, false, false)]
    [TestCase(true, false, false, false, false, false, false)]
    [TestCase(true, true, false, false, false, false, false)]
    [TestCase(true, true, true, false, false, false, false)]
    [TestCase(true, true, true, true, false, false, false)]
    [TestCase(true, true, true, true, true, false, false)]
    [TestCase(true, true, true, true, true, true, false)]
    [TestCase(true, true, true, true, true, true, true)]
    public void SaveDataRoundTripsDismissal(bool dismissed, bool recordingComplete,
        bool stopComplete, bool melodyComplete, bool melodyRecordingComplete,
        bool melodyStopComplete, bool soundComplete)
    {
        Set("beatKeyboardGuideDismissed", dismissed);
        Set("beatRecordingGuideCompleted", recordingComplete);
        Set("beatStopRecordingGuideCompleted", stopComplete);
        Set("beatMelodyGuideCompleted", melodyComplete);
        Set("beatMelodyRecordingGuideCompleted", melodyRecordingComplete);
        Set("beatMelodyStopRecordingGuideCompleted", melodyStopComplete);
        Set("beatSoundGuideCompleted", soundComplete);
        var save = Call("BuildCareerSaveData");
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType());
        Set("beatKeyboardGuideDismissed", !dismissed);
        Set("beatRecordingGuideCompleted", !recordingComplete);
        Set("beatStopRecordingGuideCompleted", !stopComplete);
        Set("beatMelodyGuideCompleted", !melodyComplete);
        Set("beatMelodyRecordingGuideCompleted", !melodyRecordingComplete);
        Set("beatMelodyStopRecordingGuideCompleted", !melodyStopComplete);
        Set("beatSoundGuideCompleted", !soundComplete);
        Set("beatKeyboardGuidePointerCaptured", true);
        Call("ApplyCareerSaveData", restored);
        Assert.AreEqual(dismissed, Get<bool>("beatKeyboardGuideDismissed"));
        Assert.AreEqual(recordingComplete, Get<bool>("beatRecordingGuideCompleted"));
        Assert.AreEqual(stopComplete, Get<bool>("beatStopRecordingGuideCompleted"));
        Assert.AreEqual(melodyComplete, Get<bool>("beatMelodyGuideCompleted"));
        Assert.AreEqual(melodyRecordingComplete, Get<bool>("beatMelodyRecordingGuideCompleted"));
        Assert.AreEqual(melodyStopComplete, Get<bool>("beatMelodyStopRecordingGuideCompleted"));
        Assert.AreEqual(soundComplete, Get<bool>("beatSoundGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatKeyboardGuidePointerCaptured"));
    }

    [Test]
    public void LegacySaveShowsNewHint()
    {
        var save = Call("BuildCareerSaveData");
        var restored = JsonUtility.FromJson("{\"version\":15}", save.GetType());
        Set("beatKeyboardGuideDismissed", true);
        Call("ApplyCareerSaveData", restored);
        Assert.IsFalse(Get<bool>("beatKeyboardGuideDismissed"));
        Assert.IsFalse(Get<bool>("beatRecordingGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatStopRecordingGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatMelodyGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatMelodyRecordingGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatMelodyStopRecordingGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatSoundGuideCompleted"));
    }

    [Test]
    public void SoundHintFollowsMelodyConversionAndCannotSkipAhead()
    {
        Assert.IsFalse(SoundHintVisible);
        Call("AcknowledgeBeatSoundGuide");
        Assert.IsFalse(Get<bool>("beatSoundGuideCompleted"));
        PrepareMelodyStopHint();
        Assert.IsFalse(SoundHintVisible);
        Set("melodyPadMode", false);
        Call("ConvertMelodyPadEventsToPattern");
        Call("CompleteBeatMelodyStopRecordingGuide");
        Assert.IsTrue(SoundHintVisible);
        Assert.IsFalse(MelodyStopHintVisible);
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("phoneOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("beatboxMode")]
    [TestCase("melodyPadMode")]
    public void SoundHintWaitsWhileOtherModesOrOverlaysAreActive(string field)
    {
        PrepareSoundHint();
        Assert.IsTrue(SoundHintVisible);
        Set(field, true);
        Assert.IsFalse(SoundHintVisible);
        Call("AcknowledgeBeatSoundGuide");
        Assert.IsFalse(Get<bool>("beatSoundGuideCompleted"));
        Set(field, false);
        Assert.IsTrue(SoundHintVisible);
    }

    [Test]
    public void SoundHintAcknowledgementPreservesMusicAndUnlocksAndDoesNotRepeat()
    {
        PrepareSoundHint();
        var pattern = Get<bool[,]>("pattern");
        var lanes = Get<int[,]>("melodyLaneLengths");
        pattern[0, 0] = true;
        pattern[1, 4] = true;
        lanes[2, 8] = 2;
        var beforePattern = (bool[,])pattern.Clone();
        var beforeLanes = (int[,])lanes.Clone();
        var instrument = Get<int>("melodyInstrument");
        var beforeUnlocks = (bool[])Get<bool[]>("melodyInstrumentUnlocked").Clone();
        Set("oldSchoolDrumKitUnlocked", false);
        Call("AcknowledgeBeatSoundGuide");
        Assert.IsTrue(Get<bool>("beatSoundGuideCompleted"));
        CollectionAssert.AreEqual(beforePattern, pattern);
        CollectionAssert.AreEqual(beforeLanes, lanes);
        CollectionAssert.AreEqual(beforeUnlocks, Get<bool[]>("melodyInstrumentUnlocked"));
        Assert.AreEqual(instrument, Get<int>("melodyInstrument"));
        Assert.IsFalse(Get<bool>("oldSchoolDrumKitUnlocked"));
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(SoundHintVisible);
    }

    [Test]
    public void SoundHintShieldsTextButLeavesBothKnobsAndPerformanceKeysAvailable()
    {
        PrepareSoundHint();
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSoundGuideCardRect", flags)
            .Invoke(null, null);
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        foreach (var name in new[] { "BeatKitSoundControlRect", "BeatMelodySoundControlRect" })
        {
            var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod(name, flags).Invoke(null, null);
            foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
                Assert.IsFalse(Handle(new Event { type = type, button = 0, mousePosition = target.center }));
        }
        foreach (var key in new[] { KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.Alpha1,
                     KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
                     KeyCode.Keypad1, KeyCode.Keypad5 })
            Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = key }));
        Assert.IsTrue(SoundHintVisible, "Text clicks and notes do not dismiss the knob guide.");
    }

    [TestCase(1180f, 708f)]
    [TestCase(1920f, 1080f)]
    [TestCase(800f, 600f)]
    [TestCase(2560f, 1080f)]
    public void SoundCardStaysAboveBothActualKnobsAtAllScales(float width, float height)
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSoundGuideCardRect", flags)
            .Invoke(null, null);
        foreach (var name in new[] { "BeatKitSoundControlRect", "BeatMelodySoundControlRect" })
        {
            var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod(name, flags).Invoke(null, null);
            var sourceCenterX = name == "BeatKitSoundControlRect" ? 1073.5f : 1270.5f;
            Assert.That(target.center.x, Is.EqualTo(sourceCenterX / 1672f * 1180f).Within(.001f));
            Assert.That(target.y, Is.EqualTo(766f / 941f * 708f).Within(.001f));
            Assert.IsFalse(card.Overlaps(target));
            Assert.Less(card.yMax, target.y - 20f);
            Assert.That(target.center.x, Is.InRange(card.x, card.xMax));
        }
        var scale = Mathf.Min(width / 1180f, height / 708f);
        var offset = new Vector2((width - 1180f * scale) * .5f, (height - 708f * scale) * .5f);
        var screenCard = new Rect(offset + card.position * scale, card.size * scale);
        Assert.GreaterOrEqual(screenCard.x, 0f);
        Assert.GreaterOrEqual(screenCard.y, 0f);
        Assert.LessOrEqual(screenCard.xMax, width);
        Assert.LessOrEqual(screenCard.yMax, height);
    }

    private void PrepareSoundHint()
    {
        PrepareMelodyHint();
        Set("beatMelodyGuideCompleted", true);
        Set("beatMelodyRecordingGuideCompleted", true);
        Set("beatMelodyStopRecordingGuideCompleted", true);
        Set("melodyPadMode", false);
    }

    [Test]
    public void SampleHintAppearsImmediatelyAfterFirstTaskUnlock()
    {
        Assert.IsFalse(SampleHintVisible);
        Call("AcknowledgeBeatSampleGuide");
        Assert.IsFalse(Get<bool>("beatSampleGuideCompleted"));
        PrepareSoundHint();
        MarkFirstTaskComplete();
        Set("sampleSoundMachineUnlocked", true);
        Assert.IsTrue(SampleHintVisible);
    }

    [Test]
    public void OpeningSamplerCompletesHintWithoutRecordingAndDoesNotRepeat()
    {
        PrepareSampleHint();
        var pattern = (bool[,])Get<bool[,]>("pattern").Clone();
        var melody = (int[,])Get<int[,]>("melodyLaneLengths").Clone();
        Call("OpenCustomMelodyRecorder");
        Assert.IsTrue(Get<bool>("customMelodyRecorderOpen"));
        Assert.IsTrue(Get<bool>("beatSampleGuideCompleted"));
        Assert.IsFalse(SampleHintVisible);
        CollectionAssert.AreEqual(pattern, Get<bool[,]>("pattern"));
        CollectionAssert.AreEqual(melody, Get<int[,]>("melodyLaneLengths"));
        Set("customMelodyRecorderOpen", false);
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(SampleHintVisible);
    }

    [Test]
    public void OpeningSamplerEarlyDoesNotSkipTheLaterHint()
    {
        Call("OpenCustomMelodyRecorder");
        Assert.IsFalse(Get<bool>("beatSampleGuideCompleted"));
        Set("customMelodyRecorderOpen", false);
        PrepareSampleHint();
        Assert.IsTrue(SampleHintVisible);
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("phoneOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("beatboxMode")]
    [TestCase("melodyPadMode")]
    public void SampleHintWaitsForOtherModesAndOverlays(string field)
    {
        PrepareSampleHint();
        Assert.IsTrue(SampleHintVisible);
        Set(field, true);
        Assert.IsFalse(SampleHintVisible);
        Call("AcknowledgeBeatSampleGuide");
        Assert.IsFalse(Get<bool>("beatSampleGuideCompleted"));
        Set(field, false);
        Assert.IsTrue(SampleHintVisible);
    }

    [Test]
    public void SampleHintOnlyAppearsOnBeatPage()
    {
        PrepareSampleHint();
        foreach (var page in new[] { "Brief", "Lyrics", "Record", "Mix", "Release" })
        {
            SetStage(page);
            Assert.IsFalse(SampleHintVisible);
            Call("AcknowledgeBeatSampleGuide");
            Assert.IsFalse(Get<bool>("beatSampleGuideCompleted"));
        }
        SetStage("Beat");
        Assert.IsTrue(SampleHintVisible);
    }

    [Test]
    public void SampleHintShieldsTextButLeavesSamplerAndKeysAvailable()
    {
        PrepareSampleHint();
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSampleGuideCardRect", flags)
            .Invoke(null, null);
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSampleSoundButtonRect", flags)
            .Invoke(null, null);
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(Handle(new Event { type = EventType.MouseUp, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(SampleHintVisible, "The text card is not a dismiss button.");
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            Assert.IsFalse(Handle(new Event { type = type, button = 0,
                mousePosition = target.center }));
        foreach (var key in new[] { KeyCode.J, KeyCode.K, KeyCode.L,
                     KeyCode.Alpha1, KeyCode.Alpha5 })
            Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = key }));
    }

    [TestCase(1180f, 708f)]
    [TestCase(1920f, 1080f)]
    [TestCase(800f, 600f)]
    [TestCase(2560f, 1080f)]
    public void SampleCardStaysOnCanvasAndBelowTopRailButton(float width, float height)
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSampleGuideCardRect", flags)
            .Invoke(null, null);
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatSampleSoundButtonRect", flags)
            .Invoke(null, null);
        Assert.That(target.center.x, Is.EqualTo(1237f / 1672f * 1180f).Within(.001f));
        Assert.That(target.y, Is.EqualTo(42f / 941f * 708f).Within(.001f));
        Assert.IsFalse(card.Overlaps(target));
        Assert.Greater(card.y, target.yMax + 20f);
        Assert.That(target.center.x, Is.InRange(card.x, card.xMax));
        var scale = Mathf.Min(width / 1180f, height / 708f);
        var offset = new Vector2((width - 1180f * scale) * .5f, (height - 708f * scale) * .5f);
        var screenCard = new Rect(offset + card.position * scale, card.size * scale);
        Assert.GreaterOrEqual(screenCard.x, 0f);
        Assert.GreaterOrEqual(screenCard.y, 0f);
        Assert.LessOrEqual(screenCard.xMax, width);
        Assert.LessOrEqual(screenCard.yMax, height);
    }

    [Test]
    public void SamplerLauncherNeverOverlapsTheMelodyOrChordModePanel()
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var target = (Rect)typeof(ShowMeTheRapDemo)
            .GetMethod("BeatSampleSoundButtonRect", flags)
            .Invoke(null, null);
        var melodyPanel = (Rect)typeof(ShowMeTheRapDemo)
            .GetMethod("BeatPlateRect", flags)
            .Invoke(null, new object[] { 1026f, 294f, 632f, 456f });

        Assert.IsFalse(target.Overlaps(melodyPanel));
        Assert.Less(target.yMax, melodyPanel.y);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SampleHintCompletionRoundTripsInSave(bool complete)
    {
        PrepareSampleHint();
        Set("beatSampleGuideCompleted", complete);
        var save = Call("BuildCareerSaveData");
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType());
        Set("beatSampleGuideCompleted", !complete);
        Call("ApplyCareerSaveData", restored);
        SetStage("Beat");
        Assert.AreEqual(complete, Get<bool>("beatSampleGuideCompleted"));
        Assert.AreEqual(!complete, SampleHintVisible);
    }

    [Test]
    public void SampleHintWaitsUntilSamplerMachineIsUnlocked()
    {
        PrepareSoundHint();
        MarkFirstTaskComplete();
        Set("sampleSoundMachineUnlocked", false);
        Assert.IsFalse(SampleHintVisible);
        Call("UnlockSampleSoundMachine");
        Assert.IsTrue(SampleHintVisible);
    }

    [Test]
    public void SamplerStaysUnavailableUntilFirstTaskIsComplete()
    {
        Set("sampleSoundMachineUnlocked", true);
        Assert.IsFalse((bool)Call("CanUseSampleSoundMachine"));
        Call("OpenCustomMelodyRecorder");
        Assert.IsFalse(Get<bool>("customMelodyRecorderOpen"));

        MarkFirstTaskComplete();
        Assert.IsTrue((bool)Call("CanUseSampleSoundMachine"));
    }

    private void PrepareSampleHint()
    {
        PrepareSoundHint();
        MarkFirstTaskComplete();
        Set("sampleSoundMachineUnlocked", true);
    }

    private void MarkFirstTaskComplete()
    {
        var tasks = Get<bool[]>("completedTasks");
        tasks[0] = true;
    }

    [TestCase(0, 60f, 0f, false)]
    [TestCase(1, 60f, 0f, false)]
    [TestCase(3, 6f, 0f, false)]
    [TestCase(4, 2f, 0f, false)]
    [TestCase(4, 3f, 0f, true)]
    [TestCase(4, 10f, 9f, false)]
    [TestCase(4, 12f, 9f, true)]
    public void MelodyStopHintWaitsForPlayingAndDelay(int notes, float sinceStart,
        float firstNoteAt, bool expected)
    {
        PrepareMelodyStopHint(notes, sinceStart, firstNoteAt);
        Assert.AreEqual(expected, MelodyStopHintVisible);
        Assert.IsTrue(Get<bool>("melodyPadMode"), "Never stop recording automatically.");
        Assert.AreEqual(notes, Get<IList>("melodyPadEvents").Count);
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("phoneOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("beatboxMode")]
    public void MelodyStopHintWaitsWhileOtherControlsAreActive(string field)
    {
        PrepareMelodyStopHint();
        Assert.IsTrue(MelodyStopHintVisible);
        Set(field, true);
        Assert.IsFalse(MelodyStopHintVisible);
        Set(field, false);
        Assert.IsTrue(MelodyStopHintVisible);
    }

    [Test]
    public void MelodyStopHintResetsDelayWithEachTakeAndRequiresRecorderProgress()
    {
        PrepareMelodyStopHint();
        Assert.IsTrue(MelodyStopHintVisible);
        Set("beatMelodyRecordingGuideCompleted", false);
        Assert.IsFalse(MelodyStopHintVisible);
        PrepareMelodyStopHint(0, 0f);
        Assert.IsFalse(MelodyStopHintVisible);
        PrepareMelodyStopHint(4, 1f);
        Assert.IsFalse(MelodyStopHintVisible);
    }

    [Test]
    public void MelodyStopHintShieldsCardButLeavesStopAndNumberKeysAvailable()
    {
        PrepareMelodyStopHint();
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordingGuideCardRect", flags)
            .Invoke(null, null);
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordButtonRect", flags)
            .Invoke(null, null);
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            Assert.IsFalse(Handle(new Event { type = type, button = 0, mousePosition = target.center }));
        foreach (var key in new[] { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
                     KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Keypad1, KeyCode.Keypad5 })
            Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = key }));
        Assert.IsTrue(MelodyStopHintVisible);
    }

    [Test]
    public void StoppingMelodyConvertsNotesWithoutChangingDrumsAndCompletesOnce()
    {
        PrepareMelodyStopHint();
        var pattern = Get<bool[,]>("pattern");
        pattern[0, 0] = true;
        pattern[1, 4] = true;
        pattern[2, 8] = true;
        var before = (bool[,])pattern.Clone();
        Assert.IsTrue(MelodyStopHintVisible);
        CollectionAssert.AreEqual(before, pattern);
        Call("CompleteBeatMelodyStopRecordingGuide");
        Assert.IsFalse(Get<bool>("beatMelodyStopRecordingGuideCompleted"));
        Set("melodyPadMode", false);
        Call("ConvertMelodyPadEventsToPattern");
        Call("CompleteBeatMelodyStopRecordingGuide");
        var lanes = Get<int[,]>("melodyLaneLengths");
        for (var index = 0; index < 4; index++)
            Assert.Greater(lanes[index, index * 4], 0);
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            Assert.AreEqual(before[track, step], pattern[track, step], "Preserve every drum cell.");
        Assert.IsTrue(Get<bool>("beatMelodyStopRecordingGuideCompleted"));
        Assert.IsFalse(MelodyStopHintVisible);
        PrepareMelodyStopHint();
        Assert.IsFalse(MelodyStopHintVisible, "Do not repeat on the next take.");
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    public void EarlyMelodyStopCompletesOnlyWithRecordedNotes(int notes, bool expected)
    {
        PrepareMelodyStopHint(notes, 1f);
        Assert.IsFalse(MelodyStopHintVisible);
        Set("melodyPadMode", false);
        Call("ConvertMelodyPadEventsToPattern");
        Call("CompleteBeatMelodyStopRecordingGuide");
        Assert.AreEqual(expected, Get<bool>("beatMelodyStopRecordingGuideCompleted"));
    }

    private void PrepareMelodyStopHint(int notes = 4, float sinceStart = 6f, float firstNoteAt = 0f)
    {
        PrepareMelodyHint();
        Set("beatMelodyGuideCompleted", true);
        Set("beatMelodyRecordingGuideCompleted", true);
        Set("melodyPadMode", true);
        Set("melodyPadStartTime", Time.unscaledTime - sinceStart);
        Set("melodyPadRecordedStepCount", 16);
        var events = Get<IList>("melodyPadEvents");
        events.Clear();
        var eventType = events.GetType().GetGenericArguments()[0];
        for (var index = 0; index < notes; index++)
        {
            var note = Activator.CreateInstance(eventType);
            eventType.GetField("pitch").SetValue(note, index % 5);
            eventType.GetField("time").SetValue(note, firstNoteAt + index * .25f);
            eventType.GetField("absoluteStep").SetValue(note, index * 4);
            events.Add(note);
        }
    }

    [Test]
    public void MelodyRecordingHintFollowsPreviewAndCompletesOnlyWhenRecordingStarts()
    {
        Assert.IsFalse(MelodyRecordingHintVisible);
        PrepareMelodyHint();
        Assert.IsFalse(MelodyRecordingHintVisible);
        Call("CompleteBeatMelodyGuide");
        Assert.IsTrue(MelodyRecordingHintVisible);
        Assert.IsFalse(MelodyHintVisible);
        Call("CompleteBeatMelodyRecordingGuide");
        Assert.IsTrue(MelodyRecordingHintVisible, "A preview alone never completes recording.");
        var pattern = Get<bool[,]>("pattern");
        pattern[0, 0] = true;
        pattern[1, 4] = true;
        var before = (bool[,])pattern.Clone();
        Set("melodyPadMode", true);
        Call("CompleteBeatMelodyRecordingGuide");
        Assert.IsTrue(Get<bool>("beatMelodyRecordingGuideCompleted"));
        Assert.IsFalse(MelodyRecordingHintVisible);
        CollectionAssert.AreEqual(before, pattern);
        Set("melodyPadMode", false);
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(MelodyRecordingHintVisible, "Completed instruction must not repeat.");
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("phoneOpen")]
    [TestCase("storeOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("beatboxMode")]
    [TestCase("melodyPadMode")]
    public void MelodyRecordingHintWaitsForOtherModesAndOverlays(string field)
    {
        PrepareMelodyHint();
        Call("CompleteBeatMelodyGuide");
        Set(field, true);
        Assert.IsFalse(MelodyRecordingHintVisible);
        Set(field, false);
        Assert.IsTrue(MelodyRecordingHintVisible);
    }

    [Test]
    public void StartingMelodyRecorderEarlyDoesNotRepeatButtonInstructionAfterPreview()
    {
        PrepareMelodyHint();
        Set("melodyPadMode", true);
        Call("CompleteBeatMelodyRecordingGuide");
        Assert.IsTrue(Get<bool>("beatMelodyRecordingGuideCompleted"));
        Assert.IsFalse(Get<bool>("beatMelodyGuideCompleted"), "Keep keyboard discovery independent.");
        Call("CompleteBeatMelodyGuide");
        Set("melodyPadMode", false);
        Assert.IsFalse(MelodyRecordingHintVisible);
        Assert.IsFalse(MelodyHintVisible);
    }

    [Test]
    public void MelodyRecorderCompletionRequiresDrumProgressAndBeatPage()
    {
        Set("melodyPadMode", true);
        Call("CompleteBeatMelodyRecordingGuide");
        Assert.IsFalse(Get<bool>("beatMelodyRecordingGuideCompleted"));
        PrepareMelodyHint();
        SetStage("Brief");
        Call("CompleteBeatMelodyRecordingGuide");
        Assert.IsFalse(Get<bool>("beatMelodyRecordingGuideCompleted"));
    }

    [Test]
    public void MelodyRecordingHintShieldsCardButLeavesRecordAndKeysAvailable()
    {
        PrepareMelodyHint();
        Call("CompleteBeatMelodyGuide");
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordingGuideCardRect", flags)
            .Invoke(null, null);
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordButtonRect", flags)
            .Invoke(null, null);
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            Assert.IsFalse(Handle(new Event { type = type, button = 0, mousePosition = target.center }));
        foreach (var key in new[] { KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.Alpha1,
                     KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
                     KeyCode.Keypad1, KeyCode.Keypad5 })
            Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = key }));
        Assert.IsTrue(MelodyRecordingHintVisible);
    }

    [TestCase(1180f, 708f)]
    [TestCase(1920f, 1080f)]
    [TestCase(800f, 600f)]
    [TestCase(2560f, 1080f)]
    public void MelodyRecordingCardPointsAtActualButtonAtAllScales(float width, float height)
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordButtonRect", flags)
            .Invoke(null, null);
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyRecordingGuideCardRect", flags)
            .Invoke(null, null);
        Assert.That(target.center.x, Is.EqualTo(839f / 1672f * 1180f).Within(.001f));
        Assert.That(target.y, Is.EqualTo(780f / 941f * 708f).Within(.001f));
        Assert.IsFalse(card.Overlaps(target));
        Assert.Less(card.yMax, target.y - 20f);
        Assert.That(target.center.x, Is.InRange(card.x, card.xMax));
        var scale = Mathf.Min(width / 1180f, height / 708f);
        var offset = new Vector2((width - 1180f * scale) * .5f, (height - 708f * scale) * .5f);
        var screenCard = new Rect(offset + card.position * scale, card.size * scale);
        Assert.GreaterOrEqual(screenCard.x, 0f);
        Assert.GreaterOrEqual(screenCard.y, 0f);
        Assert.LessOrEqual(screenCard.xMax, width);
        Assert.LessOrEqual(screenCard.yMax, height);
    }

    [Test]
    public void MelodyHintFollowsDrumConversionAndDoesNotSkipAhead()
    {
        Assert.IsFalse(MelodyHintVisible);
        Call("CompleteBeatMelodyGuide");
        Assert.IsFalse(Get<bool>("beatMelodyGuideCompleted"));
        PrepareStopHint();
        Assert.IsFalse(MelodyHintVisible);
        Set("beatboxMode", false);
        Call("ConvertEventsToPattern");
        Call("CompleteBeatStopRecordingGuide");
        Assert.IsTrue(MelodyHintVisible);
        Assert.IsFalse(Visible);
        Assert.IsFalse(RecordingHintVisible);
        Assert.IsFalse(StopHintVisible);
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("beatboxMode")]
    [TestCase("melodyPadMode")]
    public void MelodyHintWaitsWhileOtherControlsAreActive(string field)
    {
        PrepareMelodyHint();
        Assert.IsTrue(MelodyHintVisible);
        Set(field, true);
        Assert.IsFalse(MelodyHintVisible);
        Set(field, false);
        Assert.IsTrue(MelodyHintVisible);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MelodyNoteAfterDrumCompletionAcknowledgesWithoutChangingDrums(bool recordingMelody)
    {
        PrepareMelodyHint();
        Set("melodyPadMode", recordingMelody);
        var pattern = Get<bool[,]>("pattern");
        pattern[0, 0] = true;
        pattern[1, 4] = true;
        var before = (bool[,])pattern.Clone();
        Call("CompleteBeatMelodyGuide");
        Assert.IsTrue(Get<bool>("beatMelodyGuideCompleted"));
        Assert.IsFalse(MelodyHintVisible);
        CollectionAssert.AreEqual(before, pattern);
        Set("melodyPadMode", false);
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(MelodyHintVisible);
    }

    [Test]
    public void MelodyHintKeepsNumberKeysAndPlaybackControlsAvailable()
    {
        PrepareMelodyHint();
        foreach (var key in new[] { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
                     KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Keypad1, KeyCode.Keypad5 })
        {
            var input = new Event { type = EventType.KeyDown, keyCode = key };
            Assert.IsFalse(Handle(input));
            Assert.AreEqual(EventType.KeyDown, input.type);
        }
        Assert.IsFalse(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = new Vector2(330f, 630f) }));
        Assert.IsTrue(MelodyHintVisible, "Only an actual melody note completes the hint.");
    }

    [Test]
    public void MelodyCardShieldsItsTextButLeavesTheDrumPanelClear()
    {
        PrepareMelodyHint();
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatMelodyGuideCardRect",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Assert.Greater(card.x, 724f);
        Assert.Less(card.xMax, 1180f);
        Assert.That(card.center.y, Is.InRange(222f, 565f));
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown, button = 0,
            mousePosition = card.center }));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        Assert.IsTrue(MelodyHintVisible, "Clicking the text does not skip the keyboard prompt.");
    }

    private void PrepareMelodyHint()
    {
        Set("beatKeyboardGuideDismissed", true);
        Set("beatRecordingGuideCompleted", true);
        Set("beatStopRecordingGuideCompleted", true);
    }

    private void PrepareStopHint(int hits = 4, float sinceStart = 6f, float firstHitAt = 0f)
    {
        Set("beatKeyboardGuideDismissed", true);
        Set("beatRecordingGuideCompleted", true);
        Set("beatboxMode", true);
        Set("beatPadStartTime", Time.unscaledTime - sinceStart);
        Set("beatPadRecordedStepCount", 16);
        var events = Get<IList>("beatEvents");
        events.Clear();
        var eventType = events.GetType().GetGenericArguments()[0];
        for (var index = 0; index < hits; index++)
        {
            var hit = Activator.CreateInstance(eventType);
            eventType.GetField("track").SetValue(hit, index % 3);
            eventType.GetField("time").SetValue(hit, firstHitAt + index * .25f);
            eventType.GetField("absoluteStep").SetValue(hit, index * 4);
            events.Add(hit);
        }
    }

    [TestCase(0, 60f, 0f, false)]
    [TestCase(1, 60f, 0f, false)]
    [TestCase(3, 6f, 0f, false)]
    [TestCase(4, 2f, 0f, false)]
    [TestCase(4, 3f, 0f, true)]
    [TestCase(4, 10f, 9f, false)]
    [TestCase(4, 12f, 9f, true)]
    public void StopHintWaitsForEnoughPlayedHitsAndTimeSinceFirstHit(
        int hits, float sinceStart, float firstHitAt, bool expected)
    {
        PrepareStopHint(hits, sinceStart, firstHitAt);
        Assert.AreEqual(expected, StopHintVisible);
        Assert.IsTrue(Get<bool>("beatboxMode"), "A hint never stops the recorder automatically.");
        Assert.AreEqual(hits, Get<IList>("beatEvents").Count);
    }

    [TestCase("settingsOpen")]
    [TestCase("customMelodyRecorderOpen")]
    [TestCase("tutorialRunActive")]
    [TestCase("melodyPadMode")]
    [TestCase("surveyFeedbackPromptOpen")]
    public void StopHintWaitsWhileOtherOverlaysAreOpen(string field)
    {
        PrepareStopHint();
        Assert.IsTrue(StopHintVisible);
        Set(field, true);
        Assert.IsFalse(StopHintVisible);
        Set(field, false);
        Assert.IsTrue(StopHintVisible);
    }

    [Test]
    public void RestartingTakeResetsTheStopHintDelay()
    {
        PrepareStopHint();
        Assert.IsTrue(StopHintVisible);
        PrepareStopHint(0, 0f);
        Assert.IsFalse(StopHintVisible);
        PrepareStopHint(4, 1f);
        Assert.IsFalse(StopHintVisible);
    }

    [Test]
    public void StopHintShieldsOnlyTheCardAndKeepsStopAndKeysUsable()
    {
        PrepareStopHint();
        Assert.IsTrue(Handle(new Event { type = EventType.MouseDown,
            button = 0, mousePosition = new Vector2(200f, 480f) }));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        Assert.IsFalse(Handle(new Event { type = EventType.MouseDown,
            button = 0, mousePosition = new Vector2(205f, 630f) }));
        Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = KeyCode.J }));
        Assert.IsTrue(StopHintVisible);
    }

    [Test]
    public void StoppingWithNotesConvertsPatternAndCompletesHintOnce()
    {
        PrepareStopHint();
        var pattern = Get<bool[,]>("pattern");
        pattern[3, 7] = true; // Keep the bass track intact.
        var before = (bool[,])pattern.Clone();
        Assert.IsTrue(StopHintVisible);
        CollectionAssert.AreEqual(before, pattern, "Showing the hint never changes the music.");
        Call("CompleteBeatStopRecordingGuide");
        Assert.IsFalse(Get<bool>("beatStopRecordingGuideCompleted"), "Do not complete while recording.");
        Set("beatboxMode", false);
        Call("ConvertEventsToPattern");
        Call("CompleteBeatStopRecordingGuide");
        Assert.IsTrue(pattern[0, 0]);
        Assert.IsTrue(pattern[1, 4]);
        Assert.IsTrue(pattern[2, 8]);
        Assert.IsTrue(pattern[0, 12]);
        Assert.IsTrue(pattern[3, 7]);
        Assert.IsTrue(Get<bool>("beatStopRecordingGuideCompleted"));
        Assert.IsFalse(StopHintVisible);
        PrepareStopHint();
        Assert.IsFalse(StopHintVisible, "A completed guide does not repeat on the next take.");
    }

    [Test]
    public void EmptyStopDoesNotSkipTheHintForNextTake()
    {
        PrepareStopHint(0);
        Set("beatboxMode", false);
        Call("CompleteBeatStopRecordingGuide");
        Assert.IsFalse(Get<bool>("beatStopRecordingGuideCompleted"));
    }

    [Test]
    public void RecordingHintWaitsForFirstCardAndDoesNotConsumeControls()
    {
        Assert.IsFalse(RecordingHintVisible);
        Call("AcknowledgeBeatKeyboardGuide");
        Assert.IsTrue(RecordingHintVisible);
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown)));
        Assert.IsFalse(Handle(Pointer(EventType.MouseUp)));
        Assert.IsFalse(Handle(new Event { type = EventType.KeyDown, keyCode = KeyCode.J }));
        Assert.IsTrue(RecordingHintVisible);
        Assert.IsFalse(Get<bool>("beatRecordingGuideCompleted"));
    }

    [Test]
    public void RecordingHintOnlyCompletesAfterDrumRecordingStarts()
    {
        Call("AcknowledgeBeatKeyboardGuide");
        Call("CompleteBeatRecordingGuide");
        Assert.IsTrue(RecordingHintVisible);
        Set("beatboxMode", true);
        Call("CompleteBeatRecordingGuide");
        Assert.IsTrue(Get<bool>("beatRecordingGuideCompleted"));
        Assert.IsFalse(RecordingHintVisible);
        Set("beatboxMode", false);
        SetStage("Brief");
        SetStage("Beat");
        Assert.IsFalse(RecordingHintVisible, "Stopping recording or revisiting must not repeat the hint.");
        Assert.IsFalse(Visible);
    }

    [Test]
    public void RecordingCardTextDoesNotClickThroughToDrumGrid()
    {
        Call("AcknowledgeBeatKeyboardGuide");
        var down = new Event { type = EventType.MouseDown, button = 0,
            mousePosition = new Vector2(200f, 480f) };
        Assert.IsTrue(Handle(down));
        Assert.AreEqual(EventType.Used, down.type);
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp)));
        Assert.IsTrue(RecordingHintVisible);
        Assert.IsFalse(Get<bool>("beatRecordingGuideCompleted"));
        var record = new Event { type = EventType.MouseDown, button = 0,
            mousePosition = new Vector2(205f, 630f) };
        Assert.IsFalse(Handle(record), "The target button remains clickable.");
    }

    [Test]
    public void MelodyRecordingTemporarilyHidesButDoesNotCompleteDrumHint()
    {
        Call("AcknowledgeBeatKeyboardGuide");
        Set("melodyPadMode", true);
        Call("CompleteBeatRecordingGuide");
        Assert.IsFalse(RecordingHintVisible);
        Assert.IsFalse(Get<bool>("beatRecordingGuideCompleted"));
        Set("melodyPadMode", false);
        Assert.IsTrue(RecordingHintVisible);
    }

    [TestCase(1180f, 708f)]
    [TestCase(1920f, 1080f)]
    [TestCase(800f, 600f)]
    [TestCase(2560f, 1080f)]
    public void RecordingCardStaysAboveActualRecordButton(float width, float height)
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var target = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatDrumRecordButtonRect", flags)
            .Invoke(null, null);
        var card = (Rect)typeof(ShowMeTheRapDemo).GetMethod("BeatRecordingGuideCardRect", flags)
            .Invoke(null, null);
        Assert.That(target.center.x, Is.EqualTo(290f / 1672f * 1180f).Within(.001f));
        Assert.That(target.y, Is.EqualTo(780f / 941f * 708f).Within(.001f));
        Assert.IsFalse(card.Overlaps(target), "Never cover the button being pointed at.");
        Assert.Less(card.yMax, target.y - 20f, "Leave space for the downward arrow.");
        Assert.That(target.center.x, Is.InRange(card.x, card.xMax));
        var scale = Mathf.Min(width / 1180f, height / 708f);
        var offset = new Vector2((width - 1180f * scale) * .5f, (height - 708f * scale) * .5f);
        var screenCard = new Rect(offset + card.position * scale, card.size * scale);
        Assert.GreaterOrEqual(screenCard.x, 0f);
        Assert.GreaterOrEqual(screenCard.y, 0f);
        Assert.LessOrEqual(screenCard.xMax, width);
        Assert.LessOrEqual(screenCard.yMax, height);
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Beat Keyboard Guide")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(BeatKeyboardGuideTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new BeatKeyboardGuideTests();
                try
                {
                    tests.SetUp();
                    method.Invoke(tests, args);
                    count++;
                }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[BEAT KEYBOARD GUIDE TESTS] {count} checks passed.");
    }
}
