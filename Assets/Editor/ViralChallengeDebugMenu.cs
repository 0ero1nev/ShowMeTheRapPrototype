using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class ViralChallengeDebugMenu
{
    private const string MenuPath =
        "Show Me The Rap/Debug/Trigger Viral Live Challenge";

    [MenuItem(MenuPath)]
    private static void TriggerViralLiveChallenge()
    {
        var demo = Object.FindFirstObjectByType<ShowMeTheRapDemo>();
        if (demo == null)
        {
            Debug.LogWarning("Enter Play Mode before triggering the viral live challenge.");
            return;
        }

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var demoType = typeof(ShowMeTheRapDemo);
        demoType.GetField("titleScreenOpen", flags)?.SetValue(demo, false);
        demoType.GetMethod("EnsureInternetChallengeDebugAccess", flags)
            ?.Invoke(demo, null);
        demoType.GetField("viralEditorDebugSongUnlocked", flags)
            ?.SetValue(demo, true);
        demoType.GetMethod("OpenViralChallenge", flags)?.Invoke(demo, null);
        demoType.GetField("viralSelectedSong", flags)?.SetValue(demo, 100);
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        Debug.Log("Viral live challenge opened for Editor debugging.");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanTriggerViralLiveChallenge()
    {
        return EditorApplication.isPlaying;
    }
}
