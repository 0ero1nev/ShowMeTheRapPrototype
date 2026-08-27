using NUnit.Framework;
using UnityEngine;

public sealed class ViralMomentTimingPolicyTests
{
    private const float PerfectWindow = .18f;
    private const float GoodWindow = .42f;
    private const float BadWindow = .72f;

    [TestCase(-2f, false)]
    [TestCase(-.73f, false)]
    [TestCase(-.72f, true)]
    [TestCase(0f, true)]
    [TestCase(.42f, true)]
    public void CardClickBecomesTimingInputAtTheMoment(float delta,
        bool expected)
    {
        Assert.AreEqual(expected,
            ViralMomentTimingPolicy.CardClickAttemptsTiming(delta,
                BadWindow));
    }

    [Test]
    public void NodeAtJudgeLineIsAlwaysPerfect()
    {
        Assert.AreEqual(ViralMomentTimingDecision.Perfect,
            ViralMomentTimingPolicy.Evaluate(0f, PerfectWindow,
                GoodWindow, BadWindow));
    }

    [Test]
    public void EarlyBeatBeforeMomentDoesNotConsumeResponse()
    {
        Assert.AreEqual(ViralMomentTimingDecision.TooEarly,
            ViralMomentTimingPolicy.Evaluate(-2.3f, PerfectWindow,
                GoodWindow, BadWindow));
    }

    [TestCase(-.18f, ViralMomentTimingDecision.Perfect)]
    [TestCase(.18f, ViralMomentTimingDecision.Perfect)]
    [TestCase(-.42f, ViralMomentTimingDecision.Good)]
    [TestCase(.42f, ViralMomentTimingDecision.Good)]
    [TestCase(-.72f, ViralMomentTimingDecision.Bad)]
    [TestCase(.72f, ViralMomentTimingDecision.Bad)]
    [TestCase(.73f, ViralMomentTimingDecision.Miss)]
    public void TimingBandsMatchVisibleMomentWindow(float delta,
        ViralMomentTimingDecision expected)
    {
        Assert.AreEqual(expected, ViralMomentTimingPolicy.Evaluate(delta,
            PerfectWindow, GoodWindow, BadWindow));
    }

    [TestCase("Audio/Freestyle/Reactions/success_crowd_hit")]
    [TestCase("Audio/Freestyle/Reactions/success_radio_spark")]
    [TestCase("Audio/Freestyle/Reactions/fail_missed_word")]
    [TestCase("Audio/Freestyle/Reactions/fail_vinyl_drop")]
    public void AuthoredTimingFeedbackClipIsAvailable(string resourcePath)
    {
        Assert.IsNotNull(Resources.Load<AudioClip>(resourcePath),
            resourcePath);
    }
}
