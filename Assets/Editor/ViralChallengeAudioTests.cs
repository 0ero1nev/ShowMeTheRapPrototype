using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ViralChallengeAudioTests
{
    private const BindingFlags PrivateInstance =
        BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject demoObject;
    private GameObject audioObject;
    private ShowMeTheRapDemo demo;
    private AudioSource lobby;
    private AudioSource beat;
    private AudioSource vocal;
    private AudioClip lobbyClip;
    private AudioClip selectedBeat;
    private UnityEngine.Random.State randomState;

    [SetUp]
    public void SetUp()
    {
        randomState = UnityEngine.Random.state;
        // Keep Awake disabled: these tests must not load or save the player's
        // career, start local AI services, or request microphone access.
        demoObject = new GameObject("Viral audio test");
        demoObject.SetActive(false);
        demo = demoObject.AddComponent<ShowMeTheRapDemo>();
        Set("playerId", "");
        Set("showingPrologue", false);
        Set("titleScreenOpen", false);
        Set("suppressCareerSaveForTitleReload", true);

        audioObject = new GameObject("Viral audio test sources");
        lobby = audioObject.AddComponent<AudioSource>();
        beat = audioObject.AddComponent<AudioSource>();
        vocal = audioObject.AddComponent<AudioSource>();
        lobbyClip = AudioClip.Create("Lobby", 80000, 1, 8000, false);
        selectedBeat = AudioClip.Create("Selected beat", 80000, 1, 8000, false);
        lobby.clip = lobbyClip;
        lobby.volume = .14f;
        Set("lobbyBgmSource", lobby);
        Set("beatSource", beat);
        Set("vocalSource", vocal);
        Get<bool[]>("completedTasks")[0] = true;
        Get<AudioClip[]>("completedTaskBeatClips")[0] = selectedBeat;
        Set("viralSelectedSong", 0);
        Set("viralSongDuration", 60f);
    }

    [TearDown]
    public void TearDown()
    {
        Get<AudioClip[]>("completedTaskBeatClips")[0] = null;
        UnityEngine.Object.DestroyImmediate(demoObject);
        UnityEngine.Object.DestroyImmediate(audioObject);
        UnityEngine.Object.DestroyImmediate(lobbyClip);
        UnityEngine.Object.DestroyImmediate(selectedBeat);
        UnityEngine.Random.state = randomState;
    }

    [Test]
    public void OpeningChallengeStopsLobbyWithoutPreviewingDefaultSong()
    {
        lobby.Play();
        Invoke("OpenViralChallenge");

        Assert.IsTrue(Get<bool>("viralChallengeOpen"));
        Assert.AreEqual(0, Get<int>("viralSelectedSong"));
        Assert.AreEqual(-1, Get<int>("archivedTaskPlaybackTask"));
        AssertLobbyStopped();
    }

    [Test]
    public void StartingDefaultSongWaitsForAllGuideClicksBeforeUsingSelectedBeat()
    {
        lobby.Play();
        Invoke("BeginViralChallengeLive");

        AssertLobbyStopped();
        Assert.IsFalse(beat.isPlaying);
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
        Assert.AreEqual("Preparing", Get<object>("viralGameplayState").ToString());
        Assert.AreEqual("Chat", Get<object>("viralLiveGuideStep").ToString());
        ClickGuide();
        Assert.AreEqual("Cards", Get<object>("viralLiveGuideStep").ToString());
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
        ClickGuide();
        Assert.AreEqual("Timing", Get<object>("viralLiveGuideStep").ToString());
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
        ClickGuide();
        Assert.AreEqual("None", Get<object>("viralLiveGuideStep").ToString());
        Assert.AreEqual("Playing", Get<object>("viralGameplayState").ToString());
        Assert.AreSame(selectedBeat, beat.clip);
        Assert.IsNull(vocal.clip);
        Assert.IsTrue(beat.loop);
        Assert.Greater(beat.volume, 0f);
        Assert.GreaterOrEqual(Get<double>("viralAudioDspStartedAt"), 0d);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void ReadingAnyGuideStepNeverAdvancesClockOrScores(int clicks)
    {
        Set("viralChallengeOpen", true);
        Invoke("BeginViralChallengeLive");
        for (var i = 0; i < clicks; i++) ClickGuide();
        Set("viralLiveStartedAt", Time.unscaledTime - 300f);
        Set("viralNextOrganicCommentAt", -300f);
        var comments = Get<IList>("viralLiveComments");
        var example = comments[0];
        example.GetType().GetField("bornAt").SetValue(example, -300f);
        Invoke("UpdateViralChallenge");
        Invoke("UpdateViralRealtimeGameplay");
        Invoke("SelectViralResponseCard", Get<int[]>("viralMomentCardChoices")[0]);
        Invoke("TryResolveViralMomentTiming");

        Assert.AreEqual(0f, Invoke("CurrentViralSongTime"));
        Assert.AreEqual(0f, Get<float>("viralSongTime"));
        Assert.AreEqual(-1, Get<int>("viralMomentSelectedCard"));
        Assert.AreEqual(0, Get<int>("viralMissCount"));
        Assert.AreEqual(0, Get<int>("viralPerfectCount"));
        Assert.AreEqual(36f, Get<float>("viralHype"));
        Assert.AreEqual(5, comments.Count);
        Assert.AreSame(example, comments[0]);
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
        foreach (var node in Get<IList>("viralChallengeNodes"))
            Assert.IsFalse((bool)node.GetType().GetField("triggered").GetValue(node));
    }

    [Test]
    public void HeldClickAndRepaintCannotSkipStepsAndFinalReleaseIsConsumed()
    {
        Invoke("BeginViralChallengeLive");
        Assert.IsTrue(Handle(EventType.MouseDown));
        Assert.IsTrue(Handle(EventType.MouseDown));
        Assert.IsTrue(Handle(EventType.MouseDrag));
        Assert.IsFalse(Handle(EventType.Repaint));
        Assert.IsFalse(Handle(EventType.Layout));
        Assert.AreEqual("Cards", Get<object>("viralLiveGuideStep").ToString());
        Assert.IsTrue(Handle(EventType.MouseUp));
        ClickGuide();
        Assert.IsTrue(Handle(EventType.MouseDown));
        Assert.IsTrue(Handle(EventType.MouseUp));
        Assert.IsFalse(Handle(EventType.MouseDown));
        Assert.AreEqual(-1, Get<int>("viralMomentSelectedCard"));
        Assert.AreEqual("Watching", Get<object>("viralMomentInteractionState").ToString());
    }

    [Test]
    public void EntryReleaseRightClickAndKeysDoNotAcknowledgeGuide()
    {
        Invoke("BeginViralChallengeLive");
        Handle(EventType.MouseUp);
        Handle(EventType.MouseDown, 1);
        Handle(EventType.MouseUp, 1);
        Handle(EventType.KeyDown);
        Handle(EventType.KeyUp);
        Assert.AreEqual("Chat", Get<object>("viralLiveGuideStep").ToString());
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
    }

    [Test]
    public void FinalClickDiscardsPreviewAndStartsFreshAfterLongReading()
    {
        Invoke("BeginViralChallengeLive");
        var example = Get<IList>("viralLiveComments")[0];
        Set("viralLiveStartedAt", Time.unscaledTime - 300f);
        ClickGuide();
        ClickGuide();
        ClickGuide();
        Assert.That((float)Invoke("CurrentViralSongTime"), Is.InRange(0f, .25f));
        Assert.AreEqual(2, Get<IList>("viralLiveComments").Count);
        CollectionAssert.DoesNotContain(Get<IList>("viralLiveComments"), example);
        Assert.Greater(Get<float>("viralNextOrganicCommentAt"), Time.unscaledTime);
        Assert.AreEqual(-1, Get<int>("viralMomentPreferredCard"));
        var startedAt = Get<double>("viralAudioDspStartedAt");
        Invoke("AdvanceViralLiveGuide");
        Invoke("BeginViralChallengeLive");
        Assert.AreEqual(startedAt, Get<double>("viralAudioDspStartedAt"));
    }

    [Test]
    public void ExitingGuidePreservesOriginalAudioAndReentryRestartsFirstStep()
    {
        beat.clip = lobbyClip;
        beat.volume = .37f;
        Invoke("OpenViralChallenge");
        Invoke("BeginViralChallengeLive");
        ClickGuide();
        Invoke("ExitViralChallenge");
        Assert.AreSame(lobbyClip, beat.clip);
        Assert.AreEqual(.37f, beat.volume);
        Assert.IsFalse(Get<bool>("viralLiveGuidePointerCaptured"));
        Assert.AreEqual("None", Get<object>("viralLiveGuideStep").ToString());
        Invoke("OpenViralChallenge");
        Invoke("BeginViralChallengeLive");
        Assert.AreEqual("Chat", Get<object>("viralLiveGuideStep").ToString());
    }

    [Test]
    public void NoSongCannotOpenGuideOrStartAudio()
    {
        Set("viralSelectedSong", -1);
        Invoke("BeginViralChallengeLive");
        Assert.AreEqual("None", Get<object>("viralLiveGuideStep").ToString());
        Assert.IsFalse(Handle(EventType.MouseDown));
        Assert.AreEqual(-1d, Get<double>("viralAudioDspStartedAt"));
    }

    private bool Handle(EventType type, int button = 0)
    {
        var input = new Event { type = type, button = button,
            mousePosition = new Vector2(600f, 650f), keyCode = KeyCode.Space };
        var handled = (bool)Invoke("HandleViralLiveGuideInput", input);
        if (handled) Assert.AreEqual(EventType.Used, input.type);
        return handled;
    }

    private void ClickGuide()
    {
        Assert.IsTrue(Handle(EventType.MouseDown));
        Assert.IsTrue(Handle(EventType.MouseUp));
    }

    [TestCase("Setup")]
    [TestCase("Live")]
    [TestCase("Results")]
    public void ChallengeUpdateKeepsLobbySilentInEveryPhase(string phase)
    {
        Set("viralChallengeOpen", true);
        SetEnum("viralChallengePhase", phase);
        lobby.Play();

        Invoke("Update");

        AssertLobbyStopped();
    }

    [Test]
    public void LobbyUpdateDoesNotStopChallengeBeatOverLyricsPage()
    {
        Set("viralChallengeOpen", true);
        SetEnum("stage", "Lyrics");
        beat.clip = selectedBeat;
        beat.Play();
        Assert.IsTrue(beat.isPlaying);

        Invoke("UpdateLobbyBgm");

        AssertLobbyStopped();
        Assert.IsTrue(beat.isPlaying);
        Assert.AreSame(selectedBeat, beat.clip);
    }

    [Test]
    public void LeavingChallengeAllowsLobbyMusicToResume()
    {
        Invoke("OpenViralChallenge");
        Invoke("ExitViralChallenge");
        Invoke("UpdateLobbyBgm");

        Assert.IsFalse(Get<bool>("viralChallengeOpen"));
        Assert.IsTrue(lobby.isPlaying);
        Assert.AreSame(lobbyClip, lobby.clip);
    }

    private void AssertLobbyStopped()
    {
        Assert.AreEqual(0f, lobby.volume);
        Assert.IsFalse(lobby.isPlaying);
    }

    private object Invoke(string name, params object[] args)
    {
        var method = typeof(ShowMeTheRapDemo).GetMethod(name, PrivateInstance);
        Assert.IsNotNull(method, name);
        return method.Invoke(demo, args);
    }

    private T Get<T>(string name)
    {
        return (T)Field(name).GetValue(demo);
    }

    private void Set(string name, object value)
    {
        Field(name).SetValue(demo, value);
    }

    private void SetEnum(string name, string value)
    {
        var field = Field(name);
        field.SetValue(demo, Enum.Parse(field.FieldType, value));
    }

    private static FieldInfo Field(string name)
    {
        var field = typeof(ShowMeTheRapDemo).GetField(name, PrivateInstance);
        Assert.IsNotNull(field, name);
        return field;
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Viral Live Guide and Audio")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(ViralChallengeAudioTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new ViralChallengeAudioTests();
                try
                {
                    tests.SetUp();
                    method.Invoke(tests, args);
                    count++;
                }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[VIRAL LIVE GUIDE TESTS] {count} checks passed.");
    }
}
