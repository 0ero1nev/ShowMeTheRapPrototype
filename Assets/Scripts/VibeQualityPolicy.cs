using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Weighted blend of a source vibe with contributed material vibes (SFX
/// today; beats/vocals can adopt the same module later). Additive stacking
/// let players pile high-vibe SFX into an unbounded profile; a weighted
/// average converges toward the contributor's vibe instead, so same-direction
/// material reinforces with diminishing returns and clashing material
/// genuinely dilutes.
/// </summary>
public static class WeightedVibeBlend
{
    // Centralized tuning: the source carries this base weight, and every
    // contributed material adds weight scaled by its own importance and how
    // audible it actually is in the render.
    public const float SourceWeight = 1.0f;
    public const float SfxWeight = 0.35f;
    // A contributor whose Top 3 vibes share at least this many axes with the
    // source's Top 3 counts as same-direction: its placement must never wash
    // out the source's dominant axes (a quiet emo 808 stays emo). Same-
    // direction axes may still GROW where the contributor is stronger, but
    // growth is bounded by the contributor's own values, so stacking can
    // never exceed them. Misaligned material averages as before — that is
    // genuine dilution, a different record emerging.
    public const int AlignmentOverlapRequired = 2;

    public struct Contribution
    {
        public VibeProfile vibe;
        public float weight;
        public float audibleFactor;

        public Contribution(VibeProfile vibe, float weight,
            float audibleFactor)
        {
            this.vibe = vibe;
            this.weight = weight;
            this.audibleFactor = audibleFactor;
        }
    }

    public static VibeProfile Blend(VibeProfile source,
        IReadOnlyList<Contribution> contributions)
    {
        var values = new float[8];
        var sourceValues = source == null ? new float[8] : source.ToArray();
        var totalWeight = SourceWeight;
        for (var dimension = 0; dimension < values.Length; dimension++)
            values[dimension] = sourceValues[dimension] * SourceWeight;
        var sourceTop = TopThree(sourceValues);
        var alignedDimensions = new bool[8];
        if (contributions != null)
            for (var index = 0; index < contributions.Count; index++)
            {
                var contribution = contributions[index];
                if (contribution.vibe == null ||
                    contribution.weight <= 0f ||
                    contribution.audibleFactor <= 0f) continue;
                var contributionValues = contribution.vibe.ToArray();
                var contributionTop = TopThree(contributionValues);
                var overlap = 0;
                for (var rank = 0; rank < sourceTop.Length; rank++)
                    for (var other = 0; other < contributionTop.Length;
                         other++)
                        if (sourceTop[rank] == contributionTop[other])
                        {
                            overlap++;
                            break;
                        }
                // Alignment is an identity judgment, not a per-axis one: a
                // same-direction SFX protects the source's whole leading
                // identity, including axes where the SFX itself is weaker
                // (a quiet emo 808 must not wash out the beat's emotional).
                if (overlap >= AlignmentOverlapRequired)
                    for (var rank = 0; rank < sourceTop.Length; rank++)
                        alignedDimensions[sourceTop[rank]] = true;
                var effective = contribution.weight *
                                Mathf.Clamp01(contribution.audibleFactor);
                for (var dimension = 0; dimension < values.Length;
                     dimension++)
                    values[dimension] +=
                        contributionValues[dimension] * effective;
                totalWeight += effective;
            }

        if (totalWeight <= 0.0001f) return source == null
            ? new VibeProfile() : source.Clone();
        for (var dimension = 0; dimension < values.Length; dimension++)
        {
            var blended = Mathf.Clamp(
                values[dimension] / totalWeight, 0f, 100f);
            // Same-direction placements hold the source's dominant axes:
            // an aligned but locally weaker SFX may not dilute them, while
            // stronger contributors still lift the axis upward.
            values[dimension] = alignedDimensions[dimension]
                ? Mathf.Max(blended, sourceValues[dimension])
                : blended;
        }
        return new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
    }

    private static int[] TopThree(float[] values)
    {
        var ranked = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        for (var rank = 0; rank < 3; rank++)
        for (var candidate = rank + 1; candidate < ranked.Length;
             candidate++)
        {
            if (values[ranked[candidate]] <= values[ranked[rank]]) continue;
            var previous = ranked[rank];
            ranked[rank] = ranked[candidate];
            ranked[candidate] = previous;
        }
        return new[] { ranked[0], ranked[1], ranked[2] };
    }
}

/// <summary>
/// Judges whether a raw final vibe reads as strong, distinct and focused —
/// one leading identity with a quiet tail — instead of an even spread. Sum-based
/// quality would crown an all-50s profile; clarity crowns a profile like
/// 85/78/65/20/15/10/8/5. Chaos then lowers clarity on a continuous curve:
/// a muddy mix makes the intended vibe harder to read. Weirdness is
/// deliberately NOT a clarity penalty — weird is not badly made.
/// </summary>
public static class VibeClarityPolicy
{
    public const float Top1Weight = .45f;
    public const float Top2Weight = .35f;
    public const float Top3Weight = .20f;
    public const float SeparationDivisor = 40f;
    public const float SeparationEffect = .30f;

    // (chaos, multiplier) anchors, linearly interpolated — no hard cutoffs.
    private static readonly Vector2[] ChaosAnchors =
    {
        new Vector2(0f, 1.00f), new Vector2(35f, 1.00f),
        new Vector2(50f, 0.96f), new Vector2(60f, 0.90f),
        new Vector2(70f, 0.82f), new Vector2(80f, 0.70f),
        new Vector2(90f, 0.57f), new Vector2(100f, 0.45f)
    };

    public sealed class Result
    {
        public float topStrength;
        public float top3Average;
        public float bottom5Average;
        public float separation;
        public float baseClarity;
        public float chaosMultiplier = 1f;
        public float finalClarity;
    }

    public static Result Evaluate(VibeProfile raw, float chaos)
    {
        var result = new Result();
        if (raw == null) return result;
        var ranked = raw.ToArray();
        System.Array.Sort(ranked);
        System.Array.Reverse(ranked);

        result.topStrength = ranked[0] * Top1Weight +
                             ranked[1] * Top2Weight +
                             ranked[2] * Top3Weight;
        result.top3Average = (ranked[0] + ranked[1] + ranked[2]) / 3f;
        var bottomSum = 0f;
        for (var index = 3; index < ranked.Length; index++)
            bottomSum += ranked[index];
        result.bottom5Average = bottomSum / 5f;
        result.separation = Mathf.Clamp01(
            (result.top3Average - result.bottom5Average) /
            SeparationDivisor);
        result.baseClarity = result.topStrength *
                             (1f - SeparationEffect +
                              SeparationEffect * result.separation);
        result.chaosMultiplier = ChaosMultiplier(chaos);
        result.finalClarity = Mathf.Clamp(
            result.baseClarity * result.chaosMultiplier, 0f, 100f);
        return result;
    }

    public static float ChaosMultiplier(float chaos)
    {
        chaos = Mathf.Clamp(chaos, ChaosAnchors[0].x,
            ChaosAnchors[ChaosAnchors.Length - 1].x);
        for (var index = 1; index < ChaosAnchors.Length; index++)
        {
            if (chaos > ChaosAnchors[index].x) continue;
            var low = ChaosAnchors[index - 1];
            var high = ChaosAnchors[index];
            var t = (chaos - low.x) / Mathf.Max(.0001f, high.x - low.x);
            return Mathf.Lerp(low.y, high.y, t);
        }
        return ChaosAnchors[ChaosAnchors.Length - 1].y;
    }
}

/// <summary>
/// Converts the final vibe into a release-rating modifier through two
/// separate judgments. This is NOT a second grade: vocal/beat/lyrics/mix
/// stay the rating's backbone.
/// 1. Vibe Identity (−5…+10): did the material combination form a clear,
///    directed whole? Rewards a song with a personality, mildly discourages
///    muddy "a bit of everything" stacks.
/// 2. Vibe Genre Strength (−5…+15): how pure and mature the identified
///    genre's expression is (the SongGenreResolver quality score, banded).
///    A defined style released weak still names the genre — it just stops
///    earning the bonus.
/// The negative side stays tame: ReleaseChaosRatingPolicy already punishes
/// genuine chaos; identity's job is to stop stacked premium material from
/// faking quality. Total spans −10…+25 and never mutates the vibe itself —
/// SongGenreResolver and the comment system keep reading the raw values.
/// </summary>
public static class VibeQualityPolicy
{
    public const float IdentityMinimum = -5f;
    public const float IdentityMaximum = 10f;
    public const float GenreStrengthMinimum = -5f;
    public const float GenreStrengthMaximum = 15f;
    public const float ModifierMinimum = -10f;
    public const float ModifierMaximum = 25f;

    public static bool DebugLoggingEnabled;

    // (clarity, identity) anchors: bands hold flat with short transitions
    // so adjacent clarities never jump.
    private static readonly Vector2[] IdentityAnchors =
    {
        new Vector2(0f, IdentityMinimum), new Vector2(34f, IdentityMinimum),
        new Vector2(37f, -2f), new Vector2(43f, -2f),
        new Vector2(46f, 0f), new Vector2(58f, 0f),
        new Vector2(61f, 3f), new Vector2(68f, 3f),
        new Vector2(71f, 6f), new Vector2(78f, 6f),
        new Vector2(81f, IdentityMaximum), new Vector2(100f, IdentityMaximum)
    };

    // (genre quality, strength) bands from the release spec: 0-40 → −5,
    // 40-60 → 0, 60-75 → +5, 75-90 → +10, 90+ → +15.
    public static int GenreStrengthForQuality(float quality)
    {
        if (quality < 40f) return -5;
        if (quality < 60f) return 0;
        if (quality < 75f) return 5;
        return quality < 90f ? 10 : 15;
    }

    public static float IdentityForClarity(float finalClarity)
    {
        finalClarity = Mathf.Clamp(finalClarity, IdentityAnchors[0].x,
            IdentityAnchors[IdentityAnchors.Length - 1].x);
        for (var index = 1; index < IdentityAnchors.Length; index++)
        {
            if (finalClarity > IdentityAnchors[index].x) continue;
            var low = IdentityAnchors[index - 1];
            var high = IdentityAnchors[index];
            var t = (finalClarity - low.x) /
                    Mathf.Max(.0001f, high.x - low.x);
            return Mathf.Clamp(Mathf.Lerp(low.y, high.y, t),
                IdentityMinimum, IdentityMaximum);
        }
        return IdentityAnchors[IdentityAnchors.Length - 1].y;
    }

    public sealed class ReleaseModifier
    {
        public VibeClarityPolicy.Result clarity =
            new VibeClarityPolicy.Result();
        public float identityScore;
        public SongGenre genre;
        public float genreScore;
        public int genreStrengthScore;
        public float modifier;
    }

    public static ReleaseModifier EvaluateReleaseModifier(
        VibeProfile rawFinalVibe, float chaos)
    {
        var result = new ReleaseModifier();
        if (rawFinalVibe == null) return result;
        result.clarity = VibeClarityPolicy.Evaluate(rawFinalVibe, chaos);
        result.identityScore = IdentityForClarity(
            result.clarity.finalClarity);

        var genre = SongGenreResolver.Resolve(rawFinalVibe);
        result.genre = genre.genre;
        result.genreScore = genre.genreScore;
        result.genreStrengthScore = genre.genre == SongGenre.Undefined
            ? (int)GenreStrengthMinimum
            : GenreStrengthForQuality(genre.genreScore);

        result.modifier = Mathf.Clamp(
            result.identityScore + result.genreStrengthScore,
            ModifierMinimum, ModifierMaximum);
        return result;
    }

    public static string BuildBlendReport(VibeProfile source,
        string sourceName,
        IReadOnlyList<WeightedVibeBlend.Contribution> contributions,
        IReadOnlyList<string> contributionNames,
        VibeProfile blended)
    {
        var report = new StringBuilder("[VIBE BLEND]\nSOURCE: ")
            .AppendLine(sourceName ?? "source");
        AppendVibe(report, source);
        report.AppendLine("Weight: " +
            WeightedVibeBlend.SourceWeight.ToString("0.0"));
        if (contributions != null)
            for (var index = 0; index < contributions.Count; index++)
            {
                var name = contributionNames != null &&
                           index < contributionNames.Count
                    ? contributionNames[index] : $"SFX {index + 1}";
                report.Append("\nSFX ").Append(index + 1).Append(": ")
                    .AppendLine(name);
                var audible = Mathf.Clamp01(
                    contributions[index].audibleFactor);
                report.Append("Gain: ").AppendLine(
                    audible.ToString("0.00"));
                report.Append("Weight: ").AppendLine(
                    (contributions[index].weight * audible).ToString("0.000"));
                AppendVibe(report, contributions[index].vibe);
            }
        report.AppendLine("\nRAW FINAL VIBE:");
        AppendVibe(report, blended);
        return report.ToString();
    }

    private static void AppendVibe(StringBuilder report, VibeProfile profile)
    {
        if (profile == null) return;
        report.Append("Emotional ").AppendLine(
            profile.emotional.ToString("0"));
        report.Append("Dreamy ").AppendLine(
            profile.dreamy.ToString("0"));
        report.Append("Dark ").AppendLine(profile.dark.ToString("0"));
        report.Append("Energetic ").AppendLine(
            profile.energetic.ToString("0"));
        report.Append("Aggressive ").AppendLine(
            profile.aggressive.ToString("0"));
        report.Append("Catchy ").AppendLine(profile.catchy.ToString("0"));
        report.Append("Digital ").AppendLine(profile.digital.ToString("0"));
        report.Append("OldSchool ").AppendLine(
            profile.oldSchool.ToString("0"));
    }
}
