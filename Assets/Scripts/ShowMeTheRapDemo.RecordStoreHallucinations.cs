using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
#if UNITY_EDITOR
    private static readonly bool RecordStoreHallucinationDebugPanelVisible = false;
#endif

    private const string RecordStoreDemonResource =
        "UI/RecordStoreHallucinations/RecordDemonFrames";
    private const string RecordStoreHallucinationBattleResource =
        "Audio/RecordStoreHallucinations/FinalBossBattle";
    private const float RecordStoreHallucinationIntroDuration = .52f;

    private RecordStoreHallucinationController
        recordStoreHallucinationController;
    private float recordStoreHallucinationStartedAt;
    private float recordStoreHallucinationFlashUntil;
    private int recordStoreHallucinationDebugDoseOverride;
    private AudioSource recordStoreHallucinationAudioSource;
    private AudioSource recordStoreHallucinationAmbienceSource;
    private AudioClip recordStoreHallucinationIntroClip;
    private AudioClip recordStoreHallucinationLoopClip;
    private AudioClip recordStoreHallucinationBattleClip;
    private float recordStoreHallucinationOriginalBgmVolume = .18f;
    private bool recordStoreHallucinationUsesMainBgmSource;
    private Texture2D recordStoreDemonTexture;
    private bool recordStoreDemonTextureOwned;
    private Texture2D recordStoreHallucinationDiscTexture;

    private RecordStoreHallucinationController RecordStoreHallucinations()
    {
        if (recordStoreHallucinationController == null)
            recordStoreHallucinationController =
                new RecordStoreHallucinationController();
        return recordStoreHallucinationController;
    }

    private bool RecordStoreHallucinationActive()
    {
        return recordStoreHallucinationController != null &&
               recordStoreHallucinationController.IsActive;
    }

    private int RecordStoreHallucinationDose()
    {
#if UNITY_EDITOR
        if (RecordStoreHallucinationDebugPanelVisible &&
            recordStoreHallucinationDebugDoseOverride > 0)
            return recordStoreHallucinationDebugDoseOverride;
#endif
        return playerAlteredState != null && playerAlteredState.IsActive
            ? CurrentPillFxLevel() : 0;
    }

    private void TryBeginRecordStoreHallucinationOnEntry()
    {
        var dose = RecordStoreHallucinationDose();
        var controller = RecordStoreHallucinations();
        if (!controller.TryTrigger(dose, UnityEngine.Random.value,
                UnityEngine.Random.Range(0, int.MaxValue)))
            return;
        BeginRecordStoreHallucinationPresentation();
    }

    private void ForceRecordStoreHallucination(string id)
    {
        CleanupHallucination();
        if (!RecordStoreHallucinations().ForceTrigger(id)) return;
        BeginRecordStoreHallucinationPresentation();
    }

    private void BeginRecordStoreHallucinationPresentation()
    {
        recordStorePage = RecordStorePageFloor;
        recordStoreHallucinationStartedAt = Time.unscaledTime;
        recordStoreHallucinationFlashUntil = Time.unscaledTime + .12f;
        recordStoreOwnerShowingSales = false;
        recordStoreOwnerNotice = "";
        PlayRecordStoreHallucinationAudio();
    }

    private void UpdateRecordStoreHallucinationLifecycle()
    {
        if (!RecordStoreHallucinationActive()) return;
        if (!recordStoreOpen)
        {
            CleanupHallucination();
            return;
        }
        EnsureRecordStoreHallucinationBattleMusic();
    }

    private void EnsureRecordStoreHallucinationBattleMusic()
    {
        var controller = RecordStoreHallucinations();
        var definition = controller.ActiveDefinition;
        if (definition == null || controller.VisualsRestored ||
            (definition.style != HallucinationStyle.FinalBoss &&
             definition.style != HallucinationStyle.RecordDemon))
            return;
        if (recordStoreHallucinationBattleClip == null)
            recordStoreHallucinationBattleClip = LoadBundledAudioClip(
                RecordStoreHallucinationBattleResource);
        var battleClip = recordStoreHallucinationBattleClip;
        if (battleClip == null || recordStoreBgmSource == null) return;
        if (battleClip.loadState == AudioDataLoadState.Unloaded)
            battleClip.LoadAudioData();

        if (!recordStoreHallucinationUsesMainBgmSource ||
            recordStoreBgmSource.clip != battleClip)
        {
            recordStoreHallucinationOriginalBgmVolume =
                recordStoreBgmSource.volume;
            recordStoreHallucinationUsesMainBgmSource = true;
            recordStoreBgmSource.Stop();
            recordStoreBgmSource.clip = battleClip;
            recordStoreBgmSource.loop = true;
            recordStoreBgmSource.pitch = 1f;
            recordStoreBgmSource.volume = .72f;
            recordStoreBgmSource.time = 0f;
            recordStoreBgmSource.Play();
#if UNITY_EDITOR
            Debug.Log("Record-store battle BGM started: " +
                      battleClip.name);
#endif
            return;
        }
        if (!recordStoreBgmSource.isPlaying)
        {
            recordStoreBgmSource.time = 0f;
            recordStoreBgmSource.Play();
        }
    }

    private void AdvanceRecordStoreHallucination()
    {
        var controller = RecordStoreHallucinations();
        if (!controller.IsActive) return;
        var wasRestored = controller.VisualsRestored;
        if (!controller.AdvanceLine())
        {
            recordStoreHallucinationFlashUntil = Time.unscaledTime + .10f;
            RestoreRecordStoreHallucinationPresentation();
            return;
        }
        if (!wasRestored && controller.VisualsRestored)
        {
            recordStoreHallucinationFlashUntil = Time.unscaledTime + .13f;
            RestoreRecordStoreHallucinationAudio();
        }
        PlayReleaseSfx(releaseTickClip,
            .82f + controller.LineIndex * .008f, .20f);
    }

    /// <summary>
    /// Restores every transient store presentation value. Safe to call more
    /// than once and intentionally does not touch inventory, sales, tasks, or
    /// saved career data.
    /// </summary>
    private void CleanupHallucination()
    {
        var hadPresentation = RecordStoreHallucinationActive() ||
                              recordStoreHallucinationIntroClip != null ||
                              recordStoreHallucinationLoopClip != null;
        if (recordStoreHallucinationController != null)
            recordStoreHallucinationController.CleanupHallucination();
        if (hadPresentation)
            RestoreRecordStoreHallucinationPresentation();
    }

    private void DisposeRecordStoreHallucinationResources()
    {
        CleanupHallucination();
        if (recordStoreDemonTextureOwned && recordStoreDemonTexture != null)
            Destroy(recordStoreDemonTexture);
        if (recordStoreHallucinationDiscTexture != null)
            Destroy(recordStoreHallucinationDiscTexture);
        recordStoreDemonTexture = null;
        recordStoreDemonTextureOwned = false;
        recordStoreHallucinationDiscTexture = null;
        recordStoreHallucinationBattleClip = null;
        recordStoreHallucinationUsesMainBgmSource = false;
    }

    private void RestoreRecordStoreHallucinationPresentation()
    {
        RestoreRecordStoreHallucinationAudio();
        recordStoreHallucinationStartedAt = 0f;
    }

    private void RestoreRecordStoreHallucinationAudio()
    {
        if (recordStoreHallucinationAudioSource != null)
        {
            recordStoreHallucinationAudioSource.Stop();
            recordStoreHallucinationAudioSource.clip = null;
        }
        if (recordStoreHallucinationAmbienceSource != null)
        {
            recordStoreHallucinationAmbienceSource.Stop();
            recordStoreHallucinationAmbienceSource.clip = null;
        }
        DestroyRecordStoreHallucinationClip(ref recordStoreHallucinationIntroClip);
        DestroyRecordStoreHallucinationClip(ref recordStoreHallucinationLoopClip);
        if (recordStoreBgmSource != null)
        {
            if (recordStoreHallucinationUsesMainBgmSource)
            {
                recordStoreHallucinationUsesMainBgmSource = false;
                recordStoreBgmSource.Stop();
                if (recordStoreOpen) PlayRecordStoreBgm();
            }
            else
            {
                recordStoreBgmSource.volume =
                    recordStoreHallucinationOriginalBgmVolume;
            }
        }
    }

    private static void DestroyRecordStoreHallucinationClip(ref AudioClip clip)
    {
        if (clip == null) return;
        if (Application.isPlaying) Destroy(clip);
        else DestroyImmediate(clip);
        clip = null;
    }

    private void PlayRecordStoreHallucinationAudio()
    {
        var definition = RecordStoreHallucinations().ActiveDefinition;
        if (definition == null) return;
        AudioClip battleClip = null;
        if (definition.style == HallucinationStyle.FinalBoss ||
            definition.style == HallucinationStyle.RecordDemon)
        {
            if (recordStoreHallucinationBattleClip == null)
                recordStoreHallucinationBattleClip =
                    LoadBundledAudioClip(
                        RecordStoreHallucinationBattleResource);
            battleClip = recordStoreHallucinationBattleClip;
            if (battleClip != null &&
                battleClip.loadState == AudioDataLoadState.Unloaded)
                battleClip.LoadAudioData();
        }
        if (recordStoreBgmSource != null)
        {
            recordStoreHallucinationOriginalBgmVolume =
                recordStoreBgmSource.volume;
            if (battleClip != null)
            {
                // Replace the source that is already known to be audible and
                // registered with the pill-music mix. A separate raw source
                // can be skipped by that routing during an altered-state mix.
                recordStoreHallucinationUsesMainBgmSource = true;
                recordStoreBgmSource.Stop();
                recordStoreBgmSource.clip = battleClip;
                recordStoreBgmSource.loop = true;
                recordStoreBgmSource.pitch = 1f;
                recordStoreBgmSource.volume = .72f;
                recordStoreBgmSource.time = 0f;
                recordStoreBgmSource.Play();
#if UNITY_EDITOR
                Debug.Log("Record-store battle BGM started: " +
                          battleClip.name);
#endif
            }
            else
            {
                recordStoreBgmSource.volume = .035f;
            }
        }
        if (recordStoreHallucinationAudioSource == null)
        {
            recordStoreHallucinationAudioSource =
                gameObject.AddComponent<AudioSource>();
            recordStoreHallucinationAudioSource.playOnAwake = false;
            recordStoreHallucinationAudioSource.spatialBlend = 0f;
            recordStoreHallucinationAudioSource.ignoreListenerPause = true;
            recordStoreHallucinationAudioSource.priority = 0;
        }
        if (recordStoreHallucinationAmbienceSource == null)
        {
            recordStoreHallucinationAmbienceSource =
                gameObject.AddComponent<AudioSource>();
            recordStoreHallucinationAmbienceSource.playOnAwake = false;
            recordStoreHallucinationAmbienceSource.spatialBlend = 0f;
            recordStoreHallucinationAmbienceSource.ignoreListenerPause = true;
            recordStoreHallucinationAmbienceSource.priority = 1;
        }
        recordStoreHallucinationIntroClip =
            BuildRecordStoreHallucinationClip(definition.style, false);
        if (battleClip == null)
            recordStoreHallucinationLoopClip =
                BuildRecordStoreHallucinationClip(definition.style, true);
        recordStoreHallucinationAudioSource.loop = false;
        recordStoreHallucinationAudioSource.volume = .36f;
        recordStoreHallucinationAudioSource.pitch = 1f;
        recordStoreHallucinationAudioSource.clip =
            recordStoreHallucinationIntroClip;
        recordStoreHallucinationAudioSource.Play();
        var ambienceClip = recordStoreHallucinationUsesMainBgmSource
            ? null
            : battleClip != null
                ? battleClip : recordStoreHallucinationLoopClip;
        if (ambienceClip != null)
        {
            recordStoreHallucinationAmbienceSource.loop = true;
            recordStoreHallucinationAmbienceSource.volume =
                battleClip != null ? .72f : .20f;
            recordStoreHallucinationAmbienceSource.clip = ambienceClip;
            recordStoreHallucinationAmbienceSource.Play();
        }
    }

    private static AudioClip BuildRecordStoreHallucinationClip(
        HallucinationStyle style, bool ambience)
    {
        const int sampleRate = 22050;
        var duration = ambience ? 1.8f : .48f;
        var samples = Mathf.RoundToInt(sampleRate * duration);
        var data = new float[samples];
        var baseFrequency = style == HallucinationStyle.RecordDemon ? 48f :
            style == HallucinationStyle.SealedRival ? 185f :
            style == HallucinationStyle.FinalBoss ? 92f : 260f;
        var seed = 1907 + (int)style * 977 + (ambience ? 71 : 0);
        var random = new System.Random(seed);
        for (var index = 0; index < samples; index++)
        {
            var t = index / (float)sampleRate;
            var envelope = ambience
                ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / duration)) * .18f
                : Mathf.Exp(-5.2f * t);
            var sweep = ambience ? 1f + .04f * Mathf.Sin(t * 3.1f) :
                Mathf.Lerp(1.8f, .55f, t / duration);
            var tone = Mathf.Sin(2f * Mathf.PI * baseFrequency * sweep * t);
            var upper = Mathf.Sin(2f * Mathf.PI * baseFrequency * 2.01f * t);
            var noise = (float)(random.NextDouble() * 2.0 - 1.0);
            data[index] = Mathf.Clamp((tone * .58f + upper * .19f +
                                       noise * (ambience ? .22f : .10f)) *
                                      envelope, -.8f, .8f);
        }
        var clip = AudioClip.Create(
            "Record Store Hallucination " + style +
            (ambience ? " Ambience" : " Sting"), samples, 1, sampleRate,
            false);
        clip.SetData(data, 0);
        return clip;
    }

    private Vector2 RecordStoreHallucinationShakeOffset()
    {
        if (!RecordStoreHallucinationActive()) return Vector2.zero;
        var controller = RecordStoreHallucinations();
        if (controller.VisualsRestored) return Vector2.zero;
        var elapsed = Time.unscaledTime - recordStoreHallucinationStartedAt;
        var introStrength = elapsed < .20f
            ? Mathf.Lerp(8f, 0f, elapsed / .20f) : 0f;
        var strength = Mathf.Max(introStrength,
            controller.ActiveDefinition.screenShake);
        return new Vector2(
            Mathf.Sin(Time.unscaledTime * 83f) * strength,
            Mathf.Cos(Time.unscaledTime * 67f) * strength * .65f);
    }

    private void DrawRecordStoreHallucinationBackdrop()
    {
        if (!RecordStoreHallucinationActive()) return;
        var controller = RecordStoreHallucinations();
        if (controller.VisualsRestored) return;
        var style = controller.ActiveDefinition.style;
        var tint = style == HallucinationStyle.RecordDemon
            ? new Color(.52f, .015f, .02f, .25f)
            : style == HallucinationStyle.SealedRival
                ? new Color(.09f, .01f, .15f, .48f)
                : style == HallucinationStyle.FinalBoss
                    ? new Color(.005f, .002f, .025f, .64f)
                    : new Color(.01f, .24f, .46f, .28f);
        GUI.color = tint;
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        if (style == HallucinationStyle.SealedRival)
        {
            EnsureRecordStoreHallucinationDiscTexture();
            GUI.color = new Color(.88f, .035f, .055f, .82f);
            GUI.DrawTexture(new Rect(800f, 82f, 250f, 250f),
                recordStoreHallucinationDiscTexture);
            DrawHallucinationSpeedLines(new Color(.92f, .16f, .28f, .38f));
        }
        else if (style == HallucinationStyle.PirateLegend)
        {
            DrawHallucinationWaves();
            DrawHallucinationFloatingPaper();
        }
        else if (style == HallucinationStyle.RecordDemon)
            DrawHallucinationSpeedLines(new Color(1f, .16f, .04f, .18f));
        GUI.color = Color.white;
    }

    private void EnsureRecordStoreHallucinationDiscTexture()
    {
        if (recordStoreHallucinationDiscTexture != null) return;
        const int size = 96;
        recordStoreHallucinationDiscTexture =
            new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        var center = (size - 1) * .5f;
        var radius = center - 1f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = x - center;
                var dy = y - center;
                pixels[y * size + x] = dx * dx + dy * dy <= radius * radius
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(255, 255, 255, 0);
            }
        recordStoreHallucinationDiscTexture.SetPixels32(pixels);
        recordStoreHallucinationDiscTexture.Apply();
        recordStoreHallucinationDiscTexture.filterMode = FilterMode.Point;
    }

    private void DrawHallucinationSpeedLines(Color color)
    {
        var oldMatrix = GUI.matrix;
        GUI.color = color;
        for (var index = 0; index < 12; index++)
        {
            var y = 90f + index * 45f;
            var length = 180f + (index * 73 % 330);
            var pivot = new Vector2(590f, 380f);
            GUIUtility.RotateAroundPivot(index % 2 == 0 ? -12f : 12f, pivot);
            GUI.DrawTexture(new Rect(index % 2 == 0 ? 20f : 1180f - length,
                y, length, 2f), whiteTexture);
            GUI.matrix = oldMatrix;
        }
    }

    private void DrawHallucinationWaves()
    {
        for (var row = 0; row < 4; row++)
        {
            var y = 435f + row * 38f;
            var drift = Mathf.Repeat(Time.unscaledTime * (22f + row * 5f), 64f);
            for (var x = -64f; x < 1180f; x += 64f)
            {
                GUI.color = new Color(.18f, .72f, 1f, .16f + row * .035f);
                GUI.DrawTexture(new Rect(x + drift, y, 42f, 4f), whiteTexture);
                GUI.DrawTexture(new Rect(x + drift + 34f, y - 5f, 17f, 4f),
                    whiteTexture);
            }
        }
    }

    private void DrawHallucinationFloatingPaper()
    {
        var oldMatrix = GUI.matrix;
        for (var index = 0; index < 6; index++)
        {
            var x = 110f + index * 177f;
            var y = 112f + Mathf.Sin(Time.unscaledTime * 1.7f + index) * 28f;
            var rect = new Rect(x, y, 34f, 22f);
            GUIUtility.RotateAroundPivot(-18f + index * 7f, rect.center);
            GUI.color = new Color(.96f, .90f, .70f, .76f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.matrix = oldMatrix;
        }
    }

    private bool DrawRecordStoreHallucinationOwnerOverride(Rect drawRect)
    {
        if (!RecordStoreHallucinationActive()) return false;
        var controller = RecordStoreHallucinations();
        if (controller.VisualsRestored ||
            controller.ActiveDefinition.style != HallucinationStyle.RecordDemon)
            return false;
        EnsureRecordStoreDemonTexture();
        if (recordStoreDemonTexture == null) return false;
        var phase = Mathf.FloorToInt(Time.unscaledTime / .30f) % 4;
        // All four source frames have the same transparent padding: visible
        // pixels occupy vertical UV 0.173–0.832. Crop that padding and anchor
        // the visible waist to the owner's existing bottom edge, otherwise
        // the sprite appears to float above the counter.
        const float visibleUvBottom = .173f;
        const float visibleUvTop = .832f;
        var visibleUvHeight = visibleUvTop - visibleUvBottom;
        var uncroppedHeight = drawRect.height * 1.40f;
        var monsterHeight = uncroppedHeight * visibleUvHeight;
        var monster = new Rect(drawRect.center.x - drawRect.width * .70f,
            drawRect.yMax - monsterHeight,
            drawRect.width * 1.40f, monsterHeight);
        var uv = new Rect(phase * .25f, visibleUvBottom,
            .25f, visibleUvHeight);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(monster, recordStoreDemonTexture, uv,
            true);
        return true;
    }

    private void EnsureRecordStoreDemonTexture()
    {
        if (recordStoreDemonTexture != null) return;
        var source = Resources.Load<Texture2D>(RecordStoreDemonResource);
        if (source == null) return;
        try
        {
            var pixels = source.GetPixels32();
            for (var index = 0; index < pixels.Length; index++)
            {
                var pixel = pixels[index];
                var maximum = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
                var minimum = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
                if (minimum > 214 && maximum - minimum < 18) pixel.a = 0;
                pixels[index] = pixel;
            }
            recordStoreDemonTexture = new Texture2D(source.width,
                source.height, TextureFormat.RGBA32, false);
            recordStoreDemonTexture.SetPixels32(pixels);
            recordStoreDemonTexture.Apply();
            recordStoreDemonTexture.filterMode = FilterMode.Point;
            recordStoreDemonTexture.wrapMode = TextureWrapMode.Clamp;
            recordStoreDemonTextureOwned = true;
        }
        catch (UnityException)
        {
            recordStoreDemonTexture = source;
            recordStoreDemonTextureOwned = false;
        }
    }

    private void DrawRecordStoreHallucinationOwnerEchoes(Texture2D texture,
        Rect uv, Rect drawRect)
    {
        if (!RecordStoreHallucinationActive()) return;
        var controller = RecordStoreHallucinations();
        if (controller.VisualsRestored ||
            controller.ActiveDefinition.style != HallucinationStyle.SealedRival)
            return;
        for (var index = 3; index >= 1; index--)
        {
            GUI.color = new Color(.30f, .02f, .12f, .12f * index);
            var echo = drawRect;
            echo.x -= index * 24f;
            GUI.DrawTextureWithTexCoords(echo, texture, uv, true);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordStoreHallucinationOwnerAccessories(Rect owner)
    {
        if (!RecordStoreHallucinationActive()) return;
        var controller = RecordStoreHallucinations();
        if (controller.VisualsRestored ||
            controller.ActiveDefinition.style != HallucinationStyle.SealedRival)
            return;
        GUI.color = new Color(.13f, .12f, .19f, .96f);
        GUI.DrawTexture(new Rect(owner.x + owner.width * .20f,
            owner.y + owner.height * .20f, owner.width * .58f, 7f),
            whiteTexture);
        GUI.color = new Color(.70f, .035f, .12f, .92f);
        GUI.DrawTexture(new Rect(owner.x + owner.width * .30f,
            owner.y + owner.height * .51f, owner.width * .58f, 10f),
            whiteTexture);
        GUI.DrawTexture(new Rect(owner.x + owner.width * .70f,
            owner.y + owner.height * .51f, owner.width * .45f, 5f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreHallucination()
    {
        if (!RecordStoreHallucinationActive()) return;
        var controller = RecordStoreHallucinations();
        var definition = controller.ActiveDefinition;
        var elapsed = Time.unscaledTime - recordStoreHallucinationStartedAt;
        if (elapsed < RecordStoreHallucinationIntroDuration)
        {
            DrawRecordStoreHallucinationIntro(elapsed);
            DrawRecordStoreHallucinationDebugPanel();
            return;
        }

        if (!controller.VisualsRestored)
        {
            if (definition.useBossUI) DrawRecordStoreFakeBossHud();
            if (definition.style == HallucinationStyle.PirateLegend)
                DrawRecordStoreWantedPoster();
        }
        var lines = definition.dialogue;
        if (lines == null || lines.Length == 0) return;
        var lineIndex = Mathf.Clamp(controller.LineIndex, 0, lines.Length - 1);
        DrawRecordStoreHallucinationDialogue(lines[lineIndex]);
        DrawRecordStoreHallucinationDebugPanel();
    }

    private void DrawRecordStoreHallucinationIntro(float elapsed)
    {
        var progress = Mathf.Clamp01(elapsed /
                                     RecordStoreHallucinationIntroDuration);
        GUI.color = new Color(.35f, .02f, .42f,
            .28f * (1f - progress));
        for (var row = 0; row < 14; row++)
        {
            var offset = Mathf.Sin(row * 3.7f + elapsed * 92f) * 36f;
            GUI.DrawTexture(new Rect(offset, row * 55f, 1180f, 4f),
                whiteTexture);
        }
        if (Time.unscaledTime < recordStoreHallucinationFlashUntil)
        {
            GUI.color = new Color(1f, 1f, 1f, .88f);
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordStoreHallucinationDialogue(
        HallucinationDialogueLine line)
    {
        if (line.speaker == HallucinationSpeaker.System)
        {
            DrawRecordStoreHallucinationSystemLine(line.localizationKey);
            return;
        }
        var panel = new Rect(70f, 568f, 1040f, 142f);
        DrawFeyaDialogueFrame(panel);
        var speaker = line.speaker == HallucinationSpeaker.Player
            ? Loc("story.dialogue.me")
            : Loc("story.record_store.owner.name");
        var speakerStyle = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            fontStyle = UsesEnglishContent()
                ? FontStyle.Bold : FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        speakerStyle.normal.textColor =
            line.speaker == HallucinationSpeaker.Player ? beatIce : acid;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 7f,
            panel.width - 56f, 30f), speaker,
            FitSingleLineStyle(speakerStyle, speaker, panel.width - 56f));
        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 23,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 32f, panel.y + 38f,
            panel.width - 64f, 74f), Loc(line.localizationKey), dialogueStyle);
        var skipStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.LowerRight
        };
        skipStyle.normal.textColor = new Color(.72f, .74f, .88f);
        GUI.Label(new Rect(panel.x + 30f, panel.yMax - 25f,
            panel.width - 60f, 16f), Loc("hallucination.continue"),
            skipStyle);
        UseHandCursor(panel);
        if (UiButton(panel, GUIContent.none, GUIStyle.none))
            AdvanceRecordStoreHallucination();
    }

    private void DrawRecordStoreHallucinationSystemLine(string key)
    {
        var critical = key == "hallucination_finalboss_critical";
        var panel = critical
            ? new Rect(315f, 287f, 550f, 126f)
            : new Rect(300f, 205f, 580f, 250f);
        GUI.color = critical
            ? new Color(.55f, .015f, .035f, .97f)
            : new Color(.015f, .008f, .035f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = critical ? new Color(1f, .91f, .24f) : beatIce;
        DrawOutline(panel, critical ? 5f : 3f);
        GUI.color = Color.white;
        var style = new GUIStyle(titleStyle)
        {
            fontSize = critical ? 39 : 23,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(22, 22, 18, 18)
        };
        style.normal.textColor = critical ? new Color(1f, .95f, .35f) :
            Color.white;
        GUI.Label(panel, Loc(key), style);
        UseHandCursor(panel);
        if (UiButton(panel, GUIContent.none, GUIStyle.none))
            AdvanceRecordStoreHallucination();
    }

    private void DrawRecordStoreFakeBossHud()
    {
        var boss = new Rect(344f, 76f, 720f, 92f);
        GUI.color = new Color(.01f, .006f, .025f, .94f);
        GUI.DrawTexture(boss, whiteTexture);
        GUI.color = new Color(.72f, .12f, .28f);
        DrawOutline(boss, 3f);
        var nameStyle = new GUIStyle(titleStyle)
        {
            fontSize = 19,
            fontStyle = UsesEnglishContent()
                ? FontStyle.Bold : FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        nameStyle.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(boss.x + 18f, boss.y + 7f, 520f, 32f),
            SettingsText("唱片恶魔　等级 ???",
                "RECORD DEMON   LV. ???"), nameStyle);
        DrawHallucinationHpBar(new Rect(boss.x + 18f, boss.y + 50f,
            boss.width - 36f, 22f), 1f, new Color(.80f, .04f, .18f));

        var player = new Rect(50f, 405f, 260f, 88f);
        GUI.color = new Color(.01f, .006f, .025f, .94f);
        GUI.DrawTexture(player, whiteTexture);
        GUI.color = beatIce;
        DrawOutline(player, 2f);
        GUI.color = Color.white;
        GUI.Label(new Rect(player.x + 14f, player.y + 5f,
            player.width - 28f, 32f),
            SettingsText("7 级说唱歌手", "LV. 7 RAPPER"), nameStyle);
        DrawHallucinationHpBar(new Rect(player.x + 14f, player.y + 50f,
            player.width - 28f, 18f), .22f, new Color(.25f, .78f, .95f));
    }

    private void DrawHallucinationHpBar(Rect rect, float fill, Color color)
    {
        GUI.color = new Color(.12f, .10f, .16f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            (rect.width - 6f) * Mathf.Clamp01(fill), rect.height - 6f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreWantedPoster()
    {
        var poster = new Rect(86f, 92f, 252f, 326f);
        GUI.color = new Color(.10f, .05f, .02f, .30f);
        GUI.DrawTexture(new Rect(poster.x + 8f, poster.y + 8f,
            poster.width, poster.height), whiteTexture);
        GUI.color = new Color(.90f, .77f, .53f, .96f);
        GUI.DrawTexture(poster, whiteTexture);
        GUI.color = new Color(.22f, .10f, .045f);
        DrawOutline(poster, 5f);
        var heading = new GUIStyle(titleStyle)
        {
            fontSize = 35,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        heading.normal.textColor = new Color(.22f, .10f, .045f);
        GUI.Label(new Rect(poster.x + 12f, poster.y + 16f,
            poster.width - 24f, 50f),
            SettingsText("通缉令", "WANTED"), heading);

        if (recordStoreOwnerIdleTexture == null)
        {
            var source = LoadBundledTexture(RecordStoreOwnerIdleResource);
            if (source != null)
                recordStoreOwnerIdleTexture =
                    BuildRecordStoreFixtureCutout(source);
            if (recordStoreOwnerIdleTexture != null)
            {
                recordStoreOwnerIdleTexture.filterMode = FilterMode.Point;
                recordStoreOwnerIdleTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }
        var portrait = new Rect(poster.center.x - 64f, poster.y + 72f,
            128f, 120f);
        GUI.color = new Color(.22f, .10f, .045f);
        GUI.DrawTexture(portrait, whiteTexture);
        if (recordStoreOwnerIdleTexture != null)
        {
            GUI.color = Color.white;
            // First animation frame, cropped to the owner's head and
            // shoulders so it reads as a portrait rather than a full sprite.
            GUI.DrawTextureWithTexCoords(
                new Rect(portrait.x + 4f, portrait.y + 4f,
                    portrait.width - 8f, portrait.height - 8f),
                recordStoreOwnerIdleTexture,
                new Rect(.025f, .43f, .20f, .40f), true);
        }
        else
        {
            EnsureRecordStoreHallucinationDiscTexture();
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(portrait.center.x - 55f,
                portrait.center.y - 55f, 110f, 110f),
                recordStoreHallucinationDiscTexture);
        }
        var body = new GUIStyle(smallStyle)
        {
            fontSize = 15,
            fontStyle = UsesEnglishContent()
                ? FontStyle.Bold : FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        body.normal.textColor = new Color(.22f, .10f, .045f);
        GUI.Label(new Rect(poster.x + 16f, poster.y + 197f,
            poster.width - 32f, 45f),
            Loc("story.record_store.owner.name"), body);
        GUI.Label(new Rect(poster.x + 16f, poster.y + 238f,
            poster.width - 32f, 32f),
            SettingsText("悬赏金额", "BOUNTY"), body);
        heading.fontSize = 29;
        GUI.Label(new Rect(poster.x + 16f, poster.y + 278f,
            poster.width - 32f, 36f),
            SettingsText("47 元", "$47"), heading);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreHallucinationTransitionFlash()
    {
        if (Time.unscaledTime >= recordStoreHallucinationFlashUntil) return;
        GUI.color = new Color(1f, 1f, 1f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreHallucinationDebugPanel()
    {
#if UNITY_EDITOR
        if (!RecordStoreHallucinationDebugPanelVisible)
            return;

        var active = RecordStoreHallucinationActive();
        var panel = active
            ? new Rect(934f, 12f, 224f, 42f)
            : new Rect(16f, 72f, 214f, 286f);
        // The shared 18 px button style reserves 12 px of vertical padding on
        // both sides. These compact debug rows need their own metrics or the
        // pixel font is cropped down to a thin horizontal slice.
        var debugButtonStyle = new GUIStyle(buttonStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 3, 3),
            margin = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = new Color(.012f, .007f, .026f, .95f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.63f, .30f, .92f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;
        if (active)
        {
            if (UiButton(new Rect(panel.x + 8f, panel.y + 6f,
                    panel.width - 16f, 30f), "DEBUG · FORCE CLEANUP",
                    debugButtonStyle))
                CleanupHallucination();
            return;
        }
        var label = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        label.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 8f, panel.y + 7f,
            panel.width - 16f, 34f), "DEBUG · HALLUCINATION", label);
        if (UiButton(new Rect(panel.x + 8f, panel.y + 43f, 95f, 32f),
                "SET DOSE 3", debugButtonStyle))
            recordStoreHallucinationDebugDoseOverride = 3;
        if (UiButton(new Rect(panel.x + 111f, panel.y + 43f, 95f, 32f),
                "SET DOSE 4", debugButtonStyle))
            recordStoreHallucinationDebugDoseOverride = 4;
        var dose = recordStoreHallucinationDebugDoseOverride > 0
            ? recordStoreHallucinationDebugDoseOverride
            : RecordStoreHallucinationDose();
        if (UiButton(new Rect(panel.x + 8f, panel.y + 81f,
                panel.width - 16f, 32f), "TRIGGER RANDOM · DOSE " + dose,
                debugButtonStyle))
        {
            var controller = RecordStoreHallucinations();
            controller.TryTrigger(Mathf.Max(3, dose), 0f,
                UnityEngine.Random.Range(0, int.MaxValue));
            if (controller.IsActive) BeginRecordStoreHallucinationPresentation();
        }
        var ids = new[]
        {
            "record_demon", "ninja_rival", "final_boss", "pirate_legend"
        };
        var labels = new[]
        {
            "RECORD DEMON", "SEALED RIVAL", "FINAL BOSS", "LEGENDARY RECORD"
        };
        for (var index = 0; index < ids.Length; index++)
            if (UiButton(new Rect(panel.x + 8f,
                    panel.y + 119f + index * 38f,
                    panel.width - 16f, 32f), labels[index], debugButtonStyle))
                ForceRecordStoreHallucination(ids[index]);
#endif
    }
}
