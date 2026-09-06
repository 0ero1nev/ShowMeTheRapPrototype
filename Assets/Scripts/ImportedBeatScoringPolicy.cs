public static class ImportedBeatScoringPolicy
{
    // Kept as a compatibility shim for legacy callers. Imported and authored
    // Beats are now both scored by BeatProductionScoringPolicy.
    public static bool TryGetFixedScore(bool producerCollaboration,
        bool storeMasteredBeat, int producerScore, out int score)
    {
        score = 0;
        return false;
    }
}
