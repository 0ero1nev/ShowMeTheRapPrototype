using UnityEditor;
using UnityEngine;

public static class CodexBossLyricsDebugTests
{
    [MenuItem("Tools/Codex/Run Boss Lyrics Debug Tests")]
    public static void Run()
    {
        Check("TEST 1", new[]
        {
            "没人记得我们的名字", "没人相信我们还能55",
            "可我们偏要把声音送到55", "55"
        }, "still_alive", BossLyricFeature.WeirdNumber, "55");
        Check("TEST 2", new[] { "啊", "啊", "啊", "啊" },
            "still_alive", BossLyricFeature.LowEffort, "啊");
        Check("TEST 3", new[]
        {
            "他们都等着看我倒下", "总有一天名字响彻天下",
            "没人能让我停下步伐", "现在轮到我们把这里拿下"
        }, "still_alive", BossLyricFeature.StrongRhyme, "倒下", 1f);
        Check("TEST 4", new[]
        {
            "我失去了工作", "今天想吃西瓜", "老板没有找我", "明天去买黄瓜"
        }, "dream", BossLyricFeature.ForcedRhyme, "西瓜");
        CheckFocusedLines();
        Debug.Log("[BOSS TESTS] Four reference cases and per-line focus passed.");
    }

    private static void Check(string name, string[] lines, string theme,
        BossLyricFeature expected, string focus, float rhyme = -1f)
    {
        var analysis = BossLyricsAnalyzer.Analyze(lines, theme, rhyme);
        if (analysis.primaryFeature != expected ||
            analysis.standoutText.IndexOf(focus,
                System.StringComparison.OrdinalIgnoreCase) < 0)
            throw new System.Exception($"{name} failed: expected {expected}/{focus}, " +
                                       $"got {analysis.primaryFeature}/{analysis.standoutText}");
        var response = BossLyricsAnalyzer.SelectReaction(analysis, false).fallback;
        if (response.IndexOf(focus,
                System.StringComparison.OrdinalIgnoreCase) < 0)
            throw new System.Exception($"{name} fallback missed focus: {response}");
        Debug.Log($"[BOSS TEST] {name} PASS // {analysis.primaryFeature} // " +
                  $"{analysis.standoutText} // {response}");
    }


    private static void CheckFocusedLines()
    {
        var lines = new[]
        {
            "55", "可我们偏要把声音送到整条街", "", ""
        };
        var first = BossLyricsAnalyzer.Analyze(lines, "still_alive", -1f, 0);
        var second = BossLyricsAnalyzer.Analyze(lines, "still_alive", -1f, 1);
        if (first.primaryFeature != BossLyricFeature.WeirdNumber ||
            second.primaryFeature == BossLyricFeature.WeirdNumber ||
            second.standoutText.Contains("55"))
            throw new System.Exception("PER-LINE focus isolation failed");
        Debug.Log("[BOSS TEST] PER-LINE focus isolation PASS");
    }
}
