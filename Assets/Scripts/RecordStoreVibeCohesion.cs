using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Album coherence judged on the 8-dimension Vibe profiles that
/// FinalVibeResolver froze onto each finished FullMix at render time.
/// The store reads those stored profiles only; it never re-derives vibes
/// from materials or musicDNA here.
/// </summary>
public static class RecordStoreVibeCohesion
{
    // Pair distance blends two signals:
    //   spread  — normalized 8D L1 difference (full-profile magnitude), and
    //   dominant — mismatch among the Top 1-3 vibes. VibeProfileResolver's
    // Normalize() deliberately flattens ranks 4-8 to <= 24, so pure L1
    // compresses "the whole personality swapped" into a small number; the
    // dominant term restores sensitivity to a changed leading identity.
    private const float SpreadWeight = .45f;
    private const float DominantWeight = .55f;
    // Within the dominant term, swapping the #1 vibe alone accounts for this
    // share; the rest scales with how few of the Top 3 survive.
    private const float Top1SwapShare = .60f;
    private const float MaxPairSpread = 800f; // 8 dimensions x 100

    // Calibrated against real resolver output: profiles carry 1-3 spikes in
    // the 60-90 band plus a flattened tail, so same-style pairs land well
    // under .3 and personality-swapped pairs land well over .45.
    public const float UnifiedCohesion = .82f;
    public const float PassableCohesion = .55f;
    public const float ClosePairDistance = .30f;
    public const float OutlierPairDistance = .45f;

    public const int CohesivePrice = 50;
    public const int NormalPrice = 40;
    public const int MixedPrice = 20;

    public enum Tier { Cohesive, Normal, Mixed }

    public sealed class Result
    {
        public float cohesion = .5f;
        public Tier tier = Tier.Normal;
        public int outlierIndex = -1;
        public bool evaluated;
    }

    public static Tier TierForCohesion(float cohesion)
    {
        if (cohesion >= UnifiedCohesion) return Tier.Cohesive;
        return cohesion >= PassableCohesion ? Tier.Normal : Tier.Mixed;
    }

    public static int PriceForTier(Tier tier)
    {
        switch (tier)
        {
            case Tier.Cohesive: return CohesivePrice;
            case Tier.Mixed: return MixedPrice;
            default: return NormalPrice;
        }
    }

    public static float PairDistance(VibeProfile a, VibeProfile b)
    {
        if (a == null || b == null) return 0f;
        var left = a.ToArray();
        var right = b.ToArray();
        var spread = 0f;
        for (var index = 0; index < left.Length && index < right.Length;
             index++)
            spread += Mathf.Abs(left[index] - right[index]);
        spread /= MaxPairSpread;

        var topA = TopThree(a);
        var topB = TopThree(b);
        var shared = 0;
        for (var rank = 0; rank < topA.Length; rank++)
        for (var other = 0; other < topB.Length; other++)
            if (topA[rank] == topB[other])
            {
                shared++;
                break;
            }
        var overlapMismatch = (3 - shared) / 3f;
        var dominant = (topA[0] == topB[0] ? 0f : Top1SwapShare) +
                       (1f - Top1SwapShare) * overlapMismatch;
        return Mathf.Clamp01(SpreadWeight * spread +
                              DominantWeight * dominant);
    }

    public static int[] TopThree(VibeProfile profile)
    {
        var ranked = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        if (profile == null) return new[] { 0, 1, 2 };
        var values = profile.ToArray();
        // Selection sort keeps ties stable on the lower index, matching the
        // store preview deck's ranking so UI and judgment agree.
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

    /// <summary>
    /// Averages pair distances across every pair of present profiles
    /// (missing profiles, e.g. legacy saves without a frozen profile, are
    /// skipped instead of counting as zero-vibe songs). An outlier is
    /// flagged when one tight pair remains tight while every other song
    /// sits far from BOTH of its members.
    /// </summary>
    public static Result Evaluate(IReadOnlyList<VibeProfile> profiles)
    {
        var result = new Result();
        if (profiles == null || profiles.Count < 2) return result;
        var total = 0f;
        var pairs = 0;
        var closestLeft = -1;
        var closestRight = -1;
        var closestDistance = float.PositiveInfinity;
        for (var left = 0; left < profiles.Count; left++)
        for (var right = left + 1; right < profiles.Count; right++)
        {
            if (profiles[left] == null || profiles[right] == null) continue;
            var distance = PairDistance(profiles[left], profiles[right]);
            total += distance;
            pairs++;
            if (distance >= closestDistance) continue;
            closestDistance = distance;
            closestLeft = left;
            closestRight = right;
        }
        if (pairs == 0) return result;
        result.evaluated = true;
        result.cohesion = Mathf.Clamp01(1f - total / pairs);
        result.tier = TierForCohesion(result.cohesion);
        if (closestLeft < 0 ||
            closestDistance > ClosePairDistance) return result;
        // The song farthest from BOTH members of the tightest pair is the
        // odd one out; it only counts when it reads as a different record
        // against each of them.
        var worstDistance = 0f;
        for (var index = 0; index < profiles.Count; index++)
        {
            if (index == closestLeft || index == closestRight ||
                profiles[index] == null) continue;
            var reach = Mathf.Max(
                PairDistance(profiles[index], profiles[closestLeft]),
                PairDistance(profiles[index], profiles[closestRight]));
            if (reach < OutlierPairDistance || reach <= worstDistance)
                continue;
            worstDistance = reach;
            result.outlierIndex = index;
        }
        return result;
    }
}
