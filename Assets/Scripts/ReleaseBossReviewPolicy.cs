using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class ReleaseBossReviewEntry
{
    public string id;
    public string category;
    public int weight;
    public string zh;
    public string en;
}

[Serializable]
public sealed class ReleaseBossReviewInput
{
    public int vocalScore;
    public int beatScore;
    public int lyricScore;
    public bool lyricScoreAvailable;
    public int overallScore;
    public float mixChaos;
    public int seed;
}

/// <summary>
/// Chooses one short, post-release boss reaction from authored copy. Category
/// selection follows the evidence before overall grade: strong mixed outcomes
/// and chaotic mixes win, then a minority of releases get a specific note or
/// odd aside, and the rest receive an ordinary overall reaction.
/// </summary>
public static class ReleaseBossReviewPolicy
{
    public const string ResourcePath = "Data/release_boss_review_pool";

    private const string OverallGood = "overall_good";
    private const string OverallAverage = "overall_average";
    private const string VocalGood = "vocal_good";
    private const string VocalBad = "vocal_bad";
    private const string BeatGood = "beat_good";
    private const string BeatBad = "beat_bad";
    private const string LyricsGood = "lyrics_good";
    private const string LyricsBad = "lyrics_bad";
    private const string MixChaos = "mix_chaos";
    private const string OverallBad = "overall_bad";
    private const string VocalGoodBeatBad = "vocal_good_beat_bad";
    private const string BeatGoodVocalBad = "beat_good_vocal_bad";
    private const string LyricsGoodOtherAverage =
        "lyrics_good_other_average";
    private const string AllExcellent = "all_excellent";
    private const string Odd = "odd";

    private static List<ReleaseBossReviewEntry> cachedEntries;

    public static IReadOnlyList<ReleaseBossReviewEntry> Entries
    {
        get
        {
            if (cachedEntries != null) return cachedEntries;
            var asset = Resources.Load<TextAsset>(ResourcePath);
            cachedEntries = Parse(asset != null ? asset.text : "");
            return cachedEntries;
        }
    }

    public static List<ReleaseBossReviewEntry> Parse(string text)
    {
        var result = new List<ReleaseBossReviewEntry>();
        if (string.IsNullOrWhiteSpace(text)) return result;
        var lines = text.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in lines)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("#"))
                continue;
            var cells = raw.Split('|');
            if (cells.Length != 5 || cells[0].Trim() == "id") continue;
            int weight;
            if (!int.TryParse(cells[2].Trim(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out weight))
                weight = 1;
            var entry = new ReleaseBossReviewEntry
            {
                id = cells[0].Trim(),
                category = cells[1].Trim().ToLowerInvariant(),
                weight = Math.Max(1, weight),
                zh = Decode(cells[3]),
                en = Decode(cells[4])
            };
            if (entry.id.Length > 0 && entry.category.Length > 0 &&
                entry.zh.Length > 0 && entry.en.Length > 0)
                result.Add(entry);
        }
        return result;
    }

    public static ReleaseBossReviewEntry Select(ReleaseBossReviewInput input,
        ISet<string> excludedIds = null)
    {
        if (input == null) return null;
        var category = CategoryFor(input);
        var categories = new[]
        {
            category,
            GradeComedyCategoryFor(input.overallScore)
        };
        var selected = PickWeighted(Entries, categories, input.seed,
            excludedIds);
        if (selected == null && excludedIds != null)
            selected = PickWeighted(Entries, categories, input.seed, null);
        if (selected != null) return selected;
        return PickWeighted(Entries, new[] { OverallAverage }, input.seed,
            null);
    }

    public static ReleaseBossReviewEntry Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return Entries.FirstOrDefault(entry => string.Equals(entry.id, id,
            StringComparison.OrdinalIgnoreCase));
    }

    public static string Localized(ReleaseBossReviewEntry entry, bool english)
    {
        if (entry == null) return "";
        return english ? entry.en : entry.zh;
    }

    public static string CategoryFor(ReleaseBossReviewInput input)
    {
        var vocalGood = input.vocalScore >= 72;
        var vocalBad = input.vocalScore >= 0 && input.vocalScore < 50;
        var beatGood = input.beatScore >= 70;
        var beatBad = input.beatScore >= 0 && input.beatScore < 58;
        var lyricGood = input.lyricScoreAvailable && input.lyricScore >= 72;
        var lyricBad = input.lyricScoreAvailable && input.lyricScore < 48;

        if (vocalGood && beatGood &&
            (!input.lyricScoreAvailable || input.lyricScore >= 78) &&
            input.overallScore >= 82 && input.mixChaos < 35f)
            return AllExcellent;
        if (input.mixChaos >= 55f)
            return MixChaos;
        if (vocalGood && beatBad)
            return VocalGoodBeatBad;
        if (beatGood && vocalBad)
            return BeatGoodVocalBad;
        if (lyricGood && input.vocalScore < 72 && input.beatScore < 70)
            return LyricsGoodOtherAverage;
        if (input.overallScore < 35 && vocalBad && beatBad)
            return OverallBad;

        // Most lines stay plain. About one release in ten gets a harmless odd
        // aside and another two in ten gets a score-specific observation.
        var modeRoll = PositiveMod(StableHash("mode", input.seed), 100);
        if (modeRoll < 10 && input.overallScore >= 35 &&
            input.overallScore < 88)
            return Odd;
        if (modeRoll < 30)
        {
            var specific = StrongestSpecificCategory(input, vocalGood,
                vocalBad, beatGood, beatBad, lyricGood, lyricBad);
            if (!string.IsNullOrEmpty(specific)) return specific;
        }

        if (input.overallScore >= 75) return OverallGood;
        if (input.overallScore < 35) return OverallBad;
        return OverallAverage;
    }

    private static string StrongestSpecificCategory(
        ReleaseBossReviewInput input, bool vocalGood, bool vocalBad,
        bool beatGood, bool beatBad, bool lyricGood, bool lyricBad)
    {
        var bestDistance = -1;
        var category = "";
        Consider(vocalGood, input.vocalScore - 71, VocalGood,
            ref bestDistance, ref category);
        Consider(vocalBad, 50 - input.vocalScore, VocalBad,
            ref bestDistance, ref category);
        Consider(beatGood, input.beatScore - 69, BeatGood,
            ref bestDistance, ref category);
        Consider(beatBad, 58 - input.beatScore, BeatBad,
            ref bestDistance, ref category);
        Consider(lyricGood, input.lyricScore - 71, LyricsGood,
            ref bestDistance, ref category);
        Consider(lyricBad, 48 - input.lyricScore, LyricsBad,
            ref bestDistance, ref category);
        if (input.mixChaos >= 35f)
            Consider(true, Mathf.RoundToInt(input.mixChaos - 34f), MixChaos,
                ref bestDistance, ref category);
        return category;
    }

    private static void Consider(bool eligible, int distance,
        string candidate, ref int bestDistance, ref string category)
    {
        if (!eligible || distance <= bestDistance) return;
        bestDistance = distance;
        category = candidate;
    }

    private static string GradeComedyCategoryFor(int overallScore)
    {
        if (overallScore >= 88) return "grade_comedy_s";
        if (overallScore >= 75) return "grade_comedy_a";
        if (overallScore >= 58) return "grade_comedy_b";
        if (overallScore >= 35) return "grade_comedy_c";
        return "grade_comedy_d";
    }

    private static ReleaseBossReviewEntry PickWeighted(
        IEnumerable<ReleaseBossReviewEntry> entries,
        IEnumerable<string> categories,
        int seed, ISet<string> excludedIds)
    {
        var categorySet = new HashSet<string>(categories ??
            Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var candidates = entries.Where(entry => entry != null &&
            categorySet.Contains(entry.category) &&
            (excludedIds == null || !excludedIds.Contains(entry.id))).ToList();
        var total = candidates.Sum(entry => Math.Max(1, entry.weight));
        if (total <= 0) return null;
        var categoryKey = string.Join("|", categorySet.OrderBy(item => item,
            StringComparer.Ordinal));
        var roll = PositiveMod(StableHash(categoryKey, seed), total);
        foreach (var entry in candidates)
        {
            roll -= Math.Max(1, entry.weight);
            if (roll < 0) return entry;
        }
        return candidates[candidates.Count - 1];
    }

    private static string Decode(string value) =>
        (value ?? "").Trim().Replace("\\n", "\n");

    private static int StableHash(string value, int seed)
    {
        unchecked
        {
            var hash = 17 + seed * 31;
            foreach (var character in value ?? "")
                hash = hash * 31 + character;
            return hash;
        }
    }

    private static int PositiveMod(int value, int modulus)
    {
        if (modulus <= 0) return 0;
        return (int)(Math.Abs((long)value) % modulus);
    }
}
