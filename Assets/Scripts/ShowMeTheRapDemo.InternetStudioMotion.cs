using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int InternetWaveformColumns = 72;
    private const float InternetWaveformCaptureInterval = .18f;

    private Material internetStudioMotionMaterial;
    private RenderTexture internetStudioMotionRenderTexture;
    private Texture2D internetStudioWaveformTexture;
    private Color32[] internetStudioWaveformPixels;
    private float[] internetStudioWaveformTargets;
    private float[] internetStudioWaveformDisplay;
    private float nextInternetWaveformCaptureAt;
    private bool internetStudioMotionFrameReady;

    private Texture InternetStudioMotionTexture()
    {
        if (UsesWideInternetRoomBackground())
            return internetStudioTexture;
        return internetStudioMotionFrameReady &&
               internetStudioMotionRenderTexture != null
            ? (Texture) internetStudioMotionRenderTexture
            : internetStudioTexture;
    }

    private void EnsureInternetStudioMotionResources()
    {
        if (internetStudioTexture == null) return;
        if (internetStudioMotionMaterial == null)
        {
            var shader = Resources.Load<Shader>(
                "Shaders/InternetStudioMusicMotion");
            if (shader == null)
                shader = Shader.Find(
                    "Hidden/RapOrDie/InternetStudioMusicMotion");
            if (InternetStudioMotionShaderUsable(shader))
            {
                internetStudioMotionMaterial = new Material(shader)
                {
                    name = "Rap Or Die Internet Studio Music Motion",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
        }

        if (internetStudioMotionMaterial == null ||
            !InternetStudioMotionShaderUsable(
                internetStudioMotionMaterial.shader))
        {
            internetStudioMotionFrameReady = false;
            return;
        }

        if (internetStudioWaveformTexture == null)
        {
            internetStudioWaveformTexture = new Texture2D(
                InternetWaveformColumns, 1, TextureFormat.RGBA32, false)
            {
                name = "Internet Studio Live Waveform",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            internetStudioWaveformPixels =
                new Color32[InternetWaveformColumns];
            internetStudioWaveformTargets =
                new float[InternetWaveformColumns];
            internetStudioWaveformDisplay =
                new float[InternetWaveformColumns];
            internetStudioMotionMaterial.SetTexture("_WaveTex",
                internetStudioWaveformTexture);
        }

        if (internetStudioMotionRenderTexture != null &&
            (internetStudioMotionRenderTexture.width !=
                 internetStudioTexture.width ||
             internetStudioMotionRenderTexture.height !=
                 internetStudioTexture.height))
        {
            internetStudioMotionRenderTexture.Release();
            Destroy(internetStudioMotionRenderTexture);
            internetStudioMotionRenderTexture = null;
            internetStudioMotionFrameReady = false;
        }

        if (internetStudioMotionRenderTexture == null)
        {
            internetStudioMotionRenderTexture = new RenderTexture(
                internetStudioTexture.width, internetStudioTexture.height, 0,
                RenderTextureFormat.ARGB32)
            {
                name = "Rap Or Die Animated Internet Studio",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            internetStudioMotionRenderTexture.Create();
            internetStudioMotionFrameReady = false;
        }
    }

    private void UpdateInternetStudioMotion()
    {
        if (!internetStudioActive) return;
        if (UsesWideInternetRoomBackground())
        {
            internetStudioMotionFrameReady = false;
            return;
        }
        EnsureInternetStudioMotionResources();
        if (internetStudioTexture == null ||
            internetStudioMotionMaterial == null ||
            internetStudioMotionRenderTexture == null ||
            internetStudioWaveformTexture == null ||
            !InternetStudioMotionShaderUsable(
                internetStudioMotionMaterial.shader))
        {
            internetStudioMotionFrameReady = false;
            return;
        }

        var energy = 0f;
        for (var band = 0; band < studioMeterLevels.Length; band++)
            energy = Mathf.Max(energy, studioMeterLevels[band]);

        var playing = lobbyBgmSource != null && lobbyBgmSource.isPlaying &&
                      lobbyBgmSource.volume > .001f;
        if (Time.unscaledTime >= nextInternetWaveformCaptureAt)
        {
            nextInternetWaveformCaptureAt = Time.unscaledTime +
                                            InternetWaveformCaptureInterval;
            var framePeak = 0f;
            for (var column = 0; column < InternetWaveformColumns; column++)
            {
                var peak = 0f;
                if (playing)
                {
                    var start = column * studioWaveformSamples.Length /
                                InternetWaveformColumns;
                    for (var sample = 0; sample < 7; sample++)
                        peak = Mathf.Max(peak, Mathf.Abs(
                            studioWaveformSamples[(start + sample) %
                                studioWaveformSamples.Length]));
                }
                internetStudioWaveformTargets[column] = peak;
                framePeak = Mathf.Max(framePeak, peak);
            }

            // AudioSource output is deliberately quiet in this room. Scale
            // every captured frame by its own loudest sample so the monitor
            // keeps the music's real peaks and valleys instead of collapsing
            // into an almost-flat line. Room energy still controls the final
            // amount, so stronger beats visibly hit harder.
            var audibleFrame = playing && framePeak > .0005f;
            for (var column = 0; column < InternetWaveformColumns; column++)
            {
                var normalized = audibleFrame
                    ? internetStudioWaveformTargets[column] / framePeak
                    : 0f;
                internetStudioWaveformTargets[column] =
                    Mathf.Pow(Mathf.Clamp01(normalized), .72f) *
                    Mathf.Lerp(.72f, 1f, energy);
            }
        }

        var waveformBlend = 1f - Mathf.Exp(-8.5f *
                                            Time.unscaledDeltaTime);
        for (var column = 0; column < InternetWaveformColumns; column++)
        {
            internetStudioWaveformDisplay[column] = Mathf.Lerp(
                internetStudioWaveformDisplay[column],
                internetStudioWaveformTargets[column], waveformBlend);
            var value = (byte) Mathf.RoundToInt(
                internetStudioWaveformDisplay[column] * 255f);
            internetStudioWaveformPixels[column] =
                new Color32(value, value, value, 255);
        }
        internetStudioWaveformTexture.SetPixels32(
            internetStudioWaveformPixels);
        internetStudioWaveformTexture.Apply(false, false);

        internetStudioMotionMaterial.SetFloat("_MotionTime",
            Time.unscaledTime);
        internetStudioMotionMaterial.SetFloat("_MusicEnergy", energy);
        // This updater only runs inside the internet studio. The room itself
        // owns the monitor animation, so brief BGM fades must not collapse the
        // waveform back to the thin baked line.
        internetStudioMotionMaterial.SetFloat("_MusicPlaying", 1f);
        internetStudioMotionMaterial.SetFloat("_BassEnergy",
            studioMeterLevels.Length > 1
                ? Mathf.Max(studioMeterLevels[0], studioMeterLevels[1])
                : energy);
        Graphics.Blit(internetStudioTexture,
            internetStudioMotionRenderTexture,
            internetStudioMotionMaterial);
        internetStudioMotionFrameReady = true;
    }

    private static bool InternetStudioMotionShaderUsable(Shader shader)
    {
        if (shader == null || !shader.isSupported) return false;
#if UNITY_EDITOR
        if (UnityEditor.ShaderUtil.ShaderHasError(shader)) return false;
#endif
        return true;
    }

    private void DisposeInternetStudioMotionResources()
    {
        if (internetStudioMotionRenderTexture != null)
        {
            internetStudioMotionRenderTexture.Release();
            Destroy(internetStudioMotionRenderTexture);
            internetStudioMotionRenderTexture = null;
        }
        if (internetStudioWaveformTexture != null)
        {
            Destroy(internetStudioWaveformTexture);
            internetStudioWaveformTexture = null;
        }
        internetStudioWaveformPixels = null;
        internetStudioWaveformTargets = null;
        internetStudioWaveformDisplay = null;
        internetStudioMotionFrameReady = false;
        if (internetStudioMotionMaterial == null) return;
        Destroy(internetStudioMotionMaterial);
        internetStudioMotionMaterial = null;
    }

    private bool UsesWideInternetRoomBackground()
    {
        return modularRoomController != null &&
               modularRoomController.InternetStaticBackground != null &&
               internetStudioTexture ==
               modularRoomController.InternetStaticBackground;
    }
}
