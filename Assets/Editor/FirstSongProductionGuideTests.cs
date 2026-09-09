using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class FirstSongProductionGuideTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("First song desk guide test");
        host.SetActive(false); // No Awake, microphone, or player-save writes.
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("showingPrologue", false);
        Set("titleScreenOpen", false);
        SetStage("Brief");
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);
    private object Call(string name, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private).Invoke(demo, args);
    private bool Visible => (bool)Call("ShouldShowFirstSongProductionGuide");
    private void SetStage(string name) => Set("stage", Enum.Parse(
        typeof(ShowMeTheRapDemo).GetField("stage", Private).FieldType, name));

    [Test]
    public void GuideWaitsForAcceptanceAndReturnsToDesk()
    {
        Assert.IsFalse(Visible);
        Call("SelectPhoneJob", 0);
        Assert.IsFalse(Visible, "Selecting a brief is not accepting it.");
        Set("phoneOpen", true);
        Call("AcceptPhoneTaskToStudio", 0);
        Assert.AreEqual("Brief", Get<object>("stage").ToString());
        Assert.IsFalse(Get<bool>("phoneOpen"));
        Assert.IsTrue(Visible);
        Assert.IsFalse(Get<bool>("tutorialRunActive"), "Keep production controls available.");
    }

    [TestCase("phoneOpen")]
    [TestCase("storeOpen")]
    [TestCase("notebookOpen")]
    [TestCase("microphoneInspectOpen")]
    [TestCase("cityMapOpen")]
    [TestCase("settingsOpen")]
    [TestCase("surveyFeedbackPromptOpen")]
    [TestCase("dissBattleOpen")]
    [TestCase("viralChallengeOpen")]
    [TestCase("feyaArrivalActive")]
    [TestCase("internetEpilogueActive")]
    [TestCase("internetStudioIntroActive")]
    [TestCase("showingPrologue")]
    [TestCase("titleScreenOpen")]
    [TestCase("tutorialRunActive")]
    public void OverlayHidesGuideWithoutDismissingIt(string overlay)
    {
        Set("studioTaskAccepted", true);
        Assert.IsTrue(Visible);
        Set(overlay, true);
        Assert.IsFalse(Visible);
        Set(overlay, false);
        Assert.IsTrue(Visible);
    }

    [TestCase("Beat")]
    [TestCase("Lyrics")]
    [TestCase("Record")]
    [TestCase("Mix")]
    [TestCase("Release")]
    [TestCase("Freestyle")]
    public void GuideOnlyDrawsOnDesk(string stage)
    {
        Set("studioTaskAccepted", true);
        SetStage(stage);
        Assert.IsFalse(Visible);
    }

    [Test]
    public void LaterJobsAndExistingReleasesDoNotShowOpeningHint()
    {
        Set("studioTaskAccepted", true);
        Set("briefIndex", 1);
        Assert.IsFalse(Visible);
        Set("briefIndex", 0);
        Set("releaseCount", 1);
        Assert.IsFalse(Visible);
        Set("releaseCount", 0);
        Get<bool[]>("completedTasks")[0] = true;
        Assert.IsFalse(Visible);
        Get<bool[]>("completedTasks")[0] = false;
        Set("firstSongTutorialComplete", true);
        Assert.IsFalse(Visible);
    }

    [Test]
    public void AcknowledgementDoesNotCompleteTaskOrLegacyTutorial()
    {
        Call("AcknowledgeFirstSongProductionGuide");
        Assert.IsFalse(Get<bool>("firstSongProductionGuideDismissed"));
        Set("studioTaskAccepted", true);
        Call("AcknowledgeFirstSongProductionGuide");
        Assert.IsFalse(Visible);
        Assert.IsTrue(Get<bool>("studioTaskAccepted"));
        Assert.IsFalse(Get<bool[]>("completedTasks")[0]);
        Assert.IsFalse(Get<bool>("firstSongTutorialComplete"));
        Call("AcceptPhoneTaskToStudio", 0);
        Assert.IsFalse(Visible, "Accepting the same task must not replay the hint.");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ProgrammaticBeatEntryDoesNotSkipTheDeskTour(bool officialTask)
    {
        Set("studioTaskAccepted", true);
        Set("firstChapterMusicLibraryLoaded", true);
        Set("beatWorkspaceNeedsFreshStart", true);
        if (officialTask) Call("OpenStudioProductionStep", 0);
        else Call("EnterBeatWorkspace", false);
        Assert.AreEqual("Beat", Get<object>("stage").ToString());
        Assert.IsFalse(Get<bool>("firstSongProductionGuideDismissed"));
        Assert.IsFalse(Get<bool>("tutorialRunActive"));
        SetStage("Brief");
        Assert.IsTrue(Visible);
    }

    [TestCase(false, 0)]
    [TestCase(false, 1)]
    [TestCase(false, 2)]
    [TestCase(false, 3)]
    [TestCase(false, 4)]
    [TestCase(true, 1)]
    public void SaveReloadPreservesGuideFlagRegardlessOfArchiveRecovery(bool dismissed, int step)
    {
        Set("studioTaskAccepted", true);
        Set("firstSongProductionGuideStep", step);
        if (dismissed) Call("AcknowledgeFirstSongProductionGuide");
        var save = Call("BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType());
        Set("firstSongProductionGuideDismissed", !dismissed);
        Set("firstSongProductionGuideStep", step == 0 ? 1 : 0);
        Set("firstSongGuidePointerCaptured", true);
        Call("ApplyCareerSaveData", restored);
        Assert.AreEqual(dismissed, Get<bool>("firstSongProductionGuideDismissed"));
        Assert.AreEqual(step, Get<int>("firstSongProductionGuideStep"));
        Assert.IsFalse(Get<bool>("firstSongGuidePointerCaptured"));
        // Career reconciliation can discover real archive WAVs on this machine.
        // Those completed songs correctly suppress the hint; the guide flag
        // itself must round-trip independently of that existing recovery path.
    }

    [Test]
    public void OldSaveWithoutGuideFieldDefaultsToUnacknowledged()
    {
        var save = Call("BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(
            "{\"version\":15,\"briefIndex\":0,\"studioTaskAccepted\":true}", save.GetType());
        Set("firstSongProductionGuideDismissed", true);
        Set("firstSongProductionGuideStep", 1);
        Call("ApplyCareerSaveData", restored);
        Assert.IsFalse(Get<bool>("firstSongProductionGuideDismissed"));
        Assert.AreEqual(0, Get<int>("firstSongProductionGuideStep"));
    }

    private Event Pointer(EventType type, float x = 400f, float y = 400f, int button = 0)
        => new Event { type = type, mousePosition = new Vector2(x, y), button = button };
    private bool Handle(Event input) => (bool)Call("HandleFirstSongProductionGuideInput", input);

    [TestCase(400f, 400f)] // Desk background.
    [TestCase(674f, 154f)] // Beat shortcut.
    [TestCase(1022f, 154f)] // Shop launcher.
    [TestCase(1114f, 154f)] // Phone launcher.
    [TestCase(800f, 310f)] // Hint card.
    [TestCase(1150f, 20f)] // Settings.
    [TestCase(-12f, 400f)] // Window letterboxing, outside the reference canvas.
    public void ClickAnywhereAdvancesOnePageAndConsumesTheWholeClick(float x, float y)
    {
        Set("studioTaskAccepted", true);
        var down = Pointer(EventType.MouseDown, x, y);
        Assert.IsTrue(Handle(down));
        Assert.AreEqual(EventType.Used, down.type);
        Assert.AreEqual(1, Get<int>("firstSongProductionGuideStep"));
        Assert.IsFalse(Get<bool>("firstSongProductionGuideDismissed"));
        Assert.AreEqual("Brief", Get<object>("stage").ToString());
        Assert.IsFalse(Get<bool>("storeOpen"));
        Assert.IsFalse(Get<bool>("phoneOpen"));
        Assert.IsFalse(Get<bool>("settingsOpen"));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDrag, x, y)));
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp, x, y)));
        Assert.IsTrue(Visible, "One click must not advance twice.");
    }

    [Test]
    public void FinalClickFinishesAndItsReleaseCannotOpenTheShop()
    {
        Set("studioTaskAccepted", true);
        for (var step = 0; step < 4; step++)
        {
            Handle(Pointer(EventType.MouseDown));
            Handle(Pointer(EventType.MouseUp));
        }
        Assert.AreEqual(4, Get<int>("firstSongProductionGuideStep"));
        Assert.IsTrue(Handle(Pointer(EventType.MouseDown, 1022f, 154f)));
        Assert.IsFalse(Visible);
        Assert.IsTrue(Handle(Pointer(EventType.MouseUp, 1022f, 154f)));
        Assert.IsFalse(Get<bool>("storeOpen"));
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown, 1022f, 154f)),
            "After the tour, normal hub controls receive the next click.");
    }

    [Test]
    public void HeldClickAndRepaintDoNotSkipTheNextHint()
    {
        Set("studioTaskAccepted", true);
        Handle(Pointer(EventType.MouseDown));
        Handle(Pointer(EventType.MouseDown));
        Assert.IsFalse(Handle(Pointer(EventType.Repaint)));
        Assert.IsFalse(Handle(Pointer(EventType.Layout)));
        Assert.IsFalse(Handle(Pointer(EventType.Used)));
        Assert.IsTrue(Visible);
        Assert.AreEqual(1, Get<int>("firstSongProductionGuideStep"));
    }

    [Test]
    public void AcceptanceReleaseAndRightClickDoNotAdvanceTheTour()
    {
        Set("studioTaskAccepted", true);
        Handle(Pointer(EventType.MouseUp));
        Handle(Pointer(EventType.MouseDown, button: 1));
        Handle(Pointer(EventType.MouseUp, button: 1));
        Assert.AreEqual(0, Get<int>("firstSongProductionGuideStep"));
    }

    [Test]
    public void HiddenGuideDoesNotStealClicksOrAdvance()
    {
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown)));
        Set("studioTaskAccepted", true);
        Set("phoneOpen", true);
        Assert.IsFalse(Handle(Pointer(EventType.MouseDown)));
        Assert.AreEqual(0, Get<int>("firstSongProductionGuideStep"));
    }

    [MenuItem("Tools/Show Me The Rap/Tests/First Song Production Guide")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(FirstSongProductionGuideTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new FirstSongProductionGuideTests();
                try
                {
                    tests.SetUp();
                    method.Invoke(tests, args);
                    count++;
                }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[FIRST SONG GUIDE TESTS] {count} checks passed.");
    }
}
