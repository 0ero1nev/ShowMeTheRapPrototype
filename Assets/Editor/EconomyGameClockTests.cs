using NUnit.Framework;

public sealed class EconomyGameClockTests
{
    [Test]
    public void NewClockDisplaysDayOne()
    {
        var clock = new EconomyGameClock();

        Assert.AreEqual(1, clock.CurrentDayNumber);
    }

    [Test]
    public void ThreeHundredUnscaledSecondsAdvanceOneGameDay()
    {
        var clock = new EconomyGameClock();

        clock.Advance(300f, 300f, true);

        Assert.AreEqual(1f, clock.CurrentGameDay, .0001f);
        Assert.AreEqual(2, clock.CurrentDayNumber);
    }

    [Test]
    public void PausedClockDoesNotAdvance()
    {
        var clock = new EconomyGameClock();
        clock.Restore(4.25f);

        clock.Advance(300f, 300f, false);

        Assert.AreEqual(4.25f, clock.CurrentGameDay, .0001f);
    }

    [Test]
    public void RestoringSaveDoesNotAddOfflineTime()
    {
        var clock = new EconomyGameClock();

        clock.Restore(12.5f);

        Assert.AreEqual(12.5f, clock.CurrentGameDay, .0001f);
    }
}
