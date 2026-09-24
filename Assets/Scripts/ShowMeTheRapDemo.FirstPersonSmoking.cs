using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const float FirstPersonSmokingDuration = 4.8f;
    private const float FirstPersonSmokingPickupAt = .86f;
    private const float FirstPersonSmokingSmokeAt = 2.35f;
    private const float FirstPersonSmokingEffectAt = 2.72f;
    private bool firstPersonSmokingActive;
    private float firstPersonSmokingStartedAt;
    private int firstPersonSmokingDose;
    private bool[] firstPersonSmokingIngredients;
    private bool firstPersonSmokingDebugOnly;
    private AudioSource firstPersonSmokingAudio;
    private AudioClip firstPersonSmokingIgnitionClip;
    private AudioClip firstPersonSmokingInhaleClip;
    private AudioClip firstPersonSmokingExhaleClip;
    private Texture2D firstPersonSmokingPuffTexture;
    private Texture2D firstPersonSmokingSoftCircle;
    private bool firstPersonSmokingIgnitionPlayed;
    private bool firstPersonSmokingInhalePlayed;
    private bool firstPersonSmokingExhalePlayed;
    private bool firstPersonSmokingProductResolved;

    private bool TryBeginFirstPersonSmokingSequence(int dose,
        bool[] ingredients)
    {
        if (firstPersonSmokingActive || pillEffectActive || FoodMixActive() ||
            pillBlackoutActive || ingredients == null ||
            ingredients.Length != StoreFoodNames.Length || dose < 0 ||
            dose > 5) return false;
        var pillCount = drugInventory == null ? 0 : drugInventory.ownedCount;
        if (dose > pillCount) return false;
        var hasProduct = dose > 0;
        for (var index = 0; index < ingredients.Length; index++)
        {
            if (!ingredients[index]) continue;
            if (storeFoodInventory[index] <= 0) return false;
            hasProduct = true;
        }
        if (!hasProduct) return false;

        StartFirstPersonSmokingSequence(dose, ingredients, false);
        return true;
    }

    private void StartFirstPersonSmokingSequence(int dose, bool[] ingredients,
        bool debugOnly)
    {
        firstPersonSmokingDose = dose;
        firstPersonSmokingIngredients = ingredients == null
            ? new bool[StoreFoodNames.Length] : (bool[])ingredients.Clone();
        firstPersonSmokingDebugOnly = debugOnly;
        firstPersonSmokingStartedAt = Time.unscaledTime;
        firstPersonSmokingIgnitionPlayed = false;
        firstPersonSmokingInhalePlayed = false;
        firstPersonSmokingExhalePlayed = false;
        firstPersonSmokingProductResolved = false;
        firstPersonSmokingActive = true;
        foodMixDialogOpen = false;
        phoneOpen = false;
        EnsureFirstPersonSmokingPrototypeResources();
        AudioListener.volume = masterVolume;
    }

    private void BeginFirstPersonSmokingDebug()
    {
        StartFirstPersonSmokingSequence(2,
            new[] { true, false, false, false, false }, true);
    }

    private void DrawFirstPersonSmokingDebugLauncher()
    {
        var rect = new Rect(816f, 143f, 220f, 42f);
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawTitleCutPanel(rect, hovered
            ? new Color(.32f, .10f, .42f, .98f)
            : new Color(.045f, .018f, .065f, .96f));
        DrawTitlePixelRect(new Rect(rect.x + 10f, rect.y,
            rect.width - 20f, 3f), hovered ? acid : beatLavender);
        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = hovered ? Color.white : beatLavender;
        GUI.color = Color.white;
        GUI.Label(rect, SettingsText("吸食动画调试", "SMOKING DEBUG"), style);
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            BeginFirstPersonSmokingDebug();
        GUI.color = Color.white;
    }

    // Returns true while this frame belongs exclusively to the cinematic.
    private bool UpdateFirstPersonSmokingExperience()
    {
        if (!firstPersonSmokingActive) return false;
        var elapsed = Time.unscaledTime - firstPersonSmokingStartedAt;
        var muffle = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - 1.2f) / .75f));
        if (elapsed > 3.9f)
            muffle *= 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((elapsed - 3.9f) / .7f));
        AudioListener.volume = masterVolume * Mathf.Lerp(1f, .68f, muffle);

        if (!firstPersonSmokingIgnitionPlayed && elapsed >= 1.52f)
        {
            firstPersonSmokingIgnitionPlayed = true;
            PlayFirstPersonSmokingSound(firstPersonSmokingIgnitionClip, .75f);
        }
        if (!firstPersonSmokingInhalePlayed && elapsed >= 1.86f)
        {
            firstPersonSmokingInhalePlayed = true;
            PlayFirstPersonSmokingSound(firstPersonSmokingInhaleClip, .46f);
        }
        if (!firstPersonSmokingExhalePlayed && elapsed >= 2.42f)
        {
            firstPersonSmokingExhalePlayed = true;
            PlayFirstPersonSmokingSound(firstPersonSmokingExhaleClip, .48f);
        }
        // Start the existing product effects only after smoke reaches the
        // camera, so the action visibly causes the hallucination.
        if (!firstPersonSmokingDebugOnly && !firstPersonSmokingProductResolved &&
            firstPersonSmokingDose < 5 && elapsed >= FirstPersonSmokingEffectAt)
        {
            firstPersonSmokingProductResolved = true;
            if (!TryTakeFoodMix(firstPersonSmokingDose,
                    firstPersonSmokingIngredients))
                status = SettingsText("无法使用当前混合物",
                    "COULD NOT USE MIX");
        }
        if (elapsed < FirstPersonSmokingDuration) return true;

        firstPersonSmokingActive = false;
        AudioListener.volume = masterVolume;
        var dose = firstPersonSmokingDose;
        var ingredients = firstPersonSmokingIngredients;
        firstPersonSmokingIngredients = null;
        if (firstPersonSmokingDebugOnly)
        {
            firstPersonSmokingDebugOnly = false;
            status = SettingsText("吸食动画调试完成",
                "SMOKING ANIMATION DEBUG COMPLETE");
            return true;
        }
        // Keep the existing five-dose blackout until the shot has completed,
        // otherwise it would cover the hand before it leaves the frame.
        if (!firstPersonSmokingProductResolved &&
            !TryTakeFoodMix(dose, ingredients))
            status = SettingsText("无法使用当前混合物", "COULD NOT USE MIX");
        firstPersonSmokingProductResolved = true;
        return true;
    }

    private void DrawFirstPersonSmokingExperience(float width, float height)
    {
        EnsureFirstPersonSmokingPrototypeResources();
        var elapsed = Mathf.Clamp(Time.unscaledTime -
            firstPersonSmokingStartedAt, 0f, FirstPersonSmokingDuration);

        // The room remains the world layer. A very small scale and offset give
        // it a first-person breathing motion without moving scene furniture.
        var previousMatrix = GUI.matrix;
        var breath = Mathf.Sin(elapsed * 2.15f);
        var shake = elapsed > .6f && elapsed < 2.45f
            ? Mathf.Sin(elapsed * 33f) * .7f : 0f;
        var cameraScale = 1.012f + breath * .0025f;
        var center = new Vector3(width * .5f, height * .5f, 0f);
        GUI.matrix = previousMatrix *
            Matrix4x4.TRS(center + new Vector3(shake, breath * 1.7f, 0f),
                Quaternion.identity,
                new Vector3(cameraScale, cameraScale, 1f)) *
            Matrix4x4.TRS(-center, Quaternion.identity, Vector3.one);
        DrawFirstPersonSmokingRoom();
        GUI.matrix = previousMatrix;

        DrawFirstPersonSmokingHallucination(width, height, elapsed);
        DrawFirstPersonSmokingGrade(width, height, elapsed);
        DrawFirstPersonSmokingParticles(width, height, elapsed);
        DrawFirstPersonSmokingHandAndItem(width, height, elapsed);
        DrawFirstPersonSmokingSmoke(width, height, elapsed);
        DrawFirstPersonSmokingVignette(width, height, elapsed);

        var fadeIn = 1f - Mathf.Clamp01(elapsed / .28f);
        var fadeOut = Mathf.Clamp01((elapsed - 4.48f) / .32f);
        GUI.color = new Color(.015f, .01f, .022f,
            Mathf.Max(fadeIn, fadeOut) * .72f);
        GUI.DrawTexture(new Rect(0f, 0f, width, height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingRoom()
    {
        DrawBackground();
        if (showingPrologue || stage != Stage.Brief) return;

        // The modular room background contains the walls and floor. Furniture
        // is normally drawn later by the interactive studio hub path, which
        // the cinematic intentionally skips. Reuse the same visual passes in
        // a blocked state so the room stays complete without clickable UI.
        if (internetStudioActive)
        {
            if (modularRoomController != null)
                modularRoomController.UseInternetPlacementLayout = true;
            DrawInternetReleaseCollectionShelf(true);
            DrawStudioHomeEquipmentVisuals();
            DrawFeyaStudioVisitCharacter(true);
            DrawInternetSfxCollectionShelf(true);
            DrawSfxSamplerStudioDevice(true);
            DrawStudioWorldEnvironmentIntegration();
            return;
        }

        if (studioHomeRoomTexture == null) return;
        if (modularRoomController != null)
            modularRoomController.UseInternetPlacementLayout = false;
        DrawStudioHomeDecorationVisuals();
        DrawStudioHomeEquipmentVisuals();
        DrawStudioHomeRoomAmbientMotion();
        DrawStudioReleaseCollectionShelf(true);
        DrawSfxSamplerStudioDevice(true);
        DrawVoiceChangerStudioDevice(true);
        if (StudioAdditionalCollectionShelvesEnabled)
            DrawStudioGrowthShelves(true);
        DrawStudioWorldEnvironmentIntegration();
        DrawBrokenWindowOverlayLayer();
    }

    private void DrawFirstPersonSmokingGrade(float width, float height,
        float elapsed)
    {
        var inhale = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - 1.82f) / .9f));
        var onset = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - FirstPersonSmokingEffectAt) / .7f));
        GUI.color = new Color(.20f, .08f, .27f,
            .018f + inhale * .018f + onset * .022f);
        GUI.DrawTexture(new Rect(0f, 0f, width, height), whiteTexture);
        GUI.color = new Color(.04f, .22f, .18f,
            inhale * .012f + onset * .015f);
        GUI.DrawTexture(new Rect(2f, 0f, width, height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingHallucination(float width,
        float height, float elapsed)
    {
        if (elapsed < FirstPersonSmokingEffectAt) return;
        if (firstPersonSmokingDebugOnly)
        {
            var previewIntensity = Mathf.Lerp(.28f, .48f,
                Mathf.Clamp01((elapsed - FirstPersonSmokingEffectAt) / .8f));
            pillVisualFX.UpdateEffect(true, previewIntensity);
            pillVisualFX.SetFoodMix(firstPersonSmokingIngredients, true);
        }
        else
        {
            pillVisualFX.SetFoodMix(activeFoodMix, FoodMixActive());
        }
        pillVisualFX.Draw(whiteTexture, new Rect(0f, 0f, width, height),
            Event.current.mousePosition, false);
    }

    private void DrawFirstPersonSmokingHandAndItem(float width, float height,
        float elapsed)
    {
        var entry = EaseSmoking(Mathf.Clamp01((elapsed - .12f) / .68f));
        var approach = EaseSmoking(Mathf.Clamp01(
            (elapsed - FirstPersonSmokingPickupAt) / .96f));
        var lower = EaseSmoking(Mathf.Clamp01((elapsed - 3.36f) / 1.18f));

        // One authored hand-and-roll sprite owns the entire visible action.
        // It begins below the viewport and rises into frame, so neither the
        // hand style nor the roll thickness can change during the pickup.
        if (entry <= .001f) return;

        var startAnchor = new Vector2(width * .69f, height + 280f);
        var pickupAnchor = new Vector2(width * .542f, height + 23f);
        // Keep the grip at the lower center while the hand grows toward the
        // camera. Most of the sleeve stays below the viewport and the burning
        // end of the roll is the part that projects into the room.
        var closeAnchor = new Vector2(width * .558f, height + 69f);
        var exitAnchor = new Vector2(width * .72f, height + 250f);
        var handAnchor = Vector2.Lerp(startAnchor, pickupAnchor, entry);
        handAnchor = Vector2.Lerp(handAnchor, closeAnchor, approach);
        handAnchor = Vector2.Lerp(handAnchor, exitAnchor, lower);
        handAnchor += new Vector2(Mathf.Sin(elapsed * 2.4f) * 2f,
            Mathf.Sin(elapsed * 2.05f) * 2.2f);

        var handScale = Mathf.Lerp(.68f, .80f, entry);
        handScale = Mathf.Lerp(handScale, 1.08f, approach);
        handScale = Mathf.Lerp(handScale, .82f, lower);
        var alpha = Mathf.Clamp01(entry * (1f - lower));
        var handRect = FirstPersonSmokingHandRect(handAnchor, handScale);
        var puffRect = handRect;
        puffRect.x += 4f * handScale;
        puffRect.y -= 108f * handScale;
        DrawFirstPersonSmokingPuffHand(puffRect, alpha);
        DrawFirstPersonSmokingPuffEmberAndSmoke(puffRect, elapsed, alpha);
    }

    private static Rect FirstPersonSmokingHandRect(Vector2 anchor,
        float scale)
    {
        return new Rect(anchor.x - 185f * scale,
            anchor.y - 390f * scale, 360f * scale, 540f * scale);
    }

    private void DrawFirstPersonSmokingPuffHand(Rect rect, float alpha)
    {
        if (firstPersonSmokingPuffTexture == null) return;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(rect, firstPersonSmokingPuffTexture,
            ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingPuffEmberAndSmoke(Rect rect,
        float elapsed, float alpha)
    {
        if (elapsed < 1.42f) return;
        var tip = new Vector2(rect.x + rect.width * .326f,
            rect.y + rect.height * .410f);
        var ignition = Mathf.Clamp01(
            1f - Mathf.Abs(elapsed - 1.58f) / .24f);
        var pulse = .72f + Mathf.Sin(elapsed * 18f) * .20f;
        var radius = Mathf.Max(12f, rect.width * .045f);
        GUI.color = new Color(1f, .12f, .015f,
            alpha * Mathf.Max(ignition, pulse * .72f) * .24f);
        GUI.DrawTexture(new Rect(tip.x - radius, tip.y - radius,
            radius * 2f, radius * 2f), firstPersonSmokingSoftCircle);

        for (var index = 0; index < 4; index++)
        {
            var phase = Mathf.Repeat((elapsed - 1.48f) * .70f +
                index * .23f, 1f);
            var size = Mathf.Lerp(7f, 22f, phase);
            var x = tip.x + Mathf.Sin(elapsed * 3f + index * 1.7f) * 8f;
            var y = tip.y - Mathf.Lerp(8f, 56f, phase);
            GUI.color = new Color(.82f, .76f, .86f,
                alpha * Mathf.Sin(phase * Mathf.PI) * .18f);
            GUI.DrawTexture(new Rect(x - size * .5f, y - size * .5f,
                size, size), firstPersonSmokingSoftCircle);
        }
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingRolledItem(Vector2 center,
        float elapsed, float alpha, float scale)
    {
        var endOn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
            (elapsed - FirstPersonSmokingPickupAt) / .72f));
        var sideAlpha = alpha * (1f - endOn);
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Lerp(-13f, 0f, endOn), center);
        var body = new Rect(center.x - 60f * scale,
            center.y - 12f * scale, 120f * scale, 24f * scale);

        // Chunky pixel outline, paper body, fold highlight and brown filter.
        GUI.color = new Color(.055f, .025f, .075f, sideAlpha);
        GUI.DrawTexture(new Rect(body.x - 3f * scale, body.y - 3f * scale,
            body.width + 6f * scale, body.height + 6f * scale), whiteTexture);
        GUI.color = new Color(.84f, .73f, .56f, sideAlpha);
        GUI.DrawTexture(body, whiteTexture);
        GUI.color = new Color(1f, .91f, .72f, sideAlpha * .9f);
        GUI.DrawTexture(new Rect(body.x + 5f * scale, body.y + 2f * scale,
            82f * scale, 4f * scale), whiteTexture);
        GUI.color = new Color(.48f, .24f, .15f, sideAlpha);
        GUI.DrawTexture(new Rect(body.x + 91f * scale, body.y,
            29f * scale, body.height), whiteTexture);
        GUI.color = new Color(.72f, .40f, .22f, sideAlpha);
        GUI.DrawTexture(new Rect(body.x + 94f * scale, body.y + 2f * scale,
            4f * scale, body.height - 4f * scale), whiteTexture);
        GUI.color = new Color(.18f, .08f, .09f, sideAlpha * .8f);
        GUI.DrawTexture(new Rect(body.x + 88f * scale, body.y,
            3f * scale, body.height), whiteTexture);

        var lit = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - 1.48f) / .18f));
        var ignitionFlash = Mathf.Clamp01(
            1f - Mathf.Abs(elapsed - 1.58f) / .24f);
        var emberPulse = .72f + Mathf.Sin(elapsed * 18f) * .20f;
        GUI.color = new Color(.16f, .10f, .11f, sideAlpha);
        GUI.DrawTexture(new Rect(body.x - 8f * scale, body.y,
            8f * scale, body.height), whiteTexture);
        if (lit > 0f || ignitionFlash > 0f)
        {
            var glowAlpha = sideAlpha * Mathf.Max(ignitionFlash,
                lit * emberPulse) * .62f;
            GUI.color = new Color(1f, .12f, .015f, glowAlpha);
            GUI.DrawTexture(new Rect(body.x - 14f * scale,
                    center.y - 14f * scale, 27f * scale, 27f * scale),
                firstPersonSmokingSoftCircle);
            GUI.color = new Color(1f, .60f, .12f,
                sideAlpha * Mathf.Max(ignitionFlash, lit * .8f));
            GUI.DrawTexture(new Rect(body.x - 5f * scale,
                body.y + 2f * scale, 5f * scale,
                body.height - 4f * scale), whiteTexture);
        }

        GUI.matrix = oldMatrix;

        // In the close pose the roll points away from the player and into the
        // room. Its grip remains at the bottom while the burning end is the
        // only bright part exposed above the hand, like the first-person
        // reference shot.
        if (endOn > 0f)
        {
            var depthAlpha = alpha * endOn;
            // Near the mouth we see strong foreshortening: the filter remains
            // below the player's face and the ember stays on the same center
            // line, with only a short tapered body visible between them.
            var depthLength = Mathf.Lerp(30f, 80f, endOn) * scale;
            var tipY = center.y - depthLength;
            // The opening between this hand pose's thumb and index finger is
            // deliberately broad. Use a blunt-sized roll so the object fills
            // that grip instead of reading as a thin stick floating inside it.
            var lowerWidth = 48f * scale;
            var upperWidth = 24f * scale;

            GUI.color = new Color(.055f, .025f, .075f, depthAlpha);
            GUI.DrawTexture(new Rect(center.x - lowerWidth * .5f - 3f,
                tipY - 4f * scale, lowerWidth + 6f,
                depthLength + 12f * scale), whiteTexture);
            GUI.color = new Color(.35f, .21f, .16f, depthAlpha);
            GUI.DrawTexture(new Rect(center.x - lowerWidth * .5f,
                center.y - depthLength * .55f, lowerWidth,
                depthLength * .55f), whiteTexture);
            GUI.color = new Color(.69f, .56f, .40f, depthAlpha);
            GUI.DrawTexture(new Rect(center.x - upperWidth * .5f, tipY,
                upperWidth, depthLength * .48f), whiteTexture);
            GUI.color = new Color(.94f, .79f, .57f, depthAlpha * .62f);
            GUI.DrawTexture(new Rect(center.x - upperWidth * .30f,
                tipY + 5f * scale, upperWidth * .28f,
                depthLength * .38f), whiteTexture);

            var emberStrength = Mathf.Max(ignitionFlash,
                lit * emberPulse);
            var emberRadius = Mathf.Lerp(12f, 24f, endOn) * scale;
            GUI.color = new Color(1f, .12f, .015f,
                depthAlpha * emberStrength * .44f);
            GUI.DrawTexture(new Rect(center.x - emberRadius * 1.45f,
                tipY - emberRadius * 1.45f, emberRadius * 2.9f,
                emberRadius * 2.9f), firstPersonSmokingSoftCircle);
            GUI.color = new Color(.15f, .08f, .08f, depthAlpha);
            GUI.DrawTexture(new Rect(center.x - emberRadius,
                tipY - emberRadius * .58f, emberRadius * 2f,
                emberRadius * 1.16f), firstPersonSmokingSoftCircle);
            GUI.color = new Color(1f, .31f, .035f,
                depthAlpha * emberStrength);
            GUI.DrawTexture(new Rect(center.x - emberRadius * .70f,
                tipY - emberRadius * .42f, emberRadius * 1.4f,
                emberRadius * .84f), firstPersonSmokingSoftCircle);
            GUI.color = new Color(1f, .78f, .18f,
                depthAlpha * emberStrength * .92f);
            GUI.DrawTexture(new Rect(center.x - emberRadius * .30f,
                tipY - emberRadius * .23f, emberRadius * .60f,
                emberRadius * .46f), firstPersonSmokingSoftCircle);
        }

        // A few thin wisps rise from the hidden lit end before the exhale.
        if (lit > 0f && elapsed < 3.35f)
        {
            for (var index = 0; index < 4; index++)
            {
                var phase = Mathf.Repeat((elapsed - 1.55f) * .72f +
                    index * .23f, 1f);
                var wispSize = Mathf.Lerp(7f, 22f, phase) * scale;
                var sideOriginX = center.x - 64f * scale;
                var projectedLength = Mathf.Lerp(30f, 80f, endOn) * scale;
                var depthTipX = center.x;
                var depthTipY = center.y - projectedLength;
                var wispOriginX = Mathf.Lerp(sideOriginX, depthTipX, endOn);
                var wispX = wispOriginX +
                    Mathf.Sin(elapsed * 3f + index * 1.7f) * 8f * scale;
                var wispOriginY = Mathf.Lerp(center.y, depthTipY, endOn);
                var wispY = wispOriginY - Mathf.Lerp(8f, 56f, phase) * scale;
                GUI.color = new Color(.82f, .76f, .86f,
                    alpha * Mathf.Sin(phase * Mathf.PI) * .18f);
                GUI.DrawTexture(new Rect(wispX - wispSize * .5f,
                    wispY - wispSize * .5f, wispSize, wispSize),
                    firstPersonSmokingSoftCircle);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingSmoke(float width, float height,
        float elapsed)
    {
        var progress = Mathf.Clamp01((elapsed - FirstPersonSmokingSmokeAt) /
            1.7f);
        if (progress <= 0f) return;
        for (var index = 0; index < 13; index++)
        {
            var delay = index * .055f;
            var life = Mathf.Clamp01((progress * 1.35f - delay) / .72f);
            if (life <= 0f || life >= 1f) continue;
            var drift = Mathf.Sin(index * 4.17f + elapsed * 1.8f);
            var size = Mathf.Lerp(24f, 92f, life) * (index % 3 == 0 ? 1.3f : 1f);
            var x = width * .50f + drift * (18f + life * 45f) +
                    (index % 4 - 1.5f) * 14f;
            var y = height * .36f - life * 150f + index % 3 * 13f;
            var fade = Mathf.Sin(life * Mathf.PI) * .15f;
            GUI.color = new Color(.83f, .77f, .88f, fade);
            GUI.DrawTexture(new Rect(x - size * .5f, y - size * .5f,
                size, size), firstPersonSmokingSoftCircle);
        }
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingParticles(float width, float height,
        float elapsed)
    {
        for (var index = 0; index < 18; index++)
        {
            var phase = Mathf.Repeat(index * .137f + elapsed *
                (.018f + index % 4 * .005f), 1f);
            var x = Mathf.Repeat(index * 173.3f + Mathf.Sin(elapsed + index) *
                11f, width);
            var y = height * (1f - phase);
            var size = 1.5f + index % 3;
            GUI.color = new Color(.80f, .62f, .86f,
                .035f + .025f * Mathf.Sin(phase * Mathf.PI));
            GUI.DrawTexture(new Rect(x, y, size, size),
                firstPersonSmokingSoftCircle);
        }
        GUI.color = Color.white;
    }

    private void DrawFirstPersonSmokingVignette(float width, float height,
        float elapsed)
    {
        var pulse = .13f + .025f * Mathf.Sin(elapsed * 2.15f);
        const int bands = 10;
        for (var band = 0; band < bands; band++)
        {
            var t = band / (float)bands;
            var edge = 11f + band * 7f;
            GUI.color = new Color(.01f, .005f, .015f,
                pulse * (1f - t) * .23f);
            GUI.DrawTexture(new Rect(0f, band * 7f, width, edge), whiteTexture);
            GUI.DrawTexture(new Rect(0f, height - band * 7f - edge,
                width, edge), whiteTexture);
            GUI.DrawTexture(new Rect(band * 7f, 0f, edge, height), whiteTexture);
            GUI.DrawTexture(new Rect(width - band * 7f - edge, 0f,
                edge, height), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void EnsureFirstPersonSmokingPrototypeResources()
    {
        if (firstPersonSmokingPuffTexture == null)
            firstPersonSmokingPuffTexture = Resources.Load<Texture2D>(
                "UI/FirstPerson/SmokingHandPuff");
        if (firstPersonSmokingSoftCircle == null)
        {
            const int size = 64;
            firstPersonSmokingSoftCircle = new Texture2D(size, size,
                TextureFormat.RGBA32, false)
            {
                name = "Smoking Prototype Soft Circle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + .5f) / size * 2f - 1f;
                var dy = (y + .5f) / size * 2f - 1f;
                var alpha = (byte)Mathf.RoundToInt(255f *
                    Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 5f));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            firstPersonSmokingSoftCircle.SetPixels32(pixels);
            firstPersonSmokingSoftCircle.Apply(false, true);
        }
        if (firstPersonSmokingAudio == null)
        {
            firstPersonSmokingAudio = gameObject.AddComponent<AudioSource>();
            firstPersonSmokingAudio.playOnAwake = false;
            firstPersonSmokingAudio.spatialBlend = 0f;
            firstPersonSmokingAudio.ignoreListenerPause = true;
            firstPersonSmokingAudio.priority = 8;
        }
        if (firstPersonSmokingIgnitionClip == null)
            firstPersonSmokingIgnitionClip = CreateSmokingPrototypeSound(
                "Smoking Prototype Ignition", .34f, 0);
        if (firstPersonSmokingInhaleClip == null)
            firstPersonSmokingInhaleClip = CreateSmokingPrototypeSound(
                "Smoking Prototype Inhale", .82f, 1);
        if (firstPersonSmokingExhaleClip == null)
            firstPersonSmokingExhaleClip = CreateSmokingPrototypeSound(
                "Smoking Prototype Exhale", 1.05f, 2);
    }

    private static AudioClip CreateSmokingPrototypeSound(string name,
        float duration, int kind)
    {
        const int frequency = 22050;
        var count = Mathf.CeilToInt(duration * frequency);
        var samples = new float[count];
        var random = new System.Random(9137 + kind * 137);
        var smoothNoise = 0f;
        for (var index = 0; index < count; index++)
        {
            var time = index / (float)frequency;
            var normalized = index / (float)Mathf.Max(1, count - 1);
            var noise = (float)(random.NextDouble() * 2d - 1d);
            smoothNoise = Mathf.Lerp(smoothNoise, noise, kind == 0 ? .24f : .055f);
            float envelope;
            if (kind == 0)
            {
                envelope = Mathf.Exp(-time * 15f);
                var click = time < .018f || time > .095f && time < .112f
                    ? Mathf.Sin(time * 2600f) * .75f : 0f;
                samples[index] = (smoothNoise * .34f + click) * envelope;
                continue;
            }
            envelope = kind == 1
                ? Mathf.Sin(Mathf.Clamp01(normalized) * Mathf.PI) *
                  Mathf.Lerp(.35f, 1f, normalized)
                : Mathf.Pow(1f - normalized, .72f) *
                  Mathf.Clamp01(normalized * 12f);
            samples[index] = smoothNoise * envelope * (kind == 1 ? .52f : .43f);
        }
        var clip = AudioClip.Create(name, count, 1, frequency, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayFirstPersonSmokingSound(AudioClip clip, float volume)
    {
        if (clip == null || firstPersonSmokingAudio == null) return;
        firstPersonSmokingAudio.PlayOneShot(clip, volume);
    }

    private static float EaseSmoking(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private void DisposeFirstPersonSmokingPrototype()
    {
        if (firstPersonSmokingSoftCircle != null)
            Destroy(firstPersonSmokingSoftCircle);
        if (firstPersonSmokingIgnitionClip != null)
            Destroy(firstPersonSmokingIgnitionClip);
        if (firstPersonSmokingInhaleClip != null)
            Destroy(firstPersonSmokingInhaleClip);
        if (firstPersonSmokingExhaleClip != null)
            Destroy(firstPersonSmokingExhaleClip);
        firstPersonSmokingSoftCircle = null;
        firstPersonSmokingIgnitionClip = null;
        firstPersonSmokingInhaleClip = null;
        firstPersonSmokingExhaleClip = null;
        firstPersonSmokingPuffTexture = null;
    }
}
