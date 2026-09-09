using System;

/// <summary>
/// Rules for the ODD ONE prediction app. This class intentionally has no
/// Unity dependencies so its money and progression rules can be tested in
/// EditMode without booting the game scene.
/// </summary>
public static class OddOneBettingPolicy
{
    public const int RoundCount = 3;
    public const int FinalRoundOpponentDamageFloor = 50;

    public enum Pick
    {
        Player,
        Opponent
    }

    public struct RoundConfig
    {
        public int round;
        public string displayRatio;
        public decimal playerOdds;
        public decimal opponentOdds;
        public decimal opponentDamageMultiplier;

        public RoundConfig(int round, string displayRatio, decimal playerOdds,
            decimal opponentOdds, decimal opponentDamageMultiplier)
        {
            this.round = round;
            this.displayRatio = displayRatio;
            this.playerOdds = playerOdds;
            this.opponentOdds = opponentOdds;
            this.opponentDamageMultiplier = opponentDamageMultiplier;
        }
    }

    public struct Settlement
    {
        public bool pickWon;
        public int payout;
        public bool advances;
        public bool completes;

        public Settlement(bool pickWon, int payout, bool advances,
            bool completes)
        {
            this.pickWon = pickWon;
            this.payout = payout;
            this.advances = advances;
            this.completes = completes;
        }
    }

    private static readonly RoundConfig[] Configurations =
    {
        new RoundConfig(1, "20:1", 20.00m, 1.05m, .85m),
        new RoundConfig(2, "10:1", 10.00m, 1.11m, 1.10m),
        new RoundConfig(3, "1:50", 1.02m, 50.00m, 1.45m)
    };

    public static RoundConfig GetRound(int round)
    {
        if (round < 1 || round > RoundCount)
            throw new ArgumentOutOfRangeException(nameof(round));
        return Configurations[round - 1];
    }

    public static bool IsRoundUnlocked(int round, int highestUnlockedRound)
    {
        return round >= 1 && round <= RoundCount &&
               highestUnlockedRound >= round;
    }

    public static bool TryValidateStake(int balance, int stake,
        out string error)
    {
        if (stake <= 0)
        {
            error = "Stake must be greater than zero.";
            return false;
        }
        if (stake > balance)
        {
            error = "Stake cannot exceed the balance.";
            return false;
        }
        error = string.Empty;
        return true;
    }

    public static int Payout(int stake, decimal odds)
    {
        if (stake <= 0 || odds <= 0m) return 0;
        var payout = Math.Floor(stake * odds);
        return payout >= int.MaxValue ? int.MaxValue : (int)payout;
    }

    public static int AddPayout(int balance, int payout)
    {
        var total = (long)Math.Max(0, balance) + Math.Max(0, payout);
        return total >= int.MaxValue ? int.MaxValue : (int)total;
    }

    public static int PlayerPredictionPercent(int round)
    {
        var config = GetRound(round);
        var playerChance = 1m / config.playerOdds;
        var opponentChance = 1m / config.opponentOdds;
        return Math.Max(1, Math.Min(99, (int)Math.Round(
            playerChance / (playerChance + opponentChance) * 100m)));
    }

    public static int OpponentDamage(int round, int baseDamage)
    {
        var config = GetRound(round);
        var scaled = Math.Max(1, (int)Math.Ceiling(
            Math.Max(0, baseDamage) * config.opponentDamageMultiplier));
        // The HUD has ten health segments across 100 support points. The final
        // battle must remove at least five full segments per counterattack.
        return round == RoundCount
            ? Math.Max(FinalRoundOpponentDamageFloor, scaled)
            : scaled;
    }

    public static bool SeriesComplete(bool settlementShown,
        bool lastBattleWon, int lastResultRound)
    {
        return settlementShown && lastBattleWon &&
               lastResultRound >= RoundCount;
    }

    public static Settlement Settle(int round, Pick pick, bool battleWon,
        int stake)
    {
        var config = GetRound(round);
        var pickWon = pick == Pick.Player ? battleWon : !battleWon;
        var odds = pick == Pick.Player ? config.playerOdds : config.opponentOdds;
        return new Settlement(pickWon, pickWon ? Payout(stake, odds) : 0,
            battleWon && round < RoundCount,
            battleWon && round == RoundCount);
    }
}
