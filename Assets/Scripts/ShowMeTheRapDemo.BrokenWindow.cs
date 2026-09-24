using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private sealed class WindowGlassShard
    {
        public int spriteIndex;
        public Vector2 startPosition;
        public Vector2 endPosition;
        public Vector2 position;
        public float startRotation;
        public float rotation;
        public float endRotation;
        public float scale;
        public float lifetime;
        public float age;
    }

    // Persisted room state. False leaves the original room background fully
    // untouched; true adds the damaged glass replacement above it.
    private bool windowBroken;
    private Texture2D brokenWindowOverlayTexture;
    private Texture2D glassShardSpriteSheet;
    private Texture2D paperWrappedStoneTexture;
    private Texture2D threatNotePaperTexture;
    private WindowGlassShard[] activeWindowGlassShards;

    private bool threatRockEventPlayed;
    private bool threatRockEventPending;
    private bool threatRockCanInteract;
    private bool threatNoteOpen;
    private bool paperWrappedStoneThrowActive;
    private bool paperWrappedStoneWindowImpactTriggered;
    private bool paperWrappedStoneWindowWasBrokenAtTrigger;
    private float paperWrappedStoneThrowStartedAt;
    private float windowBreakShakeStartedAt = -10f;
    private AudioClip windowCrashClip;

    private const float WindowImpactAt = .25f;
    private const float PaperWrappedStoneFlightDuration = .52f;
    private const float PaperWrappedStoneSettleDelay = .06f;
    private const float WindowBreakShakeDuration = .13f;

    internal void TriggerWindowBreak()
    {
        if (paperWrappedStoneThrowActive) return;

        // A debug replay may start from a save in which the window is already
        // broken. Temporarily reveal the untouched background again so the
        // replacement overlay appears only on the authored impact frame.
        paperWrappedStoneWindowWasBrokenAtTrigger = windowBroken;
        windowBroken = false;
        activeWindowGlassShards = null;
        paperWrappedStoneThrowActive = true;
        paperWrappedStoneWindowImpactTriggered = false;
        threatRockCanInteract = false;
        paperWrappedStoneThrowStartedAt = Time.unscaledTime;
    }

    private void BeginWindowGlassShardFx()
    {
        var impact = new Vector2(585f, 192f);
        var shards = new[]
        {
            // Fixed, authored center burst. These are endpoints, not forces.
            new { offset = new Vector2(-112f, -8f), scale = .92f, rotation = -82f, life = .42f },
            new { offset = new Vector2(108f, -12f), scale = .84f, rotation = 76f, life = .38f },
            new { offset = new Vector2(-78f, -72f), scale = .70f, rotation = -118f, life = .34f },
            new { offset = new Vector2(76f, -68f), scale = .66f, rotation = 126f, life = .36f },
            new { offset = new Vector2(-70f, 82f), scale = .78f, rotation = -96f, life = .46f },
            new { offset = new Vector2(72f, 94f), scale = .72f, rotation = 112f, life = .44f },
            new { offset = new Vector2(-18f, -104f), scale = .46f, rotation = -154f, life = .30f },
            new { offset = new Vector2(20f, 112f), scale = .50f, rotation = 168f, life = .40f },
            new { offset = new Vector2(102f, 58f), scale = .42f, rotation = 142f, life = .32f }
        };
        var rotations = new[]
            { -18f, 27f, 73f, -56f, 8f, 41f, -35f, 62f, 14f };

        activeWindowGlassShards = new WindowGlassShard[shards.Length];
        for (var i = 0; i < shards.Length; i++)
        {
            var shard = shards[i];
            activeWindowGlassShards[i] = new WindowGlassShard
            {
                spriteIndex = i,
                startPosition = impact,
                endPosition = impact + shard.offset,
                position = impact,
                startRotation = rotations[i],
                rotation = rotations[i],
                endRotation = rotations[i] + shard.rotation,
                scale = shard.scale,
                lifetime = shard.life
            };
        }
    }

    private void UpdateWindowGlassShardFx()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F6) &&
            !showingPrologue && stage == Stage.Brief &&
            !internetStudioActive)
            TriggerWindowBreak();
#endif
        TryTriggerPendingThreatRockEvent();
        UpdatePaperWrappedStoneThrow();
        if (activeWindowGlassShards == null) return;

        var deltaTime = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        var finished = true;
        for (var i = 0; i < activeWindowGlassShards.Length; i++)
        {
            var shard = activeWindowGlassShards[i];
            shard.age += deltaTime;
            var t = Mathf.Clamp01(shard.age / shard.lifetime);
            var burstT = 1f - (1f - t) * (1f - t);
            shard.position = Vector2.LerpUnclamped(shard.startPosition,
                shard.endPosition, burstT);
            shard.rotation = Mathf.Lerp(shard.startRotation,
                shard.endRotation, burstT);
            if (shard.age < shard.lifetime)
                finished = false;
        }

        if (finished)
            activeWindowGlassShards = null;
    }

    private void UpdatePaperWrappedStoneThrow()
    {
        if (!paperWrappedStoneThrowActive) return;

        var age = Time.unscaledTime - paperWrappedStoneThrowStartedAt;
        if (!paperWrappedStoneWindowImpactTriggered && age >= WindowImpactAt)
        {
            paperWrappedStoneWindowImpactTriggered = true;
            var firstBreak = !paperWrappedStoneWindowWasBrokenAtTrigger;
            var firstRockEvent = !threatRockEventPlayed;
            threatRockEventPending = false;
            windowBroken = true;
            threatRockEventPlayed = true;
            windowBreakShakeStartedAt = Time.unscaledTime;
            BeginWindowGlassShardFx();
            PlayWindowCrashSfx();
            if (firstBreak || firstRockEvent)
                SaveCareerProgress();
        }

        if (age >= WindowImpactAt + PaperWrappedStoneFlightDuration +
            PaperWrappedStoneSettleDelay)
        {
            paperWrappedStoneThrowActive = false;
            threatRockCanInteract = true;
        }
    }

    private void TryTriggerPendingThreatRockEvent()
    {
        if (!threatRockEventPending || threatRockEventPlayed ||
            paperWrappedStoneThrowActive)
            return;

        // The victory is settled inside the arena, but the authored event is
        // allowed to begin only after every covering page has been dismissed
        // and the player can actually see the studio window.
        var studioVisible = !showingPrologue && stage == Stage.Brief &&
                            !livehouseActive && !recordStoreOpen &&
                            !internetStudioActive;
        var modalOpen = dissBattleOpen || phoneOpen || storeOpen ||
                        notebookOpen || microphoneInspectOpen ||
                        cityMapOpen || settingsOpen ||
                        recordStoreOwnerEventActive || feyaArrivalActive ||
                        feyaStudioVisitDialogueActive ||
                        internetEpilogueActive;
        if (!studioVisible || modalOpen)
            return;

        threatRockEventPending = false;
        TriggerWindowBreak();
    }

    private Vector2 WindowBreakShakeOffset()
    {
        var age = Time.unscaledTime - windowBreakShakeStartedAt;
        if (age < 0f || age >= WindowBreakShakeDuration)
            return Vector2.zero;
        var strength = 1f - age / WindowBreakShakeDuration;
        return new Vector2(Mathf.Sin(age * 116f) * 1.8f * strength,
            Mathf.Cos(age * 137f) * 1.1f * strength);
    }

    private void PlayWindowCrashSfx()
    {
        if (windowCrashClip == null)
            windowCrashClip = Resources.Load<AudioClip>(
                "Audio/Studio/WindowCrash");
        if (windowCrashClip == null)
            windowCrashClip = BuildWindowCrashPlaceholder();
        if (windowCrashClip != null)
            PlayReleaseSfx(windowCrashClip, 1f, .82f);
    }

    private static AudioClip BuildWindowCrashPlaceholder()
    {
        const int sampleRate = 44100;
        const float duration = .36f;
        var samples = new float[Mathf.CeilToInt(sampleRate * duration)];
        uint noiseState = 0x4A3B2C1Du;
        for (var i = 0; i < samples.Length; i++)
        {
            var time = i / (float)sampleRate;
            var envelope = Mathf.Exp(-time * 12f);
            noiseState = noiseState * 1664525u + 1013904223u;
            var noise = ((noiseState >> 8) / 8388607.5f) - 1f;
            var glassRing = Mathf.Sin(time * Mathf.PI * 2f * 2870f) *
                            Mathf.Exp(-time * 18f);
            var highTinkle = Mathf.Sin(time * Mathf.PI * 2f * 4310f) *
                             Mathf.Exp(-time * 27f);
            samples[i] = Mathf.Clamp((noise * .62f + glassRing * .25f +
                highTinkle * .13f) * envelope, -1f, 1f);
        }

        var clip = AudioClip.Create("WindowCrash_Placeholder",
            samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void DrawBrokenWindowOverlayLayer()
    {
        if (windowBroken)
        {
            if (brokenWindowOverlayTexture == null)
                brokenWindowOverlayTexture = LoadBundledTexture(
                    "Room/Overlays/BrokenWindowOverlay");
            if (brokenWindowOverlayTexture != null)
            {
                // The opaque authored replacement is clipped to the inside of
                // the right-hand pane. The surrounding frame stays untouched.
                var pane = new Rect(507f, 128f, 104f, 132f);
                GUI.color = Color.white;
                GUI.DrawTexture(pane, brokenWindowOverlayTexture,
                    ScaleMode.StretchToFill, false);
                GUI.color = Color.white;
            }

            DrawWindowGlassShards();
        }

        DrawPaperWrappedStoneThrow();
    }

    private void DrawPaperWrappedStoneThrow()
    {
        if (!paperWrappedStoneThrowActive && !threatRockEventPlayed) return;

        if (paperWrappedStoneTexture == null)
            paperWrappedStoneTexture = LoadBundledTexture(
                "Room/Props/WrappedThreatRock");
        if (paperWrappedStoneTexture == null) return;

        if (!paperWrappedStoneThrowActive)
        {
            DrawSettledThreatRock();
            return;
        }

        var age = Mathf.Max(0f,
            Time.unscaledTime - paperWrappedStoneThrowStartedAt);
        if (age < WindowImpactAt)
            return;

        var flightAge = age - WindowImpactAt;
        Vector2 position;
        float rotation;
        float scale;

        var windowImpact = new Vector2(585f, 192f);
        // Beside the microphone stand, matching the marked reference area.
        var groundRest = new Vector2(250f, 632f);

        if (flightAge < PaperWrappedStoneFlightDuration)
        {
            // One movement only. The paper rock travels on the exact line
            // between the broken pane and its final floor position.
            var t = Mathf.Clamp01(flightAge /
                                  PaperWrappedStoneFlightDuration);
            position = Vector2.LerpUnclamped(windowImpact, groundRest, t);
            rotation = Mathf.Lerp(12f, 252f, t);
            scale = Mathf.Lerp(.76f, 1.16f, t);
        }
        else
        {
            position = groundRest;
            rotation = 252f;
            scale = 1.16f;
        }

        DrawPaperWrappedStone(position, rotation, scale);
    }

    private void DrawSettledThreatRock()
    {
        var center = new Vector2(250f, 632f);
        var hoverOffset = 0f;
        var hitArea = ThreatRockHitArea();
        if (threatRockCanInteract && hitArea.Contains(Event.current.mousePosition))
        {
            hoverOffset = Mathf.Sin(Time.unscaledTime * 5f) * 1.5f;
            UseHandCursor(hitArea);
        }

        DrawThreatRockGroundShadow(center + Vector2.up * hoverOffset);
        DrawPaperWrappedStone(center + Vector2.up * hoverOffset, 252f, 1.16f);

        if (threatRockCanInteract &&
            UiButton(hitArea, GUIContent.none, GUIStyle.none))
            OpenThreatNote();
    }

    private void OpenThreatNote()
    {
        if (!threatRockCanInteract) return;
        threatNoteOpen = true;
    }

    private static Rect ThreatRockHitArea()
    {
        return new Rect(214f, 598f, 72f, 66f);
    }

    private bool ThreatRockBlocksRoomInteraction()
    {
        return threatNoteOpen ||
               (threatRockCanInteract &&
                ThreatRockHitArea().Contains(Event.current.mousePosition));
    }

    private void DrawThreatNoteModal()
    {
        if (!threatNoteOpen) return;

        var note = new Rect(220f, 190f, 740f, 370f);
        var currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0 &&
            !note.Contains(currentEvent.mousePosition))
        {
            threatNoteOpen = false;
            currentEvent.Use();
            return;
        }

        if (threatNotePaperTexture == null)
            threatNotePaperTexture = LoadBundledTexture(
                "Room/Props/ThreatNotePaper");
        if (threatNotePaperTexture == null)
        {
            threatNoteOpen = false;
            return;
        }

        var previousEnabled = GUI.enabled;
        GUI.enabled = true;
        var previousColor = GUI.color;
        GUI.color = new Color(.008f, .006f, .014f, .70f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        // The note is an authored transparent sprite, not a UI panel. Drawing
        // the same alpha silhouette in black creates a soft grounded shadow
        // without introducing another rectangular frame.
        GUI.color = new Color(0f, 0f, 0f, .48f);
        GUI.DrawTexture(new Rect(note.x + 10f, note.y + 13f,
                note.width, note.height), threatNotePaperTexture,
            ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
        GUI.DrawTexture(note, threatNotePaperTexture,
            ScaleMode.ScaleToFit, true);

        var noteStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(10, 10, 8, 8)
        };
        noteStyle.normal.textColor = new Color(.13f, .075f, .065f, 1f);
        GUI.color = Color.white;
        GUI.Label(new Rect(note.x + 128f, note.y + 94f,
                note.width - 256f, note.height - 188f),
            SettingsText("下次见我的时候，\n不会再有人群保护你。",
                "Next time you see me,\nthere won't be a crowd to save you."),
            noteStyle);

        var close = new Rect(note.xMax - 92f, note.y + 42f, 32f, 32f);
        var closeStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold
        };
        closeStyle.normal.textColor = new Color(.16f, .09f, .08f, 1f);
        UseHandCursor(close);
        GUI.Label(close, "×", closeStyle);
        if (UiButton(close, GUIContent.none, GUIStyle.none))
            threatNoteOpen = false;

        GUI.color = previousColor;
        GUI.enabled = previousEnabled;
    }

    private void DrawThreatRockGroundShadow(Vector2 center)
    {
        var previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, .38f);
        GUI.DrawTexture(new Rect(center.x - 26f, center.y + 16f,
            52f, 9f), whiteTexture);
        GUI.color = previousColor;
    }

    private void DrawPaperWrappedStone(Vector2 center, float unusedRotation,
        float scale)
    {
        var aspect = paperWrappedStoneTexture.width /
                     (float)paperWrappedStoneTexture.height;
        var height = 58f * scale;
        var width = height * aspect;
        var destination = new Rect(center.x - width * .5f,
            center.y - height * .5f, width, height);
        var previousColor = GUI.color;
        GUI.color = Color.white;
        // The authored prop is already angled. Keeping its IMGUI rectangle
        // axis-aligned also guarantees the requested scripted position under
        // every Game-view aspect/scale; rotation is visual-only and must not
        // be allowed to alter the flight or settled coordinates.
        GUI.DrawTexture(destination, paperWrappedStoneTexture,
            ScaleMode.ScaleToFit, true);
        GUI.color = previousColor;
    }

    private void DrawWindowGlassShards()
    {
        if (glassShardSpriteSheet == null)
            glassShardSpriteSheet = LoadBundledTexture(
                "Room/FX/GlassShardSpriteSheet");
        if (glassShardSpriteSheet == null) return;

        if (activeWindowGlassShards != null)
        {
            for (var i = 0; i < activeWindowGlassShards.Length; i++)
            {
                var shard = activeWindowGlassShards[i];
                if (shard.age >= shard.lifetime)
                    continue;
                var fadeStart = shard.lifetime * .62f;
                var alpha = shard.age <= fadeStart
                    ? 1f
                    : 1f - Mathf.InverseLerp(fadeStart,
                        shard.lifetime, shard.age);
                DrawWindowGlassShard(shard.spriteIndex, shard.position,
                    shard.rotation, shard.scale, alpha);
            }
        }
    }

    private void DrawWindowGlassShard(int spriteIndex, Vector2 center,
        float rotation, float scale, float alpha)
    {
        const float sourceCellAspect = .4f;
        var height = 43f * scale;
        var width = height * sourceCellAspect;
        var destination = new Rect(center.x - width * .5f,
            center.y - height * .5f, width, height);

        var column = spriteIndex % 5;
        var topRow = spriteIndex < 5;
        var source = new Rect(column * .2f, topRow ? .5f : 0f, .2f, .5f);
        var previousMatrix = GUI.matrix;
        var previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        var pivot = new Vector3(center.x, center.y, 0f);
        GUI.matrix = previousMatrix * Matrix4x4.TRS(pivot,
            Quaternion.Euler(0f, 0f, rotation), Vector3.one) *
            Matrix4x4.Translate(-pivot);
        GUI.DrawTextureWithTexCoords(destination, glassShardSpriteSheet,
            source, true);
        GUI.matrix = previousMatrix;
        GUI.color = previousColor;
    }

}
