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

    public static bool ShouldRepairFullyRevealedConversation(
        bool conversationComplete, int dialogueStep, int dialogueChoice,
        int revealCount, int fullCount)
    {
        // A quit can land after the last line counter was saved but before the
        // next-frame completion callback committed its story checkpoint.
        return !conversationComplete && dialogueStep > 0 &&
               dialogueChoice >= 0 && fullCount > 0 &&
               revealCount >= fullCount;
    }
}
