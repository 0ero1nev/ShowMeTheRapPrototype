#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class ChaosReactionDebugPanel : EditorWindow
{
    private float chaos = 85f;
    private int vocals = 4;
    private int beats = 1;
    private float repetition = .82f;
    private float clipping = .35f;
    private string sfx = "dog";
    private string songTitle = "NO SIGNAL";
    private bool english = true;
    private bool forceLevel;
    private ChaosLevel level;
    private bool forceTheme;
    private ReleaseTheme theme;
    private bool forceOutcome;
    private ReleaseOutcomeType outcome;
    private bool forceCover;
    private CoverInterpretationMode coverMode;
    private ReleaseReactionProfile profile;
    private Vector2 scroll;

    [MenuItem("Tools/Show Me The Rap/Chaos Reaction Debug")]
    private static void Open() => GetWindow<ChaosReactionDebugPanel>(
        "Chaos Reaction");

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Audio Features", EditorStyles.boldLabel);
        chaos = EditorGUILayout.Slider("Audio Chaos", chaos, 0f, 100f);
        vocals = EditorGUILayout.IntSlider("Vocal Tracks", vocals, 0, 12);
        beats = EditorGUILayout.IntSlider("Beat Tracks", beats, 0, 8);
        repetition = EditorGUILayout.Slider("Repetition", repetition, 0f, 1f);
        clipping = EditorGUILayout.Slider("Clipping", clipping, 0f, 1f);
        sfx = EditorGUILayout.TextField("SFX (comma separated)", sfx);
        songTitle = EditorGUILayout.TextField("Song Title", songTitle);
        english = EditorGUILayout.Toggle("English", english);

        EditorGUILayout.Space();
        forceLevel = EditorGUILayout.ToggleLeft("Force Chaos Level", forceLevel);
        if (forceLevel) level = (ChaosLevel)EditorGUILayout.EnumPopup(level);
        forceTheme = EditorGUILayout.ToggleLeft("Force Theme", forceTheme);
        if (forceTheme) theme = (ReleaseTheme)EditorGUILayout.EnumPopup(theme);
        forceOutcome = EditorGUILayout.ToggleLeft("Force Outcome", forceOutcome);
        if (forceOutcome) outcome = (ReleaseOutcomeType)EditorGUILayout.EnumPopup(outcome);
        forceCover = EditorGUILayout.ToggleLeft("Force Cover Mode", forceCover);
        if (forceCover) coverMode = (CoverInterpretationMode)EditorGUILayout.EnumPopup(coverMode);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Generate Reaction")) Generate(false);
        GUI.enabled = profile != null;
        if (GUILayout.Button("Regenerate Same Seed")) Generate(true);
        GUI.enabled = true;
        if (GUILayout.Button("Clear Release Memory"))
            ChaosReactionManager.Instance.Memory.Clear();
        EditorGUILayout.EndHorizontal();

        if (profile == null) return;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Generated Profile", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Chaos Level", profile.chaosLevel.ToString());
        EditorGUILayout.LabelField("Seed", profile.seed.ToString());
        EditorGUILayout.LabelField("Outcome", profile.outcome.ToString());
        EditorGUILayout.LabelField("Theme", profile.theme.ToString());
        EditorGUILayout.LabelField("Memorable", profile.memorableElement);
        EditorGUILayout.LabelField("Fake Genre", profile.fakeGenre);
        EditorGUILayout.LabelField("Display Title", profile.displayTitle);
        EditorGUILayout.LabelField("Cover Mode", profile.coverMode.ToString());
        EditorGUILayout.LabelField("Meme / Cult", $"{profile.memeScore:0} / {profile.cultScore:0}");
        EditorGUILayout.LabelField("Hate / Confusion", $"{profile.hateScore:0} / {profile.confusionScore:0}");
        var distribution = profile.comments.GroupBy(item => item.archetype)
            .Select(group => group.Key + ":" + group.Count());
        EditorGUILayout.LabelField("Comment Distribution",
            string.Join(" · ", distribution), EditorStyles.wordWrappedLabel);
        foreach (var comment in profile.comments)
        {
            EditorGUILayout.LabelField(comment.username + "  " + comment.text,
                EditorStyles.wordWrappedLabel);
            foreach (var reply in comment.replies)
                EditorGUILayout.LabelField("    ↳ " + reply.username + "  " +
                    reply.text, EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
    }

    private void Generate(bool sameSeed)
    {
        var features = new ChaosAudioFeatureData
        {
            chaosScore = chaos,
            vocalTrackCount = vocals,
            beatTrackCount = beats,
            repetitionAmount = repetition,
            clippingAmount = clipping,
            durationSeconds = 92f,
            playerSongTitle = songTitle,
            sfxTypes = (sfx ?? "").Split(',').Select(value => value.Trim())
                .Where(value => value.Length > 0).ToList()
        };
        var options = new ChaosGenerationOptions
        {
            useFixedSeed = sameSeed && profile != null,
            fixedSeed = profile?.seed ?? 0,
            forceChaosLevel = forceLevel,
            chaosLevel = level,
            forceTheme = forceTheme,
            theme = theme,
            forceOutcome = forceOutcome,
            outcome = outcome,
            forceCoverMode = forceCover,
            coverMode = coverMode
        };
        profile = sameSeed && profile != null
            ? ChaosReactionManager.Instance.RegenerateWithSeed(
                "debug_release", features, 8, english, profile.seed, options)
            : ChaosReactionManager.Instance.GenerateReaction(
                "debug_release", features, 8, english, 1, options);
    }
}
#endif
