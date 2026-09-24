using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The record store's evaluation of a pressed three-song album: its genre,
/// S/A/B/C/D grade, score components and the store price they produce.
/// Frozen at press time and saved with the album; everything here reads
/// the per-song data (released rating, frozen vibe profiles) — nothing is
/// re-derived from materials.
/// </summary>
public sealed class RecordStoreAlbumProfile
{
    public string albumName;
    public string primaryGenre;
    public string secondaryGenre;
    public string grade; // S/A/B/C/D
    public float albumScore;
    public float averageSongRating;
    public float cohesionScore;
    public float genreConsistency;
    public float storeMultiplier;
    public int price;
}

/// <summary>
/// Album genre from the three songs' own genres. Never touches vibes:
/// SongGenreResolver already froze each song's identity, so this is pure
/// set arithmetic over those results.
/// </summary>
public static class AlbumGenreResolver
{
    public const string ExperimentalLabel = "EXPERIMENTAL HIP-HOP";

    public sealed class Result
    {
        public SongGenre[] songGenres = new SongGenre[3];
        public string primaryGenre = "";
        public string secondaryGenre = "";
    }

    public static Result Resolve(IReadOnlyList<MusicFileData> songs)
    {
        var result = new Result();
        if (songs == null) return result;
        for (var index = 0; index < result.songGenres.Length &&
                          index < songs.Count; index++)
            result.songGenres[index] = songs[index] == null
                ? SongGenre.Undefined
                : SongGenreResolver.Resolve(songs[index].vibeProfile).genre;

        var a = result.songGenres[0];
        var b = result.songGenres[1];
        var c = result.songGenres[2];
        if (a == b && b == c)
        {
            result.primaryGenre = Label(a);
        }
        else if (a == b || b == c || a == c)
        {
            // Majority rules; the odd song out becomes the influence.
            var majority = a == b || a == c ? a : b;
            var outlier = a == majority ? (b == majority ? c : b) : a;
            result.primaryGenre = Label(majority);
            result.secondaryGenre = Label(outlier);
        }
        else
        {
            result.primaryGenre = ExperimentalLabel;
        }
        return result;
    }

    /// <summary>All three share a genre: 100. Two share: 70. All differ:
    /// 30.</summary>
    public static float Consistency(SongGenre[] songGenres)
    {
        if (songGenres == null || songGenres.Length < 3) return 30f;
        var a = songGenres[0];
        var b = songGenres[1];
        var c = songGenres[2];
        if (a == b && b == c) return 100f;
        return a == b || b == c || a == c ? 70f : 30f;
    }

    private static string Label(SongGenre genre)
    {
        return genre == SongGenre.Undefined ? "" :
            SongGenreResolver.GenreLabel(genre, true);
    }
}

/// <summary>
/// AlbumScore = AverageSongRating × .6 + CohesionScore × .25 +
/// GenreConsistency × .15, mapped onto S/A/B/C/D. Song quality carries the
/// grade; cohesion and genre consistency only shape it.
/// </summary>
public static class AlbumGradeResolver
{
    public const float SMinimum = 90f;
    public const float AMinimum = 80f;
    public const float BMinimum = 65f;
    public const float CMinimum = 50f;

    public static float Evaluate(float averageSongRating,
        float cohesionScore, float genreConsistency)
    {
        return Mathf.Clamp(
            averageSongRating * .6f + cohesionScore * .25f +
            genreConsistency * .15f, 0f, 100f);
    }

    public static string GradeFor(float albumScore)
    {
        if (albumScore >= SMinimum) return "S";
        if (albumScore >= AMinimum) return "A";
        if (albumScore >= BMinimum) return "B";
        return albumScore >= CMinimum ? "C" : "D";
    }
}

/// <summary>
/// The store's taste, expressed as a bonus (never a penalty — the floor is
/// 1.0). The underground classic shop pays extra for boom bap and jazz
/// hip-hop; every other direction trades at par.
/// </summary>
public static class RecordStorePreference
{
    public const float DefaultBonus = 1f;

    private static readonly Dictionary<string, float> UndergroundClassic =
        new()
        {
            ["BOOM BAP"] = 1.5f,
            ["JAZZ HIP-HOP"] = 1.4f,
            ["CONSCIOUS RAP"] = 1.3f,
            ["GANGSTA RAP"] = 1.2f,
            ["EMO RAP"] = 1.1f
        };

    public static float BonusFor(string primaryGenre)
    {
        return primaryGenre != null &&
               UndergroundClassic.TryGetValue(primaryGenre, out var bonus)
            ? bonus
            : DefaultBonus;
    }
}

/// <summary>
/// Final price = BasePrice × GradeMultiplier × CohesionMultiplier ×
/// StoreGenreBonus. Replaces the old flat 50/40/20 tier pricing; the base
/// keeps continuity with the previous top price.
/// </summary>
public static class RecordStoreAlbumPricing
{
    public const int BasePrice = 50;

    public static float GradeMultiplier(string grade)
    {
        switch (grade)
        {
            case "S": return 1.6f;
            case "A": return 1.35f;
            case "B": return 1.15f;
            case "C": return .9f;
            default: return .7f;
        }
    }

    public static float CohesionMultiplier(float cohesionScore)
    {
        if (cohesionScore >= 90f) return 1.2f;
        if (cohesionScore >= 70f) return 1f;
        return cohesionScore >= 50f ? .8f : .6f;
    }

    public static int Compute(string grade, float cohesionScore,
        string primaryGenre)
    {
        return Mathf.RoundToInt(BasePrice * GradeMultiplier(grade) *
            CohesionMultiplier(cohesionScore) *
            RecordStorePreference.BonusFor(primaryGenre));
    }
}

/// <summary>Owner review lines by album grade (bilingual), spoken at the
/// reveal.</summary>
public static class AlbumReviewLibrary
{
    public static string Review(string grade, bool english)
    {
        switch (grade)
        {
            case "S":
                return english
                    ? "\"This one has its own identity. People will " +
                      "remember it.\""
                    : "“这张有自己的声音，几年后还有人会记得。”";
            case "A":
                return english
                    ? "\"The album feels like a complete project.\""
                    : "“三首歌放在一起很完整。”";
            case "B":
                return english
                    ? "\"Good direction, but it needs more polish.\""
                    : "“方向不错，还有提升空间。”";
            default:
                return english
                    ? "\"It feels more like a collection of tracks.\""
                    : "“听起来更像几个单曲的合集。”";
        }
    }
}

/// <summary>
/// One-shot album analysis at press time: reads the three finished songs'
/// released ratings, frozen vibe profiles and the store's cohesion
/// evaluation, and produces the full profile (genre → score → grade →
/// price).
/// </summary>
public static class RecordStoreAlbumAnalyzer
{
    // An unreleased demo tape appraises as a rough C-grade take: it can
    // still anchor an album, but it never inflates the average.
    public const float UnreleasedSongRating = 45f;

    // Cohesion tier → score contribution: unified 90, normal 65, mixed 35.
    public static float CohesionScoreFor(
        RecordStoreVibeCohesion.Tier tier)
    {
        switch (tier)
        {
            case RecordStoreVibeCohesion.Tier.Cohesive: return 90f;
            case RecordStoreVibeCohesion.Tier.Mixed: return 35f;
            default: return 65f;
        }
    }

    public static float RatingFor(MusicFileData song)
    {
        return song != null && song.releasedRating > 0
            ? song.releasedRating
            : UnreleasedSongRating;
    }

    public static RecordStoreAlbumProfile Analyze(string albumName,
        IReadOnlyList<MusicFileData> songs,
        RecordStoreVibeCohesion.Result cohesion)
    {
        var genre = AlbumGenreResolver.Resolve(songs);
        var average = 0f;
        var counted = 0;
        if (songs != null)
            for (var index = 0; index < songs.Count; index++)
            {
                average += RatingFor(songs[index]);
                counted++;
            }
        if (counted > 0) average /= counted;

        var cohesionScore = cohesion == null ? 65f :
            CohesionScoreFor(cohesion.tier);
        var consistency = AlbumGenreResolver.Consistency(genre.songGenres);
        var score = AlbumGradeResolver.Evaluate(average, cohesionScore,
            consistency);
        var grade = AlbumGradeResolver.GradeFor(score);
        var bonus = RecordStorePreference.BonusFor(genre.primaryGenre);

        return new RecordStoreAlbumProfile
        {
            albumName = albumName ?? "",
            primaryGenre = genre.primaryGenre,
            secondaryGenre = genre.secondaryGenre,
            grade = grade,
            albumScore = score,
            averageSongRating = average,
            cohesionScore = cohesionScore,
            genreConsistency = consistency,
            storeMultiplier = bonus,
            price = RecordStoreAlbumPricing.Compute(grade, cohesionScore,
                genre.primaryGenre)
        };
    }
}
