using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo
{
    private bool TryBeginFreeLyricStoryPlan(string seed)
    {
        var plan = CurrentFreeLyricStoryPlan();
        if (plan == null) return false;
        firstChapterAiOpeningSeed = seed;
        // Greetings are conversational input rather than a broad song theme.
        // The small local model tends to expand them into long dialogue, so use
        // the reviewed greeting scene instead of replacing it with unstable AI.
        if (string.Equals(plan.kind, "greeting",
                System.StringComparison.OrdinalIgnoreCase))
        {
            firstChapterAiOpeningLine = plan.Opening(UsesEnglishContent());
            return false;
        }
        if (!localAiEnabled)
        {
            firstChapterAiOpeningLine = plan.Opening(UsesEnglishContent());
            return false;
        }

        var generation = ++firstChapterAiOpeningGeneration;
        firstChapterAiOpeningPending = true;
        firstChapterAiOpeningLine = "";
        status = SettingsText("正在构思四句小故事……", "PLANNING THE FOUR-LINE STORY...");
        SetLyricBuilderBossFeedback(SettingsText(
            "先把人、画面和转折放在同一个故事里。第二、三句填落点，最后一句整句由你写。",
            "ONE SPEAKER, ONE SCENE, ONE TURN. FILL LINES 2–3, THEN WRITE THE WHOLE LAST LINE."));
        StartCoroutine(GenerateFreeLyricStoryPlan(generation, plan, UsesEnglishContent()));
        return true;
    }

    private IEnumerator GenerateFreeLyricStoryPlan(int generation,
        FreeLyricStoryPlan fallback, bool english)
    {
        var requestData = new OllamaRequest
        {
            prompt = FreeLyricStoryPlanner.BuildPrompt(fallback, english),
            options = new OllamaOptions
            {
                temperature = english ? .55f : .65f,
                num_predict = english ? 120 : 240
            }
        };
        using (var request = CreateOllamaRequest(requestData, 30))
        {
            yield return request.SendWebRequest();
            if (generation != firstChapterAiOpeningGeneration) yield break;
            firstChapterAiOpeningPending = false;
            if (!CanApplyFreeLyricStoryPlan(generation, fallback.theme, english)) yield break;

            FreeLyricStoryPlan generated = null;
            var rawResponse = "";
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
                    rawResponse = response != null ? response.response : "";
                    if (english)
                        FreeLyricStoryPlanner.TryParseEnglishContinuation(
                            rawResponse, fallback, out generated);
                    else
                        FreeLyricStoryPlanner.TryParse(rawResponse,
                            fallback, false, out generated);
                }
                catch (System.Exception exception)
                {
                    Debug.Log("[FREE LYRIC STORY] Invalid response: " + exception.Message);
                }
            }

            firstChapterFreeStoryPlan = generated ?? fallback;
            firstChapterAiOpeningSeed = fallback.theme;
            firstChapterAiOpeningLine = firstChapterFreeStoryPlan.Opening(english);
            Debug.Log("[FREE LYRIC STORY] " + (generated != null ? "DYNAMIC PLAN" : "FALLBACK PLAN") +
                      " // " + fallback.theme);
            if (generated == null)
                Debug.LogWarning("[FREE LYRIC STORY REJECTED] " +
                    request.result + " // " + request.error + " // RAW: " +
                    CompactFreeStoryTrace(rawResponse));
            ConfirmCurrentLyricLine();
            status = generated != null
                ? SettingsText("四句故事已确定 · 填写关键落点", "STORY LOCKED · FILL THE KEY MOMENTS")
                : SettingsText("已使用完整备用故事 · 填写关键落点", "FALLBACK STORY READY · FILL THE KEY MOMENTS");
        }
    }

    private static string CompactFreeStoryTrace(string value)
    {
        var trace = (value ?? "").Replace("\r", " ").Replace("\n", " ⏎ ").Trim();
        return trace.Length <= 600 ? trace : trace.Substring(0, 600) + "…";
    }

    private bool CanApplyFreeLyricStoryPlan(int generation, string seed, bool english)
    {
        return generation == firstChapterAiOpeningGeneration && stage == Stage.Lyrics &&
               lyricBuilderLineIndex == 0 && UsesFreeStoryPlanLyrics() &&
               english == UsesEnglishContent() &&
               string.Equals(CompactLyricInput(ThemeContinuationSeedWord()), seed,
                   System.StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyFreeStoryTemplate(LyricTemplate template, int lineIndex)
    {
        var plan = CurrentFreeLyricStoryPlan();
        template.blankType = lineIndex == 0 ? "seed_word" : lineIndex == 3 ? "full_line" : "story_moment";
        template.sentenceStart = plan == null ? "" : plan.Starter(lineIndex, UsesEnglishContent());
        template.sentenceEnd = plan == null ? "" : plan.Suffix(lineIndex, UsesEnglishContent());
    }
}
