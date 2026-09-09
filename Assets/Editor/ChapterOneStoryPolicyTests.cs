using NUnit.Framework;

public sealed class ChapterOneStoryPolicyTests
{
    [TestCase(-1, false)]
    [TestCase(0, true)]
    [TestCase(4, true)]
    [TestCase(5, false)]
    [TestCase(9, false)]
    public void AuthoredBriefs_EndAtTrack05(int briefIndex, bool expected)
    {
        Assert.That(ChapterOneStoryPolicy.IsAuthoredBrief(briefIndex),
            Is.EqualTo(expected));
    }

    [Test]
    public void ChapterOneAdvancesInTheAuthoredOrder()
    {
        var progress = new ChapterOneStoryProgress();
        AssertStep(progress, ChapterOneStoryStep.StillAlive);
        progress.stillAliveComplete = true;
        AssertStep(progress, ChapterOneStoryStep.NewDrumKit);
        progress.newDrumKitUnlocked = true;
        AssertStep(progress, ChapterOneStoryStep.StreetStory);
        progress.streetStoryComplete = true;
        AssertStep(progress, ChapterOneStoryStep.FirstUnknownContact);
        progress.firstUnknownContactComplete = true;
        AssertStep(progress, ChapterOneStoryStep.ProducerFeat);
        progress.producerFeatComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Dream);
        progress.dreamComplete = true;
        AssertStep(progress, ChapterOneStoryStep.DissBattle);
        progress.dissBattleComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Heartbreak);
        progress.heartbreakComplete = true;
        AssertStep(progress, ChapterOneStoryStep.SecondUnknownContact);
        progress.secondUnknownContactComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Freestyle);
        progress.freestyleComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Track05);
        progress.track05Complete = true;
        AssertStep(progress, ChapterOneStoryStep.FeyaReturn);
        progress.feyaReturnComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Complete);
    }

    [Test]
    public void FreestyleRequiresEveryEarlierMilestone()
    {
        var complete = BeforeFreestyle();
        Assert.That(ChapterOneStoryPolicy.CanUnlockFreestyle(complete), Is.True);

        var cases = new[]
        {
            Without(complete, 0), Without(complete, 1), Without(complete, 2),
            Without(complete, 3), Without(complete, 4), Without(complete, 5),
            Without(complete, 6), Without(complete, 7), Without(complete, 8)
        };
        foreach (var incomplete in cases)
            Assert.That(ChapterOneStoryPolicy.CanUnlockFreestyle(incomplete),
                Is.False);
    }

    [Test]
    public void CompletingHeartbreakRequiresSecondUnknownBeforeFreestyle()
    {
        var progress = BeforeFreestyle();
        progress.secondUnknownContactComplete = false;
        AssertStep(progress, ChapterOneStoryStep.SecondUnknownContact);
        progress.secondUnknownContactComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Freestyle);
        progress.freestyleComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Track05);
    }

    [Test]
    public void FeyaReturnIsAuthoritativeWhenHotReloadLostEarlierFlags()
    {
        var contradictorySave = new ChapterOneStoryProgress
        {
            stillAliveComplete = true,
            streetStoryComplete = true,
            producerFeatComplete = true,
            dreamComplete = true,
            dissBattleComplete = true,
            heartbreakComplete = true,
            freestyleComplete = true,
            track05Complete = true,
            feyaReturnComplete = true,
            // Reproduces the broken save: intermediate contact flags were
            // false even though every downstream event had happened.
            firstUnknownContactComplete = false,
            secondUnknownContactComplete = false
        };

        AssertStep(contradictorySave, ChapterOneStoryStep.Complete);
    }

    [Test]
    public void FeyaCompletionContinuesIntoTheInternetChapter()
    {
        Assert.That(ChapterOneStoryPolicy.FirstDemoEndsAfterChapterOne,
            Is.False);
        Assert.That(ChapterOneStoryPolicy
            .ShouldShowChapterOneCompletionSurvey(true), Is.False);
        Assert.That(ChapterOneStoryPolicy
            .ShouldShowChapterOneCompletionSurvey(false), Is.False);
        Assert.That(ChapterOneStoryPolicy
            .ShouldStartInternetEpilogue(true, false), Is.True);
        Assert.That(ChapterOneStoryPolicy
            .ShouldStartInternetEpilogue(true, true), Is.False);
        Assert.That(ChapterOneStoryPolicy
            .CanAccessInternetChapter(true, false), Is.True,
            "A story unlock must expose the Internet district.");
        Assert.That(ChapterOneStoryPolicy
            .CanAccessInternetChapter(false, true), Is.True,
            "Editor debug access may expose chapter-two content.");
    }

    [Test]
    public void DreamHoldsTheNextBriefUntilDissActuallyFinishes()
    {
        Assert.That(ChapterOneStoryPolicy.ShouldHoldDreamUntilDiss(true, false),
            Is.True);
        Assert.That(ChapterOneStoryPolicy.ShouldHoldDreamUntilDiss(true, true),
            Is.False);
        Assert.That(ChapterOneStoryPolicy.ShouldHoldDreamUntilDiss(false, false),
            Is.False);
    }

    [Test]
    public void SettledOddOneBattleRepairsMissingDissCheckpoint()
    {
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairDissFromOddOneSettlement(
                36, 1, false), Is.True);
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairDissFromOddOneSettlement(
                36, 0, false), Is.False,
            "Opening ODD ONE without completing a battle is not evidence.");
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairDissFromOddOneSettlement(
                27, 1, false), Is.False,
            "Saves before ODD ONE persistence cannot provide this evidence.");
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairDissFromOddOneSettlement(
                36, 1, true), Is.False,
            "An intact checkpoint must not replay the Heartbreak dispatch.");
    }

    [Test]
    public void DreamDispatchWaitsForProducerFeatCompletion()
    {
        var progress = new ChapterOneStoryProgress
        {
            stillAliveComplete = true,
            newDrumKitUnlocked = true,
            streetStoryComplete = true,
            firstUnknownContactComplete = true
        };

        Assert.That(ChapterOneStoryPolicy.CanDispatchDream(progress), Is.False,
            "DREAM must not appear beside the pending FEAT assignment.");
        progress.producerFeatComplete = true;
        Assert.That(ChapterOneStoryPolicy.CanDispatchDream(progress), Is.True);
        progress.dreamComplete = true;
        Assert.That(ChapterOneStoryPolicy.CanDispatchDream(progress), Is.False);
    }

    [Test]
    public void ContactAndFeatStepsHoldStreetStoryUntilDreamActuallyUnlocks()
    {
        Assert.That(ChapterOneStoryPolicy.BriefIndexForStep(
            ChapterOneStoryStep.FirstUnknownContact), Is.EqualTo(1));
        Assert.That(ChapterOneStoryPolicy.BriefIndexForStep(
            ChapterOneStoryStep.ProducerFeat), Is.EqualTo(1));
        Assert.That(ChapterOneStoryPolicy.BriefIndexForStep(
            ChapterOneStoryStep.Dream), Is.EqualTo(2));
    }

    [Test]
    public void PrematureDreamStateIsClearedButCompletedProgressIsPreserved()
    {
        Assert.That(ChapterOneStoryPolicy.ShouldClearPrematureDreamState(
            false, false, 2, 0, 0, false), Is.True);
        Assert.That(ChapterOneStoryPolicy.ShouldClearPrematureDreamState(
            false, false, 1, 1, 0, true), Is.True);
        Assert.That(ChapterOneStoryPolicy.ShouldClearPrematureDreamState(
            true, false, 2, 1, 1, true), Is.False);
        Assert.That(ChapterOneStoryPolicy.ShouldClearPrematureDreamState(
            false, true, 2, 2, 10, true), Is.False);
    }

    [Test]
    public void V5SelectedUnknownReplyRepairsTheMissingFreestyleInvite()
    {
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairSecondUnknownAfterHotReload(
                5, true, true, 1, 0, false),
            Is.True);
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairSecondUnknownAfterHotReload(
                6, true, true, 1, 0, false),
            Is.False,
            "v6 persists reveal progress and must resume instead of skipping it.");
        Assert.That(
            ChapterOneStoryPolicy.ShouldRepairSecondUnknownAfterHotReload(
                5, true, true, 0, -1, false),
            Is.False,
            "An unanswered conversation must not be auto-completed.");
    }

    [Test]
    public void ProducerFeatCommitsFromEitherReleaseExitButton()
    {
        Assert.That(
            ChapterOneStoryPolicy.ShouldCommitCareerCheckpointAfterRelease(
                false, true, true),
            Is.True,
            "MAKE ANOTHER must not discard a completed FEAT checkpoint.");
        Assert.That(
            ChapterOneStoryPolicy.ShouldCommitCareerCheckpointAfterRelease(
                false, false, true),
            Is.True,
            "A hot reload must not let a lost free-session flag discard FEAT.");
        Assert.That(
            ChapterOneStoryPolicy.ShouldCommitCareerCheckpointAfterRelease(
                true, true, true),
            Is.True);
        Assert.That(
            ChapterOneStoryPolicy.ShouldCommitCareerCheckpointAfterRelease(
                false, false, false),
            Is.False);
    }

    [Test]
    public void ActiveFreestyleSessionResumesInsteadOfReturningToHeartbreak()
    {
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            16, true, false, true, 0, false, false, true), Is.True);
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            16, false, false, true, 0, false, false, true), Is.False,
            "A current save must respect an intentional return to the studio.");
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            16, true, true, true, 0, false, false, true), Is.False,
            "A completed appearance must advance to TRACK 05.");
    }

    [Test]
    public void V15AcceptedFreestyleInviteRepairsWithoutReplayingHeartbreak()
    {
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            15, false, false, true, 0, false, false, true), Is.True);
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            15, false, false, true, 0, true, false, true), Is.False,
            "An invitation still waiting for acceptance is not an active session.");
        Assert.That(ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
            15, false, false, true, 0, false, false, false), Is.False,
            "A contradictory save must never bypass story prerequisites.");
    }

    private static void AssertStep(ChapterOneStoryProgress progress,
        ChapterOneStoryStep expected)
    {
        Assert.That(ChapterOneStoryPolicy.NextStep(progress), Is.EqualTo(expected));
    }

    private static ChapterOneStoryProgress BeforeFreestyle()
    {
        return new ChapterOneStoryProgress
        {
            stillAliveComplete = true,
            newDrumKitUnlocked = true,
            streetStoryComplete = true,
            firstUnknownContactComplete = true,
            producerFeatComplete = true,
            dreamComplete = true,
            dissBattleComplete = true,
            heartbreakComplete = true,
            secondUnknownContactComplete = true
        };
    }

    private static ChapterOneStoryProgress Without(
        ChapterOneStoryProgress progress, int milestone)
    {
        switch (milestone)
        {
            case 0: progress.stillAliveComplete = false; break;
            case 1: progress.newDrumKitUnlocked = false; break;
            case 2: progress.streetStoryComplete = false; break;
            case 3: progress.firstUnknownContactComplete = false; break;
            case 4: progress.producerFeatComplete = false; break;
            case 5: progress.dreamComplete = false; break;
            case 6: progress.dissBattleComplete = false; break;
            case 7: progress.heartbreakComplete = false; break;
            case 8: progress.secondUnknownContactComplete = false; break;
        }
        return progress;
    }
}
