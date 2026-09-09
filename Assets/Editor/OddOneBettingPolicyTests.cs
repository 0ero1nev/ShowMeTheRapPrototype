using NUnit.Framework;

public sealed class OddOneBettingPolicyTests
{
    [Test]
    public void ThreeRoundsUseConfiguredRatiosOddsAndIncreasingDamage()
    {
        var first = OddOneBettingPolicy.GetRound(1);
        var second = OddOneBettingPolicy.GetRound(2);
        var third = OddOneBettingPolicy.GetRound(3);

        Assert.AreEqual("20:1", first.displayRatio);
        Assert.AreEqual("10:1", second.displayRatio);
        Assert.AreEqual("1:50", third.displayRatio);
        Assert.AreEqual(20.00m, first.playerOdds);
        Assert.AreEqual(1.05m, first.opponentOdds);
        Assert.AreEqual(10.00m, second.playerOdds);
        Assert.AreEqual(1.11m, second.opponentOdds);
        Assert.AreEqual(1.02m, third.playerOdds);
        Assert.AreEqual(50.00m, third.opponentOdds);
        Assert.Less(first.opponentDamageMultiplier,
            second.opponentDamageMultiplier);
        Assert.Less(second.opponentDamageMultiplier,
            third.opponentDamageMultiplier);
    }

    [Test]
    public void PayoutUsesFloorAndReturnsZeroForMisses()
    {
        Assert.AreEqual(246, OddOneBettingPolicy.Payout(123, 2.00m));
        Assert.AreEqual(129, OddOneBettingPolicy.Payout(123, 1.05m));
        Assert.AreEqual(0, OddOneBettingPolicy.Settle(1,
            OddOneBettingPolicy.Pick.Player, false, 123).payout);
        Assert.AreEqual(6150, OddOneBettingPolicy.Settle(3,
            OddOneBettingPolicy.Pick.Opponent, false, 123).payout);
    }

    [Test]
    public void PayoutAndBalanceSaturateInsteadOfOverflowing()
    {
        Assert.AreEqual(int.MaxValue,
            OddOneBettingPolicy.Payout(int.MaxValue, 50m));
        Assert.AreEqual(int.MaxValue,
            OddOneBettingPolicy.AddPayout(int.MaxValue - 5, 10));
    }

    [Test]
    public void CommunityPredictionTracksEachRoundsOdds()
    {
        var first = OddOneBettingPolicy.PlayerPredictionPercent(1);
        var second = OddOneBettingPolicy.PlayerPredictionPercent(2);
        var third = OddOneBettingPolicy.PlayerPredictionPercent(3);

        Assert.Less(first, second);
        Assert.Less(second, third);
        Assert.That(first, Is.InRange(1, 99));
        Assert.That(third, Is.InRange(1, 99));
    }

    [Test]
    public void StakeMustBePositiveAndWithinBalance()
    {
        Assert.IsFalse(OddOneBettingPolicy.TryValidateStake(100, 0, out _));
        Assert.IsFalse(OddOneBettingPolicy.TryValidateStake(100, 101, out _));
        Assert.IsTrue(OddOneBettingPolicy.TryValidateStake(100, 100, out _));
    }

    [Test]
    public void OnlyWinningTheBattleAdvancesProgression()
    {
        var playerLossButOpponentPick = OddOneBettingPolicy.Settle(1,
            OddOneBettingPolicy.Pick.Opponent, false, 100);
        var playerWinButOpponentPick = OddOneBettingPolicy.Settle(1,
            OddOneBettingPolicy.Pick.Opponent, true, 100);

        Assert.IsTrue(playerLossButOpponentPick.pickWon);
        Assert.IsFalse(playerLossButOpponentPick.advances);
        Assert.IsTrue(playerWinButOpponentPick.advances);
        Assert.IsFalse(playerWinButOpponentPick.pickWon);
    }

    [Test]
    public void ThirdWinningBattleCompletesWithoutFourthRound()
    {
        var result = OddOneBettingPolicy.Settle(3,
            OddOneBettingPolicy.Pick.Player, true, 100);

        Assert.IsTrue(result.completes);
        Assert.IsFalse(result.advances);
        Assert.AreEqual(OddOneBettingPolicy.RoundCount, 3);
    }

    [Test]
    public void FinalRoundCounterAlwaysRemovesAtLeastFiveHealthSegments()
    {
        Assert.AreEqual(50, OddOneBettingPolicy.OpponentDamage(3, 32),
            "The opening final-round counter must remove five of ten segments.");
        Assert.GreaterOrEqual(OddOneBettingPolicy.OpponentDamage(3, 36), 50,
            "Stronger final-round counters must retain their extra damage.");
    }

    [Test]
    public void EarlierRoundsKeepTheirConfiguredDamageScaling()
    {
        Assert.AreEqual(28, OddOneBettingPolicy.OpponentDamage(1, 32));
        Assert.AreEqual(36, OddOneBettingPolicy.OpponentDamage(2, 32));
    }

    [Test]
    public void SeriesEndsOnlyAfterWinningAndSettlingRoundThree()
    {
        Assert.IsTrue(OddOneBettingPolicy.SeriesComplete(true, true, 3));
        Assert.IsFalse(OddOneBettingPolicy.SeriesComplete(false, true, 3));
        Assert.IsFalse(OddOneBettingPolicy.SeriesComplete(true, false, 3));
        Assert.IsFalse(OddOneBettingPolicy.SeriesComplete(true, true, 2));
    }
}
