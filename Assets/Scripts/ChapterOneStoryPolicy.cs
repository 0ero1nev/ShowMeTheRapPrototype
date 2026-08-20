public enum ChapterOneStoryStep
{
    StillAlive,
    NewDrumKit,
    StreetStory,
    FirstUnknownContact,
    ProducerFeat,
    Dream,
    DissBattle,
    Heartbreak,
    Freestyle,
    SecondUnknownContact,
    Track05,
    FeyaReturn,
    Complete
}

public struct ChapterOneStoryProgress
{
    public bool stillAliveComplete;
    public bool newDrumKitUnlocked;
    public bool streetStoryComplete;
    public bool firstUnknownContactComplete;
    public bool producerFeatComplete;
    public bool dreamComplete;
    public bool dissBattleComplete;
    public bool heartbreakComplete;
    public bool freestyleComplete;
    public bool secondUnknownContactComplete;
    public bool track05Complete;
    public bool feyaReturnComplete;
}

public static class ChapterOneStoryPolicy
{
    public static bool ShouldCommitCareerCheckpointAfterRelease(
        bool requestedStudioReturn, bool freeSessionMode,
        bool producerFeatReleased)
    {
        // producerFeatReleased is the authoritative content marker. The
        // transient free-session flag can be lost across a domain reload and
        // must never be allowed to discard or misfile a completed FEAT.
        return requestedStudioReturn || producerFeatReleased;
    }

    public static ChapterOneStoryStep NextStep(ChapterOneStoryProgress progress)
    {
        if (!progress.stillAliveComplete) return ChapterOneStoryStep.StillAlive;
        if (!progress.newDrumKitUnlocked) return ChapterOneStoryStep.NewDrumKit;
        if (!progress.streetStoryComplete) return ChapterOneStoryStep.StreetStory;
        if (!progress.firstUnknownContactComplete)
            return ChapterOneStoryStep.FirstUnknownContact;
        if (!progress.producerFeatComplete) return ChapterOneStoryStep.ProducerFeat;
        if (!progress.dreamComplete) return ChapterOneStoryStep.Dream;
        if (!progress.dissBattleComplete) return ChapterOneStoryStep.DissBattle;
        if (!progress.heartbreakComplete) return ChapterOneStoryStep.Heartbreak;
        if (!progress.freestyleComplete) return ChapterOneStoryStep.Freestyle;
        if (!progress.secondUnknownContactComplete)
            return ChapterOneStoryStep.SecondUnknownContact;
        if (!progress.track05Complete) return ChapterOneStoryStep.Track05;
        if (!progress.feyaReturnComplete) return ChapterOneStoryStep.FeyaReturn;
        return ChapterOneStoryStep.Complete;
    }

    public static bool CanUnlockFreestyle(ChapterOneStoryProgress progress)
    {
        return progress.stillAliveComplete && progress.newDrumKitUnlocked &&
               progress.streetStoryComplete &&
               progress.firstUnknownContactComplete &&
               progress.producerFeatComplete && progress.dreamComplete &&
               progress.dissBattleComplete && progress.heartbreakComplete;
    }

    public static bool ShouldHoldDreamUntilDiss(bool dreamComplete,
        bool dissBattleComplete)
    {
        return dreamComplete && !dissBattleComplete;
    }
}
