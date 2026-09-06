using System.Collections.Generic;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;

public sealed class MusicFileProvenancePolicyTests
{
    private const string Required = MusicFileProvenancePolicy.ProducerFeatBeatId;
    private readonly Dictionary<string, MusicFileData> library =
        new Dictionary<string, MusicFileData>();

    [SetUp]
    public void SetUp() { library.Clear(); }

    private MusicFileData File(string id, MusicFileType type, params string[] parents)
    {
        var file = new MusicFileData
        {
            id = id, displayName = id + ".wav", type = type,
            parentIds = new List<string>(parents)
        };
        library[id] = file;
        return file;
    }

    private MusicFileData Resolve(string id)
    {
        return library.TryGetValue(id, out var file) ? file : null;
    }

    private bool Allowed(MusicFileData master, bool task = true)
    {
        return MusicFileProvenancePolicy.CanSubmit(task, Required, master, Resolve);
    }

    [Test]
    public void DirectTaskBeatAndVocalMixIsAccepted()
    {
        File(Required, MusicFileType.Beat);
        File("vocal", MusicFileType.Vocal);
        Assert.IsTrue(Allowed(File("song", MusicFileType.FullMix, Required, "vocal")));
    }

    [Test]
    public void SecondAndThirdGenerationRemixesKeepTaskBeat()
    {
        File(Required, MusicFileType.Beat);
        File("first", MusicFileType.FullMix, Required, "vocal");
        File("second", MusicFileType.FullMix, "first", "sfx");
        Assert.IsTrue(Allowed(File("third", MusicFileType.FullMix, "second", "another_beat")));
    }

    [Test]
    public void UnrelatedSongFailsEvenWhenTaskBeatExistsInLibrary()
    {
        File(Required, MusicFileType.Beat);
        Assert.IsFalse(Allowed(File("song", MusicFileType.FullMix, "own_beat", "vocal")));
    }

    [Test]
    public void NamesTagsAndGenesAreNotProofOfTaskBeatUsage()
    {
        var song = File("song", MusicFileType.FullMix, "own_beat", "vocal");
        song.displayName = Required;
        song.tags.Add("feat");
        song.genes.Add(new AudioGene { sourceId = Required });
        Assert.IsFalse(Allowed(song));
    }

    [Test]
    public void VocalRecordedDuringTaskDoesNotCountAsTheBeat()
    {
        var vocal = File("vocal", MusicFileType.Vocal);
        vocal.lyricTaskIndex = 3;
        Assert.IsFalse(Allowed(File("song", MusicFileType.FullMix, "vocal", "sfx")));
    }

    [Test]
    public void RenderSnapshotSurvivesDeletedIntermediateAndAnotherRemix()
    {
        File(Required, MusicFileType.Beat);
        var first = File("first", MusicFileType.FullMix, Required, "vocal");
        var second = File("second", MusicFileType.FullMix, "first", "sfx");
        second.sourceFileIds = MusicFileProvenancePolicy.CollectSources(new[] { first }, Resolve);
        library.Remove("first");
        library.Remove(Required);
        Assert.IsTrue(Allowed(second));
        var third = File("third", MusicFileType.FullMix, "second", "sfx2");
        third.sourceFileIds = MusicFileProvenancePolicy.CollectSources(new[] { second }, Resolve);
        library.Remove("second");
        Assert.IsTrue(Allowed(third));
    }

    [Test]
    public void SerializedSourceSnapshotCanBeRestoredWithoutParents()
    {
        var first = File("first", MusicFileType.FullMix, Required, "vocal");
        var savedSources = MusicFileProvenancePolicy.CollectSources(new[] { first }, Resolve);
        library.Clear();
        var reloaded = File("reloaded", MusicFileType.FullMix, "deleted_first");
        reloaded.sourceFileIds = new List<string>(savedSources);
        Assert.IsTrue(Allowed(reloaded));
    }

    [Test]
    public void CyclesAndMissingParentsFailClosedWithoutRecursionOverflow()
    {
        var first = File("first", MusicFileType.FullMix, "second", "missing");
        File("second", MusicFileType.FullMix, "first");
        Assert.IsFalse(Allowed(first));
    }

    [Test]
    public void FreeReleaseAndOrdinaryTasksDoNotRequireProducerBeat()
    {
        var song = File("song", MusicFileType.FullMix, "own_beat", "vocal");
        Assert.IsTrue(Allowed(song, false));
        Assert.IsTrue(MusicFileProvenancePolicy.CanSubmit(true, null, song, Resolve));
    }

    [Test]
    public void NoSelectionOrBareBeatCannotBeSubmittedAsTaskSong()
    {
        Assert.IsFalse(Allowed(null));
        Assert.IsFalse(Allowed(File(Required, MusicFileType.Beat)));
    }
}

public sealed class ProducerFeatAcceptanceTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private AudioClip beat;
    private void Set(string name, object value) => typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);
    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo).GetField(name, Private).GetValue(demo);
    private void Call(string name, params object[] args) => typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("FEAT acceptance notification test"); host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstChapterMusicLibraryLoaded", true);
        Set("careerEventIndex", 3);
        beat = AudioClip.Create("FEAT task test beat", 22050, 1, 22050, false);
        Set("producerFeatBeatClip", beat);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
        Object.DestroyImmediate(beat);
    }

    [TestCase(0, "已加入档案")]
    [TestCase(1, "ADDED TO ARCHIVE")]
    public void AcceptingFeatShowsVisibleArchiveConfirmationAfterBeatArrives(int language, string expected)
    {
        Set("uiLanguageIndex", language); Set("gameLanguageIndex", language);
        Set("phoneOpen", true);
        Call("ResolveCareerEvent", true);
        Call("StartProducerFeatVerse");
        var library = Get<List<MusicFileData>>("firstChapterMusicLibrary");
        Assert.AreEqual(1, library.FindAll(f => f.id == MusicFileProvenancePolicy.ProducerFeatBeatId).Count);
        var delivered = library.Find(f => f.id == MusicFileProvenancePolicy.ProducerFeatBeatId);
        Assert.AreSame(beat, delivered.clip);
        StringAssert.Contains(expected, Get<string>("studioToast"));
        StringAssert.Contains("地下室镀铬", Get<string>("studioToast"));
        CollectionAssert.Contains(Get<string>("studioToast").Split('\n'), delivered.displayName,
            "The full filename, including its extension, gets an intact line");
        Assert.AreEqual(Get<string>("studioToast"), Get<string>("status"));
        Assert.Greater(Get<float>("studioToastUntil"), Time.unscaledTime + 5f);
        Assert.IsFalse(Get<bool>("phoneOpen"), "The phone must not hide the studio toast");
        Assert.AreEqual("Brief", Get<object>("stage").ToString());
        Assert.IsTrue(Get<bool>("studioTaskAccepted"),
            "Accepting FEAT must expose it in the studio task bar.");
        var until = Get<float>("studioToastUntil");
        Call("ResumeProducerFeatVerse");
        Assert.AreEqual(until, Get<float>("studioToastUntil"), "Resuming does not announce a second delivery");
        Assert.AreEqual(1, library.FindAll(f => f.id == MusicFileProvenancePolicy.ProducerFeatBeatId).Count);
    }

    [Test]
    public void ActiveFeatOnlyRequiresAssignedBeatInTheMaster()
    {
        Set("producerCollabActive", true);
        Set("freeSessionMode", false);
        Set("releaseRouteSelection", 0);
        Set("rating", 0);
        var taskBeat = new MusicFileData
        {
            id = MusicFileProvenancePolicy.ProducerFeatBeatId,
            displayName = "Basement Chrome.wav",
            type = MusicFileType.Beat,
            clip = beat,
            tags = new List<string>(),
            parentIds = new List<string>(),
            sourceFileIds = new List<string>()
        };
        var master = new MusicFileData
        {
            id = "feat-master",
            type = MusicFileType.FullMix,
            clip = beat,
            tags = new List<string>(),
            parentIds = new List<string>(),
            sourceFileIds = new List<string>
                { MusicFileProvenancePolicy.ProducerFeatBeatId }
        };
        var library = Get<List<MusicFileData>>("firstChapterMusicLibrary");
        library.Add(taskBeat);
        library.Add(master);

        Assert.IsTrue((bool)typeof(ShowMeTheRapDemo)
            .GetMethod("MixAlchemyInputsMeetCurrentMinimum", Private)
            .Invoke(demo, new object[]
                { new List<MusicFileData> { taskBeat }, null }),
            "The assigned Beat can be rendered into a master by itself");
        Set("producerCollabActive", false);
        Assert.IsFalse((bool)typeof(ShowMeTheRapDemo)
            .GetMethod("MixAlchemyInputsMeetCurrentMinimum", Private)
            .Invoke(demo, new object[]
                { new List<MusicFileData> { taskBeat }, null }),
            "Ordinary mixes still require the normal minimum");
        Set("producerCollabActive", true);

        var readiness = typeof(ShowMeTheRapDemo)
            .GetMethod("TaskReleaseReadinessFor", Private)
            .Invoke(demo, new object[] { master });
        Assert.AreEqual("Ready", readiness.ToString(),
            "FEAT does not require lyrics or a recorded take");
        Assert.IsTrue((bool)typeof(ShowMeTheRapDemo)
            .GetMethod("CanPublishReleaseMaster", Private)
            .Invoke(demo, new object[] { master }),
            "No SFX or minimum grade is required");

        master.sourceFileIds.Clear();
        Assert.IsFalse((bool)typeof(ShowMeTheRapDemo)
            .GetMethod("CanPublishReleaseMaster", Private)
            .Invoke(demo, new object[] { master }),
            "The assigned Beat remains the only FEAT submission gate");
    }

    [TestCase(0, "已加入档案")]
    [TestCase(1, "ADDED TO ARCHIVE")]
    public void ArchiveConfirmationUsesTheActualBeatName(int language, string suffix)
    {
        Set("uiLanguageIndex", language);
        var file = new MusicFileData
        {
            id = MusicFileProvenancePolicy.ProducerFeatBeatId,
            displayName = "夜行 - Night Ride v2.wav",
            type = MusicFileType.Beat,
            clip = beat
        };
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(file);
        Call("NotifyProducerFeatBeatAdded");
        StringAssert.Contains(suffix, Get<string>("studioToast"));
        CollectionAssert.Contains(Get<string>("studioToast").Split('\n'), file.displayName);
        StringAssert.DoesNotContain("地下室镀铬", Get<string>("studioToast"), "Do not relabel a custom filename");
        Assert.AreEqual(Get<string>("studioToast"), Get<string>("status"));
    }

    [TestCase(0)]
    [TestCase(1)]
    public void FullFilenameAndChineseTitleFitTheExpandedToast(int language)
    {
        Set("uiLanguageIndex", language); Set("gameLanguageIndex", language);
        Call("ResolveCareerEvent", true);
        var text = Get<string>("studioToast");
        const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
        var source = new GUIStyle { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 14, wordWrap = false, padding = new RectOffset(8, 8, 8, 8) };
        var style = (GUIStyle)typeof(ShowMeTheRapDemo).GetMethod("StudioToastTextStyle", statics)
            .Invoke(null, new object[] { source });
        var rect = (Rect)typeof(ShowMeTheRapDemo).GetMethod("StudioToastRect", statics)
            .Invoke(null, new object[] { text, style });
        Assert.IsTrue(style.wordWrap);
        Assert.Greater(rect.height, 48f);
        Assert.LessOrEqual(style.CalcHeight(new GUIContent(text), rect.width - 30f), rect.height - 20f);
        Assert.LessOrEqual(style.CalcSize(new GUIContent(text.Split('\n')[1])).x, rect.width - 30f);
        var cardStyle = new GUIStyle(style) { fontSize = 10, wordWrap = false };
        Assert.LessOrEqual(cardStyle.CalcSize(new GUIContent("▤  " + text.Split('\n')[1])).x, 300f,
            "The mission card must also show the full filename");
        Assert.AreEqual(698f, rect.yMax);
        Assert.GreaterOrEqual(rect.y, 0f);
        Assert.IsFalse(source.wordWrap, "Do not alter other studio text styles");
    }

    [Test]
    public void MissingBeatDoesNotAnnounceSuccessfulDelivery()
    {
        Call("NotifyProducerFeatBeatAdded");
        Assert.IsTrue(string.IsNullOrEmpty(Get<string>("studioToast")));
        Assert.IsNotEmpty(Get<string>("status"));
    }

    [Test]
    public void DecliningFeatDoesNotAnnounceOrDeliverTheBeat()
    {
        Call("ResolveCareerEvent", false);
        Assert.IsTrue(string.IsNullOrEmpty(Get<string>("studioToast")));
        Assert.IsFalse(Get<List<MusicFileData>>("firstChapterMusicLibrary")
            .Exists(f => f.id == MusicFileProvenancePolicy.ProducerFeatBeatId));
    }
}
