using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class OddOneOpponentBindingTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("ODD ONE opponent binding test");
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
    public void BettingAppAdoptsOpponentAlreadyShownAtDissEntrance()
    {
        Set("dissOpponentProfileIndex", 2);
        Set("dissOpponentProfilePrepared", true);
        Set("oddOneOpponentProfileIndex", -1);

        Assert.IsTrue((bool)Call("PrepareOddOneOpponent"));
        Assert.AreEqual(2, Get<int>("oddOneOpponentProfileIndex"));
        Assert.AreEqual(2, Get<int>("dissOpponentProfileIndex"));
    }

    [Test]
    public void DissEntranceReusesOpponentAlreadyShownInBettingApp()
    {
        Set("oddOneOpponentProfileIndex", 1);
        Set("dissOpponentProfileIndex", 0);
        Set("dissOpponentProfilePrepared", false);

        Assert.IsFalse((bool)Call("PrepareOddOneOpponent"));
        Assert.AreEqual(1, Get<int>("oddOneOpponentProfileIndex"));
        Assert.AreEqual(1, Get<int>("dissOpponentProfileIndex"));
        Assert.IsTrue(Get<bool>("dissOpponentProfilePrepared"));
    }

    [Test]
    public void FreshCareerDoesNotExposeDissContact()
    {
        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 5));
    }

    [Test]
    public void FreshCareerCannotOpenDissBattleDirectly()
    {
        Call("StartDissBattle");

        Assert.IsFalse(Get<bool>("dissBattleOpen"));
    }

    [Test]
    public void CompletingDreamExposesDissContact()
    {
        var completedTasks = Get<bool[]>("completedTasks");
        completedTasks[0] = true;
        completedTasks[1] = true;
        completedTasks[2] = true;

        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 5));
    }

    [Test]
    public void FirstCompletedOddOneBattleUnlocksHeartbreak()
    {
        Get<bool[]>("completedTasks")[2] = true;
        Set("oddOneBattleActive", true);
        Set("oddOneBetLocked", true);
        Set("oddOneStake", 100);
        Set("dissBattlePhase", 1);
        Set("dissPlayerCrowd", 100);
        Set("dissOpponentCrowd", 0);

        Call("FinishDissBattle");

        Assert.IsTrue(Get<bool>("dissStoryComplete"));
        Assert.IsTrue(Get<bool>("listenerContactNew"));
        Assert.IsFalse(Get<bool>("dissContactNew"));
        Assert.AreEqual(3, Get<int>("briefIndex"));
        Assert.AreEqual(0, Get<int>("heartbreakDialogueStep"));
    }

    [Test]
    public void OddOneVictoryAlsoGrantsFameRewards()
    {
        Get<bool[]>("completedTasks")[2] = true;
        Set("oddOneBattleActive", true);
        Set("oddOneBetLocked", true);
        Set("oddOneStake", 100);
        Set("fans", 50);
        Set("streetReputation", 200);
        Set("internetTraffic", 5000);
        Set("dissBattlePhase", 1);
        Set("dissPlayerCrowd", 100);
        Set("dissOpponentCrowd", 0);

        Call("FinishDissBattle");

        Assert.AreEqual(68, Get<int>("fans"));
        Assert.AreEqual(210, Get<int>("streetReputation"));
        Assert.AreEqual(6200, Get<int>("internetTraffic"));
        Assert.AreEqual(18, Get<int>("dissResultFanDelta"));
        Assert.AreEqual(10, Get<int>("dissResultStreetDelta"));
        Assert.AreEqual(1200, Get<int>("dissResultTrafficDelta"));
    }

    [Test]
    public void DirectDissVictoryAdvancesOddOneAndQueuesSecondOpponentOnce()
    {
        Get<bool[]>("completedTasks")[2] = true;
        Set("oddOneCurrentRound", 1);
        Set("oddOneHighestUnlockedRound", 1);
        Set("oddOneOpponentProfileIndex", 0);
        Set("dissOpponentProfileIndex", 0);
        Set("dissOpponentProfilePrepared", true);
        Set("dissBattlePhase", 1);
        Set("dissPlayerCrowd", 100);
        Set("dissOpponentCrowd", 0);

        Call("FinishDissBattle");
        Call("FinishDissBattle");

        Assert.AreEqual(2, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(2, Get<int>("oddOneHighestUnlockedRound"));
        Assert.That(Get<int>("oddOneOpponentProfileIndex"),
            Is.InRange(1, 2));
        Assert.IsFalse(Get<bool>("dissOpponentProfilePrepared"));
        Assert.IsFalse(Get<bool>("oddOneSettlementShown"));
    }

    [Test]
    public void DirectDissVictoriesAdvanceThroughAllThreeRounds()
    {
        Get<bool[]>("completedTasks")[2] = true;
        Set("oddOneCurrentRound", 1);
        Set("oddOneHighestUnlockedRound", 1);
        Set("oddOneOpponentProfileIndex", 0);
        Set("dissOpponentProfileIndex", 0);
        Set("dissOpponentProfilePrepared", true);

        WinDirectDissBattle();

        var roundTwoOpponent = Get<int>("oddOneOpponentProfileIndex");
        Assert.AreEqual(2, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(2, Get<int>("oddOneHighestUnlockedRound"));
        Assert.That(roundTwoOpponent, Is.InRange(1, 2));
        Assert.IsFalse(Get<bool>("oddOneSettlementShown"));

        Call("PrepareOddOneOpponent");
        WinDirectDissBattle();

        var roundThreeOpponent = Get<int>("oddOneOpponentProfileIndex");
        Assert.AreEqual(3, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(3, Get<int>("oddOneHighestUnlockedRound"));
        Assert.That(roundThreeOpponent, Is.InRange(0, 2));
        Assert.AreNotEqual(roundTwoOpponent, roundThreeOpponent);
        Assert.IsFalse(Get<bool>("oddOneSettlementShown"));

        Call("PrepareOddOneOpponent");
        WinDirectDissBattle();

        Assert.AreEqual(3, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(3, Get<int>("oddOneHighestUnlockedRound"));
        Assert.AreEqual(3, Get<int>("oddOneLastResultRound"));
        Assert.IsTrue(Get<bool>("oddOneLastBattleWon"));
        Assert.IsTrue(Get<bool>("oddOneSettlementShown"));
        Assert.IsTrue((bool)GetProperty("OddOneSeriesComplete"));
    }

    [Test]
    public void LegacyDirectDissVictoryRestoresAtRoundTwo()
    {
        Get<bool[]>("completedTasks")[2] = true;
        Set("dissStoryComplete", true);
        Set("oddOneCurrentRound", 1);
        Set("oddOneHighestUnlockedRound", 1);
        Set("oddOneOpponentProfileIndex", 0);
        Set("dissOpponentProfileIndex", 0);

        Call("RepairOddOneProgressFromLegacyDirectDiss", 52);

        Assert.AreEqual(2, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(2, Get<int>("oddOneHighestUnlockedRound"));
        Assert.That(Get<int>("oddOneOpponentProfileIndex"),
            Is.InRange(1, 2));
    }

    [Test]
    public void OpeningOddOneAfterSeriesCompletionReturnsToBetting()
    {
        Set("oddOneCurrentRound", 3);
        Set("oddOneHighestUnlockedRound", 3);
        Set("oddOneStake", 100);
        Set("oddOneSettlementShown", true);
        Set("oddOneLastBattleWon", true);
        Set("oddOneLastPayout", 200);
        Set("oddOneLastResultRound", 3);

        Call("TryOpenOddOneApp");

        Assert.AreEqual(8, Get<int>("phoneAppPage"));
        Assert.AreEqual(1, Get<int>("oddOneCurrentRound"));
        Assert.AreEqual(1, Get<int>("oddOneHighestUnlockedRound"));
        Assert.Greater(Get<int>("oddOneStake"), 0);
        Assert.IsTrue(OddOneBettingPolicy.TryValidateStake(
            Get<int>("cash"), Get<int>("oddOneStake"), out _));
        Assert.IsFalse(Get<bool>("oddOneSettlementShown"));
        Assert.IsFalse((bool)GetProperty("OddOneSeriesComplete"));
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);

    private void WinDirectDissBattle()
    {
        Set("dissRewardClaimed", false);
        Set("dissBattlePhase", 1);
        Set("dissPlayerCrowd", 100);
        Set("dissOpponentCrowd", 0);
        Call("FinishDissBattle");
    }

    private object GetProperty(string property) => typeof(ShowMeTheRapDemo)
        .GetProperty(property, Private).GetValue(demo);
}
