public enum ViralResponseRelation
{
    Strong,
    Neutral,
    Opposed
}

public static class ViralResponseDealPolicy
{
    public static string PreferredCardId(string target)
    {
        switch (target)
        {
            case "funny": return "FUNNY_FALL";
            case "skill": return "INSTANT_CHOREO";
            case "cute": return "HEART_THE_CHAT";
            case "interaction": return "ANSWER_THE_CHAT";
            default: return "CAMERA_FINGER_GUN";
        }
    }

    public static string OpposedCardId(string target)
    {
        switch (target)
        {
            case "funny": return "CONTROL_THE_BEAT";
            case "skill": return "FUNNY_FALL";
            case "cute": return "CAMERA_FINGER_GUN";
            case "interaction": return "INSTANT_CHOREO";
            default: return "HEART_THE_CHAT";
        }
    }

    public static ViralResponseRelation RelationFor(string target,
        string cardId)
    {
        if (IsStrongMatch(target, cardId))
            return ViralResponseRelation.Strong;
        if (IsOpposedMatch(target, cardId))
            return ViralResponseRelation.Opposed;
        return ViralResponseRelation.Neutral;
    }

    private static bool IsStrongMatch(string target, string cardId)
    {
        switch (target)
        {
            case "funny":
                return cardId == "FUNNY_FALL" ||
                       cardId == "CAMERA_FINGER_GUN";
            case "skill":
                return cardId == "INSTANT_CHOREO" ||
                       cardId == "CONTROL_THE_BEAT";
            case "cute":
                return cardId == "HEART_THE_CHAT" ||
                       cardId == "ANSWER_THE_CHAT";
            case "interaction":
                return cardId == "ANSWER_THE_CHAT" ||
                       cardId == "HEART_THE_CHAT";
            default:
                return cardId == "CAMERA_FINGER_GUN" ||
                       cardId == "INSTANT_CHOREO";
        }
    }

    private static bool IsOpposedMatch(string target, string cardId)
    {
        switch (target)
        {
            case "funny":
                return cardId == "CONTROL_THE_BEAT" ||
                       cardId == "HEART_THE_CHAT";
            case "skill":
                return cardId == "FUNNY_FALL" ||
                       cardId == "ANSWER_THE_CHAT";
            case "cute":
                return cardId == "CAMERA_FINGER_GUN" ||
                       cardId == "CONTROL_THE_BEAT";
            case "interaction":
                return cardId == "INSTANT_CHOREO" ||
                       cardId == "CONTROL_THE_BEAT";
            default:
                return cardId == "HEART_THE_CHAT" ||
                       cardId == "ANSWER_THE_CHAT";
        }
    }

    public static float AudienceMatch(float moodMatch,
        ViralResponseRelation relation)
    {
        moodMatch = Clamp(moodMatch, 0f, 100f);
        if (relation == ViralResponseRelation.Strong)
            return Clamp(moodMatch * .45f + 55f, 78f, 100f);
        if (relation == ViralResponseRelation.Opposed)
            return Clamp(moodMatch * .25f + 4f, 4f, 24f);
        return Clamp(moodMatch * .72f + 13f, 28f, 76f);
    }

    public static float GuaranteedTrapChange(ViralHypeTiming timing)
    {
        switch (timing)
        {
            case ViralHypeTiming.Perfect: return -12f;
            case ViralHypeTiming.Good: return -17f;
            case ViralHypeTiming.Bad: return -24f;
            default: return -30f;
        }
    }

    public static float ResolveHypeChange(ViralResponseRelation relation,
        ViralHypeTiming timing, float calculatedChange)
    {
        if (relation == ViralResponseRelation.Strong)
            return calculatedChange;
        if (relation == ViralResponseRelation.Opposed)
            return GuaranteedTrapChange(timing);
        switch (timing)
        {
            case ViralHypeTiming.Perfect: return -5f;
            case ViralHypeTiming.Good: return -9f;
            case ViralHypeTiming.Bad: return -16f;
            default: return -24f;
        }
    }

    private static float Clamp(float value, float min, float max)
    {
        if (value < min) return min;
        return value > max ? max : value;
    }
}
