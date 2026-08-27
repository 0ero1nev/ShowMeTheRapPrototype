public enum ViralMomentTimingDecision
{
    TooEarly,
    Perfect,
    Good,
    Bad,
    Miss
}

public static class ViralMomentTimingPolicy
{
    public static bool CardClickAttemptsTiming(float timingDelta,
        float badWindow)
    {
        return timingDelta >= -badWindow;
    }

    public static ViralMomentTimingDecision Evaluate(float timingDelta,
        float perfectWindow, float goodWindow, float badWindow)
    {
        if (timingDelta < -badWindow)
            return ViralMomentTimingDecision.TooEarly;

        var distance = timingDelta < 0f ? -timingDelta : timingDelta;
        if (distance <= perfectWindow)
            return ViralMomentTimingDecision.Perfect;
        if (distance <= goodWindow)
            return ViralMomentTimingDecision.Good;
        if (distance <= badWindow)
            return ViralMomentTimingDecision.Bad;
        return ViralMomentTimingDecision.Miss;
    }
}
