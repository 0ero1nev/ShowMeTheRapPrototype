using System;

public static class ExperimentalScoringPolicy
{
    public const int AlteredBonusPerDose = 12;

    public static int Score(float mixChaos)
    {
        if (float.IsNaN(mixChaos)) return 0;
        var chaos = Clamp(mixChaos, 0f, 100f);
        // Beat and dry-vocal source files carry a small baseline chaos value
        // even when their mix is completely conventional. Keep that normal
        // 0-30 range inside the first ten experimental points, then expand
        // the genuinely unusual 30-100 range across the rest of the meter.
        var experimental = chaos <= 30f
            ? chaos / 3f
            : 10f + (chaos - 30f) * (90f / 70f);
        return (int)Math.Round(experimental,
            MidpointRounding.AwayFromZero);
    }

    public static int Score(float mixChaos, int alteredDose)
    {
        var normalScore = Score(mixChaos);
        var dose = Math.Max(0, Math.Min(4, alteredDose));
        return Math.Min(100, normalScore + dose * AlteredBonusPerDose);
    }

    /// <summary>A normal two-source Beat + Vocal mix may inherit high Chaos
    /// from material tags and internet genes, but that is source character,
    /// not an experimental production decision. Keep its dry baseline inside
    /// the conventional 0-30 band, then restore only explicit broken Voice FX.
    /// Extra sources, inserted SFX and altered-state songs keep the full Chaos
    /// reading.</summary>
    public static int ScoreRelease(float mixChaos, int alteredDose,
        int directSourceCount, bool hasInsertedSfx,
        float brokenVoiceFxChaos)
    {
        if (alteredDose > 0 || hasInsertedSfx || directSourceCount != 2)
            return Score(mixChaos, alteredDose);

        var explicitVoiceChaos = Clamp(brokenVoiceFxChaos, 0f, 100f);
        var inheritedChaos = Math.Max(0f, mixChaos - explicitVoiceChaos);
        var intentionalChaos = Math.Min(30f, inheritedChaos) +
                               explicitVoiceChaos;
        return Score(intentionalChaos, 0);
    }

    private static float Clamp(float value, float min, float max)
    {
        if (value < min) return min;
        return value > max ? max : value;
    }
}
