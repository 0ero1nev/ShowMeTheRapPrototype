using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class HeartbreakMissionReviewTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("heartbreak mission review test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [TestCase(HeartbreakReviewTier.Heartbroken, 400)]
    [TestCase(HeartbreakReviewTier.Okay, 200)]
    [TestCase(HeartbreakReviewTier.TooHappy, 0)]
    [TestCase(HeartbreakReviewTier.Weird, 0)]
    public void CompletedReviewPaysItsRewardExactlyOnce(
        HeartbreakReviewTier tier, int reward)
    {
        Set("heartbreakReviewTier", (int)tier);
        Set("heartbreakReviewChoice", 0);
        Set("heartbreakReviewOpeningRevealCount", int.MaxValue);
        Set("heartbreakReviewResponseRevealCount", int.MaxValue);
        Set("cash", 50);

        Call("CompleteHeartbreakReviewReward");
        Call("CompleteHeartbreakReviewReward");

        Assert.AreEqual(50 + reward, Get<int>("cash"));
        Assert.AreEqual(reward, Get<int>("heartbreakReviewRewardPaid"));
        Assert.IsTrue(Get<bool>("heartbreakReviewRewardClaimed"));
    }

    [Test]
    public void RewardWaitsUntilTheListenerConversationIsFinished()
    {
        Set("heartbreakReviewTier", (int)HeartbreakReviewTier.Heartbroken);
        Set("heartbreakReviewChoice", -1);
        Set("heartbreakReviewOpeningRevealCount", int.MaxValue);
        Set("cash", 50);

        Call("CompleteHeartbreakReviewReward");

        Assert.AreEqual(50, Get<int>("cash"));
        Assert.IsFalse(Get<bool>("heartbreakReviewRewardClaimed"));
    }

    private T Get<T>(string field) =>
        (T)typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);

    private void Set(string field, object value) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private).SetValue(demo, value);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
