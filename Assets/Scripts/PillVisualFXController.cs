using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class PillFXPreset
{
    public float warp;
    public float rgbSplit;
    public float noise;
    public float burstMinSeconds;
    public float burstMaxSeconds;
    public float glitchStrength;
    public float cursorSmoothTime;
    public float cursorMaxOffset;
    public int cursorGhosts;

    public static readonly PillFXPreset[] Levels = {
        new PillFXPreset(),
        new PillFXPreset { warp=.0022f, rgbSplit=.0015f, noise=.13f,
            burstMinSeconds=4.5f, burstMaxSeconds=7f, glitchStrength=.12f,
            cursorSmoothTime=.08f, cursorMaxOffset=20f, cursorGhosts=2 },
        new PillFXPreset { warp=.0048f, rgbSplit=.0035f, noise=.25f,
            burstMinSeconds=3f, burstMaxSeconds=5.5f, glitchStrength=.24f,
            cursorSmoothTime=.12f, cursorMaxOffset=30f, cursorGhosts=3 },
        new PillFXPreset { warp=.009f, rgbSplit=.006f, noise=.38f,
            burstMinSeconds=2f, burstMaxSeconds=4f, glitchStrength=.38f,
            cursorSmoothTime=.17f, cursorMaxOffset=40f, cursorGhosts=5 },
        new PillFXPreset { warp=.016f, rgbSplit=.011f, noise=.54f,
            burstMinSeconds=1.25f, burstMaxSeconds=2.8f, glitchStrength=.62f,
            cursorSmoothTime=.21f, cursorMaxOffset=44f, cursorGhosts=7 }
    };
}

public enum PillGlitchBurst { None, RGB, Bands, Noise, Warp, Ghost }

[Serializable]
public struct PillCursorSettings
{
    public float smoothTime;
    public float driftStrength;
    public float maxOffset;
    public float ghostOpacity;
    public float overshoot;

    public static PillCursorSettings FromIntensity(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);
        return new PillCursorSettings {
            smoothTime = Mathf.Lerp(.04f, .18f, intensity),
            driftStrength = Mathf.Lerp(0f, 4f, intensity),
            maxOffset = Mathf.Lerp(10f, 45f, intensity),
            ghostOpacity = Mathf.Lerp(0f, .30f, intensity),
            overshoot = Mathf.Lerp(0f, 12f, intensity)
        };
    }

    public static PillCursorSettings Extreme => new PillCursorSettings {
        smoothTime = .35f,
        driftStrength = 10f,
        maxOffset = 120f,
        ghostOpacity = .55f,
        overshoot = 28f
    };

    public PillCursorSettings DuringRelease(float progress)
    {
        progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        var remaining = 1f - progress;
        return new PillCursorSettings {
            smoothTime = Mathf.Lerp(smoothTime, .025f, progress),
            driftStrength = driftStrength * remaining,
            maxOffset = Mathf.Lerp(maxOffset, 4f, progress),
            ghostOpacity = ghostOpacity * remaining,
            overshoot = overshoot * remaining
        };
    }

    public PillCursorSettings ForPrecisionInteraction()
    {
        // Mixer drag handles are smaller than the general navigation targets.
        // Trails retain the delayed feeling while the primary cursor stays
        // inside a reliable click tolerance.
        return new PillCursorSettings {
            smoothTime = Mathf.Min(smoothTime, .095f),
            driftStrength = Mathf.Min(driftStrength, 1.25f),
            maxOffset = Mathf.Min(maxOffset, 16f),
            ghostOpacity = Mathf.Min(ghostOpacity, .24f),
            overshoot = Mathf.Min(overshoot, 4f)
        };
    }
}

public sealed class PillGlitchScheduler
{
    private readonly System.Random random = new System.Random();
    private float nextAt;
    private float endsAt;
    public PillGlitchBurst Active { get; private set; }
    public float Strength { get; private set; }
    public float BandY { get; private set; }

    public void Reset(PillFXPreset preset)
    {
        Active = PillGlitchBurst.None;
        endsAt = 0f;
        nextAt = Time.unscaledTime + Range(preset.burstMinSeconds,
            preset.burstMaxSeconds);
    }

    public void Tick(int level, PillFXPreset preset)
    {
        var now = Time.unscaledTime;
        if (Active != PillGlitchBurst.None && now >= endsAt)
            Active = PillGlitchBurst.None;
        if (Active != PillGlitchBurst.None || now < nextAt) return;
        Active = (PillGlitchBurst)random.Next(1, 6);
        Strength = preset.glitchStrength * Range(.72f, 1.25f);
        BandY = Range(.12f, .88f);
        var duration = Active == PillGlitchBurst.Warp
            ? Range(.25f, .42f) : Range(.06f, level == 3 ? .20f : .15f);
        endsAt = now + duration;
        nextAt = endsAt + Range(preset.burstMinSeconds,
            preset.burstMaxSeconds);
    }

    public void Trigger(PillGlitchBurst burst, float strength = 1f)
    {
        Active = burst;
        Strength = Mathf.Max(.1f, strength);
        BandY = Range(.12f, .88f);
        endsAt = Time.unscaledTime + (burst == PillGlitchBurst.Warp ? .4f : .18f);
        nextAt = endsAt + 1.5f;
    }

    private float Range(float min, float max)
        => Mathf.Lerp(min, max, (float)random.NextDouble());
}

public sealed class PillCursorFX
{
    private struct Ghost
    {
        public Vector2 point;
        public float time;
        public float opacity;
    }

    private readonly List<Ghost> history = new List<Ghost>();
    private Vector2 visual;
    private Vector2 springVelocity;
    private Vector2 previousReal;
    private float lastSampleAt;
    private float clickStartedAt = -10f;
    private int clickFrame = -1;
    private bool initialized;
    private Texture2D arrowTexture;

    public void Reset()
    {
        initialized = false;
        springVelocity = Vector2.zero;
        history.Clear();
    }

    public void ObserveClick(bool clicked)
    {
        if (!clicked || clickFrame == Time.frameCount) return;
        clickFrame = Time.frameCount;
        clickStartedAt = Time.unscaledTime;
    }

    public void Draw(Vector2 real, int level, PillCursorSettings settings,
        PillGlitchScheduler scheduler, bool pointerHeld)
    {
        var now = Time.unscaledTime;
        var deltaTime = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .033f);
        if (!initialized)
        {
            visual = previousReal = real;
            lastSampleAt = now;
            initialized = true;
        }

        var realVelocity = (real - previousReal) / deltaTime;
        var realSpeed = realVelocity.magnitude;
        previousReal = real;

        if (pointerHeld)
        {
            // Once a press begins, dragging must feel completely direct. This
            // changes only the rendered cursor; the real IMGUI event already
            // remains at Event.current.mousePosition.
            visual = real;
            springVelocity = Vector2.zero;
            history.Clear();
        }

        // A lightly under-damped spring produces the delayed catch-up and the
        // small overshoot after a fast stop without delaying any real input.
        if (!pointerHeld)
        {
            var response = Mathf.Max(.025f, settings.smoothTime);
            var angularFrequency = 2.25f / response;
            var dampingRatio = Mathf.Lerp(1f, .48f,
                Mathf.Clamp01(settings.overshoot / 15f));
            var distance = Vector2.Distance(visual, real);
            var catchUp = 1f + Mathf.SmoothStep(0f, 3.2f,
                Mathf.InverseLerp(settings.maxOffset * .62f,
                    settings.maxOffset, distance));
            var acceleration = (real - visual) * angularFrequency *
                               angularFrequency * catchUp -
                               springVelocity * (2f * dampingRatio * angularFrequency);
            springVelocity += acceleration * deltaTime;
            springVelocity = Vector2.ClampMagnitude(springVelocity, 1600f);
            visual += springVelocity * deltaTime;
        }

        var offset = visual - real;
        if (offset.magnitude > settings.maxOffset)
        {
            var direction = offset.normalized;
            visual = real + direction * settings.maxOffset;
            var outwardSpeed = Vector2.Dot(springVelocity, direction);
            if (outwardSpeed > 0f) springVelocity -= direction * outwardSpeed;
        }

        var stillness = 1f - Mathf.Clamp01(realSpeed / 360f);
        var drift = new Vector2(Mathf.Sin(now * 1.4f),
            Mathf.Cos(now * 1.1f)) * (pointerHeld ? 0f : settings.driftStrength) *
            Mathf.Lerp(.40f, 1f, stillness);
        var drawPosition = ClampToReal(visual + drift, real, settings.maxOffset);

        if (!pointerHeld && realSpeed > 85f && now - lastSampleAt >= .025f)
        {
            history.Insert(0, new Ghost {
                point = drawPosition,
                time = now,
                opacity = settings.ghostOpacity *
                          Mathf.Clamp01(realSpeed / 620f)
            });
            lastSampleAt = now;
        }
        var ghostLimit = settings.ghostOpacity <= .001f ? 0 :
            Mathf.Clamp(Mathf.CeilToInt(settings.ghostOpacity / .075f), 1, 6);
        while (history.Count > ghostLimit)
            history.RemoveAt(history.Count - 1);
        history.RemoveAll(item => now - item.time > .18f);

        var arrow = EnsureArrowTexture();
        for (var i = history.Count - 1; i >= 0; i--)
        {
            var age = Mathf.Clamp01((now - history[i].time) / .18f);
            var alpha = history[i].opacity * (1f - age) * (1f - age);
            GUI.color = new Color(i % 2 == 0 ? .4f : 1f, .32f, 1f, alpha);
            DrawCursor(arrow, history[i].point, .82f);
        }

        if (!pointerHeld && level == 3 &&
            scheduler.Active == PillGlitchBurst.Ghost)
        {
            GUI.color = new Color(1f, .24f, .75f,
                Mathf.Min(.24f, settings.ghostOpacity));
            DrawCursor(arrow, drawPosition + new Vector2(10f, -6f), .86f);
        }


        var clickScale = ClickScale(now - clickStartedAt);
        var clickShake = now - clickStartedAt < .15f
            ? new Vector2(Mathf.Sin(now * 95f), Mathf.Cos(now * 81f)) * .7f
            : Vector2.zero;
        GUI.color = Color.white;
        DrawCursor(arrow, drawPosition + clickShake, clickScale);
        GUI.color = Color.white;
    }

    private static Vector2 ClampToReal(Vector2 point, Vector2 real, float maxOffset)
    {
        var offset = point - real;
        return offset.magnitude <= maxOffset
            ? point
            : real + offset.normalized * maxOffset;
    }

    private static float ClickScale(float elapsed)
    {
        if (elapsed < 0f || elapsed >= .15f) return 1f;
        if (elapsed < .05f) return Mathf.Lerp(1f, .85f, elapsed / .05f);
        if (elapsed < .10f) return Mathf.Lerp(.85f, 1.05f,
            (elapsed - .05f) / .05f);
        return Mathf.Lerp(1.05f, 1f, (elapsed - .10f) / .05f);
    }

    private Texture2D EnsureArrowTexture()
    {
        if (arrowTexture != null) return arrowTexture;
        const int width = 18;
        const int height = 24;
        var pixels = new Color32[width * height];
        var polygon = new[] { new Vector2(1, 22), new Vector2(1, 2),
            new Vector2(14, 14), new Vector2(8, 15), new Vector2(12, 22),
            new Vector2(9, 23), new Vector2(5, 16) };
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (!InsidePolygon(new Vector2(x + .5f, y + .5f), polygon))
                    continue;
                var border = false;
                for (var oy = -1; oy <= 1 && !border; oy++)
                    for (var ox = -1; ox <= 1; ox++)
                        if (!InsidePolygon(new Vector2(x + ox + .5f,
                                y + oy + .5f), polygon)) { border = true; break; }
                pixels[y * width + x] = border
                    ? new Color32(20, 8, 28, 235)
                    : new Color32(238, 230, 255, 225);
            }
        arrowTexture = new Texture2D(width, height, TextureFormat.RGBA32,
            false) { name = "Pill Cursor Ghost", filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave };
        arrowTexture.SetPixels32(pixels);
        arrowTexture.Apply(false, true);
        return arrowTexture;
    }

    private static bool InsidePolygon(Vector2 point, Vector2[] polygon)
    {
        var inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            if ((polygon[i].y > point.y) != (polygon[j].y > point.y) &&
                point.x < (polygon[j].x - polygon[i].x) *
                (point.y - polygon[i].y) /
                (polygon[j].y - polygon[i].y) + polygon[i].x)
                inside = !inside;
        return inside;
    }

    private static void DrawCursor(Texture2D arrow, Vector2 point, float scale)
    {
        GUI.DrawTexture(new Rect(point.x, point.y, arrow.width * scale,
            arrow.height * scale), arrow, ScaleMode.StretchToFill, true);
    }
}

public sealed class PillFullscreenFX
{
    private Material material;
    private Material colaMaterial;
    private Material chiliMaterial;
    private Material sugarMaterial;
    private readonly System.Random chiliRandom = new System.Random();
    private readonly System.Random sugarRandom = new System.Random();
    private bool chiliWasEnabled;
    private float nextChiliBurstAt;
    private float chiliBurstStartedAt;
    private float chiliBurstEndsAt;
    private float chiliBurstDuration;
    private int chiliBurstSeed;
    private Vector2 chiliBurstCenter = new Vector2(.5f, .5f);
    private bool chiliStrongBurst;
    private bool sugarWasEnabled;
    private float nextSugarBurstAt;
    private float sugarBurstStartedAt;
    private float sugarBurstEndsAt;
    private float sugarBurstDuration;
    private int sugarBurstSeed;
    private Vector2 sugarBurstCenter;

    // Sugar Rush tuning. These values are independent of base pill dose.
    public float SugarBurstIntervalMin = .45f;
    public float SugarBurstIntervalMax = 1.2f;
    public int SugarParticleCount = 64;
    public float SugarParticleSpeed = 1.18f;
    public float SugarParticleLifetime = .62f;
    public float SugarBurstRadius = 205f;
    public float SugarParticleSize = 4.2f;
    public float SugarTrailLength = 16f;
    public float SugarOpacity = .92f;
    public float SugarDistortionPulseStrength = .012f;

    // Chili tuning. The small idle ember layer remains active between bursts.
    public float ChiliCentralSpawnRadius = 58f;
    public int ChiliSparkCount = 44;
    public int ChiliEmberCount = 18;
    public float ChiliSparkSpeed = 1.35f;
    public float ChiliUpwardDrift = 58f;
    public float ChiliParticleLifetime = .76f;
    public float ChiliTrailLength = 20f;
    public float ChiliBurstIntervalMin = .4f;
    public float ChiliBurstIntervalMax = 1.05f;
    public float ChiliHeatDistortionStrength = .005f;
    public float ChiliPulseStrength = .24f;
    public int ChiliFlameCount = 7;
    public float ChiliFlameHeight = 420f;
    public float ChiliFlameWidth = 90f;
    public float ChiliFlameOpacity = .46f;

    private Material EnsureMaterial()
    {
        if (material != null) return material;
        var shader = Shader.Find("Hidden/ShowMeTheRap/PillTripGrab");
        if (shader != null && shader.isSupported)
        {
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        return material;
    }

    private Material EnsureColaMaterial()
    {
        if (colaMaterial != null) return colaMaterial;
        var shader = Resources.Load<Shader>("Shaders/ColaFizz") ??
            Shader.Find("Hidden/ShowMeTheRap/ColaFizz");
        if (shader != null && shader.isSupported)
            colaMaterial = new Material(shader)
                { hideFlags = HideFlags.HideAndDontSave };
        return colaMaterial;
    }

    private Material EnsureSugarMaterial()
    {
        if (sugarMaterial != null) return sugarMaterial;
        var shader = Resources.Load<Shader>("Shaders/SugarRushBurst") ??
            Shader.Find("Hidden/ShowMeTheRap/SugarRushBurst");
        if (shader != null && shader.isSupported)
            sugarMaterial = new Material(shader)
                { hideFlags = HideFlags.HideAndDontSave };
        return sugarMaterial;
    }

    private Material EnsureChiliMaterial()
    {
        if (chiliMaterial != null) return chiliMaterial;
        var shader = Resources.Load<Shader>("Shaders/ChiliEmbers") ??
            Shader.Find("Hidden/ShowMeTheRap/ChiliEmbers");
        if (shader != null && shader.isSupported)
            chiliMaterial = new Material(shader)
                { hideFlags = HideFlags.HideAndDontSave };
        return chiliMaterial;
    }

    private float ChiliRandomRange(float minimum, float maximum)
    {
        return Mathf.Lerp(minimum, maximum,
            (float)chiliRandom.NextDouble());
    }

    private void DrawChiliEmbers(Texture2D pixel, Rect screen, bool enabled)
    {
        if (!enabled)
        {
            chiliWasEnabled = false;
            chiliBurstEndsAt = 0f;
            return;
        }

        var now = Time.unscaledTime;
        if (!chiliWasEnabled)
        {
            chiliWasEnabled = true;
            chiliBurstCenter = new Vector2(
                ChiliRandomRange(.46f, .54f),
                ChiliRandomRange(.44f, .56f));
            nextChiliBurstAt = now + ChiliRandomRange(.12f, .38f);
        }
        if (now >= nextChiliBurstAt && now >= chiliBurstEndsAt)
        {
            chiliBurstDuration = Mathf.Clamp(ChiliParticleLifetime *
                ChiliRandomRange(.82f, 1.18f), .35f, .85f);
            chiliBurstStartedAt = now;
            chiliBurstEndsAt = now + chiliBurstDuration;
            // Keep the seed in a range where mobile/Metal fragment precision
            // still preserves per-particle hash differences.
            chiliBurstSeed = chiliRandom.Next(1, 997);
            chiliBurstCenter = new Vector2(
                ChiliRandomRange(.455f, .545f),
                ChiliRandomRange(.43f, .57f));
            chiliStrongBurst = chiliRandom.NextDouble() < .34;
            var intervalMin = Mathf.Max(.3f, ChiliBurstIntervalMin);
            var intervalMax = Mathf.Max(intervalMin,
                ChiliBurstIntervalMax);
            nextChiliBurstAt = chiliBurstEndsAt + ChiliRandomRange(
                intervalMin, intervalMax);
        }

        var emberMaterial = EnsureChiliMaterial();
        if (emberMaterial == null) return;
        var burstActive = now < chiliBurstEndsAt;
        emberMaterial.SetFloat("_BurstActive", burstActive ? 1f : 0f);
        emberMaterial.SetFloat("_BurstProgress", burstActive
            ? Mathf.Clamp01((now - chiliBurstStartedAt) /
                chiliBurstDuration) : 0f);
        emberMaterial.SetVector("_BurstCenter", new Vector4(
            chiliBurstCenter.x, chiliBurstCenter.y, 0f, 0f));
        emberMaterial.SetFloat("_BurstSeed", chiliBurstSeed);
        emberMaterial.SetFloat("_StrongBurst", chiliStrongBurst ? 1f : 0f);
        emberMaterial.SetFloat("_CentralSpawnRadius", Mathf.Clamp(
            ChiliCentralSpawnRadius, 5f, 120f));
        emberMaterial.SetFloat("_SparkCount",
            Mathf.Clamp(ChiliSparkCount, 1, 48));
        emberMaterial.SetFloat("_EmberCount",
            Mathf.Clamp(ChiliEmberCount, 0, 24));
        emberMaterial.SetFloat("_SparkSpeed",
            Mathf.Clamp(ChiliSparkSpeed, .25f, 2.5f));
        emberMaterial.SetFloat("_UpwardDrift",
            Mathf.Clamp(ChiliUpwardDrift, 0f, 120f));
        emberMaterial.SetFloat("_TrailLength",
            Mathf.Clamp(ChiliTrailLength, 0f, 35f));
        emberMaterial.SetFloat("_Opacity", .92f);
        emberMaterial.SetFloat("_HeatDistortionStrength", Mathf.Clamp(
            ChiliHeatDistortionStrength, 0f, .015f));
        emberMaterial.SetFloat("_PulseStrength", Mathf.Clamp(
            ChiliPulseStrength, 0f, .5f));
        emberMaterial.SetFloat("_FlameCount",
            Mathf.Clamp(ChiliFlameCount, 0, 8));
        emberMaterial.SetFloat("_FlameHeight",
            Mathf.Clamp(ChiliFlameHeight, 20f, 560f));
        emberMaterial.SetFloat("_FlameWidth",
            Mathf.Clamp(ChiliFlameWidth, 8f, 140f));
        emberMaterial.SetFloat("_FlameOpacity",
            Mathf.Clamp01(ChiliFlameOpacity));
        Graphics.DrawTexture(screen, pixel, emberMaterial);
    }

    private float SugarRandomRange(float minimum, float maximum)
    {
        return Mathf.Lerp(minimum, maximum,
            (float)sugarRandom.NextDouble());
    }

    private void DrawSugarBurst(Texture2D pixel, Rect screen, bool enabled)
    {
        if (!enabled)
        {
            sugarWasEnabled = false;
            sugarBurstEndsAt = 0f;
            return;
        }

        var now = Time.unscaledTime;
        if (!sugarWasEnabled)
        {
            sugarWasEnabled = true;
            nextSugarBurstAt = now + SugarRandomRange(.10f, .32f);
        }
        if (now >= nextSugarBurstAt && now >= sugarBurstEndsAt)
        {
            sugarBurstDuration = Mathf.Clamp(SugarParticleLifetime *
                SugarRandomRange(.72f, 1.28f), .3f, .7f);
            sugarBurstStartedAt = now;
            sugarBurstEndsAt = now + sugarBurstDuration;
            // Large float seeds caused the GPU hash to collapse many particles
            // onto the same path on Metal.
            sugarBurstSeed = sugarRandom.Next(1, 997);
            sugarBurstCenter = new Vector2(
                SugarRandomRange(.14f, .86f),
                SugarRandomRange(.16f, .84f));
            var intervalMin = Mathf.Max(.2f, SugarBurstIntervalMin);
            var intervalMax = Mathf.Max(intervalMin,
                SugarBurstIntervalMax);
            nextSugarBurstAt = sugarBurstEndsAt + SugarRandomRange(
                intervalMin, intervalMax);
        }
        if (now >= sugarBurstEndsAt) return;

        var burstMaterial = EnsureSugarMaterial();
        if (burstMaterial == null) return;
        burstMaterial.SetFloat("_BurstProgress", Mathf.Clamp01(
            (now - sugarBurstStartedAt) / sugarBurstDuration));
        burstMaterial.SetVector("_BurstCenter", new Vector4(
            sugarBurstCenter.x, sugarBurstCenter.y, 0f, 0f));
        burstMaterial.SetFloat("_BurstSeed", sugarBurstSeed);
        burstMaterial.SetFloat("_ParticleCount",
            Mathf.Clamp(SugarParticleCount, 1, 64));
        burstMaterial.SetFloat("_ParticleSpeed",
            Mathf.Clamp(SugarParticleSpeed, .25f, 2.5f));
        burstMaterial.SetFloat("_BurstRadius",
            Mathf.Clamp(SugarBurstRadius, 30f, 300f));
        burstMaterial.SetFloat("_ParticleSize",
            Mathf.Clamp(SugarParticleSize, .5f, 8f));
        burstMaterial.SetFloat("_TrailLength",
            Mathf.Clamp(SugarTrailLength, 0f, 30f));
        burstMaterial.SetFloat("_Opacity", Mathf.Clamp01(SugarOpacity));
        burstMaterial.SetFloat("_DistortionPulseStrength", Mathf.Clamp(
            SugarDistortionPulseStrength, 0f, .025f));
        Graphics.DrawTexture(screen, pixel, burstMaterial);
    }

    public void Draw(Texture2D pixel, Rect screen, int level,
        PillFXPreset preset, PillGlitchScheduler scheduler, float intensity,
        bool[] foodMix)
    {
        var pulse = level > 0 && scheduler.Active == PillGlitchBurst.Warp
            ? 2f : 1f;
        var wave = Mathf.Sin(Time.unscaledTime * 1.8f) * preset.warp * pulse;
        var colaEnabled = foodMix != null && foodMix[0];
        var chiliEnabled = foodMix != null && foodMix[1];
        var sugarEnabled = foodMix != null && foodMix[2];
        var otherIngredientEnabled = foodMix != null &&
            (foodMix[3] || foodMix[4]);
        var effectMaterial = level > 0 || otherIngredientEnabled
            ? EnsureMaterial() : null;
        if (effectMaterial != null)
        {
            var active = level > 0 ? scheduler.Active : PillGlitchBurst.None;
            effectMaterial.SetFloat("_DistortionStrength", preset.warp * pulse * intensity);
            effectMaterial.SetFloat("_RGBSplitStrength", preset.rgbSplit * intensity *
                (active == PillGlitchBurst.RGB ? 3.2f : 1f));
            effectMaterial.SetFloat("_NoiseAmount", preset.noise * intensity * .10f *
                (active == PillGlitchBurst.Noise ? 2.7f : 1f));
            effectMaterial.SetFloat("_GlitchAmount",
                active == PillGlitchBurst.Bands ? scheduler.Strength * intensity : 0f);
            effectMaterial.SetFloat("_GlitchOffset",
                Mathf.Sin(Time.unscaledTime * 31f) * (.012f + level * .005f));
            effectMaterial.SetFloat("_GlitchBandY", scheduler.BandY);
            effectMaterial.SetFloat("_GhostAmount",
                active == PillGlitchBurst.Ghost && level >= 2 ? .16f * intensity : 0f);
            // Each ingredient has its own fixed contribution. Dose intensity
            // affects only the base pill parameters above.
            effectMaterial.SetFloat("_Coffee", foodMix != null && foodMix[3] ? 1f : 0f);
            effectMaterial.SetFloat("_Sedative", foodMix != null && foodMix[4] ? 1f : 0f);
            Graphics.DrawTexture(screen, pixel, effectMaterial);
        }
        if (colaEnabled)
        {
            var fizzMaterial = EnsureColaMaterial();
            if (fizzMaterial != null)
                Graphics.DrawTexture(screen, pixel, fizzMaterial);
        }
        DrawChiliEmbers(pixel, screen, chiliEnabled);
        DrawSugarBurst(pixel, screen, sugarEnabled);
        GUI.color = new Color(.15f, .72f, 1f, .06f * level * intensity);
        GUI.DrawTexture(new Rect(screen.x + wave * screen.width, screen.y,
            3f + level * 2f, screen.height), pixel);
        GUI.color = new Color(1f, .12f, .62f, .06f * level * intensity);
        GUI.DrawTexture(new Rect(screen.xMax - 3f - level * 2f - wave * screen.width,
            screen.y, 3f + level * 2f, screen.height), pixel);

        var seed = Mathf.FloorToInt(Time.unscaledTime * (8f + level * 4f));
        var random = new System.Random(seed ^ level * 7919);
        var noiseBoost = scheduler.Active == PillGlitchBurst.Noise ? 2.8f : 1f;
        var flecks = Mathf.RoundToInt((28 + level * 32) * preset.noise * noiseBoost * intensity);
        for (var i = 0; i < flecks; i++)
        {
            GUI.color = new Color(.75f, .62f, 1f,
                (.09f + (float)random.NextDouble() * .13f) * noiseBoost);
            GUI.DrawTexture(new Rect(random.Next(0, (int)screen.width),
                random.Next(0, (int)screen.height), random.Next(1, 8),
                random.NextDouble() < .9 ? 1f : 2f), pixel);
        }
        if (level > 0 && (scheduler.Active == PillGlitchBurst.Bands ||
            scheduler.Active == PillGlitchBurst.RGB))
        {
            var y = screen.y + scheduler.BandY * screen.height;
            var height = 7f + level * 6f;
            GUI.color = new Color(.05f, .8f, 1f, .10f + scheduler.Strength * .25f);
            GUI.DrawTexture(new Rect(screen.x, y, screen.width, height), pixel);
            GUI.color = new Color(1f, .08f, .55f, .09f + scheduler.Strength * .22f);
            GUI.DrawTexture(new Rect(screen.x, y + height + 3f,
                screen.width, Mathf.Max(2f, height * .35f)), pixel);
        }
        GUI.color = Color.white;
    }
}

public sealed class GlobalPillFXController
{
    private readonly PillGlitchScheduler scheduler = new PillGlitchScheduler();
    private readonly PillCursorFX cursor = new PillCursorFX();
    private readonly PillFullscreenFX fullscreen = new PillFullscreenFX();
    private readonly bool[] foodMix = new bool[5];
    private bool foodMixActive;
    private int level;
    private float intensity;
    private bool recovering;
    private float recoveryStartedAt;
    private float recoveryEndsAt;
    private float cursorReleaseEndsAt;
    private float cursorReleaseFromIntensity;
    private float cursorIntensity;
    private bool debugCursorOverride;
    private PillCursorSettings debugCursorSettings;
    public int Level => level;

    public void SetFoodMix(bool[] ingredients, bool active)
    {
        foodMixActive = active;
        for (var i = 0; i < foodMix.Length; i++)
            foodMix[i] = active && ingredients != null &&
                         i < ingredients.Length && ingredients[i];
    }

    public void TriggerBurst(PillGlitchBurst burst)
    {
        if (level > 0) scheduler.Trigger(burst,
            PillFXPreset.Levels[level].glitchStrength);
    }

    public void ForceLevel(int value)
    {
        recovering = false;
        cursor.ObserveClick(Input.GetMouseButtonDown(0));
        value = Mathf.Clamp(value, 0, PillFXPreset.Levels.Length - 1);
        intensity = PlayerAlteredState.IntensityForDose(value);
        cursorIntensity = intensity;
        SetPillLevel(value);
        SetSystemCursorEffectActive(value > 0);
    }

    public void SetPillLevel(int value)
    {
        value = Mathf.Clamp(value, 0, PillFXPreset.Levels.Length - 1);
        if (value == level) { if (level > 0) scheduler.Tick(level, PillFXPreset.Levels[level]); return; }
        level = value;
        if (level == 0) cursor.Reset();
        if (level > 0) scheduler.Reset(PillFXPreset.Levels[level]);
    }

    public void UpdateEffect(bool active, float targetIntensity)
    {
        cursor.ObserveClick(Input.GetMouseButtonDown(0));
        if (recovering)
        {
            var cursorReleaseProgress = Mathf.InverseLerp(recoveryStartedAt,
                cursorReleaseEndsAt, Time.unscaledTime);
            cursorIntensity = cursorReleaseFromIntensity *
                              (1f - Mathf.SmoothStep(0f, 1f,
                                  cursorReleaseProgress));
            SetSystemCursorEffectActive(cursorReleaseProgress < 1f);
            if (Time.unscaledTime >= recoveryEndsAt)
            {
                recovering = false;
                intensity = 0f;
                cursorIntensity = 0f;
                SetPillLevel(0);
                SetSystemCursorEffectActive(false);
                return;
            }
            var progress = Mathf.InverseLerp(recoveryStartedAt,
                recoveryEndsAt, Time.unscaledTime);
            intensity = Mathf.Lerp(1.15f, 0f, Mathf.SmoothStep(0f, 1f, progress));
            SetPillLevel(PillFXPreset.Levels.Length - 1);
            return;
        }
        intensity = active ? Mathf.Clamp01(targetIntensity) : 0f;
        cursorIntensity = intensity;
        var targetLevel = !active ? 0 : intensity >= .90f ? 4 :
            intensity >= .60f ? 3 : intensity >= .30f ? 2 : 1;
        SetPillLevel(targetLevel);
        SetSystemCursorEffectActive(active);
    }

    public void BeginRecovery(float seconds)
    {
        recovering = true;
        recoveryStartedAt = Time.unscaledTime;
        recoveryEndsAt = recoveryStartedAt + Mathf.Clamp(seconds, .5f, 1f);
        cursorReleaseEndsAt = recoveryStartedAt + Mathf.Clamp(seconds * .55f,
            .3f, .5f);
        cursorReleaseFromIntensity = Mathf.Max(.35f, cursorIntensity);
        cursorIntensity = cursorReleaseFromIntensity;
        intensity = 1.15f;
        SetPillLevel(PillFXPreset.Levels.Length - 1);
        SetSystemCursorEffectActive(true);
        scheduler.Trigger(PillGlitchBurst.Bands, .75f);
    }

    public void Draw(Texture2D pixel, Rect screen, Vector2 realMouse,
        bool precisionInteraction)
    {
        if (level <= 0 && !foodMixActive ||
            Event.current.type != EventType.Repaint) return;
        var preset = PillFXPreset.Levels[level];
        if (level > 0) scheduler.Tick(level, preset);
        fullscreen.Draw(pixel, screen, level, preset, scheduler,
            level > 0 ? Mathf.Max(.05f, intensity) : 0f, foodMix);
        var releaseProgress = recovering
            ? Mathf.InverseLerp(recoveryStartedAt, cursorReleaseEndsAt,
                Time.unscaledTime)
            : 0f;
        if (level > 0 && (!recovering || releaseProgress < 1f))
        {
            var cursorSettings = debugCursorOverride
                ? debugCursorSettings
                : PillCursorSettings.FromIntensity(cursorIntensity);
            if (precisionInteraction && !debugCursorOverride)
                cursorSettings = cursorSettings.ForPrecisionInteraction();
            if (recovering)
                cursorSettings = cursorSettings.DuringRelease(releaseProgress);
            cursor.Draw(realMouse, level, cursorSettings, scheduler,
                Input.GetMouseButton(0));
        }
        GUI.color = Color.white;
    }

    public void ConfigureDebugCursor(bool enabled, PillCursorSettings settings)
    {
        debugCursorOverride = enabled;
        debugCursorSettings = settings;
    }

    private static void SetSystemCursorEffectActive(bool active)
    {
        // Only the native cursor image is hidden. Input.mousePosition and all
        // IMGUI hit-testing remain untouched and therefore stay immediate.
        Cursor.visible = !active;
    }

    public Vector2 WaveformOffset(int bar)
    {
        if (level < 2) return Vector2.zero;
        var amount = level == 2 ? 1.2f : 2.8f;
        if (scheduler.Active == PillGlitchBurst.Bands) amount *= 2f;
        return new Vector2(Mathf.Sin(Time.unscaledTime * 6f + bar * 1.7f) * amount,
            Mathf.Cos(Time.unscaledTime * 4f + bar * .8f) * amount * .45f);
    }
}
