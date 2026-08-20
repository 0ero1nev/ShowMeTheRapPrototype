using NUnit.Framework;

public sealed class ChapterOneStoryPolicyTests
{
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
        AssertStep(progress, ChapterOneStoryStep.Freestyle);
        progress.freestyleComplete = true;
        AssertStep(progress, ChapterOneStoryStep.SecondUnknownContact);
        progress.secondUnknownContactComplete = true;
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
            Without(complete, 6), Without(complete, 7)
        };
        foreach (var incomplete in cases)
            Assert.That(ChapterOneStoryPolicy.CanUnlockFreestyle(incomplete),
                Is.False);
    }

    [Test]
    public void CompletingHeartbreakDoesNotSkipFreestyleOrSecondUnknownChat()
    {
        var progress = BeforeFreestyle();
        AssertStep(progress, ChapterOneStoryStep.Freestyle);
        progress.freestyleComplete = true;
        AssertStep(progress, ChapterOneStoryStep.SecondUnknownContact);
        progress.secondUnknownContactComplete = true;
        AssertStep(progress, ChapterOneStoryStep.Track05);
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
            heartbreakComplete = true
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
        }
        return progress;
    }
}
