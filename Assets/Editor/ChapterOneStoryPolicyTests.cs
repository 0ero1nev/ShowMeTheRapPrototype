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
