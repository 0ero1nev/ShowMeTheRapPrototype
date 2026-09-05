using System;

public struct ReleaseRewardAmounts
{
    public int traffic;
    public int fans;
    public int income;
    public int reputation;
}

public static class ReleaseEconomyPolicy
{
    // Kept for the separate livestream challenge budget. Published songs use
    // BaseReleasePlays below, which scales against the artist's actual fans.
    public static int BasePlays(int rating, int taskIndex) =>
        620 + rating * rating + (taskIndex + 1) * 731;

    // Release reach is intentionally small for a new artist. Rating creates
    // the first seed of discovery, existing fans provide the network floor,
    // and chaos spikes are handled separately by the release presenter.
    public static int BaseReleasePlays(int rating, int taskIndex, int fans)
    {
        rating = Math.Max(20, Math.Min(100, rating));
        taskIndex = Math.Max(0, Math.Min(4, taskIndex));
        fans = Math.Max(0, fans);

        var qualityReach = (int)Math.Round(
            Math.Pow(rating / 100.0, 1.55) * 220.0,
            MidpointRounding.AwayFromZero);
        var taskReach = 8 + taskIndex * 6;
        var fanReach = (int)Math.Round(Math.Sqrt(fans) * 8.0,
            MidpointRounding.AwayFromZero);
        return Math.Max(1, 10 + qualityReach + taskReach + fanReach);
    }

    public static float ChaosSpikeChance(int fans, float chaos)
    {
        if (fans < 60 || float.IsNaN(chaos) || chaos < 55f) return 0f;
        var fanProgress = Clamp01((float)((Math.Log10(fans + 1.0) -
            Math.Log10(60.0)) / (Math.Log10(2000.0) - Math.Log10(60.0))));
        var chaosProgress = Clamp01((chaos - 55f) / 45f);
        return .04f + fanProgress * chaosProgress * .24f;
    }

    public static float ChaosSpikeMultiplier(int fans, float chaos)
    {
        var fanProgress = fans < 60 ? 0f : Clamp01((float)((Math.Log10(fans + 1.0) -
            Math.Log10(60.0)) / (Math.Log10(2000.0) - Math.Log10(60.0))));
        var chaosProgress = float.IsNaN(chaos) ? 0f : Clamp01((chaos - 55f) / 45f);
        return 1.45f + chaosProgress * 1.65f + fanProgress * .65f;
    }

    private static float Clamp01(float value) =>
        value < 0f ? 0f : value > 1f ? 1f : value;

    public static int Income(int plays) => Math.Max(38, plays / 23);
    public static int Fans(int plays) => Math.Max(4, plays / 420);
    public static int Reputation(int rating) => Math.Max(4, rating / 8);

    // One whole stream, excluding equipment, meme spikes and objective bonuses.
    public static ReleaseRewardAmounts LivestreamBudget(int rating, int taskIndex)
    {
        rating = Math.Max(20, Math.Min(100, rating));
        taskIndex = Math.Max(0, Math.Min(4, taskIndex));
        var plays = BasePlays(rating, taskIndex);
        return new ReleaseRewardAmounts
        {
            traffic = plays * 3,
            fans = Fans(plays) * 3,
            income = Income(plays) * 3,
            reputation = Reputation(rating) * 3
        };
    }
}
