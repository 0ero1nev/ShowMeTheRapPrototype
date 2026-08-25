public static class ImportedBeatScoringPolicy
{
    public const int StoreMasteredBeatScore = 84;

    public static bool TryGetFixedScore(bool producerCollaboration,
        bool storeMasteredBeat, int producerScore, out int score)
    {
        if (producerCollaboration)
        {
            score = producerScore;
            return true;
        }
        if (storeMasteredBeat)
        {
            score = StoreMasteredBeatScore;
            return true;
        }
        score = 0;
        return false;
    }
}
