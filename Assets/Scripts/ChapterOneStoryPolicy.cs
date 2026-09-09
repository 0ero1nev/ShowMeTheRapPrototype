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
    SecondUnknownContact,
    Freestyle,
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
    public const int AuthoredBriefCount = 5;
    // Chapter two is enabled: finishing FEYA's return now continues into the
    // Internet epilogue and unlocks the Internet district.
    public const bool FirstDemoEndsAfterChapterOne = false;

    public static bool ShouldStartInternetEpilogue(
        bool feyaReturnComplete, bool internetDistrictUnlocked)
    {
        return !FirstDemoEndsAfterChapterOne && feyaReturnComplete &&
               !internetDistrictUnlocked;
    }

    public static bool ShouldShowChapterOneCompletionSurvey(
        bool feyaReturnComplete)
    {
        return FirstDemoEndsAfterChapterOne && feyaReturnComplete;
    }

    public static bool CanAccessInternetChapter(bool storyUnlocked,
        bool editorDebugAccess)
    {
        return !FirstDemoEndsAfterChapterOne &&
               (storyUnlocked || editorDebugAccess);
    }

    public static bool IsAuthoredBrief(int briefIndex)
    {
        return briefIndex >= 0 && briefIndex < AuthoredBriefCount;
    }

    public static bool ShouldRepairSecondUnknownAfterHotReload(
        int sourceSaveVersion, bool heartbreakComplete,
        bool heartbreakMessageUnlocked, int dialogueStep,
        int dialogueChoice, bool secondUnknownContactComplete)
    {
        // v5 saved the selected reply but not the subsequent reveal progress.
        // A domain reload could therefore roll a fully read conversation back
        // to its first hidden response and never emit the Freestyle invite.
        return sourceSaveVersion < 6 && heartbreakComplete &&
               heartbreakMessageUnlocked && dialogueStep > 0 &&
               dialogueChoice >= 0 && !secondUnknownContactComplete;
    }

    public static bool ShouldCommitCareerCheckpointAfterRelease(
        bool requestedStudioReturn, bool freeSessionMode,
        bool producerFeatReleased)
    {
        // producerFeatReleased is the authoritative content marker. The
        // transient free-session flag can be lost across a domain reload and
        // must never be allowed to discard or misfile a completed FEAT.
        return requestedStudioReturn || producerFeatReleased;
    }

    public static bool ShouldResumeFreestyleAfterLoad(int sourceSaveVersion,
        bool savedSessionActive, bool freestyleComplete,
        bool radioInviteSeen, int careerEventIndex,
        bool careerEventPending, bool radioContactUnread,
        bool prerequisitesComplete)
    {
        if (freestyleComplete || !prerequisitesComplete) return false;

        // v16 stores the accepted/active radio session explicitly. Earlier
        // saves can still be repaired from the exact state left by
        // StartFreestyleInvite: the invitation was seen and selected, but is
        // no longer pending or unread and the radio appearance is unfinished.
        if (sourceSaveVersion >= 16) return savedSessionActive;
        return radioInviteSeen && careerEventIndex == 0 &&
               !careerEventPending && !radioContactUnread;
    }

    public static ChapterOneStoryStep NextStep(ChapterOneStoryProgress progress)
    {
        // FEYA's return is the authored chapter ending.  Older hot-reload
        // snapshots can lose an intermediate contact flag while retaining
        // this final checkpoint; never let that contradictory save reopen an
        // earlier song assignment.
        if (progress.feyaReturnComplete)
            return ChapterOneStoryStep.Complete;
        if (!progress.stillAliveComplete) return ChapterOneStoryStep.StillAlive;
        if (!progress.newDrumKitUnlocked) return ChapterOneStoryStep.NewDrumKit;
        if (!progress.streetStoryComplete) return ChapterOneStoryStep.StreetStory;
        if (!progress.firstUnknownContactComplete)
            return ChapterOneStoryStep.FirstUnknownContact;
        if (!progress.producerFeatComplete) return ChapterOneStoryStep.ProducerFeat;
        if (!progress.dreamComplete) return ChapterOneStoryStep.Dream;
        if (!progress.dissBattleComplete) return ChapterOneStoryStep.DissBattle;
        if (!progress.heartbreakComplete) return ChapterOneStoryStep.Heartbreak;
        if (!progress.secondUnknownContactComplete)
            return ChapterOneStoryStep.SecondUnknownContact;
        if (!progress.freestyleComplete) return ChapterOneStoryStep.Freestyle;
        if (!progress.track05Complete) return ChapterOneStoryStep.Track05;
        return ChapterOneStoryStep.FeyaReturn;
    }

    public static bool CanUnlockFreestyle(ChapterOneStoryProgress progress)
    {
        return progress.stillAliveComplete && progress.newDrumKitUnlocked &&
               progress.streetStoryComplete &&
               progress.firstUnknownContactComplete &&
               progress.producerFeatComplete && progress.dreamComplete &&
               progress.dissBattleComplete && progress.heartbreakComplete &&
               progress.secondUnknownContactComplete;
    }

    public static bool CanDispatchDream(ChapterOneStoryProgress progress)
    {
        return NextStep(progress) == ChapterOneStoryStep.Dream;
    }

    public static int BriefIndexForStep(ChapterOneStoryStep step)
    {
        switch (step)
        {
            case ChapterOneStoryStep.StillAlive:
            case ChapterOneStoryStep.NewDrumKit:
                return 0;
            case ChapterOneStoryStep.StreetStory:
            case ChapterOneStoryStep.FirstUnknownContact:
            case ChapterOneStoryStep.ProducerFeat:
                return 1;
            case ChapterOneStoryStep.Dream:
            case ChapterOneStoryStep.DissBattle:
                return 2;
            case ChapterOneStoryStep.Heartbreak:
            case ChapterOneStoryStep.SecondUnknownContact:
            case ChapterOneStoryStep.Freestyle:
                return 3;
            default:
                return 4;
        }
    }

    public static bool ShouldClearPrematureDreamState(
        bool producerFeatComplete, bool dreamComplete, int briefIndex,
        int dialogueStep, int revealCount, bool hasDialogueChoice)
    {
        return !producerFeatComplete && !dreamComplete &&
               (briefIndex == 2 || dialogueStep > 0 || revealCount > 0 ||
                hasDialogueChoice);
    }

    public static bool ShouldHoldDreamUntilDiss(bool dreamComplete,
        bool dissBattleComplete)
    {
        return dreamComplete && !dissBattleComplete;
    }

    public static bool ShouldRepairDissFromOddOneSettlement(
        int sourceSaveVersion, int oddOneLastResultRound,
        bool dissBattleComplete)
    {
        // ODD ONE persistence arrived in v28. A positive result round is only
        // written by battle settlement and remains in the raw save after the
        // player dismisses the result card, so it is durable proof that a
        // Diss match was completed through that entrance.
        return sourceSaveVersion >= 28 && oddOneLastResultRound > 0 &&
               !dissBattleComplete;
    }
}
