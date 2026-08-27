using System;
using System.Text.RegularExpressions;

public static class ViralChatTextPolicy
{
    private static readonly Regex StandaloneAi = new Regex(
        @"(?i)(?<![A-Za-z])AI(?![A-Za-z])", RegexOptions.Compiled);

    public static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Replace("AI看了都沉默", "逐帧看都找不出差")
            .Replace("AI motion tracking is confused",
                "motion tracking gave up")
            .Replace("人工智能", "机器");
        return StandaloneAi.Replace(text, "").Trim();
    }

    public static bool ContainsBannedAiTerm(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return text.IndexOf("人工智能", StringComparison.Ordinal) >= 0 ||
               StandaloneAi.IsMatch(text);
    }
}
