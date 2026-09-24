using UnityEngine;

public sealed class LivehouseLightingController
{
    private static readonly Color[] LevelOneColors =
    {
        new Color(1f, 0f, 0f),
        new Color(0f, .39f, 1f),
        new Color(.71f, 0f, 1f)
    };

    public int LightingLevel { get; private set; }

    public void Configure(int lightingLevel)
    {
        LightingLevel = Mathf.Clamp(lightingLevel, 0, 4);
    }

    public void DrawOverlay(Rect viewport, Texture2D solidTexture,
        Texture2D glowTexture, float songTime, float bpm, int combo,
        float hype, bool performanceActive)
    {
        if (!performanceActive || LightingLevel <= 0 ||
            glowTexture == null)
            return;

        DrawLevelOneColoredLights(viewport, glowTexture, songTime, bpm,
            hype);
        // Higher levels intentionally build on this overlay. Their spotlight,
        // laser and LED passes can be added here without changing the scene
        // background or the character rendering code.
    }

    private static void DrawLevelOneColoredLights(Rect viewport,
        Texture2D glowTexture, float songTime, float bpm, float hype)
    {
        // LV1 uses local stage lights only. A missing glow texture is safer
        // than falling back to solid rectangles, which would tint the scene.
        if (glowTexture == null) return;

        bpm = bpm > 0f ? bpm : 120f;
        var beatPosition = Mathf.Max(0f, songTime) * bpm / 60f;
        var beatPhase = beatPosition - Mathf.Floor(beatPosition);
        var beatImpulse = Mathf.Exp(-beatPhase * 8f);

        const float colorHoldSeconds = 3.8f;
        const float colorBlendSeconds = .8f;
        var switchPosition = Mathf.Max(0f, songTime) / colorHoldSeconds;
        var switchIndex = Mathf.FloorToInt(switchPosition);
        var secondsIntoSwitch = (switchPosition - switchIndex) *
                                colorHoldSeconds;
        var colorBlend = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(secondsIntoSwitch / colorBlendSeconds));

        // Keep the beat response gentle: it raises brightness by roughly 3%
        // and decays smoothly instead of producing a screen flash.
        var alpha = .115f + beatImpulse * .032f;
        alpha *= Mathf.Lerp(.90f, 1.06f, Mathf.Clamp01(hype / 100f));

        for (var index = 0; index < LevelOneColors.Length; index++)
        {
            var previousColor = LevelOneColors[
                ColorAtSwitch(switchIndex - 1, index)];
            var currentColor = LevelOneColors[
                ColorAtSwitch(switchIndex, index)];
            var color = Color.Lerp(previousColor, currentColor, colorBlend);
            var breathe = .94f + Mathf.Sin(songTime * .72f + index * 2.1f) *
                          .06f;

            DrawSoftLight(LevelOneBeamRect(viewport, index),
                (index - 1) * 24f, glowTexture,
                color, alpha * breathe);

            var pool = new Rect(viewport.x + 485f + index * 80f,
                viewport.y + 600f, 250f, 132f);
            GUI.color = new Color(color.r, color.g, color.b,
                alpha * .62f * breathe);
            GUI.DrawTexture(pool, glowTexture, ScaleMode.StretchToFill, true);
        }
        GUI.color = Color.white;
    }

    private static int ColorAtSwitch(int switchIndex, int lightIndex)
    {
        if (switchIndex < 0) switchIndex = 0;
        // Six permutations keep all three LV1 colors visible while changing
        // which overhead fixture projects each color every few seconds.
        var permutation = RawPermutation(switchIndex);
        if (switchIndex > 0 &&
            permutation == RawPermutation(switchIndex - 1))
            permutation = (permutation + 1) % 6;
        switch (permutation)
        {
            case 0: return lightIndex;
            case 1: return lightIndex == 0 ? 0 : 3 - lightIndex;
            case 2: return lightIndex == 0 ? 1 : lightIndex == 1 ? 0 : 2;
            case 3: return lightIndex == 0 ? 1 : lightIndex == 1 ? 2 : 0;
            case 4: return lightIndex == 0 ? 2 : lightIndex == 1 ? 0 : 1;
            default: return 2 - lightIndex;
        }
    }

    private static int RawPermutation(int switchIndex)
    {
        return PositiveHash(unchecked(
            switchIndex * 1103515245 + 12345)) % 6;
    }

    private static Rect LevelOneBeamRect(Rect viewport, int lightIndex)
    {
        switch (lightIndex)
        {
            case 0:
                return new Rect(viewport.x + 395f, viewport.y - 105f,
                    230f, 760f);
            case 1:
                return new Rect(viewport.x + 575f, viewport.y - 120f,
                    230f, 785f);
            default:
                return new Rect(viewport.x + 755f, viewport.y - 105f,
                    230f, 760f);
        }
    }

    private static int PositiveHash(int value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 0x45d9f3b;
            value ^= value >> 16;
            return value & 0x7fffffff;
        }
    }

    private static void DrawSoftLight(Rect rect, float angle,
        Texture2D glowTexture, Color color, float alpha)
    {
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, rect.center);
        GUI.color = new Color(color.r, color.g, color.b,
            Mathf.Clamp01(alpha));
        GUI.DrawTexture(rect, glowTexture, ScaleMode.StretchToFill, true);
        GUI.matrix = matrix;
    }
}
