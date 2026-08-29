using System;

public enum ReleasePresentationAdvanceAction
{
    None,
    FinishScoreReveal,
    OpenChart,
    FinishChartReveal,
    OpenComments
}

public static class ReleasePresentationPolicy
{
    public static float VisibleElapsed(float rawElapsed,
        bool scoreAcknowledged, bool resultAcknowledged,
        float scoreHoldAt, float resultHoldAt)
    {
        var elapsed = Math.Max(0f, rawElapsed);
        if (!scoreAcknowledged)
            return Math.Min(elapsed, scoreHoldAt);
        return resultAcknowledged
            ? elapsed
            : Math.Min(elapsed, resultHoldAt);
    }

    public static ReleasePresentationAdvanceAction AdvanceAction(
        float rawElapsed, bool scoreAcknowledged, bool resultAcknowledged,
        float scoreHoldAt, float resultHoldAt, float tolerance = .02f)
    {
        if (!scoreAcknowledged)
            return rawElapsed < scoreHoldAt - tolerance
                ? ReleasePresentationAdvanceAction.FinishScoreReveal
                : ReleasePresentationAdvanceAction.OpenChart;
        if (resultAcknowledged)
            return ReleasePresentationAdvanceAction.None;
        return rawElapsed < resultHoldAt - tolerance
            ? ReleasePresentationAdvanceAction.FinishChartReveal
            : ReleasePresentationAdvanceAction.OpenComments;
    }
}
