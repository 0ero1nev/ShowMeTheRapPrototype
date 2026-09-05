using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class FirstReleasePhoneReviewTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("first release phone review test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstReleaseVerdictTier",
            ChapterOnePresentationPolicy.FirstReleaseCompleted);
        Set("firstReleaseTaskReward", 200);
        Set("firstReleasePhoneReviewAvailable", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void PlayerReplyDoesNotAppearUntilOpeningMessagesFinish()
    {
        Set("firstReleasePhoneReviewOpeningRevealCount", 3);
        Assert.IsFalse((bool)Call("FirstReleasePhoneReviewOptionsVisible"));

        Set("firstReleasePhoneReviewOpeningRevealCount", 4);
        Assert.IsTrue((bool)Call("FirstReleasePhoneReviewOptionsVisible"));
        var options = (IList)Call("FirstReleasePhoneReviewOptions");
        Assert.AreEqual(3, options.Count);
    }

    [Test]
    public void ReviewAppendsToExistingBossThread()
    {
        Set("stillAliveDialogueStep", 3);
        Set("stillAliveDialogueRevealCount", int.MaxValue);
        var original = (IList)Call("BuildStillAliveConversation");
        Set("firstReleasePhoneReviewOpeningRevealCount", 1);

        var history = (IList)Call("BuildFirstReleasePhoneReviewConversation");

        Assert.AreEqual(original.Count + 1, history.Count);
        var firstReview = history[original.Count];
        Assert.IsTrue((bool)firstReview.GetType()
            .GetField("startsNewConversation").GetValue(firstReview));
    }

    [Test]
    public void ContractRewardPaysAfterChatAndOnlyOnce()
    {
        Set("cash", 37);
        Set("firstReleasePhoneReviewChoice", 1);
        Set("firstReleasePhoneReviewOpeningRevealCount", 4);
        Set("firstReleasePhoneReviewResponseRevealCount", 2);

        Assert.IsTrue((bool)Call("FirstReleasePhoneReviewComplete"));
        Call("CompleteFirstReleasePhoneReview");

        Assert.AreEqual(237, Get("cash"));
        Assert.IsTrue((bool)Get("firstReleasePhoneRewardClaimed"));
        Assert.IsFalse((bool)Get("sampleSoundMachineUnlocked"),
            "Paying the task reward must not replace the sampler unlock scene.");
        Assert.IsFalse((bool)Get("djMikeContactUnlocked"),
            "The next contact still follows the sampler unlock scene.");

        Call("CompleteFirstReleasePhoneReview");
        Assert.AreEqual(237, Get("cash"),
            "Reloads and repeated IMGUI passes must not pay the job twice.");
    }

    [Test]
    public void ContinueStartsOriginalSamplerProcessWithoutRepeatingVerdict()
    {
        Set("firstReleasePhoneRewardClaimed", true);

        Call("BeginFirstReleaseSamplerUnlockProcess");

        Assert.IsTrue((bool)Get("firstReleaseKitEventActive"));
        Assert.IsTrue((bool)Get("firstReleaseVerdictComplete"),
            "The phone replaces only the old verdict; sampler phases remain.");
        Assert.AreEqual(0, Get("firstReleaseKitEventPhase"));
        Assert.IsFalse((bool)Get("sampleSoundMachineUnlocked"));
    }

    private void Set(string field, object value) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);

    private object Get(string field) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
