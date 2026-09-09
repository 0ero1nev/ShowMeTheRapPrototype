using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class ReleaseBossReviewPolicyTests
{
    [Test]
    public void AuthoredPoolContainsEveryRequestedCategoryAndBothLanguages()
    {
        var asset = Resources.Load<TextAsset>(
            ReleaseBossReviewPolicy.ResourcePath);
        Assert.That(asset, Is.Not.Null);
        var entries = ReleaseBossReviewPolicy.Parse(asset.text);
        var required = new[]
        {
            "overall_good", "overall_average", "vocal_good", "vocal_bad",
            "beat_good", "beat_bad", "lyrics_good", "lyrics_bad",
            "mix_chaos", "overall_bad", "vocal_good_beat_bad",
            "beat_good_vocal_bad", "lyrics_good_other_average",
            "all_excellent", "odd"
        };

        Assert.That(entries.Count, Is.GreaterThan(100));
        foreach (var category in required)
            Assert.That(entries.Any(entry => entry.category == category),
                Is.True, category);
        Assert.That(entries.All(entry =>
            !string.IsNullOrWhiteSpace(entry.zh) &&
            !string.IsNullOrWhiteSpace(entry.en)), Is.True);
    }

    [Test]
    public void VocalGoodBeatBadCombinationWinsOverOverallGrade()
    {
        var category = ReleaseBossReviewPolicy.CategoryFor(
            new ReleaseBossReviewInput
            {
                vocalScore = 82,
                beatScore = 41,
                lyricScore = 76,
                lyricScoreAvailable = true,
                overallScore = 64,
                mixChaos = 18,
                seed = 4
            });

        Assert.That(category, Is.EqualTo("vocal_good_beat_bad"));
    }

    [Test]
    public void ExtremeChaosWinsBeforeOrdinaryScoreComment()
    {
        var category = ReleaseBossReviewPolicy.CategoryFor(
            new ReleaseBossReviewInput
            {
                vocalScore = 84,
                beatScore = 81,
                lyricScore = 78,
                lyricScoreAvailable = true,
                overallScore = 82,
                mixChaos = 76,
                seed = 2
            });

        Assert.That(category, Is.EqualTo("mix_chaos"));
    }

    [Test]
    public void CooldownExcludesRecentlyUsedLineWhenAlternativesExist()
    {
        var input = new ReleaseBossReviewInput
        {
            vocalScore = 60,
            beatScore = 60,
            lyricScore = 60,
            lyricScoreAvailable = true,
            overallScore = 60,
            mixChaos = 10,
            seed = 31
        };
        var first = ReleaseBossReviewPolicy.Select(input);
        var second = ReleaseBossReviewPolicy.Select(input,
            new HashSet<string> { first.id });

        Assert.That(second, Is.Not.Null);
        Assert.That(second.id, Is.Not.EqualTo(first.id));
    }

    [Test]
    public void TwoPartSpeakerCheckStaysInOneEntry()
    {
        var entry = ReleaseBossReviewPolicy.Entries.Single(item =>
            item.id == "mix_chaos_10");

        StringAssert.Contains("\n", entry.zh);
        StringAssert.Contains("\n", entry.en);
    }

    [Test]
    public void PoolContainsNoProductionStageDirections()
    {
        var banned = new[] { "重录", "再改", "留这一版", "re-record",
            "record it again", "keep this version" };
        foreach (var entry in ReleaseBossReviewPolicy.Entries)
            foreach (var phrase in banned)
            {
                StringAssert.DoesNotContain(phrase, entry.zh);
                StringAssert.DoesNotContain(phrase, entry.en.ToLowerInvariant());
            }
    }
}
