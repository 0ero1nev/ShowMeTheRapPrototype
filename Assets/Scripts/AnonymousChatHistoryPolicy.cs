public static class AnonymousChatHistoryPolicy
{
    public const int RevealProgressSaveVersion = 13;

    public static int RestoreRevealCount(int sourceVersion, int storedCount,
        bool conversationComplete, int fullCount)
    {
        if (fullCount <= 0) return 0;
        if (sourceVersion < RevealProgressSaveVersion &&
            conversationComplete)
            return fullCount;
        if (storedCount < 0) return 0;
        return storedCount > fullCount ? fullCount : storedCount;
    }
}
