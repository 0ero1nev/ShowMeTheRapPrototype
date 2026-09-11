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

    private static float Clamp(float value, float min, float max)
    {
        if (value < min) return min;
        return value > max ? max : value;
    }
}
