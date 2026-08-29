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
            options = new OllamaOptions { temperature = .65f, num_predict = 240 }
        };
        using (var request = CreateOllamaRequest(requestData, 20))
        {
            yield return request.SendWebRequest();
            if (generation != firstChapterAiOpeningGeneration) yield break;
            firstChapterAiOpeningPending = false;
            if (!CanApplyFreeLyricStoryPlan(generation, fallback.theme, english)) yield break;

            FreeLyricStoryPlan generated = null;
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
                    FreeLyricStoryPlanner.TryParse(response != null ? response.response : "",
                        fallback, english, out generated);
                }
                catch (System.Exception exception)
                {
                    Debug.Log("[FREE LYRIC STORY] Invalid response: " + exception.Message);
                }
            }

            firstChapterFreeStoryPlan = generated ?? fallback;
            firstChapterAiOpeningSeed = fallback.theme;
            firstChapterAiOpeningLine = firstChapterFreeStoryPlan.Opening(english);
            Debug.Log("[FREE LYRIC STORY] " + (generated != null ? "AI PLAN" : "FALLBACK PLAN") +
                      " // " + fallback.theme);
            ConfirmCurrentLyricLine();
            status = generated != null
                ? SettingsText("四句故事已确定 · 填写关键落点", "STORY LOCKED · FILL THE KEY MOMENTS")
                : SettingsText("已使用完整备用故事 · 填写关键落点", "FALLBACK STORY READY · FILL THE KEY MOMENTS");
        }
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
