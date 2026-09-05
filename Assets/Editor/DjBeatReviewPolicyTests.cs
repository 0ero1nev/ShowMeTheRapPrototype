using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class DjBeatReviewPolicyTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;

    [TestCase(90, 10f, .25f, 3, DjBeatReviewTier.Good)]
    [TestCase(68, 20f, .30f, 3, DjBeatReviewTier.Okay)]
    [TestCase(42, 18f, .25f, 2, DjBeatReviewTier.Bad)]
    public void ConventionalQualityUsesThreeOrdinaryBands(int score,
        float chaos, float density, int variety, DjBeatReviewTier expected)
    {
        Assert.AreEqual(expected, DjBeatReviewPolicy.Evaluate(
            new DjBeatReviewSignals(score, chaos, density, variety)));
    }

    [TestCase(92, 88f, .15f, 2)]
    [TestCase(25, 72f, .42f, 2)]
    [TestCase(70, 70f, .20f, 6)]
    [TestCase(40, 40f, .65f, 4)]
    public void ExperimentalOverridesQualityInsteadOfBecomingALowScoreBand(
        int score, float chaos, float density, int variety)
    {
        Assert.AreEqual(DjBeatReviewTier.Experimental,
            DjBeatReviewPolicy.Evaluate(new DjBeatReviewSignals(
                score, chaos, density, variety)));
    }

    [Test]
    public void EveryTierHasThreeRepliesAndAResponseForEach()
    {
        foreach (DjBeatReviewTier tier in
                 System.Enum.GetValues(typeof(DjBeatReviewTier)))
        {
            Assert.IsNotEmpty(DjBeatReviewDialoguePolicy.Opening(tier));
            Assert.AreEqual(3,
                DjBeatReviewDialoguePolicy.Options(tier).Length);
            for (var choice = 0; choice < 3; choice++)
                Assert.IsNotEmpty(
                    DjBeatReviewDialoguePolicy.Response(tier, choice));
        }
    }

    [Test]
    public void ExperimentalCopyFramesChaosAsAChoiceNotAFailure()
    {
        var opening = DjBeatReviewDialoguePolicy.Opening(
            DjBeatReviewTier.Experimental);
        var combined = string.Join(" ",
            System.Array.ConvertAll(opening, line => line.english));
        StringAssert.Contains("experimental", combined.ToLowerInvariant());
        StringAssert.DoesNotContain("failed", combined.ToLowerInvariant());
    }

    [Test]
    public void BeatReviewAppendsToDjMikeHistoryInsteadOfReplacingIt()
    {
        var host = new GameObject("DJ Mike history test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Set(demo, "djMikeDialogueStep", 3);
            var choices = (int[])Get(demo, "djMikeDialogueChoices");
            choices[0] = 0;
            choices[1] = 0;
            choices[2] = 0;
            Set(demo, "djMikeResponseRevealCount", int.MaxValue);

            var intro = (IList)Call(demo, "BuildDjMikeConversation");
            var introCount = intro.Count;
            Assert.Greater(introCount, 1);

            Set(demo, "djMikeBeatReviewTier", (int)DjBeatReviewTier.Bad);
            Set(demo, "djMikeBeatReviewChoice", 2);
            Set(demo, "djMikeBeatReviewOpeningRevealCount", int.MaxValue);
            Set(demo, "djMikeBeatReviewResponseRevealCount", int.MaxValue);

            var history = (IList)Call(demo, "BuildDjMikeContactHistory");
            var reviewLineCount =
                DjBeatReviewDialoguePolicy.Opening(DjBeatReviewTier.Bad).Length +
                1 + DjBeatReviewDialoguePolicy.Response(
                    DjBeatReviewTier.Bad, 2).Length;
            Assert.AreEqual(introCount + reviewLineCount, history.Count,
                "A beat review must preserve the completed job conversation.");

            var lineType = history[introCount].GetType();
            Assert.IsTrue((bool)lineType.GetField("startsNewConversation")
                .GetValue(history[introCount]),
                "The first review message should visibly separate exchanges.");
            StringAssert.Contains("Yo", (string)lineType.GetField("text")
                .GetValue(history[0]));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void ExistingBeatReviewStillOpensAtNewestMessageAfterUnreadWasCleared()
    {
        var host = new GameObject("DJ Mike scroll target test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Assert.IsFalse((bool)Call(demo,
                "PhoneContactShouldOpenAtBottom", 1, false));

            Set(demo, "djMikeBeatReviewTier", (int)DjBeatReviewTier.Bad);
            Assert.IsTrue((bool)Call(demo,
                "PhoneContactShouldOpenAtBottom", 1, false),
                "Reopening an already-read review must recover the latest " +
                "message instead of returning to the oldest transcript line.");
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    private static void Set(ShowMeTheRapDemo demo, string field, object value)
        => typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);

    private static object Get(ShowMeTheRapDemo demo, string field)
        => typeof(ShowMeTheRapDemo).GetField(field, Private).GetValue(demo);

    private static object Call(ShowMeTheRapDemo demo, string method,
        params object[] args)
        => typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
