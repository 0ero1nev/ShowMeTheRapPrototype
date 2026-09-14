using System.Linq;
using NUnit.Framework;

public sealed class NovaRadioStoryTests
{
    [Test]
    public void DirectMessageMatchesTheAuthoredBilingualExchange()
    {
        var lines = NovaRadioDialogue.DirectMessages();
        Assert.AreEqual(8, lines.Length);
        Assert.AreEqual("yo 小孩", lines[0].chinese);
        Assert.AreEqual("yo, kid", lines[0].english);
        Assert.AreEqual(NovaRadioDialogue.Speaker.Player, lines[2].speaker);
        Assert.AreEqual("Feya's back too?", lines[4].english);
        Assert.AreEqual("带她来我电台", lines[6].chinese);
        Assert.AreEqual("wanna see if she's still got the guts to face me",
            lines[7].english);
    }

    [Test]
    public void RadioAppearancePreservesNovaFeyaAndPlayerSpeakers()
    {
        var lines = NovaRadioDialogue.RadioAppearance();
        Assert.AreEqual(11, lines.Length);
        Assert.AreEqual(7, lines.Count(line =>
            line.speaker == NovaRadioDialogue.Speaker.Nova));
        Assert.AreEqual(3, lines.Count(line =>
            line.speaker == NovaRadioDialogue.Speaker.Feya));
        Assert.AreEqual(1, lines.Count(line =>
            line.speaker == NovaRadioDialogue.Speaker.Player));
        Assert.AreEqual("Welcome to the show where a former rapper pays rent by talking.",
            lines[0].english);
        Assert.AreEqual("你以前还说要当 rapper。", lines[8].chinese);
        Assert.AreEqual("Next question.", lines[10].english);
    }

    [Test]
    public void StoryDoesNotAutoUnlockAfterACompletedEmoRapDelivery()
    {
        Assert.IsFalse(NovaRadioStoryPolicy.ShouldUnlock(false, false));
        Assert.IsFalse(NovaRadioStoryPolicy.ShouldUnlock(true, false));
        Assert.IsFalse(NovaRadioStoryPolicy.ShouldUnlock(true, true));
    }

    [Test]
    public void SaveStateNormalizationClampsRevealAndDerivesCompletion()
    {
        var state = new NovaRadioStoryState
        {
            unlocked = true,
            unread = true,
            radioStarted = true,
            revealCount = 999
        };
        state.Normalize();
        Assert.AreEqual(NovaRadioDialogue.RadioAppearance().Length,
            state.revealCount);
        Assert.IsTrue(state.complete);

        state.unlocked = false;
        state.Normalize();
        Assert.IsFalse(state.unread || state.radioStarted || state.complete);
        Assert.Zero(state.revealCount);
    }
}
