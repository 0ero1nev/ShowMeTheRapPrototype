using System;
using System.Linq;
using NUnit.Framework;

public sealed class HeartbreakReviewPolicyTests
{
    [TestCase(91, 88f, 76f, 58f, 20f, 10f, true,
        HeartbreakReviewTier.Heartbroken)]
    [TestCase(68, 78f, 62f, 55f, 20f, 10f, true,
        HeartbreakReviewTier.Okay)]
    [TestCase(90, 90f, 35f, 72f, 20f, 10f, true,
        HeartbreakReviewTier.TooHappy)]
    [TestCase(92, 92f, 80f, 55f, 18f, 75f, true,
        HeartbreakReviewTier.Weird)]
    [TestCase(25, 20f, 30f, 80f, 85f, 10f, true,
        HeartbreakReviewTier.Weird)]
    public void FirstChapterSongSignalsSelectTheListenerReaction(int score,
        float relevance, float darkness, float energy, float chaos,
        float weirdness, bool moodEvidence, HeartbreakReviewTier expected)
    {
        Assert.AreEqual(expected, HeartbreakReviewPolicy.Evaluate(
            new HeartbreakReviewSignals(score, relevance, darkness, energy,
                chaos, weirdness, moodEvidence)));
    }

    [Test]
    public void MissingMoodMetadataDoesNotInventAHappyVerdict()
    {
        Assert.AreEqual(HeartbreakReviewTier.Okay,
            HeartbreakReviewPolicy.Evaluate(new HeartbreakReviewSignals(
                70, 75f, 0f, 90f, 20f, 10f, false)));
    }

    [Test]
    public void EveryTierHasThreeBilingualChoicesAndResponses()
    {
        foreach (HeartbreakReviewTier tier in
                 Enum.GetValues(typeof(HeartbreakReviewTier)))
        {
            var opening = HeartbreakReviewDialogue.Opening(tier);
            var options = HeartbreakReviewDialogue.Options(tier);
            Assert.IsNotEmpty(opening);
            Assert.AreEqual(3, options.Length);
            Assert.IsTrue(opening.Concat(options).All(line =>
                !string.IsNullOrWhiteSpace(line.chinese) &&
                !string.IsNullOrWhiteSpace(line.english)));
            for (var choice = 0; choice < 3; choice++)
            {
                var response = HeartbreakReviewDialogue.Response(tier,
                    choice);
                Assert.IsNotEmpty(response);
                Assert.IsTrue(response.All(line =>
                    !string.IsNullOrWhiteSpace(line.chinese) &&
                    !string.IsNullOrWhiteSpace(line.english)));
            }
        }
    }

    [Test]
    public void BestReactionEndsWithAskingWhenToTextTheEx()
    {
        var response = HeartbreakReviewDialogue.Response(
            HeartbreakReviewTier.Heartbroken, 2);
        StringAssert.Contains("几点发", response.Last().chinese);
        StringAssert.Contains("What time", response.Last().english);
        Assert.Greater(response[1].delay, 1f);
        Assert.Greater(response[2].delay, 1f);
    }

    [Test]
    public void HappyAndWeirdRemainCharacterReactionsNotFailureStates()
    {
        StringAssert.Contains("走出来",
            HeartbreakReviewDialogue.Options(
                HeartbreakReviewTier.TooHappy)[0].chinese);
        StringAssert.Contains("abstract",
            HeartbreakReviewDialogue.Response(
                HeartbreakReviewTier.Weird, 1)[1].english.ToLowerInvariant());
    }
}
