using NUnit.Framework;

public sealed class LivePerformanceManagerTests
{
    private static LivehouseChartEvent Note(float time, string direction) =>
        new LivehouseChartEvent { time = time, direction = direction };

    private static bool HasNoteAt(LivePerformanceManager manager,
        float hitTime)
    {
        var notes = manager.Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
            if (notes[index].HitTime == hitTime)
                return true;
        return false;
    }

    [Test]
    public void JudgementWindowsIncludeTheirSpecifiedBoundaries()
    {
        var perfect = new LivePerformanceManager();
        perfect.Start(new[] { Note(1f, "up") }, 3f);
        Assert.AreEqual(LivehouseJudgement.Perfect,
            perfect.Judge(LivehouseDirection.Up, 1.1f));

        var good = new LivePerformanceManager();
        good.Start(new[] { Note(1f, "left") }, 3f);
        Assert.AreEqual(LivehouseJudgement.Good,
            good.Judge(LivehouseDirection.Left, 1.25f));
        Assert.AreEqual(LivePerformanceManager.PerfectScore, perfect.Score);
        Assert.AreEqual(LivePerformanceManager.GoodScore, good.Score);
    }

    [Test]
    public void NotesOutsideGoodWindowBecomeMisses()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[] { Note(1f, "down") }, 3f);

        manager.Update(1.251f);

        Assert.AreEqual(1, manager.MissCount);
        Assert.AreEqual(0, manager.Combo);
        Assert.IsTrue(manager.Spawner.Notes[0].Resolved);
    }

    [Test]
    public void EarlyWrongTimeInputHasImmediateMissFeedback()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[] { Note(2f, "right") }, 3f);

        Assert.AreEqual(LivehouseJudgement.Miss,
            manager.Judge(LivehouseDirection.Right, .5f));
        Assert.AreEqual(1, manager.MissCount);
        Assert.IsTrue(manager.Spawner.Notes[0].Resolved);
    }

    [Test]
    public void FiveHitsMakeAudienceCheerAndComboResetReturnsToIdle()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[]
        {
            Note(1f, "up"), Note(2f, "up"), Note(3f, "up"),
            Note(4f, "up"), Note(5f, "up"), Note(6f, "left")
        }, 8f);
        for (var time = 1; time <= 5; time++)
            manager.Judge(LivehouseDirection.Up, time);

        Assert.AreEqual(5, manager.Combo);
        Assert.AreEqual(AudienceReactionState.Cheer,
            manager.Audience.State);

        manager.Judge(LivehouseDirection.Right, 6f);
        Assert.AreEqual(0, manager.Combo);
        Assert.AreEqual(AudienceReactionState.Idle,
            manager.Audience.State);
    }

    [Test]
    public void ThreeConsecutiveMissesMakeAudienceBored()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[]
        {
            Note(1f, "up"), Note(2f, "left"), Note(3f, "right")
        }, 5f);

        manager.Update(1.3f);
        manager.Update(2.3f);
        manager.Update(3.3f);

        Assert.AreEqual(3, manager.MissCount);
        Assert.AreEqual(AudienceReactionState.Bored,
            manager.Audience.State);
    }

    [Test]
    public void SpawnerUsesLeadTimeAndRejectsInvalidChartEntries()
    {
        var spawner = new ArrowSpawner(2f);
        spawner.Load(new[]
        {
            Note(2.5f, "right"), Note(-1f, "up"),
            Note(3f, "sideways"), Note(12f, "left")
        }, 10f);

        Assert.AreEqual(1, spawner.Notes.Count);
        spawner.Advance(.49f);
        Assert.IsFalse(spawner.Notes[0].Spawned);
        spawner.Advance(.5f);
        Assert.IsTrue(spawner.Notes[0].Spawned);
    }

    [Test]
    public void DenseFixedChartIsThinnedAndRepeatsThroughTheWholeSong()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[]
        {
            Note(1f, "up"), Note(1.5f, "left"),
            Note(2f, "down"), Note(2.5f, "right")
        }, 8f);

        var uniqueBeatCount = 1;
        var hasChord = false;
        for (var index = 1; index < manager.Spawner.Notes.Count; index++)
        {
            if (manager.Spawner.Notes[index].HitTime !=
                manager.Spawner.Notes[index - 1].HitTime)
                uniqueBeatCount++;
            else
                hasChord = true;
        }

        Assert.AreEqual(6, uniqueBeatCount);
        Assert.IsTrue(hasChord);
        Assert.AreEqual(1f, manager.Spawner.Notes[0].HitTime);
        Assert.IsTrue(HasNoteAt(manager, 4f));
        Assert.IsTrue(HasNoteAt(manager, 7f));
    }

    [Test]
    public void ChordWaitsForBothDirectionsAndScoresAsOneBeat()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[]
        {
            Note(1f, "up"), Note(1f, "right")
        }, 3f);

        Assert.AreEqual(LivehouseJudgement.None,
            manager.Judge(new[] { LivehouseDirection.Up }, 1f));
        Assert.IsFalse(manager.Spawner.Notes[0].Resolved);
        Assert.AreEqual(LivehouseJudgement.Perfect,
            manager.Judge(new[]
            {
                LivehouseDirection.Up, LivehouseDirection.Right
            }, 1f));

        Assert.IsTrue(manager.Spawner.Notes[0].Resolved);
        Assert.IsTrue(manager.Spawner.Notes[1].Resolved);
        Assert.AreEqual(1, manager.Combo);
        Assert.AreEqual(1, manager.PerfectCount);
        Assert.AreEqual(450, manager.Score);
    }

    [Test]
    public void LongSongsGainFasterTravelAndLateDoubleNotes()
    {
        var manager = new LivePerformanceManager();
        manager.Start(new[]
        {
            Note(1f, "up"), Note(2f, "left"),
            Note(3f, "down"), Note(4f, "right")
        }, 40f);

        var hasLateChord = false;
        var notes = manager.Spawner.Notes;
        for (var index = 1; index < notes.Count; index++)
            if (notes[index].HitTime > 22f &&
                notes[index].HitTime == notes[index - 1].HitTime)
                hasLateChord = true;

        Assert.IsTrue(hasLateChord);
        Assert.That(notes[notes.Count - 1].LeadTime,
            Is.LessThan(notes[0].LeadTime));
    }

    [Test]
    public void LivehouseUpgradePurchaseDeductsCashAndRaisesLevel()
    {
        var data = new LivehouseData();
        var cash = 600;

        Assert.IsTrue(LivehouseUpgradeManager.BuyUpgrade(
            LivehouseUpgradeType.Stage, data, ref cash, 0, false,
            out var failure));

        Assert.AreEqual(LivehouseUpgradeFailure.None, failure);
        Assert.AreEqual(1, data.stageLevel);
        Assert.AreEqual(100, cash);
        Assert.AreEqual(110,
            LivehouseUpgradeManager.PerformanceIncome(data.stageLevel));
    }

    [Test]
    public void ProfessionalAndLegendaryStagesRequireReputationAndStory()
    {
        var data = new LivehouseData { stageLevel = 1 };
        var cash = 20000;
        Assert.IsFalse(LivehouseUpgradeManager.BuyUpgrade(
            LivehouseUpgradeType.Stage, data, ref cash, 199, true,
            out var fanFailure));
        Assert.AreEqual(LivehouseUpgradeFailure.NotEnoughFans, fanFailure);

        Assert.IsTrue(LivehouseUpgradeManager.BuyUpgrade(
            LivehouseUpgradeType.Stage, data, ref cash, 200, true,
            out _));
        Assert.IsFalse(LivehouseUpgradeManager.BuyUpgrade(
            LivehouseUpgradeType.Stage, data, ref cash, 5000, false,
            out var storyFailure));
        Assert.AreEqual(LivehouseUpgradeFailure.StoryLocked, storyFailure);
        Assert.AreEqual(2, data.stageLevel);
    }

    [Test]
    public void FameOneThousandUsesSeventyTwentyTenAudienceMix()
    {
        var mix = LivehouseAudienceReactionSystem.MixForFame(1000);

        Assert.AreEqual(70, mix.support);
        Assert.AreEqual(20, mix.neutral);
        Assert.AreEqual(10, mix.hater);
        Assert.AreEqual(100, mix.support + mix.neutral + mix.hater);
    }

    [Test]
    public void HatersIncreaseAgainAtLegendaryFame()
    {
        var rising = LivehouseAudienceReactionSystem.MixForFame(1000);
        var legendary = LivehouseAudienceReactionSystem.MixForFame(5000);

        Assert.Greater(legendary.hater, rising.hater);
        Assert.AreEqual(100,
            legendary.support + legendary.neutral + legendary.hater);
        Assert.Less(LivehouseAudienceReactionSystem.CommentInterval(5000),
            LivehouseAudienceReactionSystem.CommentInterval(10));
    }

    [Test]
    public void CumulativeMissesForceNegativeCrowdFeedback()
    {
        Assert.IsTrue(LivehouseAudienceReactionSystem.IsPoorPerformance(
            2, 1, 4));
        Assert.IsTrue(LivehouseAudienceReactionSystem.IsPoorPerformance(
            10, 5, 6));
        Assert.IsFalse(LivehouseAudienceReactionSystem.IsPoorPerformance(
            8, 2, 3));
    }
}
