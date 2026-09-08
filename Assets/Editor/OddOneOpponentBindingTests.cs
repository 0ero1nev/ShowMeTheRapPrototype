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

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);
}
