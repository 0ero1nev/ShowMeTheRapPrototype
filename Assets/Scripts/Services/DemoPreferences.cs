using UnityEngine;

internal static class DemoPreferences
{
    private const string MasterVolumeKey = "show_me_the_rap.master_volume";
    private const string LanguageKey = "show_me_the_rap.language";
    private const string LanguageChosenKey = "show_me_the_rap.language_chosen";
    private const string TutorialCompleteKey = "rap_or_die.tutorial_complete";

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

    public static bool LoadTutorialComplete()
    {
        return PlayerPrefs.GetInt(TutorialCompleteKey, 0) == 1;
    }

    public static void SetMasterVolume(float volume)
    {
        PlayerPrefs.SetFloat(MasterVolumeKey, Mathf.Clamp01(volume));
    }

    public static void SelectLanguage(int language)
    {
        PlayerPrefs.SetInt(LanguageKey, language);
        PlayerPrefs.SetInt(LanguageChosenKey, 1);
        PlayerPrefs.Save();
    }

    public static void SaveSettings(float volume, int language)
    {
        SetMasterVolume(volume);
        if (HasLanguageChoice())
            PlayerPrefs.SetInt(LanguageKey, language);
        PlayerPrefs.Save();
    }

    public static void MarkTutorialComplete()
    {
        PlayerPrefs.SetInt(TutorialCompleteKey, 1);
        PlayerPrefs.Save();
    }
}
