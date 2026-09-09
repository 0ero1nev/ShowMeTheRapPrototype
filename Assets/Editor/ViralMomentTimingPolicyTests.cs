using NUnit.Framework;
using UnityEngine;

public sealed class ViralMomentTimingPolicyTests
{
    private const float PerfectWindow = .16f;
    private const float GoodWindow = .34f;
    private const float BadWindow = .58f;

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

    [TestCase(-.16f, ViralMomentTimingDecision.Perfect)]
    [TestCase(.16f, ViralMomentTimingDecision.Perfect)]
    [TestCase(-.34f, ViralMomentTimingDecision.Good)]
    [TestCase(.34f, ViralMomentTimingDecision.Good)]
    [TestCase(-.58f, ViralMomentTimingDecision.Bad)]
    [TestCase(.58f, ViralMomentTimingDecision.Bad)]
    [TestCase(.59f, ViralMomentTimingDecision.Miss)]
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
