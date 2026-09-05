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

        var save = Call("BuildCareerSaveData");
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

        var save = Call("BuildCareerSaveData");
        var restored = JsonUtility.FromJson(JsonUtility.ToJson(save),
            save.GetType());
        Call("ApplyCareerSaveData", restored);

        Assert.IsTrue(Get<bool[]>("careerEventSeen")[3]);
        Assert.IsTrue(Get<bool>("producerContactUnread"));
        Assert.IsTrue(Get<bool>("taskUnread"));
        Assert.IsTrue(Get<bool>("contactsUnread"));
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
