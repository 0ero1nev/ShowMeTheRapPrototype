using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ProducerFeatChatPersistenceTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Producer FEAT chat persistence test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void PendingFeatOfferUnlocksProducerWhenSeenBitWasLost()
    {
        Set("careerEventPending", true);
        Set("careerEventIndex", 3);
        var seen = Get<bool[]>("careerEventSeen");
        seen[3] = false;

        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 6),
            "The pending FEAT notification and its contact must never disagree.");
    }

    [Test]
    public void FeatRevealProgressSurvivesSaveRoundTrip()
    {
        Set("producerFeatDialogueStep", 1);
        Get<int[]>("producerFeatDialogueChoices")[0] = 0;
        Set("producerFeatOpeningRevealCount", 2);
        Set("producerFeatResponseRevealCount", 4);

        var save = Call("BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save),
            save.GetType());
        Set("producerFeatOpeningRevealCount", 0);
        Set("producerFeatResponseRevealCount", 0);
        Call("ApplyCareerSaveData", restored);

        Assert.AreEqual(2, Get<int>("producerFeatOpeningRevealCount"));
        Assert.AreEqual(4, Get<int>("producerFeatResponseRevealCount"));
    }

    [Test]
    public void PendingFeatSaveRepairsLostSeenAndUnreadFlags()
    {
        Set("careerEventPending", true);
        Set("careerEventIndex", 3);
        Get<bool[]>("careerEventSeen")[3] = false;
        Set("producerContactUnread", false);
        Set("taskUnread", false);
        Set("contactsUnread", false);

        var save = Call("BuildCareerSaveData", false);
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save),
            save.GetType());
        Call("ApplyCareerSaveData", restored);

        Assert.IsTrue(Get<bool[]>("careerEventSeen")[3]);
        Assert.IsTrue(Get<bool>("producerContactUnread"));
        Assert.IsTrue(Get<bool>("taskUnread"));
        Assert.IsTrue(Get<bool>("contactsUnread"));
    }

    [Test]
    public void FeatConversationIncludesSamplerLessonAndAuthoredEnding()
    {
        Set("producerFeatOpeningRevealCount", 2);
        Set("producerFeatDialogueStep", 2);
        var choices = Get<int[]>("producerFeatDialogueChoices");
        choices[0] = 0;
        choices[1] = 2;
        Set("producerFeatResponseRevealCount", int.MaxValue);

        var conversation = (IEnumerable)Call("BuildProducerFeatConversation");
        var text = new List<string>();
        foreach (var line in conversation)
            text.Add((string)line.GetType().GetField("text",
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic).GetValue(line));

        CollectionAssert.Contains(text, "不过你那首还是太规矩了。");
        CollectionAssert.Contains(text, "枪声、狗叫、警笛。\n甚至楼上掉了把椅子。");
        CollectionAssert.Contains(text, "音效器也给你了。");
        CollectionAssert.Contains(text, "三秒呢？");
        CollectionAssert.Contains(text, "我开始后悔了。");
        CollectionAssert.Contains(text, "交来的歌必须用 Basement Chrome。");
        CollectionAssert.Contains(text,
            "歌词、录音、音效都随你。把做好的版本发回来。");
    }

    [Test]
    public void FeatAcceptanceUnlocksSamplerAndPersistsIt()
    {
        Set("careerEventIndex", 3);
        Set("sfxSamplerUnlocked", false);
        Call("ResolveCareerEvent", true);

        Assert.IsTrue(Get<bool>("sfxSamplerUnlocked"));
        var save = Call("BuildCareerSaveData", false);
        Set("sfxSamplerUnlocked", false);
        Call("ApplyCareerSaveData", save);
        Assert.IsTrue(Get<bool>("sfxSamplerUnlocked"));
    }

    [Test]
    public void CompletedFeatKeepsProducerContactAndAddsSettlementFeedback()
    {
        Set("producerFeatStoryComplete", true);
        Set("producerCollabActive", false);
        Set("producerCollabReleased", false);
        Set("producerContactAccepted", false);
        Set("producerFeatOpeningRevealCount", 2);
        Set("producerFeatDialogueStep", 2);
        var choices = Get<int[]>("producerFeatDialogueChoices");
        choices[0] = 0;
        choices[1] = 0;
        Set("producerFeatResponseRevealCount", int.MaxValue);
        Get<bool[]>("careerEventSeen")[3] = false;
        Get<bool[]>("completedTasks")[0] = true;
        Get<bool[]>("completedTasks")[1] = true;

        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 6));
        Assert.IsTrue((bool)Call("PhoneContactShouldOpenAtBottom", 6,
            false));

        var conversation = (IEnumerable)Call(
            "BuildProducerFeatConversation");
        var text = new List<string>();
        foreach (var line in conversation)
            text.Add((string)line.GetType().GetField("text",
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic).GetValue(line));

        CollectionAssert.Contains(text, "成品发你了。");
        Assert.IsTrue(text.Exists(line => line.Contains("合作费已经转了")));
    }

    [Test]
    public void ReturningFromFeatResultAnnouncesProducerFollowUp()
    {
        Set("producerContactUnread", false);

        Call("CompleteProducerFeatCareerCheckpoint", true);

        Assert.IsTrue(Get<bool>("producerFeatStoryComplete"));
        Assert.IsTrue(Get<bool>("producerContactUnread"));
        Assert.IsTrue(Get<bool>("phoneMessagePopupActive"));
        Assert.AreEqual(6, Get<int>("phoneMessagePopupContact"));
    }

    [TestCase(0, "任务奖励 // ¥120")]
    [TestCase(1, "TASK REWARD // ¥120")]
    public void DeliveredStatusShowsTheExactCashReward(int language,
        string expected)
    {
        Set("uiLanguageIndex", language);

        Assert.That((string)Call("ProducerFeatDeliveredStatusText"),
            Does.Contain(expected));
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
