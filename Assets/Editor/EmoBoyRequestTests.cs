using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class EmoBoyRequestTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private readonly List<AudioClip> uploadClips = new List<AudioClip>();

    [SetUp]
    public void SetUp()
    {
        // No Awake, microphone, real player save, or library writes.
        host = new GameObject("Emo Boy request test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstChapterMusicLibraryLoaded", true);
        Set("lastUiButtonSfxAt", float.PositiveInfinity);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
        foreach (var clip in uploadClips)
            if (clip != null) Object.DestroyImmediate(clip);
        uploadClips.Clear();
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);
    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);
    private object Call(string method, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(method, Private).Invoke(demo, args);

    private static EmoBoyRequestState Ready(int route = 0)
    {
        var state = new EmoBoyRequestState { unlocked = true };
        for (var step = 0; step < EmoBoyDialogue.ChoiceCount; step++)
        {
            state.revealCount = state.CurrentLines().Length;
            Assert.IsTrue(state.SelectReply(route % 3));
            route /= 3;
        }
        state.revealCount = state.CurrentLines().Length;
        return state;
    }

    private static IEnumerable<int> AllRoutes => Enumerable.Range(0, 81);

    [TestCase(0f)]
    [TestCase(120f)]
    public void NewMessagesPreserveTheReadingPositionWhileBrowsingHistory(float offset)
    {
        var state = Ready(242);
        state.step = 4;
        state.revealCount = 1;
        Set("emoBoyRequest", state);
        Set("phoneScroll", new Vector2(0f, offset));
        Call("PreparePhoneBranchScroll", 11, 500f);
        for (var line = 0; line < 3; line++)
        {
            Set("emoBoyNextRevealAt", -1f);
            Call("UpdateEmoBoyDialogueReveal");
            Call("PreparePhoneBranchScroll", 11, 558f + line * 58f);
            Assert.AreEqual(offset, Get<Vector2>("phoneScroll").y);
        }
        Assert.AreEqual(4, state.revealCount, "Reading history must not pause incoming messages");
    }

    [Test]
    public void HeartbreakMessagesUseTheSameReadingPositionPolicy()
    {
        Set("heartbreakDialogueStep", 1);
        Get<int[]>("heartbreakDialogueChoices")[0] = 0;
        Set("heartbreakDialogueRevealCount", 1);
        Set("heartbreakDialogueNextRevealAt", -1f);
        Set("phoneScroll", new Vector2(0f, 120f));
        Call("PreparePhoneBranchScroll", 4, 500f);
        Call("UpdateHeartbreakDialogueReveal");
        Call("PreparePhoneBranchScroll", 4, 558f);
        Assert.AreEqual(2, Get<int>("heartbreakDialogueRevealCount"));
        Assert.AreEqual(120f, Get<Vector2>("phoneScroll").y);
    }

    [Test]
    public void BottomFollowingResumesAfterScrollingBackAndHandlesInitialOverflow()
    {
        Call("PreparePhoneBranchScroll", 11, 0f);
        Call("PreparePhoneBranchScroll", 11, 100f);
        Assert.AreEqual(100f, Get<Vector2>("phoneScroll").y);
        Set("phoneScroll", new Vector2(0f, 20f));
        Call("PreparePhoneBranchScroll", 11, 200f);
        Assert.AreEqual(20f, Get<Vector2>("phoneScroll").y);
        Set("phoneScroll", new Vector2(0f, 199f));
        Call("PreparePhoneBranchScroll", 11, 300f);
        Assert.AreEqual(300f, Get<Vector2>("phoneScroll").y);
        Set("activeVerticalScrollbarControl", 123);
        Call("PreparePhoneBranchScroll", 11, 400f);
        Assert.AreEqual(300f, Get<Vector2>("phoneScroll").y,
            "Holding the scrollbar must override automatic following");
        Set("activeVerticalScrollbarControl", 0);
        Set("phoneScroll", Vector2.zero);
        Call("PreparePhoneBranchScroll", 4, 600f);
        Assert.AreEqual(0f, Get<Vector2>("phoneScroll").y,
            "Changing contacts must not inherit another chat's bottom position");
    }

    [TestCase(EventType.Layout, 1)]
    [TestCase(EventType.Repaint, 0)]
    [TestCase(EventType.ScrollWheel, 0)]
    [TestCase(EventType.MouseDown, 0)]
    [TestCase(EventType.MouseDrag, 0)]
    [TestCase(EventType.MouseUp, 0)]
    public void TranscriptOnlyGrowsDuringLayout(EventType eventType, int expected)
    {
        var state = new EmoBoyRequestState { unlocked = true };
        Set("emoBoyRequest", state);
        Set("emoBoyNextRevealAt", -1f);
        var window = ScriptableObject.CreateInstance<EmoBoyChatScrollTestWindow>();
        var handled = false;
        window.draw = () =>
        {
            if (Event.current.type != eventType) return;
            handled = true;
            Call("UpdateEmoBoyDialogueReveal");
        };
        try
        {
            window.ShowUtility();
            window.SendEvent(new Event { type = eventType });
            Assert.IsTrue(handled, "Exercise the actual IMGUI event context");
            Assert.AreEqual(expected, state.revealCount);
        }
        finally { window.Close(); }
    }

    [Test]
    public void SelectingAReplyStillJumpsToTheNewExchange()
    {
        var state = new EmoBoyRequestState { unlocked = true,
            revealCount = EmoBoyDialogue.Opening().Length };
        Set("emoBoyRequest", state);
        Set("phoneScroll", new Vector2(0f, 20f));
        Call("PreparePhoneBranchScroll", 11, 500f);
        Call("SelectEmoBoyReply", 2);
        Call("PreparePhoneBranchScroll", 11, 558f);
        Assert.AreEqual(558f, Get<Vector2>("phoneScroll").y);
        Assert.AreEqual(1, state.step);
    }

    [Test]
    public void ActualChatScrollbarKeepsItsDragAndWheelPositionAsMessagesArrive()
    {
        var state = Ready(242);
        state.step = 4;
        state.revealCount = 1;
        Set("emoBoyRequest", state);
        Set("smallStyle", new GUIStyle());
        Set("whiteTexture", Texture2D.whiteTexture);
        Set("phoneScroll", new Vector2(0f, 99999f));
        var window = ScriptableObject.CreateInstance<EmoBoyChatScrollTestWindow>();
        window.position = new Rect(100f, 100f, 500f, 340f);
        window.draw = () => Call("DrawPhoneBranchTranscript",
            new Rect(0f, -187f, 500f, 640f), 10f, 460f,
            Call("BuildEmoBoyConversation"), 11);
        try
        {
            window.ShowUtility();
            // Unity can restore the previous utility window's saved size on
            // Show; apply this fixture's geometry after opening it.
            window.position = new Rect(100f, 100f, 500f, 340f);
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            var bottom = Get<Vector2>("phoneScroll").y;
            Assert.Greater(bottom, 200f);
            window.SendEvent(new Event { type = EventType.ScrollWheel,
                mousePosition = new Vector2(100f, 100f), delta = new Vector2(0f, -3f) });
            var reading = Get<Vector2>("phoneScroll").y;
            Assert.Less(reading, bottom);
            state.revealCount++;
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            Assert.AreEqual(reading, Get<Vector2>("phoneScroll").y, .01f);

            // Same viewport/track geometry as the real branch renderer.
            var max = Get<float>("phoneBranchMaxScroll");
            const float viewportHeight = 282f, trackHeight = 244f;
            var thumbHeight = Mathf.Clamp(trackHeight * viewportHeight /
                (max + viewportHeight), 28f, trackHeight);
            var pointer = new Vector2(458f,
                24f + reading / max * (trackHeight - thumbHeight) + thumbHeight * .5f);
            window.SendEvent(new Event { type = EventType.MouseDown,
                button = 0, mousePosition = pointer });
            var control = Get<int>("activeVerticalScrollbarControl");
            Assert.AreNotEqual(0, control);
            state.revealCount++;
            window.SendEvent(new Event { type = EventType.Layout, mousePosition = pointer });
            window.SendEvent(new Event { type = EventType.Repaint, mousePosition = pointer });
            window.SendEvent(new Event { type = EventType.MouseDrag,
                button = 0, mousePosition = pointer });
            Assert.AreEqual(control, Get<int>("activeVerticalScrollbarControl"));
            Assert.AreEqual(reading, Get<Vector2>("phoneScroll").y, .01f,
                "A stationary pointer must not jump when content grows");
            pointer.y -= 10f;
            window.SendEvent(new Event { type = EventType.MouseDrag,
                button = 0, mousePosition = pointer });
            Assert.Less(Get<Vector2>("phoneScroll").y, reading,
                "The original drag must still move the resized transcript");
            window.SendEvent(new Event { type = EventType.MouseUp,
                button = 0, mousePosition = pointer });
            Assert.AreEqual(0, Get<int>("activeVerticalScrollbarControl"));
        }
        finally { window.Close(); }
    }

    [TestCaseSource(nameof(AllRoutes))]
    public void EveryBranchConvergesToTheSameBeatTask(int route)
    {
        var state = Ready(route);
        Assert.AreEqual("EmoRapBeatTask", state.AvailableTaskId);
        Assert.IsTrue(state.Accept());
        Assert.IsTrue(state.CompleteBeat("any_saved_beat"));
        Assert.IsFalse(state.CompleteBeat("another_beat"));
        Assert.AreEqual("any_saved_beat", state.beatFileId);
        Assert.IsTrue(state.unread);
        Assert.IsFalse(state.Accept());
    }

    [Test]
    public void NoInviteForUnfinishedStreamAndCompletedStreamOnlyInvitesOnce()
    {
        var state = new EmoBoyRequestState();
        state.Normalize(false);
        Assert.IsFalse(state.unlocked);
        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 11));
        state.Normalize(true);
        Assert.IsTrue(state.unlocked && state.unread);
        state.unread = false;
        state.Normalize(true);
        Assert.IsFalse(state.unread);
        Set("emoBoyRequest", state);
        Call("UnlockEmoBoyAfterStream");
        Assert.IsFalse(state.unread, "A second stream must not replay the invitation");
    }

    [TestCase("FLOP")]
    [TestCase("COOL")]
    [TestCase("VIRAL")]
    public void LegacyCareerWithAnyFinishedStreamGetsTheContact(string result)
    {
        var save = Call("BuildCareerSaveData");
        var type = save.GetType();
        var record = type.GetField("viralChallengeRecord").GetValue(save);
        record.GetType().GetField("challengeType").SetValue(record, result);
        type.GetField("emoBoyRequest").SetValue(save, null);
        type.GetField("version").SetValue(save, 14);
        Call("ApplyCareerSaveData", save);
        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.unlocked && state.unread);
        Assert.AreEqual(4, Call("PendingPhoneMessageContact"));
        Assert.IsTrue(Get<bool>("contactsUnread"));
    }

    [Test]
    public void FinishingLiveChallengeTriggersAnInvitation()
    {
        Set("uiLanguageIndex", 0);
        Call("FinishViralChallenge");
        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.unlocked && state.unread);
        Assert.IsTrue(Get<bool>("taskUnread"));
        Assert.IsTrue((bool)Call("PhoneContactHasNewMessage", 4));
        Assert.AreEqual("@凌晨两点在线", Call("PublisherName", 11));
        state.unread = false;
        Call("FinishViralChallenge");
        Assert.IsFalse(state.unread);
    }

    [Test]
    public void AcceptedUndeliveredTaskPinsReturningClientAtTopOfContacts()
    {
        var state = Ready();
        Assert.IsTrue(state.Accept());
        state.unread = false;
        Set("emoBoyRequest", state);
        var contacts = new List<int> { 10, 12, 9, 0, 1, 4, 8, 6, 5 };

        Call("PrioritizeActivePhoneTaskContact", contacts);

        Assert.AreEqual(4, contacts[0]);
        CollectionAssert.AreEquivalent(
            new[] { 10, 12, 9, 0, 1, 4, 8, 6, 5 }, contacts);
        Assert.IsTrue(state.accepted);
        Assert.IsFalse(state.beatCompleted);
        Assert.IsTrue(string.IsNullOrEmpty(state.beatFileId));
    }

    [Test]
    public void UnlockedReturningClientBypassesOpeningContractContactGate()
    {
        Set("emoBoyRequest", new EmoBoyRequestState { unlocked = true });
        Get<bool[]>("completedTasks")[0] = false;

        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 4));
    }

    [Test]
    public void DeliveredTaskDoesNotPinReturningClientAboveUnreadContacts()
    {
        var state = Ready();
        Assert.IsTrue(state.Accept());
        Assert.IsTrue(state.CompleteBeat("submitted_emo_beat"));
        Set("emoBoyRequest", state);
        var contacts = new List<int> { 10, 12, 4, 0 };

        Call("PrioritizeActivePhoneTaskContact", contacts);

        CollectionAssert.AreEqual(new[] { 10, 12, 4, 0 }, contacts);
    }

    [Test]
    public void ChapterTwoMapDebugOpensAFreshReturningClientConversation()
    {
        var previous = Ready();
        previous.accepted = true;
        previous.beatCompleted = true;
        Set("emoBoyRequest", previous);
        Set("internetStudioIntroSeen", false);
        Set("internetStudioIntroActive", true);
        Set("phoneOpen", false);
        Set("phoneAppPage", 1);
        Set("selectedPublisher", -1);

        Assert.IsTrue((bool)Call(
            "TryTriggerReturningClientOnChapterTwoClick"));

        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.unlocked);
        Assert.IsFalse(state.accepted);
        Assert.IsFalse(state.beatCompleted);
        Assert.AreEqual(0, state.step);
        Assert.IsFalse(state.unread, "The shortcut opens the message immediately");
        Assert.IsTrue(Get<bool>("internetStudioIntroSeen"));
        Assert.IsFalse(Get<bool>("internetStudioIntroActive"));
        Assert.IsTrue(Get<bool>("phoneOpen"));
        Assert.AreEqual(4, Get<int>("phoneAppPage"));
        Assert.AreEqual(4, Get<int>("selectedPublisher"));
        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 4));
        Assert.AreEqual(4, Get<int>("heartbreakDialogueStep"));
        CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 },
            Get<int[]>("heartbreakDialogueChoices"));

        Set("uiLanguageIndex", 0);
        var transcript = ((IEnumerable)Call("BuildEmoBoyConversation"))
            .Cast<object>()
            .Select(line => (string)line.GetType().GetField("text")
                .GetValue(line)).ToArray();
        Assert.Contains("你们接受点歌吗？", transcript);
        Assert.Contains("yo", transcript);
        Assert.Contains("最后那个 beat 挺狠的。", transcript);
    }

    [Test]
    public void HeartbreakRequestAddsTheBrokenVoiceExchange()
    {
        Set("uiLanguageIndex", 0);
        StringAssert.Contains("人声不能太干净", Get<string[]>("briefs")[3]);
        StringAssert.Contains("声音已经坏掉了", Get<string[]>("briefs")[3]);

        var setup = ((IEnumerable)Call("HeartbreakResponseLines", 2, 0))
            .Cast<object>()
            .Select(line => (string)line.GetType().GetField("text")
                .GetValue(line)).ToArray();
        Assert.Contains("还有一个要求。", setup);
        Assert.Contains("人声别太干净。", setup);
        Assert.Contains("我不知道怎么说。", setup);
        Assert.Contains("就是……别像一个正常人在正常唱歌。", setup);

        var options = ((IEnumerable)Call("HeartbreakReplyOptions", 3))
            .Cast<object>()
            .Select(option => (string)option.GetType().GetField("text")
                .GetValue(option)).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "你要求还挺具体。", "那要像什么？", "坏一点？"
        }, options);

        var response = ((IEnumerable)Call("HeartbreakResponseLines", 3, 2))
            .Cast<object>()
            .Select(line => (string)line.GetType().GetField("text")
                .GetValue(line)).ToArray();
        Assert.Contains("最好像声音也分手了。", response);
        Assert.Contains("有点失真，有点碎。别太严重。", response);
        Assert.Contains("但我不想听起来像在录遗言。", response);
    }

    [TestCase(-1, "FLOP", 0f, "我一直挂着听呢。")]
    [TestCase(0, "", 0f, "我一直挂着听呢。")]
    [TestCase(9, "FLOP", 0f, "我一直挂着听呢。")]
    [TestCase(10, "FLOP", 0f, "直播间不就十来个人吗。")]
    [TestCase(19, "FLOP", 0f, "直播间不就十来个人吗。")]
    [TestCase(20, "FLOP", 0f, "我一直挂着听呢。")]
    [TestCase(999, "COOL", 69f, "我一直挂着听呢。")]
    [TestCase(1000, "FLOP", 0f, "你现在直播间人还挺多。")]
    [TestCase(15000, "COOL", 20f, "你现在直播间人还挺多。")]
    [TestCase(12, "VIRAL", 0f, "你现在直播间人还挺多。")]
    [TestCase(12, "COOL", 70f, "你现在直播间人还挺多。")]
    [TestCase(12, "COOL", 90f, "你现在直播间人还挺多。")]
    public void StreamReplyMatchesAudienceAndHypeWithoutInventingLowViewership(
        int peak, string result, float hype, string expected)
    {
        var state = new EmoBoyRequestState { unlocked = true };
        state.CaptureStreamContext(peak, result, hype);
        state.revealCount = state.CurrentLines().Length;
        Assert.IsTrue(state.SelectReply(2));
        var lines = state.CurrentLines();
        Assert.AreEqual(expected, lines[3].chinese);
        Assert.AreEqual(7, lines.Length, "Keep existing typing checkpoints valid");
        Assert.IsTrue(lines.All(l => !string.IsNullOrWhiteSpace(l.english)));
        Assert.IsTrue(state.ReplyPending);
        state.revealCount = lines.Length;
        Assert.IsTrue(state.SelectReply(0));
    }

    [TestCase(12000, 20f, true)]
    [TestCase(12, 85f, true)]
    [TestCase(12, 20f, false)]
    public void LiveResultSnapshotsContextAndLaterStreamsDoNotRewriteSavedChat(
        int peak, float hype, bool hotReply)
    {
        Set("viralPeakViewers", peak);
        Set("viralHype", hype);
        Call("FinishViralChallenge");
        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.streamContextCaptured);
        Assert.AreEqual(peak, state.streamPeakViewers);
        state.revealCount = state.CurrentLines().Length;
        Assert.IsTrue(state.SelectReply(2));
        state.revealCount = state.CurrentLines().Length;
        var expected = hotReply ? "你现在直播间人还挺多。" : "直播间不就十来个人吗。";
        Assert.AreEqual(expected, state.CurrentLines()[3].chinese);

        // A later stream has the opposite audience/result, but the contact
        // still remembers the stream that triggered the first invitation.
        var record = Get<object>("viralChallengeRecord");
        record.GetType().GetField("peakViewers").SetValue(record, hotReply ? 12 : 15000);
        record.GetType().GetField("challengeType").SetValue(record, hotReply ? "FLOP" : "VIRAL");
        state.unread = false;
        Call("UnlockEmoBoyAfterStream");
        Assert.IsFalse(state.unread);
        var save = Call("BuildCareerSaveData");
        Call("ApplyCareerSaveData", JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType()));
        state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.AreEqual(peak, state.streamPeakViewers);
        Assert.AreEqual(expected, state.CurrentLines()[3].chinese);
        Assert.IsFalse(state.ReplyPending);

        foreach (var language in new[] { 0, 1 })
        {
            Set("uiLanguageIndex", language);
            var transcript = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
                .Select(l => (string)l.GetType().GetField("text").GetValue(l)).ToArray();
            Assert.Contains(language == 0 ? expected : state.CurrentLines()[3].english, transcript);
        }
    }

    [TestCase(15000, "COOL", "你现在直播间人还挺多。")]
    [TestCase(0, "VIRAL", "你现在直播间人还挺多。")]
    [TestCase(12, "FLOP", "直播间不就十来个人吗。")]
    [TestCase(500, "FLOP", "我一直挂着听呢。")]
    [TestCase(0, "FLOP", "我一直挂着听呢。")]
    public void LegacyChatUsesRecordedStreamAndPreservesPartialReply(
        int peak, string result, string expected)
    {
        // Existing saves have no stream-context fields, even if this branch
        // was already partly revealed before the update.
        Set("emoBoyRequest", JsonUtility.FromJson<EmoBoyRequestState>(
            "{\"unlocked\":true,\"step\":1,\"choices\":[2,-1,-1,-1,-1],\"revealCount\":4}"));
        var save = Call("BuildCareerSaveData");
        var record = save.GetType().GetField("viralChallengeRecord").GetValue(save);
        record.GetType().GetField("peakViewers").SetValue(record, peak);
        record.GetType().GetField("challengeType").SetValue(record, result);
        Call("ApplyCareerSaveData", save);
        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.streamContextCaptured);
        Assert.AreEqual(expected, state.CurrentLines()[3].chinese);
        Assert.AreEqual(4, state.revealCount);
        Assert.IsTrue(state.ReplyPending);
        Set("uiLanguageIndex", 0);
        var transcript = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
            .Select(l => (string)l.GetType().GetField("text").GetValue(l)).ToArray();
        Assert.Contains(expected, transcript);
        if (peak != 12) Assert.IsFalse(transcript.Contains("直播间不就十来个人吗。"));
    }

    [TestCase(0, "boss")]
    [TestCase(1, "moon")]
    [TestCase(2, "blockfm")]
    [TestCase(3, "vanta")]
    [TestCase(4, "listener")]
    [TestCase(5, "diss")]
    [TestCase(6, "producer")]
    [TestCase(8, "unknown")]
    [TestCase(9, "radio")]
    [TestCase(10, "challenge")]
    [TestCase(11, "emo")]
    public void ContactDisplayNameFollowsLanguageSwitchWithoutReload(
        int contact, string nameKey)
    {
        foreach (var language in new[] { 0, 1, 0 })
        {
            Set("uiLanguageIndex", language);
            Assert.AreEqual(GameLocalization.Get((GameUiLanguage)language,
                "contact." + nameKey + ".name"), Call("PublisherName", contact));
        }
    }

    [Test]
    public void AnonymousContactKeepsItsIdentityWhenFeyaIsRevealed()
    {
        Set("uiLanguageIndex", 0);
        Assert.AreEqual("陌生号码", Call("PublisherName", 8));
        var flags = Get<object>("storyFlags");
        flags.GetType().GetField("producerArrivalComplete").SetValue(flags, true);
        Assert.AreEqual("菲娅", Call("PublisherName", 8));
        Set("uiLanguageIndex", 1);
        Assert.AreEqual("FEYA", Call("PublisherName", 8));
    }

    [Test]
    public void ReplyAndAcceptanceCannotSkipTypingOrFinalResponse()
    {
        var state = new EmoBoyRequestState { unlocked = true };
        Assert.IsFalse(state.SelectReply(0));
        Assert.IsFalse(state.Accept());
        state.revealCount = state.CurrentLines().Length;
        Assert.IsFalse(state.SelectReply(-1));
        Assert.IsFalse(state.SelectReply(3));
        Assert.IsTrue(state.SelectReply(2));
        Assert.IsFalse(state.SelectReply(0));
        state = Ready();
        state.revealCount = 0;
        Assert.IsFalse(state.Accept());
    }

    [Test]
    public void SaveSnapshotAndReloadPreserveBranchAndTypingCheckpoint()
    {
        var state = Ready(137);
        state.revealCount = 0;
        Set("emoBoyRequest", state);
        var save = Call("BuildCareerSaveData");
        var json = JsonUtility.ToJson(save);
        var expected = state.choices.ToArray();
        state.choices[0] = 2;
        var restoredSave = JsonUtility.FromJson(json, save.GetType());
        Call("ApplyCareerSaveData", restoredSave);
        state = Get<EmoBoyRequestState>("emoBoyRequest");
        CollectionAssert.AreEqual(expected, state.choices);
        Assert.AreEqual(EmoBoyDialogue.ChoiceCount, state.step);
        Assert.AreEqual(0, state.revealCount);
        Assert.IsTrue(state.ReplyPending);
    }

    [Test]
    public void DamagedSaveReopensOnlyMissingChoiceWithoutInventingDialogue()
    {
        var state = Ready();
        state.choices = new[] { 1, 2, -1 };
        state.accepted = true;
        state.Normalize(true);
        Assert.AreEqual(2, state.step);
        CollectionAssert.AreEqual(new[] { 1, 2, -1, -1 }, state.choices);
        Assert.IsFalse(state.accepted);
        Assert.IsNull(state.AvailableTaskId);
        state.choices = null;
        state.step = -5;
        state.Normalize(true);
        Assert.AreEqual(0, state.step);
    }

    private MusicFileData AddUploadFile(string id, MusicFileType type, bool playable = true)
    {
        var file = new MusicFileData { id = id, displayName = id + ".wav", type = type,
            emoRapTraits = new EmoRapBeatTraits { guitar = 80f, emotion = 75f, bass = 80f },
            beatProduction = new BeatProductionScoreData { total = 0 } };
        if (playable)
        {
            file.clip = AudioClip.Create(id, 220, 1, 22050, false);
            file.clip.SetData(Enumerable.Range(0, 220).Select(i => .2f * Mathf.Sin(i * .2f)).ToArray(), 0);
            uploadClips.Add(file.clip);
        }
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(file);
        return file;
    }

    [TestCase(MusicFileType.Beat, true)]
    [TestCase(MusicFileType.Melody, true)]
    [TestCase(MusicFileType.SFX, true)]
    [TestCase(MusicFileType.Sample, true)]
    [TestCase(MusicFileType.FullMix, true)]
    [TestCase(MusicFileType.Vocal, false)]
    [TestCase(MusicFileType.Adlib, false)]
    public void ExplicitUploadRequiresQualifiedNonVocalFileIndependentOfTechnicalScore(MusicFileType type, bool complete)
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var previousTasks = Get<bool[]>("completedTasks").ToArray();
        var file = AddUploadFile("test_file", type);
        Assert.AreEqual(complete, Call("SubmitEmoRapFile", file.id));
        Assert.AreEqual(complete, state.beatCompleted);
        CollectionAssert.AreEqual(previousTasks, Get<bool[]>("completedTasks"));
        if (complete)
        {
            Assert.AreEqual("test_file", state.beatFileId);
            Assert.AreEqual("test_file.wav", state.submittedFileName);
            Assert.AreEqual(4, Call("PendingPhoneMessageContact"));
            var nova = Get<NovaRadioStoryState>("novaRadioStory");
            Assert.IsFalse(nova.unlocked || nova.unread,
                "Accepted chapter-two delivery must end in the returning-client thread");
            AddUploadFile("second", MusicFileType.Beat);
            Assert.IsFalse((bool)Call("SubmitEmoRapFile", "second"));
            Assert.AreEqual("test_file", state.beatFileId);
        }
    }

    [TestCase(false, false, false, EmoRapRevisionReason.Emotion)]
    [TestCase(true, false, false, EmoRapRevisionReason.Emotion)]
    [TestCase(false, false, true, EmoRapRevisionReason.Emotion)]
    [TestCase(true, false, true, EmoRapRevisionReason.Emotion)]
    [TestCase(false, true, false, EmoRapRevisionReason.Guitar)]
    [TestCase(false, true, true, EmoRapRevisionReason.Guitar)]
    [TestCase(true, true, false, EmoRapRevisionReason.Bass)]
    [TestCase(true, true, true, EmoRapRevisionReason.None)]
    public void AllBriefCombinationsSelectOneDeterministicReview(bool guitar, bool emotion, bool bass,
        EmoRapRevisionReason reason)
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var previousTasks = Get<bool[]>("completedTasks").ToArray();
        var file = AddUploadFile("review", MusicFileType.Beat);
        file.emoRapTraits = new EmoRapBeatTraits { guitar = guitar ? 80 : 0,
            emotion = emotion ? 75 : 0, bass = bass ? 80 : 0 };
        var review = EmoRapBeatPolicy.Evaluate(file);
        Assert.AreEqual(reason, review.Reason);
        Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id), "An upload can be processed without being accepted");
        Assert.AreEqual(reason == EmoRapRevisionReason.None, state.beatCompleted);
        Assert.IsTrue(state.accepted, "Revision is never task failure");
        CollectionAssert.AreEqual(previousTasks, Get<bool[]>("completedTasks"));
        if (!state.beatCompleted)
        {
            Assert.AreEqual(reason, state.ActiveRevision.review.Reason);
            Assert.IsEmpty(state.beatFileId);
            Assert.IsFalse(state.vocalOffered || state.vocalReceived);
            Assert.IsTrue(state.unread);
            Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
        }
    }

    [TestCase("808", true)]
    [TestCase("sound-effect", false)]
    public void UploadRehydrates808EvidenceFromPreviouslyRenderedSfxFiles(
        string effectTag, bool accepted)
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var song = AddUploadFile("old_sfx_render", MusicFileType.FullMix);
        song.emoRapTraits = new EmoRapBeatTraits
            { guitar = 80f, emotion = 80f };
        song.sfxPlacements.Add(new SfxPlacementData
            { sfxFileId = "placed_effect", timeNormalized = .5f, gain = .72f });
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(
            new MusicFileData
            {
                id = "placed_effect",
                type = MusicFileType.SFX,
                tags = new List<string> { effectTag }
            });

        Assert.IsTrue((bool)Call("SubmitEmoRapFile", song.id));
        Assert.AreEqual(accepted, state.beatCompleted);
        Assert.AreEqual(accepted, EmoRapBeatPolicy.Evaluate(song).bass);
    }

    [Test]
    public void UploadRecognizesLegacyRare808StoreIdWithoutNewTag()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var song = AddUploadFile("legacy_808_render", MusicFileType.FullMix);
        song.emoRapTraits = new EmoRapBeatTraits
            { guitar = 80f, emotion = 80f };
        const string legacyRare808Id = "store_mixer_beat_52";
        song.sfxPlacements.Add(new SfxPlacementData
            { sfxFileId = legacyRare808Id, timeNormalized = .5f, gain = .72f });
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Add(
            new MusicFileData
            {
                id = legacyRare808Id,
                type = MusicFileType.SFX,
                tags = new List<string> { "sfx", "one-shot", "sound-effect" }
            });

        Assert.IsTrue((bool)Call("SubmitEmoRapFile", song.id));
        Assert.IsTrue(state.beatCompleted);
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(song).bass);
    }

    [Test]
    public void FileNamesSeedGenesAndCurrentKnobsCannotSupplyMissingEvidence()
    {
        var file = AddUploadFile("guitar_emo_808_perfect", MusicFileType.Beat);
        file.emoRapTraits = null;
        file.energy = file.aggression = 100f;
        MixGeneticsSystem.EnsureSeedGenes(file);
        Set("melodyInstrument", 3);
        Set("melodyEmotionScore", 100);
        Set("bassTrackUnlocked", true);
        var review = EmoRapBeatPolicy.Evaluate(file);
        Assert.IsFalse(review.guitar || review.emotion || review.bass);
        file.tags = new List<string> { "GUITAR", "emo rap", "808" };
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(file).Accepted, "Authored legacy tags remain usable");
        file.emoRapTraits = new EmoRapBeatTraits();
        Assert.IsFalse(EmoRapBeatPolicy.Evaluate(file).Accepted, "A known muted render overrides legacy tags");
        file.emoRapTraits = new EmoRapBeatTraits { guitar = float.PositiveInfinity,
            emotion = float.NaN, bass = float.PositiveInfinity };
        review = EmoRapBeatPolicy.Evaluate(file);
        Assert.IsFalse(review.guitar || review.emotion || review.bass);
    }

    [Test]
    public void StoreGuitarTrapTagRepairsOlderZeroTraitSnapshot()
    {
        var file = AddUploadFile("net_drop_01_sfx", MusicFileType.Beat);
        file.tags = new List<string>
            { "beat", "guitar_trap", "inserted-sfx", "808" };
        file.emoRapTraits = new EmoRapBeatTraits
            { guitar = 0f, emotion = 0f, bass = 100f };

        var review = EmoRapBeatPolicy.Evaluate(file);

        Assert.IsTrue(review.guitar,
            "The store's authored GUITAR TRAP tag is explicit guitar evidence");
        Assert.IsTrue(review.emotion,
            "This authored Guitar Trap product carries emotional production evidence");
        Assert.IsTrue(review.bass,
            "Existing inserted-808 evidence must remain intact");
    }

    [Test]
    public void SilentUploadGetsRevisionEvenWithPerfectMetadata()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var file = AddUploadFile("silent", MusicFileType.Beat);
        file.clip.SetData(new float[220], 0);
        Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id));
        Assert.IsFalse(state.beatCompleted);
        Assert.AreEqual(EmoRapRevisionReason.Emotion, state.ActiveRevision.review.Reason);
    }

    [Test]
    public void PatternEvidenceRequiresAudibleNotesDrumsAndRealBass()
    {
        var pattern = new bool[5, 16];
        for (var track = 0; track < 5; track++) pattern[track, 0] = pattern[track, 8] = true;
        var volumes = new[] { 1f, .9f, .82f, 1.35f, 1f };
        Func<int, bool, bool, EmoRapBeatReview> evaluate = (instrument, bass, kick808) =>
            EmoRapBeatPolicy.Evaluate(new MusicFileData { emoRapTraits =
                EmoRapBeatPolicy.FromPattern(pattern, instrument, 75, volumes, bass, kick808) });
        Assert.IsTrue(evaluate(3, true, false).Accepted);
        Assert.IsTrue(evaluate(3, false, true).Accepted, "A real layered kick 808 is also valid");
        Assert.IsFalse(evaluate(3, false, false).bass);
        Assert.IsFalse(evaluate(1, true, false).guitar);
        volumes[3] = 0;
        var muted = evaluate(3, true, false);
        Assert.IsFalse(muted.guitar || muted.emotion);
        volumes[3] = 1.35f;
        volumes[4] = .3f;
        Assert.AreEqual(EmoRapRevisionReason.Bass, evaluate(3, true, false).Reason);
        volumes[4] = 1f;
        volumes[1] = 0;
        Assert.IsFalse(evaluate(3, true, false).bass, "An isolated 808 is not a finished drum part");
    }

    [Test]
    public void RenderSnapshotSurvivesLaterInstrumentChangesAndSaving()
    {
        var pattern = Get<bool[,]>("pattern");
        var lanes = Get<int[,]>("melodyLaneLengths");
        for (var track = 0; track < 5; track++) pattern[track, 0] = pattern[track, 8] = true;
        lanes[1, 0] = lanes[4, 8] = 2;
        Set("melodyInstrument", 3);
        Set("bassTrackUnlocked", true);
        var clip = (AudioClip)Call("CreateBeat", 140, 0, pattern);
        uploadClips.Add(clip);
        var source = host.AddComponent<AudioSource>();
        source.clip = clip;
        Set("beatSource", source);
        Set("melodyInstrument", 0);
        Set("bassTrackUnlocked", false);
        Array.Clear(pattern, 0, pattern.Length);
        Call("CaptureCurrentBeatMusicFile");
        var file = Get<List<MusicFileData>>("firstChapterMusicLibrary").Single();
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(file).Accepted,
            "Saved audio must use its render snapshot, not the now-empty editor");
        var restored = JsonUtility.FromJson<MusicFileData>(JsonUtility.ToJson(file));
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(restored).Accepted);
    }

    [Test]
    public void MixEvidenceUsesRenderInfluenceAndSurvivesParentDeletion()
    {
        var guitar = new MusicFileData { id = "guitar", type = MusicFileType.Beat,
            emoRapTraits = new EmoRapBeatTraits { guitar = 100, emotion = 80 } };
        var drums = new MusicFileData { id = "drums", type = MusicFileType.Beat,
            emoRapTraits = new EmoRapBeatTraits { bass = 85 } };
        var vocal = new MusicFileData { id = "voice", type = MusicFileType.Vocal,
            emoRapTraits = new EmoRapBeatTraits { guitar = 100, emotion = 100, bass = 100 } };
        var analysis = new MixAnalysisResult();
        analysis.inputInfluences.AddRange(new[] { 1f, 1f, 1f });
        var inputs = new[] { guitar, drums, vocal };
        var mix = new MusicFileData { type = MusicFileType.FullMix,
            emoRapTraits = EmoRapBeatPolicy.Inherit(inputs, analysis) };
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(mix).Accepted);
        guitar.emoRapTraits.guitar = 0;
        mix = JsonUtility.FromJson<MusicFileData>(JsonUtility.ToJson(mix));
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(mix).Accepted);
        guitar.emoRapTraits.guitar = 100;
        analysis.inputInfluences[0] = .22f;
        mix.emoRapTraits = EmoRapBeatPolicy.Inherit(inputs, analysis);
        var review = EmoRapBeatPolicy.Evaluate(mix);
        Assert.IsFalse(review.guitar || review.emotion,
            "Quiet guitar and a tagged vocal cannot grant full instrumental credit");
        Assert.IsTrue(review.bass);
    }

    private void FinishRevisionReveal()
    {
        for (var i = 0; i < 20 && (bool)Call("EmoBoyResponsePending"); i++)
        {
            Set("emoBoyNextRevealAt", float.NegativeInfinity);
            Call("UpdateEmoBoyDialogueReveal");
        }
        Assert.IsFalse((bool)Call("EmoBoyResponsePending"));
    }

    [TestCase(EmoRapRevisionReason.Emotion, 0)]
    [TestCase(EmoRapRevisionReason.Emotion, 1)]
    [TestCase(EmoRapRevisionReason.Emotion, 2)]
    [TestCase(EmoRapRevisionReason.Guitar, 0)]
    [TestCase(EmoRapRevisionReason.Guitar, 1)]
    [TestCase(EmoRapRevisionReason.Guitar, 2)]
    [TestCase(EmoRapRevisionReason.Bass, 0)]
    [TestCase(EmoRapRevisionReason.Bass, 1)]
    [TestCase(EmoRapRevisionReason.Bass, 2)]
    public void EveryRevisionReplyResumesAfterReloadAndAllowsCorrectedUpload(EmoRapRevisionReason reason, int choice)
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var file = AddUploadFile("attempt_1", MusicFileType.Beat);
        file.emoRapTraits = new EmoRapBeatTraits {
            guitar = reason == EmoRapRevisionReason.Guitar ? 0 : 80,
            emotion = reason == EmoRapRevisionReason.Emotion ? 0 : 80,
            bass = reason == EmoRapRevisionReason.Bass ? 0 : 80 };
        Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id));
        Call("SelectEmoBoyReply", choice);
        Assert.AreEqual(-1, state.ActiveRevision.choice, "Wait for the NPC to finish");
        Call("OpenEmoRapUploadPicker");
        Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
        Assert.IsFalse((bool)Call("SubmitEmoRapFile", file.id), "Double submit must not replace the feedback");
        FinishRevisionReveal();
        Call("SelectEmoBoyReply", choice);
        Set("emoBoyNextRevealAt", float.NegativeInfinity);
        Call("UpdateEmoBoyDialogueReveal");
        Assert.AreEqual(1, state.ActiveRevision.responseRevealCount);
        var save = Call("BuildCareerSaveData");
        Call("ApplyCareerSaveData", JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType()));
        state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.AreEqual(choice, state.ActiveRevision.choice);
        Assert.AreEqual(1, state.ActiveRevision.responseRevealCount);
        Assert.IsFalse(state.CanUpload);
        FinishRevisionReveal();
        Assert.IsTrue(state.CanUpload);
        var clone = state.Clone();
        clone.revisions[0].review.guitar = !state.revisions[0].review.guitar;
        Assert.AreNotEqual(clone.revisions[0].review.guitar, state.revisions[0].review.guitar);
        var corrected = AddUploadFile("attempt_2", MusicFileType.Beat);
        Call("OpenEmoRapUploadPicker");
        Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
        Assert.IsTrue((bool)Call("SubmitEmoRapFile", corrected.id));
        Assert.IsTrue(state.beatCompleted);
        Assert.AreEqual(1, state.revisions.Count);
        Assert.AreEqual(corrected.id, state.beatFileId);
        Set("uiLanguageIndex", 0);
        var chat = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
            .Select(l => (string)l.GetType().GetField("text").GetValue(l)).ToArray();
        Assert.IsTrue(chat.Any(line => line.Contains("attempt_1.wav")));
        Assert.Contains(EmoBoyDialogue.RevisionOptions(reason)[choice].chinese, chat);
        Assert.Contains(EmoBoyDialogue.RevisionResponse(reason).Last().chinese, chat);
    }

    [Test]
    public void UnacceptedTaskDoesNotClaimFreeProduction()
    {
        var state = Ready();
        Set("emoBoyRequest", state);
        AddUploadFile("free", MusicFileType.Beat);
        Call("OpenEmoRapUploadPicker");
        Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
        Assert.IsFalse((bool)Call("SubmitEmoRapFile", "free"));
        Assert.IsFalse(state.beatCompleted);
    }

    [Test]
    public void AcceptingStaysInChatAndPreservesTheCurrentBeatDraft()
    {
        var state = Ready();
        Set("emoBoyRequest", state);
        Set("phoneOpen", true);
        Set("phoneAppPage", 4);
        Set("selectedPublisher", 11);
        Set("currentBeatMusicFileId", "existing_draft");
        Set("beatWorkspaceNeedsFreshStart", false);
        var stage = Get<object>("stage");
        Call("AcceptEmoRapBeatTask");
        Assert.IsTrue(state.accepted);
        Assert.IsFalse(state.beatCompleted);
        Assert.IsTrue(Get<bool>("phoneOpen"));
        Assert.AreEqual(4, Get<int>("phoneAppPage"));
        Assert.AreEqual(11, Get<int>("selectedPublisher"));
        Assert.AreEqual(stage, Get<object>("stage"));
        Assert.AreEqual("existing_draft", Get<string>("currentBeatMusicFileId"));
        Assert.IsFalse(Get<bool>("beatWorkspaceNeedsFreshStart"));
        Assert.IsFalse(Get<bool>("emoRapUploadOpen"), "Accept first, then let the player open upload");
    }

    [Test]
    public void UploadPickerListsAllNonVocalCategoriesAndOmitsInvalidRecords()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        foreach (MusicFileType type in Enum.GetValues(typeof(MusicFileType)))
            AddUploadFile(type.ToString(), type);
        var library = Get<List<MusicFileData>>("firstChapterMusicLibrary");
        library.Add(null);
        library.Add(new MusicFileData { id = "no_name", type = MusicFileType.Beat });
        library.Add(new MusicFileData { displayName = "no_id.wav", type = MusicFileType.Beat });
        library.Add(new MusicFileData { id = "invalid_type", displayName = "bad.wav", type = (MusicFileType)99 });
        Call("OpenEmoRapUploadPicker");
        Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
        var files = (List<MusicFileData>)Call("EmoRapUploadFiles");
        CollectionAssert.AreEquivalent(new[] { MusicFileType.Beat, MusicFileType.Melody,
            MusicFileType.SFX, MusicFileType.Sample, MusicFileType.FullMix }, files.Select(f => f.type));
    }

    [TestCase("missing")]
    [TestCase("audio_missing")]
    [TestCase("changed_to_vocal")]
    public void InvalidOrStaleUploadCannotCompleteTheRequest(string reason)
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var file = AddUploadFile("selection", MusicFileType.Beat, reason != "audio_missing");
        Call("OpenEmoRapUploadPicker");
        if (reason == "missing") Get<List<MusicFileData>>("firstChapterMusicLibrary").Remove(file);
        if (reason == "changed_to_vocal") file.type = MusicFileType.Vocal;
        Assert.IsFalse((bool)Call("SubmitEmoRapFile", file.id));
        Assert.IsFalse(state.beatCompleted);
        Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
        Assert.IsNotEmpty(Get<string>("emoRapUploadError"));
        Call("CloseEmoRapUploadPicker");
        Assert.IsTrue(state.accepted);
    }

    [Test]
    public void AcceptedAndUploadedRequestsSurviveReloadWithoutResubmission()
    {
        Set("emoBoyRequest", Ready());
        Call("AcceptEmoRapBeatTask");
        var save = Call("BuildCareerSaveData");
        Call("ApplyCareerSaveData", JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType()));
        var state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.accepted && !state.beatCompleted);
        Call("OpenEmoRapUploadPicker");
        Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
        var file = AddUploadFile("my_sample", MusicFileType.Sample);
        Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id));
        save = Call("BuildCareerSaveData");
        Call("ApplyCareerSaveData", JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType()));
        state = Get<EmoBoyRequestState>("emoBoyRequest");
        Assert.IsTrue(state.beatCompleted);
        Assert.AreEqual("my_sample.wav", state.submittedFileName);
        Get<List<MusicFileData>>("firstChapterMusicLibrary").Clear();
        var chat = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
            .Select(l => (string)l.GetType().GetField("text").GetValue(l));
        Assert.IsTrue(chat.Any(line => line.Contains("my_sample.wav")),
            "Removing a library file must not erase the sent attachment's name");
        Call("OpenEmoRapUploadPicker");
        Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
        Assert.IsFalse((bool)Call("SubmitEmoRapFile", file.id));
    }

    [Test]
    public void SavingAndNamingABeatDoesNotAutomaticallySubmitIt()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var file = AddUploadFile("draft", MusicFileType.Beat);
        Call("BeginMusicFileNaming", file, 1);
        var window = ScriptableObject.CreateInstance<EmoBoyChatScrollTestWindow>();
        var committed = false;
        window.draw = () =>
        {
            if (committed || Event.current.type != EventType.Layout) return;
            Call("CommitMusicFileName", true);
            committed = true;
        };
        try
        {
            window.ShowUtility();
            window.SendEvent(new Event { type = EventType.Layout });
            Assert.IsTrue(committed);
            Assert.IsFalse(state.beatCompleted);
            Assert.IsEmpty(state.beatFileId);
            Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id));
        }
        finally { window.Close(); }
    }

    private EmoBoyChatScrollTestWindow OpenUploadTestWindow()
    {
        Set("smallStyle", new GUIStyle { fontSize = 13 });
        Set("phoneNavStyle", new GUIStyle { fontSize = 11 });
        Set("phoneContactNameStyle", new GUIStyle { fontSize = 14 });
        Set("phoneButtonLabelStyle", new GUIStyle { fontSize = 13,
            alignment = TextAnchor.MiddleCenter });
        Set("whiteTexture", Texture2D.whiteTexture);
        Set("emoBoyNextRevealAt", float.PositiveInfinity);
        var window = ScriptableObject.CreateInstance<EmoBoyChatScrollTestWindow>();
        window.position = new Rect(100f, 100f, 390f, 450f);
        // Use the actual phone's 330 px content width.
        window.draw = () => Call("DrawEmoBoyInteractiveChat",
            new Rect(0f, -187f, 390f, 710f), 30f, 330f);
        window.ShowUtility();
        window.position = new Rect(100f, 100f, 390f, 450f);
        window.SendEvent(new Event { type = EventType.Layout });
        window.SendEvent(new Event { type = EventType.Repaint });
        return window;
    }

    private static void ClickUploadWindow(EmoBoyChatScrollTestWindow window, float x, float y)
    {
        window.SendEvent(new Event { type = EventType.MouseDown,
            mousePosition = new Vector2(x, y), button = 0 });
        window.SendEvent(new Event { type = EventType.MouseUp,
            mousePosition = new Vector2(x, y), button = 0 });
        window.SendEvent(new Event { type = EventType.Layout });
        window.SendEvent(new Event { type = EventType.Repaint });
    }

    [TestCase(0)]
    [TestCase(1)]
    public void ActualButtonsAcceptThenChooseCancelAndExplicitlyUpload(int language)
    {
        var state = Ready();
        Set("emoBoyRequest", state);
        Set("uiLanguageIndex", language);
        Set("phoneOpen", true);
        AddUploadFile("hidden_vocal", MusicFileType.Vocal);
        var file = AddUploadFile("my_guitar_sample", MusicFileType.Sample);
        var stage = Get<object>("stage");
        var window = OpenUploadTestWindow();
        try
        {
            ClickUploadWindow(window, 195f, 399f); // Accept.
            Assert.IsTrue(state.accepted);
            Assert.IsTrue(Get<bool>("phoneOpen"));
            Assert.AreEqual(stage, Get<object>("stage"));
            Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
            ClickUploadWindow(window, 195f, 399f); // Upload picker.
            Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
            ClickUploadWindow(window, 270f, 399f); // No selection: disabled.
            Assert.IsFalse(state.beatCompleted);
            ClickUploadWindow(window, 120f, 90f); // First eligible file, not the vocal.
            Assert.AreEqual(file.id, Get<string>("emoRapUploadFileId"));
            ClickUploadWindow(window, 100f, 399f); // Cancel.
            Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
            Assert.IsFalse(state.beatCompleted);
            Assert.IsTrue(state.accepted);
            ClickUploadWindow(window, 195f, 399f); // Reopen.
            Assert.IsEmpty(Get<string>("emoRapUploadFileId"));
            ClickUploadWindow(window, 120f, 90f);
            ClickUploadWindow(window, 270f, 399f); // Explicit confirmation.
            Assert.IsTrue(state.beatCompleted);
            Assert.AreEqual(file.id, state.beatFileId);
            Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
            Assert.IsTrue(Get<bool>("phoneOpen"));
            Assert.AreEqual(stage, Get<object>("stage"));
        }
        finally { window.Close(); }
    }

    [TestCase(EmoRapRevisionReason.Emotion, 0)]
    [TestCase(EmoRapRevisionReason.Guitar, 0)]
    [TestCase(EmoRapRevisionReason.Bass, 0)]
    [TestCase(EmoRapRevisionReason.Emotion, 1)]
    [TestCase(EmoRapRevisionReason.Guitar, 1)]
    [TestCase(EmoRapRevisionReason.Bass, 1)]
    public void ActualRevisionButtonsReplyThenReopenUploadInBothLanguages(EmoRapRevisionReason reason, int language)
    {
        var state = Ready();
        state.Accept();
        state.RequestRevision("old", "old.wav", new EmoRapBeatReview {
            emotion = reason != EmoRapRevisionReason.Emotion,
            guitar = reason != EmoRapRevisionReason.Guitar,
            bass = reason != EmoRapRevisionReason.Bass });
        state.ActiveRevision.revealCount = state.ActiveRevision.CurrentLines().Length;
        Set("emoBoyRequest", state);
        Set("uiLanguageIndex", language);
        Set("phoneScroll", new Vector2(0, 99999));
        var corrected = AddUploadFile("fixed", MusicFileType.Beat);
        var window = OpenUploadTestWindow();
        try
        {
            ClickUploadWindow(window, 195f, 405f); // Third character reply.
            Assert.AreEqual(2, state.ActiveRevision.choice);
            Assert.IsFalse(state.CanUpload);
            state.ActiveRevision.responseRevealCount = state.ActiveRevision.CurrentLines().Length;
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            ClickUploadWindow(window, 195f, 399f); // Upload revision.
            Assert.IsTrue(Get<bool>("emoRapUploadOpen"));
            ClickUploadWindow(window, 120f, 90f);
            ClickUploadWindow(window, 270f, 399f);
            Assert.IsTrue(state.beatCompleted);
            Assert.AreEqual(corrected.id, state.beatFileId);
        }
        finally { window.Close(); }
    }

    [Test]
    public void RepeatedBadUploadsKeepHistoryWithoutCompletingOrOfferingVocal()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var file = AddUploadFile("same_wrong_beat", MusicFileType.Beat);
        file.emoRapTraits = new EmoRapBeatTraits();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.IsTrue((bool)Call("SubmitEmoRapFile", file.id));
            FinishRevisionReveal();
            Call("SelectEmoBoyReply", attempt);
            FinishRevisionReveal();
        }
        Assert.AreEqual(3, state.revisions.Count);
        Assert.IsTrue(state.CanUpload);
        Assert.IsFalse(state.beatCompleted || state.vocalOffered || state.vocalReceived);
        Assert.IsEmpty(state.beatFileId);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, state.revisions.Select(r => r.choice));
    }

    [Test]
    public void EmptyUploadPickerCanCancelButCannotSubmit()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        AddUploadFile("only_vocals", MusicFileType.Vocal);
        Call("OpenEmoRapUploadPicker");
        var window = OpenUploadTestWindow();
        try
        {
            Assert.IsEmpty((List<MusicFileData>)Call("EmoRapUploadFiles"));
            ClickUploadWindow(window, 270f, 399f);
            Assert.IsFalse(state.beatCompleted);
            ClickUploadWindow(window, 100f, 399f);
            Assert.IsFalse(Get<bool>("emoRapUploadOpen"));
            Assert.IsTrue(state.accepted);
        }
        finally { window.Close(); }
    }

    [Test]
    public void ReadContactKeepsOtherUnreadNotifications()
    {
        Call("UnlockEmoBoyAfterStream");
        Set("anonymousContactUnread", true);
        Call("MarkEmoBoyContactRead");
        Assert.IsFalse(Get<EmoBoyRequestState>("emoBoyRequest").unread);
        Assert.IsTrue(Get<bool>("taskUnread"));
        Assert.AreEqual(10, Call("PendingPhoneMessageContact"),
            "The editor-only Challenge invite retains its existing priority");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void EachVocalBranchReceivesOneFileAndDoesNotReplayAfterReload(int choice)
    {
        var state = Ready();
        state.Accept();
        state.CompleteBeat("beat");
        state.vocalOffered = true;
        state.completionRevealCount = EmoBoyDialogue.Completion(true).Length;
        state.vocalChoice = choice;
        state.vocalRevealCount = EmoBoyDialogue.Response(5, choice).Length;
        // Simulate a library already saved before a career checkpoint. This
        // exercises idempotent recovery without writing to the player's disk.
        Set("firstChapterMusicLibraryLoaded", true);
        var library = Get<List<MusicFileData>>("firstChapterMusicLibrary");
        library.Add(new MusicFileData { id = EmoBoyDialogue.VocalFileId,
            displayName = EmoBoyDialogue.VocalFileName, type = MusicFileType.Vocal });
        Set("emoBoyRequest", state);
        Call("ReceiveEmoBoyVocal");
        Assert.IsTrue(state.vocalReceived);
        state = JsonUtility.FromJson<EmoBoyRequestState>(JsonUtility.ToJson(state));
        state.Normalize(true);
        Set("emoBoyRequest", state);
        Call("ReceiveEmoBoyVocal");
        Assert.AreEqual(1, library.Count(f => f.id == EmoBoyDialogue.VocalFileId));
        Assert.IsTrue(state.beatCompleted);
    }

    [Test]
    public void LegacyCompletedSaveKeepsVocalCheckpointAfterLongerAcceptanceDialogue()
    {
        var state = Ready();
        state.Accept();
        state.CompleteBeat("already_delivered");
        state.vocalOffered = true;
        state.completionRevealCount = 5; // Previous acceptance length.
        state.vocalChoice = 1;
        state.vocalRevealCount = EmoBoyDialogue.Response(5, 1).Length;
        state.vocalReceived = true;
        state.revisions = null; // Field absent from old saves.
        state.Normalize(true);
        Assert.IsTrue(state.beatCompleted && state.vocalReceived);
        Assert.AreEqual(EmoBoyDialogue.Completion(true).Length, state.completionRevealCount);
        Assert.IsEmpty(state.revisions);
        Assert.IsFalse(state.CanUpload);
    }

    [Test]
    public void NoVocalAssetUsesTheShortAuthoredEnding()
    {
        var lines = EmoBoyDialogue.Completion(false);
        CollectionAssert.AreEqual(new[] { "holy shit.", "yeah yeah yeah.", "that's it." },
            lines.Select(l => l.english));
        Assert.IsFalse(lines.Any(l => l.english.Contains("wav")));
    }

    [Test]
    public void AuthoredVocalLoadsAtTheStoryPathAndStartsWithoutALongSilentLeadIn()
    {
        var clip = Resources.Load<AudioClip>(EmoBoyDialogue.VocalResourcePath);
        Assert.NotNull(clip, "The accepted EmoBoy request must offer the authored recording.");
        Assert.AreEqual(44100, clip.frequency);
        Assert.That(clip.length, Is.InRange(40f, 41.5f));

        var frames = Mathf.Min(clip.samples, clip.frequency);
        var samples = new float[frames * clip.channels];
        Assert.IsTrue(clip.GetData(samples, 0));
        Assert.IsTrue(samples.Any(sample => Mathf.Abs(sample) > .002f),
            "The first second must contain the vocal instead of the removed lead-in.");
    }

    [Test]
    public void AuthoredVocalIsOfferedAfterAnAcceptedBeatUpload()
    {
        var state = Ready();
        state.Accept();
        Set("emoBoyRequest", state);
        var beat = AddUploadFile("accepted_emo_beat", MusicFileType.Beat);

        Assert.IsTrue((bool)Call("SubmitEmoRapFile", beat.id));
        Assert.IsTrue(state.beatCompleted);
        Assert.IsTrue(state.vocalOffered);
        Assert.IsTrue(EmoBoyDialogue.Completion(true)
            .Any(line => line.english == EmoBoyDialogue.VocalFileName));
    }

    [Test]
    public void AllDialogueIsBilingualAndJokesKeepPlayerLinesAndPauses()
    {
        var lines = new List<EmoBoyDialogue.Line>(EmoBoyDialogue.Opening());
        for (var step = 0; step <= 5; step++)
        {
            lines.AddRange(EmoBoyDialogue.Options(step));
            for (var choice = 0; choice < 3; choice++) lines.AddRange(EmoBoyDialogue.Response(step, choice));
        }
        lines.AddRange(EmoBoyDialogue.Completion(true));
        foreach (var reason in new[] { EmoRapRevisionReason.Emotion, EmoRapRevisionReason.Guitar, EmoRapRevisionReason.Bass })
        {
            lines.AddRange(EmoBoyDialogue.Revision(reason));
            lines.AddRange(EmoBoyDialogue.RevisionOptions(reason));
            lines.AddRange(EmoBoyDialogue.RevisionResponse(reason));
        }
        Assert.IsTrue(lines.All(l => !string.IsNullOrWhiteSpace(l.chinese) && !string.IsNullOrWhiteSpace(l.english)));
        Assert.IsTrue(EmoBoyDialogue.Response(2, 1).Any(l => l.mine && l.english == "can you?"));
        Assert.Greater(EmoBoyDialogue.Response(3, 2)[0].delay, 1f);
        Assert.Greater(EmoBoyDialogue.Response(5, 2)[1].delay, 1f);
        Assert.Greater(EmoBoyDialogue.Response(5, 2)[3].delay, 1f);
    }

    [Test]
    public void LanguageSwitchRebuildsSavedTranscriptInEitherLanguage()
    {
        Set("emoBoyRequest", Ready(242));
        Set("uiLanguageIndex", 0);
        var cn = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
            .Select(l => (string)l.GetType().GetField("text").GetValue(l)).ToArray();
        Set("uiLanguageIndex", 1);
        var en = ((IEnumerable)Call("BuildEmoBoyConversation")).Cast<object>()
            .Select(l => (string)l.GetType().GetField("text").GetValue(l)).ToArray();
        Assert.Contains("上次那首做完以后就一直在听这些。", cn);
        Assert.Contains("after that song we did, i just kept listening to this kinda stuff.", en);
        Assert.Contains("不是给她做的。", cn);
        Assert.Contains("it's not for her.", en);
        Assert.Contains("你们接受点歌吗？", cn);
        Assert.Contains("YOU GUYS TAKE REQUESTS?", en);
        Assert.AreEqual(cn.Length, en.Length);
    }
}

// Exercise the real IMGUI scroll view without activating the game, loading a
// player save, or requiring input in the user's current game session.
public sealed class EmoBoyChatScrollTestWindow : EditorWindow
{
    public Action draw;
    private void OnGUI() => draw?.Invoke();
}
