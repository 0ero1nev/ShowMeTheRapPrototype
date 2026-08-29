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
    public static int BasePlays(int rating, int taskIndex) =>
        620 + rating * rating + (taskIndex + 1) * 731;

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
