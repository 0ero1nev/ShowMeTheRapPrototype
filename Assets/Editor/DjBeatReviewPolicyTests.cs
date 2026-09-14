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
            Set(demo, "djMikeBeatReviewOpeningRevealCount", int.MaxValue);

            var history = (IList)Call(demo, "BuildDjMikeContactHistory");
            var reviewLineCount =
                ((IList)Call(demo, "CurrentDjMikeReviewOpening")).Count;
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
    public void ReviewEndsAfterSampleBasedOpeningWithoutReplyOptions()
    {
        var host = new GameObject("DJ Mike reply option test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Set(demo, "djMikeBeatReviewTier", (int)DjBeatReviewTier.Good);
            var opening = (IList)Call(demo, "CurrentDjMikeReviewOpening");
            Set(demo, "djMikeBeatReviewOpeningRevealCount", opening.Count);

            Assert.IsFalse((bool)Call(demo,
                "DjMikeBeatReviewOptionsVisible"));
            Assert.IsTrue((bool)Call(demo, "DjMikeBeatReviewComplete"));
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

    [Test]
    public void ContactListCannotClampAwayTheQueuedLatestMessageScroll()
    {
        var host = new GameObject("Phone latest message scroll test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "selectedPublisher", 1);
            Set(demo, "phoneAppPage", 4);
            Call(demo, "SetPhoneConversationInitialScroll", 1, true);

            // The contacts list finishes drawing after the click and clamps
            // the shared scroll value to its own, much shorter content.
            Set(demo, "phoneScroll", new Vector2(0f, 120f));
            Call(demo, "ApplyPhoneConversationInitialScroll");

            Assert.AreEqual(99999f,
                ((Vector2)Get(demo, "phoneScroll")).y);
            Assert.AreEqual(-1, Get(demo,
                "phoneConversationBottomTarget"));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [TestCase(false, false, "A", 0)]
    [TestCase(true, true, "S", 400)]
    [TestCase(true, true, "A", 400)]
    [TestCase(true, true, "B", 400)]
    [TestCase(true, true, "C", 200)]
    [TestCase(true, true, "D", 200)]
    [TestCase(true, false, "A", 400)]
    public void CompletedReviewRewardUsesPersonalSampleAndGrade(
        bool usedPersonalSample, bool strongPersonalSample, string grade,
        int expected)
    {
        var host = new GameObject("DJ Mike reward test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Set(demo, "cash", 50);
            Set(demo, "djMikeBeatReviewTier", 0);
            Set(demo, "djMikeUsedPersonalSample", usedPersonalSample);
            Set(demo, "djMikePersonalSampleStrong", strongPersonalSample);
            ((string[])Get(demo, "completedTaskGrades"))[1] = grade;
            Set(demo, "djMikeBeatReviewOpeningRevealCount", int.MaxValue);

            Assert.IsTrue((bool)Call(demo, "DjMikeBeatReviewComplete"));
            Call(demo, "CompleteDjMikeBeatReviewReward");
            Assert.AreEqual(50 + expected, Get(demo, "cash"));
            Assert.IsTrue((bool)Get(demo,
                "djMikeBeatReviewRewardClaimed"));

            Call(demo, "CompleteDjMikeBeatReviewReward");
            Assert.AreEqual(50 + expected, Get(demo, "cash"),
                "Reopening the phone must not pay twice.");
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void ExcellentGradeOnlyReceivesDifferenceFromOldTwoHundredReward()
    {
        var host = new GameObject("DJ Mike reward migration test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Set(demo, "cash", 50);
            Set(demo, "djMikeBeatReviewTier", 0);
            Set(demo, "djMikeUsedPersonalSample", true);
            Set(demo, "djMikePersonalSampleStrong", true);
            ((string[])Get(demo, "completedTaskGrades"))[1] = "B";
            Set(demo, "djMikeBeatReviewOpeningRevealCount", int.MaxValue);
            Set(demo, "djMikeBeatReviewRewardClaimed", true);
            Set(demo, "djMikeBeatReviewRewardPaid", 200);

            Call(demo, "CompleteDjMikeBeatReviewReward");

            Assert.AreEqual(250, Get(demo, "cash"));
            Assert.AreEqual(400, Get(demo,
                "djMikeBeatReviewRewardPaid"));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void StreetStoryChecklistSeparatesRequiredSampleFromGradeBonus()
    {
        var host = new GameObject("DJ Mike checklist test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            Set(demo, "suppressCareerSaveForTitleReload", true);
            Set(demo, "uiLanguageIndex", 0);
            Set(demo, "djMikeUsedPersonalSample", false);
            ((string[])Get(demo, "completedTaskGrades"))[1] = "C";

            var lines = (string[])Call(demo,
                "StreetStoryRequirementLines");

            Assert.AreEqual(3, lines.Length);
            StringAssert.StartsWith("✓", lines[0]);
            StringAssert.StartsWith("×", lines[1]);
            StringAssert.Contains("未检测到", lines[1]);
            StringAssert.StartsWith("×", lines[2]);
            StringAssert.Contains("最终评级 C", lines[2]);
            StringAssert.Contains("需要 B 以上", lines[2]);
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
