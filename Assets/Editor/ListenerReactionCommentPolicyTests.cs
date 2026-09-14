using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class ListenerReactionCommentPolicyTests
{
    [Test]
    public void ReactionPoolContainsAtLeastOneHundredCompleteBilingualComments()
    {
        var asset = Resources.Load<TextAsset>(
            ListenerReactionCommentPolicy.ResourcePath);
        Assert.NotNull(asset);
        var entries = ListenerReactionCommentPolicy.Parse(asset.text);

        Assert.That(entries.Count, Is.InRange(100, 150));
        Assert.That(entries.Select(entry => entry.id).Distinct().Count(),
            Is.EqualTo(entries.Count));
        Assert.That(entries.Any(entry => entry.zh.Contains("{")), Is.False);
        Assert.That(entries.Any(entry => entry.en.Contains("{")), Is.False);
    }

    [Test]
    public void ChineseReactionPoolAvoidsKnownLiteralTranslationPhrases()
    {
        var asset = Resources.Load<TextAsset>(
            ListenerReactionCommentPolicy.ResourcePath);
        Assert.NotNull(asset);
        var entries = ListenerReactionCommentPolicy.Parse(asset.text);
        var chinese = string.Join("\n", entries.Select(entry => entry.zh));

        foreach (var phrase in new[]
                 {
                     "前面没想到会到这里",
                     "这下来了",
                     "后面没跟上",
                     "我需要别人一起判断",
                     "这首现在听不太合适"
                 })
            StringAssert.DoesNotContain(phrase, chinese);

        Assert.That(entries.Single(entry =>
            entry.id == "reaction_surprised_06").zh,
            Is.EqualTo("没想到后面突然来这一段"));
        Assert.That(entries.Single(entry =>
            entry.id == "reaction_hype_02").zh,
            Is.EqualTo("这段终于炸起来了"));
        Assert.That(entries.Single(entry =>
            entry.id == "reaction_rough_03").zh,
            Is.EqualTo("后半段开始听不明白了"));
    }

    [Test]
    public void CatchyRaisesReplayAndHookedFrequency()
    {
        var baseline = Profile();
        var catchy = Profile(AudienceTraitId.Catchy, 90f);
        var baselineCount = CountTags(baseline, ListenerReactionTag.Replay,
            ListenerReactionTag.Hooked);
        var catchyCount = CountTags(catchy, ListenerReactionTag.Replay,
            ListenerReactionTag.Hooked);

        Assert.That(catchyCount, Is.GreaterThan(baselineCount * 1.25f));
    }

    [Test]
    public void OvercompressedRaisesRoughAndDislikeWithoutTechnicalDiagnosis()
    {
        var baseline = Profile();
        var compressed = Profile(AudienceTraitId.OvercompressedMix, 90f);
        var baselineCount = CountTags(baseline, ListenerReactionTag.Rough,
            ListenerReactionTag.Dislike);
        var compressedCount = CountTags(compressed, ListenerReactionTag.Rough,
            ListenerReactionTag.Dislike);

        Assert.That(compressedCount, Is.GreaterThan(baselineCount * 1.15f));
        var text = string.Join("\n", Enumerable.Range(0, 500)
            .SelectMany(seed => ListenerReactionCommentPolicy.Generate(
                6, compressed, "B", false, seed))
            .Select(reaction => reaction.text)).ToLowerInvariant();
        foreach (var forbidden in new[] { "dynamic range", "动态范围",
                     "compression ratio", "压缩比", "transient", "瞬态",
                     "frequency masking", "频率掩蔽" })
            StringAssert.DoesNotContain(forbidden, text);
    }

    [Test]
    public void StrangeVocalRaisesWeirdConfusedAndFunnyFrequency()
    {
        var baseline = Profile();
        var strange = Profile(AudienceTraitId.StrangeVocal, 90f);
        var baselineCount = CountTags(baseline, ListenerReactionTag.Weird,
            ListenerReactionTag.Confused, ListenerReactionTag.Funny);
        var strangeCount = CountTags(strange, ListenerReactionTag.Weird,
            ListenerReactionTag.Confused, ListenerReactionTag.Funny);

        Assert.That(strangeCount, Is.GreaterThan(baselineCount * 1.18f));
    }

    [Test]
    public void OneReleaseHasUniqueIdsBoundedFamiliesAndLowInformation()
    {
        var comments = ListenerReactionCommentPolicy.Generate(8,
            Profile(AudienceTraitId.ChaoticMix, 85f), "C", false, 91);

        Assert.That(comments, Has.Count.EqualTo(8));
        Assert.That(comments.Select(item => item.reactionPoolId).Distinct().Count(),
            Is.EqualTo(8));
        Assert.That(comments.GroupBy(item => item.reactionFamily)
            .Max(group => group.Count()),
            Is.LessThanOrEqualTo(ListenerReactionCommentPolicy.FamilyLimit));
        Assert.That(comments.Count(item => item.lowInformationReaction),
            Is.GreaterThanOrEqualTo(4));
        Assert.That(comments.Count(item => item.technicalReaction),
            Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void GradeOnlyBiasesSentimentAndNeverMakesItImpossible()
    {
        var profile = Profile();
        var dPositive = 0;
        var aNegative = 0;
        for (var seed = 0; seed < 1000; seed++)
        {
            var d = ListenerReactionCommentPolicy.Generate(1, profile, "D",
                false, seed)[0].listenerReactionTag;
            var a = ListenerReactionCommentPolicy.Generate(1, profile, "A",
                false, seed)[0].listenerReactionTag;
            if (ListenerReactionCommentPolicy.IsPositiveTag(d)) dPositive++;
            if (ListenerReactionCommentPolicy.IsNegativeTag(a)) aNegative++;
        }

        Assert.That(dPositive, Is.GreaterThan(0));
        Assert.That(aNegative, Is.GreaterThan(0));
        Assert.That(dPositive, Is.LessThan(500));
        Assert.That(aNegative, Is.LessThan(500));
    }

    [Test]
    public void MissingVocalRejectsVocalAndLyricEntries()
    {
        var profile = Profile(AudienceTraitId.StrongStory, 90f);
        profile.hasAudibleVocal = false;
        profile.traits.Add(new AudiencePerceivedTrait
        {
            id = AudienceTraitId.BeatOnly,
            salience = 100f
        });
        for (var seed = 0; seed < 250; seed++)
        foreach (var reaction in ListenerReactionCommentPolicy.Generate(
                     8, profile, "C", false, seed))
        {
            Assert.That(reaction.listenerReactionTag,
                Is.Not.EqualTo(ListenerReactionTag.LyricCaught));
            foreach (var forbidden in new[]
                     { "vocal delivery", "歌词这句", "唱法", "Flow" })
                StringAssert.DoesNotContain(forbidden, reaction.text);
        }
    }

    [Test]
    public void GenerationIsDeterministicAndDoesNotNeedAi()
    {
        var profile = Profile(AudienceTraitId.Catchy, 84f);
        profile.traits.Add(new AudiencePerceivedTrait
        {
            id = AudienceTraitId.StrangeVocal,
            salience = 77f
        });

        var first = ListenerReactionCommentPolicy.Generate(8, profile, "B",
            false, 177);
        var second = ListenerReactionCommentPolicy.Generate(8, profile, "B",
            false, 177);

        CollectionAssert.AreEqual(first.Select(Describe).ToArray(),
            second.Select(Describe).ToArray());
    }

    private static int CountTags(AudiencePerception profile,
        params ListenerReactionTag[] tags)
    {
        var selected = new HashSet<ListenerReactionTag>(tags);
        var count = 0;
        for (var seed = 0; seed < 500; seed++)
            count += ListenerReactionCommentPolicy.Generate(6, profile, "B",
                false, seed).Count(item =>
                selected.Contains(item.listenerReactionTag));
        return count;
    }

    private static AudiencePerception Profile(AudienceTraitId? trait = null,
        float salience = 0f)
    {
        var profile = new AudiencePerception
        {
            presenceEvidenceProvided = true,
            hasAudibleVocal = true,
            hasBeat = true,
            audibleBeatElementCount = 2,
            hasMultipleAudibleElements = true
        };
        if (trait.HasValue)
            profile.traits.Add(new AudiencePerceivedTrait
            {
                id = trait.Value,
                salience = salience
            });
        return profile;
    }

    private static string Describe(CommentReaction reaction) =>
        reaction.listenerReactionTag + "|" + reaction.reactionPoolId + "|" +
        reaction.identity + "|" + reaction.text + "|" +
        reaction.contrarianReaction;
}
