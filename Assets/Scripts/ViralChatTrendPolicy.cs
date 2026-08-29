public enum ViralChatMessageType
{
    Ambient,
    Expectation,
    Request,
    Prediction,
    Reaction,
    Troll
}

public enum ViralPreMomentChatMix
{
    Trend,
    Random,
    Troll
}

public static class ViralChatTrendPolicy
{
    public static bool ShouldUseExactCardClue(float roll)
    {
        return roll < .50f;
    }

    public static bool ShouldUseMixedCardClue(float roll,
        int clueStreak, int ambientStreak)
    {
        if (clueStreak == 0 && ambientStreak == 0) return false;
        if (clueStreak >= 2) return false;
        if (ambientStreak >= 2) return true;
        return ShouldUseExactCardClue(roll);
    }

    public static bool ShouldUseRareCardClue(float roll, bool alreadyUsed)
    {
        return !alreadyUsed && roll < .08f;
    }

    public static ViralPreMomentChatMix SelectMix(float roll)
    {
        if (roll < .88f) return ViralPreMomentChatMix.Trend;
        if (roll < .95f) return ViralPreMomentChatMix.Random;
        return ViralPreMomentChatMix.Troll;
    }

    public static ViralChatMessageType SelectTrendType(float roll,
        bool momentImminent)
    {
        if (momentImminent)
        {
            if (roll < .58f) return ViralChatMessageType.Request;
            if (roll < .90f) return ViralChatMessageType.Expectation;
            return ViralChatMessageType.Prediction;
        }

        if (roll < .52f) return ViralChatMessageType.Request;
        if (roll < .90f) return ViralChatMessageType.Expectation;
        return ViralChatMessageType.Prediction;
    }

    public static float InfluenceFor(ViralChatMessageType type)
    {
        switch (type)
        {
            case ViralChatMessageType.Request: return 2.4f;
            case ViralChatMessageType.Expectation: return 1.7f;
            case ViralChatMessageType.Prediction: return 1.1f;
            case ViralChatMessageType.Troll: return .25f;
            default: return 0f;
        }
    }
}
