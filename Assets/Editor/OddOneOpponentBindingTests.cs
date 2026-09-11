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

    private object GetProperty(string property) => typeof(ShowMeTheRapDemo)
        .GetProperty(property, Private).GetValue(demo);
}
