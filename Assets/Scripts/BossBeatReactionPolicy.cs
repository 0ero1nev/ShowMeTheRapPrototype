using System;

public enum BossBeatFeature
{
    EmptyBeat,
    MissingKick,
    MissingSnare,
    MissingHat,
    StrongBackbeat,
    DenseBeat,
    SyncopatedKick,
    BalancedLoop
}

public static class BossBeatReactionPolicy
{
    public static BossBeatFeature AnalyzeLoop(int kickCount, int snareCount,
        int hatCount, float density, float backbeatScore,
        float kickSyncopation)
    {
        var total = Math.Max(0, kickCount) + Math.Max(0, snareCount) +
                    Math.Max(0, hatCount);
        if (total == 0) return BossBeatFeature.EmptyBeat;
        if (kickCount <= 0) return BossBeatFeature.MissingKick;
        if (snareCount <= 0) return BossBeatFeature.MissingSnare;
        if (hatCount <= 0) return BossBeatFeature.MissingHat;
        if (density > .60f) return BossBeatFeature.DenseBeat;
        if (backbeatScore >= .75f) return BossBeatFeature.StrongBackbeat;
        if (kickCount >= 3 && kickSyncopation > .50f)
            return BossBeatFeature.SyncopatedKick;
        return BossBeatFeature.BalancedLoop;
    }
}

public static class BossBeatVoicePolicy
{
    private static readonly string[] AiMetaphors =
    {
        "给住了", "站住", "站稳", "撑起", "撑住", "托住",
        "顶住", "呼吸", "喘口气", "有空间", "留出空间", "留空间",
        "空间关系", "锁住", "锁在一起", "开始说话", "情绪出来了",
        "律动出来了", "groove is standing", "gives the melody air",
        "gives the melody room", "gives the melody a floor", "can breathe",
        "locks into", "locks together", "stands up", "standing up"
    };

    public static bool TryFindAiMetaphor(string response, out string phrase)
    {
        response = response ?? "";
        for (var index = 0; index < AiMetaphors.Length; index++)
        {
            if (response.IndexOf(AiMetaphors[index],
                    StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            phrase = AiMetaphors[index];
            return true;
        }
        phrase = "";
        return false;
    }
}
