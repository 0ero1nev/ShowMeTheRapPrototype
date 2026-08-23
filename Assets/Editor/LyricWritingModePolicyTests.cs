using NUnit.Framework;

public sealed class LyricWritingModePolicyTests
{
    [Test]
    public void StandaloneFreeSessionUsesFeatStyleWritingInteraction()
    {
        Assert.That(LyricWritingModePolicy.UsesThemeWordContinuation(
            true, false, false), Is.True);
        Assert.That(LyricWritingModePolicy.IsStandaloneFreeSession(
            true, false, false), Is.True);
    }

    [Test]
    public void ProducerFeatKeepsTheSameWritingInteractionWithoutBecomingFree()
    {
        Assert.That(LyricWritingModePolicy.UsesThemeWordContinuation(
            true, true, false), Is.True);
        Assert.That(LyricWritingModePolicy.IsStandaloneFreeSession(
            true, true, false), Is.False);
    }

    [Test]
    public void FixedTasksAndDissDoNotEnterThemeWordContinuation()
    {
        Assert.That(LyricWritingModePolicy.UsesThemeWordContinuation(
            false, false, false), Is.False);
        Assert.That(LyricWritingModePolicy.UsesThemeWordContinuation(
            true, false, true), Is.False);
        Assert.That(LyricWritingModePolicy.IsStandaloneFreeSession(
            true, false, true), Is.False);
    }
}
