/// <summary>
/// Pure rules for the hidden ODD // ONE final comeback. Keeping these rules
/// outside the presentation makes the one-use gate and the last-verse result
/// testable without loading the battle scene.
/// </summary>
public static class DissFinalComebackPolicy
{
    public static bool ShouldOffer(bool oddOneBattleActive,
        int oddOneRound, int finalRound, int playerCrowd, bool alreadyOffered)
    {
        return oddOneBattleActive && oddOneRound == finalRound &&
               playerCrowd <= 0 && !alreadyOffered;
    }

    public static bool FinalVerseSucceeds(bool completeAttack,
        bool repeatedVerse, int damage)
    {
        return completeAttack && !repeatedVerse && damage > 0;
    }
}
