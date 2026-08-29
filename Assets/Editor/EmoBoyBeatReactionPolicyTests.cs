using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class EmoBoyBeatReactionPolicyTests
{
    private static MusicFileData Beat(float emotion, float darkness,
        float energy, float chaos = 0f, float weirdness = 0f) =>
        new MusicFileData
        {
            type = MusicFileType.Beat,
            darkness = darkness,
            energy = energy,
            chaos = chaos,
            weirdness = weirdness,
            emoRapTraits = new EmoRapBeatTraits
            {
                guitar = 80f,
                emotion = emotion,
                bass = 80f
            }
        };

    [TestCase(90f, 78f, 55f, 0f, 0f,
        EmoBoyBeatReactionTier.Heartbroken)]
    [TestCase(70f, 60f, 55f, 0f, 0f,
        EmoBoyBeatReactionTier.Okay)]
    [TestCase(35f, 30f, 70f, 0f, 0f,
        EmoBoyBeatReactionTier.TooHappy)]
    [TestCase(90f, 80f, 55f, 0f, 75f,
        EmoBoyBeatReactionTier.Weird)]
    public void MusicalIdentitySelectsTheCharacterReaction(float emotion,
        float darkness, float energy, float chaos, float weirdness,
        EmoBoyBeatReactionTier expected)
    {
        Assert.AreEqual(expected, EmoBoyBeatReactionPolicy.Evaluate(
            Beat(emotion, darkness, energy, chaos, weirdness)));
    }

    [Test]
    public void HappyAndWeirdAreOutcomesNotAutomaticTaskFailures()
    {
        var moodMissing = new EmoRapBeatReview
            { guitar = true, emotion = false, bass = true };
        Assert.IsTrue(EmoBoyBeatReactionPolicy.CanComplete(moodMissing,
            EmoBoyBeatReactionTier.TooHappy));
        Assert.IsTrue(EmoBoyBeatReactionPolicy.CanComplete(moodMissing,
            EmoBoyBeatReactionTier.Weird));
        Assert.IsFalse(EmoBoyBeatReactionPolicy.CanComplete(moodMissing,
            EmoBoyBeatReactionTier.Okay));

        moodMissing.guitar = false;
        Assert.IsFalse(EmoBoyBeatReactionPolicy.CanComplete(moodMissing,
            EmoBoyBeatReactionTier.TooHappy));
        moodMissing.guitar = true;
        moodMissing.bass = false;
        Assert.IsFalse(EmoBoyBeatReactionPolicy.CanComplete(moodMissing,
            EmoBoyBeatReactionTier.Weird));
    }

    [Test]
    public void EveryTierHasThreeBilingualRepliesAndResponses()
    {
        foreach (EmoBoyBeatReactionTier tier in
                 Enum.GetValues(typeof(EmoBoyBeatReactionTier)))
        {
            var opening = EmoBoyBeatReactionDialogue.Opening(tier);
            var options = EmoBoyBeatReactionDialogue.Options(tier);
            Assert.IsNotEmpty(opening);
            Assert.AreEqual(3, options.Length);
            for (var choice = 0; choice < 3; choice++)
                Assert.IsNotEmpty(
                    EmoBoyBeatReactionDialogue.Response(tier, choice));
            Assert.IsTrue(opening.Concat(options).All(line =>
                !string.IsNullOrWhiteSpace(line.chinese) &&
                !string.IsNullOrWhiteSpace(line.english)));
        }
    }

    [Test]
    public void StrongestReactionUsesTextingTheExInsteadOfASystemGrade()
    {
        var response = EmoBoyBeatReactionDialogue.Response(
            EmoBoyBeatReactionTier.Heartbroken, 2);
        StringAssert.Contains("几点发", response.Last().chinese);
        StringAssert.Contains("What time", response.Last().english);
    }

    [Test]
    public void ReactionChoiceAndTypingCheckpointSurviveSerialization()
    {
        var state = new EmoBoyRequestState
        {
            unlocked = true,
            accepted = true,
            step = EmoBoyDialogue.ChoiceCount,
            revealCount = 0
        };
        for (var index = 0; index < state.choices.Length; index++)
            state.choices[index] = 0;
        state.revealCount = state.CurrentLines().Length;
        Assert.IsTrue(state.CompleteBeat("happy", "happy.wav",
            EmoBoyBeatReactionTier.TooHappy));
        state.beatReactionRevealCount =
            EmoBoyBeatReactionDialogue.Opening(
                EmoBoyBeatReactionTier.TooHappy).Length;
        state.beatReactionChoice = 2;
        state.beatReactionResponseRevealCount = 1;

        var restored = JsonUtility.FromJson<EmoBoyRequestState>(
            JsonUtility.ToJson(state));
        restored.Normalize(true);

        Assert.AreEqual((int)EmoBoyBeatReactionTier.TooHappy,
            restored.beatReactionTier);
        Assert.AreEqual(2, restored.beatReactionChoice);
        Assert.AreEqual(1, restored.beatReactionResponseRevealCount);
    }
}
