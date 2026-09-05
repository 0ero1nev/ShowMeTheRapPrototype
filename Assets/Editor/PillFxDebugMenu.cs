using UnityEditor;
using UnityEngine;

public static class PillFxDebugMenu
{
    [MenuItem("Tools/Show Me The Rap/Tests/Pill FX")]
    public static void RunTests()
    {
        var tests = new PsychedelicFxProcessorTests();
        tests.ThreeLevelsGenerateDeterministicTwoToFiveEvents();
        tests.OfflineProcessorChangesCopyWithoutMutatingSource();
        tests.ActivationEndsAfterOneCompletedMixSession();
        tests.PillSellerChargesOnceAndActivatesOneSession();
        tests.PillSellerDoesNotCompleteWithoutFiveHundredCash();
        tests.VisualPresetsEscalateAndLevelZeroHasNoWaveformDrift();
        tests.CursorSettingsScaleContinuouslyWithIntensity();
        tests.PerceptionAudioProcessesPlaybackBufferWithoutChangingClip();
        tests.PillGrabShaderExistsAndIsSupportedByCurrentRenderer();
        Debug.Log("[PILL FX TESTS] 9/9 passed.");
    }

    // F8 is reserved by the runtime Room Placement Edit Mode. Keep the
    // developer pill trigger available without stealing the room hotkey.
    [MenuItem("Tools/Show Me The Rap/Debug/Trigger Global Pill Session &F8")]
    public static void TriggerNow()
    {
        PillVisualFXDebugWindow.Open();
        var demos = Object.FindObjectsByType<ShowMeTheRapDemo>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (demos.Length == 0)
        {
            Debug.LogWarning("[PILL FX] No active ShowMeTheRapDemo instance found.");
            return;
        }
        foreach (var demo in demos) demo.ActivatePillEffectSession();
        Debug.Log($"[PILL FX] Triggered on {demos.Length} instance(s): " +
                  $"global session active={demos[0].PillEffectActive}.");
    }
}
