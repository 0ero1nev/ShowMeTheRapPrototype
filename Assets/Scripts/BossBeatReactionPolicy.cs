using System;

public enum BossBeatFeature
{
    EmptyBeat,
    MissingKick,
    MissingSnare,
    MissingHat,
    StrongBackbeat,
    DenseBeat,
    SyncopatedKick,
    BalancedLoop
}

public static class BossBeatReactionPolicy
{
    public static BossBeatFeature AnalyzeLoop(int kickCount, int snareCount,
        int hatCount, float density, float backbeatScore,
        float kickSyncopation)
    {
        var total = Math.Max(0, kickCount) + Math.Max(0, snareCount) +
                    Math.Max(0, hatCount);
        if (total == 0) return BossBeatFeature.EmptyBeat;
        if (kickCount <= 0) return BossBeatFeature.MissingKick;
        if (snareCount <= 0) return BossBeatFeature.MissingSnare;
        if (hatCount <= 0) return BossBeatFeature.MissingHat;
        if (density > .60f) return BossBeatFeature.DenseBeat;
        if (backbeatScore >= .75f) return BossBeatFeature.StrongBackbeat;
        if (kickCount >= 3 && kickSyncopation > .50f)
            return BossBeatFeature.SyncopatedKick;
        return BossBeatFeature.BalancedLoop;
    }
}
