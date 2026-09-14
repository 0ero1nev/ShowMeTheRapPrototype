using UnityEngine;

public static class ChapterOnePresentationPolicy
{
    public const int OldSchoolKitFinalPhase = 5;
    public const int FirstReleaseDirectionMissed = 0;
    public const int FirstReleaseCompleted = 1;
    public const int FirstReleaseExcellent = 2;
    public const int FeyaImplicationLine = 2;
    public const int FeyaChoiceLine = 8;
    public const int FeyaResponseLine = 9;
    public const float FeyaImplicationPauseSeconds = .82f;

    public static float OldSchoolKitPhaseLockDuration(int phase)
    {
        if (phase == 1) return 1.35f;
        if (phase == 3) return 1.10f;
        if (phase == 4) return .90f;
        return 0f;
    }

    public static int OldSchoolKitRevealFrame(int phase, float elapsed)
    {
        if (phase <= 0) return 0;
        if (phase == 1)
        {
            var progress = Mathf.Clamp01(elapsed / 1.35f);
            return Mathf.Clamp(Mathf.FloorToInt(progress * 3f), 0, 2);
        }
        if (phase == 2) return 2;
        if (phase == 3)
        {
            var progress = Mathf.Clamp01(elapsed / 1.10f);
            return Mathf.Clamp(2 + Mathf.FloorToInt(progress * 3f), 2, 4);
        }
        if (phase == 4)
        {
            var progress = Mathf.Clamp01(elapsed / .90f);
            return Mathf.Clamp(4 + Mathf.FloorToInt(progress * 2f), 4, 5);
        }
        return 5;
    }

    public static int FirstReleaseVerdict(int dnaScore, float mixQuality,
        int beatProductionScore)
    {
        if (dnaScore < 60) return FirstReleaseDirectionMissed;
        return dnaScore >= 82 && mixQuality >= 78f &&
               beatProductionScore >= 80
            ? FirstReleaseExcellent
            : FirstReleaseCompleted;
    }

    public static int FirstReleaseReward(int verdict)
    {
        if (verdict == FirstReleaseExcellent) return 400;
        if (verdict == FirstReleaseCompleted) return 200;
        return 0;
    }

    public static float FirstReleaseOldSchoolScore(MusicDNA dna)
    {
        if (dna == null) return 0f;
        var texture = (dna.Get("rawness") + dna.Get("warmth") +
                       dna.Get("swing")) / 3f;
        return Mathf.Max(dna.Get("era_90s"), texture);
    }

    public static bool FeyaLineIsPlayer(int line)
    {
        return line == 1 || line == 4 || line == 7;
    }
}
