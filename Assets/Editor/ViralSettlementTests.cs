using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ViralSettlementTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject demoObject;
    private GameObject audioObject;
    private ShowMeTheRapDemo demo;
    private UnityEngine.Random.State randomState;

    [SetUp]
    public void SetUp()
    {
        randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(2908);
        demoObject = new GameObject("Viral settlement test");
        demoObject.SetActive(false);
        demo = demoObject.AddComponent<ShowMeTheRapDemo>();
        // Resolve the real hit path without trying to play the inactive demo's
        // AudioSource. Awake and career loading remain disabled on the demo.
        audioObject = new GameObject("Viral settlement feedback audio");
        Set("viralTimingSfxSource", audioObject.AddComponent<AudioSource>());
        Set("playerId", "");
        Set("suppressCareerSaveForTitleReload", true);
        Set("viralSelectedSong", 0);
        Get<int[]>("completedTaskScores")[0] = 60;
        Get<int[]>("completedTaskInternetTraffic")[0] = 5000;
        Set("streetReputation", 500);
        Set("fans", 100);
        Set("cash", 500);
        Set("internetTraffic", 1000);
        Set("viralSongDuration", 60f);
        Invoke("GenerateViralChallengeNodes");
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(demoObject);
        UnityEngine.Object.DestroyImmediate(audioObject);
        UnityEngine.Random.state = randomState;
    }

    [Test]
    public void SharedReleaseFormulaPreservesNormalReleaseAndTriplesWholeStreamBudget()
    {
        for (var rating = 20; rating <= 100; rating++)
            for (var task = 0; task < 5; task++)
            {
                var plays = 620 + rating * rating + (task + 1) * 731;
                Assert.AreEqual(plays, ReleaseEconomyPolicy.BasePlays(rating, task));
                Assert.AreEqual(Math.Max(38, plays / 23), ReleaseEconomyPolicy.Income(plays));
                Assert.AreEqual(Math.Max(4, plays / 420), ReleaseEconomyPolicy.Fans(plays));
                Assert.AreEqual(Math.Max(4, rating / 8), ReleaseEconomyPolicy.Reputation(rating));
                var budget = ReleaseEconomyPolicy.LivestreamBudget(rating, task);
                Assert.AreEqual(plays * 3, budget.traffic);
                Assert.AreEqual(Math.Max(4, plays / 420) * 3, budget.fans);
                Assert.AreEqual(Math.Max(38, plays / 23) * 3, budget.income);
                Assert.AreEqual(Math.Max(4, rating / 8) * 3, budget.reputation);
            }
    }

    [TestCase(60f, 6)]
    [TestCase(100f, 8)]
    public void MoreNodesDoNotMultiplyTheWholeStreamCeiling(float duration, int nodes)
    {
        Set("viralSongDuration", duration);
        Invoke("GenerateViralChallengeNodes");
        Assert.AreEqual(nodes, Get<IList>("viralChallengeNodes").Count);
        var budget = (ReleaseRewardAmounts)Invoke("ViralCareerRewardBudget");
        Set("viralMomentSelectedCard", 3);
        for (var i = 0; i < nodes; i++) Accumulate("Perfect", 100f, 10000);
        Assert.AreEqual(budget.fans, Get<int>("viralLiveFansGain"));
        Assert.AreEqual(budget.income, Get<int>("viralLiveMoneyEarned"));
        Assert.AreEqual(budget.reputation, Get<int>("viralLiveStreetGain"));
        Assert.LessOrEqual(Get<int>("viralLiveViralGain"), budget.traffic);
    }

    [TestCase(60f)]
    [TestCase(100f)]
    public void AllMissesHaveNoIncomeAndBoundedReputationLoss(float duration)
    {
        Set("viralSongDuration", duration);
        Invoke("GenerateViralChallengeNodes");
        var budget = (ReleaseRewardAmounts)Invoke("ViralCareerRewardBudget");
        foreach (var node in Get<IList>("viralChallengeNodes"))
            Invoke("ResolveViralNode", node, -1, Grade("Miss"), 1f);
        Assert.AreEqual(0, Get<int>("viralLiveFansGain"));
        Assert.AreEqual(0, Get<int>("viralLiveViralGain"));
        Assert.AreEqual(0, Get<int>("viralLiveMoneyEarned"));
        Assert.AreEqual(-budget.reputation, Get<int>("viralLiveStreetGain"));
        Assert.Less(Get<int>("viralCurrentPopularity"),
            (int)Invoke("ViralPopularityValue", 0, 0, 0));
    }

    [TestCase("Perfect", 10000)]
    [TestCase("Perfect", -10000)]
    [TestCase("Good", 10000)]
    [TestCase("Bad", 10000)]
    public void ExtremeMomentValuesCannotEscapeTheBudget(string grade, int street)
    {
        var budget = (ReleaseRewardAmounts)Invoke("ViralCareerRewardBudget");
        for (var i = 0; i < 20; i++) Accumulate(grade, 10000f, street);
        Assert.That(Get<int>("viralLiveFansGain"), Is.InRange(0, budget.fans));
        Assert.That(Get<int>("viralLiveViralGain"), Is.InRange(0, budget.traffic));
        Assert.That(Get<int>("viralLiveMoneyEarned"), Is.InRange(0, budget.income));
        Assert.That(Get<int>("viralLiveStreetGain"),
            Is.InRange(-budget.reputation, budget.reputation));
    }

    [Test]
    public void PreviewRecordAndCareerUseTheSameAmountsAndFinishOnlyOnce()
    {
        for (var i = 0; i < 6; i++) Accumulate("Good", 85f, 150);
        var traffic = Get<int>("viralLiveViralGain");
        var fans = Get<int>("viralLiveFansGain");
        var income = Get<int>("viralLiveMoneyEarned");
        var rep = Get<int>("viralLiveStreetGain");
        Invoke("FinishViralChallenge");
        Invoke("FinishViralChallenge");
        Assert.AreEqual(1000 + traffic, Get<int>("internetTraffic"));
        Assert.AreEqual(100 + fans, Get<int>("fans"));
        Assert.AreEqual(500 + income, Get<int>("cash"));
        Assert.AreEqual(500 + rep, Get<int>("streetReputation"));
        var record = Get<object>("viralChallengeRecord");
        Assert.AreEqual(traffic, Field<int>(record, "viralGain"));
        Assert.AreEqual(fans, Field<int>(record, "fansGain"));
        Assert.AreEqual(income, Field<int>(record, "moneyEarned"));
        Assert.AreEqual(rep, Field<int>(record, "streetCredGain"));
    }

    [TestCase("Perfect")]
    [TestCase("Miss")]
    public void RealDealtMovesUseTheBoundedSettlementPath(string grade)
    {
        Invoke("InitializeViralAudienceMood");
        var cards = (Array)typeof(ShowMeTheRapDemo).GetField("ViralResponseCards",
            BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        foreach (var node in Get<IList>("viralChallengeNodes"))
        {
            Set("viralActiveMomentNode", node);
            Invoke("PrepareViralMomentChatTrend", node);
            Invoke("RollViralMomentCards");
            var selected = Get<int>("viralMomentPreferredCard");
            Set("viralMomentSelectedCard", selected);
            Invoke("ResolveViralNode", node,
                Field<int>(cards.GetValue(selected), "animationAction"), Grade(grade), 0f);
        }
        var budget = (ReleaseRewardAmounts)Invoke("ViralCareerRewardBudget");
        if (grade == "Perfect")
        {
            Assert.That(Get<int>("viralLiveFansGain"), Is.InRange(1, budget.fans));
            Assert.That(Get<int>("viralLiveMoneyEarned"), Is.InRange(1, budget.income));
            Assert.That(Get<int>("viralLiveViralGain"), Is.InRange(1, budget.traffic));
        }
        else
        {
            Assert.AreEqual(0, Get<int>("viralLiveFansGain"));
            Assert.AreEqual(0, Get<int>("viralLiveMoneyEarned"));
            Assert.AreEqual(0, Get<int>("viralLiveViralGain"));
            Assert.AreEqual(-budget.reputation, Get<int>("viralLiveStreetGain"));
        }
        Assert.That(Get<int>("viralLiveStreetGain"),
            Is.InRange(-budget.reputation, budget.reputation));
    }

    [TestCase(3, "Miss", 0f, 0, -3)]
    [TestCase(997, "Perfect", 100f, 10000, 2)]
    [TestCase(1200, "Perfect", 100f, 10000, 0)]
    [TestCase(1200, "Miss", 0f, 0, -21)]
    public void ReputationDisplayMatchesActualChangeAtCareerLimits(
        int reputation, string grade, float quality, int rawStreet, int expected)
    {
        Set("streetReputation", reputation);
        for (var i = 0; i < 6; i++) Accumulate(grade, quality, rawStreet);
        Assert.AreEqual(expected, Get<int>("viralLiveStreetGain"));
        Invoke("FinishViralChallenge");
        Assert.AreEqual(reputation + expected, Get<int>("streetReputation"));
        Assert.AreEqual(expected, Field<int>(Get<object>("viralChallengeRecord"), "streetCredGain"));
    }

    [Test]
    public void StartingAnotherStreamResetsRewardProgress()
    {
        for (var i = 0; i < 6; i++) Accumulate("Perfect", 100f, 120);
        Invoke("BeginViralChallengeLive");
        foreach (var field in new[] { "viralRewardTrafficUnits", "viralRewardFanUnits",
                     "viralRewardIncomeUnits", "viralRewardStreetUnits" })
            Assert.AreEqual(0f, Get<float>(field));
        foreach (var field in new[] { "viralLiveViralGain", "viralLiveFansGain",
                     "viralLiveMoneyEarned", "viralLiveStreetGain" })
            Assert.AreEqual(0, Get<int>(field));
    }

    [Test]
    public void GiftRushTriggersOnceFreezesHypeAndCanRepeatAfterReset()
    {
        Set("viralHype", 100f);
        Set("viralTargetHype", 100f);
        Invoke("StartViralGiftRush");
        Invoke("StartViralGiftRush");
        Assert.AreEqual(1, Get<int>("viralGiftRushCount"));
        Assert.AreEqual("GiftRush",
            Get<object>("viralMomentInteractionState").ToString());

        Invoke("ApplyViralHypeChange", -30f, 0);
        Assert.AreEqual(100f, Get<float>("viralHype"));
        Assert.AreEqual(100f, Get<float>("viralTargetHype"));

        Invoke("EndViralGiftRush");
        Assert.AreEqual(100f, Get<float>("viralHype"));
        Assert.AreEqual(60f, Get<float>("viralTargetHype"));
        Set("viralGiftRushExitStartedAt", Time.unscaledTime - .71f);
        Invoke("UpdateViralMomentInteraction");
        Assert.AreEqual(60f, Get<float>("viralHype"));
        Assert.Greater(Get<int>("viralGiftRushIncome"), 0);
        Assert.Greater(Get<int>("viralGiftRushFansGain"), 0);

        Invoke("StartViralGiftRush");
        Assert.AreEqual(2, Get<int>("viralGiftRushCount"));
        Invoke("EndViralGiftRush");
        var giftIncome = Get<int>("viralGiftRushIncome");
        var giftFans = Get<int>("viralGiftRushFansGain");
        Invoke("FinishViralChallenge");
        var record = Get<object>("viralChallengeRecord");
        Assert.AreEqual(500 + giftIncome, Get<int>("cash"));
        Assert.AreEqual(100 + giftFans, Get<int>("fans"));
        Assert.AreEqual(2, Field<int>(record, "giftRushCount"));
        Assert.AreEqual(giftIncome, Field<int>(record, "giftIncome"));
        Assert.AreEqual(giftFans, Field<int>(record, "giftFansGain"));
    }

    [Test]
    public void ProducerFeatUsesItsArchiveScoreWithoutInheritingItsSpecialIdAsTaskTier()
    {
        Set("viralSelectedSong", 100);
        Set("producerFeatArchiveScore", 60);
        var actual = (ReleaseRewardAmounts)Invoke("ViralCareerRewardBudget");
        var expected = ReleaseEconomyPolicy.LivestreamBudget(60, 1);
        Assert.AreEqual(expected.traffic, actual.traffic);
        Assert.AreEqual(expected.fans, actual.fans);
        Assert.AreEqual(expected.income, actual.income);
        Assert.AreEqual(expected.reputation, actual.reputation);
    }

    private void Accumulate(string grade, float quality, int street)
    {
        var type = typeof(ShowMeTheRapDemo).GetNestedType("ViralMomentOutcome", BindingFlags.NonPublic);
        var outcome = Activator.CreateInstance(type);
        type.GetField("eventQuality").SetValue(outcome, quality);
        type.GetField("street").SetValue(outcome, street);
        Invoke("AccumulateViralCareerRewards", outcome, Grade(grade));
    }

    private static object Grade(string name) => Enum.Parse(
        typeof(ShowMeTheRapDemo).GetNestedType("ViralTimingGrade", BindingFlags.NonPublic), name);
    private static T Field<T>(object value, string field) =>
        (T)value.GetType().GetField(field).GetValue(value);
    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, PrivateInstance).GetValue(demo);
    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, PrivateInstance).SetValue(demo, value);
    private object Invoke(string method, params object[] args) => typeof(ShowMeTheRapDemo)
        .GetMethod(method, PrivateInstance).Invoke(demo, args);

    [MenuItem("Tools/Show Me The Rap/Tests/Viral Settlement")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(ViralSettlementTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new ViralSettlementTests();
                try { tests.SetUp(); method.Invoke(tests, args); count++; }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[VIRAL SETTLEMENT TESTS] {count} checks passed.");
    }
}
