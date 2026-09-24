using System;

public enum ReleaseVocalEvidence
{
    Missing,
    Silent,
    Fragmented,
    Simulated,
    Quiet,
    Usable
}

public static class EnglishReleaseReviewPolicy
{
    // Vibe now has enough weight to move a release by one or two bands.
    // Keep S exceptional by reserving it for the top of the vocal ceiling;
    // a 79-point master crosses only when its measured mix is also polished.
    public const int SMinimum = 80;
    public const int SBorderlineRating = 79;
    public const float SBorderlineMixQualityMinimum = 55f;
    public const int SSecondaryBorderlineRating = 78;
    public const float SSecondaryMixQualityMinimum = 55f;
    public const int AMinimum = 70;
    public const int BMinimum = 58;
    public const int CMinimum = 35;

    public static string GradeForRating(int rating)
    {
        if (rating >= SMinimum) return "S";
        if (rating >= AMinimum) return "A";
        if (rating >= BMinimum) return "B";
        if (rating >= CMinimum) return "C";
        return "D";
    }

    public static int ApplyBorderlineSPromotion(int rating, float mixQuality)
    {
        return (rating == SBorderlineRating &&
                mixQuality >= SBorderlineMixQualityMinimum) ||
               (rating == SSecondaryBorderlineRating &&
                mixQuality >= SSecondaryMixQualityMinimum)
            ? SMinimum : rating;
    }

    public static string IncompleteVocalReview(ReleaseVocalEvidence evidence)
    {
        switch (evidence)
        {
            case ReleaseVocalEvidence.Missing:
                return "The lyric sheet has four lines and the release has zero vocals. You uploaded a beat with a packing list.";
            case ReleaseVocalEvidence.Silent:
                return "The lyric sheet is full, but the microphone only recorded silence. Next time, release the performer too.";
            case ReleaseVocalEvidence.Fragmented:
                return "You finished the lyrics and recorded a few vocal fragments. I cannot guess them into a complete song.";
            case ReleaseVocalEvidence.Simulated:
                return "The lyrics are yours; the voice is not. A test placeholder cannot perform the song for you.";
            case ReleaseVocalEvidence.Quiet:
                return "I can see the lyric sheet, but there is no real performance. I can review the notebook, not call it a finished record.";
            default:
                return "";
        }
    }

    public static string ContextReview(bool lyricEvidenceAvailable,
        int recordingScore, int beatScore, int rhymeHits)
    {
        if (!lyricEvidenceAvailable)
            return beatScore >= 70
                ? "The beat works, but the vocal sounds like it was recorded through a wall"
                : "The vocal is unclear, and the drums and low end are a mess";
        if (recordingScore >= 75 && beatScore >= 75 && rhymeHits > 0)
            return "The bars connect and the flow stays with the drums";
        if (recordingScore < 50)
            return "The bars have ideas, but the vocal keeps missing the pocket";
        if (beatScore < 58)
            return "A few bars land, but the drums and low end are crowded";
        if (rhymeHits == 0)
            return "The vocal follows the beat, but the bar endings do not rhyme";
        if (recordingScore >= 72)
            return "The rhymes connect and the flow stays with the drums, but the hook still needs one memorable line";
        return "The lyrics are not empty, but the flow keeps missing the beat";
    }

    public static string ComedyTag(string grade, int seed)
    {
        return ReleaseGradeComedyPolicy.Pick(grade, true, seed);
    }

    public static string[] GradeToneReferences(string grade)
    {
        return ReleaseGradeComedyPolicy.Pool(grade, true);
    }
}

public static class ReleaseReviewVoicePolicy
{
    private static readonly string[] AiProducerMetaphors =
    {
        "给住", "站住", "站稳", "撑起", "撑住", "托住", "托起",
        "顶住", "顶起", "呼吸", "喘口气", "留空间", "留出空间",
        "留出了空间", "空间关系", "给人声空间", "给鼓空间", "锁住", "咬住",
        "开始说话", "走到一起", "落地", "飘走", "铺路", "骨架",
        "has a backbone", "locks into", "breathing room", "flow is standing",
        "groove is standing", "found each other", "floats away", "stops floating",
        "paved the road", "left space", "leaves space", "uses its space",
        "use of space", "space for the vocal", "space between", "leaves room",
        "gives the vocal room", "gives the beat room", "gives the melody room",
        "supports the record", "supports the idea", "supporting the vocal",
        "floor never arrived", "gives the melody a floor", "gave the flow a floor"
    };

    public static bool TryFindAiProducerMetaphor(string review,
        out string phrase)
    {
        review = review ?? "";
        for (var index = 0; index < AiProducerMetaphors.Length; index++)
        {
            if (review.IndexOf(AiProducerMetaphors[index],
                    StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            phrase = AiProducerMetaphors[index];
            return true;
        }
        phrase = "";
        return false;
    }
}
