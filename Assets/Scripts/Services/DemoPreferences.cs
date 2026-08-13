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
    private const string RecognitionLanguageKey = "show_me_the_rap.recognition_language";
    private const string TutorialCompleteKey = "rap_or_die.tutorial_complete";
    private const string BossMemoryKey = "show_me_the_rap.boss_response_memory";
    private const string BeatBossMemoryKey =
        "show_me_the_rap.beat_boss_response_memory";
    private const string DreamAmbitionChoiceKey =
        "show_me_the_rap.dream_ambition_choice";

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
        return PlayerPrefs.HasKey(UiLanguageKey) || HasLanguageChoice();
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
        PlayerPrefs.SetInt(UiLanguageKey, Mathf.Clamp(language, 0, 1));
        PlayerPrefs.Save();
    }

    public static void SelectRecognitionLanguage(int language)
    {
        PlayerPrefs.SetInt(RecognitionLanguageKey, Mathf.Clamp(language, 0, 4));
        PlayerPrefs.Save();
    }

    public static void SaveSettings(float volume, int uiLanguage,
        int recognitionLanguage)
    {
        SetMasterVolume(volume);
        PlayerPrefs.SetInt(UiLanguageKey, Mathf.Clamp(uiLanguage, 0, 1));
        PlayerPrefs.SetInt(RecognitionLanguageKey,
            Mathf.Clamp(recognitionLanguage, 0, 4));
        PlayerPrefs.Save();
    }

    public static void MarkTutorialComplete()
    {
        PlayerPrefs.SetInt(TutorialCompleteKey, 1);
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
