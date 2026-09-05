using UnityEditor;
using UnityEngine;

public sealed class PillVisualFXDebugWindow : EditorWindow
{
    private Vector2 scroll;
    private bool cursorOverride;
    private float cursorSmoothTime = .18f;
    private float cursorDriftStrength = 4f;
    private float cursorMaxOffset = 45f;
    private float cursorGhostOpacity = .30f;
    private float cursorOvershoot = 12f;
    private bool audioOverride;
    private bool pillAudioActive = true;
    private float audioIntensity = .75f;
    private float playbackSpeed = .85f;
    private float pitchDrift = 30f;
    private float delayMix = .24f;
    private float vocalSpaceMix = .36f;
    private float stereoDrift = .12f;
    private float filterAmount = .32f;
    private float stutterFrequency = .75f;
    private float bitcrushAmount = .30f;

    [MenuItem("Tools/Show Me The Rap/Debug/Pill Visual FX Panel")]
    public static void Open()
    {
        GetWindow<PillVisualFXDebugWindow>("Pill Visual FX");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Force Pill Level", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("AUTO")) Force(-1);
        if (GUILayout.Button("0")) Force(0);
        if (GUILayout.Button("1")) Force(1);
        if (GUILayout.Button("2")) Force(2);
        if (GUILayout.Button("3")) Force(3);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("One-shot Burst", EditorStyles.boldLabel);
        foreach (PillGlitchBurst burst in System.Enum.GetValues(
                     typeof(PillGlitchBurst)))
        {
            if (burst == PillGlitchBurst.None) continue;
            if (GUILayout.Button("Trigger " + burst)) Trigger(burst);
        }
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Cursor Tuning", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        cursorOverride = EditorGUILayout.Toggle("Override Cursor", cursorOverride);
        using (new EditorGUI.DisabledScope(!cursorOverride))
        {
            cursorSmoothTime = EditorGUILayout.Slider("Cursor Smooth Time",
                cursorSmoothTime, .01f, .5f);
            cursorDriftStrength = EditorGUILayout.Slider("Cursor Drift Strength",
                cursorDriftStrength, 0f, 15f);
            cursorMaxOffset = EditorGUILayout.Slider("Cursor Max Offset",
                cursorMaxOffset, 1f, 140f);
            cursorGhostOpacity = EditorGUILayout.Slider("Cursor Ghost Amount",
                cursorGhostOpacity, 0f, 1f);
            cursorOvershoot = EditorGUILayout.Slider("Cursor Overshoot",
                cursorOvershoot, 0f, 35f);
        }
        if (EditorGUI.EndChangeCheck()) ApplyCursorOverride();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Extreme Cursor Test")) SetExtremeCursor();
        if (GUILayout.Button("Reset Cursor Auto")) ResetCursorAuto();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(10f);
        DrawAudioControls();
        EditorGUILayout.HelpBox(
            "Force and cursor tuning affect visuals only. Real clicks, drags, " +
            "hover tests and saves are never delayed or redirected. Audio " +
            "controls process playback buffers only; source clips stay unchanged.",
            MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    private static ShowMeTheRapDemo[] Demos()
        => Object.FindObjectsByType<ShowMeTheRapDemo>(FindObjectsInactive.Include,
            FindObjectsSortMode.None);

    private static void Force(int level)
    {
        foreach (var demo in Demos()) demo.DebugForcePillVisualLevel(level);
        SceneView.RepaintAll();
    }

    private static void Trigger(PillGlitchBurst burst)
    {
        foreach (var demo in Demos()) demo.DebugTriggerPillBurst(burst);
        SceneView.RepaintAll();
    }

    private void ApplyCursorOverride()
    {
        foreach (var demo in Demos())
            demo.DebugConfigurePillCursor(cursorOverride, cursorSmoothTime,
                cursorDriftStrength, cursorMaxOffset, cursorGhostOpacity,
                cursorOvershoot);
        Repaint();
    }

    private void SetExtremeCursor()
    {
        var extreme = PillCursorSettings.Extreme;
        cursorOverride = true;
        cursorSmoothTime = extreme.smoothTime;
        cursorDriftStrength = extreme.driftStrength;
        cursorMaxOffset = extreme.maxOffset;
        cursorGhostOpacity = extreme.ghostOpacity;
        cursorOvershoot = extreme.overshoot;
        ApplyCursorOverride();
    }

    private void ResetCursorAuto()
    {
        cursorOverride = false;
        cursorSmoothTime = .18f;
        cursorDriftStrength = 4f;
        cursorMaxOffset = 45f;
        cursorGhostOpacity = .30f;
        cursorOvershoot = 12f;
        ApplyCursorOverride();
    }

    private void DrawAudioControls()
    {
        EditorGUILayout.LabelField("Pill Perception Audio", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        audioOverride = EditorGUILayout.Toggle("Override Audio", audioOverride);
        using (new EditorGUI.DisabledScope(!audioOverride))
        {
            pillAudioActive = EditorGUILayout.Toggle("Pill Audio Active",
                pillAudioActive);
            audioIntensity = EditorGUILayout.Slider("Audio Intensity",
                audioIntensity, 0f, 1f);
            playbackSpeed = EditorGUILayout.Slider("Playback Speed",
                playbackSpeed, .45f, 1f);
            pitchDrift = EditorGUILayout.Slider("Pitch Drift (cents)",
                pitchDrift, 0f, 90f);
            delayMix = EditorGUILayout.Slider("Delay Mix", delayMix, 0f, .5f);
            vocalSpaceMix = EditorGUILayout.Slider("Vocal Space Mix",
                vocalSpaceMix, 0f, .65f);
            stereoDrift = EditorGUILayout.Slider("Stereo Drift",
                stereoDrift, 0f, .5f);
            filterAmount = EditorGUILayout.Slider("Filter Amount",
                filterAmount, 0f, 1f);
            stutterFrequency = EditorGUILayout.Slider("Stutter Frequency",
                stutterFrequency, 0f, 1f);
            bitcrushAmount = EditorGUILayout.Slider("Bitcrush Amount",
                bitcrushAmount, 0f, 1f);
        }
        if (EditorGUI.EndChangeCheck()) ApplyAudioOverride();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Trigger Pitch Burst"))
            TriggerAudio(PillAudioEvent.PitchDip);
        if (GUILayout.Button("Trigger Stutter"))
            TriggerAudio(PillAudioEvent.Stutter);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Trigger Delay Burst"))
            TriggerAudio(PillAudioEvent.DelayBurst);
        if (GUILayout.Button("Trigger Bitcrush"))
            TriggerAudio(PillAudioEvent.BitcrushBurst);
        EditorGUILayout.EndHorizontal();
        if (GUILayout.Button("Trigger Tape Stop"))
            TriggerAudio(PillAudioEvent.TapeStop);
        if (GUILayout.Button("Reset Audio Auto")) ResetAudioAuto();
    }

    private void ApplyAudioOverride()
    {
        foreach (var demo in Demos())
            demo.DebugConfigurePillAudio(audioOverride, pillAudioActive,
                audioIntensity, playbackSpeed, pitchDrift, delayMix,
                vocalSpaceMix, stereoDrift, filterAmount, stutterFrequency,
                bitcrushAmount);
        Repaint();
    }

    private static void TriggerAudio(PillAudioEvent audioEvent)
    {
        foreach (var demo in Demos())
            demo.DebugTriggerPillAudioEvent(audioEvent);
    }

    private void ResetAudioAuto()
    {
        audioOverride = false;
        pillAudioActive = true;
        audioIntensity = .75f;
        var defaults = PillAudioSettings.FromIntensity(1f);
        playbackSpeed = defaults.playbackSpeed;
        pitchDrift = defaults.pitchDriftCents;
        delayMix = defaults.delayMix;
        vocalSpaceMix = defaults.vocalSpaceMix;
        stereoDrift = defaults.stereoDrift;
        filterAmount = defaults.filterAmount;
        stutterFrequency = defaults.stutterFrequency;
        bitcrushAmount = defaults.bitcrushAmount;
        ApplyAudioOverride();
    }
}
