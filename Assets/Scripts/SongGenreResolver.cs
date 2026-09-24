using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum SongGenre
{
    Undefined,
    EmoRap,
    BoomBap,
    JazzHipHop,
    Hyperpop,
    Trap,
    Rage,
    Drill
}

public enum SongQualityTier
{
    None,
    Rough,
    Standard,
    Good,
    Quality
}

public sealed class SongGenreCandidate
{
    public SongGenre genre;
    public bool valid;
    public string invalidReason = "";
    public float finalScore;
}

public sealed class SongGenreResult
{
    public SongGenre genre = SongGenre.Undefined;
    public float genreScore;
    public SongQualityTier qualityTier = SongQualityTier.None;
    public SongGenre secondaryGenre = SongGenre.Undefined;
    public float secondaryGenreScore;
    public readonly List<SongGenreCandidate> candidates =
        new List<SongGenreCandidate>();

    public string ToDebugString()
    {
        var report = new StringBuilder("[SongGenre]\n");
        foreach (var candidate in candidates)
        {
            report.Append(candidate.genre).Append(":\n");
            report.Append("valid = ")
                .Append(candidate.valid ? "true" : "false").Append('\n');
            if (candidate.valid)
            {
                report.Append("finalScore = ")
                    .Append(candidate.finalScore.ToString("0.0")).Append('\n');
            }
            else
            {
                report.Append("reason = ")
                    .Append(candidate.invalidReason).Append('\n');
            }
        }
        report.Append("RESULT:\n");
        report.Append(SongGenreResolver.GenreLabel(genre, true)).Append('\n');
        report.Append(SongGenreResolver.QualityLabel(qualityTier, true))
            .Append('\n');
        report.Append(genreScore.ToString("0.0"));
        return report.ToString();
    }
}

/// <summary>
/// Maps a finished song's 8-vibe profile onto a genre through its Top 3
/// vibes, then scores how pure and mature that genre is from the numbers.
/// The combo decides identity (a song whose top vibes are
/// emotional/dreamy/dark IS an emo rap song, whether the values are 85 or
/// 35 — the numbers only set the maturity tier); hard numeric gates are
/// gone, so a one-point shortfall can never strip a song of its identity.
/// Flow: Vibe Profile → Top 3 → Genre → Genre Quality → store price.
/// </summary>
public static class SongGenreResolver
{
    public const float RoughBelowScore = 50f;
    public const float StandardBelowScore = 65f;
    public const float GoodBelowScore = 75f;

    // A non-lead vibe this strong inside the Top 3 reads as a genre
    // influence (e.g. EMO RAP + HYPERPOP) even when the full combo of that
    // genre is not present.
    public const float InfluenceMinimumVibe = 50f;

    public static bool DebugLoggingEnabled;

    // Indices into VibeProfile.ToArray(): emotional 0, dreamy 1, dark 2,
    // energetic 3, aggressive 4, catchy 5, digital 6, oldSchool 7.
    private sealed class GenreProfile
    {
        public readonly SongGenre genre;
        public readonly int primaryA;
        public readonly int primaryB;
        public readonly int secondary;
        public readonly string name;

        public GenreProfile(SongGenre genre, int primaryA, int primaryB,
            int secondary, string name)
        {
            this.genre = genre;
            this.primaryA = primaryA;
            this.primaryB = primaryB;
            this.secondary = secondary;
            this.name = name;
        }

        /// <summary>Both primary vibes must sit inside the song's Top 3 for
        /// the genre to apply; the secondary vibe only flavors quality.</summary>
        public bool Matches(bool[] inTop3)
        {
            return inTop3[primaryA] && inTop3[primaryB];
        }

        /// <summary>Genre purity/maturity: lead vibe half, second primary
        /// nearly a third, flavor vibe the rest.</summary>
        public float Quality(float[] values)
        {
            return values[primaryA] * .5f + values[primaryB] * .3f +
                   values[secondary] * .2f;
        }
    }

    private static readonly GenreProfile[] Profiles =
    {
        new(SongGenre.EmoRap, 0, 1, 2, "EMO RAP"),
        new(SongGenre.Trap, 3, 2, 4, "TRAP"),
        new(SongGenre.Rage, 6, 3, 5, "RAGE"),
        new(SongGenre.BoomBap, 7, 5, 3, "BOOM BAP"),
        new(SongGenre.JazzHipHop, 7, 1, 0, "JAZZ HIP-HOP"),
        new(SongGenre.Hyperpop, 6, 5, 3, "HYPERPOP"),
        new(SongGenre.Drill, 2, 4, 3, "DRILL")
    };

    public static SongGenreResult Resolve(VibeProfile profile)
    {
        var result = new SongGenreResult();
        var values = profile == null
            ? new float[8] : profile.ToArray();

        // Top 3 vibes, highest first; ties keep the earlier dimension.
        var order = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        for (var rank = 0; rank < 3; rank++)
            for (var candidate = rank + 1; candidate < 8; candidate++)
                if (values[order[candidate]] > values[order[rank]])
                    (order[rank], order[candidate]) =
                        (order[candidate], order[rank]);
        var inTop3 = new bool[8];
        for (var rank = 0; rank < 3; rank++) inTop3[order[rank]] = true;

        GenreProfile primary = null;
        GenreProfile runnerUp = null;
        foreach (var genreProfile in Profiles)
        {
            var candidate = new SongGenreCandidate
                { genre = genreProfile.genre };
            if (genreProfile.Matches(inTop3))
            {
                candidate.valid = true;
                candidate.finalScore = genreProfile.Quality(values);
                if (primary == null)
                {
                    primary = genreProfile;
                }
                else if (candidate.finalScore > primary.Quality(values))
                {
                    runnerUp = primary;
                    primary = genreProfile;
                }
                else if (runnerUp == null)
                {
                    runnerUp = genreProfile;
                }
            }
            else
            {
                candidate.invalidReason = "primary vibes not in Top 3";
            }
            result.candidates.Add(candidate);
        }

        if (primary == null)
        {
            result.genre = SongGenre.Undefined;
            result.genreScore = 0f;
            result.qualityTier = SongQualityTier.None;
            if (DebugLoggingEnabled) Debug.Log(result.ToDebugString());
            return result;
        }

        result.genre = primary.genre;
        result.genreScore = primary.Quality(values);
        result.qualityTier = TierForScore(result.genreScore);

        var influence = runnerUp ?? FindInfluence(primary, values, order);
        // Hyperpop and Rage deliberately grade the same three axes in a
        // different order. Showing one as the other's secondary genre adds no
        // new musical information ("HYPERPOP + RAGE" from the same Top 3), so
        // keep only the stronger identity. Distinct signatures can still
        // surface as real influences such as EMO RAP + HYPERPOP.
        if (influence != null && !SameVibeSet(primary, influence))
        {
            result.secondaryGenre = influence.genre;
            result.secondaryGenreScore = influence.Quality(values);
        }

        if (DebugLoggingEnabled) Debug.Log(result.ToDebugString());
        return result;
    }

    private static bool SameVibeSet(GenreProfile left, GenreProfile right)
    {
        if (left == null || right == null) return false;
        var leftVibes = new[]
            { left.primaryA, left.primaryB, left.secondary };
        var rightVibes = new[]
            { right.primaryA, right.primaryB, right.secondary };
        for (var index = 0; index < leftVibes.Length; index++)
            if (Array.IndexOf(rightVibes, leftVibes[index]) < 0)
                return false;
        return true;
    }

    /// <summary>No second genre matched its full combo: a leftover Top 3
    /// vibe that carries a genre's signature (and is strong enough) still
    /// reads as an influence — EMO RAP + HYPERPOP.</summary>
    private static GenreProfile FindInfluence(GenreProfile primary,
        float[] values, int[] order)
    {
        var primaryVibes = new[]
            { primary.primaryA, primary.primaryB, primary.secondary };
        for (var rank = 0; rank < 3; rank++)
        {
            var vibe = order[rank];
            if (Array.IndexOf(primaryVibes, vibe) >= 0) continue;
            if (values[vibe] < InfluenceMinimumVibe) return null;
            GenreProfile best = null;
            foreach (var genreProfile in Profiles)
            {
                if (genreProfile.primaryA != vibe) continue;
                if (best == null ||
                    genreProfile.Quality(values) > best.Quality(values))
                    best = genreProfile;
            }
            return best;
        }
        return null;
    }

    public static SongQualityTier TierForScore(float score)
    {
        if (score < RoughBelowScore) return SongQualityTier.Rough;
        if (score < StandardBelowScore) return SongQualityTier.Standard;
        return score < GoodBelowScore ? SongQualityTier.Good :
            SongQualityTier.Quality;
    }

    /// <summary>
    /// Genre names stay in English for both languages — they are scene
    /// vocabulary in the Chinese hip-hop context — while quality tiers and
    /// Undefined localize.
    /// </summary>
    public static string GenreLabel(SongGenre genre, bool english)
    {
        switch (genre)
        {
            case SongGenre.EmoRap: return "EMO RAP";
            case SongGenre.BoomBap: return "BOOM BAP";
            case SongGenre.JazzHipHop: return "JAZZ HIP-HOP";
            case SongGenre.Hyperpop: return "HYPERPOP";
            case SongGenre.Trap: return "TRAP";
            case SongGenre.Rage: return "RAGE";
            case SongGenre.Drill: return "DRILL";
            default: return english ? "UNDEFINED" : "未定型";
        }
    }

    public static string QualityLabel(SongQualityTier tier, bool english)
    {
        switch (tier)
        {
            case SongQualityTier.Rough: return english ? "ROUGH" : "粗糙";
            case SongQualityTier.Standard:
                return english ? "STANDARD" : "普通";
            case SongQualityTier.Good:
                return english ? "GOOD" : "良品";
            case SongQualityTier.Quality:
                return english ? "QUALITY" : "精品";
            default: return "";
        }
    }

    /// <summary>
    /// The one-line UI header, e.g. "EMO RAP · 精品". Undefined songs have
    /// no quality tier and render as the bare genre label.
    /// </summary>
    public static string HeaderLabel(SongGenreResult result, bool english)
    {
        if (result == null || result.genre == SongGenre.Undefined)
            return GenreLabel(SongGenre.Undefined, english);
        var quality = QualityLabel(result.qualityTier, english);
        return string.IsNullOrEmpty(quality)
            ? GenreLabel(result.genre, english)
            : $"{GenreLabel(result.genre, english)} · {quality}";
    }
}
