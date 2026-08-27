public enum ViralHypeBand
{
    Cold,
    Building,
    Hot,
    Viral
}

public enum ViralHypeTiming
{
    Perfect,
    Good,
    Bad,
    Miss
}

public static class ViralHypePolicy
{
    public static float CalculateChange(float audienceMatch,
        ViralHypeTiming timing, float eventImpact)
    {
        audienceMatch = Clamp(audienceMatch, 0f, 100f);
        eventImpact = Clamp(eventImpact, 0f, 100f);

        var matchChange = Lerp(-8f, 14f, audienceMatch / 100f);
        var timingChange = timing == ViralHypeTiming.Perfect ? 10f :
            timing == ViralHypeTiming.Good ? 4f :
            timing == ViralHypeTiming.Bad ? -7f : -15f;
        var impactChange = timing == ViralHypeTiming.Miss
            ? -Lerp(4f, 14f, eventImpact / 100f)
            : timing == ViralHypeTiming.Bad
                ? -Lerp(2f, 7f, eventImpact / 100f)
                : Lerp(1f, 13f, eventImpact / 100f);

        // A risky, unexpected response can beat a weak audience match when it
        // lands perfectly. That is the internet-surprise route, not a hidden
        // punishment for refusing the obvious answer.
        var surprise = timing == ViralHypeTiming.Perfect &&
                       audienceMatch < 50f && eventImpact >= 60f
            ? 8f : 0f;
        return Clamp(matchChange + timingChange + impactChange + surprise,
            -30f, 35f);
    }

    public static ViralHypeBand Band(float hype)
    {
        if (hype < 30f) return ViralHypeBand.Cold;
        if (hype < 70f) return ViralHypeBand.Building;
        if (hype < 90f) return ViralHypeBand.Hot;
        return ViralHypeBand.Viral;
    }

    public static float ChatIntervalMultiplier(float hype)
    {
        switch (Band(hype))
        {
            case ViralHypeBand.Cold: return 1.50f;
            case ViralHypeBand.Hot: return .68f;
            case ViralHypeBand.Viral: return .42f;
            default: return 1f;
        }
    }

    public static int ViewerChange(float hypeChange, int momentScore)
    {
        if (hypeChange < 0f)
            return -(80 + (int)(-hypeChange * 42f));
        return 20 + (int)(momentScore * .075f + hypeChange * 48f);
    }

    private static float Lerp(float from, float to, float t)
    {
        return from + (to - from) * Clamp(t, 0f, 1f);
    }

    private static float Clamp(float value, float min, float max)
    {
        if (value < min) return min;
        return value > max ? max : value;
    }
}
