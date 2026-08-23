public static class LyricWritingModePolicy
{
    public static bool UsesThemeWordContinuation(bool freeSessionMode,
        bool producerCollabActive, bool specialDissActive)
    {
        return !specialDissActive &&
               (freeSessionMode || producerCollabActive);
    }

    public static bool IsStandaloneFreeSession(bool freeSessionMode,
        bool producerCollabActive, bool specialDissActive)
    {
        return freeSessionMode && !producerCollabActive &&
               !specialDissActive;
    }
}
