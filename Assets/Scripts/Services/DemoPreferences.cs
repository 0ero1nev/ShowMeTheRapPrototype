using System;
using UnityEngine;

internal static class DemoPreferences
{
    [Serializable]
    private sealed class BossMemoryData
    {
        public string[] responses = Array.Empty<string>();
        public string[] jokeKeys = Array.Empty<string>();
    }

    private const string MasterVolumeKey = "show_me_the_rap.master_volume";
    private const string LanguageKey = "show_me_the_rap.language";
    private const string LanguageChosenKey = "show_me_the_rap.language_chosen";
    private const string UiLanguageKey = "show_me_the_rap.ui_language";
    private const string UiLanguageChosenKey =
        "show_me_the_rap.ui_language_chosen";
    private const string RecognitionLanguageKey = "show_me_the_rap.recognition_language";
    private const string TutorialCompleteKey = "rap_or_die.tutorial_complete";
    private const string BossMemoryKey = "show_me_the_rap.boss_response_memory";
    private const string BeatBossMemoryKey =
        "show_me_the_rap.beat_boss_response_memory";
    private const string ReleaseBossReviewMemoryKey =
        "show_me_the_rap.release_boss_review_memory_v1";
    private const string DreamAmbitionChoiceKey =
        "show_me_the_rap.dream_ambition_choice";
    private const string DreamStyleGuideDismissedKey =
        "show_me_the_rap.dream_style_guide_dismissed";
    private const string HeartbreakVoiceFxGuideDismissedKey =
        "show_me_the_rap.heartbreak_voice_fx_guide_dismissed_v2";
    private const string HeartbreakVoiceFxMixerGuideDismissedKey =
        "show_me_the_rap.heartbreak_voice_fx_mixer_guide_dismissed";
    private const string ProducerFeatSfxGuideDismissedKey =
        "show_me_the_rap.producer_feat_sfx_guide_dismissed";

    public static float LoadMasterVolume(float fallback)
    {
        return PlayerPrefs.GetFloat(MasterVolumeKey, fallback);
    }

    public static bool HasLanguageChoice()
    {
        return PlayerPrefs.GetInt(LanguageChosenKey, 0) == 1 &&
               PlayerPrefs.HasKey(LanguageKey);
    }

    public static int LoadLanguage(int fallback)
    {
        return PlayerPrefs.GetInt(LanguageKey, fallback);
    }

    public static bool HasUiLanguageChoice()
    {
        // Older builds wrote UiLanguageKey whenever Settings closed, even if
        // the player only adjusted volume. Only the explicit-choice marker is
        // authoritative now; the legacy combined language picker was also an
        // explicit action and remains valid for migration.
        return (PlayerPrefs.GetInt(UiLanguageChosenKey, 0) == 1 &&
                PlayerPrefs.HasKey(UiLanguageKey)) || HasLanguageChoice();
    }

    public static int LoadUiLanguage(int fallback)
    {
        if (PlayerPrefs.HasKey(UiLanguageKey))
            return PlayerPrefs.GetInt(UiLanguageKey, fallback);
        if (!HasLanguageChoice())
            return fallback;
        return LoadLanguage(fallback) == 0 ? 0 : 1;
    }

    public static bool HasRecognitionLanguageChoice()
    {
        return PlayerPrefs.HasKey(RecognitionLanguageKey) || HasLanguageChoice();
    }

    public static int LoadRecognitionLanguage(int fallback)
    {
        if (PlayerPrefs.HasKey(RecognitionLanguageKey))
            return PlayerPrefs.GetInt(RecognitionLanguageKey, fallback);
        return HasLanguageChoice() ? LoadLanguage(fallback) : fallback;
    }

    public static bool LoadTutorialComplete()
    {
        return PlayerPrefs.GetInt(TutorialCompleteKey, 0) == 1;
    }

    public static int LoadDreamAmbitionChoice(int fallback)
    {
        return PlayerPrefs.GetInt(DreamAmbitionChoiceKey, fallback);
    }

    public static bool LoadDreamStyleGuideDismissed()
    {
        return PlayerPrefs.GetInt(DreamStyleGuideDismissedKey, 0) == 1;
    }

    public static bool LoadHeartbreakVoiceFxGuideDismissed()
    {
        return PlayerPrefs.GetInt(HeartbreakVoiceFxGuideDismissedKey, 0) == 1;
    }

    public static bool LoadHeartbreakVoiceFxMixerGuideDismissed()
    {
        return PlayerPrefs.GetInt(
            HeartbreakVoiceFxMixerGuideDismissedKey, 0) == 1;
    }

    public static bool LoadProducerFeatSfxGuideDismissed()
    {
        return PlayerPrefs.GetInt(ProducerFeatSfxGuideDismissedKey, 0) == 1;
    }

    public static void SetMasterVolume(float volume)
    {
        PlayerPrefs.SetFloat(MasterVolumeKey, Mathf.Clamp01(volume));
    }

    public static void SelectLanguage(int language)
    {
        PlayerPrefs.SetInt(LanguageKey, language);
        PlayerPrefs.SetInt(LanguageChosenKey, 1);
        PlayerPrefs.SetInt(UiLanguageKey, language == 0 ? 0 : 1);
        PlayerPrefs.SetInt(RecognitionLanguageKey, language);
        PlayerPrefs.Save();
    }

    public static void SelectUiLanguage(int language)
    {
        PlayerPrefs.SetInt(UiLanguageKey, Mathf.Clamp(language, 0, 3));
        PlayerPrefs.SetInt(UiLanguageChosenKey, 1);
        PlayerPrefs.Save();
    }

    public static void SelectRecognitionLanguage(int language)
    {
        PlayerPrefs.SetInt(RecognitionLanguageKey, Mathf.Clamp(language, 0, 4));
        PlayerPrefs.Save();
    }

    public static void SaveSettings(float volume)
    {
        // UI and recognition languages are persisted by their dedicated
        // selection methods. Closing Settings or dragging volume must not turn
        // an automatically detected system language into an explicit choice.
        SetMasterVolume(volume);
        PlayerPrefs.Save();
    }

    public static void MarkTutorialComplete()
    {
        PlayerPrefs.SetInt(TutorialCompleteKey, 1);
        PlayerPrefs.Save();
    }

    public static void MarkDreamStyleGuideDismissed()
    {
        PlayerPrefs.SetInt(DreamStyleGuideDismissedKey, 1);
        PlayerPrefs.Save();
    }

    public static void MarkHeartbreakVoiceFxGuideDismissed()
    {
        PlayerPrefs.SetInt(HeartbreakVoiceFxGuideDismissedKey, 1);
        PlayerPrefs.Save();
    }

    public static void MarkHeartbreakVoiceFxMixerGuideDismissed()
    {
        PlayerPrefs.SetInt(HeartbreakVoiceFxMixerGuideDismissedKey, 1);
        PlayerPrefs.Save();
    }

    public static void ResetHeartbreakVoiceFxMixerGuide()
    {
        PlayerPrefs.DeleteKey(HeartbreakVoiceFxMixerGuideDismissedKey);
        PlayerPrefs.Save();
    }

    public static void MarkProducerFeatSfxGuideDismissed()
    {
        PlayerPrefs.SetInt(ProducerFeatSfxGuideDismissedKey, 1);
        PlayerPrefs.Save();
    }

    public static void ResetTutorialProgress()
    {
        PlayerPrefs.DeleteKey(TutorialCompleteKey);
        PlayerPrefs.Save();
    }

    public static void ResetCareerProgress()
    {
        PlayerPrefs.DeleteKey(TutorialCompleteKey);
        PlayerPrefs.DeleteKey(DreamAmbitionChoiceKey);
        PlayerPrefs.DeleteKey(DreamStyleGuideDismissedKey);
        PlayerPrefs.DeleteKey(HeartbreakVoiceFxGuideDismissedKey);
        PlayerPrefs.DeleteKey(HeartbreakVoiceFxMixerGuideDismissedKey);
        PlayerPrefs.DeleteKey(ProducerFeatSfxGuideDismissedKey);
        PlayerPrefs.DeleteKey(BossMemoryKey);
        PlayerPrefs.DeleteKey(BeatBossMemoryKey);
        PlayerPrefs.DeleteKey(ReleaseBossReviewMemoryKey);
        PlayerPrefs.Save();
    }

    public static void SaveDreamAmbitionChoice(int choice)
    {
        PlayerPrefs.SetInt(DreamAmbitionChoiceKey, choice);
        PlayerPrefs.Save();
    }

    public static void SaveBossResponseMemory(string[] responses,
        string[] templateIds)
    {
        // Stored in the legacy jokeKeys JSON slot to preserve existing saves.
        SaveResponseMemory(BossMemoryKey, responses, templateIds);
    }

    public static void LoadBossResponseMemory(out string[] responses,
        out string[] templateIds)
    {
        LoadResponseMemory(BossMemoryKey, out responses, out templateIds);
    }

    public static void SaveBeatBossResponseMemory(string[] responses,
        string[] jokeKeys)
    {
        SaveResponseMemory(BeatBossMemoryKey, responses, jokeKeys);
    }

    public static void LoadBeatBossResponseMemory(out string[] responses,
        out string[] jokeKeys)
    {
        LoadResponseMemory(BeatBossMemoryKey, out responses, out jokeKeys);
    }

    public static void SaveReleaseBossReviewMemory(string[] reviewIds)
    {
        SaveResponseMemory(ReleaseBossReviewMemoryKey,
            Array.Empty<string>(), reviewIds);
    }

    public static string[] LoadReleaseBossReviewMemory()
    {
        LoadResponseMemory(ReleaseBossReviewMemoryKey, out _, out var ids);
        return ids;
    }

    private static void SaveResponseMemory(string key, string[] responses,
        string[] jokeKeys)
    {
        var data = new BossMemoryData
        {
            responses = responses ?? Array.Empty<string>(),
            jokeKeys = jokeKeys ?? Array.Empty<string>()
        };
        PlayerPrefs.SetString(key, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private static void LoadResponseMemory(string key, out string[] responses,
        out string[] jokeKeys)
    {
        responses = Array.Empty<string>();
        jokeKeys = Array.Empty<string>();
        var json = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var data = JsonUtility.FromJson<BossMemoryData>(json);
            if (data == null) return;
            responses = data.responses ?? Array.Empty<string>();
            jokeKeys = data.jokeKeys ?? Array.Empty<string>();
        }
        catch
        {
            // Corrupt optional memory must never block game startup.
        }
    }
}
