using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class DreamMissionReviewTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("dream mission review test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("uiLanguageIndex", 0);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void TrapMasterGetsExactDreamCompletionDialogue()
    {
        Set("dreamTrapRequirementMet", true);
        var lines = (IList)Call("DreamReviewLines");
        var expectedText = new[]
        {
            "听了。", "怎么样？", "这次像那么回事。", "评价这么高？", "别得寸进尺。"
        };
        var expectedMine = new[] { false, true, false, true, false };

        Assert.AreEqual(expectedText.Length, lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            Assert.AreEqual(expectedText[index],
                line.GetType().GetField("text").GetValue(line));
            Assert.AreEqual(expectedMine[index],
                line.GetType().GetField("mine").GetValue(line));
        }
    }

    [Test]
    public void DreamRequirementUsesSubmittedMastersTrapDna()
    {
        var master = new MusicFileData();
        master.musicDNA.Set("trap", 75f);

        Call("PrepareDreamReview", master);

        Assert.IsTrue(Get<bool>("dreamTrapRequirementMet"));
        Assert.AreEqual(75f, Get<float>("dreamTrapStyleScore"));
        Assert.IsTrue(Get<bool>("dreamReviewAvailable"));
        Assert.IsTrue(Get<bool>("dreamReviewUnread"));
    }

    [Test]
    public void DreamChecklistShowsActualTrapValueAndFailureReason()
    {
        Set("dreamTrapStyleScore", 42f);
        Set("dreamTrapRequirementMet", false);

        var lines = (string[])Call("DreamRequirementLines");

        Assert.AreEqual(2, lines.Length);
        StringAssert.StartsWith("✓", lines[0]);
        StringAssert.StartsWith("×", lines[1]);
        StringAssert.Contains("42/100", lines[1]);
        StringAssert.Contains("要求 ≥ 60", lines[1]);
    }

    [Test]
    public void DreamRewardPaysThreeHundredDollarsOnlyOnce()
    {
        Set("dreamReviewAvailable", true);
        Set("dreamTrapRequirementMet", true);
        Set("dreamReviewRevealCount", 5);
        Set("cash", 40);

        Call("CompleteDreamReward");
        Call("CompleteDreamReward");

        Assert.AreEqual(340, Get<int>("cash"));
        Assert.AreEqual(300, Get<int>("dreamRewardPaid"));
        Assert.IsTrue(Get<bool>("dreamRewardClaimed"));
    }

    [Test]
    public void MissingTrapStyleCompletesWithoutContractReward()
    {
        Set("dreamReviewAvailable", true);
        Set("dreamTrapRequirementMet", false);
        Set("dreamReviewRevealCount", 5);
        Set("cash", 40);

        Call("CompleteDreamReward");

        Assert.AreEqual(40, Get<int>("cash"));
        Assert.AreEqual(0, Get<int>("dreamRewardPaid"));
        Assert.IsTrue(Get<bool>("dreamRewardClaimed"));
    }

    [Test]
    public void CompletedDreamReviewTakesPriorityOverFirstReleaseHistory()
    {
        Set("selectedPublisher", 0);
        Set("firstReleasePhoneReviewAvailable", true);
        Set("firstReleaseVerdictTier", 1);
        Set("firstReleasePhoneRewardClaimed", true);
        Set("dreamReviewAvailable", true);

        Assert.IsTrue((bool)Call("ShouldDrawBossDreamReview"));
        Assert.IsFalse((bool)Call("ShouldDrawBossFirstReleaseReview"),
            "The first release result must not replace DREAM after its review exists.");
    }

    private T Get<T>(string field) =>
        (T)typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);

    private void Set(string field, object value) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private).SetValue(demo, value);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);
}
