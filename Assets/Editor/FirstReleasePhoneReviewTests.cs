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
    public void DreamConversationIsSeparatedFromEarlierBossMessages()
    {
        var history = (IList)Call("BuildBossDreamConversation");
        object dreamOpening = null;
        foreach (var line in history)
        {
            var text = (string)line.GetType().GetField("text")
                .GetValue(line);
            if (!text.Contains("居然真有人听。")) continue;
            dreamOpening = line;
            break;
        }

        Assert.IsNotNull(dreamOpening);
        Assert.IsTrue((bool)dreamOpening.GetType()
            .GetField("startsNewConversation").GetValue(dreamOpening),
            "The second boss exchange needs a visible conversation divider.");
    }

    [Test]
    public void ContractRewardPaysAfterChatAndOnlyOnce()
    {
        Set("cash", 37);
        Set("firstReleasePhoneReviewChoice", 1);
        Set("firstReleasePhoneReviewOpeningRevealCount", 4);
        Set("firstReleasePhoneReviewResponseRevealCount", 1);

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
    public void DirectionMissPaysNothingAndDoesNotClaimMoney()
    {
        Set("cash", 37);
        Set("firstReleaseVerdictTier",
            ChapterOnePresentationPolicy.FirstReleaseDirectionMissed);
        Set("firstReleaseTaskReward", 0);
        Set("firstReleasePhoneReviewChoice", 0);
        Set("firstReleasePhoneReviewOpeningRevealCount", 4);
        Set("firstReleasePhoneReviewResponseRevealCount", 1);

        Assert.IsTrue((bool)Call("FirstReleasePhoneReviewComplete"));
        Call("CompleteFirstReleasePhoneReview");

        Assert.AreEqual(37, Get("cash"));
        StringAssert.Contains("无任务奖励", Get("status").ToString());
    }

    [Test]
    public void DirectionMissChecklistExplainsTheFailedGateAndTargetStyle()
    {
        Set("uiLanguageIndex", 0);
        Set("firstReleaseVerdictTier",
            ChapterOnePresentationPolicy.FirstReleaseDirectionMissed);
        Set("firstReleaseDirectionScore", 47);
        Set("firstReleaseSubmittedBpm", 92f);
        Set("firstReleaseJazzStyleScore", 90f);
        Set("firstReleaseBoomBapStyleScore", 78f);
        Set("firstReleaseOldSchoolStyleScore", 77f);

        var lines = (string[])Call("FirstReleasePhoneRequirementLines");

        Assert.AreEqual(5, lines.Length);
        StringAssert.StartsWith("✓", lines[0]);
        StringAssert.StartsWith("×", lines[1]);
        StringAssert.Contains("47/100", lines[1]);
        StringAssert.Contains("通过需 60", lines[1]);
        StringAssert.Contains("最终综合得分", lines[1]);
        StringAssert.StartsWith("✓", lines[2]);
        StringAssert.Contains("JAZZ PIANO", lines[2]);
        StringAssert.StartsWith("✓", lines[3]);
        StringAssert.Contains("BOOM BAP", lines[3]);
        StringAssert.StartsWith("✓", lines[4]);
        StringAssert.Contains("92 BPM", lines[4]);
    }

    [Test]
    public void CompletedDirectionChecklistMarksTheGateAsPassed()
    {
        Set("uiLanguageIndex", 1);
        Set("firstReleaseDirectionScore", 72);
        Set("firstReleaseSubmittedBpm", 104f);
        Set("firstReleaseJazzStyleScore", 35f);
        Set("firstReleaseBoomBapStyleScore", 72f);
        Set("firstReleaseOldSchoolStyleScore", 74f);

        var lines = (string[])Call("FirstReleasePhoneRequirementLines");

        StringAssert.StartsWith("✓", lines[1]);
        StringAssert.Contains("72/100", lines[1]);
        StringAssert.StartsWith("×", lines[2]);
        StringAssert.StartsWith("✓", lines[3]);
        StringAssert.StartsWith("×", lines[4]);
        StringAssert.Contains("NEED 85–100", lines[4]);
    }

    [Test]
    public void ReviewResponseDoesNotRepeatRewardOrMachineInstructions()
    {
        Set("firstReleasePhoneReviewChoice", 0);

        var response = (IList)Call("FirstReleasePhoneReviewResponse");

        Assert.AreEqual(1, response.Count);
        var text = (string)response[0].GetType().GetField("text")
            .GetValue(response[0]);
        StringAssert.DoesNotContain("新机器", text);
        StringAssert.DoesNotContain("奖励已经", text);
    }

    [Test]
    public void LeavingReleaseStartsOriginalSamplerProcessBeforePhoneReward()
    {
        Set("firstReleasePhoneRewardClaimed", false);

        Call("ContinueAfterReleaseResult", true);

        Assert.IsTrue((bool)Get("firstReleaseKitEventActive"));
        Assert.IsTrue((bool)Get("firstReleaseVerdictComplete"),
            "The phone replaces only the old verdict; sampler phases remain.");
        Assert.AreEqual(0, Get("firstReleaseKitEventPhase"));
        Assert.IsFalse((bool)Get("sampleSoundMachineUnlocked"));
    }

    [Test]
    public void PendingSamplerDiscoveryResumesWithoutRepeatingVerdict()
    {
        Set("firstReleaseKitEventPending", true);

        Assert.IsTrue((bool)Call("TryBeginFirstReleaseKitEvent"));

        Assert.IsTrue((bool)Get("firstReleaseKitEventActive"));
        Assert.IsTrue((bool)Get("firstReleaseVerdictComplete"));
        Assert.AreEqual(0, Get("firstReleaseKitEventPhase"));
        Assert.IsFalse((bool)Get("firstReleaseKitEventPending"));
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
