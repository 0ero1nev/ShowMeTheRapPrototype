using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;


public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    // The desk texture used to be vertically centered, placing its lamp behind
    // the career HUD. Moving the texture down by this amount makes its visible
    // top edge begin at y=108, directly below the HUD reservation.
    private const float StudioBackgroundShiftY = 60f;
    // Center the 92 px store/phone launchers on the production shortcut row
    // (the shortcut screens run from y=130 to y=178, center y=154).
    private const float ChapterOneHubLauncherY = 108f;
    private const string PlayerSurveyUrl =
        "https://docs.google.com/forms/d/e/1FAIpQLSeOo5B-BIb3--xgboWqJ1b5GaCwQEUN3DzKJ8rs26Ad3jTg-w/viewform";
    private int cachedPhoneClockHour = -1;
    private int cachedPhoneClockMinute = -1;
    private string cachedPhoneClock = "00:00";
    private static readonly int[] InternetPianoWhiteSemitones =
        { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16, 17, 19, 21, 23 };
    // Zero is always the newest release.  Unlike the lower collection racks,
    // the release shelf is a three-item carousel and advances one case at a
    // time so a fourth song does not replace the whole row.
    private int studioReleaseShelfOffset;
    private int internetStudioReleaseShelfOffset;
    private const int InternetReleaseShelfVisibleSlots = 3;
    private int studioSfxShelfPage;
    private readonly Texture2D[] studioSfxShelfIconAtlases =
        new Texture2D[5];
    // Released records use the top bay. Purchased one-shot sounds appear as
    // collectible sample cartridges in the bay immediately below it.
    private static readonly bool StudioAdditionalCollectionShelvesEnabled =
        true;
    private static readonly int[][] StudioSfxShelfIconStoreIndices =
    {
        new[]
        {
            StoreMixerBeatStartIndex + 11,
            InternetStoreExpansionStartIndex,
            InternetStoreExpansionStartIndex + 1,
            InternetStoreExpansionStartIndex + 2,
            InternetStoreExpansionStartIndex + 6
        },
        new[]
        {
            InternetStoreSfxExpansionStartIndex,
            FirstChapterWoohSfxStoreIndex,
            ImportedAudioStoreStartIndex + 2,
            ImportedAudioStoreStartIndex + 3,
            ArcadeSfxStoreStartIndex + 2
        },
        new[]
        {
            ArcadeSfxStoreStartIndex,
            ArcadeSfxStoreStartIndex + 1,
            ArcadeSfxStoreStartIndex + 3,
            ArcadeSfxStoreStartIndex + 4,
            ArcadeSfxStoreStartIndex + 5
        },
        new[]
        {
            ArcadeSfxStoreStartIndex + 6,
            ArcadeSfxStoreStartIndex + 7,
            ArcadeSfxStoreStartIndex + 8,
            ArcadeSfxStoreStartIndex + 9,
            ImportedAudioStoreStartIndex
        },
        new[]
        {
            StoreThudSfxIndex
        }
    };
    // Visible cartridge bottoms measured inside each 512 px atlas cell after
    // the generated checkerboard is keyed out. The atlases do not share the
    // same transparent padding, so drawing every cell at the same Y leaves
    // the physical cartridges sitting on different shelf lines.
    private static readonly int[][] StudioSfxShelfIconBottomPaddingPixels =
    {
        new[] { 35, 87 },
        new[] { 58, 96 },
        new[] { 36, 87 },
        new[] { 54, 113 }
    };
    // Horizontal centers of the visible cartridge shell in each atlas cell.
    // Generated cells are not centered consistently inside their 512 px UV
    // regions, which otherwise makes equal card spacing look uneven.
    private static readonly float[][] StudioSfxShelfIconCenterXPixels =
    {
        new[] { 284f, 255.5f, 225f, 284f, 256f },
        new[] { 270.5f, 247.5f, 241.5f, 271f, 245.5f },
        new[] { 266.5f, 254.5f, 241.5f, 266.5f, 254.5f },
        new[] { 289.5f, 255.5f, 226.5f, 289.5f, 256f }
    };
    private AudioClip studioCatMeowClip;
    private float studioCatReactionUntil;
    private int studioCatClickCount;
    private bool roomPlacementEditMode;
    private bool roomPlacementDebugBeforeEdit;
    private string roomPlacementSelectedKey = "";
    private bool roomPlacementDragging;
    private bool roomPlacementDragChanged;
    private string roomPlacementShelfOnlyKey = "";
    private Vector2 roomPlacementDragStartSource;
    private Vector2 roomPlacementDragItemStartPosition;
    private RoomPlacementEditState roomPlacementDragSnapshot;
    private Stack<RoomPlacementEditState> roomPlacementUndo =
        new Stack<RoomPlacementEditState>();
    private string roomPlacementEditMessage = "";
    private float roomPlacementEditMessageUntil;

    private void DrawStudioLampFlicker()
    {
        if (studioLampGlowTexture == null) return;

        var power = StudioLampFlickerIntensity();
        var bulbGlow = new Rect(137f, 57f + StudioBackgroundShiftY, 104f, 72f);
        var roomGlow = new Rect(102f, 69f + StudioBackgroundShiftY, 176f, 228f);

        // 暗下去时只压暗灯泡中心，不会在贴图上留下矩形色块。
        GUI.color = new Color(.008f, .004f, .018f, (1f - power) * .76f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);

        GUI.color = new Color(.73f, .44f, 1f, .11f + power * .26f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);
        GUI.color = new Color(.45f, .25f, .78f, .025f + power * .075f);
        GUI.DrawTexture(roomGlow, studioLampGlowTexture);
        GUI.color = Color.white;
    }

    private static float StudioLampFlickerIntensity()
    {
        var time = Time.unscaledTime;
        var power = .82f + Mathf.Sin(time * 1.37f) * .055f;

        // 偶发的接触不良和一组短促双闪，避免形成规律节拍。
        var noise = Hash01(Mathf.FloorToInt(time * 7.5f) * 37 + 19);
        if (noise < .055f)
            power *= Mathf.Lerp(.18f, .48f, noise / .055f);
        var doubleFlash = Mathf.Repeat(time + 1.3f, 5.8f);
        if (doubleFlash < .065f)
            power *= .12f;
        else if (doubleFlash > .12f && doubleFlash < .19f)
            power *= .34f;

        return Mathf.Clamp01(power);
    }

    private void DrawStudioMusicMeters()
    {
        if (recordingDeskTexture == null) return;

        for (var column = 0; column < studioMeterLevels.Length; column++)
        {
            var activeSegments = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterLevels[column] * studioMeterSegmentSourceY.Length),
                0, studioMeterSegmentSourceY.Length);
            var peakSegment = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterPeaks[column] * studioMeterSegmentSourceY.Length) - 1,
                0, studioMeterSegmentSourceY.Length - 1);

            for (var segment = 0; segment < studioMeterSegmentSourceY.Length; segment++)
            {
                var sourceSlot = new Rect(
                    700f + column * 42f,
                    studioMeterSegmentSourceY[segment],
                    17f, 12f);
                var slot = StudioSourceToGuiRect(sourceSlot);

                // 先压暗原图里固定点亮的灯，再按真实音量逐格重新点亮。
                GUI.color = new Color(.012f, .008f, .020f, .84f);
                GUI.DrawTexture(slot, whiteTexture);

                var lit = segment < activeSegments;
                var peak = segment == peakSegment && studioMeterPeaks[column] > .08f;
                if (!lit && !peak) continue;

                Color led;
                if (segment >= 7)
                    led = new Color(1f, .16f, .45f);
                else if (segment == 6)
                    led = new Color(1f, .42f, .12f);
                else if (segment >= 4)
                    led = new Color(1f, .88f, .08f);
                else
                    led = new Color(.55f, 1f, .08f);

                var pulse = lit ? .78f : .46f;
                GUI.color = new Color(led.r, led.g, led.b, pulse * .18f);
                GUI.DrawTexture(new Rect(slot.x - 2f, slot.y - 2f,
                    slot.width + 4f, slot.height + 4f), whiteTexture);
                GUI.color = new Color(led.r, led.g, led.b, pulse);
                GUI.DrawTexture(slot, whiteTexture);
                GUI.color = new Color(1f, 1f, .82f, lit ? .28f : .12f);
                GUI.DrawTexture(new Rect(slot.x + 2f, slot.y + 1f,
                    Mathf.Max(1f, slot.width - 4f), 1f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawStudioDust()
    {
        var time = Time.unscaledTime;
        var lampPower = StudioLampFlickerIntensity();
        for (var i = 0; i < 104; i++)
        {
            var seedX = Hash01(i * 17 + 3);
            var seedY = Hash01(i * 31 + 11);
            var speed = 2.8f + Hash01(i * 43 + 7) * 6.8f;
            var sway = Mathf.Sin(time * (.22f + Hash01(i * 13) * .28f) + i * 1.73f);
            var x = Mathf.Repeat(seedX * 1180f + time * speed + sway * (5f + seedY * 11f), 1180f);
            var y = StudioBackgroundShiftY + 48f +
                    Mathf.Repeat(seedY * 664f - time * (1.2f + seedX * 3.1f), 664f);

            var lampDistance = Vector2.Distance(new Vector2(x, y),
                new Vector2(178f, 180f + StudioBackgroundShiftY));
            var lampLight = Mathf.Clamp01(1f - lampDistance / 330f);
            var twinkle = .55f + .45f * Mathf.Sin(time * (.7f + seedY) + i * 2.1f);
            var alpha = (.22f + lampLight * .20f) * Mathf.Lerp(.72f, 1f, twinkle) *
                        Mathf.Lerp(.48f, 1.12f, lampPower);
            var sizeRoll = Hash01(i * 59 + 19);
            var width = sizeRoll > .87f ? 5f : sizeRoll > .45f ? 4f : 3f;
            var height = sizeRoll > .82f ? 2f : 1f;

            var particle = new Rect(Mathf.Round(x), Mathf.Round(y), width, height);
            GUI.color = new Color(.30f, .20f, .46f, alpha * .42f);
            GUI.DrawTexture(new Rect(particle.x - 2f, particle.y - 2f,
                particle.width + 4f, particle.height + 4f), whiteTexture);
            GUI.color = new Color(.96f, .91f, .80f, alpha);
            GUI.DrawTexture(particle, whiteTexture);
        }

        // 灯下额外的一层慢速浮尘，让旧吊灯的光束真正“照出”空气。
        for (var i = 0; i < 14; i++)
        {
            var seedX = Hash01(900 + i * 23);
            var seedY = Hash01(1200 + i * 41);
            var x = 88f + seedX * 260f + Mathf.Sin(time * .35f + i) * 12f;
            var y = StudioBackgroundShiftY + 92f +
                    Mathf.Repeat(seedY * 360f - time * (2f + seedX * 2f), 360f);
            var alpha = (.22f + .12f * (.5f + .5f * Mathf.Sin(time * .9f + i * 1.4f))) *
                        Mathf.Lerp(.38f, 1.18f, lampPower);
            GUI.color = new Color(1f, .91f, .72f, alpha);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), i % 4 == 0 ? 4f : 3f, 2f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private static float Hash01(int value)
    {
        var hash = Mathf.Sin(value * 12.9898f + 78.233f) * 43758.5453f;
        return hash - Mathf.Floor(hash);
    }

    private void DrawStudioHubInteractables()
    {
        if (studioHomeRoomTexture != null)
        {
            DrawStudioHomeRoomInteractables();
            return;
        }

        var microphone = new Rect(18, 205 + StudioBackgroundShiftY, 118, 292);
        var notebook = new Rect(970, 452 + StudioBackgroundShiftY, 205, 142);
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen ||
                      feyaArrivalActive || internetEpilogueActive;
        HandleSfxSamplerStudioDeviceInput(blocked);
        HandleVoiceChangerStudioDeviceInput(blocked);

        if (!blocked)
        {
            DrawStudioInteractableOutlines(microphone, notebook);
            DrawStudioMixerPads();
            DrawWorldHotspot(microphone, Loc("studio.microphone.hotspot.title"),
                Loc("studio.microphone.hotspot.hint"));
            DrawWorldHotspot(notebook, Loc("studio.notebook.hotspot.title"),
                Loc("studio.notebook.hotspot.hint"));
            UseHandCursor(microphone);
            UseHandCursor(notebook);

            if (UiButton(microphone,
                    new GUIContent("", Loc("studio.microphone.tooltip")), GUIStyle.none))
            {
                microphoneInspectOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
            if (UiButton(notebook,
                    new GUIContent("", Loc("studio.notebook.tooltip")), GUIStyle.none))
            {
                notebookOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
        }

        if (notebookOpen)
            DrawStudioNotebook();
        if (microphoneInspectOpen)
            DrawMicrophoneInspection();

        DrawSfxSamplerStudioDevice(blocked);
        DrawVoiceChangerStudioDevice(blocked);

        if (!string.IsNullOrEmpty(studioToast) && Time.unscaledTime < studioToastUntil &&
            !phoneOpen && !storeOpen && !notebookOpen && !microphoneInspectOpen)
            DrawStudioToast(acid);
    }

    private void DrawStudioHomeRoomInteractables()
    {
        if (modularRoomController != null)
            modularRoomController.UseInternetPlacementLayout = false;
        var matrixBeforeWindowShake = GUI.matrix;
        var windowShake = WindowBreakShakeOffset();
        if (windowShake.sqrMagnitude > .001f)
            GUI.matrix = GUI.matrix * Matrix4x4.Translate(new Vector3(
                windowShake.x, windowShake.y, 0f));
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      feyaStudioVisitDialogueActive || feyaArrivalActive ||
                      internetEpilogueActive;
        HandleRoomPlacementEditInput();
        var interactionBlocked = blocked || roomPlacementEditMode;
        interactionBlocked |= paperWrappedStoneThrowActive;
        interactionBlocked |= ThreatRockBlocksRoomInteraction();
        // Normal clicks open the sampler. F8 placement mode blocks that
        // action and routes dragging/scaling through the room controller.
        HandleSfxSamplerStudioDeviceInput(interactionBlocked, false);
        HandleVoiceChangerStudioDeviceInput(interactionBlocked, false);
        DrawStudioHomeDecorationVisuals();
        DrawStudioHomeEquipmentVisuals();
        DrawStudioHomeRoomAmbientMotion();
        DrawStudioReleaseCollectionShelf(interactionBlocked);
        DrawSfxSamplerStudioDevice(interactionBlocked);
        DrawVoiceChangerStudioDevice(interactionBlocked);

        if (StudioAdditionalCollectionShelvesEnabled)
            DrawStudioGrowthShelves(interactionBlocked);

        // Final pass for the room world. UI drawn below this point remains
        // outside the room grade and therefore keeps its authored contrast.
        DrawStudioWorldEnvironmentIntegration();

        if (!interactionBlocked)
        {
            DrawStudioHomeStation(StudioHomeSlotHotspot("MicrophoneSlot",
                    new Rect(128f, 260f, 138f, 338f)),
                SettingsText("麦克风", "MICROPHONE"),
                SettingsText("写词 + 录音", "WRITE + RECORD"), 1, beatRose);
            DrawStudioHomeStation(StudioHomeSlotHotspot("ComputerSlot",
                    new Rect(354f, 359f, 190f, 188f)),
                SettingsText("电脑", "COMPUTER"),
                SettingsText("工程 / 混音 / 项目管理",
                    "PROJECTS / MIX / FILES"), 2, beatIce);
            DrawStudioHomeStation(StudioHomeSlotHotspot("MidiSlot",
                    new Rect(541f, 405f, 181f, 137f)),
                SettingsText("键盘", "KEYBOARD"),
                SettingsText("制作 BEAT", "MAKE BEAT"), 0, acid);
            DrawStudioHomeCat();
        }

        // The broken window, flying rock and settled prop are a foreground
        // story layer. Draw them after furniture/cat content so the settled
        // rock cannot disappear behind a later room pass.
        DrawBrokenWindowOverlayLayer();
        DrawThreatNoteModal();

        if (!string.IsNullOrEmpty(studioToast) &&
            Time.unscaledTime < studioToastUntil && !blocked)
            DrawStudioToast(acid);

        if (roomPlacementEditMode)
        {
            DrawStudioHomePlacementDebug();
            DrawRoomPlacementSelection();
            DrawRoomPlacementEditPanel();
        }
        else if (modularRoomController != null &&
                 modularRoomController.RoomPlacementDebug)
            DrawStudioHomePlacementDebug();
        GUI.matrix = matrixBeforeWindowShake;
    }

    private void DrawStudioHomeStation(Rect hotspot, string title,
        string action, int productionStep, Color accent)
    {
        // The room prop stays clean until hovered. This is a display label,
        // not a keyboard prompt: opening a station remains mouse-only.
        var hovered = UseHandCursor(hotspot);
        if (UiButton(hotspot, GUIContent.none, GUIStyle.none))
            OpenStudioProductionStep(productionStep);
        if (hovered)
            DrawStudioHomeStationLabel(hotspot,
                productionStep == 0 ? action : title);
        GUI.color = Color.white;
    }

    private void DrawStudioHomeStationLabel(Rect hotspot, string text)
    {
        var labelStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        labelStyle.normal.textColor = new Color(.94f, .92f, .91f);
        var labelWidth = Mathf.Clamp(
            labelStyle.CalcSize(new GUIContent(text)).x + 79f,
            178f, 264f);
        const float height = 52f;
        var x = Mathf.Clamp(hotspot.center.x - labelWidth * .5f,
            24f, 1180f - labelWidth - 24f);
        var y = Mathf.Max(90f, hotspot.y - height - 9f);
        var textRect = new Rect(x + 58f, y + 6f,
            labelWidth - 66f, height - 12f);
        while (labelStyle.fontSize > 13 &&
               labelStyle.CalcSize(new GUIContent(text)).x > textRect.width)
            labelStyle.fontSize--;
        DrawVinylHoverPlate(new Rect(x, y, labelWidth, height),
            text, labelStyle);
    }

    private void DrawStudioHomeEquipmentVisuals()
    {
        if (modularRoomController == null) return;
        var items = modularRoomController.GetPlacementEditItems();

        DrawStudioEnvironmentContactShadows(items);

        // Contact shadows are small authored sprites, rendered below every
        // body. They are not generated from bounds and never become a room-
        // wide lighting or post-processing effect.
        if (modularRoomController.ContactShadowTexture != null)
        {
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].hidden) continue;
                if (items[i].key ==
                    ModularRoomController.InternetCatPlacementKey)
                {
                    var body = items[i].visualRect;
                    var shadow = new Rect(
                        body.center.x - body.width * .34f,
                        body.yMax - body.height * .10f,
                        body.width * .68f,
                        Mathf.Max(5f, body.height * .12f));
                    GUI.color = new Color(1f, 1f, 1f, .48f);
                    GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                            shadow),
                        modularRoomController.ContactShadowTexture,
                        ScaleMode.StretchToFill, true);
                    continue;
                }
                if (items[i].key == ModularRoomController.CatPlacementKey)
                {
                    GUI.color = new Color(1f, 1f, 1f,
                        modularRoomController.CatResolvedPlacement
                            .shadowOpacity);
                    GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                            modularRoomController.CatShadowSourcePixelRect),
                        modularRoomController.ContactShadowTexture,
                        ScaleMode.StretchToFill, true);
                    continue;
                }
                if (StudioEnvironmentUsesAuthoredContactShadow(items[i].key))
                    continue;
                var slot = modularRoomController.GetSlot(items[i].key);
                if (slot == null || slot.DisplayTexture == null ||
                    slot.ShadowOpacity <= 0f)
                    continue;
                GUI.color = new Color(1f, 1f, 1f, slot.ShadowOpacity);
                GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                        slot.ShadowPixelRect),
                    modularRoomController.ContactShadowTexture,
                    ScaleMode.StretchToFill, true);
            }
        }

        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].hidden) continue;
            DrawInternetFurnitureOnRugContactShadow(items[i]);
            if (items[i].key == ModularRoomController
                    .InternetComputerScreenOverlayPlacementKey)
            {
                DrawInternetComputerWaveformAnimation(items[i].visualRect);
                continue;
            }
            if (items[i].key == ModularRoomController.CatPlacementKey)
            {
                DrawStudioHomeCatSprite();
                continue;
            }
            if (items[i].key ==
                ModularRoomController.InternetCatPlacementKey)
            {
                DrawStudioCatSprite(items[i].visualRect);
                continue;
            }
            var decoration = modularRoomController.GetDecorationTexture(
                items[i].key);
            if (decoration != null)
            {
                DrawStudioEnvironmentIntegratedSprite(
                    StudioHomeSourcePixelRectToGuiRect(
                        items[i].visualRect), decoration, items[i].key);
                if (StudioEnvironmentIsCollectionShelf(items[i].key))
                    DrawStudioCollectionShelfBoardDepth(
                        StudioHomeSourcePixelRectToGuiRect(
                            items[i].visualRect));
                continue;
            }
            var slot = modularRoomController.GetSlot(items[i].key);
            if (slot == null || slot.DisplayTexture == null) continue;
            var rect = StudioHomeSourcePixelRectToGuiRect(slot.SourcePixelRect);
            DrawStudioEnvironmentIntegratedSprite(rect,
                slot.DisplayTexture, items[i].key);
            if (StudioEnvironmentIsCollectionShelf(items[i].key))
                DrawStudioCollectionShelfBoardDepth(rect);
        }
        GUI.color = Color.white;
    }

    private void DrawInternetComputerWaveformAnimation(
        Rect screenSourceRect)
    {
        var screen = StudioHomeSourcePixelRectToGuiRect(screenSourceRect);
        if (screen.width < 8f || screen.height < 4f) return;
        var time = roomAnimationController != null
            ? roomAnimationController.Elapsed
            : Time.unscaledTime;
        GUI.color = new Color(.025f, .035f, .10f, .12f);
        GUI.DrawTexture(screen, whiteTexture);

        // The F8-editable object covers the complete LCD. Its waveform lanes
        // are inset to leave the DAW's track controls and right-side meters
        // readable underneath the animation.
        var waveform = new Rect(screen.x + screen.width * .16f,
            screen.y + screen.height * .14f,
            screen.width * .66f, screen.height * .48f);
        var laneHeight = waveform.height * .42f;
        for (var lane = 0; lane < 2; lane++)
        {
            var laneRect = new Rect(waveform.x,
                waveform.y + lane * waveform.height * .54f,
                waveform.width, laneHeight);
            DrawInternetComputerWaveformLane(laneRect, time, lane);
        }

        // A restrained moving playhead makes the motion readable even after
        // the computer has been scaled down for the pulled-back room.
        var cursorX = waveform.x + Mathf.Repeat(time * 23f,
            waveform.width);
        GUI.color = new Color(.55f, .96f, 1f, .52f);
        GUI.DrawTexture(new Rect(Mathf.Round(cursorX), waveform.y,
            Mathf.Max(1f, waveform.width / 150f), waveform.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawInternetComputerWaveformLane(Rect laneRect, float time,
        int lane)
    {
        GUI.BeginGroup(laneRect);
        GUI.color = lane == 0
            ? new Color(.04f, .18f, .30f, .20f)
            : new Color(.28f, .035f, .19f, .18f);
        GUI.DrawTexture(new Rect(0f, 0f, laneRect.width, laneRect.height),
            whiteTexture);

        var spacing = Mathf.Max(2f, laneRect.width / 38f);
        var travel = time * (lane == 0 ? 15f : 11f);
        var scroll = Mathf.Repeat(travel, spacing);
        var firstSample = Mathf.FloorToInt(travel / spacing);
        for (var sample = -1;
             sample <= Mathf.CeilToInt(laneRect.width / spacing) + 1;
             sample++)
        {
            var waveformSample = sample + firstSample;
            var envelope = Mathf.Abs(Mathf.Sin(
                waveformSample * .73f + lane * 1.9f + time * .82f));
            var detail = .35f + .65f * Mathf.Abs(Mathf.Sin(
                waveformSample * 1.91f - time * 1.17f));
            var height = Mathf.Max(1f,
                laneRect.height * (.16f + envelope * detail * .72f));
            var x = sample * spacing - scroll;
            GUI.color = lane == 0
                ? new Color(.35f, .92f, 1f, .72f)
                : new Color(1f, .29f, .72f, .68f);
            GUI.DrawTexture(new Rect(Mathf.Round(x),
                Mathf.Round((laneRect.height - height) * .5f),
                Mathf.Max(1f, laneRect.width / 180f),
                Mathf.Round(height)), whiteTexture);
        }
        GUI.color = Color.white;
        GUI.EndGroup();
    }

    private Rect StudioHomeSlotHotspot(string slotName, Rect fallback)
    {
        if (modularRoomController == null) return fallback;
        var slot = modularRoomController.GetSlot(slotName);
        return slot == null ? fallback :
            StudioHomeSourcePixelRectToGuiRect(slot.HotspotPixelRect);
    }

    private void DrawStudioHomeDecorationVisuals()
    {
        if (modularRoomController == null) return;
        if (modularRoomController.LampTexture == null) return;
        GUI.color = Color.white;
        GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                modularRoomController.LampSourcePixelRect),
            modularRoomController.LampTexture, ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
    }

    private void DrawStudioHomeRoomAmbientMotion()
    {
        if (studioLampGlowTexture == null) return;
        var time = roomAnimationController != null
            ? roomAnimationController.Elapsed : Time.unscaledTime;
        var ceilingPower = roomAnimationController != null
            ? roomAnimationController.LampIntensity
            : StudioHomeLampIntensity(time, 0f);
        var lamp = modularRoomController == null
            ? new Rect(204f, 72f, 116f, 120f)
            : StudioHomeSourcePixelRectToGuiRect(
                modularRoomController.LampSourcePixelRect);

        // LampSprite lives in DecorationLayer. Only this small GlowOverlay
        // changes opacity; the structural background is never relit.
        GUI.color = new Color(1f, .53f, .23f, .09f + ceilingPower * .15f);
        GUI.DrawTexture(new Rect(lamp.x - lamp.width * .75f,
                lamp.y + lamp.height * .18f, lamp.width * 2.5f,
                lamp.height * 2.05f),
            studioLampGlowTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(1f, .80f, .45f, .20f + ceilingPower * .48f);
        GUI.DrawTexture(new Rect(lamp.center.x - 7f,
            lamp.yMax - lamp.height * .16f, 14f, 5f), whiteTexture);

        DrawStudioHomeMonitorAnimation(time);
        DrawStudioHomeDustParticles(time, ceilingPower);
        GUI.color = Color.white;
    }

    private static float StudioHomeLampIntensity(float time, float phase)
    {
        return RoomAnimationController.EvaluateLampIntensity(time, phase);
    }

    private void DrawStudioHomeMonitorAnimation(float time)
    {
        // Only the actual laptop screen is touched; the desk and the rest of
        // the background remain the final artwork underneath this overlay.
        var screen = modularRoomController == null
            ? new Rect(369f, 329f, 132f, 72f)
            : StudioHomeSourcePixelRectToGuiRect(
                modularRoomController.MonitorScreenSourcePixelRect);
        var scroll = roomAnimationController != null
            ? roomAnimationController.MonitorScroll01
            : Mathf.Repeat(time * .035f, 1f);
        var glow = .5f + .5f * Mathf.Sin(time * .78f);

        GUI.color = new Color(.22f, .32f, 1f, .05f + glow * .035f);
        GUI.DrawTexture(new Rect(screen.x - 28f, screen.y - 24f,
                screen.width + 56f, screen.height + 50f),
            studioLampGlowTexture, ScaleMode.StretchToFill, true);

        GUI.BeginGroup(screen);
        GUI.color = new Color(.08f, .05f, .19f, .20f + glow * .06f);
        GUI.DrawTexture(new Rect(0f, 0f, screen.width, screen.height),
            whiteTexture);
        for (var lane = 0; lane < 4; lane++)
        {
            var laneY = 10f + lane * 14f;
            GUI.color = new Color(.54f, .27f, .76f, .24f);
            GUI.DrawTexture(new Rect(2f, laneY + 5f, screen.width - 4f, 1f),
                whiteTexture);
            for (var sample = 0; sample < 24; sample++)
            {
                var x = Mathf.Repeat(sample * 6f - scroll * screen.width,
                    screen.width);
                var wave = Mathf.Sin(sample * 1.37f + lane * 2.1f) *
                           Mathf.Sin(sample * .51f + lane);
                var height = 1f + Mathf.Abs(wave) * 5f;
                GUI.color = lane % 2 == 0
                    ? new Color(.95f, .25f, .65f, .32f)
                    : new Color(.35f, .78f, 1f, .28f);
                GUI.DrawTexture(new Rect(Mathf.Round(x),
                    Mathf.Round(laneY + 5f - height * .5f), 2f,
                    Mathf.Round(height)), whiteTexture);
            }
        }
        GUI.color = new Color(.65f, .94f, 1f, .32f);
        var playheadVerticalInset = Mathf.Min(10f, screen.height * .15f);
        GUI.DrawTexture(new Rect(Mathf.Round(scroll * screen.width),
            playheadVerticalInset, 1f,
            screen.height - playheadVerticalInset * 2f),
            whiteTexture);
        GUI.color = Color.white;
        GUI.EndGroup();
    }

    private void DrawStudioHomeDustParticles(float time, float lampPower)
    {
        // A deliberately tiny particle budget: slow, translucent pixels that
        // are easiest to notice only when crossing the lamp beams.
        for (var index = 0; index < 24; index++)
        {
            var seedX = Hash01(1700 + index * 37);
            var seedY = Hash01(2300 + index * 53);
            var speed = .55f + Hash01(2900 + index * 17) * 1.35f;
            var x = 145f + seedX * 665f +
                    Mathf.Sin(time * .18f + index * 1.71f) * 6f;
            var y = 116f + Mathf.Repeat(seedY * 520f - time * speed, 520f);
            var nearLamp = Mathf.Clamp01(1f - Vector2.Distance(
                new Vector2(x, y), new Vector2(280f, 210f)) / 300f);
            var alpha = (.035f + nearLamp * .075f) *
                        Mathf.Lerp(.86f, 1f, lampPower);
            GUI.color = new Color(1f, .91f, .76f, alpha);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y),
                index % 7 == 0 ? 2f : 1f, 1f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioHomeHotspotGlow(Rect rect, Color accent,
        bool hovered, float phase = 0f, bool outlineOnHover = true)
    {
        var pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 2.35f + phase);
        var alpha = hovered ? .34f : .075f + pulse * .045f;
        if (studioLampGlowTexture != null)
        {
            var expandX = hovered ? 24f : 15f;
            var expandY = hovered ? 20f : 12f;
            GUI.color = new Color(accent.r, accent.g, accent.b, alpha);
            GUI.DrawTexture(new Rect(rect.x - expandX, rect.y - expandY,
                    rect.width + expandX * 2f, rect.height + expandY * 2f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }
        // Default state is only a soft aura. A hard rectangular interaction
        // frame would read as the large UI cards this room intentionally
        // removed, so the outline appears on hover only.
        if (hovered && outlineOnHover)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .90f);
            DrawOutline(rect, 2f);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioHomeCat()
    {
        var cat = modularRoomController == null
            ? StudioHomeSourcePixelRectToGuiRect(
                StudioHomeCatInteractionSourcePixelRect())
            : StudioHomeSourcePixelRectToGuiRect(
                modularRoomController.CatHotspotSourcePixelRect);
        DrawStudioCatInteraction(cat);
    }

    private void DrawInternetStudioCat()
    {
        RoomPlacementEditItem catPlacement;
        if (modularRoomController == null ||
            !modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.InternetCatPlacementKey,
                out catPlacement) || catPlacement.hidden)
            return;
        DrawStudioCatInteraction(StudioHomeSourcePixelRectToGuiRect(
            catPlacement.visualRect));
    }

    private void DrawStudioCatInteraction(Rect cat)
    {
        if (Time.unscaledTime < studioCatReactionUntil)
        {
            var bubble = new Rect(Mathf.Clamp(cat.center.x - 52f,
                    8f, 1068f), Mathf.Max(114f, cat.y - 29f), 104f, 25f);
            GUI.color = new Color(.008f, .007f, .016f, .91f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = new Color(1f, .54f, .62f, .90f);
            DrawOutline(bubble, 1f);
            GUI.color = Color.white;
            var catStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9,
                padding = new RectOffset(2, 2, 0, 0)
            };
            catStyle.normal.textColor = new Color(1f, .74f, .79f);
            GUI.Label(bubble, SettingsText("喵。", "MEOW."), catStyle);
        }

        UseHandCursor(cat);
        if (!UiButton(cat, new GUIContent("", SettingsText(
                "这只猫好像一直住在这里。", "THE CAT SEEMS TO LIVE HERE.")),
                GUIStyle.none))
            return;

        studioCatClickCount++;
        studioCatReactionUntil = Time.unscaledTime + 1.6f;
        if (studioCatMeowClip == null)
            studioCatMeowClip = LoadBundledAudioClip(
                "Audio/ReplacementEffects/CatMeow");
        PlayReleaseSfx(studioCatMeowClip,
            .92f + (studioCatClickCount % 3) * .06f, .52f);
        studioToast = studioCatClickCount % 3 == 0
            ? SettingsText("猫翻了个身。今晚的混音勉强通过。",
                "THE CAT ROLLS OVER. TONIGHT'S MIX BARELY PASSES.")
            : SettingsText("猫：喵。", "CAT: MEOW.");
        studioToastUntil = Time.unscaledTime + 2.2f;
    }

    private void DrawStudioHomeCatSprite()
    {
        if (modularRoomController == null) return;
        DrawStudioCatSprite(modularRoomController.CatSpriteSourcePixelRect);
    }

    private void DrawStudioCatSprite(Rect sourceRect)
    {
        if (modularRoomController == null ||
            modularRoomController.CatIdleFrames == null ||
            modularRoomController.CatIdleFrames.Length == 0)
            return;

        var frameIndex = roomAnimationController == null ? 0 :
            roomAnimationController.CatIdleFrameIndex;
        frameIndex = Mathf.Clamp(frameIndex, 0,
            modularRoomController.CatIdleFrames.Length - 1);
        var frame = modularRoomController.CatIdleFrames[frameIndex];
        if (frame != null)
            GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                    sourceRect), frame,
                ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
    }

    private void HandleRoomPlacementEditInput()
    {
        if (modularRoomController == null || Event.current == null) return;
        if (!modularRoomController.HasEditablePlacements)
        {
            if (roomPlacementEditMode) SetRoomPlacementEditMode(false);
            return;
        }
        if (roomPlacementUndo == null)
            roomPlacementUndo = new Stack<RoomPlacementEditState>();
        var currentEvent = Event.current;

        if (!roomPlacementEditMode) return;

        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0)
        {
            var editPanel = RoomPlacementEditPanelRect();
            if (editPanel.Contains(currentEvent.mousePosition))
            {
                if (RoomPlacementEditExitRect(editPanel).Contains(
                        currentEvent.mousePosition))
                    SetRoomPlacementEditMode(false);
                currentEvent.Use();
                return;
            }
            var selected = RoomPlacementItemAtGuiPoint(
                currentEvent.mousePosition);
            roomPlacementSelectedKey = selected;
            roomPlacementDragging = !string.IsNullOrEmpty(selected);
            roomPlacementDragChanged = false;
            if (roomPlacementDragging)
            {
                RoomPlacementEditItem dragItem;
                modularRoomController.TryGetPlacementEditItem(selected,
                    out dragItem);
                roomPlacementDragStartSource =
                    StudioHomeGuiPointToSourcePoint(
                        currentEvent.mousePosition);
                roomPlacementDragItemStartPosition = dragItem.position;
                roomPlacementDragSnapshot =
                    modularRoomController.CapturePlacementEditState();
            }
            else
            {
                roomPlacementDragSnapshot = null;
            }
            currentEvent.Use();
            return;
        }

        if (currentEvent.type == EventType.MouseDrag &&
            currentEvent.button == 0 && roomPlacementDragging)
        {
            ApplyRoomPlacementDrag(currentEvent.mousePosition);
            currentEvent.Use();
            return;
        }

        if (currentEvent.type == EventType.MouseUp &&
            currentEvent.button == 0)
        {
            if (roomPlacementDragChanged)
                modularRoomController.SavePlacementEdits();
            roomPlacementDragging = false;
            roomPlacementDragChanged = false;
            roomPlacementDragSnapshot = null;
            currentEvent.Use();
            return;
        }

        if (currentEvent.type != EventType.KeyDown) return;
        var saveModifier = currentEvent.control || currentEvent.command;
        if (saveModifier && currentEvent.keyCode == KeyCode.S)
        {
            modularRoomController.SavePlacementEdits();
            roomPlacementEditMessage = "ALL PLACEMENTS SAVED";
            roomPlacementEditMessageUntil = Time.unscaledTime + 1.8f;
            currentEvent.Use();
            return;
        }
        if (saveModifier && currentEvent.keyCode == KeyCode.Z)
        {
            if (roomPlacementUndo.Count > 0)
            {
                modularRoomController.ApplyPlacementEditState(
                    roomPlacementUndo.Pop());
                modularRoomController.SavePlacementEdits();
                roomPlacementEditMessage = "UNDO";
                roomPlacementEditMessageUntil = Time.unscaledTime + 1.2f;
            }
            currentEvent.Use();
            return;
        }

        RoomPlacementEditItem item;
        if (string.IsNullOrEmpty(roomPlacementSelectedKey) ||
            !modularRoomController.TryGetPlacementEditItem(
                roomPlacementSelectedKey, out item))
            return;

        var changed = false;
        var newPosition = item.position;
        var newScale = item.scale;
        var newSize = item.visualRect.size;
        var newOrder = item.sortingOrder;
        var newHidden = item.hidden;
        var step = currentEvent.shift ? 5f : 1f;
        var sizeStep = currentEvent.shift ? 25f : 5f;
        var shelfOnly = !string.IsNullOrEmpty(
            roomPlacementShelfOnlyKey);
        var albumPositionOnly = shelfOnly && internetStudioActive &&
                                string.Equals(roomPlacementShelfOnlyKey,
                                    ModularRoomController
                                        .InternetReleaseShelfPlacementKey,
                                    StringComparison.Ordinal);
        switch (currentEvent.keyCode)
        {
            case KeyCode.LeftArrow: newPosition.x -= step; changed = true; break;
            case KeyCode.RightArrow: newPosition.x += step; changed = true; break;
            case KeyCode.UpArrow: newPosition.y -= step; changed = true; break;
            case KeyCode.DownArrow: newPosition.y += step; changed = true; break;
            case KeyCode.LeftBracket:
                if (albumPositionOnly) break;
                if (item.supportsSizeEditing)
                    newSize *= .98f;
                else
                    newScale = Mathf.Max(.05f, newScale - .02f);
                changed = true;
                break;
            case KeyCode.RightBracket:
                if (albumPositionOnly) break;
                if (item.supportsSizeEditing)
                    newSize *= 1.02f;
                else
                    newScale += .02f;
                changed = true;
                break;
            case KeyCode.Comma:
                if (shelfOnly) break;
                if (item.supportsSizeEditing)
                {
                    newSize.x -= sizeStep;
                    changed = true;
                }
                break;
            case KeyCode.Period:
                if (shelfOnly) break;
                if (item.supportsSizeEditing)
                {
                    newSize.x += sizeStep;
                    changed = true;
                }
                break;
            case KeyCode.Minus:
                if (shelfOnly) break;
                if (item.supportsSizeEditing)
                {
                    newSize.y -= sizeStep;
                    changed = true;
                }
                break;
            case KeyCode.Equals:
                if (shelfOnly) break;
                if (item.supportsSizeEditing)
                {
                    newSize.y += sizeStep;
                    changed = true;
                }
                break;
            case KeyCode.PageUp:
                if (!shelfOnly) { newOrder++; changed = true; }
                break;
            case KeyCode.PageDown:
                if (!shelfOnly) { newOrder--; changed = true; }
                break;
            case KeyCode.Delete:
            case KeyCode.Backspace:
                if (shelfOnly) break;
                newHidden = true;
                changed = true;
                break;
            case KeyCode.R:
                if (shelfOnly && !albumPositionOnly) break;
                PushRoomPlacementUndo(
                    modularRoomController.CapturePlacementEditState());
                modularRoomController.ResetPlacementEdit(item.key);
                modularRoomController.SavePlacementEdits();
                roomPlacementEditMessage = "SELECTED RESET";
                roomPlacementEditMessageUntil = Time.unscaledTime + 1.2f;
                currentEvent.Use();
                return;
        }
        // Some keyboard layouts report bracket input as a printable
        // character with KeyCode.None. Accept both forms so the documented
        // [ / ] controls remain dependable in the editor and in builds.
        if (!albumPositionOnly && !changed && currentEvent.character == '[')
        {
            if (item.supportsSizeEditing)
                newSize *= .98f;
            else
                newScale = Mathf.Max(.05f, newScale - .02f);
            changed = true;
        }
        else if (!albumPositionOnly && !changed &&
                 currentEvent.character == ']')
        {
            if (item.supportsSizeEditing)
                newSize *= 1.02f;
            else
                newScale += .02f;
            changed = true;
        }
        else if (!shelfOnly && !changed && item.supportsSizeEditing &&
                 currentEvent.character == ',')
        {
            newSize.x -= sizeStep;
            changed = true;
        }
        else if (!shelfOnly && !changed && item.supportsSizeEditing &&
                 currentEvent.character == '.')
        {
            newSize.x += sizeStep;
            changed = true;
        }
        else if (!shelfOnly && !changed && item.supportsSizeEditing &&
                 currentEvent.character == '-')
        {
            newSize.y -= sizeStep;
            changed = true;
        }
        else if (!shelfOnly && !changed && item.supportsSizeEditing &&
                 (currentEvent.character == '=' ||
                  currentEvent.character == '+'))
        {
            newSize.y += sizeStep;
            changed = true;
        }
        if (!changed) return;
        PushRoomPlacementUndo(
            modularRoomController.CapturePlacementEditState());
        if (item.supportsSizeEditing)
            modularRoomController.ApplyPlacementEditWithSize(item.key,
                newPosition, 1f, new Vector2(
                    Mathf.Round(newSize.x), Mathf.Round(newSize.y)),
                newOrder, newHidden);
        else
            modularRoomController.ApplyPlacementEdit(item.key, newPosition,
                Mathf.Round(newScale * 100f) / 100f, newOrder, newHidden);
        modularRoomController.SavePlacementEdits();
        currentEvent.Use();
    }

    private void SetRoomPlacementEditMode(bool enabled)
    {
        if (modularRoomController == null ||
            roomPlacementEditMode == enabled)
            return;
        roomPlacementEditMode = enabled;
        roomPlacementDragging = false;
        roomPlacementDragChanged = false;
        roomPlacementDragSnapshot = null;
        if (enabled)
        {
            roomPlacementDebugBeforeEdit =
                modularRoomController.RoomPlacementDebug;
            modularRoomController.RoomPlacementDebug = true;
            roomPlacementEditMessage = "PLACEMENT EDIT MODE";
        }
        else
        {
            modularRoomController.SetAllPlacementEditItemsVisible();
            // Leaving placement mode is a commit point. This also covers
            // keyboard nudges or an interrupted drag before the next launch.
            modularRoomController.SavePlacementEdits();
            modularRoomController.RoomPlacementDebug =
                roomPlacementDebugBeforeEdit;
            roomPlacementSelectedKey = "";
            roomPlacementShelfOnlyKey = "";
            roomPlacementEditMessage = "PLACEMENT LOCKED";
        }
        roomPlacementEditMessageUntil = Time.unscaledTime + 1.8f;
    }

    private void UpdateRoomPlacementEditDrag()
    {
        if (!roomPlacementEditMode || !roomPlacementDragging ||
            modularRoomController == null)
            return;
        if (!Input.GetMouseButton(0))
        {
            if (roomPlacementDragChanged)
                modularRoomController.SavePlacementEdits();
            roomPlacementDragging = false;
            roomPlacementDragChanged = false;
            roomPlacementDragSnapshot = null;
            return;
        }

        var screenPoint = Input.mousePosition;
        var topLeftPoint = new Vector2(screenPoint.x,
            Screen.height - screenPoint.y);
        var scale = Mathf.Min(Screen.width / 1180f,
            Screen.height / 760f);
        if (scale <= 0f) return;
        var offset = new Vector2(
            (Screen.width - 1180f * scale) * .5f,
            (Screen.height - 760f * scale) * .5f);
        ApplyRoomPlacementDrag((topLeftPoint - offset) / scale);
    }

    private void ApplyRoomPlacementDrag(Vector2 guiPoint)
    {
        RoomPlacementEditItem selected;
        if (!modularRoomController.TryGetPlacementEditItem(
                roomPlacementSelectedKey, out selected))
            return;
        if (!roomPlacementDragChanged)
        {
            PushRoomPlacementUndo(roomPlacementDragSnapshot);
            roomPlacementDragChanged = true;
        }
        var sourceDelta = StudioHomeGuiPointToSourcePoint(guiPoint) -
                          roomPlacementDragStartSource;
        var position = new Vector2(
            Mathf.Round(roomPlacementDragItemStartPosition.x + sourceDelta.x),
            Mathf.Round(roomPlacementDragItemStartPosition.y + sourceDelta.y));
        modularRoomController.ApplyPlacementEdit(selected.key, position,
            selected.scale, selected.sortingOrder, selected.hidden);
    }

    private string RoomPlacementItemAtGuiPoint(Vector2 guiPoint)
    {
        if (!string.IsNullOrEmpty(roomPlacementShelfOnlyKey))
        {
            RoomPlacementEditItem restricted;
            if (!modularRoomController.TryGetPlacementEditItem(
                    roomPlacementShelfOnlyKey, out restricted) ||
                restricted.hidden)
                return "";
            var restrictedRect = StudioHomeSourcePixelRectToGuiRect(
                restricted.visualRect);
            return restrictedRect.Contains(guiPoint)
                ? restricted.key : "";
        }

        var items = modularRoomController.GetPlacementEditItems();
        var selected = "";
        var selectedOrder = int.MinValue;
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].hidden ||
                modularRoomController.IsPlacementLocked(items[i].key) ||
                items[i].sortingOrder < selectedOrder)
                continue;
            var rect = StudioHomeSourcePixelRectToGuiRect(items[i].visualRect);
            if (!rect.Contains(guiPoint)) continue;
            selected = items[i].key;
            selectedOrder = items[i].sortingOrder;
        }
        return selected;
    }

    private Vector2 StudioHomeGuiPointToSourcePoint(Vector2 guiPoint)
    {
        var rendered = StudioHomeBackgroundRenderedRect();
        var roomTexture = ActiveStudioRoomTexture();
        var sourceWidth = roomTexture == null
            ? ModularRoomController.SourceWidth : roomTexture.width;
        var sourceHeight = roomTexture == null
            ? ModularRoomController.SourceHeight : roomTexture.height;
        if (rendered.width <= 0f || rendered.height <= 0f)
            return guiPoint;
        return new Vector2(
            (guiPoint.x - rendered.x) * sourceWidth / rendered.width,
            (guiPoint.y - rendered.y) * sourceHeight / rendered.height);
    }

    private void PushRoomPlacementUndo(RoomPlacementEditState snapshot)
    {
        if (snapshot == null) return;
        roomPlacementUndo.Push(snapshot);
        if (roomPlacementUndo.Count <= 100) return;
        var trimmed = roomPlacementUndo.ToArray();
        roomPlacementUndo.Clear();
        for (var i = Mathf.Min(99, trimmed.Length - 1); i >= 0; i--)
            roomPlacementUndo.Push(trimmed[i]);
    }

    private void DrawRoomPlacementSelection()
    {
        RoomPlacementEditItem item;
        if (string.IsNullOrEmpty(roomPlacementSelectedKey) ||
            !modularRoomController.TryGetPlacementEditItem(
                roomPlacementSelectedKey, out item) || item.hidden)
            return;
        var rect = StudioHomeSourcePixelRectToGuiRect(item.visualRect);
        GUI.color = new Color(1f, .88f, .14f, 1f);
        DrawOutline(new Rect(rect.x - 3f, rect.y - 3f,
            rect.width + 6f, rect.height + 6f), 3f);
        GUI.color = Color.white;
    }

    private void DrawInternetPlacementDebug()
    {
        if (modularRoomController == null) return;
        var items = modularRoomController.GetPlacementEditItems();
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 8,
            alignment = TextAnchor.UpperLeft,
            wordWrap = false
        };
        style.normal.textColor = new Color(.78f, .92f, 1f);
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].hidden) continue;
            var rect = StudioHomeSourcePixelRectToGuiRect(
                items[i].visualRect);
            GUI.color = new Color(.22f, .78f, 1f, .42f);
            DrawOutline(rect, 1f);
            var label = new Rect(rect.x, Mathf.Max(108f, rect.y - 16f),
                Mathf.Max(110f, rect.width), 15f);
            GUI.color = new Color(0f, 0f, 0f, .76f);
            GUI.DrawTexture(label, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(label, items[i].assetId, style);
        }
        GUI.color = Color.white;
    }

    private void DrawRoomPlacementEditPanel()
    {
        var panel = RoomPlacementEditPanelRect();
        GUI.color = new Color(.008f, .009f, .018f, .94f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .78f, .12f, .96f);
        DrawOutline(panel, 2f);

        var titleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        titleStyle.normal.textColor = new Color(1f, .88f, .28f);
        var shelfOnly = !string.IsNullOrEmpty(
            roomPlacementShelfOnlyKey);
        var albumPositionOnly = internetStudioActive &&
                                roomPlacementShelfOnlyKey ==
                                ModularRoomController
                                    .InternetReleaseShelfPlacementKey;
        var shelfTitle = roomPlacementShelfOnlyKey ==
                         ModularRoomController.InternetReleaseShelfPlacementKey ||
                         roomPlacementShelfOnlyKey ==
                         ModularRoomController.ReleaseShelfDisplayPlacementKey
            ? albumPositionOnly
                ? SettingsText("调整专辑位置", "MOVE ALBUMS")
                : SettingsText("移动唱片收藏", "MOVE RECORDS")
            : SettingsText("移动音效收藏", "MOVE SFX");
        GUI.Label(new Rect(panel.x + 12f, panel.y + 8f,
            panel.width - 76f, 22f), shelfOnly
                ? shelfTitle
                : "ROOM PLACEMENT · F8", titleStyle);

        var exitStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8
        };
        var exitRect = RoomPlacementEditExitRect(panel);
        GUI.color = new Color(.18f, .07f, .08f, .95f);
        GUI.DrawTexture(exitRect, whiteTexture);
        GUI.color = new Color(1f, .45f, .25f, .9f);
        DrawOutline(exitRect, 1f);
        GUI.color = Color.white;
        if (GUI.Button(exitRect, "EXIT", exitStyle))
            SetRoomPlacementEditMode(false);

        var bodyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            wordWrap = false,
            richText = false
        };
        bodyStyle.normal.textColor = new Color(.86f, .88f, .96f);
        RoomPlacementEditItem item;
        var selected = modularRoomController.TryGetPlacementEditItem(
            roomPlacementSelectedKey, out item);
        var details = selected
            ? shelfOnly
                ? albumPositionOnly
                    ? string.Format("Album group\nX: {0:0}\nY: {1:0}\nPosition only",
                        item.position.x, item.position.y)
                    : string.Format("Selected: {0}\nX: {1:0}\nY: {2:0}\nScale: {3:0.00}",
                        item.assetId, item.position.x, item.position.y,
                        item.scale)
                : item.supportsSizeEditing
                ? string.Format("Selected: {0}{1}\nX: {2:0}  Y: {3:0}\nWidth: {4:0}  Height: {5:0}\nOrder: {6}",
                    item.assetId, item.hidden ? "  [HIDDEN]" : "",
                    item.position.x, item.position.y,
                    item.visualRect.width, item.visualRect.height,
                    item.sortingOrder)
                : string.Format("Selected: {0}{1}\nX: {2:0}\nY: {3:0}\nScale: {4:0.00}\nOrder: {5}",
                    item.assetId, item.hidden ? "  [HIDDEN]" : "",
                    item.position.x, item.position.y, item.scale,
                    item.sortingOrder)
            : "Selected: NONE\nX: --\nY: --\nScale/Size: --\nOrder: --";
        GUI.Label(new Rect(panel.x + 12f, panel.y + 34f,
            panel.width - 24f, 96f), details, bodyStyle);

        var helpStyle = new GUIStyle(bodyStyle) { fontSize = 8 };
        helpStyle.normal.textColor = new Color(.56f, .62f, .76f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 131f,
            panel.width - 24f, 66f),
            shelfOnly
                ? albumPositionOnly
                    ? "DRAG ALBUMS · ARROWS 1PX\nSHIFT + ARROWS = 5PX · R RESET\nEXIT SAVES POSITION · CTRL/CMD+Z UNDO"
                    : "DRAG SHELF · ARROWS 1PX\nSHIFT + ARROWS = 5PX · [ ] SCALE\nEXIT SAVES POSITION/SIZE · CTRL/CMD+Z UNDO"
                : "DRAG · ARROWS 1PX · SHIFT = LARGE STEP\n[ ] SCALE · , . WIDTH · - = HEIGHT\nPGUP/PGDN ORDER · DEL HIDE · R RESET\nCTRL/CMD+S SAVE · CTRL/CMD+Z UNDO",
            helpStyle);

        if (!string.IsNullOrEmpty(roomPlacementEditMessage) &&
            Time.unscaledTime < roomPlacementEditMessageUntil)
        {
            GUI.color = new Color(.58f, 1f, .15f);
            GUI.Label(new Rect(panel.x + 12f, panel.yMax - 22f,
                panel.width - 24f, 18f), roomPlacementEditMessage,
                helpStyle);
        }
        GUI.color = Color.white;
    }

    private static Rect RoomPlacementEditPanelRect() =>
        new Rect(910f, 118f, 252f, 214f);

    private static Rect RoomPlacementEditExitRect(Rect panel) =>
        new Rect(panel.xMax - 58f, panel.y + 7f, 48f, 22f);

    private void DrawStudioHomePlacementDebug()
    {
        var back = StudioHomeSourcePixelRectToGuiRect(new Rect(
            ModularRoomController.DeskSurfaceLeft,
            ModularRoomController.DeskSurfaceBackY,
            ModularRoomController.DeskSurfaceRight -
            ModularRoomController.DeskSurfaceLeft, 2f));
        var front = StudioHomeSourcePixelRectToGuiRect(new Rect(
            ModularRoomController.DeskSurfaceLeft,
            ModularRoomController.DeskSurfaceFrontY,
            ModularRoomController.DeskSurfaceRight -
            ModularRoomController.DeskSurfaceLeft, 2f));
        GUI.color = new Color(.15f, .55f, 1f, .92f);
        GUI.DrawTexture(back, whiteTexture);
        GUI.color = new Color(1f, .78f, .12f, .92f);
        GUI.DrawTexture(front, whiteTexture);
        var floor = StudioHomeSourcePixelRectToGuiRect(new Rect(
            ModularRoomController.FloorSurfaceLeft,
            ModularRoomController.FloorSurfaceY,
            ModularRoomController.FloorSurfaceRight -
            ModularRoomController.FloorSurfaceLeft, 2f));
        GUI.color = new Color(.24f, 1f, .68f, .92f);
        GUI.DrawTexture(floor, whiteTexture);

        var debugStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 9,
            alignment = TextAnchor.UpperLeft,
            wordWrap = false
        };
        debugStyle.normal.textColor = Color.white;

        var slots = modularRoomController.GetPlacementSlots();
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot == null || slot.CurrentDefinition == null) continue;
            var safeRect = StudioHomeSourcePixelRectToGuiRect(
                slot.VisualSafeRect);
            var freePlacement = slot.SlotType ==
                                    RoomEquipmentSlotType.Microphone ||
                                slot.SlotType == RoomEquipmentSlotType.Computer ||
                                slot.SlotType == RoomEquipmentSlotType.Speaker ||
                                slot.SlotType == RoomEquipmentSlotType.Midi;
            var hasSafeRect = !freePlacement &&
                              slot.VisualSafeRect.width > 0f &&
                              slot.VisualSafeRect.height > 0f;
            if (hasSafeRect)
            {
                GUI.color = slot.PlacementSurface == RoomPlacementSurface.Floor
                    ? new Color(.24f, 1f, .68f, .68f)
                    : new Color(.72f, .36f, 1f, .68f);
                DrawOutline(safeRect, 1f);
                GUI.Label(new Rect(safeRect.x + 2f, safeRect.y + 1f,
                    safeRect.width - 4f, 16f), slot.name + " SAFE", debugStyle);
            }
            DrawStudioHomePlacementPoint(slot.AnchorPoint, 9f,
                new Color(1f, .12f, .16f, .95f));
            DrawStudioHomePlacementPoint(slot.SpriteContactPoint, 4f,
                new Color(.2f, 1f, .3f, 1f));
            var visualRect = StudioHomeSourcePixelRectToGuiRect(
                slot.SourcePixelRect);
            var labelX = hasSafeRect ? safeRect.x : visualRect.x;
            var labelY = hasSafeRect ? safeRect.y + 17f : visualRect.y - 19f;
            if (hasSafeRect && slot.SlotType == RoomEquipmentSlotType.Computer)
                labelY = safeRect.y - 19f;
            else if (slot.SlotType == RoomEquipmentSlotType.Midi)
                labelY = safeRect.yMax + 2f;
            else if (hasSafeRect &&
                     slot.PlacementSurface == RoomPlacementSurface.Floor)
                labelY = safeRect.yMax - 20f;
            var label = new Rect(labelX, labelY, 205f, 18f);
            GUI.color = new Color(0f, 0f, 0f, .78f);
            GUI.DrawTexture(label, whiteTexture);
            GUI.color = slot.InvalidPerspective
                ? new Color(1f, .48f, .18f) : Color.white;
            GUI.Label(label, string.Format(
                "{0} p:{1:0},{2:0} a:{3:0},{4:0} s:{5:0.00} o:{6}{7}",
                slot.CurrentEquipmentId, slot.SourcePixelRect.x,
                slot.SourcePixelRect.y, slot.AnchorPoint.x,
                slot.AnchorPoint.y, slot.ResolvedScale,
                slot.ResolvedSortingOrder,
                slot.InvalidPerspective ? "  INVALID PERSPECTIVE" : ""),
                debugStyle);
        }

        var catPlacement = modularRoomController.CatResolvedPlacement;
        var catSafeRect = StudioHomeSourcePixelRectToGuiRect(
            modularRoomController.CatVisualSafeRect);
        var hasCatSafeRect = modularRoomController.CatVisualSafeRect.width > 0f &&
                             modularRoomController.CatVisualSafeRect.height > 0f;
        if (hasCatSafeRect)
        {
            GUI.color = new Color(.72f, .36f, 1f, .68f);
            DrawOutline(catSafeRect, 1f);
            GUI.Label(new Rect(catSafeRect.x + 2f, catSafeRect.y + 1f,
                catSafeRect.width - 4f, 16f), "CatSafeRect", debugStyle);
        }
        DrawStudioHomePlacementPoint(catPlacement.slotAnchor, 9f,
            new Color(1f, .12f, .16f, .95f));
        DrawStudioHomePlacementPoint(catPlacement.spriteContactPoint, 4f,
            new Color(.2f, 1f, .3f, 1f));
        var catVisualRect = StudioHomeSourcePixelRectToGuiRect(
            catPlacement.visualRect);
        var catLabel = hasCatSafeRect
            ? new Rect(catSafeRect.x, catSafeRect.y + 17f, 205f, 18f)
            : new Rect(catVisualRect.x, catVisualRect.y - 19f, 205f, 18f);
        GUI.color = new Color(0f, 0f, 0f, .78f);
        GUI.DrawTexture(catLabel, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(catLabel, string.Format(
            "cat_sleep  x:{0:0} y:{1:0}  scale:{2:0.00}  order:{3}",
            catPlacement.slotAnchor.x, catPlacement.slotAnchor.y,
            catPlacement.scale, catPlacement.sortingOrder), debugStyle);
        GUI.color = Color.white;

        var surfaceStyle = new GUIStyle(debugStyle)
        {
            alignment = TextAnchor.LowerLeft,
            fontStyle = FontStyle.Bold
        };
        surfaceStyle.normal.textColor = new Color(.18f, .62f, 1f);
        GUI.Label(new Rect(back.x, back.y - 18f, 180f, 18f),
            "DESK BACK ROW", surfaceStyle);
        surfaceStyle.normal.textColor = new Color(1f, .78f, .12f);
        GUI.Label(new Rect(front.x, front.y - 18f, 180f, 18f),
            "DESK FRONT EDGE", surfaceStyle);
        surfaceStyle.normal.textColor = new Color(.24f, 1f, .68f);
        GUI.Label(new Rect(floor.x, floor.y - 18f, 180f, 18f),
            "FLOOR SURFACE", surfaceStyle);
        GUI.color = Color.white;
    }

    private void DrawStudioHomePlacementPoint(Vector2 sourcePoint,
        float size, Color color)
    {
        var mapped = StudioHomeSourcePixelRectToGuiRect(new Rect(
            sourcePoint.x, sourcePoint.y, 1f, 1f)).position;
        GUI.color = color;
        GUI.DrawTexture(new Rect(mapped.x - size * .5f,
            mapped.y - size * .5f, size, size), whiteTexture);
    }

    private static Rect StudioHomeBackgroundCanvasRect() =>
        new Rect(0f, 0f, 1180f, 760f);

    private const ScaleMode StudioHomeBackgroundScaleMode =
        ScaleMode.StretchToFill;

    private static Rect StudioHomeCatInteractionSourcePixelRect() =>
        new Rect(0f, 606f, 190f, 156f);

    private Rect StudioHomeBackgroundRenderedRect()
    {
        var roomTexture = ActiveStudioRoomTexture();
        if (roomTexture == null)
            return StudioHomeBackgroundCanvasRect();
        return StudioTextureRenderedRect(StudioHomeBackgroundCanvasRect(),
            roomTexture.width, roomTexture.height,
            StudioHomeBackgroundScaleMode);
    }

    private Rect StudioHomeSourcePixelRectToGuiRect(Rect sourceRect)
    {
        var roomTexture = ActiveStudioRoomTexture();
        if (roomTexture == null) return sourceRect;
        return StudioSourcePixelRectToRenderedRect(sourceRect,
            roomTexture.width, roomTexture.height,
            StudioHomeBackgroundRenderedRect());
    }

    private Texture2D ActiveStudioRoomTexture()
    {
        return internetStudioActive && UsesWideInternetRoomBackground()
            ? internetStudioTexture : studioHomeRoomTexture;
    }

    private static Rect StudioTextureRenderedRect(Rect destination,
        float sourceWidth, float sourceHeight, ScaleMode scaleMode)
    {
        if (scaleMode != ScaleMode.ScaleToFit || sourceWidth <= 0f ||
            sourceHeight <= 0f)
            return destination;

        var scale = Mathf.Min(destination.width / sourceWidth,
            destination.height / sourceHeight);
        var width = sourceWidth * scale;
        var height = sourceHeight * scale;
        return new Rect(destination.center.x - width * .5f,
            destination.center.y - height * .5f, width, height);
    }

    private static Rect StudioSourcePixelRectToRenderedRect(Rect sourceRect,
        float sourceWidth, float sourceHeight, Rect renderedRect)
    {
        if (sourceWidth <= 0f || sourceHeight <= 0f) return sourceRect;
        var scaleX = renderedRect.width / sourceWidth;
        var scaleY = renderedRect.height / sourceHeight;
        return new Rect(renderedRect.x + sourceRect.x * scaleX,
            renderedRect.y + sourceRect.y * scaleY,
            sourceRect.width * scaleX, sourceRect.height * scaleY);
    }


    private void DrawStudioReleaseCollectionShelf(bool blocked)
    {
        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        var releases = StudioReleasedSongsNewestFirst(
            firstChapterMusicLibrary, releaseOrder);
        var shelf = StudioReleaseShelfRect();
        RoomPlacementEditItem placement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.ReleaseShelfDisplayPlacementKey,
                out placement))
        {
            if (placement.hidden && !roomPlacementEditMode) return;
            shelf = StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        }
        DrawStudioReleaseShelf(shelf, releases,
            ref studioReleaseShelfOffset, blocked);
    }

    private void DrawInternetReleaseCollectionShelf(bool blocked)
    {
        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        var releases = StudioReleasedSongsNewestFirst(
            firstChapterMusicLibrary, releaseOrder);
        RoomPlacementEditItem placement;
        if (modularRoomController == null ||
            !modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.InternetReleaseShelfPlacementKey,
                out placement))
            return;
        if (placement.hidden && !roomPlacementEditMode) return;
        var shelf = StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        DrawInternetReleaseShelfContents(shelf, releases,
            ref internetStudioReleaseShelfOffset, blocked,
            InternetReleaseShelfVisibleSlots);
    }

    private void DrawInternetSfxCollectionShelf(bool blocked)
    {
        if (!StudioAdditionalCollectionShelvesEnabled ||
            modularRoomController == null)
            return;
        RoomPlacementEditItem placement;
        if (!modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.InternetSfxShelfDisplayPlacementKey,
                out placement) || placement.hidden)
            return;
        var sounds = new List<int>();
        for (var i = 0; i < storePurchased.Length; i++)
            if (storePurchased[i] && StudioShelfStoreItemIsSound(i))
                sounds.Add(i);
        var shelf = StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        DrawInternetSfxShelfContents(shelf, sounds,
            ref studioSfxShelfPage, blocked, beatIce);
    }

    private void DrawInternetReleaseShelfContents(Rect shelf,
        List<MusicFileData> releases, ref int offset, bool blocked,
        int visibleSlots)
    {
        var maxOffset = StudioReleaseShelfMaxOffsetForSlots(releases.Count,
            visibleSlots);
        offset = Mathf.Clamp(offset, 0, maxOffset);
        if (releases.Count == 0)
        {
            DrawInternetEmptyShelf(shelf, beatRose);
            return;
        }
        for (var slot = 0; slot < visibleSlots; slot++)
        {
            var index = offset + slot;
            if (index >= releases.Count) break;
            DrawStudioReleaseShelfCard(
                StudioInternetShelfCardRectForSlots(shelf, slot,
                    visibleSlots), releases[index], blocked, true);
        }
        DrawInternetShelfOffsetButtons(shelf, ref offset, maxOffset,
            blocked, beatRose);
    }

    private void DrawInternetSfxShelfContents(Rect shelf, List<int> items,
        ref int page, bool blocked, Color accent)
    {
        var pageCount = StudioShelfPageCount(items.Count);
        page = Mathf.Clamp(page, 0, pageCount - 1);
        if (items.Count == 0)
        {
            DrawInternetEmptyShelf(shelf, accent);
            return;
        }
        for (var slot = 0; slot < 3; slot++)
        {
            var index = page * 3 + slot;
            if (index >= items.Count) break;
            DrawStudioStoreShelfCard(
                StudioInternetCompactShelfCardRect(shelf, slot),
                items[index], accent, false);
        }
        if (pageCount <= 1) return;
        var maxPage = pageCount - 1;
        DrawInternetShelfOffsetButtons(shelf, ref page, maxPage, blocked,
            accent);
    }

    private void DrawInternetShelfOffsetButtons(Rect shelf, ref int value,
        int maximum, bool blocked, Color accent)
    {
        if (maximum <= 0) return;
        var previous = StudioInternetShelfOffsetButtonRect(shelf, true);
        var next = StudioInternetShelfOffsetButtonRect(shelf, false);
        var style = StudioShelfArrowButtonStyle();
        var oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && !blocked && value > 0;
        if (UiButton(previous, "<", style)) value--;
        GUI.enabled = oldEnabled && !blocked && value < maximum;
        if (UiButton(next, ">", style)) value++;
        GUI.enabled = oldEnabled;
        GUI.color = Color.white;
    }

    private static Rect StudioInternetShelfOffsetButtonRect(Rect shelf,
        bool previous)
    {
        const float inset = 7f;
        const float width = 28f;
        return new Rect(previous ? shelf.x + inset : shelf.xMax - inset - width,
            shelf.y + 5f, width, 22f);
    }

    private void DrawStudioGrowthShelves(bool blocked)
    {
        EnsureFirstChapterMusicLibrary();
        var sounds = new List<int>();
        for (var i = 0; i < storePurchased.Length; i++)
        {
            if (storePurchased[i] && StudioShelfStoreItemIsSound(i))
                sounds.Add(i);
        }

        var shelf = StudioEffectShelfRect();
        RoomPlacementEditItem placement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.SfxShelfDisplayPlacementKey,
                out placement))
        {
            if (placement.hidden && !roomPlacementEditMode) return;
            shelf = StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        }

        DrawStudioStoreShelf(shelf,
            SettingsText("音效收藏", "SFX COLLECTION"), sounds,
            ref studioSfxShelfPage, blocked, beatIce);
    }

    private static List<MusicFileData> StudioReleasedSongsNewestFirst(
        List<MusicFileData> library, string[] releaseOrder)
    {
        var result = new List<MusicFileData>();
        if (library == null || library.Count == 0) return result;

        var addedIds = new HashSet<string>(StringComparer.Ordinal);
        if (releaseOrder != null)
            for (var orderIndex = 0; orderIndex < releaseOrder.Length;
                 orderIndex++)
            {
                var id = releaseOrder[orderIndex];
                if (string.IsNullOrEmpty(id) || addedIds.Contains(id))
                    continue;
                for (var libraryIndex = 0;
                     libraryIndex < library.Count; libraryIndex++)
                {
                    var file = library[libraryIndex];
                    if (!StudioShelfIsReleasedSong(file) || file.id != id)
                        continue;
                    result.Add(file);
                    addedIds.Add(id);
                    break;
                }
            }

        // Old saves do not contain releaseOrder. Library masters are normally
        // appended, so reverse order is the safest migration approximation.
        for (var index = library.Count - 1; index >= 0; index--)
        {
            var file = library[index];
            if (!StudioShelfIsReleasedSong(file) ||
                (!string.IsNullOrEmpty(file.id) && addedIds.Contains(file.id)))
                continue;
            result.Add(file);
            if (!string.IsNullOrEmpty(file.id)) addedIds.Add(file.id);
        }
        return result;
    }

    private static bool StudioShelfIsReleasedSong(MusicFileData file) =>
        file != null && file.type == MusicFileType.FullMix &&
        file.hasBeenReleased;

    // These rectangles match the three dark bays painted into the final room
    // artwork. Keep collection overlays inside them so the metal shelf frame
    // remains visible on every side.
    private static Rect StudioReleaseShelfRect() =>
        new Rect(808f, 138f, 361f, 136f);

    private static Rect StudioEffectShelfRect() =>
        new Rect(808f, 296f, 361f, 136f);

    private static Rect StudioSoundShelfRect() =>
        new Rect(808f, 463f, 361f, 162f);

    private static bool StudioShelfStoreItemIsEffect(int index)
    {
        return IsStoreEffectIndex(index);
    }

    private static bool StudioShelfStoreItemIsSound(int index)
    {
        return index >= 0 &&
               index < ImportedAudioStoreStartIndex + ImportedAudioStoreCount &&
               IsStoreOneShotSfxIndex(index);
    }

    private void DrawStudioReleaseShelf(Rect shelf,
        List<MusicFileData> releases, ref int offset, bool blocked)
    {
        DrawStudioReleaseShelfWithSlots(shelf, releases, ref offset,
            blocked, 3);
    }

    private void DrawStudioReleaseShelfWithSlots(Rect shelf,
        List<MusicFileData> releases, ref int offset, bool blocked,
        int visibleSlots)
    {
        var title = SettingsText("作品唱片", "RELEASES");
        DrawStudioReleaseShelfHeaderWithSlots(shelf, title, releases.Count,
            ref offset, blocked, beatRose, visibleSlots);
        offset = StudioReleaseShelfClampedOffsetForSlots(offset,
            releases.Count, visibleSlots);
        if (releases.Count == 0)
        {
            DrawStudioEmptyShelf(shelf, beatRose);
            return;
        }
        for (var slot = 0; slot < visibleSlots; slot++)
        {
            var card = StudioShelfCardRectForSlots(shelf, slot,
                visibleSlots);
            var index = offset + slot;
            if (index < releases.Count)
                DrawStudioReleaseShelfCard(card, releases[index], blocked);
        }
    }

    private void DrawStudioReleaseShelfHeader(Rect shelf, string title,
        int count, ref int offset, bool blocked, Color accent)
    {
        DrawStudioReleaseShelfHeaderWithSlots(shelf, title, count, ref offset,
            blocked, accent, 3);
    }

    private void DrawStudioReleaseShelfHeaderWithSlots(Rect shelf,
        string title,
        int count, ref int offset, bool blocked, Color accent,
        int visibleSlots)
    {
        var maxOffset = StudioReleaseShelfMaxOffsetForSlots(count,
            visibleSlots);
        offset = Mathf.Clamp(offset, 0, maxOffset);

        var style = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 0, 0, 0)
        };
        style.normal.textColor = new Color(.92f, .88f, .94f);
        GUI.Label(new Rect(shelf.x + 6f, shelf.y, 190f, 25f),
            $"{title}  {count}", style);

        if (maxOffset <= 0) return;
        var newer = new Rect(shelf.xMax - 76f, shelf.y + 2f, 34f, 22f);
        var older = new Rect(shelf.xMax - 38f, shelf.y + 2f, 34f, 22f);
        var arrowButtonStyle = StudioShelfArrowButtonStyle();
        var oldEnabled = GUI.enabled;
        var newerEnabled = oldEnabled && !blocked && offset > 0;
        var olderEnabled = oldEnabled && !blocked && offset < maxOffset;
        GUI.enabled = newerEnabled;
        if (UiButton(newer, "<", arrowButtonStyle)) offset--;
        GUI.enabled = olderEnabled;
        if (UiButton(older, ">", arrowButtonStyle)) offset++;
        GUI.enabled = oldEnabled;
    }

    private GUIStyle StudioShelfArrowButtonStyle()
    {
        var style = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 1),
            margin = new RectOffset(0, 0, 0, 0)
        };
        style.normal.textColor = new Color(.82f, .76f, .90f);
        style.hover.textColor = Color.white;
        style.active.textColor = beatIce;
        style.focused.textColor = style.normal.textColor;
        style.onNormal.textColor = style.normal.textColor;
        style.onHover.textColor = Color.white;
        style.onActive.textColor = beatIce;
        return style;
    }

    private static int StudioReleaseShelfMaxOffset(int itemCount) =>
        Mathf.Max(0, itemCount - 3);

    private static int StudioReleaseShelfMaxOffsetForSlots(int itemCount,
        int visibleSlots) =>
        Mathf.Max(0, itemCount - Mathf.Max(1, visibleSlots));

    private static int StudioReleaseShelfClampedOffset(int offset,
        int itemCount) =>
        Mathf.Clamp(offset, 0, StudioReleaseShelfMaxOffset(itemCount));

    private static int StudioReleaseShelfClampedOffsetForSlots(int offset,
        int itemCount, int visibleSlots) =>
        Mathf.Clamp(offset, 0,
            StudioReleaseShelfMaxOffsetForSlots(itemCount, visibleSlots));

    private void DrawStudioStoreShelf(Rect shelf, string title,
        List<int> items, ref int page, bool blocked, Color accent)
    {
        DrawStudioShelfHeader(shelf, title, items.Count, ref page, blocked,
            accent);
        page = StudioShelfClampedPage(page, items.Count);
        if (items.Count == 0)
        {
            DrawStudioEmptyShelf(shelf, accent);
            return;
        }
        for (var slot = 0; slot < 3; slot++)
        {
            var card = StudioShelfCardRect(shelf, slot);
            var index = page * 3 + slot;
            if (index < items.Count)
                DrawStudioStoreShelfCard(card, items[index], accent);
        }
    }

    private void DrawStudioStoreShelfCompact(Rect shelf, string title,
        List<int> items, ref int page, bool blocked, Color accent)
    {
        DrawStudioShelfHeader(shelf, title, items.Count, ref page, blocked,
            accent);
        page = StudioShelfClampedPage(page, items.Count);
        if (items.Count == 0)
        {
            DrawStudioEmptyShelf(shelf, accent);
            return;
        }
        for (var slot = 0; slot < 3; slot++)
        {
            var index = page * 3 + slot;
            if (index >= items.Count) break;
            DrawStudioStoreShelfCard(
                StudioCompactShelfCardRect(shelf, slot), items[index],
                accent, false);
        }
    }

    private void DrawStudioShelfHeader(Rect shelf, string title, int count,
        ref int page, bool blocked, Color accent)
    {
        var pageCount = StudioShelfPageCount(count);
        page = Mathf.Clamp(page, 0, pageCount - 1);

        var style = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 0, 0, 0)
        };
        style.normal.textColor = new Color(.92f, .88f, .94f);
        GUI.Label(new Rect(shelf.x + 6f, shelf.y, 184f, 25f), title, style);

        // A single page needs no pager. In particular, a completely empty bay
        // should read as EMPTY rather than as two disabled square buttons and
        // a misleading 1/1 counter.
        if (pageCount <= 1) return;

        var previous = new Rect(shelf.xMax - 126f, shelf.y + 2f, 30f, 22f);
        var next = new Rect(shelf.xMax - 32f, shelf.y + 2f, 30f, 22f);
        var arrowButtonStyle = StudioShelfArrowButtonStyle();
        var oldEnabled = GUI.enabled;
        var previousEnabled = oldEnabled && !blocked && page > 0;
        var nextEnabled = oldEnabled && !blocked && page < pageCount - 1;
        if (previousEnabled)
            DrawStudioHomeHotspotGlow(previous, accent,
                previous.Contains(Event.current.mousePosition), .4f);
        if (nextEnabled)
            DrawStudioHomeHotspotGlow(next, accent,
                next.Contains(Event.current.mousePosition), 1.1f);
        GUI.enabled = previousEnabled;
        if (UiButton(previous, "<", arrowButtonStyle)) page--;
        GUI.enabled = nextEnabled;
        if (UiButton(next, ">", arrowButtonStyle)) page++;
        GUI.enabled = oldEnabled;
        var pagerStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 9,
            padding = new RectOffset(0, 0, 0, 0)
        };
        pagerStyle.normal.textColor = accent;
        GUI.Label(new Rect(shelf.xMax - 94f, shelf.y + 3f, 60f, 20f),
            $"{page + 1}/{pageCount}", pagerStyle);
    }

    private static int StudioShelfPageCount(int itemCount)
    {
        return Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(0, itemCount) / 3f));
    }

    private static int StudioShelfClampedPage(int page, int itemCount)
    {
        return Mathf.Clamp(page, 0, StudioShelfPageCount(itemCount) - 1);
    }

    private static Rect StudioShelfCardRect(Rect shelf, int slot)
    {
        return StudioShelfCardRectForSlots(shelf, slot, 3);
    }

    private static Rect StudioShelfCardRectForSlots(Rect shelf, int slot,
        int visibleSlots)
    {
        const float gap = 8f;
        visibleSlots = Mathf.Max(1, visibleSlots);
        var width = (shelf.width - 16f - gap * (visibleSlots - 1)) /
                    visibleSlots;
        return new Rect(shelf.x + 8f + slot * (width + gap), shelf.y + 35f,
            width, shelf.height - 43f);
    }

    private static Rect StudioCompactShelfCardRect(Rect shelf, int slot)
    {
        const float leftPadding = 10f;
        // Only tighten the physical SFX cartridges. Header and collection
        // group placement remain unchanged.
        const float gap = 1f;
        var contentHeight = Mathf.Max(42f, shelf.height - 43f);
        var width = Mathf.Clamp(contentHeight * .66f, 58f, 82f);
        return new Rect(shelf.x + leftPadding + slot * (width + gap),
            shelf.y + 35f, width, contentHeight);
    }

    private static Rect StudioInternetShelfCardRectForSlots(Rect shelf,
        int slot, int visibleSlots)
    {
        const float gap = 8f;
        const float spacingScale = .78f;
        visibleSlots = Mathf.Max(1, visibleSlots);
        var width = (shelf.width - 16f - gap * (visibleSlots - 1)) /
                    visibleSlots;
        // Keep the authored jewel-case size, but pull the slot centers toward
        // the middle so three albums read as one display instead of isolated
        // objects spread across the entire bay.
        var spacing = (width + gap) * spacingScale;
        var groupWidth = width + spacing * (visibleSlots - 1);
        var left = shelf.center.x - groupWidth * .5f;
        return new Rect(left + slot * spacing, shelf.y + 6f, width,
            shelf.height - 14f);
    }

    private static Rect StudioInternetCompactShelfCardRect(Rect shelf,
        int slot)
    {
        var contentHeight = Mathf.Max(42f, shelf.height - 12f);
        var width = Mathf.Clamp(contentHeight * .66f, 58f, 82f);
        // The three cartridges occupy the quarter points, leaving symmetric
        // gutters for the carousel arrows at the extreme left and right.
        var centerX = shelf.x + shelf.width * (slot + 1f) / 4f;
        return new Rect(Mathf.Round(centerX - width * .5f),
            shelf.y + 5f, width, contentHeight);
    }

    private void DrawInternetEmptyShelf(Rect shelf, Color accent)
    {
        var content = new Rect(shelf.x + 10f, shelf.y + 6f,
            shelf.width - 20f, shelf.height - 14f);
        var emptyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        emptyStyle.normal.textColor = new Color(accent.r, accent.g,
            accent.b, .56f);
        GUI.Label(content, "EMPTY", emptyStyle);
    }

    private void DrawStudioEmptyShelf(Rect shelf, Color accent)
    {
        var content = new Rect(shelf.x + 10f, shelf.y + 34f,
            shelf.width - 20f, shelf.height - 42f);
        var emptyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        emptyStyle.normal.textColor = new Color(accent.r, accent.g,
            accent.b, .56f);
        GUI.Label(content, "EMPTY", emptyStyle);
    }

    private static Rect StudioReleaseShelfAlbumCaseRect(Rect card,
        bool restOnShelfRail)
    {
        var caseSize = Mathf.Floor(Mathf.Min(card.width - 22f,
            card.height - 21f));
        // Internet-studio bays are much taller than the compact home shelf.
        // Keep the title beneath the jewel case and land the complete card on
        // the lower rail instead of leaving it floating against the bay top.
        var y = restOnShelfRail
            ? card.yMax - caseSize - 21f
            : card.y + 2f;
        return new Rect(Mathf.Round(card.center.x - caseSize * .5f),
            Mathf.Round(y), caseSize, caseSize);
    }

    private void DrawStudioReleaseShelfCard(Rect card, MusicFileData file,
        bool blocked, bool restOnShelfRail = false)
    {
        var albumCase = StudioReleaseShelfAlbumCaseRect(card,
            restOnShelfRail);
        var hitArea = StudioReleaseShelfCardHitRect(card, restOnShelfRail);
        var hovered = !blocked && hitArea.Contains(Event.current.mousePosition);
        if (!blocked)
            DrawStudioHomeHotspotGlow(albumCase, beatRose, hovered, 1.9f);

        // A small physical jewel-case body: deep shadow, rear thickness,
        // front acrylic and a square insert. The insert is the generated song
        // cover, so the case can be reused for every future release.
        GUI.color = new Color(0f, 0f, 0f, .58f);
        GUI.DrawTexture(new Rect(albumCase.x + 5f, albumCase.y + 6f,
            albumCase.width, albumCase.height), whiteTexture);
        GUI.color = new Color(.07f, .045f, .095f, 1f);
        GUI.DrawTexture(new Rect(albumCase.x + 4f, albumCase.y + 3f,
            albumCase.width, albumCase.height), whiteTexture);
        GUI.color = new Color(.20f, .16f, .24f, 1f);
        GUI.DrawTexture(new Rect(albumCase.xMax, albumCase.y + 5f,
            4f, albumCase.height - 2f), whiteTexture);
        GUI.DrawTexture(new Rect(albumCase.x + 5f, albumCase.yMax,
            albumCase.width - 1f, 4f), whiteTexture);
        GUI.color = new Color(.72f, .68f, .76f, .96f);
        GUI.DrawTexture(albumCase, whiteTexture);

        var cover = new Rect(albumCase.x + 5f, albumCase.y + 4f,
            albumCase.width - 9f, albumCase.height - 8f);
        if (!DrawMusicFileAlbumCover(cover, file))
        {
            GUI.color = new Color(.18f, .06f, .24f, .96f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = beatRose;
            GUI.Label(cover, "♪", subtitleStyle);
        }
        GUI.color = new Color(.13f, .10f, .17f, .94f);
        GUI.DrawTexture(new Rect(albumCase.x, albumCase.y,
            4f, albumCase.height), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, hovered ? .34f : .20f);
        GUI.DrawTexture(new Rect(albumCase.x + 5f, albumCase.y + 4f,
            albumCase.width - 9f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(albumCase.x + 5f, albumCase.y + 6f,
            2f, albumCase.height - 12f), whiteTexture);
        GUI.color = new Color(.04f, .025f, .06f, .98f);
        DrawOutline(albumCase, 1f);
        GUI.color = Color.white;
        var name = Path.GetFileNameWithoutExtension(file.displayName ?? "");
        var nameStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            clipping = TextClipping.Clip,
            padding = new RectOffset(2, 2, 0, 0)
        };
        nameStyle.normal.textColor = new Color(.91f, .78f, .91f);
        GUI.Label(new Rect(card.x + 3f, albumCase.yMax + 3f,
            card.width - 6f, 14f), name, nameStyle);
        if (!blocked)
        {
            UseHandCursor(hitArea);
            if (UiButton(hitArea, new GUIContent("", SettingsText(
                    "点击试听已发行作品", "PLAY RELEASED MASTER")), GUIStyle.none))
                ToggleAlchemySourcePreview(file);
        }
    }

    private static Rect StudioReleaseShelfCardHitRect(Rect card,
        bool sharesTopPager)
    {
        const float horizontalInset = 3f;
        // Internet-studio cards extend beneath the pager for visual density.
        // Keep their click target below that strip so the later-drawn arrow
        // receives MouseDown instead of the card starting song playback.
        var topInset = sharesTopPager ? 23f : 0f;
        return new Rect(card.x + horizontalInset, card.y + topInset,
            Mathf.Max(0f, card.width - horizontalInset * 2f),
            Mathf.Max(0f, card.height - topInset));
    }

    private void DrawStudioStoreShelfCard(Rect card, int storeIndex,
        Color accent, bool showName = true)
    {
        GUI.color = Color.white;

        var iconSize = Mathf.Floor(Mathf.Min(card.width - 8f,
            card.height - 25f));
        var icon = new Rect(Mathf.Round(card.center.x - iconSize * .5f),
            card.y + 1f, iconSize, iconSize);
        if (!DrawStudioSfxShelfIcon(icon, storeIndex))
        {
            var iconStyle = new GUIStyle(subtitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                padding = new RectOffset(0, 0, 0, 0)
            };
            iconStyle.normal.textColor = accent;
            GUI.Label(icon, "♫", iconStyle);
        }
        var name = StoreDisplayName(storeIndex);
        var nameStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0)
        };
        nameStyle.normal.textColor = new Color(.88f, .85f, .92f);
        if (showName)
            GUI.Label(new Rect(card.x + 2f, card.yMax - 23f,
                card.width - 4f, 19f), new GUIContent(name, name), nameStyle);
        GUI.Label(card, new GUIContent("", name), GUIStyle.none);
    }

    private bool DrawStudioSfxShelfIcon(Rect rect, int storeIndex)
    {
        int atlasIndex;
        int slotIndex;
        if (!StudioSfxShelfIconAddress(storeIndex, out atlasIndex,
                out slotIndex) || atlasIndex < 0 ||
            atlasIndex >= studioSfxShelfIconAtlases.Length)
            return false;
        var atlas = studioSfxShelfIconAtlases[atlasIndex];
        if (atlas == null) return false;

        var drawRect = StudioSfxShelfIconDrawRect(rect, atlasIndex,
            slotIndex);
        GUI.DrawTextureWithTexCoords(drawRect, atlas,
            StudioSfxShelfIconUv(slotIndex), true);
        return true;
    }

    private static Rect StudioSfxShelfIconDrawRect(Rect rect,
        int atlasIndex, int slotIndex)
    {
        const float atlasCellSize = 512f;
        const int targetBottomPadding = 36;
        var row = Mathf.Clamp(slotIndex, 0, 4) / 3;
        if (atlasIndex >= 0 &&
            atlasIndex < StudioSfxShelfIconCenterXPixels.Length &&
            slotIndex >= 0 &&
            slotIndex < StudioSfxShelfIconCenterXPixels[atlasIndex].Length)
        {
            var visibleCenterX =
                StudioSfxShelfIconCenterXPixels[atlasIndex][slotIndex];
            rect.x += rect.width *
                      ((atlasCellSize * .5f - visibleCenterX) /
                       atlasCellSize);
        }
        if (atlasIndex >= 0 &&
            atlasIndex < StudioSfxShelfIconBottomPaddingPixels.Length &&
            row < StudioSfxShelfIconBottomPaddingPixels[atlasIndex].Length)
        {
            var bottomPadding =
                StudioSfxShelfIconBottomPaddingPixels[atlasIndex][row];
            rect.y += rect.height *
                      ((bottomPadding - targetBottomPadding) / atlasCellSize);
        }
        return rect;
    }

    private static bool StudioSfxShelfIconAddress(int storeIndex,
        out int atlasIndex, out int slotIndex)
    {
        for (var atlas = 0;
             atlas < StudioSfxShelfIconStoreIndices.Length; atlas++)
        {
            var indices = StudioSfxShelfIconStoreIndices[atlas];
            for (var slot = 0; slot < indices.Length; slot++)
            {
                if (indices[slot] != storeIndex) continue;
                atlasIndex = atlas;
                slotIndex = slot;
                return true;
            }
        }
        atlasIndex = -1;
        slotIndex = -1;
        return false;
    }

    private static Rect StudioSfxShelfIconUv(int slotIndex)
    {
        var column = Mathf.Clamp(slotIndex, 0, 4) % 3;
        var row = Mathf.Clamp(slotIndex, 0, 4) / 3;
        return new Rect(column / 3f, row == 0 ? .5f : 0f, 1f / 3f,
            .5f);
    }

    private static GUIStyle StudioToastTextStyle(GUIStyle source) => new GUIStyle(source)
    {
        wordWrap = true, alignment = TextAnchor.MiddleLeft,
        clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0)
    };

    private float studioToastCenteredUntil;

    private static Rect StudioToastRect(string text, GUIStyle style,
        bool centered)
    {
        var height = Mathf.Max(48f, Mathf.Ceil(style.CalcHeight(new GUIContent(text), 490f)) + 20f);
        // Keep transient studio notices in the safe center of the scene.
        // Bottom-aligned notices were obscured by the persistent navigation bar.
        var y = (760f - height) * .5f;
        return new Rect(330f, y, 520f, height);
    }

    private void DrawStudioToast(Color accent)
    {
        var style = StudioToastTextStyle(smallStyle);
        var toast = StudioToastRect(studioToast, style,
            Time.unscaledTime < studioToastCenteredUntil);
        GUI.color = new Color(.035f, .025f, .052f, .94f);
        GUI.DrawTexture(toast, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(toast.x, toast.y, 5f, toast.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(toast.x + 18f, toast.y + 10f, toast.width - 30f, toast.height - 20f),
            studioToast, style);
    }

    private void DrawInternetStudioHubInteractables()
    {
        if (modularRoomController != null)
            modularRoomController.UseInternetPlacementLayout = true;
        var blocked = phoneOpen || storeOpen || cityMapOpen || settingsOpen ||
                      feyaStudioVisitDialogueActive || internetStudioIntroActive;
        HandleRoomPlacementEditInput();
        var interactionBlocked = blocked || roomPlacementEditMode;
        HandleSfxSamplerStudioDeviceInput(interactionBlocked, false);
        DrawInternetReleaseCollectionShelf(interactionBlocked);
        DrawStudioHomeEquipmentVisuals();
        DrawFeyaStudioVisitCharacter(interactionBlocked);
        DrawInternetSfxCollectionShelf(interactionBlocked);
        DrawSfxSamplerStudioDevice(interactionBlocked);
        DrawStudioWorldEnvironmentIntegration();
        var microphone = InternetStudioEquipmentHotspot(
            ModularRoomController.InternetMicrophonePlacementKey,
            new Rect(289.76f, 469.2f, 270.48f, 441.6f));
        var computer = InternetStudioEquipmentHotspot(
            ModularRoomController.InternetComputerPlacementKey,
            new Rect(612.12f, 418.08f, 245.76f, 163.84f));
        var keybed = InternetStudioSourceToGuiRect(new Rect(650f, 570f,
            280f, 52f));
        RoomPlacementEditItem midiPlacement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.InternetMidiPlacementKey,
                out midiPlacement))
            keybed = StudioHomeSourcePixelRectToGuiRect(
                midiPlacement.visualRect);

        if (!interactionBlocked)
        {
            DrawStudioHomeStation(microphone,
                SettingsText("麦克风", "MICROPHONE"),
                SettingsText("写词 + 录音", "WRITE + RECORD"),
                1, beatRose);
            DrawStudioHomeStation(computer,
                SettingsText("电脑", "COMPUTER"),
                SettingsText("工程 / 混音 / 项目管理",
                    "PROJECTS / MIX / FILES"), 2, beatIce);
            DrawInternetStudioCat();
            UseHandCursor(keybed);

            var pointer = Event.current.mousePosition;
            var hoveredSemitone = keybed.Contains(pointer)
                ? InternetPianoSemitoneAt(keybed, pointer)
                : -1;
            var highlightedSemitone = Time.unscaledTime < internetPianoKeyFlashUntil
                ? internetPianoLastSemitone : -1;
            if (highlightedSemitone >= 0 &&
                TryGetInternetPianoKeyRect(keybed, highlightedSemitone,
                    out var keyRect, out var blackKey))
            {
                // Only a real click changes the key. Neutral shading and a
                // short inset edge read as physical travel without adding the
                // former blue hover film over the photographed keyboard.
                GUI.color = blackKey
                    ? new Color(.03f, .008f, .04f, .38f)
                    : new Color(.015f, .018f, .035f, .28f);
                GUI.DrawTexture(new Rect(keyRect.x, keyRect.y + 2f,
                    keyRect.width, Mathf.Max(1f, keyRect.height - 2f)),
                    whiteTexture);
                GUI.color = new Color(0f, 0f, 0f, .42f);
                GUI.DrawTexture(new Rect(keyRect.x, keyRect.y,
                    keyRect.width, 2f), whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, blackKey ? .10f : .22f);
                GUI.DrawTexture(new Rect(keyRect.x + 1f,
                    keyRect.yMax - 2f, Mathf.Max(1f, keyRect.width - 2f),
                    1f), whiteTexture);
                GUI.color = Color.white;
            }

            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0 && hoveredSemitone >= 0)
            {
                PlayInternetPianoKey(hoveredSemitone);
                Event.current.Use();
            }
        }

        if (!string.IsNullOrEmpty(studioToast) &&
            Time.unscaledTime < studioToastUntil && !phoneOpen && !storeOpen)
            DrawStudioToast(beatIce);

        if (roomPlacementEditMode)
        {
            DrawInternetPlacementDebug();
            DrawRoomPlacementSelection();
            DrawRoomPlacementEditPanel();
        }
        else if (modularRoomController != null &&
                 modularRoomController.RoomPlacementDebug)
            DrawInternetPlacementDebug();
    }

    private Rect InternetStudioEquipmentHotspot(string placementKey,
        Rect fallbackSourceRect)
    {
        RoomPlacementEditItem placement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(placementKey,
                out placement) && !placement.hidden)
            return StudioHomeSourcePixelRectToGuiRect(placement.visualRect);
        return InternetStudioSourceToGuiRect(fallbackSourceRect);
    }

    private int InternetPianoSemitoneAt(Rect keybed, Vector2 pointer)
    {
        var whiteWidth = keybed.width / InternetPianoWhiteSemitones.Length;
        for (var index = 0; index < InternetPianoWhiteSemitones.Length - 1;
             index++)
        {
            if (InternetPianoWhiteSemitones[index + 1] -
                InternetPianoWhiteSemitones[index] != 2)
                continue;
            var blackRect = new Rect(keybed.x + (index + 1) * whiteWidth -
                                     whiteWidth * .28f,
                keybed.y, whiteWidth * .56f, keybed.height * .62f);
            if (blackRect.Contains(pointer))
                return InternetPianoWhiteSemitones[index] + 1;
        }

        var whiteIndex = Mathf.Clamp(Mathf.FloorToInt(
            (pointer.x - keybed.x) / whiteWidth), 0,
            InternetPianoWhiteSemitones.Length - 1);
        return InternetPianoWhiteSemitones[whiteIndex];
    }

    private bool TryGetInternetPianoKeyRect(Rect keybed, int semitone,
        out Rect keyRect, out bool blackKey)
    {
        var whiteWidth = keybed.width / InternetPianoWhiteSemitones.Length;
        var whiteIndex = Array.IndexOf(InternetPianoWhiteSemitones, semitone);
        if (whiteIndex >= 0)
        {
            keyRect = new Rect(keybed.x + whiteIndex * whiteWidth + 1f,
                keybed.y + 1f, Mathf.Max(2f, whiteWidth - 2f),
                keybed.height - 2f);
            blackKey = false;
            return true;
        }

        for (var index = 0; index < InternetPianoWhiteSemitones.Length - 1;
             index++)
        {
            if (InternetPianoWhiteSemitones[index] + 1 != semitone ||
                InternetPianoWhiteSemitones[index + 1] -
                InternetPianoWhiteSemitones[index] != 2)
                continue;
            keyRect = new Rect(keybed.x + (index + 1) * whiteWidth -
                               whiteWidth * .28f,
                keybed.y, whiteWidth * .56f, keybed.height * .62f);
            blackKey = true;
            return true;
        }

        keyRect = Rect.zero;
        blackKey = false;
        return false;
    }

    private void PlayInternetPianoKey(int semitone)
    {
        semitone = Mathf.Clamp(semitone, 0, internetPianoKeyClips.Length - 1);
        if (internetPianoKeyClips[semitone] == null)
            internetPianoKeyClips[semitone] = BuildInternetPianoKeyClip(semitone);
        var clip = internetPianoKeyClips[semitone];
        if (clip == null) return;

        if (padSource == null)
        {
            padSource = CreatePillMusicAudioSource("Music · Pad Preview",
                PillAudioRole.Instrument);
            padSource.playOnAwake = false;
            padSource.volume = .82f;
        }
        padSource.enabled = true;
        padSource.mute = false;
        padSource.loop = false;
        padSource.pitch = 1f;
        padSource.spatialBlend = 0f;
        padSource.PlayOneShot(clip, .88f);
        internetPianoLastSemitone = semitone;
        internetPianoKeyFlashUntil = Time.unscaledTime + .20f;
    }

    private AudioClip BuildInternetPianoKeyClip(int semitone)
    {
        const int rate = 44100;
        const float duration = 1.18f;
        var length = Mathf.RoundToInt(rate * duration);
        var data = new float[length];
        var frequency = 261.63f * Mathf.Pow(2f, semitone / 12f);
        for (var sample = 0; sample < length; sample++)
        {
            var time = sample / (float)rate;
            float voice;
            if (HasSampleBank(uprightPianoSamples))
            {
                var body = ReadPitchedInstrumentSample(uprightPianoSamples,
                    uprightPianoSampleFrequencies, frequency, time);
                var brightness = ReadPitchedInstrumentSample(uprightPianoSamples,
                    uprightPianoSampleFrequencies, frequency * 2f, time) * .10f;
                var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * time) *
                             Mathf.Exp(-time * 42f) * .07f;
                voice = body * .96f + brightness + hammer;
            }
            else
            {
                var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * time) *
                             Mathf.Exp(-time * 32f) * .20f;
                voice = ReadWavetable(electricPianoWave, frequency, time) * .82f +
                        ReadWavetable(electricPianoWave, frequency * .5f, time) *
                        .14f + hammer;
            }

            var attack = Mathf.Clamp01(time * 90f);
            var decay = Mathf.Exp(-time * 2.05f);
            var tail = Mathf.Clamp01((duration - time) / .09f);
            data[sample] = Mathf.Clamp(voice * attack * decay * tail * .86f,
                -1f, 1f);
        }

        var clip = AudioClip.Create($"Internet Piano {semitone:00}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private Rect InternetStudioSourceToGuiRect(Rect source)
    {
        if (internetStudioTexture == null) return source;
        var scale = 1180f / internetStudioTexture.width;
        var top = (760f - internetStudioTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(source.x * scale, top + source.y * scale,
            source.width * scale, source.height * scale);
    }

    private Font studioHudPixelFont;
    private Font studioHudPixelFontBold;

    private void EnsureStudioHudPixelFonts()
    {
        if (studioHudPixelFont == null)
            studioHudPixelFont = Resources.Load<Font>(
                "Fonts/PixelOperator");
        if (studioHudPixelFontBold == null)
            studioHudPixelFontBold = Resources.Load<Font>(
                "Fonts/PixelOperator-Bold");
    }

    private void DrawStudioCareerHud()
    {
        EnsureStudioHudPixelFonts();
        var usingFiveScreenPlate = EnsureStudioCareerHudPlateV2();
        // Five independent displays share one baseline so every career value
        // reads at the same hierarchy level.
        var plate = new Rect(10f, 7f, 1098f, 100f);
        // These bounds are calibrated to the five actual CRT wells in the V2
        // plate. The former hand-estimated positions drifted farther left on
        // every module, so the colored separators did not share equal inset
        // margins with their surrounding screens.
        var label = new Rect(96f, 20f, 181f, 62f);
        var street = new Rect(313f, 20f, 148f, 62f);
        var traffic = new Rect(497f, 20f, 146f, 62f);
        var audience = new Rect(680f, 20f, 146f, 62f);
        var funds = new Rect(862f, 20f, 156f, 62f);

        if (usingFiveScreenPlate)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, studioCareerHudPlateTexture,
                ScaleMode.StretchToFill);
        }
        else
        {
            DrawStudioHudModule(label, beatRose);
            DrawStudioHudModule(street, beatRose);
            DrawStudioHudModule(traffic, beatIce);
            DrawStudioHudModule(audience, acid);
            DrawStudioHudModule(funds, beatIce);
        }

        DrawStudioParallelReadout(label, SettingsText("厂牌", "LABEL"),
            CurrentLabelTitle(),
            beatRose, true);
        DrawStudioParallelReadout(street,
            SettingsText("街头声望", "STREET REP"),
            streetReputation.ToString("000"), beatRose, false);
        DrawStudioParallelReadout(traffic,
            SettingsText("互联网流量", "NET TRAFFIC"),
            FormatStudioHudCount(internetTraffic), beatIce, false);
        DrawStudioParallelReadout(audience, SettingsText("粉丝", "FANS"),
            FormatStudioHudCount(fans), acid, false);
        DrawStudioParallelReadout(funds, SettingsText("资金", "FUNDS"),
            $"¥ {cash:N0}",
            beatIce, false);

        GUI.Label(label, new GUIContent("", SettingsText(
            "厂牌头衔随发行和受众成长。",
            "Your label title grows with releases and audience.")), GUIStyle.none);
        GUI.Label(street, new GUIContent("", SettingsText(
            "发行作品、赢下 Diss 战和对抗战会提高街头声望。",
            "Releases, diss wins and combat wins raise street reputation.")), GUIStyle.none);
        GUI.Label(traffic, new GUIContent("", SettingsText(
            "互联网流量累计发行播放和线上事件曝光。",
            "Internet traffic accumulates plays and online-event reach.")), GUIStyle.none);
        GUI.Label(audience, new GUIContent("", SettingsText(
            "粉丝是会持续关注厂牌的核心受众。",
            "Fans are the label's returning core audience.")), GUIStyle.none);
        GUI.Label(funds, new GUIContent("", SettingsText(
            "发行、演出和合作带来资金，商店与事件会消耗资金。",
            "Releases, shows and collaborations earn funds; stores and events spend them.")), GUIStyle.none);

        DrawCareerCityMapLauncher();
    }

    private void DrawStudioSurveyLauncher()
    {
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      feyaArrivalActive || dissBattleOpen;
        if (blocked) return;

        // Keep utility launchers together on the left rail in the home room;
        // the bottom edge is now reserved for the production navigation.
        var button = studioHomeRoomTexture != null
            ? new Rect(99f, 120f, 62f, 56f)
            : new Rect(18f, 684f, 66f, 60f);
        var hovered = button.Contains(Event.current.mousePosition);
        var edge = hovered ? acid : beatIce;
        if (studioHomeRoomTexture != null)
            DrawStudioHomeHotspotGlow(button, beatIce, hovered, .85f);
        var face = hovered
            ? new Color(.075f, .105f, .095f, .98f)
            : new Color(.018f, .014f, .040f, .96f);

        DrawSurveyPixelRect(new Rect(button.x + 3f, button.y + 4f,
            button.width, button.height), new Color(.08f, .025f, .12f, .96f));
        DrawSurveyPixelRect(button, face);
        DrawSurveyPixelRect(new Rect(button.x + 5f, button.y,
            button.width - 10f, 2f), edge);
        DrawSurveyPixelRect(new Rect(button.x + 5f, button.yMax - 2f,
            button.width - 10f, 2f), edge);
        DrawSurveyPixelRect(new Rect(button.x, button.y + 5f, 2f,
            button.height - 10f), edge);
        DrawSurveyPixelRect(new Rect(button.xMax - 2f, button.y + 5f, 2f,
            button.height - 10f), edge);

        var paper = new Rect(button.x + 17f, button.y + 8f, 32f, 30f);
        DrawSurveyPixelRect(paper, new Color(.80f, .86f, .91f));
        DrawSurveyPixelRect(new Rect(paper.x + 9f, paper.y - 3f,
            14f, 6f), edge);
        for (var row = 0; row < 3; row++)
        {
            var y = paper.y + 7f + row * 7f;
            DrawSurveyPixelRect(new Rect(paper.x + 5f, y, 4f, 4f), edge);
            DrawSurveyPixelRect(new Rect(paper.x + 13f, y + 1f, 13f, 2f),
                new Color(.10f, .12f, .18f));
        }

        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        labelStyle.normal.textColor = edge;
        GUI.Label(new Rect(button.x + 3f, button.y + 42f,
            button.width - 6f, 14f), "SURVEY", labelStyle);
        GUI.color = Color.white;

        UseHandCursor(button);
        if (!UiButton(button,
                new GUIContent("", Loc("studio.survey.launcher")),
                GUIStyle.none))
            return;

        PlayDialogueChoiceConfirm();
        if (string.IsNullOrWhiteSpace(PlayerSurveyUrl))
        {
            status = Loc("studio.survey.unavailable");
            Debug.LogWarning("Player survey URL has not been configured.");
            return;
        }
        Application.OpenURL(PlayerSurveyUrl);
    }

    private void DrawSurveyPixelRect(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
    }

    private void DrawSurveyFeedbackPrompt()
    {
        var chapterOneComplete = ChapterOneStoryPolicy
            .ShouldShowChapterOneCompletionSurvey(
                storyFlags.producerArrivalComplete);
        var promptTitle = Loc(chapterOneComplete
            ? "survey.chapter_one_complete.title"
            : "survey.prompt.title");
        var promptBody = Loc(chapterOneComplete
            ? "survey.chapter_one_complete.body"
            : "survey.prompt.body");
        var screen = new Rect(0f, 0f, 1180f, 760f);
        GUI.color = new Color(.002f, .001f, .008f, .78f);
        GUI.DrawTexture(screen, whiteTexture);

        var panel = new Rect(278f, 182f, 624f, 376f);
        DrawSurveyPixelRect(new Rect(panel.x + 9f, panel.y + 11f,
            panel.width, panel.height), new Color(.09f, .018f, .13f, .96f));
        DrawSurveyPixelRect(panel, new Color(.012f, .009f, .026f, .99f));
        DrawSurveyPixelRect(new Rect(panel.x, panel.y, panel.width, 5f), beatRose);
        DrawSurveyPixelRect(new Rect(panel.x, panel.yMax - 5f,
            panel.width, 5f), beatIce);
        DrawSurveyPixelRect(new Rect(panel.x, panel.y, 5f,
            panel.height), beatRose);
        DrawSurveyPixelRect(new Rect(panel.xMax - 5f, panel.y, 5f,
            panel.height), beatIce);

        var warning = new Rect(panel.x + 42f, panel.y + 38f, 58f, 58f);
        DrawSurveyPixelRect(warning, new Color(.12f, .025f, .15f));
        DrawSurveyPixelRect(new Rect(warning.x + 25f, warning.y + 10f,
            8f, 25f), acid);
        DrawSurveyPixelRect(new Rect(warning.x + 25f, warning.y + 42f,
            8f, 8f), acid);

        var headingStyle = new GUIStyle(titleStyle)
        {
            fontSize = 28,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        headingStyle.normal.textColor = acid;
        GUI.Label(new Rect(panel.x + 122f, panel.y + 35f,
            panel.width - 164f, 66f), promptTitle,
            headingStyle);

        var copyStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = true
        };
        copyStyle.normal.textColor = new Color(.88f, .86f, .94f);
        GUI.Label(new Rect(panel.x + 48f, panel.y + 122f,
            panel.width - 96f, 78f), promptBody, copyStyle);

        var primary = new Rect(panel.x + 48f, panel.y + 222f,
            panel.width - 96f, 62f);
        DrawSurveyPixelRect(primary, new Color(.13f, .22f, .055f, .98f));
        DrawSurveyPixelRect(new Rect(primary.x, primary.y,
            primary.width, 3f), acid);
        DrawSurveyPixelRect(new Rect(primary.x, primary.yMax - 3f,
            primary.width, 3f), acid);
        var primaryStyle = new GUIStyle(buttonStyle)
        {
            fontSize = 19,
            fontStyle = FontStyle.Bold
        };
        primaryStyle.normal.textColor = acid;
        primaryStyle.hover.textColor = Color.white;
        UseHandCursor(primary);
        if (UiButton(primary, Loc("survey.prompt.action"), primaryStyle))
        {
            PlayDialogueChoiceConfirm();
            surveyFeedbackPromptOpen = false;
            Application.OpenURL(PlayerSurveyUrl);
        }

        var dismiss = new Rect(panel.x + 48f, panel.y + 303f,
            panel.width - 96f, 38f);
        var dismissStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Italic,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dismissStyle.normal.textColor = new Color(.52f, .49f, .60f);
        dismissStyle.hover.textColor = beatRose;
        UseHandCursor(dismiss);
        if (UiButton(dismiss, Loc("survey.prompt.dismiss"), dismissStyle))
        {
            PlayDialogueChoiceConfirm();
            surveyFeedbackPromptOpen = false;
        }
        GUI.color = Color.white;
    }

    private bool EnsureStudioCareerHudPlateV2()
    {
        if (studioCareerHudPlateTexture != null &&
            string.Equals(studioCareerHudPlateTexture.name,
                "StudioCareerHudPlateV2", StringComparison.Ordinal))
            return true;

        var fiveScreenPlate =
            Resources.Load<Texture2D>("UI/StudioCareerHudPlateV2");
        if (fiveScreenPlate == null)
            return false;

        fiveScreenPlate.filterMode = FilterMode.Point;
        fiveScreenPlate.wrapMode = TextureWrapMode.Clamp;
        studioCareerHudPlateTexture = fiveScreenPlate;
        return true;
    }

    private void DrawStudioParallelReadout(Rect rect, string heading,
        string value, Color valueColor, bool wideValue)
    {
        var headingStyle = new GUIStyle(GUI.skin.label)
        {
            font = phoneNavStyle.font,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        // The Pixel Operator bold face ships as its own family, so the style
        // stays Normal and avoids Unity faux-bolding the pixels a second
        // time. Without the font the previous default-skin look survives.
        if (studioHudPixelFontBold != null)
        {
            headingStyle.font = studioHudPixelFontBold;
            headingStyle.fontStyle = FontStyle.Normal;
        }
        var valueRect = StudioParallelValueRect(rect);
        var valueStyle = StudioParallelValueStyle(valueRect, value, wideValue);
        var headingColor = new Color(.68f, .73f, .80f);
        DrawPinnedLabel(new Rect(rect.x + 6f, rect.y + 2f,
            rect.width - 12f, 20f), heading, headingStyle, headingColor);
        GUI.color = new Color(valueColor.r, valueColor.g, valueColor.b, .42f);
        GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 24f,
            rect.width - 16f, 1f), whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(valueRect, value, valueStyle, valueColor);
    }

    private static Rect StudioParallelValueRect(Rect rect)
    {
        return new Rect(rect.x + 5f, rect.y + 27f,
            rect.width - 10f, 33f);
    }

    private GUIStyle StudioParallelValueStyle(Rect valueRect,
        string value, bool wideValue)
    {
        var style = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = wideValue ? 18 : 24,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        // Headings use the bold face, readouts the regular one: one family,
        // two weights, same colors as before. Sizes sit on multiples of the
        // 16px Pixel Operator design grid so glyphs stay crisp.
        if (studioHudPixelFont != null)
        {
            style.font = studioHudPixelFont;
            style.fontStyle = FontStyle.Normal;
        }
        var content = new GUIContent(value ?? "");
        const int minimumFontSize = 12;
        while (style.fontSize > minimumFontSize &&
               style.CalcSize(content).x > valueRect.width)
            style.fontSize--;
        return style;
    }

    private void DrawCareerCityMapLauncher()
    {
        // Sits directly beneath the settings button, sharing its right edge.
        var button = new Rect(1106f, 64f, 64f, 61f);
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen;
        var hovered = !blocked && button.Contains(Event.current.mousePosition);

        if (careerMapLauncherIconTexture == null)
            careerMapLauncherIconTexture =
                Resources.Load<Texture2D>("UI/CareerMapLauncherIcon");
        if (careerMapLauncherIconTexture != null)
        {
            careerMapLauncherIconTexture.filterMode = FilterMode.Point;
            careerMapLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
            GUI.color = hovered ? Color.white : new Color(.86f, .88f, .96f, .96f);
            GUI.DrawTexture(new Rect(button.x + 3f, button.y + 5f,
                    button.width - 6f, button.height - 10f),
                careerMapLauncherIconTexture, ScaleMode.ScaleToFit, true);
        }
        else
        {
            var iconStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            iconStyle.normal.textColor = hovered ? beatIce : beatLavender;
            GUI.Label(button, "MAP", iconStyle);
        }
        GUI.color = Color.white;

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !blocked;
        UseHandCursor(button);
        if (UiButton(button, new GUIContent("", SettingsText(
                "城市地图｜查看厂牌可以进入的区域。",
                "City map | View the districts your label can enter.")), GUIStyle.none))
        {
            cityMapOpen = true;
            cityMapMessage = ChapterOneStoryPolicy
                .ShouldShowChapterOneCompletionSurvey(
                    storyFlags.producerArrivalComplete)
                ? Loc("story.chapter_one.demo_complete")
                : internetStudioActive
                ? SettingsText("当前据点：互联网录音室",
                    "CURRENT BASE: INTERNET STUDIO")
                : SettingsText("当前据点：地下录音室",
                    "CURRENT BASE: UNDERGROUND STUDIO");
        }
        GUI.enabled = wasEnabled;
    }

    private void DrawCareerCityMap()
    {
        // The editor can import this large texture after the live demo object
        // has already survived a domain reload. Retry here so the map appears
        // immediately without requiring the player to restart Play Mode.
        if (careerCityMapTexture == null)
        {
            careerCityMapTexture = Resources.Load<Texture2D>("UI/CareerCityMap");
            if (careerCityMapTexture != null)
            {
                careerCityMapTexture.filterMode = FilterMode.Point;
                careerCityMapTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        GUI.enabled = true;
        GUI.color = new Color(.002f, .003f, .012f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var mapRect = new Rect(28f, 66f, 1124f, 632f);
        GUI.color = new Color(.22f, .76f, .95f, .22f);
        GUI.DrawTexture(new Rect(mapRect.x - 3f, mapRect.y - 3f,
            mapRect.width + 6f, mapRect.height + 6f), whiteTexture);
        GUI.color = Color.white;
        if (careerCityMapTexture != null)
            GUI.DrawTexture(mapRect, careerCityMapTexture,
                ScaleMode.ScaleToFit, true);
        else
        {
            GUI.color = new Color(.02f, .025f, .055f, 1f);
            GUI.DrawTexture(mapRect, whiteTexture);
        }

        var internetUnlocked = IsInternetDistrictUnlocked();
        if (careerCityLockMaskTexture == null ||
            careerCityLockMaskInternetUnlocked != internetUnlocked)
        {
            if (careerCityLockMaskTexture != null)
                Destroy(careerCityLockMaskTexture);
            careerCityLockMaskTexture = BuildCareerCityLockMask(internetUnlocked);
            careerCityLockMaskInternetUnlocked = internetUnlocked;
        }
        GUI.color = Color.white;
        GUI.DrawTexture(mapRect, careerCityLockMaskTexture,
            ScaleMode.StretchToFill, true);

        GUI.color = new Color(.006f, .006f, .016f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 64f), whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(28f, 61f, 1124f, 3f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 25,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = beatIce;
        GUI.Label(new Rect(38f, 10f, 570f, 44f),
            SettingsText("UNDERGO // 城市地图", "UNDERGO // CITY MAP"), title);

        var downtown = MapRelativeRect(mapRect, .08f, .05f, .36f, .42f);
        var internet = MapRelativeRect(mapRect, .55f, .04f, .36f, .43f);
        var studio = MapRelativeRect(mapRect, .08f, .52f, .40f, .39f);
        var industrial = MapRelativeRect(mapRect, .54f, .51f, .38f, .40f);

        DrawLockedMapDistrict(downtown,
            SettingsText("市中心", "DOWNTOWN"),
            SettingsText("未解锁 · 需要更多粉丝", "LOCKED · REQUIRES MORE FANS"));
        var internetUnavailableForThisBuild =
            ChapterOneStoryPolicy.FirstDemoEndsAfterChapterOne;
        if (internetUnavailableForThisBuild)
            DrawLockedMapDistrict(internet,
                Loc("story.chapter_one.map_unavailable"),
                Loc("story.chapter_one.demo_complete"));
        else if (internetUnlocked)
            DrawUnlockedInternetDistrict(internet);
        else
            DrawLockedMapDistrict(internet,
                SettingsText("互联网流量区", "INTERNET DISTRICT"),
                SettingsText(
                    "完成第一章后解锁",
                    "UNLOCKS AFTER CHAPTER ONE"));
        DrawLockedMapDistrict(industrial,
            SettingsText("工业区", "INDUSTRIAL ZONE"),
            SettingsText("未解锁 · 需要街头声望", "LOCKED · REQUIRES STREET CRED"));
        DrawUnlockedStudioDistrict(studio);

        // Keep the close control clear of the global settings button in the
        // upper-right corner; their hit areas must never overlap.
        var closeRect = new Rect(1048f, 12f, 48f, 40f);
        var closeStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18
        };
        if (UiButton(closeRect, "×", closeStyle))
            cityMapOpen = false;

        GUI.color = new Color(.004f, .005f, .016f, .93f);
        GUI.DrawTexture(new Rect(170f, 704f, 840f, 38f), whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(170f, 704f, 4f, 38f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(187f, 711f, 806f, 25f), cityMapMessage,
            beatHardwareSmallLabelStyle);
    }

    private static Rect MapRelativeRect(Rect mapRect, float x, float y,
        float width, float height)
    {
        return new Rect(mapRect.x + mapRect.width * x,
            mapRect.y + mapRect.height * y,
            mapRect.width * width, mapRect.height * height);
    }

    private static Texture2D BuildCareerCityLockMask(bool internetUnlocked)
    {
        const int width = 256;
        const int height = 144;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Career City Locked District Mask",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        var downtown = new[]
        {
            new Vector2(0f, .03f), new Vector2(.41f, .03f),
            new Vector2(.48f, .31f), new Vector2(.45f, .56f),
            new Vector2(.08f, .64f), new Vector2(0f, .56f)
        };
        var internet = new[]
        {
            new Vector2(.48f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, .56f), new Vector2(.91f, .61f),
            new Vector2(.54f, .52f), new Vector2(.45f, .31f)
        };
        var industrial = new[]
        {
            new Vector2(.53f, .49f), new Vector2(.91f, .48f),
            new Vector2(1f, .56f), new Vector2(1f, 1f),
            new Vector2(.48f, 1f), new Vector2(.44f, .69f)
        };

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            // Texture pixels start at the bottom, while map coordinates below
            // are authored from the visible top edge.
            var point = new Vector2(x / (float)(width - 1),
                1f - y / (float)(height - 1));
            var locked = PointInsideMapPolygon(point, downtown) ||
                         !internetUnlocked && PointInsideMapPolygon(point, internet) ||
                         PointInsideMapPolygon(point, industrial);
            pixels[y * width + x] = locked
                ? new Color32(1, 3, 12, 158)
                : new Color32(0, 0, 0, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static bool PointInsideMapPolygon(Vector2 point, Vector2[] polygon)
    {
        var inside = false;
        for (int current = 0, previous = polygon.Length - 1;
             current < polygon.Length; previous = current++)
        {
            var a = polygon[current];
            var b = polygon[previous];
            if ((a.y > point.y) == (b.y > point.y)) continue;
            var edgeX = (b.x - a.x) * (point.y - a.y) /
                        (b.y - a.y) + a.x;
            if (point.x < edgeX) inside = !inside;
        }
        return inside;
    }

    private void DrawLockedMapDistrict(Rect hotspot, string district,
        string requirement)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 92f,
            hotspot.yMax - 34f, 184f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? warning : beatLavender;
        GUI.Label(stateRect, SettingsText("未解锁", "LOCKED"), stateStyle);

        UseHandCursor(hotspot);
        if (UiButton(hotspot, GUIContent.none, GUIStyle.none))
            cityMapMessage = requirement;
    }

    private void DrawUnlockedStudioDistrict(Rect hotspot)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 110f,
            hotspot.yMax - 34f, 220f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? Color.white : beatIce;
        GUI.Label(stateRect,
            internetStudioActive
                ? SettingsText("已解锁 · 地下录音室", "UNLOCKED · UNDERGROUND STUDIO")
                : SettingsText("当前据点 · 已解锁", "CURRENT BASE · UNLOCKED"),
            stateStyle);

        UseHandCursor(hotspot);
        if (UiButton(hotspot, GUIContent.none, GUIStyle.none))
        {
            internetStudioActive = false;
            cityMapOpen = false;
            studioToast = SettingsText("已返回地下录音室",
                "RETURNED TO UNDERGROUND STUDIO");
            studioToastUntil = Time.unscaledTime + 2.4f;
        }
    }

    private bool IsInternetDistrictUnlocked()
    {
        return ChapterOneStoryPolicy.CanAccessInternetChapter(
            internetDistrictStoryUnlocked, false);
    }

#if UNITY_EDITOR
    private bool internetChallengeDebugAccessInitialized;
    private bool internetChallengeDebugInviteUnread = true;

    private void EnsureInternetChallengeDebugAccess()
    {
        if (internetChallengeDebugAccessInitialized || showingPrologue ||
            !InternetChallengeContactIsUnlocked()) return;
        internetChallengeDebugAccessInitialized = true;
        if (ViralChallengeCompleted())
        {
            internetChallengeDebugInviteUnread = false;
            return;
        }
        internetChallengeDebugInviteUnread = true;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
    }
#endif

    private bool InternetChallengeContactIsUnlocked()
    {
        // This contact belongs to chapter two. Editor-only challenge shortcuts
        // may still open the feature directly, but must not leak the task into
        // a chapter-one phone inbox.
        return ChapterOneStoryPolicy.CanAccessInternetChapter(
            internetChallengeContactUnlocked, false);
    }

    private bool InternetChallengeContactHasUnread()
    {
        if (!InternetChallengeContactIsUnlocked() || ViralChallengeCompleted())
            return false;
#if UNITY_EDITOR
        return internetChallengeContactUnread ||
               internetChallengeDebugInviteUnread;
#else
        return internetChallengeContactUnread;
#endif
    }

    private void MarkInternetChallengeContactRead()
    {
        internetChallengeContactUnread = false;
#if UNITY_EDITOR
        internetChallengeDebugInviteUnread = false;
#endif
    }

    private void DrawUnlockedInternetDistrict(Rect hotspot)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 116f,
            hotspot.yMax - 34f, 232f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? Color.white : acid;
        GUI.Label(stateRect,
            internetStudioActive
                ? SettingsText("当前据点 · 互联网录音室",
                    "CURRENT BASE · INTERNET STUDIO")
                : SettingsText("已解锁 · 点击进入", "UNLOCKED · ENTER"),
            stateStyle);

        UseHandCursor(hotspot);
        if (!UiButton(hotspot, GUIContent.none, GUIStyle.none)) return;
        internetStudioActive = true;
        cityMapOpen = false;
#if UNITY_EDITOR
        if (TryTriggerReturningClientOnChapterTwoClick())
        {
            studioToast = SettingsText(
                "第二章任务调试 · 已打开 @凌晨两点在线",
                "CHAPTER TWO DEBUG · OPENED @OnlineAt2AM");
            studioToastUntil = Time.unscaledTime + 3.2f;
            return;
        }
#endif
        if (!internetStudioIntroSeen)
            BeginInternetStudioIntro();
        studioToast = SettingsText(
            "互联网录音室已接入 · 点击 MIDI 键盘可以演奏",
            "INTERNET STUDIO ONLINE · CLICK THE MIDI KEYS TO PLAY");
        studioToastUntil = Time.unscaledTime + 3.2f;
    }

    private const int InternetStudioIntroLineCount = 15;

    private void BeginInternetStudioIntro()
    {
        internetStudioIntroActive = true;
        internetStudioIntroLineIndex = 0;
        internetStudioIntroLineStartedAt = Time.unscaledTime;
        internetStudioIntroLastVisibleCount = 0;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
    }

    private void DrawInternetStudioIntro()
    {
        var text = Loc($"story.internet_studio_intro.line.{internetStudioIntroLineIndex}");
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - internetStudioIntroLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 552f, 1064f, 164f);
        var systemLine = internetStudioIntroLineIndex == 7;
        var playerLine = InternetStudioIntroSpeakerIsPlayer(
            internetStudioIntroLineIndex);

        GUI.color = new Color(.002f, .002f, .010f, .34f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref internetStudioIntroLastVisibleCount,
                systemLine ? .92f : playerLine ? .78f : 1.02f,
                .021f, systemLine ? .52f : .76f);

        var speaker = systemLine
            ? Loc("story.internet_epilogue.speaker.system")
            : playerLine ? Loc("story.dialogue.me") : SettingsText("老板", "BOSS");
        GUI.color = systemLine ? acid : playerLine ? beatIce : beatRose;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 14f, 420f, 24f),
            speaker, smallStyle);

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = systemLine ? 21 : 19,
            fontStyle = systemLine ? FontStyle.Bold : FontStyle.Normal,
            alignment = systemLine ? TextAnchor.MiddleCenter :
                TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = systemLine ? acid : Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 43f,
                panel.width - 68f, 86f),
            text.Substring(0, visibleCount), dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            internetStudioIntroLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            internetStudioIntroLastVisibleCount = text.Length;
            return;
        }

        if (internetStudioIntroLineIndex >= InternetStudioIntroLineCount - 1)
        {
            internetStudioIntroActive = false;
            internetStudioIntroSeen = true;
            SaveCareerProgress();
            return;
        }

        internetStudioIntroLineIndex++;
        internetStudioIntroLineStartedAt = Time.unscaledTime;
        internetStudioIntroLastVisibleCount = 0;
    }

    private static bool InternetStudioIntroSpeakerIsPlayer(int line)
    {
        return line == 0 || line == 1 || line == 2 || line == 5 ||
               line == 9 || line == 11 || line == 13 || line == 14;
    }

    private void DrawStudioHudModule(Rect rect, Color accentColor)
    {
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.012f, .014f, .027f, .97f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .86f);
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, 3f,
            rect.height - 12f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 12f, rect.y + 6f,
            rect.width - 19f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawStudioIdentityGoal(Rect rect)
    {
        var signals = new Rect(rect.x + 239f, rect.y + 4f,
            rect.width - 249f, rect.height - 8f);
        GUI.color = new Color(.22f, .58f, .67f, .34f);
        GUI.DrawTexture(new Rect(signals.x - 6f, signals.y + 2f,
            1f, signals.height - 4f), whiteTexture);
        GUI.color = Color.white;

        DrawStudioCareerSignal(
            new Rect(signals.x, signals.y, signals.width, 25f),
            SettingsText("街头声望", "STREET REP"),
            streetReputation.ToString("000"),
            Mathf.InverseLerp(0f, 100f, streetReputation), beatRose);
        DrawStudioCareerSignal(
            new Rect(signals.x, signals.y + 27f, signals.width, 25f),
            SettingsText("互联网流量", "NET TRAFFIC"),
            FormatStudioHudCount(internetTraffic),
            Mathf.Clamp01(Mathf.Log10(internetTraffic + 1f) / 5f), beatIce);
    }

    private void DrawStudioCareerSignal(Rect rect, string label, string value,
        float progress, Color accentColor)
    {
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            fontSize = UsesEnglishContent() ? 9 : 11
        };
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleRight,
            clipping = TextClipping.Clip,
            fontSize = 14
        };
        labelStyle.normal.textColor = new Color(.62f, .68f, .76f);
        valueStyle.normal.textColor = accentColor;
        GUI.Label(new Rect(rect.x, rect.y, rect.width - 64f, 17f),
            label, labelStyle);
        GUI.Label(new Rect(rect.xMax - 66f, rect.y, 66f, 17f),
            value, valueStyle);
        DrawStudioCompactGoalBar(new Rect(rect.x, rect.y + 19f,
            rect.width, 3f), progress, accentColor);
    }

    private void DrawStudioFundsAndGoal(Rect rect)
    {
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce }
        };
        GUI.Label(new Rect(rect.x + 8f, rect.y + 3f, rect.width - 16f, 14f),
            SettingsText("厂牌资金", "LABEL FUNDS"), phoneNavStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 16f, rect.width - 16f, 25f),
            $"¥ {cash:N0}", valueStyle);
        var runwayStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11
        };
        runwayStyle.normal.textColor = daysLeft <= 2 ? warning : beatLavender;
        GUI.Label(new Rect(rect.x + 8f, rect.y + 42f,
                rect.width - 16f, 15f),
            SettingsText($"交租倒计时  {daysLeft} 天",
                $"RENT DUE  {daysLeft} DAYS"), runwayStyle);
        GUI.color = Color.white;
    }

    private void DrawStudioAudienceAndChart(Rect rect)
    {
        var fanStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 8f, rect.y + 3f,
            rect.width - 16f, 14f), SettingsText("粉丝", "FANS"), phoneNavStyle);
        DrawPinnedLabel(new Rect(rect.x + 8f, rect.y + 16f,
            rect.width - 16f, 23f), FormatStudioHudCount(fans), fanStyle, acid);
        var chartStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11
        };
        chartStyle.normal.textColor = undergroundChartRank > 0
            ? beatRose
            : new Color(.45f, .48f, .58f);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 42f,
                rect.width - 16f, 15f),
            undergroundChartRank > 0
                ? SettingsText($"地下榜  #{undergroundChartRank:00}",
                    $"UG CHART  #{undergroundChartRank:00}")
                : SettingsText("地下榜  --", "UG CHART  --"), chartStyle);
        GUI.color = Color.white;
    }

    private static string FormatStudioHudCount(int value)
    {
        if (value >= 1000000)
            return $"{value / 1000000f:0.0}M";
        if (value >= 1000)
            return $"{value / 1000f:0.0}K";
        return Mathf.Max(0, value).ToString("N0");
    }

    private void DrawStudioCompactGoalBar(Rect rect, float progress, Color accentColor)
    {
        GUI.color = new Color(.07f, .065f, .10f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y,
            rect.width * Mathf.Clamp01(progress), rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private string ObjectiveTitle(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            if (tier >= IncomeObjectiveTargets.Length)
                return SettingsText("资金链稳定", "CASHFLOW SECURED");
            return SettingsText($"累计发行收入 ¥{IncomeObjectiveTargets[tier]:N0}",
                $"EARN ¥{IncomeObjectiveTargets[tier]:N0} FROM RELEASES");
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length)
                return SettingsText("登顶地下榜", "TOP THE UNDERGROUND 50");
            var target = ChartObjectiveTargets[tier];
            return target == 50
                ? SettingsText("进入地下 TOP 50", "ENTER THE UNDERGROUND TOP 50")
                : SettingsText($"排行榜升至 #{target}", $"REACH CHART #{target}");
        }
        var qualityTier = labelObjectiveTiers[2];
        if (qualityTier >= QualityObjectiveTargets.Length)
            return SettingsText("完成代表作", "MAKE A CLASSIC");
        return SettingsText($"发行综合分 {QualityObjectiveTargets[qualityTier]}+ 的歌",
            $"RELEASE A {QualityObjectiveTargets[qualityTier]}+ TRACK");
    }

    private string ObjectiveProgressText(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            if (tier >= IncomeObjectiveTargets.Length) return "COMPLETE";
            return $"¥{Mathf.Min(cumulativeReleaseIncome, IncomeObjectiveTargets[tier]):N0} / " +
                   $"¥{IncomeObjectiveTargets[tier]:N0}";
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length) return "#01 / #01";
            return undergroundChartRank > 0
                ? $"#{undergroundChartRank:00}  →  #{ChartObjectiveTargets[tier]:00}"
                : SettingsText("当前：未上榜", "CURRENT: UNRANKED");
        }
        var qualityTier = labelObjectiveTiers[2];
        if (qualityTier >= QualityObjectiveTargets.Length) return "COMPLETE";
        return $"BEST {bestReleaseRating:000} / {QualityObjectiveTargets[qualityTier]:000}";
    }

    private float ObjectiveProgress01(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            return tier >= IncomeObjectiveTargets.Length ? 1f :
                Mathf.Clamp01(cumulativeReleaseIncome /
                              (float)IncomeObjectiveTargets[tier]);
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length) return 1f;
            if (undergroundChartRank <= 0) return Mathf.Clamp01(releaseCount / 2f) * .28f;
            var target = ChartObjectiveTargets[tier];
            if (target == 50) return 1f;
            return Mathf.Clamp01((51f - undergroundChartRank) / (51f - target));
        }
        var qualityTier = labelObjectiveTiers[2];
        return qualityTier >= QualityObjectiveTargets.Length ? 1f :
            Mathf.Clamp01(bestReleaseRating /
                          (float)QualityObjectiveTargets[qualityTier]);
    }

    private string ObjectiveRewardText(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            return tier >= IncomeObjectiveCashRewards.Length ? "CLEARED" :
                $"+¥{IncomeObjectiveCashRewards[tier]}";
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            return tier >= ChartObjectiveFanRewards.Length ? "CLEARED" :
                $"+{ChartObjectiveFanRewards[tier]} FANS";
        }
        var qualityTier = labelObjectiveTiers[2];
        return qualityTier >= QualityObjectiveCashRewards.Length ? "CLEARED" :
            $"+¥{QualityObjectiveCashRewards[qualityTier]}";
    }

    private string CurrentLabelTitle()
    {
        if (plays <= 0)
            return SettingsText("无名厂牌", "NO-NAME LABEL");
        if (fans < 25)
            return SettingsText("地下新声", "BASEMENT VOICE");
        if (fans < 100)
            return SettingsText("街区热议", "BLOCK BUZZ");
        if (fans < 500)
            return SettingsText("地下势力", "UNDERGROUND FORCE");
        if (fans < 2000)
            return SettingsText("独立帝国", "INDIE EMPIRE");
        return SettingsText("地下传奇", "UNDERGROUND LEGEND");
    }

    private int NextLabelTitleFanRequirement()
    {
        if (plays <= 0) return 0;
        if (fans < 25) return 25;
        if (fans < 100) return 100;
        if (fans < 500) return 500;
        if (fans < 2000) return 2000;
        return 0;
    }

    private void DrawStudioMixerPads()
    {
        // These are physical drum triggers on the studio console. They used
        // to include Melody and 808 slots (and the last key changed after Bass
        // unlocked), which made the same row unexpectedly stop sounding like
        // drums as the career progressed. Keep every key on Kick/Snare/Hi-Hat.
        var padMap = new[] { 0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2, 0 };
        for (var i = 0; i < studioPadSourceRects.Length; i++)
        {
            var track = padMap[i];
            var sourcePad = studioPadSourceRects[i];
            var pad = StudioSourceToGuiRect(sourcePad);
            var hovered = UseHandCursor(pad);
            var pressed = hovered && Input.GetMouseButton(0);
            var active = Time.unscaledTime < studioPadActiveUntil[i];

            // 直接重绘原图中的这颗按钮，保留每一颗各自的透视、磨损和边缘。
            if (recordingDeskTexture != null && (pressed || active))
                DrawPressedStudioControl(pad, sourcePad);
            GUI.color = Color.white;
            if (hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                PlayStudioPad(track, i);
                Event.current.Use();
            }
        }
    }

    private void DrawPressedStudioControl(Rect control, Rect sourceControl)
    {
        var uv = new Rect(
            sourceControl.x / recordingDeskTexture.width,
            1f - (sourceControl.y + sourceControl.height) / recordingDeskTexture.height,
            sourceControl.width / recordingDeskTexture.width,
            sourceControl.height / recordingDeskTexture.height);

        GUI.BeginGroup(control);
        GUI.color = new Color(.015f, .01f, .025f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, control.width, control.height), whiteTexture);

        // 向下移动原按钮本身，并利用 Group 裁切底边，形成沉入面板的感觉。
        GUI.color = new Color(.74f, .72f, .78f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, 2f, control.width, control.height),
            recordingDeskTexture, uv);
        GUI.color = new Color(.01f, .006f, .018f, .52f);
        GUI.DrawTexture(new Rect(1f, 0f, control.width - 2f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.EndGroup();
    }

    private Rect StudioSourceToGuiRect(Rect source)
    {
        if (recordingDeskTexture == null) return source;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(source.x * scale, top + source.y * scale, source.width * scale, source.height * scale);
    }

    private Rect StudioGuiToSourceRect(Rect gui)
    {
        if (recordingDeskTexture == null) return gui;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(gui.x / scale, (gui.y - top) / scale,
            gui.width / scale, gui.height / scale);
    }

    private bool DrawHubLauncher(Rect rect, int iconRow, string tooltip)
    {
        var hovered = GUI.enabled && UseHandCursor(rect);
        if (studioHomeRoomTexture != null && GUI.enabled)
            DrawStudioHomeHotspotGlow(rect,
                iconRow == 0 ? beatRose : beatIce, hovered,
                iconRow == 0 ? .25f : 1.35f, false);
        var pressed = hovered && Input.GetMouseButton(0);
        var drawRect = rect;
        if (pressed)
        {
            drawRect.y += 2f;
            drawRect.height -= 2f;
        }

        if (hubLauncherIcons != null)
        {
            // The second sheet column bakes a hard hover box around the icon;
            // launchers stay frameless, so only the idle frame is used.
            const int frame = 0;
            var rowY = iconRow == 0 ? .5f : 0f;
            GUI.color = GUI.enabled
                ? (pressed ? new Color(.82f, .82f, .88f) : Color.white)
                : new Color(.4f, .4f, .46f, .7f);
            GUI.DrawTextureWithTexCoords(drawRect, hubLauncherIcons,
                new Rect(frame * .5f, rowY, .5f, .5f));
            GUI.color = Color.white;
        }

        return UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool UseHandCursor(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return false;
        guiHandCursorRequested = true;
        return true;
    }

    private void BeginGuiCursorPass()
    {
        // IMGUI can run Layout, input and Repaint passes in one rendered
        // frame. Only Repaint owns the final hover decision; changing the
        // native cursor during every pass makes Steam alternate between the
        // system arrow and this texture several times per frame.
        if (Event.current.type == EventType.Repaint)
            guiHandCursorRequested = false;
    }

    private void FinishGuiCursorPass()
    {
        if (Event.current.type != EventType.Repaint) return;
        var useHand = guiHandCursorRequested && handCursorTexture != null;
        if (guiCursorAppliedStateKnown && guiHandCursorApplied == useHand)
            return;

        Cursor.SetCursor(useHand ? handCursorTexture : null,
            useHand ? new Vector2(4f, 1f) : Vector2.zero,
            CursorMode.Auto);
        guiHandCursorApplied = useHand;
        guiCursorAppliedStateKnown = true;
    }

    private static Texture2D BuildPixelHandCursor()
    {
        var cursor = new Texture2D(16, 16, TextureFormat.RGBA32, false)
        {
            name = "Studio Pixel Hand Cursor",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[16 * 16];
        var shape = new[]
        {
            "....XX..........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWXXXX......",
            "...XWWXWWX......",
            ".XXXWWWWWWXX....",
            "XWWWWWWWWWWX....",
            "XWWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "...XXXXXXXXX....",
            "................",
            "................"
        };
        for (var y = 0; y < shape.Length; y++)
        {
            for (var x = 0; x < shape[y].Length; x++)
            {
                var symbol = shape[y][x];
                pixels[(15 - y) * 16 + x] = symbol == 'X'
                    ? new Color32(20, 12, 28, 255)
                    : symbol == 'W' ? new Color32(245, 238, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        cursor.SetPixels32(pixels);
        cursor.Apply(false, false);
        return cursor;
    }

    private static Texture2D BuildStudioLampGlowTexture()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Studio Lamp Pixel Glow",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var center = (size - 1) * .5f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = (x - center) / center;
            var dy = (y - center) / center;
            var distance = Mathf.Sqrt(dx * dx + dy * dy);
            var alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
            alpha = Mathf.Round(alpha * 12f) / 12f;
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void PlayStudioPad(int track, int studioPadIndex = -1)
    {
        BuildPadPreviewClips();
        if (padPreviewClips != null && track >= 0 && track < padPreviewClips.Length &&
            padPreviewClips[track] != null)
            padSource.PlayOneShot(padPreviewClips[track], Mathf.Max(.8f, trackVolumes[track]));
        padFlashUntil[track] = Time.unscaledTime + .22f;
        if (studioPadIndex >= 0 && studioPadIndex < studioPadActiveUntil.Length)
            studioPadActiveUntil[studioPadIndex] = Time.unscaledTime + .22f;
        status = SettingsText(
            $"调音台试玩 // {trackNames[track]} · 不接任务也可以先乱按",
            $"MIXER FREE PLAY // {trackNames[track]} · TRY SOUNDS WITHOUT A JOB");
    }

    private void EnterBeatWorkspace(bool officialTask)
    {
        if (EmoRapBeatTaskActive) officialTask = false;
        var startsNewSong = stage == Stage.Brief;
        phoneOpen = false;
        freeSessionMode = !officialTask;
        if (startsNewSong)
            ResetLyricBuilderSession();
        tutorialRunActive =
            EnableTutorialFlow && officialTask && !firstSongTutorialComplete;
        if (tutorialRunActive)
        {
            tutorialBeatEdited = false;
            tutorialMelodyTabOpened = false;
            tutorialMelodyAdded = false;
            tutorialBeatPreviewed = false;
            tutorialLyricsGenerated = false;
            tutorialTakePreviewed = false;
            tutorialReleaseCommentsAcknowledged = false;
        }
        stage = Stage.Beat;
        ResetRhythmSession();
        ResetBeatBossReactionState();

        // A new song starts from an empty, silent machine. The selected task
        // may choose the kit/BPM, but it must not compose the player's pattern
        // or start playback for them. Returning from Beat to the studio keeps
        // the existing draft because this flag is reset only after release.
        EnsureFirstChapterMusicLibrary();
        if (beatWorkspaceNeedsFreshStart)
        {
            beatWorkspaceNeedsFreshStart = false;
            if (officialTask)
                beatIndex = ThemeBeatIndex();
            creativeMoodIndex = 0;
            ClearPatternAndMelody();
            ResetMelodyDnaState();
            RebuildBeat(playImmediately: false);
            beatPreviewHitCount = 0;
            melodyPadPreviewHitCount = 0;
            beatEvents.Clear();
            beatBossPocket = 0f;
            beatBossFeedback = BuildOpeningBeatGuidance();
            beatBossFeedbackChangedAt = Time.unscaledTime;
            status = SettingsText(
                "鼓机已清空 · 用 J / K / L 试听，准备好后录制",
                "EMPTY DRUM MACHINE · TRY J / K / L, THEN RECORD DRUMS");
            if (officialTask) SaveCareerProgress();
            return;
        }

        if (officialTask)
        {
            status = SettingsText("Beat 草稿已恢复 · 继续调整，或重新录制鼓点",
                "BEAT DRAFT RESTORED · KEEP EDITING OR RECORD NEW DRUMS");
        }
        else
        {
            RebuildBeat();
            status = SettingsText("FREE SESSION // 没有甲方，没有必须词，先做点声音",
                "FREE SESSION // NO CLIENT, NO REQUIRED WORDS · MAKE SOME NOISE");
        }
        if (officialTask) SaveCareerProgress();
    }

    private void DrawStudioInteractableOutlines(Rect microphone, Rect notebook)
    {
        if (studioInteractableOutlineTexture == null) return;

        var mouse = Event.current.mousePosition;
        var hovering = microphone.Contains(mouse) || notebook.Contains(mouse);
        var pulse = hovering ? .82f + Mathf.Sin(Time.unscaledTime * 7f) * .18f : .58f;
        GUI.color = new Color(1f, 1f, 1f, pulse);
        GUI.DrawTexture(new Rect(0, StudioBackgroundShiftY, 1180, 760),
            studioInteractableOutlineTexture, ScaleMode.ScaleToFit);
        GUI.color = Color.white;
    }

    private void DrawMicrophoneInspection()
    {
        DrawStudioDialogue(
            Loc("studio.microphone.dialogue.name"),
            Loc("studio.microphone.dialogue.text"),
            true);
    }

    private void DrawWorldHotspot(Rect rect, string title, string hint)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        const float cardWidth = 196f;
        const float cardHeight = 42f;
        var cardX = Mathf.Clamp(rect.center.x - cardWidth * .5f,
            8f, 1180f - cardWidth - 8f);
        var card = new Rect(cardX, Mathf.Max(8f,
                rect.y - cardHeight - 12f),
            cardWidth, cardHeight);

        // A compact hardware label reads as part of the studio. The old card
        // was left-aligned to the hotspot and used a solid white 4 px rail,
        // which made it look like a temporary debug tooltip.
        GUI.color = new Color(.045f, .010f, .070f, .72f);
        GUI.DrawTexture(new Rect(card.x + 3f, card.y + 4f,
            card.width, card.height), whiteTexture);
        GUI.color = new Color(.010f, .012f, .025f, .97f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .72f);
        DrawOutline(card, 1f);
        GUI.DrawTexture(new Rect(card.x + 5f, card.y + 3f,
            card.width - 10f, 2f), whiteTexture);

        // Pixel stem visually attaches the label to the hovered object.
        GUI.color = new Color(.010f, .012f, .025f, .97f);
        GUI.DrawTexture(new Rect(card.center.x - 4f, card.yMax,
            8f, 4f), whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .72f);
        GUI.DrawTexture(new Rect(card.center.x - 2f, card.yMax + 4f,
            4f, 2f), whiteTexture);

        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        titleStyle.normal.textColor = beatIce;
        var titleRect = new Rect(card.x + 12f, card.y + 6f,
            card.width - 24f, 17f);
        var titleContent = new GUIContent(title ?? "");
        while (titleStyle.fontSize > 10 &&
               titleStyle.CalcSize(titleContent).x > titleRect.width)
            titleStyle.fontSize--;

        var hintStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        hintStyle.normal.textColor = new Color(.66f, .65f, .74f);
        GUI.color = Color.white;
        GUI.Label(titleRect, title, titleStyle);
        GUI.Label(new Rect(card.x + 12f, card.y + 23f,
            card.width - 24f, 14f), hint, hintStyle);
        GUI.color = Color.white;
    }

    private void DrawStudioNotebook()
    {
        DrawStudioDialogue(
            Loc("studio.notebook.dialogue.name"),
            Loc("studio.notebook.dialogue.text"),
            false);
    }

    private void DrawStudioDialogue(string objectName, string text, bool microphoneDialogue)
    {
        const float charactersPerSecond = 18f;
        var elapsed = Mathf.Max(0f, Time.unscaledTime - studioDialogueStartedAt);
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(elapsed * charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58, 566, 1064, 150);
        // IMGUI runs Layout before Repaint. Only consume newly revealed
        // characters while the panel is actually being drawn, otherwise the
        // Layout pass can swallow the electronic typing voice.
        if (Event.current.type == EventType.Repaint)
            UpdateStudioDialogueBlip(text, visibleCount);

        GUI.color = new Color(.01f, .008f, .018f, .98f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 4, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 4, panel.height), whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4, panel.y, 4, panel.height), whiteTexture);

        GUI.color = new Color(.72f, .70f, .80f);
        GUI.Label(new Rect(panel.x + 28, panel.y + 14, 250, 24), objectName,
            FitSingleLineStyle(smallStyle, objectName, 250f));
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34, panel.y + 42, panel.width - 72, 88),
            "＊ " + text.Substring(0, visibleCount), bodyStyle);

        if (complete)
        {
            var blink = Mathf.FloorToInt(Time.unscaledTime * 3f) % 2 == 0;
            if (blink)
                GUI.Label(new Rect(panel.xMax - 48, panel.yMax - 38, 22, 24),
                    "▼", ContinueArrowStyle());
        }

        GUI.color = Color.white;
        if (UiButton(panel, GUIContent.none, GUIStyle.none))
        {
            if (!complete)
            {
                studioDialogueStartedAt = Time.unscaledTime - text.Length / charactersPerSecond;
                studioDialogueLastVisibleCount = text.Length;
            }
            else if (microphoneDialogue)
            {
                microphoneInspectOpen = false;
            }
            else
            {
                notebookOpen = false;
            }
        }
    }

    private void BeginFirstStudioBossGreeting()
    {
        firstStudioBossGreetingActive = true;
        firstStudioBossGreetingOpensJobPopup = false;
        firstStudioBossGreetingStartedAt = Time.unscaledTime;
        firstStudioBossGreetingLastVisibleCount = 0;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
    }

    private void DrawFirstStudioBossGreeting()
    {
        var text = Loc("studio.first_entry.boss.text");
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - firstStudioBossGreetingStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 552f, 1064f, 164f);

        GUI.color = new Color(.002f, .002f, .010f, .34f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref firstStudioBossGreetingLastVisibleCount,
                1.02f, .021f, .76f);

        GUI.color = beatRose;
        var bossName = Loc("contact.boss.name");
        GUI.Label(new Rect(panel.x + 28f, panel.y + 14f, 420f, 24f),
            bossName, FitSingleLineStyle(smallStyle, bossName, 420f));

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = true
        };
        dialogueStyle.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 48f,
                panel.width - 68f, 78f),
            text.Substring(0, visibleCount), dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            firstStudioBossGreetingStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            firstStudioBossGreetingLastVisibleCount = text.Length;
            return;
        }

        CompleteFirstStudioBossGreeting();
    }

    private void CompleteFirstStudioBossGreeting()
    {
        if (!firstStudioBossGreetingActive) return;
        firstStudioBossGreetingActive = false;
        if (firstStudioBossGreetingOpensJobPopup)
            ShowPhoneMessagePopup(0);
        firstStudioBossGreetingOpensJobPopup = false;
    }

    private const int InternetEpilogueLineCount = 19;

    private void BeginInternetEpilogue()
    {
        internetEpiloguePending = false;
        internetEpilogueActive = true;
        internetEpilogueLineIndex = 0;
        internetEpilogueLineStartedAt = Time.unscaledTime;
        internetEpilogueLastVisibleCount = 0;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
    }

    private void DrawInternetEpilogueEvent()
    {
        var key = $"story.internet_epilogue.line.{internetEpilogueLineIndex}";
        var text = Loc(key);
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - internetEpilogueLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 552f, 1064f, 164f);

        GUI.color = new Color(.002f, .002f, .010f, .36f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref internetEpilogueLastVisibleCount,
                InternetEpilogueSpeakerIsPlayer(internetEpilogueLineIndex)
                    ? .78f : 1.02f,
                .021f, .76f);

        var systemLine = internetEpilogueLineIndex == 14 ||
                         internetEpilogueLineIndex == 18;
        var strangerLine = internetEpilogueLineIndex == 15;
        var playerLine = InternetEpilogueSpeakerIsPlayer(
            internetEpilogueLineIndex);
        var speaker = systemLine
            ? Loc("story.internet_epilogue.speaker.system")
            : strangerLine
                ? Loc("story.internet_epilogue.speaker.unknown")
                : playerLine
                    ? Loc("story.dialogue.me")
                    : SettingsText("老板", "BOSS");
        GUI.color = systemLine ? acid : strangerLine ? beatIce :
            playerLine ? beatIce : beatRose;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 14f, 420f, 24f),
            speaker, smallStyle);

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = systemLine ? 22 : 19,
            fontStyle = systemLine ? FontStyle.Bold : FontStyle.Normal,
            alignment = systemLine ? TextAnchor.MiddleCenter :
                TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = systemLine ? acid : Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 43f,
                panel.width - 68f, 86f),
            text.Substring(0, visibleCount), dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            internetEpilogueLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            internetEpilogueLastVisibleCount = text.Length;
            return;
        }

        if (internetEpilogueLineIndex >= InternetEpilogueLineCount - 1)
        {
            CompleteInternetEpilogue();
            return;
        }

        internetEpilogueLineIndex++;
        internetEpilogueLineStartedAt = Time.unscaledTime;
        internetEpilogueLastVisibleCount = 0;
        if (internetEpilogueLineIndex == 14 &&
            phoneNotificationSource != null && phoneNotificationClip != null)
        {
            phoneNotificationSource.pitch = 1f;
            phoneNotificationSource.PlayOneShot(phoneNotificationClip, .95f);
        }
    }

    private static bool InternetEpilogueSpeakerIsPlayer(int line)
    {
        return line == 0 || line == 2 || line == 4 || line == 6 ||
               line == 8 || line == 10 || line == 12 || line == 16;
    }

    private void CompleteInternetEpilogue()
    {
        internetEpilogueActive = false;
        internetEpiloguePending = false;
        internetDistrictStoryUnlocked = true;
        SetChapterTwoStudioMelodyInstrumentsUnlocked(true);
        UnlockChordMode();
        if (careerCityLockMaskTexture != null)
        {
            Destroy(careerCityLockMaskTexture);
            careerCityLockMaskTexture = null;
        }
        careerCityLockMaskInternetUnlocked = true;
        internetChallengeContactUnlocked = true;
        var challengePending = !ViralChallengeCompleted();
        internetChallengeContactUnread = challengePending;
        if (challengePending)
        {
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
            ShowPhoneMessagePopup(InternetChallengeContactIndex);
        }
        cityMapOpen = true;
        cityMapMessage = Loc("story.internet_epilogue.map_unlocked");
        surveyFeedbackPromptOpen = true;
        status = Loc("story.internet_epilogue.complete");
        SaveCareerProgress();
    }

    private void SetChapterTwoStudioMelodyInstrumentsUnlocked(bool unlocked)
    {
        melodyInstrumentUnlocked[TinyBellMelodyInstrument] = unlocked;
        melodyInstrumentUnlocked[CutestBellMelodyInstrument] = unlocked;
    }

    private void BeginFeyaArrival()
    {
        feyaArrivalActive = true;
        feyaArrivalPhase = 0;
        feyaArrivalDialogueIndex = 0;
        feyaArrivalChoice = -1;
        feyaArrivalPauseUntil = 0f;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        ResetFeyaArrivalLine();
    }

    private void DrawFeyaArrivalEvent()
    {
        GUI.color = new Color(.006f, .004f, .012f, .30f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;

        if (feyaArrivalPhase == 0)
        {
            DrawFeyaNextDayPrelude();
            return;
        }

        DrawFeyaHalfBodyPortrait();
        DrawFeyaArrivalDialogue();
    }

    private void DrawFeyaNextDayPrelude()
    {
        var text = Loc("story.feya.arrival.next_day");
        const float charactersPerSecond = 8f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - feyaArrivalLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 566f, 1064f, 150f);
        DrawFeyaDialogueFrame(panel);
        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref feyaArrivalLastVisibleCount, .70f, .018f, .62f);

        var preludeStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 25,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = new Color(.86f, .83f, .91f);
        GUI.Label(new Rect(panel.x + 56f, panel.y + 28f,
            panel.width - 112f, panel.height - 56f),
            text.Substring(0, visibleCount), preludeStyle);
        DrawFeyaContinueMarker(panel, complete);
        GUI.color = Color.white;

        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            feyaArrivalLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            feyaArrivalLastVisibleCount = text.Length;
            return;
        }

        feyaArrivalPhase = 1;
        ResetFeyaArrivalLine();
        PlayReleaseSfx(releaseRevealClip, .88f, .52f);
    }

    private void DrawFeyaHalfBodyPortrait()
    {
        const float portraitWidth = 240f;
        const float portraitHeight = 360f;
        var portrait = new Rect(72f, 206f,
            portraitWidth, portraitHeight);

        if (feyaHalfBodyTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(portrait, feyaHalfBodyTexture,
                ScaleMode.StretchToFill, true);
        }
        else
        {
            GUI.color = new Color(.08f, .04f, .11f);
            GUI.DrawTexture(portrait, whiteTexture);
            GUI.color = beatRose;
            GUI.Label(portrait, Loc("contact.feya.name"), titleStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawFeyaArrivalDialogue()
    {
        if (feyaArrivalDialogueIndex ==
            ChapterOnePresentationPolicy.FeyaImplicationLine &&
            feyaArrivalPauseUntil > 0f)
        {
            if (Time.unscaledTime < feyaArrivalPauseUntil)
            {
                DrawFeyaDialogueLine(false);
                return;
            }
            feyaArrivalPauseUntil = 0f;
            feyaArrivalDialogueIndex = 3;
            ResetFeyaArrivalLine();
        }

        DrawFeyaDialogueLine(true);
    }

    private void DrawFeyaDialogueLine(bool interactive)
    {
        var response = feyaArrivalDialogueIndex >=
                       ChapterOnePresentationPolicy.FeyaResponseLine;
        var text = response
            ? Loc($"story.feya.arrival.response.{feyaArrivalChoice}")
            : Loc($"story.feya.arrival.line.{feyaArrivalDialogueIndex}");
        var playerLine = !response &&
                         ChapterOnePresentationPolicy.FeyaLineIsPlayer(
                             feyaArrivalDialogueIndex);
        const float charactersPerSecond = 18f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - feyaArrivalLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var choosing = feyaArrivalDialogueIndex ==
                       ChapterOnePresentationPolicy.FeyaChoiceLine && complete &&
                       feyaArrivalChoice < 0;
        var panel = choosing
            ? new Rect(58f, 536f, 1064f, 180f)
            : new Rect(58f, 566f, 1064f, 150f);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref feyaArrivalLastVisibleCount,
                playerLine ? .78f : 1.02f, .022f, .82f);

        GUI.color = playerLine ? beatIce : beatRose;
        var speakerName = playerLine
            ? Loc("story.dialogue.me") : Loc("contact.feya.name");
        GUI.Label(new Rect(panel.x + 28f, panel.y + 14f, 300f, 24f),
            speakerName, FitSingleLineStyle(smallStyle, speakerName, 300f));
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 43f,
                panel.width - 68f, choosing ? 48f : 70f),
            text.Substring(0, visibleCount), bodyStyle);

        if (choosing)
        {
            DrawFeyaArrivalChoices(panel);
            return;
        }

        var paused = feyaArrivalDialogueIndex ==
                     ChapterOnePresentationPolicy.FeyaImplicationLine &&
                     feyaArrivalPauseUntil > Time.unscaledTime;
        DrawFeyaContinueMarker(panel, complete && !paused);
        if (!interactive || paused ||
            !UiButton(panel, GUIContent.none, GUIStyle.none)) return;

        if (!complete)
        {
            feyaArrivalLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            feyaArrivalLastVisibleCount = text.Length;
            return;
        }

        if (response)
        {
            CompleteFeyaArrival();
            return;
        }
        if (feyaArrivalDialogueIndex ==
            ChapterOnePresentationPolicy.FeyaImplicationLine)
        {
            // Hold on the implication for a beat. No explanatory caption is
            // added; the next spoken line simply arrives after the pause.
            feyaArrivalPauseUntil = Time.unscaledTime +
                ChapterOnePresentationPolicy.FeyaImplicationPauseSeconds;
            return;
        }
        if (feyaArrivalDialogueIndex <
            ChapterOnePresentationPolicy.FeyaChoiceLine)
        {
            feyaArrivalDialogueIndex++;
            ResetFeyaArrivalLine();
        }
    }

    private void DrawFeyaArrivalChoices(Rect panel)
    {
        const float gap = 12f;
        var buttonWidth = (panel.width - 60f - gap) * .5f;
        var first = new Rect(panel.x + 30f, panel.y + 105f,
            buttonWidth, 50f);
        var second = new Rect(first.xMax + gap, first.y,
            buttonWidth, first.height);
        if (UiButton(first, Loc("story.feya.arrival.choice.0"),
                buttonStyle))
            SelectFeyaArrivalChoice(0);
        if (UiButton(second, Loc("story.feya.arrival.choice.1"),
                buttonStyle))
            SelectFeyaArrivalChoice(1);
    }

    private void SelectFeyaArrivalChoice(int choice)
    {
        if (feyaArrivalChoice >= 0) return;
        PlayDialogueChoiceConfirm();
        feyaArrivalChoice = choice;
        if (choice == 0)
            ending.reunion++;
        else
            ending.future++;
        feyaArrivalDialogueIndex =
            ChapterOnePresentationPolicy.FeyaResponseLine;
        ResetFeyaArrivalLine();
    }

    private void CompleteFeyaArrival()
    {
        feyaArrivalActive = false;
        feyaArrivalPending = false;
        storyFlags.producerArrivalComplete = true;
        internetEpiloguePending = ChapterOneStoryPolicy
            .ShouldStartInternetEpilogue(true,
                internetDistrictStoryUnlocked);
        if (ChapterOneStoryPolicy.ShouldShowChapterOneCompletionSurvey(true))
        {
            // A previous development save may already contain chapter-two
            // unlocks. Keep the save readable, but close every route into that
            // content before presenting the first-demo ending.
            internetEpilogueActive = false;
            internetStudioActive = false;
            internetDistrictStoryUnlocked = false;
            internetChallengeContactUnlocked = false;
            internetChallengeContactUnread = false;
            surveyFeedbackPromptPending = false;
            surveyFeedbackPromptOpen = true;
        }
        briefIndex = ChapterOneStoryPolicy.AuthoredBriefCount - 1;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        status = ChapterOneStoryPolicy
            .ShouldShowChapterOneCompletionSurvey(true)
            ? Loc("story.chapter_one.demo_complete")
            : Loc("story.feya.arrival.complete");
        SaveCareerProgress();
    }

    private void ResetFeyaArrivalLine()
    {
        feyaArrivalLineStartedAt = Time.unscaledTime;
        feyaArrivalLastVisibleCount = 0;
    }

    private void DrawFeyaDialogueFrame(Rect panel)
    {
        GUI.color = new Color(.008f, .006f, .014f, .98f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.88f, .86f, .92f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4f),
            whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 4f,
            panel.width, 4f), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 4f, panel.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4f, panel.y, 4f,
            panel.height), whiteTexture);
        GUI.color = Color.white;
    }

    private GUIStyle dialogueContinueArrowStyle;

    // The legacy label skin ships a solid background texture, which renders
    // as a box behind the continue arrow. The arrow must float directly on
    // the dialogue panel with no box of its own.
    private GUIStyle ContinueArrowStyle()
    {
        if (dialogueContinueArrowStyle == null)
        {
            dialogueContinueArrowStyle = new GUIStyle(subtitleStyle);
            dialogueContinueArrowStyle.normal.background = null;
            dialogueContinueArrowStyle.hover.background = null;
            dialogueContinueArrowStyle.active.background = null;
            dialogueContinueArrowStyle.focused.background = null;
            dialogueContinueArrowStyle.onNormal.background = null;
            dialogueContinueArrowStyle.onHover.background = null;
            dialogueContinueArrowStyle.onActive.background = null;
            dialogueContinueArrowStyle.onFocused.background = null;
        }
        return dialogueContinueArrowStyle;
    }

    private void DrawFeyaContinueMarker(Rect panel, bool visible)
    {
        if (!visible || Mathf.FloorToInt(Time.unscaledTime * 3f) % 2 != 0)
            return;
        GUI.color = beatRose;
        GUI.Label(new Rect(panel.xMax - 48f, panel.yMax - 38f,
            22f, 24f), "▼", ContinueArrowStyle());
        GUI.color = Color.white;
    }

    private void UpdateStudioDialogueBlip(string text, int visibleCount)
    {
        UpdatePixelDialogueBlip(text, visibleCount,
            ref studioDialogueLastVisibleCount, .84f, .024f, .88f);
    }

    private void UpdatePixelDialogueBlip(string text, int visibleCount,
        ref int lastVisibleCount, float basePitch = .90f,
        float pitchStep = .025f, float volume = .42f)
    {
        if (visibleCount <= lastVisibleCount)
        {
            lastVisibleCount = visibleCount;
            return;
        }

        var character = '\0';
        for (var i = lastVisibleCount; i < visibleCount && i < text.Length; i++)
        {
            if (char.IsLetterOrDigit(text[i]))
                character = text[i];
        }
        lastVisibleCount = visibleCount;

        if (character == '\0') return;
        EnsurePixelDialogueAudio();
        if (dialogueSource == null || dialogueBlipClip == null) return;

        // 轻微的确定性音高变化，让它像像素角色说话，但不会随机尖叫。
        dialogueSource.enabled = true;
        dialogueSource.mute = false;
        dialogueSource.spatialBlend = 0f;
        dialogueSource.pitch = basePitch + character % 7 * pitchStep;
        dialogueSource.PlayOneShot(dialogueBlipClip, volume);
    }

    private void EnsurePixelDialogueAudio()
    {
        if (dialogueSource == null)
        {
            const string voiceObjectName = "Studio Dialogue Pixel Voice";
            var voiceTransform = transform.Find(voiceObjectName);
            if (voiceTransform == null)
            {
                var voiceObject = new GameObject(voiceObjectName);
                voiceObject.transform.SetParent(transform, false);
                voiceTransform = voiceObject.transform;
            }
            dialogueSource = voiceTransform.GetComponent<AudioSource>();
            if (dialogueSource == null)
                dialogueSource = voiceTransform.gameObject.
                    AddComponent<AudioSource>();
        }

        dialogueSource.enabled = true;
        dialogueSource.playOnAwake = false;
        dialogueSource.loop = false;
        dialogueSource.mute = false;
        // Keep character speech clearly above the studio bed while each scene
        // still controls its own PlayOneShot volume and pitch.
        dialogueSource.volume = .66f;
        dialogueSource.spatialBlend = 0f;
        dialogueSource.priority = 0;
        dialogueSource.ignoreListenerPause = true;
        if (dialogueBlipClip == null)
            dialogueBlipClip = BuildDialogueBlipClip();
    }

    private static AudioClip BuildDialogueBlipClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .045f);
        var samples = new float[sampleCount];
        const float frequency = 610f;
        var held = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            if (i % 3 == 0)
            {
                var phase = i * frequency / sampleRate;
                var square = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = square * .55f + triangle * .45f;
            }

            var progress = i / (float)sampleCount;
            var attack = Mathf.Clamp01(progress / .08f);
            var decay = Mathf.Pow(1f - progress, 2.4f);
            samples[i] = held * attack * decay * .28f;
        }

        var clip = AudioClip.Create("Studio Dialogue Pixel Blip",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildPhoneNotificationClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .24f);
        var samples = new float[sampleCount];
        var held = 0f;
        var filtered = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            float localTime;
            float frequency;
            if (time < .078f)
            {
                localTime = time;
                frequency = 520f;
            }
            else if (time >= .108f && time < .196f)
            {
                localTime = time - .108f;
                frequency = 660f;
            }
            else
            {
                samples[i] = 0f;
                continue;
            }

            if (i % 2 == 0)
            {
                var phase = localTime * frequency;
                var sine = Mathf.Sin(phase * Mathf.PI * 2f);
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = sine * .72f + triangle * .28f;
            }
            var duration = frequency < 600f ? .078f : .088f;
            var attack = Mathf.Clamp01(localTime / .014f);
            var decay = Mathf.Pow(Mathf.Clamp01(1f - localTime / duration), 1.65f);
            filtered += (held - filtered) * .16f;
            samples[i] = filtered * attack * decay * .23f;
        }

        var clip = AudioClip.Create("Phone Message Pixel Chime",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildReleaseSfxClip(int kind)
    {
        const int sampleRate = 22050;
        var duration = kind == 1 ? .44f : kind == 2 ? .42f : .16f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            var progress = i / (float)sampleCount;
            var envelope = Mathf.Clamp01(time / .012f) *
                           Mathf.Pow(1f - progress, kind == 1 ? 1.25f : 2.1f);
            float signal;
            if (kind == 0)
            {
                var phase = time * 760f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? .7f : -.7f;
            }
            else if (kind == 1)
            {
                var sweep = Mathf.Lerp(190f, 720f, Mathf.SmoothStep(0f, 1f, progress));
                signal = Mathf.Sin(time * sweep * Mathf.PI * 2f) * .68f +
                         Mathf.Sin(time * sweep * 2f * Mathf.PI * 2f) * .22f;
            }
            else if (kind == 2)
            {
                // Three short metallic strikes: closer to coins landing in a
                // tray than a melodic reward jingle.
                var hit = Mathf.Min(2, Mathf.FloorToInt(time / .13f));
                var local = time - hit * .13f;
                var baseFrequency = 1510f + hit * 185f;
                envelope = local < 0f ? 0f :
                    Mathf.Clamp01(local / .004f) * Mathf.Exp(-local * 25f);
                signal = Mathf.Sin(local * baseFrequency * Mathf.PI * 2f) * .62f +
                         Mathf.Sin(local * baseFrequency * 1.73f * Mathf.PI * 2f) * .26f +
                         Mathf.Sin(local * baseFrequency * 2.41f * Mathf.PI * 2f) * .12f;
            }
            else
            {
                var phase = time * 520f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) * .82f;
            }
            samples[i] = signal * envelope * .34f;
        }

        var clip = AudioClip.Create($"Release UI SFX {kind}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildDissDamageCalculationClip(bool confirm)
    {
        const int sampleRate = 22050;
        var duration = confirm ? .46f : .24f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        var filtered = 0f;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            float signal;
            float envelope;
            if (!confirm)
            {
                // Four dry calculator pulses read as an active tally rather
                // than another menu click. Pitch is raised by the caller as
                // each scoring category is revealed.
                const float pulseSpacing = .055f;
                var pulse = Mathf.Min(3, Mathf.FloorToInt(time / pulseSpacing));
                var local = time - pulse * pulseSpacing;
                var frequency = 520f + pulse * 105f;
                envelope = Mathf.Clamp01(local / .003f) *
                           Mathf.Exp(-local * 38f);
                var square = Mathf.Sin(local * frequency * Mathf.PI * 2f) >= 0f
                    ? 1f : -1f;
                var sine = Mathf.Sin(local * frequency * 2f * Mathf.PI * 2f);
                signal = square * .58f + sine * .42f;
            }
            else
            {
                // A short low impact followed by an ascending digital lock
                // gives the final damage number a clear audible full stop.
                var progress = Mathf.Clamp01(time / duration);
                var sweep = Mathf.Lerp(220f, 880f,
                    Mathf.SmoothStep(0f, 1f, progress));
                var lowImpact = Mathf.Sin(time * 92f * Mathf.PI * 2f) *
                                Mathf.Exp(-time * 13f);
                var digital = Mathf.Sin(time * sweep * Mathf.PI * 2f) * .58f +
                              Mathf.Sin(time * sweep * 1.5f * Mathf.PI * 2f) * .22f;
                envelope = Mathf.Clamp01(time / .008f) *
                           Mathf.Pow(1f - progress, 1.45f);
                signal = lowImpact * .65f + digital;
            }

            filtered += (signal - filtered) * (confirm ? .24f : .38f);
            samples[index] = Mathf.Clamp(filtered * envelope *
                (confirm ? .36f : .25f), -.72f, .72f);
        }

        var clip = AudioClip.Create(confirm
                ? "Diss Damage Confirm"
                : "Diss Damage Calculator",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayDissSettlementSfx(AudioClip clip, float pitch,
        float volume, bool replaceCurrent = false)
    {
        if (dissSettlementSfxSource == null || clip == null)
            return;
        dissSettlementSfxSource.enabled = true;
        dissSettlementSfxSource.spatialBlend = 0f;
        dissSettlementSfxSource.ignoreListenerPause = true;
        if (replaceCurrent)
            dissSettlementSfxSource.Stop();
        dissSettlementSfxSource.pitch = pitch;
        dissSettlementSfxSource.PlayOneShot(clip, volume);
    }

    private static AudioClip BuildDissArrowSfxClip(int kind)
    {
        const int sampleRate = 22050;
        var duration = kind == 0 ? .24f : kind == 1 ? .13f : .38f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        var filteredNoise = 0f;

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var progress = index / (float)sampleCount;
            var noiseSeed = Mathf.Sin((index + kind * 971) * 12.9898f) *
                            43758.5453f;
            var noise = (noiseSeed - Mathf.Floor(noiseSeed)) * 2f - 1f;
            filteredNoise += (noise - filteredNoise) *
                             (kind == 0 ? .18f : .42f);
            float signal;
            float envelope;

            if (kind == 0)
            {
                // A tight string snap leads into a filtered rush, so twelve
                // small arrows read as a volley rather than twelve menu taps.
                var stringSnap = Mathf.Sin(time * 1480f * Mathf.PI * 2f) *
                                 Mathf.Exp(-time * 35f);
                var air = filteredNoise * Mathf.Sin(progress * Mathf.PI) * .72f;
                var whistleFrequency = Mathf.Lerp(980f, 420f, progress);
                var whistle = Mathf.Sin(time * whistleFrequency *
                                        Mathf.PI * 2f) *
                              Mathf.Sin(progress * Mathf.PI);
                signal = stringSnap * .72f + air + whistle * .24f;
                envelope = Mathf.Clamp01(time / .002f) *
                           Mathf.Pow(1f - progress, .72f);
            }
            else if (kind == 1)
            {
                var body = Mathf.Sin(time * 190f * Mathf.PI * 2f) *
                           Mathf.Exp(-time * 24f);
                var crack = Mathf.Sin(time * 1650f * Mathf.PI * 2f) *
                            Mathf.Exp(-time * 62f);
                signal = filteredNoise * .58f + body * .72f + crack * .46f;
                envelope = Mathf.Clamp01(time / .0015f) *
                           Mathf.Exp(-time * 28f);
            }
            else
            {
                var frequency = Mathf.Lerp(108f, 58f, progress);
                var thump = Mathf.Sin(time * frequency * Mathf.PI * 2f) *
                            Mathf.Exp(-time * 8f);
                var metal = Mathf.Sin(time * 510f * Mathf.PI * 2f) *
                            Mathf.Exp(-time * 15f);
                signal = thump * .82f + filteredNoise * .36f + metal * .24f;
                envelope = Mathf.Clamp01(time / .004f) *
                           Mathf.Pow(1f - progress, .55f);
            }

            var outputGain = kind == 2 ? .62f : kind == 1 ? .56f : .46f;
            samples[index] = Mathf.Clamp(signal * envelope * outputGain,
                -.94f, .94f);
        }

        var name = kind == 0 ? "Diss Arrow Launch" :
            kind == 1 ? "Diss Arrow Impact" : "Diss Arrow Final Impact";
        var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayDissArrowSfx(AudioClip clip, float pitch, float volume,
        bool replaceCurrent = false, float stereoPan = 0f)
    {
        if (dissArrowSfxSource == null || clip == null)
            return;
        dissArrowSfxSource.enabled = true;
        dissArrowSfxSource.spatialBlend = 0f;
        dissArrowSfxSource.ignoreListenerPause = true;
        if (replaceCurrent)
            dissArrowSfxSource.Stop();
        dissArrowSfxSource.panStereo = Mathf.Clamp(stereoPan, -1f, 1f);
        dissArrowSfxSource.pitch = pitch;
        dissArrowSfxSource.PlayOneShot(clip, volume);
    }

    private void DrawBrief()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(Loc("studio.brief.countdown"), subtitleStyle);
        GUILayout.FlexibleSpace();
        var old = GUI.color;
        GUI.color = labelHealth < 30 ? warning : acid;
        GUILayout.Label(LocFormat("studio.brief.health", labelHealth), subtitleStyle);
        GUI.color = old;
        GUILayout.EndHorizontal();
        GUILayout.Space(18);
        GUILayout.BeginVertical(sceneCardStyle, GUILayout.Height(310));
        GUILayout.Label(LocFormat("studio.brief.welcome", DisplayPlayerId()), titleStyle);
        GUILayout.Label(!completedTasks[0]
                ? Loc("studio.brief.first")
                : Loc("studio.brief.later"),
            bodyStyle);
        GUILayout.Space(14);
        GUILayout.Label(Loc("studio.brief.phone"), subtitleStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(LocFormat("studio.brief.camera", 8 - daysLeft), smallStyle);
        GUILayout.EndVertical();
        GUILayout.Space(22);
        GUILayout.Label(Loc("studio.brief.tip"), smallStyle);
    }

    private void DrawPhone()
    {
        if (storeOpen || notebookOpen || microphoneInspectOpen) return;
        var shake = taskUnread && !phoneOpen ? Mathf.Sin(Time.unscaledTime * 38f) * 5f : 0f;
        var launcher = studioHomeRoomTexture != null
            ? new Rect(18f + shake, 120f, 72f, 76f)
            : new Rect(1072f + shake, ChapterOneHubLauncherY, 84f, 92f);
        if (!phoneOpen && DrawHubLauncher(launcher, 0,
                taskUnread
                    ? Loc("phone.launcher.unread")
                    : Loc("phone.launcher.open")))
        {
            phoneOpen = true;
            phoneMessagePopupActive = false;
            taskUnread = false;
            phoneNotificationSoundActive = false;
            if (phoneNotificationSource != null)
                phoneNotificationSource.Stop();
            status = Loc("phone.status.open");
        }

        if (taskUnread && !phoneOpen)
        {
            GUI.color = warning;
            var badge = new Rect(launcher.center.x + 11f, launcher.y + 4f, 21, 21);
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(badge.x, badge.y - 1f, badge.width, badge.height), "1", tagStyle);
        }

        if (!phoneOpen)
            DrawPhoneMessagePopup(launcher);
        if (!phoneOpen) return;

        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var producerMessagePending = careerEventPending &&
                                     careerEventIndex == ProducerInviteEventIndex;
        var showingDesktop = phoneAppPage == 0;
        // Every app lives inside the same physical phone. Previously opening an
        // app swapped to a wide 640 x 620 panel, which made it feel like a web
        // page had replaced the handset.
        var phone = new Rect(395, 24, 390, 710);
        var currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 &&
            !phone.Contains(currentEvent.mousePosition))
        {
            phoneOpen = false;
            status = Loc("phone.status.closed");
            currentEvent.Use();
            return;
        }

        DrawPhoneFrame(phone);
        var phoneClock = CurrentPhoneClock();

        if (showingDesktop)
        {
            var screen = new Rect(phone.x + 19, phone.y + 36, phone.width - 38, phone.height - 78);
            if (phoneHomeScreenTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(screen, phoneHomeScreenTexture, ScaleMode.ScaleAndCrop);
            }
            DrawPhoneDesktopHotspots(screen);
            GUI.color = new Color(.01f, .008f, .018f, .78f);
            GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 30), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(screen.x + 12, screen.y + 2, 180, 26),
                phoneClock + "　● Wi-Fi", phoneStatusStyle);
        }
        else
        {
            var appScreen = new Rect(phone.x + 19f, phone.y + 36f,
                phone.width - 38f, phone.height - 78f);
            GUI.color = new Color(.01f, .008f, .016f);
            GUI.DrawTexture(appScreen, whiteTexture);
            GUI.color = new Color(.075f, .042f, .105f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y, appScreen.width, 58f), whiteTexture);
            GUI.color = new Color(.25f, .12f, .34f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, appScreen.width, 3f), whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, 48f, 3f), whiteTexture);
            var phoneHeaderGlyph = new Rect(appScreen.x + 14f,
                appScreen.y + 18f, 14f, 14f);
            if (phoneAppPage == 6 || phoneAppPage == 7)
            {
                GUI.color = beatLavender;
                GUI.Label(new Rect(phoneHeaderGlyph.x - 4f, phoneHeaderGlyph.y - 6f,
                    24f, 26f), "<", subtitleStyle);
                GUI.color = Color.white;
                var headerBack = new Rect(phoneHeaderGlyph.x - 7f,
                    phoneHeaderGlyph.y - 9f, 34f, 34f);
                if (headerBack.Contains(Event.current.mousePosition))
                    UseHandCursor(headerBack);
                if (UiButton(headerBack, GUIContent.none, GUIStyle.none))
                {
                    phoneAppPage = 3;
                    phoneScroll = Vector2.zero;
                }
            }
            else
                DrawPhoneHeaderGlyph(phoneHeaderGlyph);
            GUI.color = Color.white;
            GUI.Label(new Rect(appScreen.x + 38f, appScreen.y + 15f,
                appScreen.width - 124f, 28f), PhoneHeaderTitle(), phoneHeaderStyle);
            GUI.Label(new Rect(appScreen.xMax - 72f, appScreen.y + 15f, 58f, 28f),
                phoneClock, phoneNavStyle);
        }
        if (showingDesktop)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 21, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        // Freestyle is delivered by @B1MENT RADIO as a normal contact
        // conversation. Other legacy career events still use the standalone
        // event page until their senders are migrated as well.
        if (careerEventPending && !producerMessagePending &&
            careerEventIndex != 0 && !dissProgramDossierPending &&
            !oddOneDossierPending)
        {
            DrawCareerEventPhone(phone);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        switch (phoneAppPage)
        {
            case 1: DrawPhoneContacts(phone); break;
            // Task offers now live in one-to-one chats. Page 2 only remains
            // as a hot-reload compatibility route to the contacts screen.
            case 2: DrawPhoneContacts(phone); break;
            case 3: DrawSoundrein(phone); break;
            case 4: DrawPhoneContactChat(phone); break;
            case 5: DrawPhoneArchive(phone); break;
            case 6: DrawPhoneTop50(phone); break;
            case 7: DrawSoundreinPlayerProfile(phone); break;
            case 8: DrawOddOneApp(phone); break;
            default: DrawPhoneHome(phone); break;
        }
        DrawPhoneDock(phone);
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
        GUI.color = Color.white;
    }

    private string CurrentPhoneClock()
    {
        var now = DateTime.Now;
        if (now.Hour == cachedPhoneClockHour &&
            now.Minute == cachedPhoneClockMinute)
            return cachedPhoneClock;
        cachedPhoneClockHour = now.Hour;
        cachedPhoneClockMinute = now.Minute;
        cachedPhoneClock = $"{now.Hour:00}:{now.Minute:00}";
        return cachedPhoneClock;
    }

    private void ShowPhoneMessagePopup(int contact)
    {
        phoneMessagePopupContact = contact;
        phoneMessagePopupStartedAt = Time.unscaledTime;
        phoneMessagePopupUntil = Time.unscaledTime + 7.5f;
        phoneMessagePopupActive = true;
    }

    private static Rect PhoneMessagePopupRect(Rect launcher, float visible)
    {
        const float width = 330f;
        const float height = 112f;
        const float gap = 20f;
        const float travel = 44f;
        var leftRail = launcher.center.x < 590f;
        var settledX = leftRail
            ? launcher.xMax + gap
            : launcher.x - width - gap;
        var revealOffset = (1f - Mathf.Clamp01(visible)) * travel *
                           (leftRail ? -1f : 1f);
        return new Rect(settledX + revealOffset, launcher.y + 70f,
            width, height);
    }

    private void DrawPhoneMessagePopup(Rect launcher)
    {
        if (!phoneMessagePopupActive || phoneMessagePopupContact < 0)
            return;
        if (!IsPhoneContactUnlocked(phoneMessagePopupContact))
        {
            phoneMessagePopupActive = false;
            phoneMessagePopupContact = -1;
            return;
        }
        if (Time.unscaledTime >= phoneMessagePopupUntil)
        {
            phoneMessagePopupActive = false;
            return;
        }

        var elapsed = Time.unscaledTime - phoneMessagePopupStartedAt;
        var remaining = phoneMessagePopupUntil - Time.unscaledTime;
        var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .28f));
        var hide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / .28f));
        var visible = Mathf.Min(reveal, hide);
        var popup = PhoneMessagePopupRect(launcher, visible);
        var hovered = popup.Contains(Event.current.mousePosition);

        // Make the notification feel wired into the wall phone instead of
        // floating independently over the room.
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 5.5f) * .18f;
        var cableColor = new Color(beatIce.r, beatIce.g, beatIce.b,
            pulse * visible);
        var popupOnRight = popup.center.x > launcher.center.x;
        var cableX = popupOnRight ? launcher.xMax - 17f : launcher.x + 14f;
        var popupEdgeX = popupOnRight ? popup.x : popup.xMax - 3f;
        var horizontalX = Mathf.Min(cableX, popupEdgeX);
        var horizontalWidth = Mathf.Abs(popupEdgeX - cableX) + 3f;
        var cableTop = launcher.y + 50f;
        var cableBottom = popup.y + 44f;
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .12f * visible);
        GUI.DrawTexture(new Rect(horizontalX, popup.y + 40f,
            horizontalWidth, 10f), whiteTexture);
        GUI.DrawTexture(new Rect(cableX - 3f, cableTop - 3f,
            10f, Mathf.Max(3f, cableBottom - cableTop + 7f)), whiteTexture);
        GUI.color = cableColor;
        GUI.DrawTexture(new Rect(horizontalX, popup.y + 43f,
            horizontalWidth, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(cableX, cableTop,
            3f, Mathf.Max(3f, cableBottom - cableTop)), whiteTexture);
        GUI.DrawTexture(new Rect(popupOnRight ? cableX - 16f : cableX,
            launcher.y + 48f, 19f, 3f), whiteTexture);

        GUI.color = new Color(.004f, .004f, .010f, .62f * visible);
        GUI.DrawTexture(new Rect(popup.x + 7f, popup.y + 8f,
            popup.width, popup.height), whiteTexture);
        GUI.color = new Color(.10f, .085f, .125f, visible);
        GUI.DrawTexture(popup, whiteTexture);
        GUI.color = new Color(.018f, .017f, .027f, visible);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            popup.width - 8f, popup.height - 8f), whiteTexture);
        GUI.color = new Color(.28f, .25f, .31f, visible);
        GUI.DrawTexture(new Rect(popup.x + 8f, popup.y + 8f,
            popup.width - 16f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.x + 8f, popup.yMax - 9f,
            popup.width - 16f, 1f), whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            (hovered ? 1f : .76f) * visible);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            popup.width - 8f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            3f, popup.height - 8f), whiteTexture);
        for (var screw = 0; screw < 4; screw++)
        {
            var sx = screw % 2 == 0 ? popup.x + 10f : popup.xMax - 14f;
            var sy = screw < 2 ? popup.y + 10f : popup.yMax - 14f;
            GUI.color = new Color(.40f, .37f, .44f, visible);
            GUI.DrawTexture(new Rect(sx, sy, 4f, 4f), whiteTexture);
        }

        var portraitFrame = new Rect(popup.x + 14f, popup.y + 16f, 76f, 80f);
        GUI.color = new Color(.28f, .11f, .34f, visible);
        GUI.DrawTexture(portraitFrame, whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, visible);
        DrawContactAvatar(new Rect(portraitFrame.x + 5f, portraitFrame.y + 5f,
            portraitFrame.width - 10f, portraitFrame.height - 10f),
            phoneMessagePopupContact, true);

        var copyX = popup.x + 104f;
        var copyWidth = popup.width - 118f;
        var popupTagStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        var popupNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        var popupBodyStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, visible);
        GUI.Label(new Rect(copyX, popup.y + 12f, copyWidth - 47f, 18f),
            phoneMessagePopupContact == LivehouseContactIndex
                ? SettingsText("新消息", "NEW MESSAGE")
            : phoneMessagePopupContact == EmoBoyContactIndex
                ? SettingsText(emoBoyRequest.beatCompleted ? "新消息" : "新联系人",
                    emoBoyRequest.beatCompleted ? "NEW MESSAGE" : "NEW CONTACT")
                : phoneMessagePopupContact == RadioContactIndex &&
                  novaRadioStory.unread
                    ? SettingsText("NOVA 私聊", "NOVA DM")
                : phoneMessagePopupContact == ProducerContactIndex
                ? producerFeatStoryComplete
                    ? SettingsText("FEAT 反馈", "FEAT FEEDBACK")
                    : SettingsText("新合作消息", "NEW COLLAB MESSAGE")
                : phoneMessagePopupContact == InternetChallengeContactIndex
                    ? Loc("contact.challenge.popup_tag")
                : phoneMessagePopupContact == UnknownContactIndex
                    ? Loc(storyFlags.producerArrivalComplete
                        ? "contact.feya.popup_tag"
                        : "contact.unknown.popup_tag")
                : phoneMessagePopupContact == DissContactIndex
                    ? SettingsText("新入口解锁", "NEW ENTRANCE UNLOCKED")
                : phoneMessagePopupContact == ListenerContactIndex
                    ? emoBoyRequest.unlocked && emoBoyRequest.unread
                        ? SettingsText("老客户的新消息", "RETURNING CLIENT MESSAGE")
                        : SettingsText("来自听众的新消息", "NEW LISTENER MESSAGE")
                : phoneMessagePopupContact == 0 && dreamReviewUnread &&
                  DreamReviewExists()
                    ? SettingsText("DREAM 反馈", "DREAM REVIEW")
                : Loc(phoneMessagePopupContact == 0
                ? "phone.contact.new_message"
                : "phone.contact.new"), popupTagStyle);
        GUI.color = new Color(1f, 1f, 1f, visible);
        GUI.Label(new Rect(copyX, popup.y + 31f, copyWidth, 27f),
            PublisherName(phoneMessagePopupContact), popupNameStyle);
        GUI.color = new Color(.88f, .85f, .91f, visible);
        GUI.Label(new Rect(copyX, popup.y + 60f, copyWidth - 10f, 22f),
            phoneMessagePopupContact == LivehouseContactIndex
                ? SettingsText("今晚有个小舞台。", "There's a small stage tonight.")
            : phoneMessagePopupContact == EmoBoyContactIndex
                ? EmoBoyMessagePreview()
                : phoneMessagePopupContact == RadioContactIndex &&
                  novaRadioStory.unread
                    ? NovaRadioPreview()
                : phoneMessagePopupContact == ProducerContactIndex
                ? producerFeatStoryComplete
                    ? SettingsText("成品听完了。聊聊？",
                        "HEARD THE MASTER. TALK?")
                    : SettingsText("给你发了个 Beat。聊聊？",
                        "SENT YOU A BEAT. TALK?")
                : phoneMessagePopupContact == InternetChallengeContactIndex
                    ? Loc("contact.challenge.preview")
                : phoneMessagePopupContact == UnknownContactIndex
                    ? AnonymousIncomingMessage()
                : phoneMessagePopupContact == DissContactIndex
                    ? SettingsText("地下 DISS 战入口已开启。",
                        "UNDERGROUND DISS ENTRANCE IS NOW OPEN.")
                : phoneMessagePopupContact == ListenerContactIndex
                    ? emoBoyRequest.unlocked && emoBoyRequest.unread
                        ? EmoBoyMessagePreview()
                        : HeartbreakReviewExists()
                        ? SettingsText("歌听完了。聊聊？",
                            "HEARD THE SONG. TALK?")
                        : SettingsText("你们接受点歌吗？",
                            "YOU GUYS TAKE REQUESTS?")
                : phoneMessagePopupContact == 0
                ? firstReleasePhoneReviewUnread && FirstReleasePhoneReviewExists()
                    ? SettingsText("第一首歌听完了。聊聊？",
                        "HEARD THE FIRST TRACK. LET'S TALK.")
                    : dreamReviewUnread && DreamReviewExists()
                    ? SettingsText("听了。聊聊？", "LISTENED. TALK?")
                    : DreamMessagePending()
                    ? SettingsText("居然真有人听。聊聊？",
                        "PEOPLE ARE ACTUALLY LISTENING. LET'S TALK.")
                    : Loc("contact.boss.last")
                : phoneMessagePopupContact == 1
                    ? DjMikeBeatReviewExists()
                        ? SettingsText("Beat 听完了。聊聊？",
                            "HEARD THE BEAT. TALK?")
                        : SettingsText("刚听了你们的新歌。聊聊？",
                            "HEARD YOUR NEW TRACK. TALK?")
                    : Loc("phone.contact.popup.job"),
            popupBodyStyle);

        var newBadge = new Rect(popup.xMax - 57f, popup.y + 11f, 41f, 22f);
        GUI.color = new Color(acid.r, acid.g, acid.b, visible);
        GUI.DrawTexture(newBadge, whiteTexture);
        GUI.color = new Color(.035f, .040f, .020f, visible);
        GUI.Label(newBadge, "NEW", tagStyle);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, visible);
        GUI.Label(new Rect(popup.xMax - 34f, popup.yMax - 39f, 22f, 28f),
            ">", popupNameStyle);
        GUI.color = Color.white;

        if (hovered)
            UseHandCursor(popup);
        if (!UiButton(popup, GUIContent.none, GUIStyle.none))
            return;

        phoneMessagePopupActive = false;
        phoneOpen = true;
        phoneAppPage = 4;
        selectedPublisher = phoneMessagePopupContact;
        // A notification always represents the newest exchange. Contacts can
        // now retain several conversations, so opening at y=0 would strand the
        // incoming message below the viewport and make the chat look empty.
        SetPhoneConversationInitialScroll(phoneMessagePopupContact, true);
        taskUnread = false;
        contactsUnread = false;
        if (phoneMessagePopupContact == EmoBoyContactIndex)
            emoBoyRequest.unread = false;
        if (phoneMessagePopupContact == RadioContactIndex)
        {
            novaRadioStory.unread = false;
            freestyleContactUnread = false;
        }
        if (phoneMessagePopupContact == 1)
            djMikeContactNew = false;
        if (phoneMessagePopupContact == 0)
        {
            firstReleasePhoneReviewUnread = false;
            dreamReviewUnread = false;
        }
        if (phoneMessagePopupContact == UnknownContactIndex)
            anonymousContactUnread = false;
        if (phoneMessagePopupContact == ListenerContactIndex)
        {
            listenerContactNew = false;
            if (emoBoyRequest.unlocked) emoBoyRequest.unread = false;
        }
        if (phoneMessagePopupContact == ProducerContactIndex)
            producerContactUnread = false;
        if (phoneMessagePopupContact == DissContactIndex)
            dissContactNew = false;
        if (phoneMessagePopupContact == LivehouseContactIndex)
            ReadLivehouseInvite();
        if (phoneMessagePopupContact == InternetChallengeContactIndex)
            MarkInternetChallengeContactRead();
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        phoneNotificationSoundActive = false;
        if (phoneNotificationSource != null)
            phoneNotificationSource.Stop();
        status = Loc("phone.status.open");
    }

    private void DrawPhoneFrame(Rect phone)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(phone.x - 8f, phone.y + 6f,
            phone.width + 16f, phone.height + 8f), whiteTexture);

        GUI.color = new Color(.035f, .036f, .046f);
        GUI.DrawTexture(phone, whiteTexture);
        GUI.color = new Color(.22f, .22f, .25f);
        GUI.DrawTexture(new Rect(phone.x + 4f, phone.y + 4f,
            phone.width - 8f, phone.height - 8f), whiteTexture);
        GUI.color = new Color(.055f, .052f, .065f);
        GUI.DrawTexture(new Rect(phone.x + 7f, phone.y + 7f,
            phone.width - 14f, phone.height - 14f), whiteTexture);
        GUI.color = new Color(.012f, .011f, .017f);
        GUI.DrawTexture(new Rect(phone.x + 12f, phone.y + 12f,
            phone.width - 24f, phone.height - 24f), whiteTexture);

        GUI.color = new Color(.34f, .33f, .37f);
        GUI.DrawTexture(new Rect(phone.x + 5f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);
        GUI.color = new Color(.018f, .017f, .024f);
        GUI.DrawTexture(new Rect(phone.xMax - 7f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);

        GUI.color = new Color(.13f, .13f, .16f);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 112f, 4f, 34f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 157f, 4f, 58f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.xMax - 1f, phone.y + 135f, 4f, 62f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawPhoneDesktopHotspots(Rect screen)
    {
        var contacts = new Rect(
            screen.x + screen.width * .018f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var soundrein = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var oddOne = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .345f,
            screen.width * .225f,
            screen.height * .175f);
        var jobs = new Rect(
            screen.x + screen.width * .745f,
            screen.y + screen.height * .345f,
            screen.width * .235f,
            screen.height * .175f);
        var archive = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .545f,
            screen.width * .225f,
            screen.height * .175f);

        DrawContactsAppIcon(contacts);
        DrawDesktopAppHover(contacts);
        DrawDesktopAppHover(soundrein);
        DrawDesktopAppHover(oddOne);
        DrawDesktopAppHover(jobs);
        DrawDesktopAppHover(archive);
        DrawDesktopAppLabel(contacts, SettingsText("通讯录", "CONTACTS"));
        DrawDesktopAppLabel(soundrein, "SOUNDREIN");
        DrawDesktopAppLabel(oddOne, "ODD//ONE");
        DrawDesktopAppLabel(jobs, SettingsText("任务消息", "BRIEFS"));
        DrawDesktopAppLabel(archive, SettingsText("作品档案", "ARCHIVE"));
        if (UiButton(contacts,
                new GUIContent("", Loc("phone.desktop.contacts.tooltip")), GUIStyle.none))
        {
            contactsUnread = false;
            phoneAppPage = 1;
            selectedPublisher = -1;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.contacts.status");
        }
        if (UiButton(soundrein,
                new GUIContent("", Loc("phone.desktop.soundrein.tooltip")), GUIStyle.none))
        {
            phoneAppPage = 3;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.soundrein.status");
        }
        if (UiButton(oddOne,
                new GUIContent("", SettingsText(
                    "打开 ODD ONE 地下 DISS 预测",
                    "OPEN ODD ONE UNDERGROUND DISS PREDICTIONS")),
                GUIStyle.none))
        {
            TryOpenOddOneApp();
        }
        if (UiButton(jobs,
                new GUIContent("", Loc("phone.desktop.jobs.tooltip")),
                GUIStyle.none))
        {
            selectedPublisher = -1;
            contactsUnread = false;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            status = SettingsText(
                "每个任务会由对应联系人单独发来。",
                "EACH JOB ARRIVES AS ITS OWN CONTACT CONVERSATION.");
        }
        if (UiButton(archive,
                new GUIContent("", Loc("phone.desktop.archive.tooltip")),
                GUIStyle.none))
        {
            phoneAppPage = 5;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.archive.status");
        }
    }

    private void OpenFreestyleRadioContact()
    {
        var openAtBottom = PhoneContactShouldOpenAtBottom(
            RadioContactIndex,
            PhoneContactHasNewMessage(RadioContactIndex));
        if (novaRadioStory.unlocked)
        {
            MarkNovaRadioRead();
            freestyleContactUnread = false;
            selectedPublisher = RadioContactIndex;
            phoneAppPage = 4;
            SetPhoneConversationInitialScroll(RadioContactIndex,
                openAtBottom);
            taskUnread = AnyPhoneMessageUnread();
            contactsUnread = taskUnread;
            status = SettingsText("已打开 NOVA 对话",
                "NOVA CONVERSATION OPENED");
            return;
        }
        if (!FreestyleContactWasTriggered() &&
            !FreestyleStoryPrerequisitesComplete())
        {
            ClearPrematureFreestyleInvite();
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }
        careerEventIndex = 0;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        if (careerEventSeen != null && careerEventSeen.Length > 0)
            careerEventSeen[0] = true;
        freestyleContactUnread = false;
        selectedPublisher = RadioContactIndex;
        phoneAppPage = 4;
        SetPhoneConversationInitialScroll(RadioContactIndex,
            openAtBottom);
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        status = Loc("career.event.freestyle.opened");
    }

    private void DrawContactsAppIcon(Rect contacts)
    {
        if (contactsAppIcon == null) return;

        var shake = contactsUnread
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 31f) * 2.5f)
            : 0f;
        var shakingIcon = new Rect(
            contacts.x - 1f + shake,
            contacts.y - 5f,
            contacts.width + 2f,
            contacts.height * .92f);
        GUI.color = Color.white;
        GUI.DrawTexture(shakingIcon, contactsAppIcon, ScaleMode.ScaleToFit);

        if (!contactsUnread) return;
        GUI.color = warning;
        GUI.DrawTexture(new Rect(contacts.xMax - 17f, contacts.y + 3f, 15f, 15f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contacts.xMax - 17f, contacts.y + 1f, 15f, 17f), "1", tagStyle);
    }

    private void DrawDesktopAppHover(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        UseHandCursor(rect);
    }

    private void DrawDesktopAppLabel(Rect rect, string label)
    {
        // phoneNavStyle inherits the general body padding, which leaves almost
        // no usable line height inside these compact desktop captions.
        var labelRect = new Rect(rect.x - 4f, rect.yMax - 28f,
            rect.width + 8f, 28f);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        // A full opaque caption plate looked like a stray black rectangle on
        // the wallpaper. A one-pixel shadow keeps the label legible without
        // covering the desktop artwork.
        GUI.color = new Color(.035f, .018f, .055f, .92f);
        GUI.Label(new Rect(labelRect.x + 1f, labelRect.y + 1f,
            labelRect.width, labelRect.height), label, labelStyle);
        GUI.color = Color.white;
        GUI.Label(labelRect, label, labelStyle);
    }

    private string PhoneHeaderTitle()
    {
        switch (phoneAppPage)
        {
            case 1: return Loc("phone.app.contacts");
            case 2: return Loc("phone.app.contacts");
            case 3: return SettingsText("SOUNDREIN // 论坛",
                "SOUNDREIN // BBS");
            case 4: return SettingsText("消息 // 对话", "MESSAGES // CHAT");
            case 5: return SettingsText("作品档案 // 已完成", "ARCHIVE // COMPLETED");
            case 6: return "SOUNDREIN // TOP 50";
            case 7: return "RAPPER PROFILE";
            case 8: return "ODD ONE // LIVE";
            default: return "UNDERGO // PHONE";
        }
    }

    private string PublisherName(int publisher)
    {
        if (publisher == LivehouseContactIndex)
            return SettingsText("地下演出", "LIVEHOUSE");
        if (publisher == PillSellerContactIndex) return "？？？";
        if (publisher == EmoBoyContactIndex) return Loc("contact.listener.name");
        if (publisher == ProducerContactIndex) return Loc("contact.producer.name");
        if (publisher == RadioContactIndex)
            return novaRadioStory.unlocked ? "NOVA" : Loc("contact.radio.name");
        if (publisher == DissContactIndex) return Loc("contact.diss.name");
        if (publisher == InternetChallengeContactIndex)
            return Loc("contact.challenge.name");
        if (publisher == UnknownContactIndex)
            return Loc(storyFlags.producerArrivalComplete
                ? "contact.feya.name"
                : "contact.unknown.name");
        return Loc(publisherNames[Mathf.Clamp(publisher, 0, publisherNames.Length - 1)]);
    }

    private string PublisherRole(int publisher)
    {
        if (publisher == LivehouseContactIndex)
            return SettingsText("Livehouse 邀请", "LIVEHOUSE INVITE");
        if (publisher == PillSellerContactIndex)
            return SettingsText("未知联系人", "unknown contact");
        if (publisher == RadioContactIndex && novaRadioStory.unlocked)
            return SettingsText("前 RAPPER / 电台主持人",
                "former rapper / radio host");
        if (publisher == EmoBoyContactIndex ||
            publisher == ListenerContactIndex && emoBoyRequest.unlocked)
            return SettingsText("老客户 / Emo Rap", "returning client / emo rap");
        if (publisher == InternetChallengeContactIndex)
            return Loc("contact.challenge.role");
        if (publisher == UnknownContactIndex)
            return Loc(storyFlags.producerArrivalComplete
                ? "contact.feya.role"
                : "contact.unknown.role");
        return Loc(publisherRoles[Mathf.Clamp(publisher, 0, publisherRoles.Length - 1)]);
    }

    private string PublisherDescription(int publisher)
    {
        if (publisher == LivehouseContactIndex)
            return SettingsText("今晚有个小舞台。", "There's a small stage tonight.");
        if (publisher == RadioContactIndex && novaRadioStory.unlocked)
            return NovaRadioPreview();
        if (publisher == EmoBoyContactIndex ||
            publisher == ListenerContactIndex && emoBoyRequest.unlocked)
            return EmoBoyMessagePreview();
        if (publisher == InternetChallengeContactIndex)
            return Loc("contact.challenge.description");
        if (publisher == UnknownContactIndex)
            return Loc(storyFlags.producerArrivalComplete
                ? "contact.feya.description"
                : "contact.unknown.description");
        return Loc(publisherDescriptions[Mathf.Clamp(publisher, 0,
            publisherDescriptions.Length - 1)]);
    }

    private void DrawPhoneHeaderGlyph(Rect rect)
    {
        GUI.color = new Color(.02f, .015f, .028f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.25f, .13f, .34f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.05f, .035f, .07f);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 3f, 2f, rect.height - 6f), whiteTexture);
        GUI.color = Color.white;
    }

    private Rect DrawPhoneInsetPanel(Rect rect, Color fill, bool hovered, bool pressed)
    {
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1f : 0f), rect.width, rect.height);
        GUI.color = new Color(.005f, .004f, .008f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 3f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered ? new Color(.25f, .13f, .32f) : new Color(.14f, .09f, .19f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = new Color(.025f, .020f, .034f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, drawn.height - 4f), whiteTexture);
        GUI.color = hovered
            ? new Color(fill.r + .025f, fill.g + .018f, fill.b + .032f, fill.a)
            : fill;
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = new Color(.30f, .16f, .36f, hovered ? .75f : .40f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        return drawn;
    }

    private bool DrawPhoneActionButton(Rect rect, string label, bool emphasized = false)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var fill = interactive
            ? emphasized ? new Color(.13f, .075f, .18f) : new Color(.075f, .050f, .105f)
            : new Color(.035f, .032f, .043f);
        var drawn = DrawPhoneInsetPanel(rect, fill, hovered, pressed);

        GUI.color = interactive
            ? emphasized ? acid : new Color(.58f, .34f, .70f)
            : new Color(.22f, .21f, .25f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = interactive ? Color.white : new Color(.40f, .39f, .44f);
        GUI.Label(new Rect(drawn.x + 8f, drawn.y + 5f, drawn.width - 16f, drawn.height - 10f),
            label, phoneButtonLabelStyle);
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawPhoneHome(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            LocFormat("phone.home.signal", CurrentPhoneClock(), fans),
            smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 130, contentWidth, 34),
            LocFormat("phone.home.greeting", DisplayPlayerId()), subtitleStyle);

        var appGap = 8f;
        var appWidth = (contentWidth - appGap * 3f) / 4f;
        DrawPhoneAppIcon(new Rect(contentX, phone.y + 184, appWidth, 112),
            "☎", Loc("phone.app.contacts"), () =>
            {
                contactsUnread = false;
                phoneAppPage = 1;
            });
        DrawPhoneAppIcon(new Rect(contentX + appWidth + appGap, phone.y + 184, appWidth, 112),
            "▤", SettingsText("任务消息", "BRIEFS"), () =>
            {
                selectedPublisher = -1;
                contactsUnread = false;
                phoneAppPage = 1;
            });
        DrawPhoneAppIcon(new Rect(contentX + (appWidth + appGap) * 2f, phone.y + 184, appWidth, 112),
            "♪", "SOUNDREIN", () => phoneAppPage = 3);
        DrawPhoneAppIcon(new Rect(contentX + (appWidth + appGap) * 3f, phone.y + 184, appWidth, 112),
            "//", "ODD ONE", TryOpenOddOneApp);

        GUI.color = new Color(.12f, .08f, .18f);
        GUI.DrawTexture(new Rect(contentX, phone.y + 305, contentWidth, 84), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(contentX, phone.y + 305, 5, 84), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 20, phone.y + 314, contentWidth - 40, 25),
            Loc("phone.feed.title"), subtitleStyle);
        var unlockedJobs = AvailableJobCount();
        GUI.Label(new Rect(contentX + 20, phone.y + 344, contentWidth - 40, 38),
            LocFormat("phone.feed.summary", unlockedJobs), smallStyle);
    }

    private void DrawPhoneAppIcon(Rect rect, string glyph, string label, Action action)
    {
        GUI.color = new Color(.16f, .10f, .25f);
        GUI.DrawTexture(rect, whiteTexture);
        if (rect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(.74f, 1f, .08f, .12f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = new Color(.58f, .34f, .72f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 4), whiteTexture);
        GUI.color = acid;
        GUI.Label(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, 46), glyph, titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14, rect.y + 72, rect.width - 28, 26), label, subtitleStyle);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
        {
            phoneScroll = Vector2.zero;
            action();
        }
    }

    private void DrawPhoneContacts(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 98, contentWidth, 26),
            Loc("phone.contacts.recent"), smallStyle);

        var scrollArea = new Rect(contentX, phone.y + 128, contentWidth, 438);
        var viewWidth = contentWidth - 18f;
        const float contactRowStep = 92f;
        const float contactRowHeight = 84f;
        var dissUnlocked = IsPhoneContactUnlocked(DissContactIndex);
        var producerUnlocked = IsPhoneContactUnlocked(ProducerContactIndex);
        var anonymousUnlocked = IsPhoneContactUnlocked(UnknownContactIndex);
        var radioUnlocked = IsPhoneContactUnlocked(RadioContactIndex);
        var challengeUnlocked = IsPhoneContactUnlocked(
            InternetChallengeContactIndex);
        var pillSellerUnlocked = IsPhoneContactUnlocked(PillSellerContactIndex);
        var defaultContactOrder = new List<int>();
        if (livehouseInviteUnlocked)
            defaultContactOrder.Add(LivehouseContactIndex);
        if (challengeUnlocked)
            defaultContactOrder.Add(InternetChallengeContactIndex);
        if (pillSellerUnlocked) defaultContactOrder.Add(PillSellerContactIndex);
        if (radioUnlocked) defaultContactOrder.Add(RadioContactIndex);
        for (var i = 0; i < publisherNames.Length; i++)
            if (IsPhoneContactUnlocked(i)) defaultContactOrder.Add(i);
        if (anonymousUnlocked) defaultContactOrder.Add(UnknownContactIndex);
        if (producerUnlocked) defaultContactOrder.Add(ProducerContactIndex);
        if (dissUnlocked) defaultContactOrder.Add(DissContactIndex);
        var contactOrder = new List<int>(defaultContactOrder.Count);
        for (var pass = 0; pass < 2; pass++)
        {
            var unreadPass = pass == 0;
            foreach (var contact in defaultContactOrder)
                if (PhoneContactHasNewMessage(contact) == unreadPass)
                    contactOrder.Add(contact);
        }
        PrioritizeActivePhoneTaskContact(contactOrder);
        var visibleContactCount = contactOrder.Count;
        var viewHeight = Mathf.Max(scrollArea.height,
            visibleContactCount * contactRowStep);
        var contactViewportHovered = scrollArea.Contains(
            Event.current.mousePosition);
        var contactNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 15,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var contactTimeStyle = new GUIStyle(phoneNavStyle)
        {
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleRight,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var contactPreviewStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true
        };
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        // Radio challenges belong to the message list, not the phone desktop.
        // Keeping this as a real row also gives the invite the same unread,
        // preview and conversation behaviour as every other contact.
        if (radioUnlocked)
        {
        var radioRow = new Rect(0,
            contactOrder.IndexOf(RadioContactIndex) * contactRowStep,
            viewWidth - 4f, contactRowHeight);
        var radioHovered = contactViewportHovered &&
                           radioRow.Contains(Event.current.mousePosition);
        var radioPressed = radioHovered &&
                           Event.current.type == EventType.MouseDown &&
                           Event.current.button == 0;
        var drawnRadioRow = DrawPhoneInsetPanel(radioRow,
            new Color(.062f, .030f, .066f), radioHovered, radioPressed);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(drawnRadioRow.x + 3f,
            drawnRadioRow.y + 3f, 2f, drawnRadioRow.height - 6f),
            whiteTexture);
        var radioAvatar = new Rect(drawnRadioRow.x + 11f,
            drawnRadioRow.y + 12f, 56f, 56f);
        DrawContactAvatar(radioAvatar, RadioContactIndex, true);

        var radioTimeRect = new Rect(drawnRadioRow.xMax - 69f,
            drawnRadioRow.y + 9f, 56f, 22f);
        var radioHasUnread = PhoneContactHasNewMessage(RadioContactIndex);
        var radioStatusRect = radioHasUnread
            ? new Rect(radioTimeRect.x - 40f, radioTimeRect.y,
                radioTimeRect.width + 40f, radioTimeRect.height)
            : radioTimeRect;
        var radioNameRect = new Rect(drawnRadioRow.x + 78f,
            drawnRadioRow.y + 8f,
            Mathf.Max(24f, radioStatusRect.x - drawnRadioRow.x - 86f), 24f);
        GUI.color = Color.white;
        var radioName = PublisherName(RadioContactIndex);
        GUI.Label(radioNameRect, radioName,
            FitPhoneContactSingleLineStyle(contactNameStyle,
                radioName, radioNameRect.width));
        if (radioHasUnread)
        {
            GUI.color = acid;
            GUI.Label(radioStatusRect, Loc("phone.contact.new_message"),
                contactTimeStyle);
            DrawPhoneUnreadAlert(radioStatusRect);
        }
        else
        {
            GUI.color = Color.white;
            GUI.Label(radioTimeRect, Loc("career.event.time"),
                contactTimeStyle);
        }
        GUI.color = Color.white;
        var radioPreviewRect = new Rect(drawnRadioRow.x + 78f,
            drawnRadioRow.y + 38f, drawnRadioRow.width - 98f, 36f);
        var radioPreview = novaRadioStory.unlocked
            ? NovaRadioPreview()
            : freestyleStoryComplete
            ? SettingsText("已解锁 · 随时进入 Freestyle",
                "UNLOCKED · ENTER FREESTYLE ANY TIME")
            : Loc("career.event.freestyle.title");
        GUI.Label(radioPreviewRect, radioPreview,
            FitPhoneContactPreviewStyle(contactPreviewStyle, radioPreview,
                radioPreviewRect.width, radioPreviewRect.height));
        GUI.color = Color.white;
        if (radioHovered)
        {
            frameTooltip = Loc("phone.contact.open");
            UseHandCursor(radioRow);
        }
        if (UiButton(radioRow, GUIContent.none, GUIStyle.none))
            OpenFreestyleRadioContact();
        }

        if (challengeUnlocked)
        {
            var challengeUnread = InternetChallengeContactHasUnread();
            var challengeRow = new Rect(0,
                contactOrder.IndexOf(InternetChallengeContactIndex) *
                contactRowStep, viewWidth - 4f, contactRowHeight);
            var challengeHovered = contactViewportHovered &&
                                   challengeRow.Contains(
                                       Event.current.mousePosition);
            var challengePressed = challengeHovered &&
                                   Event.current.type == EventType.MouseDown &&
                                   Event.current.button == 0;
            var drawnChallengeRow = DrawPhoneInsetPanel(challengeRow,
                new Color(.043f, .052f, .061f), challengeHovered,
                challengePressed);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(drawnChallengeRow.x + 3f,
                drawnChallengeRow.y + 3f, 2f,
                drawnChallengeRow.height - 6f), whiteTexture);
            var challengeAvatar = new Rect(drawnChallengeRow.x + 11f,
                drawnChallengeRow.y + 12f, 56f, 56f);
            DrawContactAvatar(challengeAvatar,
                InternetChallengeContactIndex, true);

            var challengeTimeRect = new Rect(drawnChallengeRow.xMax - 69f,
                drawnChallengeRow.y + 9f, 56f, 22f);
            var challengeStatusRect = challengeUnread
                ? new Rect(challengeTimeRect.x - 40f, challengeTimeRect.y,
                    challengeTimeRect.width + 40f,
                    challengeTimeRect.height)
                : challengeTimeRect;
            var challengeNameRect = new Rect(drawnChallengeRow.x + 78f,
                drawnChallengeRow.y + 8f,
                Mathf.Max(24f, challengeStatusRect.x -
                    drawnChallengeRow.x - 86f), 24f);
            var challengeName = Loc("contact.challenge.name");
            GUI.color = Color.white;
            GUI.Label(challengeNameRect, challengeName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    challengeName, challengeNameRect.width));
            if (challengeUnread)
            {
                GUI.color = acid;
                GUI.Label(challengeStatusRect,
                    Loc("phone.contact.new_message"), contactTimeStyle);
                DrawPhoneUnreadAlert(challengeStatusRect);
            }
            else
            {
                GUI.color = Color.white;
                GUI.Label(challengeTimeRect, Loc("contact.challenge.time"),
                    contactTimeStyle);
            }

            GUI.color = Color.white;
            var challengePreviewRect = new Rect(drawnChallengeRow.x + 78f,
                drawnChallengeRow.y + 38f,
                drawnChallengeRow.width - 98f, 36f);
            var challengePreview = Loc("contact.challenge.preview");
            GUI.Label(challengePreviewRect, challengePreview,
                FitPhoneContactPreviewStyle(contactPreviewStyle,
                    challengePreview, challengePreviewRect.width,
                    challengePreviewRect.height));
            if (challengeHovered)
            {
                frameTooltip = Loc("phone.contact.open");
                UseHandCursor(challengeRow);
            }
            if (UiButton(challengeRow, GUIContent.none, GUIStyle.none))
            {
                SetPhoneConversationInitialScroll(
                    InternetChallengeContactIndex, challengeUnread);
                MarkInternetChallengeContactRead();
                phoneNotificationWasPending = false;
                selectedPublisher = InternetChallengeContactIndex;
                phoneAppPage = 4;
                taskUnread = AnyPhoneMessageUnread();
                contactsUnread = taskUnread;
                SaveCareerProgress();
            }
        }

        var ordinaryContacts = new List<int>();
        if (pillSellerUnlocked)
            DrawPillSellerContactRow(contactOrder.IndexOf(PillSellerContactIndex),
                contactRowStep, contactRowHeight, viewWidth,
                contactViewportHovered, contactNameStyle, contactTimeStyle,
                contactPreviewStyle);
        for (var i = 0; i < publisherNames.Length; i++) ordinaryContacts.Add(i);
        foreach (var i in ordinaryContacts)
        {
            var unlocked = IsPhoneContactUnlocked(i);
            if (!unlocked)
                continue;

            var row = new Rect(0, contactOrder.IndexOf(i) * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            var hovered = contactViewportHovered &&
                          row.Contains(Event.current.mousePosition);
            var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
            var drawnRow = DrawPhoneInsetPanel(row,
                new Color(.058f, .042f, .078f),
                hovered, pressed);
            GUI.color = new Color(.47f, .26f, .58f);
            GUI.DrawTexture(new Rect(drawnRow.x + 3f, drawnRow.y + 3f, 2f,
                drawnRow.height - 6f), whiteTexture);

            var avatar = new Rect(drawnRow.x + 11f, drawnRow.y + 12f, 56f, 56f);
            GUI.color = new Color(.26f, .14f, .31f);
            GUI.DrawTexture(new Rect(avatar.x - 2f, avatar.y - 2f,
                avatar.width + 4f, avatar.height + 4f), whiteTexture);
            DrawContactAvatar(avatar, i, unlocked);

            GUI.color = Color.white;
            var timeRect = new Rect(drawnRow.xMax - 69f,
                drawnRow.y + 9f, 56f, 22f);
            var contactIsNew = PhoneContactHasNewMessage(i);
            var statusRect = contactIsNew
                ? new Rect(timeRect.x - 40f, timeRect.y,
                    timeRect.width + 40f, timeRect.height)
                : timeRect;
            var nameRect = new Rect(drawnRow.x + 78f,
                drawnRow.y + 8f,
                Mathf.Max(24f, statusRect.x - drawnRow.x - 86f), 24f);
            var publisherName = PublisherName(i);
            GUI.Label(nameRect, publisherName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    publisherName, nameRect.width));
            if (contactIsNew)
            {
                GUI.color = acid;
                GUI.Label(statusRect, Loc("phone.contact.new"),
                    contactTimeStyle);
                DrawPhoneUnreadAlert(statusRect);
                GUI.color = Color.white;
            }
            else
            {
                GUI.Label(timeRect, i == EmoBoyContactIndex ? "" : Loc(publisherMessageTimes[i]), contactTimeStyle);
            }
            var pendingTask = NextAvailableTaskForPublisher(i);
            var preview = i == ListenerContactIndex && emoBoyRequest.unlocked
                ? EmoBoyMessagePreview()
                : i == 0 && firstReleasePhoneReviewUnread &&
                  FirstReleasePhoneReviewExists()
                ? SettingsText("新消息：第一首歌听完了。",
                    "NEW MESSAGE: HEARD THE FIRST TRACK.")
                : i == 0 && dreamReviewUnread && DreamReviewExists()
                ? SettingsText("新消息：听了。", "NEW MESSAGE: LISTENED.")
                : i == 0 && DreamMessagePending()
                ? SettingsText("新消息：居然真有人听。聊聊？",
                    "NEW MESSAGE: PEOPLE ARE ACTUALLY LISTENING. LET'S TALK.")
                : i == 1 && !DjMikeIntroComplete()
                ? SettingsText("新消息：刚听了你们的新歌。",
                    "NEW MESSAGE: HEARD YOUR NEW TRACK.")
                : i == 1 && DjMikeBeatReviewExists() &&
                  djMikeBeatReviewChoice < 0
                ? SettingsText("新消息：Beat 听完了。",
                    "NEW MESSAGE: HEARD THE BEAT.")
                : i == ListenerContactIndex && !HeartbreakIntroComplete()
                ? SettingsText("新消息：你们接受点歌吗？",
                    "NEW MESSAGE: YOU GUYS TAKE REQUESTS?")
                : i == ListenerContactIndex && HeartbreakReviewExists() &&
                  heartbreakReviewChoice < 0
                ? SettingsText("新消息：HEARTBREAK 听完了。",
                    "NEW MESSAGE: HEARD HEARTBREAK.")
                : pendingTask >= 0
                ? SettingsText($"新任务：《{BriefTitleAt(pendingTask)}》",
                    $"NEW JOB: {BriefTitleAt(pendingTask)}")
                : Loc(publisherLastMessages[i]);
            var previewRect = new Rect(drawnRow.x + 78f,
                drawnRow.y + 38f, drawnRow.width - 98f, 36f);
            GUI.Label(previewRect, preview,
                FitPhoneContactPreviewStyle(contactPreviewStyle, preview,
                    previewRect.width, previewRect.height));
            GUI.color = Color.white;

            if (hovered)
            {
                frameTooltip = Loc("phone.contact.open");
                UseHandCursor(row);
            }
            if (UiButton(row, GUIContent.none, GUIStyle.none))
            {
                var openAtBottom = PhoneContactShouldOpenAtBottom(i,
                    contactIsNew);
                if (i == 0)
                {
                    firstReleasePhoneReviewUnread = false;
                    dreamReviewUnread = false;
                    taskUnread = AnyPhoneMessageUnread();
                    contactsUnread = taskUnread;
                    phoneNotificationWasPending = false;
                    SaveCareerProgress();
                }
                if (i == EmoBoyContactIndex) MarkEmoBoyContactRead();
                if (i == 1)
                {
                    djMikeContactNew = false;
                    taskUnread = AnyPhoneMessageUnread();
                    contactsUnread = taskUnread;
                    phoneNotificationWasPending = false;
                }
                if (i == ListenerContactIndex)
                {
                    if (emoBoyRequest.unlocked) MarkEmoBoyContactRead();
                    listenerContactNew = false;
                    taskUnread = AnyPhoneMessageUnread();
                    phoneNotificationWasPending = false;
                }
                selectedPublisher = i;
                phoneAppPage = 4;
                SetPhoneConversationInitialScroll(i, openAtBottom);
            }
        }

        if (anonymousUnlocked)
        {
            var anonymousRow = new Rect(0,
                contactOrder.IndexOf(UnknownContactIndex) * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            var anonymousHovered = contactViewportHovered &&
                                   anonymousRow.Contains(
                                       Event.current.mousePosition);
            var anonymousPressed = anonymousHovered &&
                                   Event.current.type == EventType.MouseDown &&
                                   Event.current.button == 0;
            var drawnAnonymousRow = DrawPhoneInsetPanel(anonymousRow,
                new Color(.052f, .032f, .063f), anonymousHovered,
                anonymousPressed);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(drawnAnonymousRow.x + 3f,
                drawnAnonymousRow.y + 3f, 2f,
                drawnAnonymousRow.height - 6f), whiteTexture);
            var anonymousAvatar = new Rect(drawnAnonymousRow.x + 11f,
                drawnAnonymousRow.y + 12f, 56f, 56f);
            DrawContactAvatar(anonymousAvatar, UnknownContactIndex, true);

            var anonymousTimeRect = new Rect(drawnAnonymousRow.xMax - 69f,
                drawnAnonymousRow.y + 9f, 56f, 22f);
            var anonymousStatusRect = anonymousContactUnread
                ? new Rect(anonymousTimeRect.x - 40f, anonymousTimeRect.y,
                    anonymousTimeRect.width + 40f,
                    anonymousTimeRect.height)
                : anonymousTimeRect;
            var anonymousNameRect = new Rect(drawnAnonymousRow.x + 78f,
                drawnAnonymousRow.y + 8f,
                Mathf.Max(24f, anonymousStatusRect.x -
                    drawnAnonymousRow.x - 86f), 24f);
            var anonymousName = PublisherName(UnknownContactIndex);
            GUI.color = Color.white;
            GUI.Label(anonymousNameRect, anonymousName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    anonymousName, anonymousNameRect.width));
            if (anonymousContactUnread)
            {
                GUI.color = acid;
                GUI.Label(anonymousStatusRect, Loc("phone.contact.new_message"),
                    contactTimeStyle);
                DrawPhoneUnreadAlert(anonymousStatusRect);
            }
            else
            {
                GUI.color = Color.white;
                GUI.Label(anonymousTimeRect, Loc("contact.unknown.time"),
                    contactTimeStyle);
            }
            GUI.color = Color.white;
            var anonymousPreviewRect = new Rect(drawnAnonymousRow.x + 78f,
                drawnAnonymousRow.y + 38f,
                drawnAnonymousRow.width - 98f, 36f);
            var anonymousPreview = AnonymousContactPreview();
            GUI.Label(anonymousPreviewRect, anonymousPreview,
                FitPhoneContactPreviewStyle(contactPreviewStyle,
                    anonymousPreview, anonymousPreviewRect.width,
                    anonymousPreviewRect.height));
            GUI.color = Color.white;
            if (anonymousHovered)
            {
                frameTooltip = Loc("phone.contact.open");
                UseHandCursor(anonymousRow);
            }
            if (UiButton(anonymousRow, GUIContent.none, GUIStyle.none))
            {
                SetPhoneConversationInitialScroll(UnknownContactIndex, true);
                anonymousContactUnread = false;
                taskUnread = false;
                contactsUnread = listenerContactNew || dissContactNew ||
                                 producerContactUnread;
                phoneNotificationWasPending = false;
                selectedPublisher = UnknownContactIndex;
                phoneAppPage = 4;
            }
        }

        if (producerUnlocked)
        {
            var producerRow = new Rect(0,
                contactOrder.IndexOf(ProducerContactIndex) * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            var producerHovered = contactViewportHovered &&
                                  producerRow.Contains(
                                      Event.current.mousePosition);
            var producerPressed = producerHovered &&
                                  Event.current.type == EventType.MouseDown &&
                                  Event.current.button == 0;
            var drawnProducerRow = DrawPhoneInsetPanel(producerRow,
                new Color(.048f, .036f, .073f), producerHovered,
                producerPressed);
            GUI.color = beatLavender;
            GUI.DrawTexture(new Rect(drawnProducerRow.x + 3f,
                drawnProducerRow.y + 3f, 2f,
                drawnProducerRow.height - 6f), whiteTexture);
            var producerAvatar = new Rect(drawnProducerRow.x + 11f,
                drawnProducerRow.y + 12f, 56f, 56f);
            DrawContactAvatar(producerAvatar, ProducerContactIndex, true);

            GUI.color = Color.white;
            var producerTime = new Rect(drawnProducerRow.xMax - 69f,
                drawnProducerRow.y + 9f, 56f, 22f);
            var producerStatusRect = producerContactUnread
                ? new Rect(producerTime.x - 40f, producerTime.y,
                    producerTime.width + 40f, producerTime.height)
                : producerTime;
            var producerNameRect = new Rect(drawnProducerRow.x + 78f,
                drawnProducerRow.y + 8f,
                Mathf.Max(24f, producerStatusRect.x -
                    drawnProducerRow.x - 86f), 24f);
            var producerName = PublisherName(ProducerContactIndex);
            GUI.Label(producerNameRect, producerName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    producerName, producerNameRect.width));
            if (producerContactUnread)
            {
                GUI.color = acid;
                GUI.Label(producerStatusRect,
                    Loc("phone.contact.new"), contactTimeStyle);
                DrawPhoneUnreadAlert(producerStatusRect);
            }
            else
            {
                GUI.color = Color.white;
                GUI.Label(producerTime, "03:17", contactTimeStyle);
            }

            GUI.color = Color.white;
            var producerPreview = producerFeatStoryComplete
                ? SettingsText("成品听完了 · 合作费已转",
                    "MASTER HEARD · COLLAB FEE PAID")
                : careerEventPending && !careerEventResolved
                    ? SettingsText("新消息：给你发了一个指定 Beat。",
                        "NEW: SENT YOU AN ASSIGNED BEAT.")
                : producerCollabActive
                    ? SettingsText("合作进行中：Basement Chrome",
                        "COLLAB ACTIVE: BASEMENT CHROME")
                    : producerContactAccepted
                        ? SettingsText("工程发过你了，别弄丢。",
                            "I SENT THE PROJECT. DON'T LOSE IT.")
                        : SettingsText("收到。Beat 我留给别人了。",
                            "GOT IT. I GAVE THE BEAT TO SOMEONE ELSE.");
            var producerPreviewRect = new Rect(drawnProducerRow.x + 78f,
                drawnProducerRow.y + 38f,
                drawnProducerRow.width - 98f, 36f);
            GUI.Label(producerPreviewRect, producerPreview,
                FitPhoneContactPreviewStyle(contactPreviewStyle,
                    producerPreview, producerPreviewRect.width,
                    producerPreviewRect.height));
            GUI.color = Color.white;
            if (producerHovered)
            {
                frameTooltip = Loc("phone.contact.open");
                UseHandCursor(producerRow);
            }
            if (UiButton(producerRow, GUIContent.none, GUIStyle.none))
            {
                producerContactUnread = false;
                taskUnread = AnyPhoneMessageUnread();
                contactsUnread = taskUnread;
                phoneNotificationWasPending = false;
                selectedPublisher = ProducerContactIndex;
                phoneAppPage = 4;
                SetPhoneConversationInitialScroll(ProducerContactIndex, true);
            }
        }

        var dissRow = new Rect(0,
            contactOrder.IndexOf(DissContactIndex) * contactRowStep,
            viewWidth - 4f, contactRowHeight);
        if (dissUnlocked)
        {
            var dissHovered = contactViewportHovered &&
                              dissRow.Contains(Event.current.mousePosition);
            var dissPressed = dissHovered && Event.current.type == EventType.MouseDown &&
                              Event.current.button == 0;
            var drawnDissRow = DrawPhoneInsetPanel(dissRow,
                new Color(.072f, .030f, .050f), dissHovered, dissPressed);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(drawnDissRow.x + 3f, drawnDissRow.y + 3f, 2f,
                drawnDissRow.height - 6f), whiteTexture);
            var dissAvatar = new Rect(drawnDissRow.x + 11f, drawnDissRow.y + 12f, 56f, 56f);
            DrawDissAvatar(dissAvatar, false);
            GUI.color = Color.white;
            var dissTimeRect = new Rect(drawnDissRow.xMax - 69f,
                drawnDissRow.y + 9f, 56f, 22f);
            var dissStatusRect = dissContactNew
                ? new Rect(dissTimeRect.x - 40f, dissTimeRect.y,
                    dissTimeRect.width + 40f, dissTimeRect.height)
                : dissTimeRect;
            var dissNameRect = new Rect(drawnDissRow.x + 78f,
                drawnDissRow.y + 8f,
                Mathf.Max(24f, dissStatusRect.x - drawnDissRow.x - 86f), 24f);
            var dissName = Loc("contact.diss.name");
            GUI.Label(dissNameRect, dissName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    dissName, dissNameRect.width));
            GUI.Label(dissStatusRect, dissContactNew
                ? Loc("phone.contact.new")
                : Loc("contact.diss.time"), contactTimeStyle);
            if (dissContactNew)
                DrawPhoneUnreadAlert(dissStatusRect);
            var dissPreviewRect = new Rect(drawnDissRow.x + 78f,
                drawnDissRow.y + 38f, drawnDissRow.width - 98f, 36f);
            var dissPreview = dissContactNew
                ? SettingsText("地下 DISS 战入口已开启。",
                    "UNDERGROUND DISS ENTRANCE IS NOW OPEN.")
                : Loc("contact.diss.last");
            GUI.Label(dissPreviewRect, dissPreview,
                FitPhoneContactPreviewStyle(contactPreviewStyle, dissPreview,
                    dissPreviewRect.width, dissPreviewRect.height));
            GUI.color = Color.white;
            if (dissHovered)
            {
                frameTooltip = Loc("contact.diss.open");
                UseHandCursor(dissRow);
            }
            if (UiButton(dissRow, GUIContent.none, GUIStyle.none))
            {
                var openAtBottom = PhoneContactShouldOpenAtBottom(
                    DissContactIndex, dissContactNew);
                dissContactNew = false;
                taskUnread = AnyPhoneMessageUnread();
                contactsUnread = taskUnread;
                phoneNotificationWasPending = false;
                selectedPublisher = DissContactIndex;
                phoneAppPage = 4;
                SetPhoneConversationInitialScroll(DissContactIndex,
                    openAtBottom);
            }
        }
        if (livehouseInviteUnlocked)
        {
            var row = new Rect(0f,
                contactOrder.IndexOf(LivehouseContactIndex) * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            var hovered = contactViewportHovered &&
                          row.Contains(Event.current.mousePosition);
            var drawn = DrawPhoneInsetPanel(row,
                new Color(.060f, .032f, .065f), hovered,
                hovered && Event.current.type == EventType.MouseDown &&
                Event.current.button == 0);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 2f,
                drawn.height - 6f), whiteTexture);
            DrawContactAvatar(new Rect(drawn.x + 11f, drawn.y + 12f,
                56f, 56f), LivehouseContactIndex, true);
            var statusRect = new Rect(drawn.xMax - 109f, drawn.y + 9f,
                96f, 22f);
            var nameRect = new Rect(drawn.x + 78f, drawn.y + 8f,
                statusRect.x - drawn.x - 86f, 24f);
            GUI.color = Color.white;
            GUI.Label(nameRect, PublisherName(LivehouseContactIndex),
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    PublisherName(LivehouseContactIndex), nameRect.width));
            if (livehouseInviteUnread)
            {
                GUI.color = acid;
                GUI.Label(statusRect, Loc("phone.contact.new_message"),
                    contactTimeStyle);
                DrawPhoneUnreadAlert(statusRect);
            }
            GUI.color = Color.white;
            var preview = PublisherDescription(LivehouseContactIndex);
            var previewRect = new Rect(drawn.x + 78f, drawn.y + 38f,
                drawn.width - 98f, 36f);
            GUI.Label(previewRect, preview,
                FitPhoneContactPreviewStyle(contactPreviewStyle, preview,
                    previewRect.width, previewRect.height));
            if (hovered) UseHandCursor(row);
            if (UiButton(row, GUIContent.none, GUIStyle.none))
            {
                selectedPublisher = LivehouseContactIndex;
                phoneAppPage = 4;
                SetPhoneConversationInitialScroll(LivehouseContactIndex, false);
                ReadLivehouseInvite();
            }
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);

        // GUI.Label(new Rect(contentX, phone.y + 574, contentWidth, 38),
        //     "联系人会随着名气增加。对方红了以后也可能装作不认识你。", smallStyle);
    }

    private void PrioritizeActivePhoneTaskContact(List<int> contactOrder)
    {
        if (contactOrder == null || !EmoRapBeatTaskActive) return;

        // Reading the returning client's latest message clears its unread flag,
        // but the accepted commission is still active. Keep the shared
        // @OnlineAt2AM thread visible at the top until a beat is successfully
        // delivered instead of letting it sink below every unread contact.
        if (!contactOrder.Remove(ListenerContactIndex)) return;
        contactOrder.Insert(0, ListenerContactIndex);
    }

    private bool PhoneContactHasNewMessage(int contact)
    {
        if (contact == LivehouseContactIndex) return livehouseInviteUnread;
        if (contact == PillSellerContactIndex)
            return PillSellerContactIsUnlocked() && pillSellerContactUnread;
        if (contact == EmoBoyContactIndex) return emoBoyRequest.unread;
        if (contact == InternetChallengeContactIndex)
            return InternetChallengeContactHasUnread();
        if (contact == RadioContactIndex)
            return freestyleContactUnread || novaRadioStory.unread;
        if (contact == UnknownContactIndex) return anonymousContactUnread;
        if (contact == ProducerContactIndex) return producerContactUnread;
        if (contact == DissContactIndex) return dissContactNew;
        if (contact == 0)
            return firstReleasePhoneReviewUnread || dreamReviewUnread ||
                   DreamMessagePending();
        if (contact == 1) return djMikeContactNew;
        return contact == ListenerContactIndex &&
               (listenerContactNew || emoBoyRequest.unread);
    }

    private bool PhoneContactShouldOpenAtBottom(int contact, bool wasUnread)
    {
        if (wasUnread) return true;
        // Reading a notification clears its unread flag before the next IMGUI
        // pass. Keep completed review threads anchored to their latest exchange
        // too, so a player affected by the old y=0 behavior can reopen the
        // contact and immediately see the message that prompted the badge.
        if (contact == 0)
            return FirstReleasePhoneReviewExists() || DreamReviewExists();
        if (contact == 1) return DjMikeBeatReviewExists();
        if (contact == ProducerContactIndex)
            return producerFeatStoryComplete;
        if (contact == RadioContactIndex) return novaRadioStory.unlocked;
        return contact == ListenerContactIndex &&
               (HeartbreakReviewExists() || emoBoyRequest.unlocked);
    }

    private void DrawPhoneUnreadAlert(Rect statusRect)
    {
        const float glyphWidth = 3f;
        const float shaftHeight = 8f;
        const float dotSize = 3f;
        const float gap = 2f;
        var glyphHeight = shaftHeight + gap + dotSize;
        var glyphX = statusRect.x - glyphWidth - 8f;
        var glyphY = statusRect.center.y - glyphHeight * .5f;
        var shaft = new Rect(glyphX, glyphY, glyphWidth, shaftHeight);
        var dot = new Rect(glyphX, glyphY + shaftHeight + gap,
            dotSize, dotSize);

        // Draw a crisp pixel exclamation mark instead of the old square dot.
        // The one-pixel dark keyline keeps both parts readable on bright rows.
        GUI.color = new Color(.10f, .008f, .018f, .92f);
        GUI.DrawTexture(new Rect(shaft.x - 1f, shaft.y - 1f,
            shaft.width + 2f, shaft.height + 2f), whiteTexture);
        GUI.DrawTexture(new Rect(dot.x - 1f, dot.y - 1f,
            dot.width + 2f, dot.height + 2f), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(shaft, whiteTexture);
        GUI.DrawTexture(dot, whiteTexture);
        GUI.color = Color.white;
    }

    private GUIStyle FitPhoneContactSingleLineStyle(GUIStyle source,
        string text, float availableWidth)
    {
        var fitted = new GUIStyle(source);
        var content = new GUIContent(text ?? "");
        while (fitted.fontSize > 10 &&
               fitted.CalcSize(content).x > availableWidth)
            fitted.fontSize--;
        return fitted;
    }

    private GUIStyle FitPhoneContactPreviewStyle(GUIStyle source,
        string text, float availableWidth, float availableHeight)
    {
        var fitted = new GUIStyle(source);
        var content = new GUIContent(text ?? "");
        while (fitted.fontSize > 10 &&
               fitted.CalcHeight(content, availableWidth) > availableHeight)
            fitted.fontSize--;
        return fitted;
    }

    private void DrawPhoneContactChat(Rect phone)
    {
        ApplyPhoneConversationInitialScroll();
        if (!IsPhoneContactUnlocked(selectedPublisher))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }
        if (selectedPublisher == PillSellerContactIndex)
        {
            DrawPillSellerContactChat(phone);
            return;
        }
        if (selectedPublisher == LivehouseContactIndex)
        {
            DrawLivehouseInviteContactChat(phone);
            return;
        }
        if (selectedPublisher == RadioContactIndex)
        {
            if (novaRadioStory.unlocked)
                DrawNovaRadioContactChat(phone);
            else
                DrawFreestyleRadioContactChat(phone);
            return;
        }
        if (selectedPublisher == DissContactIndex)
        {
            DrawDissContactChat(phone);
            return;
        }
        if (selectedPublisher == ProducerContactIndex)
        {
            DrawProducerContactChat(phone);
            return;
        }
        if (selectedPublisher != UnknownContactIndex &&
            selectedPublisher != InternetChallengeContactIndex &&
            selectedPublisher != EmoBoyContactIndex &&
            (selectedPublisher < 0 || selectedPublisher >= publisherNames.Length))
        {
            phoneAppPage = 1;
            return;
        }

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.027f, .022f, .038f),
            false, false);

        var backButton = new Rect(identityPanel.x + 8f,
            identityPanel.y + 11f, 48f, 52f);
        if (DrawPhoneActionButton(backButton, "<"))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatarFrame = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        GUI.color = new Color(.28f, .12f, .34f);
        GUI.DrawTexture(avatarFrame, whiteTexture);
        DrawContactAvatar(new Rect(avatarFrame.x + 3f, avatarFrame.y + 3f,
            avatarFrame.width - 6f, avatarFrame.height - 6f),
            selectedPublisher, true);
        var identityNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var identityRoleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var identityCopyX = avatarFrame.xMax + 12f;
        var identityCopyWidth = identityPanel.xMax - identityCopyX - 12f;
        GUI.color = Color.white;
        GUI.Label(new Rect(identityCopyX, identityPanel.y + 13f,
                identityCopyWidth, 27f),
            PublisherName(selectedPublisher),
            identityNameStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(identityCopyX, identityPanel.y + 42f,
                identityCopyWidth, 19f),
            PublisherRole(selectedPublisher), identityRoleStyle);
        GUI.color = Color.white;

        // The newest boss contract owns the contact view. Once DREAM has a
        // review, CanDispatchDream correctly becomes false because the story
        // has advanced; that must not send the UI back to the first release.
        if (ShouldDrawBossDreamReview())
        {
            DrawBossDreamReview(phone, contentX, contentWidth);
            return;
        }

        if (ShouldDrawBossFirstReleaseReview())
        {
            DrawBossFirstReleasePhoneReview(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == 0 && DreamAssignmentUnlocked())
        {
            DrawBossDreamInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == 0 &&
            NextAvailableTaskForPublisher(0) == 0)
        {
            DrawBossStillAliveInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        // DJ Mike keeps the player's chosen replies in the conversation even
        // after Street Story is finished; do not fall back to the old fixed
        // "Who are you?" transcript.
        if (selectedPublisher == 1)
        {
            DrawDjMikeInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == UnknownContactIndex)
        {
            DrawAnonymousInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == EmoBoyContactIndex)
        {
            if (emoBoyRequest.unread) MarkEmoBoyContactRead();
            DrawEmoBoyInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == InternetChallengeContactIndex)
        {
            DrawInternetChallengeContactChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == ListenerContactIndex)
        {
            if (emoBoyRequest.unlocked)
            {
                if (emoBoyRequest.unread) MarkEmoBoyContactRead();
                DrawEmoBoyInteractiveChat(phone, contentX, contentWidth);
            }
            else
                DrawHeartbreakInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        var job = NextAvailableTaskForPublisher(selectedPublisher);
        var messages = publisherChatMessages[selectedPublisher];
        var stillAliveBrief = selectedPublisher == 0 && job == 0;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, stillAliveBrief ? 246f : 292f);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var scrollViewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var chatMessageStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var messageTexts = new string[messages.Length];
        var messageHeights = new float[messages.Length];
        var messageContentHeight = 4f;
        for (var i = 0; i < messages.Length; i++)
        {
            messageTexts[i] = Loc(messages[i].Substring(
                messages[i].IndexOf('|') + 1));
            var textHeight = chatMessageStyle.CalcHeight(
                new GUIContent(messageTexts[i]), bubbleWidth - 24f);
            messageHeights[i] = Mathf.Max(48f, textHeight + 21f);
            messageContentHeight += messageHeights[i] + 10f;
        }
        var viewHeight = Mathf.Max(scrollViewport.height,
            messageContentHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollViewport, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        var messageY = 4f;
        for (var i = 0; i < messages.Length; i++)
        {
            var mine = messages[i].StartsWith("ME|", StringComparison.Ordinal);
            var bubbleX = mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                messageHeights[i]);

            if (!mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    selectedPublisher, true);
            GUI.color = mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                messageTexts[i], chatMessageStyle);
            var timeStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = mine ? TextAnchor.LowerLeft : TextAnchor.LowerRight,
                fontSize = 9,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = new Color(.43f, .40f, .48f);
            GUI.Label(new Rect(mine ? bubble.x + 8f : bubble.xMax - 44f,
                    bubble.yMax - 16f, 38f, 13f),
                $"03:{17 + i * 2:00}", timeStyle);
            GUI.color = Color.white;
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(scrollViewport, ref phoneScroll,
            viewHeight);

        var missionCard = new Rect(contentX,
            phone.y + (stillAliveBrief ? 443f : 489f), contentWidth,
            stillAliveBrief ? 172f : 126f);
        if (stillAliveBrief) DrawStillAliveMissionCard(missionCard);
        else DrawPhoneContactMissionCard(missionCard, job);
        GUI.enabled = true;
    }

    private bool ShouldDrawBossDreamReview()
    {
        return selectedPublisher == 0 && DreamReviewExists();
    }

    private bool ShouldDrawBossFirstReleaseReview()
    {
        return selectedPublisher == 0 && FirstReleasePhoneReviewExists() &&
               !DreamReviewExists() &&
               (!firstReleasePhoneRewardClaimed ||
                !DreamAssignmentUnlocked());
    }

    private static readonly int[][] StillAliveBossMessageGroups =
    {
        new[] { 0, 1, 2, 3, 4, 5 },
        new[] { 7, 8, 9, 10 },
        new[] { 12, 13, 14, 15, 16 },
        new[] { 18, 19, 20, 21, 23, 24, 25, 26 }
    };

    private static readonly int[] StillAlivePlayerMessages =
        { 6, 11, 17 };

    private void DrawBossStillAliveInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateStillAliveDialogueReveal();
        var conversation = BuildStillAliveConversation();
        var waitingForBoss = StillAliveBossSequencePending();
        var complete = stillAliveDialogueStep >= StillAlivePlayerMessages.Length &&
                       !waitingForBoss;
        var chatHeight = complete ? 246f : 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var systemMessage = conversation[index].system;
            var availableWidth = systemMessage ? viewWidth - 40f :
                bubbleWidth - 24f;
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), availableWidth);
            heights[index] = systemMessage
                ? Mathf.Max(58f, textHeight + 24f)
                : Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.system)
            {
                var systemPanel = new Rect(8f, messageY,
                    viewWidth - 16f, heights[index]);
                DrawPhoneInsetPanel(systemPanel,
                    new Color(.035f, .047f, .056f), false, false);
                GUI.color = acid;
                GUI.DrawTexture(new Rect(systemPanel.x + 4f,
                    systemPanel.y + 4f, 3f, systemPanel.height - 8f),
                    whiteTexture);
                var systemStyle = new GUIStyle(style)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontSize = 11
                };
                GUI.color = beatIce;
                GUI.Label(new Rect(systemPanel.x + 16f,
                        systemPanel.y + 8f, systemPanel.width - 28f,
                        systemPanel.height - 16f), message.text, systemStyle);
                GUI.color = Color.white;
                messageY += systemPanel.height + 10f;
                continue;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    0, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (waitingForBoss)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), SettingsText("老板", "BOSS"));
            return;
        }

        if (!complete)
        {
            var messageIndex = StillAlivePlayerMessages[stillAliveDialogueStep];
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 489f,
                    contentWidth, 42f), Loc($"contact.boss.chat.{messageIndex}"),
                    true))
                SelectStillAliveReply();
            return;
        }

        DrawStillAliveMissionCard(new Rect(contentX, phone.y + 443f,
            contentWidth, 172f));
    }

    private List<DjMikeChatLine> BuildStillAliveConversation()
    {
        var result = new List<DjMikeChatLine>();
        for (var group = 0; group < StillAliveBossMessageGroups.Length; group++)
        {
            if (group > stillAliveDialogueStep) break;
            var bossMessages = StillAliveBossMessageGroups[group];
            var count = group < stillAliveDialogueStep
                ? bossMessages.Length
                : Mathf.Min(stillAliveDialogueRevealCount,
                    bossMessages.Length);
            for (var index = 0; index < count; index++)
            {
                var messageIndex = bossMessages[index];
                if (IsStillAliveSystemMessage(messageIndex))
                {
                    result.Add(new DjMikeChatLine
                    {
                        system = true,
                        text = Loc($"contact.boss.chat.{messageIndex}")
                    });
                }
                else
                {
                    AddDjMikeLine(result, false,
                        Loc($"contact.boss.chat.{messageIndex}"),
                        Loc($"contact.boss.chat.{messageIndex}"));
                }
            }
            if (group < stillAliveDialogueStep &&
                group < StillAlivePlayerMessages.Length)
            {
                var playerMessage = StillAlivePlayerMessages[group];
                AddDjMikeLine(result, true,
                    Loc($"contact.boss.chat.{playerMessage}"),
                    Loc($"contact.boss.chat.{playerMessage}"));
            }
        }
        return result;
    }

    private static bool IsStillAliveSystemMessage(int messageIndex)
    {
        return messageIndex == 10 || messageIndex == 16 ||
               messageIndex == 23;
    }

    private bool StillAliveBossSequencePending()
    {
        var group = Mathf.Clamp(stillAliveDialogueStep, 0,
            StillAliveBossMessageGroups.Length - 1);
        return stillAliveDialogueRevealCount <
               StillAliveBossMessageGroups[group].Length;
    }

    private void UpdateStillAliveDialogueReveal()
    {
        if (!StillAliveBossSequencePending() ||
            Time.unscaledTime < stillAliveDialogueNextRevealAt)
            return;
        stillAliveDialogueRevealCount++;
        stillAliveDialogueNextRevealAt = Time.unscaledTime + .72f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayStillAliveIncomingMessageSfx();
        SaveCareerProgress();
    }

    private void PlayStillAliveIncomingMessageSfx()
    {
        // Use the phone's actual notification tone, routed through the UI SFX
        // source so UpdatePhoneNotificationSound cannot stop it while the
        // conversation is open.
        if (phoneNotificationClip == null)
            phoneNotificationClip = BuildPhoneNotificationClip();
        PlayReleaseSfx(phoneNotificationClip, 1.08f, .62f);
    }

    private void SelectStillAliveReply()
    {
        if (stillAliveDialogueStep >= StillAlivePlayerMessages.Length ||
            StillAliveBossSequencePending())
            return;
        PlayDialogueChoiceConfirm();
        stillAliveDialogueStep++;
        stillAliveDialogueRevealCount = 0;
        stillAliveDialogueNextRevealAt = Time.unscaledTime + .55f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("老板正在输入……", "BOSS IS TYPING...");
        SaveCareerProgress();
    }

    private void DrawStillAliveMissionCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.050f, .036f, .066f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var detailStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
            card.width - 32f, 22f), "STILL ALIVE", titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 16f, card.y + 31f,
            card.width - 32f, 36f),
            SettingsText("STYLE // Boom Bap · Old School Hip Hop · Jazz Hip Hop",
                "STYLE // Boom Bap · Old School Hip Hop · Jazz Hip Hop"),
            detailStyle);
        GUI.color = new Color(.78f, .76f, .82f);
        GUI.Label(new Rect(card.x + 16f, card.y + 70f,
            card.width - 32f, 48f),
            SettingsText("TEMPO // 85–100 BPM\n推荐 // Jazz Piano · Vinyl · Boom Bap Drums · Bass",
                "TEMPO // 85–100 BPM\nREC // Jazz Piano · Vinyl · Boom Bap Drums · Bass"),
            detailStyle);
        GUI.color = Color.white;
        if (DrawPhoneActionButton(new Rect(card.x + 14f, card.y + 126f,
                card.width - 28f, 38f),
                SettingsText("接入任务 >", "ACCEPT TASK >"), true))
            AcceptPhoneTaskToStudio(0);
    }

    private void DrawInternetChallengeContactChat(Rect phone, float contentX,
        float contentWidth)
    {
        var chatPanel = new Rect(contentX, phone.y + 187f,
            contentWidth, 324f);
        DrawPhoneInsetPanel(chatPanel, new Color(.012f, .012f, .022f),
            false, false);

        var bubbleStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 14,
            wordWrap = true,
            padding = new RectOffset(12, 12, 10, 8)
        };
        bubbleStyle.normal.textColor = Color.white;

        var first = new Rect(chatPanel.x + 14f, chatPanel.y + 18f,
            chatPanel.width - 76f, 58f);
        DrawPhoneInsetPanel(first, new Color(.050f, .032f, .066f),
            false, false);
        GUI.color = Color.white;
        GUI.Label(first, Loc("contact.challenge.message.0"), bubbleStyle);

        var second = new Rect(chatPanel.x + 14f, first.yMax + 10f,
            chatPanel.width - 52f, 62f);
        DrawPhoneInsetPanel(second, new Color(.062f, .034f, .074f),
            false, false);
        GUI.color = Color.white;
        GUI.Label(second, Loc("contact.challenge.message.1"), bubbleStyle);

        GUI.color = beatLavender;
        GUI.Label(new Rect(chatPanel.x + 16f, second.yMax + 14f,
                chatPanel.width - 32f, 24f),
            viralChallengeRecord != null &&
            !string.IsNullOrEmpty(viralChallengeRecord.challengeType)
                ? SettingsText(
                    $"上次：{viralChallengeRecord.challengeType} · 峰值 {ViralCompactNumber(viralChallengeRecord.peakViewers)} 人",
                    $"LAST: {viralChallengeRecord.challengeType} · {ViralCompactNumber(viralChallengeRecord.peakViewers)} PEAK")
                : SettingsText("等待你的回复……", "WAITING FOR YOUR REPLY..."),
            phoneNavStyle);
        GUI.color = Color.white;

        var accept = new Rect(contentX, phone.y + 528f,
            contentWidth, 54f);
        var challengeComplete = ViralChallengeCompleted();
        var accepted = DrawPhoneActionButton(accept,
            challengeComplete
                ? SettingsText("再开一场直播  >", "GO LIVE AGAIN  >")
                : SettingsText("好，一起拍  >", "I'M IN  >"), true);
        if (accepted)
        {
            OpenViralChallenge();
            return;
        }
        GUI.color = beatLavender;
        GUI.Label(new Rect(contentX, phone.y + 590f,
                contentWidth, 19f),
            SettingsText("看弹幕读懂观众 · 现场回应 · 卡准节拍",
                "READ CHAT · RESPOND LIVE · HIT THE BEAT"),
            phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawFreestyleRadioContactChat(Rect phone)
    {
        EnsureFreestyleVisuals();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.035f, .020f, .046f),
            false, false);

        var backButton = new Rect(identityPanel.x + 8f,
            identityPanel.y + 11f, 48f, 52f);
        if (DrawPhoneActionButton(backButton, "<"))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatar = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        DrawContactAvatar(avatar, RadioContactIndex, true);
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var roleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var copyX = avatar.xMax + 11f;
        GUI.color = Color.white;
        GUI.Label(new Rect(copyX, identityPanel.y + 13f,
            identityPanel.xMax - copyX - 10f, 25f),
            PublisherName(RadioContactIndex), nameStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(copyX, identityPanel.y + 41f,
            identityPanel.xMax - copyX - 10f, 18f),
            SettingsText("地下电台 // 主持人在线",
                "UNDERGROUND RADIO // HOST ONLINE"), roleStyle);
        GUI.color = Color.white;

        var messagePanel = new Rect(contentX, phone.y + 188f,
            contentWidth, careerEventResolved ? 328f : 260f);
        DrawPhoneInsetPanel(messagePanel, new Color(.018f, .013f, .026f),
            false, false);
        GUI.color = beatIce;
        GUI.Label(new Rect(messagePanel.x + 16f, messagePanel.y + 12f,
            messagePanel.width - 32f, 20f),
            Loc("career.event.freestyle.sender") + "  ·  " +
            Loc("career.event.time"), phoneNavStyle);
        GUI.color = acid;
        GUI.Label(new Rect(messagePanel.x + 16f, messagePanel.y + 38f,
            messagePanel.width - 32f, 34f),
            Loc("career.event.freestyle.title"), phoneContactNameStyle);
        GUI.color = Color.white;

        if (careerEventResolved)
        {
            var resultStyle = new GUIStyle(bodyStyle)
            {
                fontSize = 15,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(messagePanel.x + 18f,
                messagePanel.y + 92f, messagePanel.width - 36f, 170f),
                careerEventResult, resultStyle);
            if (DrawPhoneActionButton(new Rect(contentX,
                    phone.y + 536f, contentWidth, 52f),
                    Loc("phone.contact.back"), true))
            {
                careerEventPending = false;
                careerEventResolved = false;
                selectedPublisher = -1;
                phoneAppPage = 1;
                phoneScroll = Vector2.zero;
            }
            return;
        }

        var messageStyle = new GUIStyle(bodyStyle)
        {
            fontSize = UsesEnglishContent() ? 13 : 15,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 78f,
            messagePanel.width - 36f, 166f),
            Loc("career.event.freestyle.body"), messageStyle);

        var actionY = phone.y + 468f;
        if (DrawPhoneActionButton(new Rect(contentX, actionY,
                contentWidth, 52f), freestyleStoryComplete
                    ? SettingsText("进入 FREESTYLE >",
                        "ENTER FREESTYLE >")
                    : Loc("career.event.freestyle.accept"), true))
            ResolveCareerEvent(true);
    }

    private void DrawPhoneContactMissionCard(Rect card, int job)
    {
        var enabled = job >= 0;
        var hasStyleIntroduction = enabled &&
            !string.IsNullOrEmpty(RequiredMusicStyleIntroduction(job));
        DrawPhoneInsetPanel(card,
            enabled ? new Color(.050f, .036f, .066f) :
                new Color(.025f, .023f, .032f), false, false);
        GUI.color = enabled ? acid : new Color(.25f, .23f, .29f);
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);

        var cassette = new Rect(card.x + 15f, card.y + 18f, 60f, 58f);
        DrawPhoneMissionCassette(cassette, enabled);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var detailStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = hasStyleIntroduction
                ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft,
            fontSize = hasStyleIntroduction ? 9 : 11,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = enabled ? Color.white : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 91f, card.y + 15f,
                card.width - 104f, 26f),
            enabled
                ? job == 2
                    ? SettingsText("NEW TRACK // DREAM // 梦想",
                        "NEW TRACK // DREAM")
                    : SettingsText($"新歌 // {BriefTitleAt(job)}",
                        $"NEW SONG // {BriefTitleAt(job)}")
                : Loc("phone.contact.no_jobs"), titleStyle);
        GUI.color = enabled ? new Color(.78f, .76f, .82f) :
            new Color(.34f, .32f, .38f);
        GUI.Label(new Rect(card.x + 87f, card.y + 38f,
                card.width - 100f, hasStyleIntroduction ? 44f : 31f),
            enabled ? PhoneMissionSummary(job) :
                Loc("phone.contact.wait_message"),
            detailStyle);

        var action = new Rect(card.x + 87f,
            card.y + (hasStyleIntroduction ? 86f : 76f),
            card.width - 100f, hasStyleIntroduction ? 29f : 39f);
        GUI.enabled = job >= 0;
        if (DrawPhoneActionButton(action,
                SettingsText("接入任务 >", "ACCEPT TASK >"), true))
            AcceptPhoneTaskToStudio(job);
        GUI.enabled = true;
    }

    private enum ProtagonistReplyTone
    {
        Deadpan,
        Weird,
        Savage
    }

    private void DrawDjMikeInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        var beatReview = DjMikeBeatReviewExists();
        if (beatReview) UpdateDjMikeBeatReviewReveal();
        else UpdateDjMikeDialogueReveal();
        if (beatReview && DjMikeBeatReviewComplete() &&
            (!djMikeBeatReviewRewardClaimed ||
             djMikeBeatReviewRewardPaid < DjMikeBeatReviewReward()))
            CompleteDjMikeBeatReviewReward();
        var reviewComplete = beatReview && DjMikeBeatReviewComplete();
        var conversation = BuildDjMikeContactHistory();
        var continuationReply = !beatReview &&
                                DjMikeContinuationReplyPending();
        var waitingForReply = beatReview
            ? DjMikeBeatReviewSequencePending()
            : DjMikeAutomatedResponsePending();
        var optionsVisible = beatReview
            ? false
            : continuationReply ||
              djMikeDialogueStep < 3 && !DjMikeResponsePending();
        // Keep both states inside the same phone content bounds. The longer
        // completed transcript scrolls instead of pushing the mission card
        // underneath the bottom navigation.
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            if (conversation[index].startsNewConversation)
                viewHeight += PhoneConversationDividerHeight;
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.startsNewConversation)
            {
                DrawPhoneConversationDivider(messageY, viewWidth);
                messageY += PhoneConversationDividerHeight;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    1, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        // Completion rewards belong to the fixed phone footer, not to the
        // transcript. Keeping the card outside the scroll view makes every
        // task result land in the same place regardless of message count.
        if (reviewComplete)
        {
            DrawDjMikeBeatReviewRewardCard(new Rect(contentX,
                phone.y + 489f, contentWidth, 152f));
            return;
        }

        if (waitingForReply)
        {
            var typingRect = new Rect(contentX, phone.y + 489f,
                contentWidth, 42f);
            DrawPhoneInsetPanel(typingRect, new Color(.045f, .036f, .060f),
                false, false);
            var dots = new string('.', 1 +
                Mathf.FloorToInt(Time.unscaledTime * 4f) % 3);
            GUI.color = beatLavender;
            GUI.Label(new Rect(typingRect.x + 14f, typingRect.y + 4f,
                    typingRect.width - 28f, typingRect.height - 8f),
                SettingsText($"DJ 老麦正在输入{dots}",
                    $"DJ MIKE IS TYPING{dots}"), phoneNavStyle);
            GUI.color = Color.white;
            return;
        }

        if (optionsVisible)
        {
            var options = continuationReply
                    ? new[] { DjMikeContinuationReplyOption() }
                    : DjMikeReplyOptions(djMikeDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (DrawDjMikeReplyButton(rect, options[option], option))
                {
                    if (continuationReply)
                        SelectDjMikeContinuationReply();
                    else
                        SelectDjMikeReply(option, options[option].tone);
                    return;
                }
            }
            return;
        }

        if (beatReview)
            return;

        var job = NextAvailableTaskForPublisher(1);
        DrawPhoneContactMissionCard(new Rect(contentX, phone.y + 489f,
            contentWidth, 126f), job);
    }

    private bool DrawDjMikeReplyButton(Rect rect, DjMikeReplyOption option,
        int optionIndex)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            hovered ? new Color(.13f, .072f, .17f) :
                new Color(.070f, .047f, .094f), hovered, pressed);
        GUI.color = option.tone == ProtagonistReplyTone.Weird
            ? beatIce
            : option.tone == ProtagonistReplyTone.Savage
                ? beatRose
                : new Color(.82f, .79f, .87f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
            drawn.height - 6f), whiteTexture);
        var replyStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = UsesEnglishContent() ? 10 : 13,
            fontStyle = FontStyle.Normal,
            clipping = TextClipping.Clip,
            wordWrap = UsesEnglishContent(),
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 14f, drawn.y + 3f,
                drawn.width - 22f, drawn.height - 6f),
            $"{(char)('A' + optionIndex)} · {option.text}",
            replyStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawDjMikeBeatReviewRewardCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f),
            false, false);
        GUI.color = DjMikeBeatReviewReward() > 0 ? acid : warning;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText($"任务结算 // {DjMikeBeatReviewEvaluation()}",
                $"JOB RESULT // {DjMikeBeatReviewEvaluation()}"),
            titleStyle);
        GUI.color = DjMikeBeatReviewReward() > 0 ? acid : beatRose;
        GUI.Label(new Rect(card.x + 16f, card.y + 32f,
                120f, 25f), DjMikeBeatReviewReward() > 0
                ? $"${DjMikeBeatReviewReward()}"
                : SettingsText("无奖励", "NO REWARD"), titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            DjMikeBeatReviewReward() > 0
                ? SettingsText("任务奖励已到账", "JOB REWARD PAID")
                : SettingsText("未使用自己的声音", "OWN VOICE NOT USED"),
            phoneNavStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        DrawMissionResultRequirementLines(card,
            StreetStoryRequirementLines());
    }

    private sealed class DjMikeChatLine
    {
        public bool mine;
        public bool system;
        public string text;
        public bool startsNewConversation;
    }

    private sealed class DjMikeReplyOption
    {
        public ProtagonistReplyTone tone;
        public string text;
    }

    private List<DjMikeChatLine> BuildDjMikeConversation()
    {
        var result = new List<DjMikeChatLine>
        {
            new DjMikeChatLine { text = SettingsText(
                "Yo。刚听了你们的新歌。没想到那个地下室还活着。",
                "YO. HEARD YOUR NEW TRACK. DIDN'T THINK THAT BASEMENT WAS STILL ALIVE.") }
        };
        if (djMikeDialogueStep <= 0) return result;
        AddDjMikeChoice(result, 0);
        var firstResponse = DjMikeResponseLines(0,
            djMikeDialogueChoices[0]);
        AddRevealedDjMikeLines(result, firstResponse,
            djMikeDialogueStep == 1
                ? djMikeResponseRevealCount
                : firstResponse.Count);

        if (djMikeDialogueStep <= 1) return result;
        AddDjMikeChoice(result, 1);
        var secondResponse = DjMikeResponseLines(1,
            djMikeDialogueChoices[1]);
        AddRevealedDjMikeLines(result, secondResponse,
            djMikeDialogueStep == 2
                ? djMikeResponseRevealCount
                : secondResponse.Count);

        if (djMikeDialogueStep <= 2) return result;
        AddDjMikeChoice(result, 2);
        AddRevealedDjMikeLines(result,
            DjMikeResponseLines(2, djMikeDialogueChoices[2]),
            djMikeResponseRevealCount);
        return result;
    }

    private static void AddRevealedDjMikeLines(
        List<DjMikeChatLine> target, List<DjMikeChatLine> source, int count)
    {
        for (var index = 0; index < Mathf.Min(count, source.Count); index++)
            target.Add(source[index]);
    }

    private List<DjMikeChatLine> DjMikeResponseLines(int step, int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "以前在那儿混过。\n你不用认识我，我认识那个地下室就行。",
                    "I USED TO HANG AROUND THERE.\nYOU DON'T NEED TO KNOW ME. I KNOW THAT BASEMENT.");
                AddDjMikeLine(lines, true,
                    "听起来更可疑了。", "THAT SOUNDS EVEN MORE SUSPICIOUS.");
                AddDjMikeLine(lines, false,
                    "那地方以前办过不少地下演出。\n现在应该没几个人记得了。",
                    "THAT PLACE USED TO HOST A LOT OF UNDERGROUND SHOWS.\nPROBABLY NOT MANY PEOPLE REMEMBER IT NOW.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "看来还是老样子。", "SOUNDS LIKE NOTHING'S CHANGED.");
                AddDjMikeLine(lines, true,
                    "你认识它？", "YOU KNOW IT?");
                AddDjMikeLine(lines, false,
                    "比认识你早。\n以前那儿办过不少地下演出。",
                    "LONGER THAN I'VE KNOWN YOU.\nTHERE USED TO BE A LOT OF UNDERGROUND SHOWS THERE.");
                AddDjMikeLine(lines, true,
                    "那它人脉比我好。", "SO IT HAS BETTER CONNECTIONS THAN I DO.");
                AddDjMikeLine(lines, false,
                    "可惜现在应该没几个人记得了。",
                    "TOO BAD PROBABLY NOBODY REMEMBERS IT NOW.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "地下圈子没你想的那么大。",
                    "THE UNDERGROUND ISN'T AS BIG AS YOU THINK.");
                AddDjMikeLine(lines, true,
                    "这句话没有让我更放心。", "THAT DID NOT MAKE ME FEEL SAFER.");
                AddDjMikeLine(lines, false,
                    "放心，我只是以前在那个地下室办过活动。",
                    "RELAX. I JUST USED TO RUN EVENTS IN THAT BASEMENT.");
                AddDjMikeLine(lines, false,
                    "那地方以前挺热闹的。\n现在应该没几个人记得了。",
                    "THAT PLACE USED TO BE BUSY.\nPROBABLY NOT MANY PEOPLE REMEMBER IT NOW.");
            }
            return lines;
        }

        if (step == 1)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "直接，我喜欢。\n我想找个人给那个地方做首歌。",
                    "DIRECT. I LIKE THAT.\nI WANT SOMEONE TO MAKE A TRACK ABOUT THAT PLACE.");
                AddDjMikeLine(lines, true, "为什么是我？", "WHY ME?");
                AddDjMikeLine(lines, false,
                    "因为你现在就蹲在里面。", "BECAUSE YOU'RE SITTING IN IT RIGHT NOW.");
                AddDjMikeLine(lines, true,
                    "选角挺严谨。", "SOLID CASTING PROCESS.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "至少我已经搬出地下室了。", "AT LEAST I MOVED OUT OF THE BASEMENT.");
                AddDjMikeLine(lines, true, "操。", "DAMN.");
                AddDjMikeLine(lines, false,
                    "所以我打算给还没搬出去的人一个机会。",
                    "SO I'M GIVING SOMEONE WHO HASN'T MOVED OUT YET A CHANCE.");
                AddDjMikeLine(lines, true,
                    "现在听起来像扶贫。", "NOW IT SOUNDS LIKE CHARITY.");
                AddDjMikeLine(lines, false,
                    "随你怎么理解。\n给那个地方做首歌。",
                    "CALL IT WHATEVER YOU WANT.\nMAKE A TRACK ABOUT THAT PLACE.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "墙角右边？", "THE RIGHT-HAND CORNER?");
                AddDjMikeLine(lines, true,
                    "……你真来过？", "...YOU'VE ACTUALLY BEEN HERE?");
                AddDjMikeLine(lines, false,
                    "我还知道下雨的时候左边会滴水。",
                    "I ALSO KNOW THE LEFT SIDE DRIPS WHEN IT RAINS.");
                AddDjMikeLine(lines, true,
                    "那不是漏水。", "THAT'S NOT A LEAK.");
                AddDjMikeLine(lines, false,
                    "那是什么？", "THEN WHAT IS IT?");
                AddDjMikeLine(lines, true,
                    "天然混响。", "NATURAL REVERB.");
                AddDjMikeLine(lines, false,
                    "行。给这个“天然混响”写首歌。",
                    "FINE. WRITE A TRACK FOR THIS 'NATURAL REVERB'.");
            }
            AddDjMikeLine(lines, false,
                "主题很简单。\n写写这个地方以前发生过什么，再写写它现在是什么样。",
                "THE THEME IS SIMPLE.\nWRITE WHAT USED TO HAPPEN HERE, THEN WRITE WHAT IT'S LIKE NOW.");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "不多。", "NOT MUCH.");
            AddDjMikeLine(lines, true,
                "这两个字我已经听腻了。", "I'M TIRED OF THOSE TWO WORDS.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "它还没死。", "IT'S NOT DEAD YET.");
            AddDjMikeLine(lines, true,
                "那叫病危通知书。", "THEN CALL IT A CRITICAL CONDITION NOTICE.");
        }
        else
        {
            AddDjMikeLine(lines, false, "差不多。", "PRETTY MUCH.");
            AddDjMikeLine(lines, true,
                "怀旧还开始外包了。", "EVEN NOSTALGIA GETS OUTSOURCED NOW.");
        }
        AddDjMikeLine(lines, false, "做不做？", "YOU IN OR NOT?");
        AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        AddDjMikeLine(lines, false, "这次别找现成的东西。",
            "DON'T REACH FOR SOMETHING READY-MADE THIS TIME.");
        AddDjMikeLine(lines, true, "什么意思？", "WHAT DO YOU MEAN?");
        AddDjMikeLine(lines, false, "我想听点属于这里的声音。",
            "I WANT TO HEAR SOMETHING THAT BELONGS TO THIS PLACE.");
        AddDjMikeLine(lines, true, "这里？", "HERE?");
        AddDjMikeLine(lines, false, "对。", "YEAH.");
        AddDjMikeLine(lines, false, "你现在就在那个地下室。",
            "YOU'RE IN THAT BASEMENT RIGHT NOW.");
        AddDjMikeLine(lines, false, "墙壁、桌子、灯、脚步声。",
            "THE WALLS. THE TABLE. THE LIGHTS. FOOTSTEPS.");
        AddDjMikeLine(lines, false, "这些东西以前也在那里。",
            "ALL OF IT WAS THERE BACK THEN, TOO.");
        AddDjMikeLine(lines, true, "你想让我录墙？",
            "YOU WANT ME TO RECORD A WALL?");
        AddDjMikeLine(lines, false, "哈。", "HA.");
        AddDjMikeLine(lines, false, "我想让你用自己的声音做点东西。",
            "I WANT YOU TO MAKE SOMETHING WITH YOUR OWN SOUND.");
        AddDjMikeLine(lines, true, "人声？", "VOCALS?");
        AddDjMikeLine(lines, false, "不只是人声。", "NOT JUST VOCALS.");
        AddDjMikeLine(lines, false, "一个声音被切开以后。",
            "ONCE YOU CUT A SOUND APART,");
        AddDjMikeLine(lines, false, "它可以变成鼓。", "IT CAN BECOME DRUMS.");
        AddDjMikeLine(lines, false, "可以变成旋律。", "IT CAN BECOME A MELODY.");
        AddDjMikeLine(lines, false, "可以变成别人从没听过的采样。",
            "IT CAN BECOME A SAMPLE NOBODY'S HEARD BEFORE.");
        AddDjMikeSystemLine(lines,
            "新功能解锁：\nVOICE SAMPLING\n录制自己的声音，并将它制作成 Beat 元素",
            "NEW FEATURE UNLOCKED:\nVOICE SAMPLING\nRECORD YOUR OWN SOUND AND TURN IT INTO A BEAT ELEMENT");
        AddDjMikeLine(lines, true, "那我要做什么样的歌?",
            "WHAT KIND OF TRACK AM I MAKING?");
        AddDjMikeLine(lines, false, "讲故事。", "TELL A STORY.");
        AddDjMikeLine(lines, false, "讲那个地下室以前发生过什么。",
            "TELL WHAT USED TO HAPPEN IN THAT BASEMENT.");
        AddDjMikeLine(lines, false, "也讲现在的它。", "AND WHAT IT IS NOW.");
        AddDjMikeLine(lines, true, "一个破地下室有什么好讲的？",
            "WHAT'S THERE TO SAY ABOUT A BROKEN-DOWN BASEMENT?");
        AddDjMikeLine(lines, false, "你觉得是破墙。",
            "YOU SEE BROKEN WALLS.");
        AddDjMikeLine(lines, false, "以前在那里的人觉得那是舞台。",
            "THE PEOPLE WHO WERE THERE SAW A STAGE.");
        AddDjMikeLine(lines, false, "你要让新人听见这一点。",
            "MAKE THE NEW KIDS HEAR THAT.");
        return lines;
    }

    private void AddDjMikeLine(List<DjMikeChatLine> lines, bool mine,
        string chinese, string english)
    {
        lines.Add(new DjMikeChatLine
        {
            mine = mine,
            text = SettingsText(chinese, english)
        });
    }

    private void AddDjMikeSystemLine(List<DjMikeChatLine> lines,
        string chinese, string english)
    {
        lines.Add(new DjMikeChatLine
        {
            system = true,
            text = SettingsText(chinese, english)
        });
    }

    private void AddDjMikeChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = djMikeDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = DjMikeReplyOptions(step)[choice].text
        });
    }

    private DjMikeReplyOption[] DjMikeReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "你哪位？", "WHO'S THIS?"),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "地下室活着，我快不行了。",
                    "THE BASEMENT'S ALIVE. I'M BARELY MAKING IT."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "你怎么有我号码的？",
                    "HOW DID YOU GET MY NUMBER?")
            };
        if (step == 1)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "所以你找我干嘛？", "SO WHAT DO YOU WANT FROM ME?"),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "听起来你也没混得多好。",
                    "SOUNDS LIKE YOU DIDN'T DO THAT WELL EITHER."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "人忘了，霉菌还记得。",
                    "PEOPLE FORGOT. THE MOLD REMEMBERS.")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "多少钱？", "HOW MUCH?"),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "听着像给地下室写悼词。",
                "SOUNDS LIKE I'M WRITING THE BASEMENT'S EULOGY."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "所以你花钱让我怀旧？",
                "SO YOU'RE PAYING ME TO FEEL NOSTALGIC?")
        };
    }

    private DjMikeReplyOption DjMikeReply(ProtagonistReplyTone tone,
        string chinese, string english)
    {
        return new DjMikeReplyOption
        {
            tone = tone,
            text = SettingsText(chinese, english)
        };
    }

    private void SelectDjMikeReply(int option, ProtagonistReplyTone tone)
    {
        if (djMikeDialogueStep < 0 || djMikeDialogueStep >= 3) return;
        PlayDialogueChoiceConfirm();
        djMikeDialogueChoices[djMikeDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        djMikeDialogueStep++;
        djMikeResponseRevealCount = 0;
        djMikeNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("DJ 老麦正在输入……", "DJ MIKE IS TYPING...");
    }

    private DjMikeReplyOption DjMikeContinuationReplyOption()
    {
        var response = DjMikeCurrentResponseLines();
        return new DjMikeReplyOption
        {
            tone = ProtagonistReplyTone.Deadpan,
            text = response[djMikeResponseRevealCount].text
        };
    }

    private void SelectDjMikeContinuationReply()
    {
        if (!DjMikeContinuationReplyPending()) return;
        PlayDialogueChoiceConfirm();
        djMikeResponseRevealCount++;
        djMikeNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = DjMikeResponsePending()
            ? SettingsText("DJ 老麦正在输入……", "DJ MIKE IS TYPING...")
            : djMikeDialogueStep >= 3
                ? SettingsText("新任务已送达：Street Story",
                    "NEW JOB RECEIVED: STREET STORY")
                : SettingsText("DJ 老麦等你回答。", "DJ MIKE IS WAITING.");
    }

    private void UpdateDjMikeDialogueReveal()
    {
        if (!DjMikeAutomatedResponsePending() ||
            Time.unscaledTime < djMikeNextRevealAt)
            return;
        djMikeResponseRevealCount++;
        djMikeNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + djMikeResponseRevealCount * .025f, .30f);
        if (DjMikeContinuationReplyPending())
        {
            status = SettingsText("轮到你回复。", "YOUR TURN TO REPLY.");
            return;
        }
        if (DjMikeResponsePending()) return;
        status = djMikeDialogueStep >= 3
            ? SettingsText("新任务已送达：Street Story",
                "NEW JOB RECEIVED: STREET STORY")
            : SettingsText("DJ 老麦等你回答。", "DJ MIKE IS WAITING.");
    }

    private bool DjMikeIntroComplete()
    {
        return djMikeDialogueStep >= 3 && !DjMikeResponsePending();
    }

    private bool DjMikeResponsePending()
    {
        if (djMikeDialogueStep <= 0) return false;
        return djMikeResponseRevealCount < DjMikeCurrentResponseLines().Count;
    }

    private bool DjMikeAutomatedResponsePending()
    {
        return DjMikeResponsePending() && !DjMikeContinuationReplyPending();
    }

    private bool DjMikeContinuationReplyPending()
    {
        if (!DjMikeResponsePending()) return false;
        return DjMikeCurrentResponseLines()[djMikeResponseRevealCount].mine;
    }

    private List<DjMikeChatLine> DjMikeCurrentResponseLines()
    {
        return DjMikeResponseLines(djMikeDialogueStep - 1,
            djMikeDialogueChoices[djMikeDialogueStep - 1]);
    }

    private void DrawAnonymousInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        var track05 = anonymousTrack05Unlocked;
        var heartbreakJoke = !track05 && anonymousHeartbreakJokeUnlocked;
        if (track05) UpdateAnonymousTrack05DialogueReveal();
        else if (heartbreakJoke) UpdateAnonymousHeartbreakDialogueReveal();
        else UpdateAnonymousDialogueReveal();
        var conversation = BuildAnonymousContactHistory();
        var waitingForReply = track05
            ? AnonymousTrack05ResponsePending() || Track05ReviewPending()
            : heartbreakJoke
                ? AnonymousHeartbreakResponsePending()
                : AnonymousResponsePending();
        var optionsVisible = track05
            ? anonymousTrack05DialogueStep == 0 && !waitingForReply
            : heartbreakJoke
                ? anonymousHeartbreakDialogueStep == 0 && !waitingForReply
                : anonymousDialogueStep == 0 && !waitingForReply;
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            if (conversation[index].startsNewConversation)
                viewHeight += PhoneConversationDividerHeight;
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.startsNewConversation)
            {
                DrawPhoneConversationDivider(messageY, viewWidth);
                messageY += PhoneConversationDividerHeight;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    UnknownContactIndex, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (waitingForReply)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), PublisherName(UnknownContactIndex));
            return;
        }

        if (optionsVisible)
        {
            var options = track05
                ? AnonymousTrack05ReplyOptions()
                : heartbreakJoke
                    ? AnonymousHeartbreakReplyOptions()
                    : AnonymousReplyOptions();
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                if (track05)
                    SelectAnonymousTrack05Reply(option,
                        options[option].tone);
                else if (heartbreakJoke)
                    SelectAnonymousHeartbreakReply(option, options[option].tone);
                else
                    SelectAnonymousReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (track05 && !track05MissionAccepted && !track05DemoSubmitted &&
            !storyFlags.producerContact3Complete)
        {
            DrawTrack05MissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f));
            return;
        }

        if (track05 && track05MissionAccepted && !track05DemoSubmitted)
        {
            var activePanel = new Rect(contentX, phone.y + 489f,
                contentWidth, 104f);
            DrawPhoneInsetPanel(activePanel, new Color(.038f, .030f, .050f),
                false, false);
            GUI.color = beatIce;
            GUI.Label(new Rect(activePanel.x + 14f, activePanel.y + 6f,
                    activePanel.width - 28f, 24f),
                SettingsText("TRACK 05 // 808 教学进行中",
                    "TRACK 05 // 808 LESSON ACTIVE"), phoneNavStyle);
            GUI.color = beatLavender;
            GUI.Label(new Rect(activePanel.x + 14f, activePanel.y + 30f,
                    activePanel.width - 28f, 26f),
                Track05Required808Owned()
                    ? SettingsText("完成混音 → 插入 808 → 发布任务曲",
                        "FINISH MIX → INSERT 808 → RELEASE TASK SONG")
                    : SettingsText("先去商店购买 RARE 808 // F 单发",
                        "BUY RARE 808 // F ONE-SHOT FIRST"), phoneNavStyle);
            GUI.color = Color.white;
            if (DrawPhoneActionButton(new Rect(activePanel.x + 12f,
                    activePanel.y + 62f, activePanel.width - 24f, 34f),
                    Track05Required808Owned()
                        ? SettingsText("回到录音室 >", "BACK TO STUDIO >")
                        : SettingsText("前往商店购买 808 >", "BUY 808 IN STORE >"), true))
            {
                if (Track05Required808Owned())
                {
                    PlayDialogueChoiceConfirm();
                    phoneOpen = false;
                    selectedPublisher = -1;
                    status = SettingsText(
                        "TRACK 05 // 自由完成制作；混音后用音效器插入 808",
                        "TRACK 05 // PRODUCE FREELY; INSERT THE 808 AFTER MIXING");
                }
                else
                    OpenTrack05808Store();
            }
            return;
        }

        if (track05 && track05DemoSubmitted && !Track05ReviewPending())
        {
            DrawTrack05ResultCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 152f));
            return;
        }

        var donePanel = new Rect(contentX, phone.y + 489f,
            contentWidth, 42f);
        if (track05 && storyFlags.producerContact3Complete &&
            feyaArrivalPending)
        {
            if (DrawPhoneActionButton(donePanel,
                    Loc("story.feya.arrival.end_chat"), true))
            {
                PlayDialogueChoiceConfirm();
                phoneOpen = false;
                selectedPublisher = -1;
            }
            return;
        }
        DrawPhoneInsetPanel(donePanel, new Color(.025f, .023f, .032f),
            false, false);
        GUI.color = beatLavender;
        GUI.Label(new Rect(donePanel.x + 14f, donePanel.y + 4f,
                donePanel.width - 28f, donePanel.height - 8f),
            Loc("contact.unknown.done"), phoneNavStyle);
        GUI.color = Color.white;
    }

    private List<DjMikeChatLine> BuildAnonymousConversation()
    {
        var result = new List<DjMikeChatLine>();
        for (var index = 0; index < 4; index++)
        {
            result.Add(new DjMikeChatLine
            {
                mine = index == 1,
                text = Loc($"contact.unknown.opening.{index}")
            });
        }
        if (anonymousDialogueStep <= 0 || anonymousDialogueChoice < 0)
            return result;

        result.Add(new DjMikeChatLine
        {
            mine = true,
            text = Loc($"contact.unknown.reply.{anonymousDialogueChoice}")
        });
        AddRevealedDjMikeLines(result, AnonymousResponseLines(),
            anonymousResponseRevealCount);
        return result;
    }

    private List<DjMikeChatLine> BuildAnonymousContactHistory()
    {
        // UNKNOWN and FEYA are the same contact. Keep every authored exchange
        // in one chronological transcript instead of replacing the previous
        // thread whenever the next chapter-one checkpoint unlocks.
        var result = BuildAnonymousConversation();
        if (anonymousHeartbreakJokeUnlocked)
            AppendPhoneConversation(result,
                BuildAnonymousHeartbreakConversation());
        if (anonymousTrack05Unlocked)
            AppendPhoneConversation(result, BuildAnonymousTrack05Conversation());
        return result;
    }

    private static void AppendPhoneConversation(List<DjMikeChatLine> history,
        List<DjMikeChatLine> conversation)
    {
        if (conversation == null || conversation.Count == 0) return;
        conversation[0].startsNewConversation = history.Count > 0;
        history.AddRange(conversation);
    }

    private List<DjMikeChatLine> AnonymousResponseLines()
    {
        var lines = new List<DjMikeChatLine>();
        if (anonymousDialogueChoice < 0) return lines;
        for (var index = 0; index < 2; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                // Only response B has a second PLAYER line. A and C are two
                // consecutive UNKNOWN messages, matching the authored script.
                mine = anonymousDialogueChoice == 1 && index == 1,
                text = Loc($"contact.unknown.branch.{anonymousDialogueChoice}.{index}")
            });
        }
        for (var index = 0; index < 4; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = index == 0 || index == 2,
                text = Loc($"contact.unknown.merge.{index}")
            });
        }
        return lines;
    }

    private DjMikeReplyOption[] AnonymousReplyOptions()
    {
        return new[]
        {
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Weird,
                text = Loc("contact.unknown.reply.0")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Savage,
                text = Loc("contact.unknown.reply.1")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Deadpan,
                text = Loc("contact.unknown.reply.2")
            }
        };
    }

    private void SelectAnonymousReply(int option, ProtagonistReplyTone tone)
    {
        if (anonymousDialogueStep != 0 || option < 0 || option > 2) return;
        PlayDialogueChoiceConfirm();
        anonymousDialogueChoice = option;
        anonymousDialogueStep = 1;
        anonymousResponseRevealCount = 0;
        anonymousNextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = Loc("contact.unknown.typing");
    }

    private void UpdateAnonymousDialogueReveal()
    {
        if (!AnonymousResponsePending() ||
            Time.unscaledTime < anonymousNextRevealAt)
            return;
        anonymousResponseRevealCount++;
        anonymousNextRevealAt = Time.unscaledTime + .76f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + anonymousResponseRevealCount * .018f, .30f);
        if (AnonymousResponsePending()) return;

        // This interlude deliberately yields the notification queue to the
        // producer only after the entire exchange has been read.
        storyFlags.producerContact1Complete = true;
        UnlockProducerFeatAfterAnonymous();
        taskUnread = true;
        contactsUnread = taskUnread || listenerContactNew || dissContactNew ||
                         producerContactUnread;
        phoneNotificationWasPending = false;
        status = Loc("contact.unknown.done");
    }

    private void UnlockProducerFeatAfterAnonymous()
    {
        if (producerFeatStoryComplete || producerCollabActive ||
            careerEventSeen[ProducerInviteEventIndex]) return;
        careerEventSeen[ProducerInviteEventIndex] = true;
        careerEventIndex = ProducerInviteEventIndex;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        producerContactUnread = true;
        producerContactAccepted = false;
        ResetProducerFeatDialogue();
        phoneNotificationWasPending = false;
        ShowPhoneMessagePopup(ProducerContactIndex);
    }

    private bool AnonymousResponsePending()
    {
        return anonymousDialogueStep > 0 && anonymousResponseRevealCount <
               AnonymousResponseLines().Count;
    }

    private bool AnonymousInterludeComplete()
    {
        return !anonymousContactUnlocked ||
               storyFlags.producerContact1Complete;
    }

    private void ResetAnonymousDialogue()
    {
        anonymousDialogueStep = 0;
        anonymousDialogueChoice = -1;
        anonymousResponseRevealCount = 0;
        anonymousNextRevealAt = Time.unscaledTime + .34f;
        storyFlags.producerContact1Complete = false;
    }

    private List<DjMikeChatLine> BuildAnonymousHeartbreakConversation()
    {
        var result = new List<DjMikeChatLine>
        {
            new DjMikeChatLine
            {
                mine = false,
                text = Loc("contact.unknown.heartbreak.opening")
            }
        };
        if (anonymousHeartbreakDialogueStep <= 0 ||
            anonymousHeartbreakDialogueChoice < 0)
            return result;

        result.Add(new DjMikeChatLine
        {
            mine = true,
            text = Loc($"contact.unknown.heartbreak.reply.{anonymousHeartbreakDialogueChoice}")
        });
        AddRevealedDjMikeLines(result, AnonymousHeartbreakResponseLines(),
            anonymousHeartbreakResponseRevealCount);
        return result;
    }

    private List<DjMikeChatLine> AnonymousHeartbreakResponseLines()
    {
        var lines = new List<DjMikeChatLine>();
        if (anonymousHeartbreakDialogueChoice < 0) return lines;
        var branchCount = anonymousHeartbreakDialogueChoice == 2 ? 2 : 3;
        for (var index = 0; index < branchCount; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                // A and B alternate UNKNOWN / PLAYER / UNKNOWN. C is two
                // consecutive UNKNOWN messages before the shared ending.
                mine = anonymousHeartbreakDialogueChoice < 2 && index == 1,
                text = Loc($"contact.unknown.heartbreak.branch.{anonymousHeartbreakDialogueChoice}.{index}")
            });
        }
        for (var index = 0; index < 8; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = index == 0 || index == 2 || index == 5,
                text = Loc($"contact.unknown.heartbreak.merge.{index}")
            });
        }
        return lines;
    }

    private DjMikeReplyOption[] AnonymousHeartbreakReplyOptions()
    {
        return new[]
        {
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Weird,
                text = Loc("contact.unknown.heartbreak.reply.0")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Deadpan,
                text = Loc("contact.unknown.heartbreak.reply.1")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Savage,
                text = Loc("contact.unknown.heartbreak.reply.2")
            }
        };
    }

    private void SelectAnonymousHeartbreakReply(int option,
        ProtagonistReplyTone tone)
    {
        if (anonymousHeartbreakDialogueStep != 0 || option < 0 || option > 2)
            return;
        PlayDialogueChoiceConfirm();
        anonymousHeartbreakDialogueChoice = option;
        anonymousHeartbreakDialogueStep = 1;
        anonymousHeartbreakResponseRevealCount = 0;
        anonymousHeartbreakNextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = Loc("contact.unknown.typing");
    }

    private void UpdateAnonymousHeartbreakDialogueReveal()
    {
        if (!AnonymousHeartbreakResponsePending() ||
            Time.unscaledTime < anonymousHeartbreakNextRevealAt)
            return;
        anonymousHeartbreakResponseRevealCount++;
        anonymousHeartbreakNextRevealAt = Time.unscaledTime + .76f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + anonymousHeartbreakResponseRevealCount * .014f, .30f);
        if (AnonymousHeartbreakResponsePending()) return;

        CompleteAnonymousHeartbreakConversation(true);
    }

    private void CompleteAnonymousHeartbreakConversation(bool saveImmediately)
    {
        storyFlags.producerContact2Complete = true;
        if (freestyleStoryComplete)
        {
            // Legacy saves may already have completed Freestyle under the old
            // order. Do not make them replay it after reading this chat.
            track05InvitePending = true;
        }
        else
        {
            careerEventSeen[0] = true;
            careerEventIndex = 0;
            careerEventPending = true;
            careerEventResolved = false;
            careerEventResult = "";
            freestyleContactUnread = true;
        }
        taskUnread = true;
        contactsUnread = taskUnread || listenerContactNew || dissContactNew ||
                         producerContactUnread;
        phoneNotificationWasPending = false;
        status = Loc("contact.unknown.done");
        if (saveImmediately)
            SaveCareerProgress();
    }

    private bool AnonymousHeartbreakResponsePending()
    {
        return anonymousHeartbreakDialogueStep > 0 &&
               anonymousHeartbreakResponseRevealCount <
               AnonymousHeartbreakResponseLines().Count;
    }

    private void ResetAnonymousHeartbreakDialogue()
    {
        anonymousHeartbreakDialogueStep = 0;
        anonymousHeartbreakDialogueChoice = -1;
        anonymousHeartbreakResponseRevealCount = 0;
        anonymousHeartbreakNextRevealAt = Time.unscaledTime + .34f;
        storyFlags.producerContact2Complete = false;
    }

    private void ActivateTrack05Invite(bool saveImmediately = true)
    {
        if (!track05InvitePending || anonymousTrack05Unlocked) return;
        track05InvitePending = false;
        anonymousContactUnlocked = true;
        anonymousTrack05Unlocked = true;
        anonymousContactUnread = true;
        ResetAnonymousTrack05Dialogue();
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        ShowPhoneMessagePopup(UnknownContactIndex);
        status = SettingsText(
            "手机正在震动 · 陌生号码发来了一个制作题目",
            "PHONE BUZZING // UNKNOWN SENT A PRODUCTION CHALLENGE");
        if (saveImmediately)
            SaveCareerProgress();
    }

    private List<DjMikeChatLine> BuildAnonymousTrack05Conversation()
    {
        var result = new List<DjMikeChatLine>();
        for (var index = 0; index < 7; index++)
        {
            result.Add(new DjMikeChatLine
            {
                mine = index == 1 || index == 3 || index == 5,
                text = Loc($"contact.unknown.track05.opening.{index}")
            });
        }
        if (anonymousTrack05DialogueStep <= 0 ||
            anonymousTrack05DialogueChoice < 0)
            return result;

        result.Add(new DjMikeChatLine
        {
            mine = true,
            text = Loc($"contact.unknown.track05.reply.{anonymousTrack05DialogueChoice}")
        });
        AddRevealedDjMikeLines(result, AnonymousTrack05ResponseLines(),
            anonymousTrack05ResponseRevealCount);

        if (track05First808Placed)
        {
            for (var index = 0; index < 2; index++)
                result.Add(new DjMikeChatLine
                {
                    mine = false,
                    text = Loc($"contact.unknown.track05.first_insert.{index}")
                });
        }

        if (!track05DemoSubmitted) return result;
        result.Add(new DjMikeChatLine
        {
            mine = true,
            text = Loc("contact.unknown.track05.demo")
        });
        AddRevealedDjMikeLines(result, Track05ReviewLines(),
            track05ReviewRevealCount);
        return result;
    }

    private List<DjMikeChatLine> AnonymousTrack05ResponseLines()
    {
        var lines = new List<DjMikeChatLine>();
        if (anonymousTrack05DialogueChoice < 0) return lines;
        var branchCount = anonymousTrack05DialogueChoice == 1 ? 2 : 1;
        for (var index = 0; index < branchCount; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = false,
                text = Loc($"contact.unknown.track05.branch.{anonymousTrack05DialogueChoice}.{index}")
            });
        }
        for (var index = 0; index < 8; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = index == 1,
                text = Loc($"contact.unknown.track05.merge.{index}")
            });
        }
        return lines;
    }

    private DjMikeReplyOption[] AnonymousTrack05ReplyOptions()
    {
        return new[]
        {
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Deadpan,
                text = Loc("contact.unknown.track05.reply.0")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Savage,
                text = Loc("contact.unknown.track05.reply.1")
            },
            new DjMikeReplyOption
            {
                tone = ProtagonistReplyTone.Weird,
                text = Loc("contact.unknown.track05.reply.2")
            }
        };
    }

    private void SelectAnonymousTrack05Reply(int option,
        ProtagonistReplyTone tone)
    {
        if (anonymousTrack05DialogueStep != 0 || option < 0 || option > 2)
            return;
        PlayDialogueChoiceConfirm();
        anonymousTrack05DialogueChoice = option;
        anonymousTrack05DialogueStep = 1;
        anonymousTrack05ResponseRevealCount = 0;
        anonymousTrack05NextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = Loc("contact.unknown.typing");
    }

    private void UpdateAnonymousTrack05DialogueReveal()
    {
        if (AnonymousTrack05ResponsePending())
        {
            if (Time.unscaledTime < anonymousTrack05NextRevealAt) return;
            anonymousTrack05ResponseRevealCount++;
            anonymousTrack05NextRevealAt = Time.unscaledTime + .74f;
            phoneScroll = new Vector2(0f, 99999f);
            PlayReleaseSfx(releaseTickClip,
                .94f + anonymousTrack05ResponseRevealCount * .014f, .30f);
            if (!AnonymousTrack05ResponsePending())
                status = SettingsText("TRACK 05 // PRODUCTION BRIEF 已送达",
                    "TRACK 05 // PRODUCTION BRIEF RECEIVED");
            return;
        }

        if (!Track05ReviewPending() ||
            Time.unscaledTime < track05NextReviewRevealAt) return;
        track05ReviewRevealCount++;
        track05NextReviewRevealAt = Time.unscaledTime + .82f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .96f + track05ReviewRevealCount * .014f, .32f);
        if (Track05ReviewPending()) return;

        storyFlags.producerContact3Complete = true;
        feyaArrivalPending = true;
        // New TRACK 05 releases are already archived by GenerateRelease().
        // Preserve that actual mix/release score instead of replacing it with
        // the old Beat-demo score. The fallback only repairs legacy saves.
        if (!completedTasks[4])
        {
            completedTasks[4] = true;
            completedTaskAttempts[4]++;
            completedTaskVocalScores[4] = 0;
            completedTaskScores[4] = track05ReviewTier == 0 ? 88 :
                track05ReviewTier == 1 ? 72 : 55;
            completedTaskBeatScores[4] = completedTaskScores[4];
            completedTaskGrades[4] = track05ReviewTier == 0 ? "A" :
                track05ReviewTier == 1 ? "B" : "C";
        }
        completedTaskBossComments[4] = Loc(
            $"contact.unknown.track05.review.{track05ReviewTier}.3");
        completedTaskAudienceComments[4] = "";
        track05BeatActive = false;
        briefIndex = ChapterOneStoryPolicy.AuthoredBriefCount - 1;
        lyrics = SuggestedLyrics();
        // TRACK 05 leads directly into FEYA's return, which closes chapter
        // one. The old generic task pool must not surface a sixth brief here.
        taskUnread = false;
        contactsUnread = taskUnread || listenerContactNew || dissContactNew ||
                         producerContactUnread;
        phoneNotificationWasPending = false;
        status = SettingsText("TRACK 05 完成 // 陌生号码说明天会过来",
            "TRACK 05 COMPLETE // UNKNOWN IS COMING BY TOMORROW");
    }

    private bool AnonymousTrack05ResponsePending()
    {
        return anonymousTrack05DialogueStep > 0 &&
               anonymousTrack05ResponseRevealCount <
               AnonymousTrack05ResponseLines().Count;
    }

    private bool Track05ReviewPending()
    {
        return track05DemoSubmitted && track05ReviewRevealCount <
               Track05ReviewLines().Count;
    }

    private List<DjMikeChatLine> Track05ReviewLines()
    {
        var lines = new List<DjMikeChatLine>();
        if (!track05DemoSubmitted) return lines;
        const int branchCount = 4;
        for (var index = 0; index < branchCount; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = index == 1,
                text = Loc(
                    $"contact.unknown.track05.review.{track05ReviewTier}.{index}")
            });
        }
        for (var index = 0; index < 4; index++)
        {
            lines.Add(new DjMikeChatLine
            {
                mine = index == 2,
                text = Loc($"contact.unknown.track05.return.{index}")
            });
        }
        return lines;
    }

    private void ResetAnonymousTrack05Dialogue()
    {
        anonymousTrack05DialogueStep = 0;
        track05InvitePending = false;
        anonymousTrack05DialogueChoice = -1;
        anonymousTrack05ResponseRevealCount = 0;
        anonymousTrack05NextRevealAt = Time.unscaledTime + .34f;
        track05MissionAccepted = false;
        track05BeatActive = false;
        track05DemoSubmitted = false;
        track05First808Placed = false;
        track05ReviewRevealCount = 0;
        track05NextReviewRevealAt = 0f;
        track05ReviewTier = 2;
        track05SubmittedMelodyNotes = 0;
        storyFlags.producerContact3Complete = false;
        storyFlags.producerArrivalComplete = false;
        feyaArrivalPending = false;
        feyaArrivalActive = false;
        feyaArrivalPhase = 0;
        feyaArrivalDialogueIndex = 0;
        feyaArrivalChoice = -1;
        feyaArrivalPauseUntil = 0f;
        feyaArrivalLastVisibleCount = 0;
        ending.reunion = 0;
        ending.future = 0;
    }

    private void DrawTrack05MissionCard(Rect card)
    {
        var drawn = DrawPhoneInsetPanel(card,
            new Color(.048f, .032f, .061f), false, false);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f, 3f,
            drawn.height - 8f), whiteTexture);
        GUI.color = beatIce;
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 6f,
                drawn.width - 30f, 18f),
            "TRACK 05 // PRODUCTION BRIEF", phoneNavStyle);
        var briefStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.UpperLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 28f,
                drawn.width - 30f, 55f),
            SettingsText(
                "BUY: RARE 808 ONE-SHOT\nMAKE + MIX A NEW SONG\nINSERT 808, THEN RELEASE",
                "BUY: RARE 808 ONE-SHOT\nMAKE + MIX A NEW SONG\nINSERT 808, THEN RELEASE"),
            briefStyle);
        if (DrawPhoneActionButton(new Rect(drawn.x + 14f,
                drawn.yMax - 39f, drawn.width - 28f, 32f),
                SettingsText("接入任务 >", "ACCEPT TASK >"), true))
            AcceptTrack05808Task();
    }

    private string[] Track05RequirementLines()
    {
        var count = Mathf.Max(0, track05SubmittedMelodyNotes);
        var placementMet = track05ReviewTier == Track05EightOhEightPolicy.Good;
        var placementText = placementMet
            ? SettingsText($"808 放置有效 · 共 {count} 次",
                $"808 PLACEMENT PASSED · {count} HIT(S)")
            : track05ReviewTier == Track05EightOhEightPolicy.TooMany
                ? SettingsText($"808 使用过多 · 共 {count} 次 · 要求 1–4",
                    $"TOO MANY 808 HITS · {count} · NEED 1–4")
                : SettingsText($"808 落点过密或重叠 · 共 {count} 次",
                    $"808 HITS TOO CLOSE OR STACKED · {count} TOTAL");
        return new[]
        {
            "✓ " + SettingsText("新成品已完成并发布",
                "NEW MASTER COMPLETED AND RELEASED"),
            (count > 0 ? "✓ " : "× ") + SettingsText(
                $"成品包含 RARE 808 // F · {count} 次",
                $"MASTER CONTAINS RARE 808 // F · {count} HIT(S)"),
            (placementMet ? "✓ " : "× ") + placementText,
            "• " + SettingsText("歌词、录音与最终评分不参与判定",
                "LYRICS, RECORDING, AND FINAL SCORE ARE NOT JUDGED")
        };
    }

    private void DrawTrack05ResultCard(Rect card)
    {
        var passed = track05ReviewTier == Track05EightOhEightPolicy.Good;
        var grade = completedTaskGrades != null &&
                    completedTaskGrades.Length > 4 &&
                    !string.IsNullOrWhiteSpace(completedTaskGrades[4])
            ? completedTaskGrades[4]
            : track05ReviewTier == Track05EightOhEightPolicy.Good ? "A" :
                track05ReviewTier == Track05EightOhEightPolicy.TooMany
                    ? "B" : "C";
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f),
            false, false);
        GUI.color = passed ? acid : warning;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText("任务结算 // TRACK 05", "JOB RESULT // TRACK 05"),
            titleStyle);
        GUI.color = passed ? acid : beatRose;
        GUI.Label(new Rect(card.x + 16f, card.y + 32f, 120f, 25f),
            SettingsText($"最终评级 {grade}", $"FINAL GRADE {grade}"),
            titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            passed ? SettingsText("落点有效", "PLACEMENT PASSED") :
                track05ReviewTier == Track05EightOhEightPolicy.TooMany
                    ? SettingsText("808 使用过多", "TOO MANY 808 HITS")
                    : SettingsText("808 落点重叠", "808 HITS STACKED"),
            phoneNavStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        DrawMissionResultRequirementLines(card, Track05RequirementLines());
    }

    private void AcceptTrack05808Task()
    {
        PlayDialogueChoiceConfirm();
        track05MissionAccepted = true;
        track05BeatActive = false;
        track05DemoSubmitted = false;
        track05First808Placed = false;
        briefIndex = 4;
        // This is an open-production lesson: keep the player's current draft
        // and library intact instead of provisioning a dedicated Beat scene.
        sfxSamplerUnlocked = true;
        ResetSfxSamplerStudioDevicePosition();
        phoneOpen = false;
        selectedPublisher = -1;
        stage = Stage.Brief;
        freeSessionMode = false;
        // TRACK 05 has no task-lyric mode. Drop any stale task-mode selection
        // from a previous job so the lyric console re-picks and offers only
        // free mode (this also avoids rebuilding the previous job's theme).
        firstChapterLyricModeSelection = -1;
        ResetLyricBuilderSession();
        studioTaskAccepted = true;
        chapterOneFlowDirectEntry = false;
        studioToast = SettingsText("任务已接入 · 已显示在主页任务栏",
            "TASK ACCEPTED · NOW SHOWN ON THE STUDIO TASK BAR");
        studioToastUntil = Time.unscaledTime + 3.2f;
        SaveCareerProgress();
        SetBeatBossFeedback(SettingsText(
            "TRACK 05：买一个 808，做完混音后把它放到该落下的地方。",
            "TRACK 05: BUY AN 808, FINISH A MIX, THEN PLACE IT WHERE IT SHOULD HIT."));
        status = SettingsText(
            "TRACK 05 // 任务已接受 · 去商店购买 RARE 808 // F 单发",
            "TRACK 05 // ACCEPTED · BUY RARE 808 // F ONE-SHOT IN THE STORE");
    }

    private void CompleteTrack05808Release(MusicFileData master)
    {
        if (!IsTaskReleaseRoute() || !track05MissionAccepted ||
            track05DemoSubmitted || master == null)
            return;
        var required808Id = Track05Required808MusicFileId();
        var placements = master.sfxPlacements == null
            ? new List<float>()
            : master.sfxPlacements
                .Where(item => item != null &&
                               item.sfxFileId == required808Id)
                .Select(item => item.timeNormalized)
                .ToList();
        // Retain the existing serialized integer slot for save compatibility;
        // it now records the number of Rare 808 placements in the master.
        track05SubmittedMelodyNotes = placements.Count;
        track05ReviewTier = Track05EightOhEightPolicy.Evaluate(placements);
        track05MissionAccepted = false;
        track05BeatActive = false;
        track05DemoSubmitted = true;
        track05ReviewRevealCount = 0;
        track05NextReviewRevealAt = Time.unscaledTime + .92f;
        anonymousContactUnread = true;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private string AnonymousIncomingMessage()
    {
        return Loc(anonymousTrack05Unlocked
            ? "contact.unknown.track05.opening.0"
            : anonymousHeartbreakJokeUnlocked
            ? "contact.unknown.heartbreak.opening"
            : "contact.unknown.opening.0");
    }

    private string AnonymousContactPreview()
    {
        if (anonymousTrack05Unlocked)
            return Loc(storyFlags.producerContact3Complete
                ? "contact.unknown.track05.return.3"
                : track05DemoSubmitted
                    ? "contact.unknown.track05.demo"
                    : "contact.unknown.track05.opening.0");
        if (anonymousHeartbreakJokeUnlocked)
            return Loc(storyFlags.producerContact2Complete
                ? "contact.unknown.heartbreak.merge.7"
                : "contact.unknown.heartbreak.opening");
        return Loc(storyFlags.producerContact1Complete
            ? "contact.unknown.merge.3"
            : "contact.unknown.opening.0");
    }

    private void DrawHeartbreakInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        RepairInvalidHeartbreakDialogueState();
        var review = HeartbreakReviewExists();
        if (review)
        {
            UpdateHeartbreakReviewReveal();
            if (HeartbreakReviewComplete())
                CompleteHeartbreakReviewReward();
        }
        else UpdateHeartbreakDialogueReveal();
        var conversation = BuildHeartbreakConversation();
        var waitingForReply = review
            ? HeartbreakReviewSequencePending()
            : HeartbreakResponsePending();
        var optionsVisible = review
            ? HeartbreakReviewOptionsVisible()
            : heartbreakDialogueStep < 4 && !waitingForReply;
        DrawPhoneBranchTranscript(phone, contentX, contentWidth, conversation,
            ListenerContactIndex);

        if (waitingForReply)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), PublisherName(ListenerContactIndex));
            return;
        }

        if (optionsVisible)
        {
            var options = review
                ? HeartbreakReviewReplyOptions()
                : HeartbreakReplyOptions(heartbreakDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                if (review)
                    SelectHeartbreakReviewReply(option,
                        options[option].tone);
                else
                    SelectHeartbreakReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (review)
            DrawHeartbreakMissionResultCard(new Rect(contentX,
                phone.y + 489f, contentWidth, 152f));
        else if (HeartbreakIntroComplete())
            DrawHeartbreakMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 136f), NextAvailableTaskForPublisher(
                    ListenerContactIndex));
    }

    private int phoneBranchScrollContact = -1;
    private float phoneBranchMaxScroll;
    private int phoneConversationBottomTarget = -1;

    private void SetPhoneConversationInitialScroll(int contact,
        bool openAtBottom)
    {
        phoneConversationBottomTarget = openAtBottom ? contact : -1;
        phoneScroll = openAtBottom
            ? new Vector2(0f, 99999f)
            : Vector2.zero;
    }

    private void ApplyPhoneConversationInitialScroll()
    {
        if (phoneConversationBottomTarget < 0) return;
        if (phoneConversationBottomTarget == selectedPublisher)
            phoneScroll = new Vector2(0f, 99999f);
        phoneConversationBottomTarget = -1;
    }

    private void PreparePhoneBranchScroll(int contact, float maxScroll)
    {
        maxScroll = Mathf.Max(0f, maxScroll);
        // Compare against the OLD content extent before appending messages.
        // Reading history preserves its pixel offset; reaching the bottom
        // resumes following. Selecting a reply still explicitly jumps down.
        if (phoneBranchScrollContact == contact &&
            activeVerticalScrollbarControl == 0 &&
            phoneScroll.y >= phoneBranchMaxScroll - 2f)
            phoneScroll.y = maxScroll;
        phoneBranchScrollContact = contact;
        phoneBranchMaxScroll = maxScroll;
    }

    private void DrawPhoneBranchTranscript(Rect phone, float contentX,
        float contentWidth, List<DjMikeChatLine> conversation, int contact)
    {
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            if (conversation[index].startsNewConversation)
                viewHeight += PhoneConversationDividerHeight;
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        PreparePhoneBranchScroll(contact, viewHeight - viewport.height);
        // Reserve the scrollbar ID before the variable number of message
        // labels; appending a bubble must not invalidate an active drag.
        var scrollbarControl = GUIUtility.GetControlID(
            "ShowMeTheRap.PhoneBranchScrollbar".GetHashCode(),
            FocusType.Passive, viewport);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.startsNewConversation)
            {
                DrawPhoneConversationDivider(messageY, viewWidth);
                messageY += PhoneConversationDividerHeight;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    contact, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight,
            scrollbarControl);
    }

    private const float PhoneConversationDividerHeight = 34f;

    private void DrawPhoneConversationDivider(float y, float viewWidth)
    {
        var label = Loc("phone.chat.new_conversation");
        var labelWidth = Mathf.Min(154f, viewWidth * .52f);
        var lineWidth = Mathf.Max(8f, (viewWidth - labelWidth) * .5f - 8f);
        var lineY = y + 13f;
        GUI.color = new Color(.43f, .23f, .54f, .72f);
        GUI.DrawTexture(new Rect(6f, lineY, lineWidth, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(viewWidth - lineWidth - 6f, lineY,
            lineWidth, 1f), whiteTexture);
        GUI.color = beatLavender;
        var dividerStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect((viewWidth - labelWidth) * .5f, y,
            labelWidth, 27f), label, dividerStyle);
        GUI.color = Color.white;
    }

    private List<DjMikeChatLine> BuildHeartbreakConversation()
    {
        var result = new List<DjMikeChatLine>
        {
            new DjMikeChatLine { text = SettingsText(
                "你们接受点歌吗？", "YOU GUYS TAKE REQUESTS?") }
        };
        if (heartbreakDialogueStep <= 0) return result;
        AddHeartbreakChoice(result, 0);
        var firstResponse = HeartbreakResponseLines(0,
            heartbreakDialogueChoices[0]);
        AddRevealedDjMikeLines(result, firstResponse,
            heartbreakDialogueStep == 1
                ? heartbreakDialogueRevealCount : firstResponse.Count);

        if (heartbreakDialogueStep <= 1) return result;
        AddHeartbreakChoice(result, 1);
        var secondResponse = HeartbreakResponseLines(1,
            heartbreakDialogueChoices[1]);
        AddRevealedDjMikeLines(result, secondResponse,
            heartbreakDialogueStep == 2
                ? heartbreakDialogueRevealCount : secondResponse.Count);

        if (heartbreakDialogueStep <= 2) return result;
        AddHeartbreakChoice(result, 2);
        var thirdResponse = HeartbreakResponseLines(2,
            heartbreakDialogueChoices[2]);
        AddRevealedDjMikeLines(result, thirdResponse,
            heartbreakDialogueStep == 3
                ? heartbreakDialogueRevealCount : thirdResponse.Count);

        if (heartbreakDialogueStep <= 3) return result;
        AddHeartbreakChoice(result, 3);
        AddRevealedDjMikeLines(result,
            HeartbreakResponseLines(3, heartbreakDialogueChoices[3]),
            heartbreakDialogueRevealCount);
        AppendHeartbreakReviewConversation(result);
        return result;
    }

    private void AddHeartbreakChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = heartbreakDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = HeartbreakReplyOptions(step)[choice].text
        });
    }

    private List<DjMikeChatLine> HeartbreakResponseLines(int step, int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false, "没什么钱。", "DON'T HAVE MUCH.");
                AddDjMikeLine(lines, true, "那主要看故事。",
                    "THEN I MAINLY CARE ABOUT THE STORY.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false, "……那可能找对人了。",
                    "...THEN I MIGHT BE IN THE RIGHT PLACE.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "行。\n那我尽量说得值得已读。",
                    "ALRIGHT.\nI'LL TRY TO MAKE IT WORTH READING.");
            }
            AddDjMikeLine(lines, false,
                "我跟一个人在一起四年。\n上周分了。",
                "I WAS WITH SOMEONE FOR FOUR YEARS.\nWE BROKE UP LAST WEEK.");
            AddDjMikeLine(lines, false,
                "她走的时候什么都带走了。",
                "SHE TOOK EVERYTHING WHEN SHE LEFT.");
            return lines;
        }

        if (step == 1)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "我本来也这么想。\n但她东西没了以后——\n房间反而到处都是她。",
                    "THAT'S WHAT I THOUGHT.\nBUT AFTER ALL HER STUFF WAS GONE—\nSOMEHOW SHE WAS STILL EVERYWHERE.");
                AddDjMikeLine(lines, true,
                    "这句比你前面的强。",
                    "THAT LINE'S BETTER THAN EVERYTHING YOU SAID BEFORE.");
                AddDjMikeLine(lines, false,
                    "……你现在是在挑歌词？",
                    "...ARE YOU PICKING OUT LYRICS RIGHT NOW?");
                AddDjMikeLine(lines, true, "职业病。",
                    "OCCUPATIONAL HAZARD.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "不然呢？\n要我从第一次见面开始讲？",
                    "WHAT ELSE DO YOU WANT?\nYOU WANT ME TO START FROM THE DAY WE MET?");
                AddDjMikeLine(lines, true,
                    "别。\n歌没那么长。",
                    "DON'T.\nSONG AIN'T THAT LONG.");
                AddDjMikeLine(lines, false,
                    "你这人一直这样？", "YOU ALWAYS LIKE THIS?");
                AddDjMikeLine(lines, true,
                    "按字收费。", "I CHARGE BY THE WORD.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "……不知道。\n可能就剩一堆想删又没删的东西。",
                    "...I DON'T KNOW.\nGUESS A BUNCH OF STUFF I KEEP MEANING TO DELETE.");
                AddDjMikeLine(lines, true,
                    "那就有东西写了。", "NOW WE GOT SOMETHING TO WRITE ABOUT.");
            }
            AddDjMikeLine(lines, false,
                "其实我不是想让你写她。",
                "I DON'T REALLY WANT YOU TO WRITE ABOUT HER.");
            AddDjMikeLine(lines, false,
                "我想写那种……\n\n人已经走了，\n但生活里到处还是她的感觉。",
                "I WANT THAT FEELING WHEN...\n\nSOMEONE'S GONE,\nBUT SOMEHOW THEY'RE STILL EVERYWHERE.");
            return lines;
        }

        if (step == 2 && choice == 0)
        {
            AddDjMikeLine(lines, false, "所以，能做？",
                "SO, CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        else if (step == 2 && choice == 1)
        {
            AddDjMikeLine(lines, false, "……我刚失恋。",
                "...I JUST GOT DUMPED.");
            AddDjMikeLine(lines, true, "所以我忍到现在。",
                "THAT'S WHY I HELD BACK THIS LONG.");
            AddDjMikeLine(lines, false, "所以，能做吗？",
                "SO, CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        else if (step == 2)
        {
            AddDjMikeLine(lines, false,
                "我刚才是在讲四年的人生。",
                "I WAS TALKING ABOUT FOUR YEARS OF MY LIFE.");
            AddDjMikeLine(lines, true, "现在是三行。",
                "NOW IT'S THREE LINES.");
            AddDjMikeLine(lines, false, "……能做吗？",
                "...CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        if (step == 2)
        {
            AddDjMikeLine(lines, false, "还有一个要求。",
                "ONE MORE THING.");
            AddDjMikeLine(lines, false, "人声别太干净。",
                "DON'T MAKE THE VOCAL TOO CLEAN.");
            AddDjMikeLine(lines, true, "什么叫别太干净？",
                "WHAT DO YOU MEAN, NOT TOO CLEAN?");
            AddDjMikeLine(lines, false, "我不知道怎么说。",
                "I DON'T KNOW HOW TO PUT IT.");
            AddDjMikeLine(lines, false,
                "就是……别像一个正常人在正常唱歌。",
                "JUST... DON'T MAKE IT SOUND LIKE A NORMAL PERSON SINGING NORMALLY.");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "我已经尽量说人话了。",
                "I'M EXPLAINING IT AS NORMALLY AS I CAN.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "像凌晨两点还没睡的人。",
                "LIKE SOMEONE WHO'S STILL AWAKE AT TWO IN THE MORNING.");
        }
        else
        {
            AddDjMikeLine(lines, false, "对。", "YEAH.");
            AddDjMikeLine(lines, false, "最好像声音也分手了。",
                "LIKE THE VOICE GOT DUMPED TOO.");
        }
        AddDjMikeLine(lines, false, "有点失真，有点碎。别太严重。",
            "A LITTLE DISTORTED. A LITTLE BROKEN. DON'T OVERDO IT.");
        AddDjMikeLine(lines, false, "但我不想听起来像在录遗言。",
            "BUT I DON'T WANT IT TO SOUND LIKE A LAST MESSAGE.");
        return lines;
    }

    private DjMikeReplyOption[] HeartbreakReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "看预算。", "DEPENDS ON THE BUDGET."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "看病不接。", "WE DON'T DO THERAPY."),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "你先说，我再决定已不已读。",
                    "TALK FIRST. I'LL DECIDE IF I SAW IT.")
            };
        if (step == 1)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "挺彻底。", "CLEAN BREAK."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "四年就剩这几句话？",
                    "FOUR YEARS, AND THAT'S ALL YOU GOT?"),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "那你还剩什么？", "SO WHAT'D SHE LEAVE YOU WITH?")
            };
        if (step == 2)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "这个能写。", "I CAN WORK WITH THAT."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "终于说到重点了。", "FINALLY. THAT'S THE POINT."),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "早这么说能省不少字。",
                    "COULD'VE SAVED US A LOT OF WORDS.")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "你要求还挺具体。", "THAT'S PRETTY SPECIFIC."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "那要像什么？", "WHAT SHOULD IT SOUND LIKE?"),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "坏一点？", "A LITTLE BROKEN?")
        };
    }

    private void SelectHeartbreakReply(int option, ProtagonistReplyTone tone)
    {
        if (heartbreakDialogueStep < 0 || heartbreakDialogueStep >= 4) return;
        PlayDialogueChoiceConfirm();
        heartbreakDialogueChoices[heartbreakDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        heartbreakDialogueStep++;
        heartbreakDialogueRevealCount = 0;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("@凌晨两点在线正在输入……",
            "@OnlineAt2AM IS TYPING...");
    }

    private void UpdateHeartbreakDialogueReveal()
    {
        if (Event.current != null && Event.current.type != EventType.Layout) return;
        if (!HeartbreakResponsePending() ||
            Time.unscaledTime < heartbreakDialogueNextRevealAt)
            return;
        heartbreakDialogueRevealCount++;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .78f;
        PlayReleaseSfx(releaseTickClip,
            .94f + heartbreakDialogueRevealCount * .018f, .30f);
        if (HeartbreakResponsePending()) return;
        status = heartbreakDialogueStep >= 4
            ? SettingsText("新点歌已送达：HEARTBREAK",
                "NEW REQUEST RECEIVED: HEARTBREAK")
            : SettingsText("@凌晨两点在线等你回答。",
                "@OnlineAt2AM IS WAITING.");
    }

    private bool HeartbreakIntroComplete()
    {
        return HeartbreakDialogueStateIsValid() &&
               heartbreakDialogueStep >= 4 && !HeartbreakResponsePending();
    }

    private bool HeartbreakDialogueStateIsValid()
    {
        if (heartbreakDialogueStep < 0 || heartbreakDialogueStep > 4)
            return false;
        for (var step = 0; step < heartbreakDialogueStep; step++)
        {
            if (step >= heartbreakDialogueChoices.Length ||
                heartbreakDialogueChoices[step] < 0 ||
                heartbreakDialogueChoices[step] > 2)
                return false;
        }
        return true;
    }

    private void RepairInvalidHeartbreakDialogueState()
    {
        if (!dissStoryComplete || completedTasks == null ||
            completedTasks.Length <= 3 || completedTasks[3] ||
            HeartbreakDialogueStateIsValid())
            return;

        ResetHeartbreakDialogue();
        briefIndex = 3;
        listenerContactNew = true;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        status = SettingsText(
            "@凌晨两点在线发来了新的点歌请求。",
            "@OnlineAt2AM SENT A NEW REQUEST.");
    }

    private bool HeartbreakResponsePending()
    {
        if (heartbreakDialogueStep <= 0) return false;
        return heartbreakDialogueRevealCount <
               HeartbreakResponseLines(heartbreakDialogueStep - 1,
                   heartbreakDialogueChoices[heartbreakDialogueStep - 1]).Count;
    }

    private void ResetHeartbreakDialogue()
    {
        heartbreakDialogueStep = 0;
        for (var index = 0; index < heartbreakDialogueChoices.Length; index++)
            heartbreakDialogueChoices[index] = -1;
        heartbreakDialogueRevealCount = 0;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .34f;
    }

    private void DrawHeartbreakMissionCard(Rect card, int job)
    {
        var enabled = job == 3;
        DrawPhoneInsetPanel(card,
            enabled ? new Color(.065f, .035f, .072f) :
                new Color(.025f, .023f, .032f), false, false);
        GUI.color = enabled ? beatRose : new Color(.25f, .23f, .29f);
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var requestTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var requestBodyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = enabled ? beatRose : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText("新任务 // HEARTBREAK · 失恋",
                "NEW REQUEST // HEARTBREAK"), requestTitleStyle);
        GUI.color = enabled ? Color.white : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 16f, card.y + 31f,
                card.width - 32f, 20f),
            SettingsText("人走了。有些东西还留在原地。",
                "SOMEONE LEFT. SOME THINGS STAYED BEHIND."),
            requestBodyStyle);
        GUI.color = enabled ? beatIce : new Color(.32f, .31f, .36f);
        GUI.Label(new Rect(card.x + 16f, card.y + 52f,
                card.width - 32f, 18f),
            SettingsText("失去 // 回忆 // 放下",
                "LOSS // MEMORY // LETTING GO"), requestBodyStyle);
        GUI.color = enabled ? acid : new Color(.34f, .33f, .39f);
        GUI.Label(new Rect(card.x + 16f, card.y + 69f,
                card.width - 32f, 15f),
            SettingsText("特殊要求", "SPECIAL REQUEST"),
            requestBodyStyle);
        GUI.color = enabled ? Color.white : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 16f, card.y + 84f,
                card.width - 32f, 16f),
            SettingsText("让人声产生失真效果",
                "GIVE THE VOCAL A DISTORTED TEXTURE"), requestBodyStyle);
        GUI.color = Color.white;
        GUI.enabled = enabled;
        if (DrawPhoneActionButton(new Rect(card.x + 14f, card.y + 99f,
                card.width - 28f, 33f),
                SettingsText("接入任务 >", "ACCEPT TASK >"), true))
            AcceptPhoneTaskToStudio(3);
        GUI.enabled = true;
    }

    private void DrawBossDreamInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateDreamDialogueReveal();
        var conversation = BuildBossDreamConversation();
        var sequencePending = DreamDialogueSequencePending();
        var showFirstChoices = dreamDialogueStep == 0;
        var showSecondChoices = dreamDialogueStep == 1 && !sequencePending;
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            if (conversation[index].startsNewConversation)
                viewHeight += PhoneConversationDividerHeight;
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.startsNewConversation)
            {
                DrawPhoneConversationDivider(messageY, viewWidth);
                messageY += PhoneConversationDividerHeight;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    0, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (sequencePending)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), SettingsText("老板", "BOSS"));
            return;
        }

        if (showFirstChoices || showSecondChoices)
        {
            var options = DreamReplyOptions(showFirstChoices ? 0 : 1);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                SelectDreamReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (DreamIntroComplete())
        {
            var job = NextAvailableTaskForPublisher(0);
            DrawPhoneContactMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f), job);
        }
    }

    private void DrawPhoneTypingIndicator(Rect rect, string speaker)
    {
        DrawPhoneInsetPanel(rect, new Color(.045f, .036f, .060f),
            false, false);
        var dots = new string('.', 1 +
            Mathf.FloorToInt(Time.unscaledTime * 4f) % 3);
        GUI.color = beatLavender;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 4f,
                rect.width - 28f, rect.height - 8f),
            SettingsText($"{speaker} 正在输入{dots}",
                $"{speaker} IS TYPING{dots}"), phoneNavStyle);
        GUI.color = Color.white;
    }

    private List<DjMikeChatLine> BuildBossDreamConversation()
    {
        var result = new List<DjMikeChatLine>();
        var oldMessages = publisherChatMessages[0];
        for (var index = 0; index < oldMessages.Length; index++)
        {
            var split = oldMessages[index].IndexOf('|');
            result.Add(new DjMikeChatLine
            {
                mine = oldMessages[index].StartsWith("ME|",
                    StringComparison.Ordinal),
                text = Loc(oldMessages[index].Substring(split + 1))
            });
        }
        var dreamConversation = new List<DjMikeChatLine>();
        AddDjMikeLine(dreamConversation, false,
            "居然真有人听。",
            "SOMEHOW, PEOPLE ARE ACTUALLY LISTENING.");
        AppendPhoneConversation(result, dreamConversation);
        if (dreamDialogueStep <= 0) return result;
        AddDreamChoice(result, 0);
        var firstSequence = DreamFirstResponseLines(dreamDialogueChoices[0]);
        AddRevealedDreamLines(result, firstSequence,
            dreamDialogueStep == 1 ? dreamDialogueRevealCount : firstSequence.Count);
        if (dreamDialogueStep <= 1) return result;
        AddDreamChoice(result, 1);
        var secondSequence = DreamSecondResponseLines(dreamDialogueChoices[1]);
        AddRevealedDreamLines(result, secondSequence, dreamDialogueRevealCount);
        return result;
    }

    private void AddDreamChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = dreamDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = DreamReplyOptions(step)[choice].text
        });
    }

    private static void AddRevealedDreamLines(List<DjMikeChatLine> target,
        List<DjMikeChatLine> source, int count)
    {
        for (var index = 0; index < Mathf.Min(count, source.Count); index++)
            target.Add(source[index]);
    }

    private List<DjMikeChatLine> DreamFirstResponseLines(int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "我这是在夸你。",
                "THAT WAS A COMPLIMENT.");
            AddDjMikeLine(lines, true, "听着不像。", "WORK ON IT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "几百个人一起手滑？",
                "A FEW HUNDRED MISCLICKS?");
            AddDjMikeLine(lines, true, "互联网很危险。",
                "INTERNET'S A DANGEROUS PLACE.");
        }
        else
        {
            AddDjMikeLine(lines, false, "你就没什么感觉？",
                "YOU DON'T FEEL ANYTHING?");
            AddDjMikeLine(lines, true, "有。", "I DO.");
            AddDjMikeLine(lines, false, "什么？", "WHAT?");
            AddDjMikeLine(lines, true, "播放量还能再高点。",
                "NUMBERS COULD BE HIGHER.");
        }
        AddDjMikeLine(lines, false, "行。\n那我问你个事。",
            "ALRIGHT.\nLEMME ASK YOU SOMETHING.");
        AddDjMikeLine(lines, false,
            "假如这事真让你做起来了——\n你想走到哪？",
            "SAY THIS ACTUALLY WORKS OUT—\nHOW FAR YOU TRYNA TAKE IT?");
        return lines;
    }

    private List<DjMikeChatLine> DreamSecondResponseLines(int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "你现在才刚从地下室起步。",
                "YOU'RE LITERALLY STARTING FROM A BASEMENT.");
            AddDjMikeLine(lines, true, "所以只能往上。",
                "EXACTLY. ONLY WAY IS UP.");
            AddDjMikeLine(lines, false, "……行。", "...ALRIGHT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "这就叫梦想？",
                "THAT'S YOUR DREAM?");
            AddDjMikeLine(lines, true, "你先看看房租。",
                "YOU SEEN RENT LATELY?");
            AddDjMikeLine(lines, false, "有道理。", "FAIR.");
        }
        else
        {
            AddDjMikeLine(lines, false, "楼上是牙医。",
                "UPSTAIRS IS A DENTIST.");
            AddDjMikeLine(lines, true, "至少有窗。", "THEY GOT WINDOWS.");
            AddDjMikeLine(lines, false, "你的梦想挺具体。",
                "WEIRDLY SPECIFIC DREAM.");
        }
        AddDjMikeLine(lines, false, "行。\n别跟我吹了。",
            "ALRIGHT.\nQUIT TALKING.");
        AddDjMikeLine(lines, false, "写进歌里。", "PUT IT IN A TRACK.");
        AddDjMikeLine(lines, false, "这次做首 Trap。",
            "THIS TIME, MAKE IT TRAP.");
        AddDjMikeLine(lines, true, "怎么才算 Trap？",
            "WHAT MAKES IT TRAP?");
        AddDjMikeLine(lines, false, "先从 Beat 挑。",
            "START WITH THE BEAT.");
        AddDjMikeLine(lines, false,
            "商店里的东西都有风格标签。\n找标着 Trap 的。",
            "EVERYTHING IN THE SHOP HAS A STYLE TAG.\nFIND SOMETHING MARKED TRAP.");
        AddDjMikeLine(lines, true, "照标签买就行？",
            "SO I JUST BUY THE TAG?");
        AddDjMikeLine(lines, false, "至少不会做成爵士。",
            "AT LEAST YOU WON'T MAKE JAZZ.");
        AddDjMikeLine(lines, true, "要求还挺多。",
            "THAT'S A LOT OF RULES.");
        AddDjMikeLine(lines, false, "现在才一个。",
            "THAT'S ONE.");
        return lines;
    }

    private DjMikeReplyOption[] DreamReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "注意措辞。", "WATCH YOUR TONE."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "他们可能手滑了。", "COULD'VE BEEN A MISCLICK."),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "然后呢？", "AND?")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Savage,
                "最高点。", "ALL THE WAY TO THE TOP."),
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "先搬出地下室。", "OUTTA THIS BASEMENT FIRST."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "楼上。", "UPSTAIRS.")
        };
    }

    private void SelectDreamReply(int option, ProtagonistReplyTone tone)
    {
        if (dreamDialogueStep < 0 || dreamDialogueStep >= 2) return;
        PlayDialogueChoiceConfirm();
        dreamDialogueChoices[dreamDialogueStep] = option;
        // The first reply contributes to the protagonist's conversational
        // personality. The second reply is stored separately as ambition and
        // must not distort the deadpan/weird/savage profile.
        if (dreamDialogueStep == 0)
        {
            if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
            else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
            else protagonistSavage++;
        }
        if (dreamDialogueStep == 1)
        {
            dreamAmbitionChoice = option == 0 ? DreamAmbitionChoice.Top :
                option == 1 ? DreamAmbitionChoice.LeaveBasement :
                DreamAmbitionChoice.Upstairs;
            DemoPreferences.SaveDreamAmbitionChoice((int)dreamAmbitionChoice);
        }
        dreamDialogueStep++;
        dreamDialogueRevealCount = 0;
        dreamDialogueNextRevealAt = Time.unscaledTime +
            (dreamDialogueStep == 2 && option == 0 ? 1f : .62f);
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("老板正在输入……", "BOSS IS TYPING...");
    }

    private void PlayDialogueChoiceConfirm()
    {
        StopUiButtonSfxLayer();
        if (dialogueChoiceConfirmClip == null)
            dialogueChoiceConfirmClip = Resources.Load<AudioClip>(
                "Audio/UI/DialogueChoiceConfirm");
        PlayReleaseSfx(dialogueChoiceConfirmClip, 1f, .78f);
    }

    private void UpdateDreamDialogueReveal()
    {
        if (dreamDialogueStep <= 0 || !DreamDialogueSequencePending() ||
            Time.unscaledTime < dreamDialogueNextRevealAt)
            return;
        dreamDialogueRevealCount++;
        dreamDialogueNextRevealAt = Time.unscaledTime +
            (dreamDialogueStep == 1 ? .68f : .72f);
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip, .92f + dreamDialogueRevealCount * .025f,
            .30f);
        if (DreamDialogueSequencePending()) return;
        if (dreamDialogueStep == 2)
        {
            taskUnread = true;
            contactsUnread = true;
            PlayReleaseSfx(releaseRewardClip, 1.08f, .72f);
            status = SettingsText("NEW TRACK // DREAM // 梦想",
                "NEW TRACK // DREAM");
        }
        else
        {
            status = SettingsText("老板等你回答。", "BOSS IS WAITING.");
        }
    }

    private bool DreamDialogueSequencePending()
    {
        if (dreamDialogueStep == 1)
            return dreamDialogueRevealCount <
                   DreamFirstResponseLines(dreamDialogueChoices[0]).Count;
        if (dreamDialogueStep == 2)
            return dreamDialogueRevealCount <
                   DreamSecondResponseLines(dreamDialogueChoices[1]).Count;
        return false;
    }

    private bool DreamIntroComplete()
    {
        return dreamDialogueStep >= 2 && !DreamDialogueSequencePending();
    }

    private bool DreamAssignmentUnlocked()
    {
        return ChapterOneStoryPolicy.CanDispatchDream(
            CurrentChapterOneStoryProgress());
    }

    private bool DreamMessagePending()
    {
        return DreamAssignmentUnlocked() && !DreamIntroComplete();
    }

    private string PhoneMissionSummary(int job)
    {
        if (job == 0)
            return Loc("phone.contact.job.still_alive");
        if (job == 1)
            return Loc("phone.contact.job.street_story");
        if (job == 2)
            return SettingsText("主题 // DREAM\n指定风格 // TRAP\n" +
                                RequiredMusicStyleIntroduction(job),
                "THEME // DREAM\nREQUIRED STYLE // TRAP\n" +
                RequiredMusicStyleIntroduction(job));
        if (job == 3)
            return SettingsText(
                "主题 // HEARTBREAK\n特殊要求 // 让人声产生失真效果",
                "THEME // HEARTBREAK\nSPECIAL REQUEST // DISTORT THE VOCAL");
        return BriefDescriptionAt(job);
    }

    private string RequiredMusicStyleIntroduction(int job)
    {
        switch (job)
        {
            case 2:
                return SettingsText(
                    "风格速写 // 重 808 · 快速 HI-HAT · 稀疏暗旋律",
                    "STYLE SNAPSHOT // HEAVY 808S · FAST HI-HATS · SPARSE DARK MELODY");
            default:
                return "";
        }
    }

    private void DrawPhoneMissionCassette(Rect rect, bool enabled)
    {
        var edge = enabled ? beatLavender : new Color(.20f, .18f, .23f);
        GUI.color = new Color(.012f, .010f, .018f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = edge;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), whiteTexture);
        var tape = new Rect(rect.x + 9f, rect.y + 14f, rect.width - 18f,
            rect.height - 25f);
        GUI.color = enabled ? new Color(.19f, .10f, .25f) :
            new Color(.055f, .050f, .065f);
        GUI.DrawTexture(tape, whiteTexture);
        GUI.color = enabled ? beatRose : new Color(.19f, .17f, .21f);
        GUI.DrawTexture(new Rect(tape.x + 6f, tape.y + 6f,
            tape.width - 12f, 4f), whiteTexture);
        for (var reel = 0; reel < 2; reel++)
        {
            var center = new Vector2(tape.x + 13f + reel * (tape.width - 26f),
                tape.y + 21f);
            GUI.color = new Color(.035f, .030f, .043f);
            GUI.DrawTexture(new Rect(center.x - 7f, center.y - 7f, 14f, 14f),
                whiteTexture);
            GUI.color = enabled ? beatIce : new Color(.18f, .17f, .20f);
            GUI.DrawTexture(new Rect(center.x - 2f, center.y - 2f, 4f, 4f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private bool dissProgramDossierPending;

    private void DrawDissContactChat(Rect phone)
    {
        if (OddOneDissUnlocked)
        {
            if (PrepareOddOneOpponent())
                SaveCareerProgress();
        }
        else if (!specialDissActive && !dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        RefreshDissWeaknessDisplayData();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 106f, 92f, 34f),
                Loc("phone.contact.back")))
        {
            if (oddOneDossierPending)
            {
                oddOneDossierPending = false;
                phoneAppPage = 8;
                selectedPublisher = -1;
                phoneScroll = Vector2.zero;
                status = SettingsText("下注仍已锁定。", "BET REMAINS LOCKED.");
                return;
            }
            if (dissProgramDossierPending)
            {
                // Return to the invitation so the player can reconsider instead
                // of losing the still-pending story event in an unavailable contact.
                dissProgramDossierPending = false;
                phoneScroll = Vector2.zero;
                return;
            }
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        DrawDissAvatar(new Rect(contentX + 102f, phone.y + 104f, 54f, 54f), false);
        GUI.Label(new Rect(contentX + 166f, phone.y + 103f, contentWidth - 166f, 30f),
            Loc("contact.diss.name"), phoneContactNameStyle);
        var contactMetaStyle = new GUIStyle(smallStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 11,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(contentX + 166f, phone.y + 134f, contentWidth - 166f, 46f),
            Loc("contact.diss.role"), contactMetaStyle);

        var messagePanel = new Rect(contentX, phone.y + 188f, contentWidth, 103f);
        DrawPhoneInsetPanel(messagePanel, new Color(.055f, .026f, .045f), false, false);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(messagePanel.x + 3f, messagePanel.y + 3f, 3f,
            messagePanel.height - 6f), whiteTexture);
        GUI.color = Color.white;
        var dissRulesStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var showOddOneBetTip = OddOneDissUnlocked && !oddOneBetLocked &&
                               !oddOneDossierPending;
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 10f,
                messagePanel.width - 36f,
                showOddOneBetTip ? 62f : messagePanel.height - 20f),
            LocFormat("contact.diss.rules", DissOpponent),
            dissRulesStyle);
        if (showOddOneBetTip)
        {
            GUI.color = new Color(acid.r, acid.g, acid.b, .32f);
            GUI.DrawTexture(new Rect(messagePanel.x + 18f,
                messagePanel.yMax - 27f, messagePanel.width - 36f, 1f),
                whiteTexture);
            GUI.color = Color.white;
            var betTipStyle = new GUIStyle(smallStyle)
            {
                fontSize = UsesEnglishContent() ? 9 : 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = acid }
            };
            GUI.Label(new Rect(messagePanel.x + 18f,
                    messagePanel.yMax - 25f, messagePanel.width - 36f, 20f),
                Loc("contact.diss.bet_tip"), betTipStyle);
        }

        // The shared subtitle style is sized for Latin glyphs. Its 20 px font
        // overflows a 24 px box once Unity switches to the taller CJK fallback
        // font, making the heading touch the first dossier row.
        var dossierHeaderStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = UsesEnglishContent() ? 18 : 17,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(contentX, phone.y + 292f, contentWidth, 30f),
            Loc("contact.diss.dossier"), dossierHeaderStyle);
        var dossierStyle = new GUIStyle(smallStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 12,
            wordWrap = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var dossierIndexStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        for (var i = 0; i < dissWeakPointLabels.Length; i++)
        {
            var dossier = new Rect(contentX, phone.y + 326f + i * 61f,
                contentWidth, 56f);
            DrawPhoneInsetPanel(dossier, new Color(.035f, .027f, .044f), false, false);
            var indexColumn = new Rect(dossier.x + 7f, dossier.y + 5f,
                57f, dossier.height - 10f);
            GUI.color = new Color(.075f, .025f, .052f, .72f);
            GUI.DrawTexture(indexColumn, whiteTexture);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(indexColumn.x + 8f,
                indexColumn.center.y - 3f, 6f, 6f), whiteTexture);
            GUI.Label(new Rect(indexColumn.x + 21f, indexColumn.y,
                    indexColumn.width - 25f, indexColumn.height), $"0{i + 1}",
                dossierIndexStyle);
            GUI.color = new Color(beatLavender.r, beatLavender.g,
                beatLavender.b, .36f);
            GUI.DrawTexture(new Rect(indexColumn.xMax + 5f,
                dossier.y + 8f, 1f, dossier.height - 16f), whiteTexture);
            GUI.color = Color.white;
            DrawDissDossierCopy(new Rect(dossier.x + 78f, dossier.y + 5f,
                    dossier.width - 92f, dossier.height - 10f),
                dissWeakPointLabels[i], dossierStyle);
        }

        var actionLabel = OddOneSeriesComplete
            ? SettingsText("再战一场 >", "BATTLE AGAIN >")
            : oddOneDossierPending
            ? SettingsText("开始战斗 →", "START BATTLE →")
            : dissProgramDossierPending
            ? Loc("contact.diss.accept")
            : dissStoryComplete
                ? SettingsText("进入 DISS 战 >", "ENTER DISS BATTLE >")
                : Loc("contact.diss.accept");
        var enterBattle = DrawPhoneActionButton(new Rect(contentX,
            phone.y + 514f, contentWidth, 48f), actionLabel, true);
        if (enterBattle)
        {
            if (oddOneDossierPending)
                LaunchOddOneBattle();
            else if (dissProgramDossierPending)
                StartDissProgram();
            else
                StartDissBattle();
        }
    }

    private void DrawDissDossierCopy(Rect rect, string text, GUIStyle style)
    {
        // Unity measures a wrapped line using the primary pixel font, while
        // Chinese glyphs come from a taller fallback font. Drawing the entire
        // paragraph in one label therefore lets the fallback glyphs collide.
        // Lay out and draw each visual line separately with an explicit pitch.
        // Each row gets its own style. Mutating the shared style made a long
        // first dossier entry shrink every entry that followed it.
        var copyStyle = new GUIStyle(style);
        var linePitch = UsesEnglishContent()
            ? Mathf.Max(14f, copyStyle.fontSize + 3f)
            : Mathf.Max(20f, copyStyle.fontSize + 8f);
        var maxLines = Mathf.Max(1, Mathf.FloorToInt(rect.height / linePitch));
        var lines = WrapDissDossierCopy(text, copyStyle, rect.width);
        while (lines.Count > maxLines && copyStyle.fontSize > 9)
        {
            copyStyle.fontSize--;
            linePitch = UsesEnglishContent()
                ? Mathf.Max(14f, copyStyle.fontSize + 3f)
                : Mathf.Max(20f, copyStyle.fontSize + 8f);
            maxLines = Mathf.Max(1,
                Mathf.FloorToInt(rect.height / linePitch));
            lines = WrapDissDossierCopy(text, copyStyle, rect.width);
        }

        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
            lines[maxLines - 1] = FitDissDossierEllipsis(
                lines[maxLines - 1], copyStyle, rect.width);
        }

        var totalHeight = lines.Count * linePitch;
        var y = rect.y + Mathf.Max(0f, (rect.height - totalHeight) * .5f);
        for (var index = 0; index < lines.Count; index++)
        {
            GUI.Label(new Rect(rect.x, y + index * linePitch,
                rect.width, linePitch), lines[index], copyStyle);
        }
    }

    private static List<string> WrapDissDossierCopy(string text,
        GUIStyle style, float width)
    {
        var lines = new List<string>();
        var remaining = (text ?? string.Empty).Trim();
        while (remaining.Length > 0)
        {
            if (style.CalcSize(new GUIContent(remaining)).x <= width)
            {
                lines.Add(remaining);
                break;
            }

            var low = 1;
            var high = remaining.Length;
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                var candidate = remaining.Substring(0, middle);
                if (style.CalcSize(new GUIContent(candidate)).x <= width)
                    low = middle;
                else
                    high = middle - 1;
            }

            var take = Mathf.Max(1, low);
            if (take < remaining.Length)
            {
                var lastSpace = remaining.LastIndexOf(' ', take - 1, take);
                if (lastSpace >= Mathf.Max(1, take / 2)) take = lastSpace;
            }
            lines.Add(remaining.Substring(0, take).TrimEnd());
            remaining = remaining.Substring(take).TrimStart();
        }
        if (lines.Count == 0) lines.Add(string.Empty);
        return lines;
    }

    private static string FitDissDossierEllipsis(string text,
        GUIStyle style, float width)
    {
        const string ellipsis = "…";
        var fitted = (text ?? string.Empty).TrimEnd();
        while (fitted.Length > 0 &&
               style.CalcSize(new GUIContent(fitted + ellipsis)).x > width)
            fitted = fitted.Substring(0, fitted.Length - 1).TrimEnd();
        return fitted + ellipsis;
    }

    private void DrawDissAvatar(Rect rect, bool player)
    {
        GUI.color = new Color(.018f, .012f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        var fighterSheet = player
            ? dissPlayerFramesTexture
            : dissOpponentFramesTexture;
        if (fighterSheet != null)
        {
            var rim = player ? beatIce : warning;
            GUI.color = new Color(rim.r, rim.g, rim.b, .18f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                rect.width - 4f, rect.height - 4f), whiteTexture);
            GUI.color = new Color(.005f, .009f, .017f, 1f);
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f), whiteTexture);

            // Use the upper body of the first animation frame so every card
            // matches the full-body fighter seen in the arena.
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(rect.x + 3f, rect.y + 3f,
                    rect.width - 6f, rect.height - 6f), fighterSheet,
                new Rect(0f, .34f, .25f, .54f), true);
            GUI.color = Color.white;
            return;
        }

        GUI.color = player ? new Color(.20f, .10f, .30f) : new Color(.25f, .045f, .085f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .18f, rect.y + rect.height * .14f,
            rect.width * .64f, rect.height * .62f), whiteTexture);
        GUI.color = new Color(.035f, .025f, .045f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
            rect.width * .80f, rect.height * .34f), whiteTexture);
        GUI.color = player ? acid : warning;
        GUI.DrawTexture(new Rect(rect.x + rect.width * .30f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .58f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.color = new Color(.07f, .035f, .08f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .76f,
            rect.width * .76f, rect.height * .18f), whiteTexture);
        GUI.color = Color.white;
    }

    private void StartDissBattle()
    {
        if (!oddOneLaunchRequested && !completedTasks[2])
        {
            status = SettingsText(
                "先完成第三首任务《DREAM》，地下擂台才会开放。",
                "FINISH THE THIRD JOB, DREAM, TO UNLOCK THE DISS ARENA.");
            return;
        }

        if (OddOneDissUnlocked)
        {
            if (PrepareOddOneOpponent())
                SaveCareerProgress();
        }
        else if (!specialDissActive && !dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        // A locked wager belongs to this shared opponent, regardless of
        // whether the player enters through ODD ONE or the Contacts dossier.
        oddOneBattleActive = oddOneBetLocked;
        RefreshDissWeaknessDisplayData();
        EnsureDissFighterVisualResources();

        StopOpponentDissVoice();
        ResetDissMicMeter();
        dissBattleGeneration++;
        phoneOpen = false;
        dissBattleOpen = true;
        dissBattleRound = 0;
        dissBattlePhase = 0;
        dissPlayerCrowd = 100;
        dissOpponentCrowd = 100;
        dissBattleBars = "";
        dissSubmittedVerseKeys.Clear();
        dissLastSubmissionRepeated = false;
        dissBattleLog = SettingsText(
            "主持人：不设回合上限。谁先把对方支持度打到零，谁赢。",
            "HOST: NO ROUND LIMIT. FIRST TO LOSE ALL CROWD SUPPORT LOSES.");
        dissOpponentLastBar = "";
        dissLastDamage = 0;
        dissLastWeakHits = 0;
        dissLastRhymeHits = 0;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissScoreBreakdownActive = false;
        dissScoreBreakdownStep = -1;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        dissSemanticAnalysisPending = false;
        dissSemanticDraftAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissInvalidSubmitPopupUntil = 0f;
        dissTranscriptReady = false;
        dissTranscriptScroll = Vector2.zero;
        dissPreviousLyricGuide = transcriptionUsesLyricGuide;
        transcriptionUsesLyricGuide = false;
        dissChainCeremonyStartedAt = -10f;
        dissResultFanDelta = 0;
        dissResultStreetDelta = 0;
        dissResultTrafficDelta = 0;
        dissResultHostLineIndex = -1;
        dissRewardClaimed = false;
        ResetDissFinalComeback();
        StartDissBattleMusic();
        // Defer the microphone permission prompt until the player explicitly
        // chooses voice input. StartRecording will warm the device on demand.
        status = SettingsText("地下 DISS 战已开始 · 可输入文字或点击麦克风开唱",
            "UNDERGROUND DISS STARTED · TYPE A BAR OR TAP MIC TO RAP");
    }

    private void CloseDissBattle()
    {
        var closingOddOne = oddOneBattleActive;
        dissBattleGeneration++;
        dissSemanticAnalysisGeneration++;
        dissSemanticAnalysisPending = false;
        dissSemanticDraftAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissInvalidSubmitPopupUntil = 0f;
        dissScoreBreakdownActive = false;
        dissScoreBreakdownStep = -1;
        ResetDissFinalComeback();
        StopOpponentDissVoice();
        CancelDissRecording();
        RestoreStudioBeatAfterDiss();
        transcriptionUsesLyricGuide = dissPreviousLyricGuide;
        dissBattleOpen = false;
        dissBattlePhase = 0;
        dissChainCeremonyStartedAt = -10f;
        if (!specialDissActive && !closingOddOne)
            dissOpponentProfilePrepared = false;
        phoneOpen = true;
        if (closingOddOne)
        {
            oddOneBattleActive = false;
            phoneAppPage = 8;
            selectedPublisher = -1;
        }
        else
        {
            phoneAppPage = 1;
            selectedPublisher = listenerContactNew
                ? ListenerContactIndex : DissContactIndex;
        }
        phoneScroll = Vector2.zero;
        status = SettingsText("已离开地下擂台 · 节目组正在剪掉最危险的部分",
            "LEFT THE ARENA · THE CREW IS CUTTING THE MOST DANGEROUS PARTS");
    }

    private void DrawDissStageBattle()
    {
        GUI.color = Color.white;
        GUI.DrawTexture(DissPlateRect(0f, 0f, 1672f, 941f),
            dissBattleStagePlateTexture, ScaleMode.StretchToFill);

        DrawDissStageTopHud();
        if (dissBattlePhase == 2)
        {
            var ceremonyElapsed = Mathf.Max(0f,
                Time.unscaledTime - dissChainCeremonyStartedAt);
            DrawDissStageChainCeremony(ceremonyElapsed);
            // Let the loss physically play out before covering the stage with
            // a result card. The final hand-off pose remains behind the card.
            if (ceremonyElapsed >= DissChainCeremonyDuration)
                DrawDissStageResult();
        }
        else
        {
            DrawDissStageVersus();
            DrawDissStageFighters();
            DrawDissStageMusicAttack();
            DrawDissStageForegroundCrowd();
            DrawDissStageControlDeckForeground();
            DrawDissStageOpponentCounterBanner();
            if (dissBattlePhase == 0)
                DrawDissStageRecordingDeck();
            else
                DrawDissStageProcessing();
        }

        if (dissSemanticAnalysisPending)
            DrawDissSemanticJudgementAnimation();
        DrawDissScoreBreakdownAnimation();
        DrawDissWeaknessDebugPanel();

        var exit = DissPlateRect(13f, 12f, 54f, 46f);
        var exitStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(.86f, .72f, .66f) }
        };
        GUI.Label(exit, "×", exitStyle);
        if (!DissComebackBlocksBattleUi) UseHandCursor(exit);
        if (!DissComebackBlocksBattleUi && UiButton(exit, new GUIContent("", SettingsText(
                "离开地下擂台", "LEAVE THE UNDERGROUND BATTLE")), GUIStyle.none))
            CloseDissBattle();
        DrawDissInvalidSubmissionPopup();
        GUI.color = Color.white;
    }

    private void DrawDissWeaknessDebugPanel()
    {
        if (DissComebackBlocksBattleUi ||
            !Application.isEditor && !Debug.isDebugBuild) return;
        var toggle = DissPlateRect(1452f, 14f, 190f, 42f);
        var toggleStyle = new GUIStyle(buttonStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            padding = new RectOffset(6, 6, 2, 2),
            margin = new RectOffset(0, 0, 0, 0)
        };
        if (UiButton(toggle,
                dissWeaknessDebugOpen ? "DISS DEBUG ×" : "DISS DEBUG",
                toggleStyle))
            dissWeaknessDebugOpen = !dissWeaknessDebugOpen;
        if (!dissWeaknessDebugOpen) return;

        var panel = DissPlateRect(980f, 112f, 650f, 760f);
        GUI.color = new Color(.01f, .015f, .025f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.28f, 1f, .64f, .95f);
        DrawOutline(panel, 2f);
        var titleStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 17,
            normal = { textColor = new Color(.28f, 1f, .64f) }
        };
        var bodyStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            wordWrap = true,
            clipping = TextClipping.Clip,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 22f, panel.y + 16f,
            panel.width - 44f, 30f), "DISS WEAKNESS DEBUG", titleStyle);
        GUI.Label(new Rect(panel.x + 22f, panel.y + 48f,
            panel.width - 44f, 42f),
            "LOCAL MODEL: " + localAiState + "  //  Rule + Concept + Example + Model",
            bodyStyle);
        if (dissPreviewAnalysis == null ||
            dissPreviewAnalysis.weaknessMatches.Count == 0)
        {
            GUI.Label(new Rect(panel.x + 22f, panel.y + 98f,
                panel.width - 44f, 50f), "NO ANALYSIS YET", bodyStyle);
            GUI.color = Color.white;
            return;
        }

        var y = panel.y + 94f;
        for (var index = 0;
             index < dissPreviewAnalysis.weaknessMatches.Count; index++)
        {
            var match = dissPreviewAnalysis.weaknessMatches[index];
            var row = new Rect(panel.x + 18f, y,
                panel.width - 36f, 190f);
            GUI.color = new Color(.07f, .09f, .13f, .96f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = match.IsHit ? acid :
                match.state == WeaknessHitState.PossibleHit
                    ? new Color(1f, .72f, .18f)
                    : new Color(.75f, .78f, .84f);
            GUI.Label(new Rect(row.x + 12f, row.y + 8f,
                    row.width - 24f, 25f),
                $"{match.weaknessId}   {match.finalScore:0.00}   " +
                $"{match.state.ToString().ToUpperInvariant()}", titleStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 12f, row.y + 36f,
                    row.width - 24f, 72f),
                $"RULE {match.legacyRuleScore:0.00}   " +
                $"CONCEPT {match.conceptScore:0.00}   " +
                $"EXAMPLE {match.exampleScore:0.00}   " +
                $"MODEL {(match.aiAvailable ? match.aiScore.ToString("0.00") : "N/A")}\n" +
                $"TARGET {match.targetScore:0.00}   " +
                $"WEAKNESS {match.weaknessScore:0.00}   " +
                $"DIRECTION {match.opponentDirectedScore:0.00}   " +
                $"CONTRADICTION {match.contradictionPenalty:0.00}\n" +
                $"BEST: {match.bestWindow}", bodyStyle);
            var correct = new Rect(row.x + 12f, row.yMax - 48f,
                184f, 34f);
            var incorrect = new Rect(correct.xMax + 10f, correct.y,
                210f, 34f);
            if (UiButton(correct, "✓ 应该命中", buttonStyle))
            {
                DissWeaknessFeedbackLog.RecordCorrection(
                    dissPreviewAnalysis.sourceText, match, true);
                dissWeaknessFeedbackStatus = match.weaknessId +
                                             " // EXPECTED HIT SAVED";
            }
            if (UiButton(incorrect, "✗ 不应该命中", buttonStyle))
            {
                DissWeaknessFeedbackLog.RecordCorrection(
                    dissPreviewAnalysis.sourceText, match, false);
                dissWeaknessFeedbackStatus = match.weaknessId +
                                             " // EXPECTED MISS SAVED";
            }
            y += 204f;
        }
        if (!string.IsNullOrWhiteSpace(dissWeaknessFeedbackStatus))
            GUI.Label(new Rect(panel.x + 22f, panel.yMax - 34f,
                panel.width - 44f, 24f), dissWeaknessFeedbackStatus,
                bodyStyle);
        GUI.color = Color.white;
    }

    private void DrawDissStageTopHud()
    {
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var playerName = DissPlateRect(58f, 62f, 510f, 44f);
        var opponentName = DissPlateRect(1100f, 62f, 510f, 44f);
        GUI.color = new Color(.005f, .008f, .014f, .93f);
        GUI.DrawTexture(playerName, whiteTexture);
        GUI.DrawTexture(opponentName, whiteTexture);
        GUI.color = Color.white;
        nameStyle.normal.textColor = beatIce;
        DrawDissRotatedFittedLabel(playerName,
            $"{DisplayPlayerId()} // UNDERGO", nameStyle, 0f);
        nameStyle.alignment = TextAnchor.MiddleRight;
        nameStyle.normal.textColor = warning;
        DrawDissRotatedFittedLabel(opponentName,
            DissOpponent + " // " + DissOpponentTag, nameStyle, 0f);

        var playerHealthRect = DissPlateRect(65f, 111f, 468f, 39f);
        playerHealthRect.position += DissComebackHeroShake();
        DrawDissStageHealth(playerHealthRect,
            dissPlayerCrowd, new Color(.16f, .74f, .86f),
            DissBattleVisualTime < dissPlayerHitUntil);
        DrawDissStageHealth(DissPlateRect(1120f, 111f, 492f, 39f),
            dissOpponentCrowd, new Color(.86f, .14f, .25f),
            DissBattleVisualTime < dissOpponentHitUntil);

        var roundRect = DissPlateRect(746f, 252f, 181f, 60f);
        GUI.color = new Color(.025f, .006f, .011f, .96f);
        GUI.DrawTexture(new Rect(roundRect.x + 5f, roundRect.y + 5f,
            roundRect.width - 10f, roundRect.height - 10f), whiteTexture);
        GUI.color = Color.white;
        var roundStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = warning }
        };
        GUI.Label(roundRect, DissBattleRoundHeader(), roundStyle);
    }

    private void DrawDissStageHealth(Rect rect, int value, Color fill,
        bool hit)
    {
        GUI.color = new Color(.002f, .008f, .012f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        const int segments = 10;
        var gap = 4f;
        var inset = 5f;
        var width = (rect.width - inset * 2f - gap * (segments - 1)) / segments;
        var lit = Mathf.CeilToInt(Mathf.Clamp(value, 0, 100) / 10f);
        for (var index = 0; index < segments; index++)
        {
            var segment = new Rect(rect.x + inset + index * (width + gap),
                rect.y + 5f, width, rect.height - 10f);
            GUI.color = index < lit
                ? hit && Mathf.Repeat(DissBattleVisualTime * 12f, 1f) > .5f
                    ? Color.Lerp(fill, Color.white, .36f)
                    : fill
                : new Color(.055f, .065f, .075f, .92f);
            GUI.DrawTexture(segment, whiteTexture);
            if (index < lit)
            {
                GUI.color = new Color(1f, 1f, 1f, .22f);
                GUI.DrawTexture(new Rect(segment.x + 2f, segment.y + 2f,
                    segment.width - 4f, 2f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawDissStageOpponentCounterBanner()
    {
        if (dissBattlePhase != 1 ||
            !dissOpponentVoiceQueued && !dissOpponentVoicePlaying &&
            string.IsNullOrWhiteSpace(dissOpponentLastBar))
            return;

        // Keep the opponent's line above the arena action. The former lower
        // console placement competed with damage feedback and disappeared as
        // soon as the phase switched back to player input.
        // Authored counters are two lines. Leave real ascent/descent room so
        // high-resolution font rasterization cannot clip the first or last
        // row of glyphs against the banner edges.
        var panel = DissPlateRect(342f, 150f, 988f, 104f);
        GUI.color = new Color(.003f, .006f, .012f, .95f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.92f, .12f, .22f, .92f);
        DrawOutline(panel, 2f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 5f, panel.height),
            whiteTexture);
        GUI.color = Color.white;

        var headerStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = warning }
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 6f,
                panel.width - 36f, 22f),
            LocFormat("diss.opponent.counter.header", DissOpponent),
            headerStyle);

        var verseStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = UsesEnglishContent() ? 14 : 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 4, 4),
            normal = { textColor = new Color(1f, .82f, .84f) }
        };
        var verseRect = new Rect(panel.x + 14f, panel.y + 29f,
            panel.width - 28f, panel.height - 35f);
        DrawDissWrappedLabelFitted(verseRect, VisibleOpponentDissBar(),
            verseStyle, UsesEnglishContent() ? 11 : 13);
        GUI.color = Color.white;
    }

    private static void DrawDissWrappedLabelFitted(Rect rect, string text,
        GUIStyle sourceStyle, int minimumFontSize)
    {
        var content = new GUIContent(text ?? string.Empty);
        var fitted = new GUIStyle(sourceStyle);
        while (fitted.fontSize > minimumFontSize &&
               fitted.CalcHeight(content, rect.width) > rect.height)
            fitted.fontSize--;
        GUI.Label(rect, content, fitted);
    }

    private void DrawDissStageVersus()
    {
        var versus = new GUIStyle(titleStyle)
        {
            fontSize = 60,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, .24f, .28f, .90f) }
        };
        GUI.Label(DissPlateRect(710f, 338f, 252f, 140f), "VS", versus);
    }

    private void DrawDissStageFighters()
    {
        DrawDissStageFighter(dissPlayerFramesTexture,
            DissPlateRect(244f, 166f, 334f, 462f), true,
            dissBattlePhase == 0,
            dissPlayerHitUntil);
        DrawDissStageFighter(dissOpponentFramesTexture,
            DissPlateRect(1082f, 166f, 334f, 462f), false,
            dissBattlePhase == 1,
            dissOpponentHitUntil);
    }

    private void DrawDissStageFighter(Texture2D sheet, Rect slot, bool player,
        bool active, float hitUntil)
    {
        if (sheet == null) return;
        var visualTime = DissBattleVisualTime;
        var hit = visualTime < hitUntil;
        var speed = active ? 7.2f : 2.1f;
        var frame = Mathf.FloorToInt(visualTime * speed +
                                    (player ? 0f : 1f)) % 4;
        var bob = active ? Mathf.Round(Mathf.Sin(visualTime * speed) * 2f) : 0f;
        var hitProgress = hit
            ? 1f - Mathf.Clamp01((hitUntil - visualTime) / .62f)
            : 0f;
        var recoilCurve = hit ? Mathf.Sin(hitProgress * Mathf.PI) : 0f;
        var recoil = recoilCurve * (player ? -24f : 24f);
        var shake = hit
            ? Mathf.Sin(hitProgress * Mathf.PI * 8f) * (1f - hitProgress) * 8f
            : 0f;
        var squash = hit ? 1f - recoilCurve * .07f : 1f;
        var comebackShake = player ? DissComebackHeroShake() : Vector2.zero;
        var fighter = new Rect(slot.x + recoil + shake + comebackShake.x,
            slot.y + bob + recoilCurve * 12f + comebackShake.y, slot.width,
            slot.height * squash);
        GUI.color = hit && Mathf.Repeat(visualTime * 14f, 1f) > .5f
            ? new Color(1f, .70f, .70f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(fighter, sheet,
            new Rect(frame * .25f, .14f, .25f, .72f), true);
        GUI.color = Color.white;
    }

    private const float DissChainCeremonyDuration = 2.45f;

    private void DrawDissStageChainCeremony(float elapsed)
    {
        var ceremonyTime = Mathf.Min(elapsed, DissChainCeremonyDuration);
        var playerWon = DissPlayerWon();
        var focus = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(ceremonyTime / .42f));

        // The handoff is performed by authored character frames. Keep the
        // background quiet and avoid banners or floating proxy icons over the
        // physical action.
        GUI.color = new Color(0f, 0f, 0f, focus * .18f);
        GUI.DrawTexture(DissPlateRect(90f, 145f, 1492f, 525f), whiteTexture);
        GUI.color = Color.white;

        var playerSlot = DissPlateRect(244f, 166f, 334f, 462f);
        var opponentSlot = DissPlateRect(1082f, 166f, 334f, 462f);
        if (playerWon)
        {
            DrawDissCeremonyWinner(dissPlayerFramesTexture, playerSlot,
                true, ceremonyTime);
            DrawDissCeremonyLoser(opponentSlot, false, ceremonyTime);
        }
        else
        {
            DrawDissCeremonyLoser(playerSlot, true, ceremonyTime);
            DrawDissCeremonyWinner(dissOpponentFramesTexture, opponentSlot,
                false, ceremonyTime);
        }

        // Preserve the final beat of the arrow volley as the loser starts to
        // drop, instead of cutting from impact straight to the ceremony.
        if (ceremonyTime < DissArrowImpactDuration)
            DrawDissStageMusicAttack();
        DrawDissStageForegroundCrowd();
        DrawDissStageControlDeckForeground();
        GUI.color = Color.white;
    }

    private void DrawDissCeremonyWinner(Texture2D sheet, Rect slot,
        bool player, float elapsed)
    {
        if (sheet == null) return;
        var receive = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - 1.20f) / .42f));
        var frame = player && receive > .15f ? 2 : 0;
        var towardCenter = player ? 1f : -1f;
        var fighter = new Rect(slot.x + towardCenter * receive * 10f,
            slot.y, slot.width, slot.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(fighter, sheet,
            new Rect(frame * .25f, .14f, .25f, .72f), true);
        GUI.color = Color.white;
    }

    private void DrawDissCeremonyLoser(Rect slot, bool player, float elapsed)
    {
        var defeatSheet = player
            ? dissPlayerDefeatCeremonyFramesTexture
            : dissDefeatCeremonyFramesTexture;
        if (defeatSheet == null)
        {
            DrawDissCeremonyWinner(player ? dissPlayerFramesTexture :
                dissOpponentFramesTexture, slot, player, elapsed);
            return;
        }

        var frame = elapsed < .28f ? 0 : elapsed < .78f ? 1
            : elapsed < 1.34f ? 2 : 3;
        var row = dissOpponentProfileIndex == 0 ? 1
            : dissOpponentProfileIndex == 1 ? 3 : 2;
        var sourceY = 1f - (row + 1) * .25f;
        var source = player
            ? new Rect(frame * .25f, 0f, .25f, 1f)
            : new Rect((frame + 1) * .25f, sourceY, -.25f, .25f);
        var size = slot.height;
        var towardCenter = player ? 1f : -1f;
        var destination = new Rect(
            slot.center.x - size * .5f + towardCenter * 12f,
            slot.yMax - size, size, size);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination,
            defeatSheet, source, true);
        GUI.color = Color.white;
    }

    private const int DissArrowVolleyCount = 12;
    private const float DissArrowLaunchInterval = .075f;
    private const float DissArrowFlightDuration = .54f;
    private const float DissArrowVolleyHitTime =
        (DissArrowVolleyCount - 1) * DissArrowLaunchInterval +
        DissArrowFlightDuration;
    private const float DissArrowImpactDuration = .46f;

    private void DrawDissStageMusicAttack()
    {
        if (dissNoteArrowTexture == null || dissNoteImpactFramesTexture == null)
            return;
        var elapsed = Time.unscaledTime - dissKnifeStartedAt;
        if (elapsed < 0f ||
            elapsed > DissArrowVolleyHitTime + DissArrowImpactDuration)
            return;

        var attacksOpponent = dissKnifeTargetsOpponent;
        var attackColor = attacksOpponent
            ? new Color(.16f, .78f, 1f)
            : new Color(1f, .10f, .20f);
        var arrowTexture = attacksOpponent || dissEnemyNoteArrowTexture == null
            ? dissNoteArrowTexture : dissEnemyNoteArrowTexture;
        var impactTexture = attacksOpponent ||
                            dissEnemyNoteImpactFramesTexture == null
            ? dissNoteImpactFramesTexture : dissEnemyNoteImpactFramesTexture;
        var from = DissStagePoint(attacksOpponent
            ? new Vector2(520f, 394f)
            : new Vector2(1152f, 392f));
        var to = DissStagePoint(attacksOpponent
            ? new Vector2(1162f, 338f)
            : new Vector2(506f, 340f));
        var sourceRect = attacksOpponent ? new Rect(0f, 0f, 1f, 1f)
            : new Rect(1f, 0f, -1f, 1f);

        // A staggered volley reads as a sustained musical attack instead of
        // one oversized projectile. Deterministic sine offsets keep the rain
        // stable across IMGUI layout/repaint passes while giving every arrow
        // its own lane and impact point.
        for (var index = 0; index < DissArrowVolleyCount; index++)
        {
            var localElapsed = elapsed - index * DissArrowLaunchInterval;
            if (localElapsed < 0f) continue;

            var laneOffset = Mathf.Sin((index + 1f) * 2.37f) * 24f +
                             (index % 3 - 1) * 7f;
            var targetOffset = new Vector2(
                Mathf.Sin((index + 1f) * 1.73f) * 8f,
                Mathf.Sin((index + 1f) * 3.11f) * 17f);
            var arrowFrom = from + new Vector2(0f, laneOffset);
            var arrowTo = to + targetOffset;
            var arc = attacksOpponent ? -34f : 27f;
            var control = (arrowFrom + arrowTo) * .5f +
                          new Vector2(0f, arc + laneOffset * .34f);

            if (localElapsed < DissArrowFlightDuration)
            {
                var linearProgress = Mathf.Clamp01(
                    localElapsed / DissArrowFlightDuration);
                var progress = Mathf.SmoothStep(0f, 1f, linearProgress);
                var point = DissStageBezier(arrowFrom, control, arrowTo,
                    progress);
                var scale = .27f + (index % 4) * .018f;
                var width = 224f * scale;
                var height = 50f * scale;
                var visibility = Mathf.Min(
                    Mathf.Clamp01(localElapsed * 14f),
                    Mathf.Clamp01((DissArrowFlightDuration - localElapsed) *
                                  13f));

                for (var trail = 2; trail >= 1; trail--)
                {
                    var trailProgress = Mathf.Max(0f,
                        progress - trail * .045f);
                    var trailPoint = DissStageBezier(arrowFrom, control,
                        arrowTo, trailProgress);
                    var trailScale = 1f - trail * .10f;
                    var trailRect = new Rect(
                        trailPoint.x - width * trailScale * .5f,
                        trailPoint.y - height * trailScale * .5f,
                        width * trailScale, height * trailScale);
                    GUI.color = new Color(attackColor.r, attackColor.g,
                        attackColor.b, visibility * (.19f - trail * .045f));
                    GUI.DrawTextureWithTexCoords(trailRect, arrowTexture,
                        sourceRect, true);
                }

                GUI.color = new Color(1f, 1f, 1f, visibility * .94f);
                GUI.DrawTextureWithTexCoords(new Rect(
                        point.x - width * .5f, point.y - height * .5f,
                        width, height), arrowTexture, sourceRect, true);

                if (progress > .68f)
                {
                    var sparkFade = Mathf.Sin(
                        (progress - .68f) / .32f * Mathf.PI);
                    for (var spark = 0; spark < 2; spark++)
                    {
                        var direction = attacksOpponent ? -1f : 1f;
                        var sparkX = point.x + direction *
                            (13f + spark * 10f);
                        var sparkY = point.y +
                            Mathf.Sin(index * 1.9f + spark) * 8f;
                        GUI.color = new Color(attackColor.r, attackColor.g,
                            attackColor.b, sparkFade * (.52f - spark * .13f));
                        GUI.DrawTexture(new Rect(Mathf.Round(sparkX),
                            Mathf.Round(sparkY), 2f, 2f), whiteTexture);
                    }
                }
            }
            else
            {
                const float miniImpactDuration = .18f;
                var impactAge = localElapsed - DissArrowFlightDuration;
                if (impactAge >= miniImpactDuration) continue;
                var miniProgress = Mathf.Clamp01(
                    impactAge / miniImpactDuration);
                var frame = Mathf.Clamp(
                    Mathf.FloorToInt(miniProgress * 4f), 0, 3);
                var size = (34f + index % 3 * 4f) *
                           (1f + Mathf.Sin(miniProgress * Mathf.PI) * .12f);
                GUI.color = new Color(1f, 1f, 1f, .82f);
                GUI.DrawTextureWithTexCoords(new Rect(
                        arrowTo.x - size * .5f, arrowTo.y - size * .5f,
                        size, size), impactTexture,
                    new Rect(frame * .25f, 0f, .25f, 1f), true);
            }
        }

        var finalImpactAge = elapsed - DissArrowVolleyHitTime;
        if (finalImpactAge >= 0f &&
            finalImpactAge < DissArrowImpactDuration)
        {
            var impactProgress = Mathf.Clamp01(
                finalImpactAge / DissArrowImpactDuration);
            var frame = Mathf.Clamp(Mathf.FloorToInt(impactProgress * 4f), 0, 3);
            var pulse = 1f + Mathf.Sin(impactProgress * Mathf.PI) * .14f;
            var impactRect = new Rect(to.x - 54f * pulse,
                to.y - 54f * pulse, 108f * pulse, 108f * pulse);
            GUI.color = new Color(1f, 1f, 1f,
                1f - Mathf.Clamp01((impactProgress - .72f) / .28f));
            GUI.DrawTextureWithTexCoords(impactRect, impactTexture,
                new Rect(frame * .25f, 0f, .25f, 1f), true);

            var damageStyle = new GUIStyle(titleStyle)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(attackColor.r,
                    attackColor.g, attackColor.b,
                    1f - Mathf.Clamp01((impactProgress - .72f) / .28f)) }
            };
            var numberOffset = attacksOpponent ? 58f : -58f;
            GUI.Label(new Rect(to.x + numberOffset - 48f, to.y - 88f, 96f, 34f),
                $"-{dissLastDamage:00}", damageStyle);
        }
        GUI.color = Color.white;
    }

    private Vector2 DissStagePoint(Vector2 point)
    {
        var mapped = DissPlateRect(point.x, point.y, 1f, 1f);
        return new Vector2(mapped.x, mapped.y);
    }

    private static Vector2 DissStageBezier(Vector2 from, Vector2 control,
        Vector2 to, float progress)
    {
        var inverse = 1f - progress;
        return inverse * inverse * from + 2f * inverse * progress * control +
               progress * progress * to;
    }

    private void DrawDissStageForegroundCrowd()
    {
        if (dissForegroundCrowdFramesTexture == null) return;
        var energy = isRecording || dissBattlePhase == 1 ? 6.2f : 3.5f;
        var visualTime = DissBattleVisualTime;
        var bob = Mathf.Round(Mathf.Max(0f,
            Mathf.Sin(visualTime * energy)) * 3f);
        GUI.color = new Color(1f, 1f, 1f, .97f);
        // One sparse panoramic layer keeps the foreground readable and avoids
        // repeating the same dense cluster three times across the stage.
        GUI.DrawTexture(DissPlateRect(106f, 423f - bob, 1460f, 287f),
            dissForegroundCrowdFramesTexture, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private void DrawDissStageControlDeckForeground()
    {
        if (dissBattleStagePlateTexture == null) return;

        // Characters and the foreground crowd are intentionally allowed to
        // reach the lip of the stage, but the physical control deck belongs
        // in front of them. Repaint only the authored lower slice here so its
        // metal top edge masks their feet without covering the battle area.
        const float sourceTop = 684f;
        const float textureHeight = 941f;
        var sourceHeight = textureHeight - sourceTop;
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(
            DissPlateRect(0f, sourceTop, 1672f, sourceHeight),
            dissBattleStagePlateTexture,
            new Rect(0f, 0f, 1f, sourceHeight / textureHeight), true);
        GUI.color = Color.white;
    }

    private void DrawDissStageRecordingDeck()
    {
        // The rebuilt stage plate owns every bezel, surface and button face.
        // Keep runtime drawing to text, feedback and transparent hit targets so
        // the controls do not acquire the old translucent "film" overlay.
        var titleRect = DissPlateRect(140f, 720f, 828f, 27f);
        var inputRect = DissPlateRect(112f, 748f, 864f, 102f);
        var inputFxRect = DissPlateRect(132f, 748f, 844f, 102f);
        var voiceButton = DissPlateRect(92f, 870f, 139f, 46f);
        var clearButton = DissPlateRect(231f, 870f, 84f, 46f);
        var helpRect = DissPlateRect(335f, 870f, 648f, 46f);
        var submitButton = DissPlateRect(1035f, 849f, 519f, 67f);

        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = beatIce }
        };
        var voiceCaptureActive = isRecording || isArmingRecording ||
                                 isTranscribing;
        GUI.Label(titleRect, isRecording
            ? Loc("diss.voice.listening")
            : isTranscribing
                ? Loc("diss.voice.transcribing")
                : Loc("diss.text.title"), titleStyle);
        if (isRecording || microphoneInputPreparing || microphoneInputReady)
            DrawDissInputMeter(DissPlateRect(785f, 732f, 178f, 8f));

        var inputStyle = new GUIStyle(GUI.skin.textArea)
        {
            fontSize = UsesEnglishContent() ? 13 : 14,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(20, 10, 8, 8),
            normal =
            {
                background = null,
                textColor = new Color(.90f, .94f, .96f)
            },
            focused =
            {
                background = null,
                textColor = Color.white
            },
            hover =
            {
                background = null,
                textColor = new Color(.90f, .94f, .96f)
            },
            active =
            {
                background = null,
                textColor = Color.white
            }
        };
        var previousBars = dissBattleBars ?? string.Empty;
        var shownBars = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(previousBars)
                ? liveTranscript
                : previousBars;
        if (dissSemanticAnalysisPending || voiceCaptureActive)
        {
            // Submitted or recorded words are evidence. Keeping them read-only
            // prevents keyboard edits from racing live/final transcription.
            GUI.Label(inputRect, shownBars, inputStyle);
        }
        else
        {
            GUI.SetNextControlName("DissTextInput");
            var inputEventType = Event.current.type;
            var inputEventCharacter = Event.current.character;
            var editedBars = GUI.TextArea(inputRect, previousBars,
                320, inputStyle);
            DrawReactiveInputFx("DissTextInput", inputFxRect, inputStyle,
                previousBars, editedBars, inputEventType,
                inputEventCharacter, beatRose);
            if (!string.Equals(editedBars, dissBattleBars,
                    StringComparison.Ordinal))
                UpdateDissTextDraft(editedBars);
        }

        if (string.IsNullOrWhiteSpace(shownBars) &&
            GUI.GetNameOfFocusedControl() != "DissTextInput")
        {
            var hintStyle = new GUIStyle(smallStyle)
            {
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = new Color(.40f, .46f, .54f) }
            };
            var emptyHint = isArmingRecording
                ? Loc("diss.voice.count_in")
                : isRecording
                    ? Loc("diss.voice.listening")
                    : isTranscribing
                        ? Loc("diss.voice.transcribing")
                        : Loc("diss.text.hint");
            GUI.Label(new Rect(inputRect.x + 20f, inputRect.y + 8f,
                    inputRect.width - 30f, 24f), emptyHint, hintStyle);
        }

        // Draw this after TextArea: Unity's control background is rectangular
        // and would otherwise paint back over the diagonal cutout.
        const float bevelTop = 720f;
        const float bevelBottom = 850f;
        for (var sourceY = bevelTop; sourceY < bevelBottom; sourceY += 3f)
        {
            var progress = (sourceY - bevelTop) / (bevelBottom - bevelTop);
            var edgeX = Mathf.Lerp(132f, 104f, progress);
            GUI.color = new Color(.006f, .014f, .018f);
            GUI.DrawTexture(DissPlateRect(102f, sourceY,
                edgeX - 102f, 4f), whiteTexture);
            GUI.color = new Color(.18f, .62f, .69f, .88f);
            GUI.DrawTexture(DissPlateRect(edgeX, sourceY, 2f, 4f),
                whiteTexture);
        }
        GUI.color = Color.white;

        var utilityStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 11,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(.82f, .72f, .91f) }
        };
        var voiceLabel = isArmingRecording
            ? LocFormat("diss.voice.cancel", countInBeat)
            : isRecording
                ? Loc("diss.voice.stop")
                : isTranscribing
                    ? Loc("diss.voice.retake")
                    : Loc("diss.voice.start");
        GUI.Label(voiceButton, voiceLabel, utilityStyle);
        // Final recognition is cancellable. Starting another take calls
        // ResetDissTake, which invalidates the old ASR generation and stops
        // its process before arming the microphone again.
        var voiceEnabled = !dissSemanticAnalysisPending;
        GUI.enabled = voiceEnabled;
        if (voiceEnabled) UseHandCursor(voiceButton);
        if (UiButton(voiceButton, GUIContent.none, GUIStyle.none))
        {
            dissRecordPressedUntil = Time.unscaledTime + .10f;
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (isRecording)
            {
                dissStopPressedUntil = Time.unscaledTime + .14f;
                StopRecording();
            }
            else
                BeginDissRecording();
        }

        GUI.color = new Color(.20f, .62f, .69f, .55f);
        GUI.DrawTexture(new Rect(voiceButton.xMax, voiceButton.y + 8f,
            1f, voiceButton.height - 16f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(clearButton, Loc("diss.text.clear"), utilityStyle);
        GUI.enabled = !dissSemanticAnalysisPending &&
                      !isRecording && !isArmingRecording;
        if (GUI.enabled) UseHandCursor(clearButton);
        if (UiButton(clearButton, GUIContent.none, GUIStyle.none))
        {
            if (isTranscribing)
                ResetDissTake(false);
            UpdateDissTextDraft(string.Empty);
            GUI.FocusControl("DissTextInput");
        }
        GUI.enabled = true;
        var helpStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 9 : 10,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(.58f, .61f, .70f) }
        };
        var helpText = isArmingRecording
            ? LocFormat("diss.voice.countdown_status", countInBeat)
            : isRecording
                ? Loc("diss.voice.recording_status")
                : isTranscribing
                    ? Loc("diss.voice.transcribing_status")
                    : microphoneInputPreparing
                        ? Loc("diss.voice.connecting")
                        : Loc("diss.text.help_voice");
        GUI.Label(helpRect, helpText, helpStyle);

        var sentenceComplete = DissWeaknessAnalyzer.IsCompleteAttackSentence(
            dissBattleBars);
        var submitEnabled = !dissSemanticAnalysisPending &&
                            !string.IsNullOrWhiteSpace(dissBattleBars);
        var submitStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = UsesEnglishContent() ? 13 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal =
            {
                textColor = submitEnabled
                    ? sentenceComplete
                        ? new Color(1f, .82f, .82f)
                        : new Color(1f, .62f, .64f)
                    : new Color(.45f, .31f, .34f)
            }
        };
        GUI.Label(submitButton, dissSemanticAnalysisPending
            ? Loc("diss.text.semantic_judging")
            : Loc("diss.text.submit"), submitStyle);
        if (submitEnabled && submitButton.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(1f, .22f, .34f, .90f);
            GUI.DrawTexture(new Rect(submitButton.x + 12f,
                submitButton.yMax - 4f, submitButton.width - 24f, 2f),
                whiteTexture);
            GUI.color = Color.white;
        }
        GUI.enabled = submitEnabled;
        UseHandCursor(submitButton);
        if (UiButton(submitButton, GUIContent.none, GUIStyle.none))
        {
            dissSubmitPressedUntil = Time.unscaledTime + .14f;
            TrySubmitPlayerDiss();
        }
        GUI.enabled = true;

        DrawDissStageTargets();
    }

    private void DrawDissSemanticJudgementAnimation()
    {
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - dissSemanticJudgementStartedAt);
        var entrance = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(elapsed / .18f));
        var pulse = .55f + Mathf.Sin(elapsed * 5.8f) * .20f;
        var panel = DissPlateRect(422f, 270f + (1f - entrance) * 18f,
            828f, 330f);

        GUI.color = new Color(0f, 0f, 0f, .42f * entrance);
        GUI.DrawTexture(DissPlateRect(76f, 132f, 1520f, 548f), whiteTexture);
        GUI.color = new Color(.002f, .006f, .013f, .97f * entrance);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .18f, .31f, pulse * entrance);
        DrawOutline(panel, 2f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 5f, panel.height),
            whiteTexture);

        // An indeterminate scanner communicates real work without pretending
        // the local model can report an exact completion percentage.
        var scanTrack = new Rect(panel.x + 34f, panel.y + 58f,
            panel.width - 68f, 5f);
        GUI.color = new Color(.12f, .16f, .22f, .94f * entrance);
        GUI.DrawTexture(scanTrack, whiteTexture);
        var scanWidth = scanTrack.width * .24f;
        var scanTravel = scanTrack.width + scanWidth;
        var scanX = scanTrack.x - scanWidth +
                    Mathf.Repeat(elapsed * .48f, 1f) * scanTravel;
        var clippedScan = Rect.MinMaxRect(
            Mathf.Max(scanTrack.x, scanX), scanTrack.y,
            Mathf.Min(scanTrack.xMax, scanX + scanWidth), scanTrack.yMax);
        if (clippedScan.width > 0f)
        {
            GUI.color = new Color(1f, .16f, .34f, .96f * entrance);
            GUI.DrawTexture(clippedScan, whiteTexture);
        }

        GUI.color = Color.white;
        var headerStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = UsesEnglishContent() ? 14 : 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, .72f, .77f, entrance) }
        };
        GUI.Label(new Rect(panel.x + 24f, panel.y + 14f,
                panel.width - 48f, 34f),
            SettingsText("BATTLE JUDGE // 攻击词已锁定",
                "BATTLE JUDGE // VERSE LOCKED"), headerStyle);

        var steps = UsesEnglishContent()
            ? new[] { "RHYME SCAN", "WEAKNESS MATCH", "CROWD IMPACT" }
            : new[] { "押韵扫描", "弱点匹配", "观众冲击" };
        var activeStep = Mathf.Min(steps.Length - 1,
            Mathf.FloorToInt(elapsed / .72f));
        var rowStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        for (var index = 0; index < steps.Length; index++)
        {
            var row = new Rect(panel.x + 54f,
                panel.y + 78f + index * 43f, panel.width - 108f, 32f);
            var complete = index < activeStep;
            var active = index == activeStep;
            GUI.color = active
                ? new Color(.15f, .018f, .035f, .96f * entrance)
                : new Color(.018f, .028f, .045f, .88f * entrance);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = complete ? acid : active ? warning :
                new Color(.30f, .34f, .42f, entrance);
            GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height),
                whiteTexture);
            rowStyle.normal.textColor = complete
                ? new Color(.57f, 1f, .69f, entrance)
                : active
                    ? new Color(1f, .74f, .78f, entrance)
                    : new Color(.42f, .46f, .54f, entrance);
            var marker = complete ? "✓" :
                active && Mathf.Repeat(elapsed * 3.2f, 1f) > .5f
                    ? "▶"
                    : "·";
            GUI.Label(new Rect(row.x + 18f, row.y, row.width - 36f,
                row.height), $"{marker}  {steps[index]}", rowStyle);
        }

        GUI.color = Color.white;
    }

    private void ShowDissInvalidSubmissionPopup()
    {
        dissInvalidSubmitPopupStartedAt = Time.unscaledTime;
        dissInvalidSubmitPopupUntil = Time.unscaledTime + 6f;
        dissBattleLog = Loc(DissWeaknessAnalyzer.ContainsLexicalContent(
            dissBattleBars) ? "diss.text.incomplete" : "diss.text.no_words");
        PlayReleaseSfx(releaseTickClip, .72f, .48f);
    }

    private void TrySubmitPlayerDiss()
    {
        if (!DissWeaknessAnalyzer.IsCompleteAttackSentence(dissBattleBars))
        {
            ShowDissInvalidSubmissionPopup();
            return;
        }
        dissInvalidSubmitPopupUntil = 0f;
        ResolvePlayerDiss();
    }

    private void DrawDissInvalidSubmissionPopup()
    {
        if (Time.unscaledTime >= dissInvalidSubmitPopupUntil) return;

        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - dissInvalidSubmitPopupStartedAt);
        var reveal = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(elapsed / .16f));
        var panel = DissPlateRect(476f, 286f + (1f - reveal) * 16f,
            720f, 286f);

        GUI.color = new Color(0f, 0f, 0f, .32f * reveal);
        GUI.DrawTexture(DissPlateRect(76f, 132f, 1520f, 548f), whiteTexture);
        GUI.color = new Color(.018f, .006f, .012f, .985f * reveal);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .18f, .29f, .94f * reveal);
        DrawOutline(panel, 2f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 6f, panel.height),
            whiteTexture);
        GUI.color = Color.white;

        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = UsesEnglishContent() ? 17 : 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, .66f, .70f, reveal) }
        };
        GUI.Label(DissInvalidPopupRect(panel, 30f, 18f, 660f, 40f),
            SettingsText("这句还不能提交", "THIS BAR ISN'T READY"),
            titleStyle);

        var bodyStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = UsesEnglishContent() ? 12 : 14,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = new Color(.88f, .90f, .94f, reveal) }
        };
        var hasWords = DissWeaknessAnalyzer.ContainsLexicalContent(
            dissBattleBars);
        GUI.Label(DissInvalidPopupRect(panel, 48f, 65f, 624f, 70f),
            hasWords
                ? SettingsText(
                    "现在更像关键词列表。加上“谁 + 做了什么 / 是什么样”，组成一句完整攻击词。",
                    "IT READS LIKE A KEYWORD LIST. ADD WHO YOU'RE ATTACKING AND WHAT THEY DO OR ARE.")
                : Loc("diss.text.no_words"),
            bodyStyle);

        var example = DissInvalidPopupRect(panel, 62f, 142f, 596f, 48f);
        GUI.color = new Color(.055f, .018f, .030f, .96f * reveal);
        GUI.DrawTexture(example, whiteTexture);
        GUI.color = new Color(1f, .32f, .42f, .90f * reveal);
        GUI.DrawTexture(new Rect(example.x, example.y, 4f, example.height),
            whiteTexture);
        GUI.color = Color.white;
        var exampleStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 0, 0),
            normal = { textColor = new Color(1f, .76f, .79f, reveal) }
        };
        var exampleText = SettingsText(
            "例如：你只敢在镜头前装狠",
            "TRY: YOU ARE FAKE TOUGH, JUST A FAKE RAPPER.");
        while (exampleStyle.fontSize > 8 && exampleStyle.CalcSize(
                   new GUIContent(exampleText)).x > example.width - 12f)
            exampleStyle.fontSize--;
        GUI.Label(example, exampleText, exampleStyle);

        var closeButton = DissInvalidPopupRect(panel, 210f, 216f, 300f, 44f);
        GUI.color = new Color(.55f, .045f, .10f, .96f * reveal);
        GUI.DrawTexture(closeButton, whiteTexture);
        GUI.color = new Color(1f, .38f, .46f, reveal);
        DrawOutline(closeButton, 1f);
        GUI.color = Color.white;
        var closeStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 0, 0),
            normal = { textColor = new Color(1f, .88f, .89f, reveal) }
        };
        var closeText = SettingsText("回去改词", "EDIT THE BAR");
        while (closeStyle.fontSize > 8 && closeStyle.CalcSize(
                   new GUIContent(closeText)).x > closeButton.width - 12f)
            closeStyle.fontSize--;
        GUI.Label(closeButton, closeText, closeStyle);
        UseHandCursor(closeButton);
        if (UiButton(closeButton, GUIContent.none, GUIStyle.none))
        {
            dissInvalidSubmitPopupUntil = 0f;
            GUI.FocusControl("DissTextInput");
        }
        GUI.color = Color.white;
    }

    private static Rect DissInvalidPopupRect(Rect panel, float sourceX,
        float sourceY, float sourceWidth, float sourceHeight)
    {
        // The popup is authored in the 1672x941 battle plate coordinate space.
        // Its panel has already been scaled by DissPlateRect, so every child
        // offset must use that same scale instead of raw screen pixels.
        var scale = panel.width / 720f;
        return new Rect(panel.x + sourceX * scale,
            panel.y + sourceY * scale, sourceWidth * scale,
            sourceHeight * scale);
    }

    private void DrawDissStageRecordingState(Rect timer)
    {
        if (isArmingRecording)
        {
            var countdownStyle = new GUIStyle(titleStyle)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, .72f, .82f) }
            };
            GUI.Label(new Rect(timer.x, timer.y - 25f, timer.width, 22f),
                countInBeat > 0
                    ? SettingsText($"倒数 {countInBeat}", $"COUNT-IN {countInBeat}")
                    : SettingsText("连接麦克风", "CONNECTING MIC"), countdownStyle);
        }
        else if (isRecording)
        {
            var pulse = .68f + Mathf.Sin(Time.unscaledTime * 8f) * .25f;
            var onAirStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, .28f, .48f, pulse) }
            };
            GUI.Label(new Rect(timer.x, timer.y - 20f, timer.width, 18f),
                SettingsText("● 录音中", "● ON AIR"), onAirStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawDissStageTranscript()
    {
        var shown = isRecording ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shown);
        var viewport = DissPlateRect(402f, 753f, 624f, 165f);
        var contentHeight = Mathf.Max(viewport.height, rows.Count * 30f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 17f, contentHeight));
        var style = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 11,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(7, 7, 2, 1),
            normal = { textColor = new Color(.47f, 1f, .58f) }
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            // Match the first transcript row exactly: reserve the numbered
            // gutter and center the empty-state copy in the row's text cell.
            GUI.Label(new Rect(30f, 0f, viewport.width - 54f, 28f), empty, style);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var row = new Rect(0f, index * 30f, viewport.width - 20f, 28f);
            GUI.color = new Color(.006f, .055f, .050f, .66f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(row.x + 2f, row.y, 26f, row.height),
                $"{index + 1}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 30f, row.y, row.width - 34f, row.height),
                rows[index], style);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
    }

    private void DrawDissStageTargets()
    {
        for (var index = 0; index < 3; index++)
        {
            var chip = DissPlateRect(1038f + index * 165f, 718f, 153f, 80f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            DrawDissTargetChip(chip, dissWeakPointChipLabels[index], hit);
        }
        var score = DissPlateRect(1038f, 810f, 512f, 31f);
        var scoreStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce }
        };
        GUI.Label(score,
            $"DISS ×{dissPreviewWeakHits}     RHYME ×{dissPreviewRhymeHits}     WORDPLAY {dissPreviewWordplay}%     DMG {dissPreviewDamage:00}",
            scoreStyle);
    }

    private void DrawDissStageProcessing()
    {
        // The stage artwork already contains a recessed terminal here. Draw
        // only live status and progress; another opaque panel created the
        // large black slab seen over the lower console.
        var statusRect = DissPlateRect(118f, 748f, 850f, 96f);
        var message = !string.IsNullOrWhiteSpace(dissOpponentLastBar)
            ? Loc("diss.opponent.counter.settling")
            : dissLastSubmissionRepeated
                ? Loc("diss.text.repeat")
            : SettingsText("现场正在结算押韵、弱点命中与踩拍……",
                "CALCULATING RHYMES, DISS TARGETS AND POCKET...");
        var style = new GUIStyle(subtitleStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = new Color(.95f, .55f, .59f) }
        };
        GUI.Label(statusRect, message, style);
        DrawDissCrowdBar(DissPlateRect(335f, 883f, 648f, 9f),
            Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
    }

    private void DrawDissScoreBreakdownAnimation()
    {
        if (!dissScoreBreakdownActive || dissScoreBreakdownStep < 0) return;

        const float panelSourceX = 466f;
        const float panelSourceWidth = 740f;
        var bandanaBonus = DissBandanaAttackBonus();
        var hasBandanaBonus = bandanaBonus > 0;
        var panelSourceY = hasBandanaBonus ? 292f : 316f;
        var panelSourceHeight = hasBandanaBonus ? 342f : 302f;
        var panel = DissPlateRect(panelSourceX, panelSourceY,
            panelSourceWidth, panelSourceHeight);
        GUI.color = new Color(.002f, .005f, .011f, .965f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .84f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        var headerStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = UsesEnglishContent() ? 13 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce }
        };
        GUI.Label(DissPlateRect(panelSourceX + 18f, panelSourceY + 10f,
            panelSourceWidth - 36f, 30f), Loc("diss.breakdown.header"),
            headerStyle);

        var weakBonus = dissLastWeakHits * 15;
        var rhymeBonus = dissLastRhymeHits * 15;
        var wordplayBonus = Mathf.RoundToInt(dissPreviewWordplay * .12f);
        DrawDissBreakdownRow(panelSourceX, panelSourceY, panelSourceWidth, 0,
            LocFormat("diss.breakdown.weakness", dissLastWeakHits),
            weakBonus, warning);
        DrawDissBreakdownRow(panelSourceX, panelSourceY, panelSourceWidth, 1,
            LocFormat("diss.breakdown.rhyme", dissLastRhymeHits),
            rhymeBonus, new Color(.76f, .48f, 1f));
        DrawDissBreakdownRow(panelSourceX, panelSourceY, panelSourceWidth, 2,
            LocFormat("diss.breakdown.wordplay", dissPreviewWordplay),
            wordplayBonus, beatIce);
        DrawDissBreakdownRow(panelSourceX, panelSourceY, panelSourceWidth, 3,
            Loc("diss.breakdown.base"), 12,
            new Color(.70f, .72f, .78f));
        if (hasBandanaBonus)
            DrawDissBreakdownRow(panelSourceX, panelSourceY,
                panelSourceWidth, 4,
                Loc("diss.breakdown.bandana"), bandanaBonus, acid);

        var totalStep = hasBandanaBonus ? 5 : 4;
        if (dissScoreBreakdownStep >= totalStep)
        {
            var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                (Time.unscaledTime - dissScoreBreakdownStepStartedAt) / .30f));
            var displayedDamage = Mathf.RoundToInt(dissLastDamage * reveal);
            var total = DissPlateRect(panelSourceX + 128f,
                panelSourceY + panelSourceHeight - 58f +
                (1f - reveal) * 12f,
                panelSourceWidth - 256f, 44f);
            GUI.color = new Color(.10f, .015f, .025f, .96f * reveal);
            GUI.DrawTexture(total, whiteTexture);
            GUI.color = new Color(1f, .20f, .34f, reveal);
            DrawOutline(total, 2f);
            GUI.color = Color.white;
            var totalStyle = new GUIStyle(titleStyle)
            {
                fontSize = UsesEnglishContent() ? 18 : 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, .72f, .76f, reveal) }
            };
            GUI.Label(total,
                $"{Loc("diss.breakdown.total")}  +{displayedDamage}",
                totalStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawDissBreakdownRow(float panelSourceX, float panelSourceY,
        float panelSourceWidth, int index, string label, int bonus,
        Color accent)
    {
        if (dissScoreBreakdownStep < index) return;
        var reveal = index < dissScoreBreakdownStep ? 1f :
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                (Time.unscaledTime - dissScoreBreakdownStepStartedAt) / .16f));
        var row = DissPlateRect(
            panelSourceX + 54f + (1f - reveal) * 54f,
            panelSourceY + 47f + index * 42f,
            panelSourceWidth - 108f, 34f);
        GUI.color = new Color(.018f, .022f, .034f, .95f * reveal);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, reveal);
        GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
        GUI.color = Color.white;

        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 12 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.88f, .90f, .94f, reveal) }
        };
        var bonusStyle = new GUIStyle(labelStyle)
        {
            fontSize = UsesEnglishContent() ? 14 : 16,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = new Color(accent.r, accent.g, accent.b, reveal) }
        };
        GUI.Label(new Rect(row.x + 18f, row.y, row.width - 132f,
            row.height), label, labelStyle);
        GUI.Label(new Rect(row.xMax - 120f, row.y, 102f, row.height),
            $"+{bonus}", bonusStyle);
    }

    private void DrawDissStageResult()
    {
        var won = DissPlayerWon();
        var panel = DissPlateRect(260f, 708f, 760f, 216f);
        var revealElapsed = Time.unscaledTime -
            (dissChainCeremonyStartedAt + DissChainCeremonyDuration);
        DrawDissResultCard(panel, won, dissBattleLog, revealElapsed);

        var returnButton = DissPlateRect(1065f, 822f, 508f, 102f);
        if (DrawDissReturnButton(returnButton))
            CloseDissBattle();
    }

    private void DrawDissResultCard(Rect panel, bool won, string message,
        float revealElapsed)
    {
        var accent = won ? acid : warning;

        GUI.color = new Color(0f, 0f, 0f, .42f);
        GUI.DrawTexture(new Rect(panel.x + 4f, panel.y + 5f,
            panel.width, panel.height), whiteTexture);
        GUI.color = new Color(.004f, .012f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .72f);
        DrawOutline(panel, 2f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 3f),
            whiteTexture);

        var kickerStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            normal = { textColor = new Color(.70f, .72f, .78f) }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 18f, panel.y + 8f,
                panel.width - 102f, 16f),
            won ? SettingsText("对战结算 // 胜利", "BATTLE RESULT // VICTORY")
                : SettingsText("对战结算 // 失败", "BATTLE RESULT // DEFEAT"),
            kickerStyle);

        var badge = new Rect(panel.xMax - 68f, panel.y + 9f, 50f, 31f);
        GUI.color = new Color(accent.r, accent.g, accent.b, .11f);
        GUI.DrawTexture(badge, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .72f);
        DrawOutline(badge, 1f);
        GUI.color = Color.white;
        var badgeStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 12 : 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = accent }
        };
        GUI.Label(badge, won ? SettingsText("胜", "WIN")
            : SettingsText("负", "LOSS"), badgeStyle);

        var titleRect = new Rect(panel.x + 18f, panel.y + 23f,
            panel.width - 112f, 30f);
        var resultTitle = won
            ? SettingsText("你控制了全场", "YOU CONTROLLED THE CROWD")
            : SettingsText("金链交出去了", "CHAIN FORFEITED");
        var resultStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = UsesEnglishContent() ? 18 : 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = accent }
        };
        var titleContent = new GUIContent(resultTitle);
        while (resultStyle.fontSize > 14 &&
               resultStyle.CalcSize(titleContent).x > titleRect.width)
            resultStyle.fontSize--;
        GUI.Label(titleRect, resultTitle, resultStyle);

        GUI.color = new Color(accent.r, accent.g, accent.b, .34f);
        GUI.DrawTexture(new Rect(panel.x + 18f, panel.y + 55f,
            panel.width - 36f, 1f), whiteTexture);
        GUI.color = Color.white;

        var messageRect = new Rect(panel.x + 18f, panel.y + 61f,
            panel.width - 36f, 36f);
        GUI.color = new Color(accent.r, accent.g, accent.b, .09f);
        GUI.DrawTexture(messageRect, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, .82f);
        GUI.DrawTexture(new Rect(messageRect.x, messageRect.y, 3f,
            messageRect.height), whiteTexture);
        GUI.color = Color.white;
        var messageTextRect = new Rect(messageRect.x + 11f, messageRect.y,
            messageRect.width - 20f, messageRect.height);
        var messageStyle = new GUIStyle(smallStyle)
        {
            fontSize = UsesEnglishContent() ? 12 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(.94f, .95f, .98f) }
        };
        var messageContent = new GUIContent(message ?? "");
        while (messageStyle.fontSize > 10 &&
               messageStyle.CalcHeight(messageContent, messageTextRect.width) >
               messageTextRect.height)
            messageStyle.fontSize--;
        GUI.Label(messageTextRect, message, messageStyle);

        var rewardArea = new Rect(panel.x + 18f, panel.y + 103f,
            panel.width - 36f, panel.height - 113f);
        const float rewardGap = 6f;
        var rewardWidth = (rewardArea.width - rewardGap * 2f) / 3f;
        DrawDissRewardChip(new Rect(rewardArea.x, rewardArea.y,
                rewardWidth, rewardArea.height),
            SettingsText("粉丝", "FANS"), dissResultFanDelta,
            revealElapsed, 0);
        DrawDissRewardChip(new Rect(rewardArea.x + rewardWidth + rewardGap,
                rewardArea.y, rewardWidth, rewardArea.height),
            SettingsText("街头声望", "STREET REP"), dissResultStreetDelta,
            revealElapsed, 1);
        DrawDissRewardChip(new Rect(rewardArea.x +
                (rewardWidth + rewardGap) * 2f, rewardArea.y,
                rewardWidth, rewardArea.height),
            SettingsText("互联网流量", "NET TRAFFIC"),
            dissResultTrafficDelta, revealElapsed, 2);
        GUI.color = Color.white;
    }

    private void DrawDissRewardChip(Rect rect, string label, int delta,
        float revealElapsed, int index)
    {
        var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
            (revealElapsed - index * .16f) / .42f));
        var positive = delta >= 0;
        var color = positive ? acid : warning;
        var shifted = new Rect(rect.x, rect.y + (1f - reveal) * 9f,
            rect.width, rect.height);

        GUI.color = new Color(.018f, .024f, .028f, .92f * reveal);
        GUI.DrawTexture(shifted, whiteTexture);
        GUI.color = new Color(color.r, color.g, color.b, .60f * reveal);
        DrawOutline(shifted, 1f);
        GUI.DrawTexture(new Rect(shifted.x, shifted.y, 3f,
            shifted.height), whiteTexture);
        GUI.color = Color.white;

        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = UsesEnglishContent() ? 13 : 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(color.r, color.g, color.b,
                reveal) }
        };
        var shownDelta = Mathf.RoundToInt(delta * reveal);
        var sign = shownDelta > 0 ? "+" : "";
        var valueText = $"{label}  {sign}{shownDelta:N0}";
        var valueContent = new GUIContent(valueText);
        while (valueStyle.fontSize > 9 &&
               valueStyle.CalcSize(valueContent).x > shifted.width - 20f)
            valueStyle.fontSize--;
        GUI.Label(new Rect(shifted.x + 10f, shifted.y + 4f,
                shifted.width - 20f, shifted.height - 8f),
            valueText, valueStyle);
    }

    private bool DrawDissReturnButton(Rect rect)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var accent = hovered ? new Color(1f, .25f, .42f) : warning;

        GUI.color = new Color(0f, 0f, 0f, .44f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = pressed
            ? new Color(.12f, .008f, .018f, .98f)
            : new Color(.055f, .008f, .016f, .97f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            hovered ? .92f : .62f);
        DrawOutline(rect, 2f);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 7f, 4f,
            rect.height - 14f), whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            hovered ? .18f : .10f);
        GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 7f,
            rect.width - 20f, rect.height - 14f), whiteTexture);
        GUI.color = Color.white;

        var mainStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = UsesEnglishContent() ? 15 : 17,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        var subStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.72f, .55f, .61f) }
        };
        GUI.Label(new Rect(rect.x + 26f, rect.y + 9f,
                rect.width - 76f, 28f),
            SettingsText("返回通讯录", "RETURN TO CONTACTS"), mainStyle);
        GUI.Label(new Rect(rect.x + 27f, rect.y + 37f,
                rect.width - 78f, 18f),
            SettingsText("退出地下擂台", "EXIT THE UNDERGROUND"), subStyle);
        var arrowStyle = new GUIStyle(mainStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = accent }
        };
        GUI.Label(new Rect(rect.xMax - 48f, rect.y + 10f, 34f,
            rect.height - 20f), "›", arrowStyle);

        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawDissBattle()
    {
        EnsureCleanDissMeterPlates();
        if (dissBattleStagePlateTexture != null)
        {
            DrawDissStageBattle();
            DrawDissFinalComebackOverlay();
            return;
        }
        if (dissBattleRuntimePlateTexture == null)
        {
            DrawLegacyDissBattle();
            DrawDissFinalComebackOverlay();
            return;
        }

        GUI.color = Color.white;
        GUI.DrawTexture(DissPlateRect(0f, 0f, 1672f, 941f),
            dissBattleRuntimePlateTexture, ScaleMode.StretchToFill);
        DrawDissCrowdAnimation();
        DrawDissFighterAnimations();

        var compactHeader = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var roundStyle = new GUIStyle(compactHeader)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = warning }
        };
        var cyanHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = beatIce }
        };
        var redHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = warning }
        };

        GUI.Label(DissPlateRect(1302f, 28f, 236f, 62f),
            DissBattleRoundHeader(), roundStyle);
        DrawDissRotatedFittedLabel(DissPlateRect(328f, 187f, 405f, 45f),
            $"{DisplayPlayerId()} // UNDERGO", cyanHeader, 6f);
        DrawDissRotatedFittedLabel(DissPlateRect(1010f, 187f, 424f, 45f),
            DissOpponent + " // " + DissOpponentTag, redHeader, -6f);

        if (dissBattlePhase == 1 &&
            (dissOpponentVoiceGenerating ||
             !string.IsNullOrWhiteSpace(dissOpponentLastBar)))
        {
            var opponentVerseStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Clip,
                wordWrap = true,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = new Color(.94f, .64f, .70f) }
            };
            DrawDissRotatedLabel(DissPlateRect(1020f, 225f, 350f, 68f),
                VisibleOpponentDissBar(), opponentVerseStyle, -6f);
        }

        // Keep the runtime bars inside the dark glass wells painted into the
        // battle plate. The previous full-size rectangles covered the bezel
        // and the opponent bar visibly escaped its skewed panel.
        var playerCrowdRect = DissPlateRect(350f, 309f, 310f, 27f);
        playerCrowdRect.position += DissComebackHeroShake();
        DrawDissCrowdBar(playerCrowdRect,
            dissPlayerCrowd, new Color(.10f, .70f, .82f), 6f);
        DrawDissCrowdBar(DissPlateRect(1024f, 312f, 292f, 27f),
            dissOpponentCrowd, new Color(.72f, .10f, .24f), -6f);
        GUI.Label(DissPlateRect(335f, 352f, 360f, 25f),
            SettingsText($"♥ {dissPlayerCrowd:000}　观众支持",
                $"♥ {dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);
        GUI.Label(DissPlateRect(1007f, 352f, 356f, 25f),
            SettingsText($"♥ {dissOpponentCrowd:000}　观众支持",
                $"♥ {dissOpponentCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        var feedStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            normal = { textColor = new Color(.55f, 1f, .38f) },
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var feed = dissBattleLog;
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            feed += SettingsText($"\n对方：{dissOpponentLastBar}",
                $"\nOPPONENT: {dissOpponentLastBar}");
        GUI.Label(DissPlateRect(446f, 484f, 606f, 92f), feed, feedStyle);

        DrawDissKnifeAnimation();

        if (dissBattlePhase == 0)
            DrawDissRuntimeRecordingDeck();
        else if (dissBattlePhase == 1)
            DrawDissRuntimeProcessing();
        else
            DrawDissRuntimeResult();

        var exit = DissPlateRect(22f, 18f, 205f, 96f);
        GUI.Label(DissPlateRect(66f, 78f, 116f, 22f),
            SettingsText("退出", "EXIT"), phoneNavStyle);
        if (!DissComebackBlocksBattleUi) UseHandCursor(exit);
        if (!DissComebackBlocksBattleUi && UiButton(exit, new GUIContent("", SettingsText(
                "离开地下擂台", "LEAVE THE UNDERGROUND BATTLE")), GUIStyle.none))
            CloseDissBattle();
        DrawDissInvalidSubmissionPopup();
        DrawDissFinalComebackOverlay();
        GUI.color = Color.white;
    }

    private void EnsureCleanDissMeterPlates()
    {
        if (dissBattleStagePlateTexture == null ||
            dissBattleStagePlateTexture.name !=
            "DissBattleStagePlateUnifiedV2")
        {
            var unifiedStage = Resources.Load<Texture2D>(
                "UI/DissBattleStagePlateUnifiedV2");
            if (unifiedStage != null)
                dissBattleStagePlateTexture = unifiedStage;
            else
            {
                var textStage = Resources.Load<Texture2D>(
                    "UI/DissBattleStagePlateTextConsole");
                if (textStage != null)
                    dissBattleStagePlateTexture = textStage;
                else
                {
                    var cleanStage = Resources.Load<Texture2D>(
                        "UI/DissBattleStagePlateCleanMeter");
                    if (cleanStage != null)
                        dissBattleStagePlateTexture = cleanStage;
                }
            }
        }
        if (dissBattleRuntimePlateTexture == null ||
            dissBattleRuntimePlateTexture.name != "DissBattleRuntimePlateCleanMeter")
        {
            var cleanRuntime =
                Resources.Load<Texture2D>("UI/DissBattleRuntimePlateCleanMeter");
            if (cleanRuntime != null)
                dissBattleRuntimePlateTexture = cleanRuntime;
        }
    }

    private static void ConfigureDissAnimationTexture(Texture2D texture)
    {
        if (texture == null) return;
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
    }

    private void DrawDissCrowdAnimation()
    {
        if (dissCrowdFramesTexture == null) return;
        var energy = isRecording || dissBattlePhase == 1 ? 1f : .66f;
        var visualTime = DissBattleVisualTime;
        var frame = Mathf.FloorToInt(visualTime * (3.2f + energy * 2.4f)) % 4;
        var bob = Mathf.Round(Mathf.Max(0f,
            Mathf.Sin(visualTime * 5.4f)) * 3f);
        var crowd = DissPlateRect(526f, 156f - bob, 620f, 258f);

        // The unified sheet is tightly cropped: sample the complete height of
        // each frame and keep it behind the central meter and fighter layer.
        GUI.color = new Color(1f, 1f, 1f, .82f);
        GUI.DrawTextureWithTexCoords(crowd, dissCrowdFramesTexture,
            new Rect(frame * .25f, 0f, .25f, 1f), true);

        GUI.color = Color.white;
    }

    private void DrawDissFighterAnimations()
    {
        DrawDissFighterFrame(dissPlayerFramesTexture,
            DissPlateRect(48f, 157f, 236f, 242f), true,
            dissBattlePhase == 0,
            DissBattleVisualTime < dissPlayerHitUntil, 6f);
        DrawDissFighterFrame(dissOpponentFramesTexture,
            DissPlateRect(1395f, 153f, 232f, 244f), false,
            dissBattlePhase == 1,
            DissBattleVisualTime < dissOpponentHitUntil, -6f);
    }

    private void DrawDissFighterFrame(Texture2D sheet, Rect screen,
        bool player, bool active, bool hit, float rotation)
    {
        if (sheet == null) return;
        var speed = active ? 7.5f : 2.2f;
        var visualTime = DissBattleVisualTime;
        var frame = Mathf.FloorToInt(visualTime * speed +
                                    (player ? 0f : 1f)) % 4;
        var bob = active
            ? Mathf.Round(Mathf.Sin(visualTime * speed) * 2f)
            : 0f;
        var shake = hit
            ? Mathf.Round(Mathf.Sin(visualTime * 48f) * 5f)
            : 0f;
        var comebackShake = player ? DissComebackHeroShake() : Vector2.zero;
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(rotation, screen.center);

        // Cover the static baked portrait with a CRT well, then place the
        // transparent full-body animation inside without stretching it.
        GUI.color = new Color(.003f, .007f, .015f, .97f);
        GUI.DrawTexture(new Rect(screen.x + 4f, screen.y + 4f,
            screen.width - 8f, screen.height - 8f), whiteTexture);
        GUI.color = player
            ? new Color(.03f, .25f, .34f, .22f)
            : new Color(.38f, .015f, .055f, .22f);
        for (var y = screen.y + 9f; y < screen.yMax - 8f; y += 6f)
            GUI.DrawTexture(new Rect(screen.x + 6f, y,
                screen.width - 12f, 1f), whiteTexture);

        var fighterHeight = screen.height * .92f;
        var fighterWidth = fighterHeight * .62f;
        var fighter = new Rect(
            Mathf.Round(screen.center.x - fighterWidth * .5f + shake +
                comebackShake.x),
            Mathf.Round(screen.yMax - fighterHeight - 4f + bob +
                comebackShake.y),
            fighterWidth, fighterHeight);
        GUI.color = hit && Mathf.Repeat(visualTime * 12f, 1f) > .5f
            ? new Color(1f, .72f, .72f, 1f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(fighter, sheet,
            new Rect(frame * .25f, .10f, .25f, .80f), true);
        GUI.color = Color.white;
        GUI.matrix = oldMatrix;
    }

    private static Rect DissPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        const float textureWidth = 1672f;
        const float textureHeight = 941f;
        var scale = 1180f / textureWidth;
        var top = (760f - textureHeight * scale) * .5f;
        return new Rect(sourceX * scale, top + sourceY * scale,
            sourceWidth * scale, sourceHeight * scale);
    }

    private static void DrawDissRotatedLabel(Rect rect, string text,
        GUIStyle style, float rotationDegrees)
    {
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(rotationDegrees, rect.center);
        GUI.Label(rect, text, style);
        GUI.matrix = oldMatrix;
    }

    private static void DrawDissRotatedFittedLabel(Rect rect, string text,
        GUIStyle style, float rotationDegrees)
    {
        const float horizontalInset = 6f;
        var fittedRect = new Rect(rect.x + horizontalInset, rect.y,
            Mathf.Max(1f, rect.width - horizontalInset * 2f), rect.height);
        var fittedStyle = new GUIStyle(style)
        {
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var content = new GUIContent(text ?? "");
        while (fittedStyle.fontSize > 10 &&
               fittedStyle.CalcSize(content).x > fittedRect.width)
            fittedStyle.fontSize--;
        DrawDissRotatedLabel(fittedRect, text, fittedStyle,
            rotationDegrees);
    }

    private void DrawDissRuntimeRecordingDeck()
    {
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        var timerStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce },
            wordWrap = false
        };
        GUI.Label(DissPlateRect(137f, 827f, 176f, 55f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            timerStyle);

        DrawDissVerticalInputMeter(DissPlateRect(342f, 670f, 38f, 137f));

        var recordButton = DissPlateRect(142f, 653f, 170f, 166f);
        var stopButton = DissPlateRect(315f, 805f, 105f, 94f);
        var retakeButton = DissPlateRect(1000f, 807f, 135f, 100f);
        var submitButton = DissPlateRect(1138f, 805f, 395f, 104f);

        var recordEnabled = !isRecording;
        GUI.enabled = recordEnabled;
        UseHandCursor(recordButton);
        if (UiButton(recordButton, new GUIContent("", isRecording
                ? SettingsText("录音中，按 STOP 结束", "RECORDING — PRESS STOP")
                : SettingsText("开始录音", "START RECORDING")), GUIStyle.none))
        {
            dissRecordPressedUntil = Time.unscaledTime + .10f;
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (!isRecording)
                BeginDissRecording();
        }
        var stopEnabled = isRecording || isArmingRecording;
        GUI.enabled = stopEnabled;
        UseHandCursor(stopButton);
        if (UiButton(stopButton, GUIContent.none, GUIStyle.none))
        {
            dissStopPressedUntil = Time.unscaledTime + .14f;
            if (isArmingRecording) CancelRecordingCountIn();
            else StopRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording &&
                      (isTranscribing || dissTranscriptReady || vocalClip != null);
        UseHandCursor(retakeButton);
        if (UiButton(retakeButton, GUIContent.none, GUIStyle.none))
            ResetDissTake();

        var submitEnabled = !isRecording && !isArmingRecording &&
                            !isTranscribing && !dissSemanticAnalysisPending &&
                            !string.IsNullOrWhiteSpace(dissBattleBars);
        GUI.enabled = submitEnabled;
        UseHandCursor(submitButton);
        if (UiButton(submitButton, GUIContent.none, GUIStyle.none))
        {
            dissSubmitPressedUntil = Time.unscaledTime + .14f;
            TrySubmitPlayerDiss();
        }
        GUI.enabled = true;

        DrawDissRecordButtonFeedback(recordButton, recordEnabled);
        DrawDissDeckButtonFeedback(stopButton, submitButton,
            stopEnabled, submitEnabled);

        DrawDissRuntimeTranscript();
        DrawDissRuntimeTargets();
    }

    private void DrawDissDeckButtonFeedback(Rect stopButton, Rect submitButton,
        bool stopEnabled, bool submitEnabled)
    {
        var mouse = Event.current.mousePosition;
        var mouseHeld = Input.GetMouseButton(0);
        var stopHovered = stopEnabled && stopButton.Contains(mouse);
        var submitHovered = submitEnabled && submitButton.Contains(mouse);
        var stopPressed = stopEnabled &&
                          (stopHovered && mouseHeld ||
                           Time.unscaledTime < dissStopPressedUntil);
        var submitPressed = submitEnabled &&
                            (submitHovered && mouseHeld ||
                             Time.unscaledTime < dissSubmitPressedUntil);

        if (studioLampGlowTexture != null && (stopHovered || stopPressed))
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                stopPressed ? .24f : .15f);
            GUI.DrawTexture(new Rect(stopButton.x - 8f, stopButton.y - 8f,
                stopButton.width + 16f, stopButton.height + 16f),
                studioLampGlowTexture);
        }

        if (!stopEnabled)
        {
            GUI.color = new Color(.001f, .006f, .009f, .32f);
            if (studioLampGlowTexture != null)
                GUI.DrawTexture(stopButton, studioLampGlowTexture);
        }
        else if (stopPressed)
        {
            // Radial shading keeps the feedback inside the circular socket.
            GUI.color = new Color(.001f, .007f, .011f, .52f);
            if (studioLampGlowTexture != null)
                GUI.DrawTexture(stopButton, studioLampGlowTexture);
            var cap = new Rect(stopButton.center.x - stopButton.width * .13f,
                stopButton.center.y - stopButton.height * .10f + 2f,
                stopButton.width * .26f, stopButton.height * .20f);
            GUI.color = new Color(.07f, .52f, .62f, .96f);
            GUI.DrawTexture(cap, whiteTexture);
            GUI.color = new Color(.50f, .94f, 1f, .52f);
            GUI.DrawTexture(new Rect(cap.x + 1f, cap.y + 1f,
                cap.width - 2f, 1f), whiteTexture);
        }
        else if (stopHovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .20f);
            GUI.DrawTexture(new Rect(stopButton.x + 6f, stopButton.y + 6f,
                stopButton.width - 12f, 2f), whiteTexture);
        }

        var submitFace = new Rect(submitButton.x + 6f, submitButton.y + 7f,
            submitButton.width - 12f, submitButton.height - 14f);
        if (!submitEnabled)
        {
            GUI.color = new Color(.008f, .004f, .009f, .42f);
            GUI.DrawTexture(submitFace, whiteTexture);
        }
        else if (submitPressed)
        {
            // Dark top edge + bright lower edge reads as a depressed hardware
            // key while preserving the art and label baked into the plate.
            GUI.color = new Color(.012f, .004f, .010f, .46f);
            GUI.DrawTexture(new Rect(submitFace.x + 2f, submitFace.y + 3f,
                submitFace.width - 4f, submitFace.height - 5f), whiteTexture);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .82f);
            GUI.DrawTexture(new Rect(submitFace.x + 3f, submitFace.yMax - 3f,
                submitFace.width - 6f, 2f), whiteTexture);
        }
        else if (submitHovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .11f);
            GUI.DrawTexture(submitFace, whiteTexture);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f);
            GUI.DrawTexture(new Rect(submitFace.x + 2f, submitFace.y + 2f,
                submitFace.width - 4f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawDissRecordButtonFeedback(Rect recordButton, bool enabled)
    {
        if (!enabled || studioLampGlowTexture == null) return;

        var mouse = Event.current.mousePosition;
        var hovered = recordButton.Contains(mouse);
        var pressed = Time.unscaledTime < dissRecordPressedUntil ||
                      hovered && Input.GetMouseButton(0);
        if (!hovered && !pressed) return;

        // The hit area includes the label and bezel, but feedback belongs only
        // to the red circular cap. Never repaint or move the surrounding deck.
        var cap = new Rect(
            recordButton.center.x - recordButton.width * .34f,
            recordButton.y + recordButton.height * .04f,
            recordButton.width * .68f,
            recordButton.height * .66f);
        GUI.color = pressed
            ? new Color(.04f, .002f, .008f, .28f)
            : new Color(beatRose.r, beatRose.g, beatRose.b, .10f);
        GUI.DrawTexture(cap, studioLampGlowTexture);
        GUI.color = Color.white;
    }

    private void DrawDissRuntimeTranscript()
    {
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = DissPlateRect(425f, 657f, 550f, 218f);
        var contentHeight = Mathf.Max(viewport.height, rows.Count * 37f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 17f, contentHeight));
        var transcriptStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 2, 1),
            normal = { textColor = new Color(.47f, 1f, .58f) }
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(34f, 0f, viewport.width - 58f, 34f),
                empty, transcriptStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var row = new Rect(0f, index * 37f, viewport.width - 20f, 34f);
            GUI.color = new Color(.012f, .065f, .058f, .58f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(row.x + 3f, row.y, 30f, row.height),
                $"{index + 1}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 34f, row.y, row.width - 38f, row.height),
                rows[index], transcriptStyle);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
    }

    private void DrawDissRuntimeTargets()
    {
        for (var index = 0; index < 3; index++)
        {
            var chip = DissPlateRect(1000f + index * 154f, 657f, 144f, 58f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            DrawDissTargetChip(chip, dissWeakPointChipLabels[index], hit);
        }

        DrawDissRuntimeScore(DissPlateRect(1000f, 728f, 145f, 68f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissRuntimeScore(DissPlateRect(1151f, 728f, 145f, 68f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.78f, .58f, 1f));
        DrawDissRuntimeScore(DissPlateRect(1303f, 728f, 145f, 68f),
            $"WORDPLAY {dissPreviewWordplay}%", beatIce);
        DrawDissRuntimeScore(DissPlateRect(1454f, 728f, 100f, 68f),
            $"DMG {dissPreviewDamage:00}", warning);
    }

    private void DrawDissTargetChip(Rect chip, string label, bool hit)
    {
        // The plate owns the glass, bevel, border and wear. Draw only live text
        // here so the target reads as part of the hardware instead of a patch.
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 12 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero,
            normal = { textColor = hit ? acid : new Color(.82f, .71f, .24f) }
        };
        var labelRect = new Rect(chip.x, chip.y - chip.height * .09f,
            chip.width, chip.height);
        GUI.color = Color.white;
        GUI.Label(labelRect, hit ? $"✓ {label}" : label, style);
    }

    private void DrawDissRuntimeScore(Rect rect, string text, Color color)
    {
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = color }
        };
        GUI.Label(rect, text, style);
    }

    private void DrawDissVerticalInputMeter(Rect rect)
    {
        // The microphone level is a small voice-only RMS value. The old meter
        // multiplied it by 24 and drew one solid rectangle, which made normal
        // speech look permanently clipped. Map the useful vocal range first,
        // then render it as a compact LED ladder that fits the baked bezel.
        // A level meter should represent detected voice, not merely an open
        // microphone. During count-in it stays dark; while recording, ambient
        // noise and Beat leakage are rejected by the same voice classifier
        // used by live transcription.
        var active = isRecording;
        var detectedVoice = active && liveInputLikelyVoice &&
                            liveInputLevel > .004f;
        var target = detectedVoice
            ? Mathf.Pow(Mathf.InverseLerp(.004f, .17f, liveInputLevel), .78f)
            : 0f;

        if (Event.current.type == EventType.Repaint)
        {
            var delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (!active)
            {
                ResetDissMicMeter();
            }
            else if (target >= dissMicDisplayLevel)
                dissMicDisplayLevel = Mathf.MoveTowards(
                    dissMicDisplayLevel, target, delta * 8.5f);
            else
                dissMicDisplayLevel = Mathf.MoveTowards(
                    dissMicDisplayLevel, target, delta * 5.5f);

            if (target <= 0f && dissMicDisplayLevel < .012f)
                dissMicDisplayLevel = 0f;

            if (target > 0f && dissMicDisplayLevel >= dissMicPeakLevel)
            {
                dissMicPeakLevel = dissMicDisplayLevel;
                dissMicPeakHoldUntil = Time.unscaledTime + .34f;
            }
            else if (Time.unscaledTime > dissMicPeakHoldUntil)
            {
                dissMicPeakLevel = Mathf.MoveTowards(
                    dissMicPeakLevel, dissMicDisplayLevel, delta * .7f);
            }
        }

        // The plate itself owns the bezel, smoked glass and dormant segments.
        // Painting nothing is the correct zero-volume state; only lit LEDs are
        // composited here, so there is no rectangular runtime patch anymore.
        var well = new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f);
        var segmentCount = rect.height > 70f ? 11 : 10;
        var gap = Mathf.Max(1f, well.height * .018f);
        var segmentHeight = (well.height - gap * (segmentCount - 1)) /
                            segmentCount;
        var litPosition = dissMicDisplayLevel * segmentCount;
        var peakIndex = Mathf.Clamp(
            Mathf.CeilToInt(dissMicPeakLevel * segmentCount) - 1,
            0, segmentCount - 1);

        for (var index = 0; index < segmentCount; index++)
        {
            var y = well.yMax - (index + 1) * segmentHeight - index * gap;
            var segment = new Rect(well.x + 1f, y,
                well.width - 2f, segmentHeight);
            var amount = Mathf.Clamp01(litPosition - index);
            if (amount <= .01f) continue;
            var zoneColor = index >= segmentCount - 2
                ? new Color(1f, .18f, .34f)
                : index >= segmentCount - 4
                    ? new Color(1f, .68f, .10f)
                    : new Color(.18f, .92f, .75f);

            GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                .12f * amount);
            GUI.DrawTexture(new Rect(segment.x - 1f, segment.y - 1f,
                segment.width + 2f, segment.height + 2f), whiteTexture);
            GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                .92f * amount);
            GUI.DrawTexture(segment, whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, .20f * amount);
            GUI.DrawTexture(new Rect(segment.x + 1f, segment.y + 1f,
                Mathf.Max(1f, segment.width - 2f),
                Mathf.Max(1f, segment.height * .20f)), whiteTexture);

            if (active && index == peakIndex && dissMicPeakLevel > .025f)
            {
                GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                    .92f);
                GUI.DrawTexture(new Rect(segment.x - 1f, segment.y,
                    1.5f, segment.height), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void ResetDissMicMeter()
    {
        dissMicDisplayLevel = 0f;
        dissMicPeakLevel = 0f;
        dissMicPeakHoldUntil = 0f;
    }

    private void DrawDissRuntimeProcessing()
    {
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        GUI.color = new Color(.004f, .025f, .025f, .88f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        var message = !string.IsNullOrWhiteSpace(dissOpponentLastBar)
            ? Loc("diss.opponent.counter.settling")
            : dissLastSubmissionRepeated
                ? Loc("diss.text.repeat")
                : SettingsText("现场正在结算押韵、弱点命中与踩拍……",
                    "CALCULATING RHYMES, DISS TARGETS AND POCKET...");
        GUI.Label(new Rect(panel.x + 20f, panel.y + 24f,
                panel.width - 40f, 52f),
            message, subtitleStyle);
        DrawDissCrowdBar(new Rect(panel.x + 22f, panel.y + 91f,
                panel.width - 44f, 18f),
            Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 125f,
                panel.width - 40f, 42f),
            $"DISS HIT ×{dissLastWeakHits}   RHYME ×{dissLastRhymeHits}   DAMAGE {dissLastDamage}",
            smallStyle);
    }

    private void DrawDissRuntimeResult()
    {
        var won = DissPlayerWon();
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        var message = !string.IsNullOrWhiteSpace(dissBattleLog)
            ? dissBattleLog
            : won
                ? SettingsText("观众开始复读你的 Punchline。对手说自己今天状态不好。",
                    "THE CROWD IS REPEATING YOUR PUNCHLINE. YOUR OPPONENT BLAMES THE ROOM.")
                : SettingsText("你单膝跪地，把金链递给了对手。观众会记住这个画面。",
                    "YOU TOOK A KNEE AND HANDED OVER THE GOLD CHAIN. THE CROWD WILL REMEMBER THIS.");
        DrawDissResultCard(panel, won, message, 10f);

        var returnButton = DissPlateRect(1138f, 805f, 395f, 104f);
        if (DrawDissReturnButton(returnButton))
            CloseDissBattle();
    }

    private void DrawLegacyDissBattle()
    {
        GUI.color = new Color(.003f, .002f, .007f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.20f, .055f, .12f);
        GUI.DrawTexture(new Rect(30f, 22f, 1120f, 716f), whiteTexture);
        GUI.color = new Color(.012f, .008f, .018f);
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 706f), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 5f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(62f, 45f, 720f, 44f),
            "UNDERGROUND DISS // CROWD BATTLE", titleStyle);
        GUI.Label(new Rect(850f, 52f, 240f, 30f),
            DissBattleRoundHeader(), subtitleStyle);

        var opponentCard = new Rect(670f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(opponentCard, new Color(.070f, .022f, .046f),
            Time.unscaledTime < dissOpponentHitUntil, false);
        DrawDissAvatar(new Rect(opponentCard.x + 314f, opponentCard.y + 17f, 96f, 96f), false);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 14f, 282f, 30f),
            DissOpponent + " // " + DissOpponentTag, subtitleStyle);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 45f, 274f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(opponentCard.x + 20f, opponentCard.y + 72f, 274f, 20f),
            dissOpponentCrowd, warning);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 101f, 274f, 22f),
            SettingsText($"{dissOpponentCrowd:000}　弱点：{DissKeyword}",
                $"{dissOpponentCrowd:000}  WEAK SPOT: {DissKeyword}"),
            phoneNavStyle);

        var playerCard = new Rect(80f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(playerCard, new Color(.045f, .035f, .068f),
            Time.unscaledTime < dissPlayerHitUntil, false);
        DrawDissAvatar(new Rect(playerCard.x + 20f, playerCard.y + 17f, 96f, 96f), true);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 14f, 278f, 30f),
            $"{DisplayPlayerId()} // UNDERGO", subtitleStyle);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 45f, 250f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(playerCard.x + 132f, playerCard.y + 72f, 274f, 20f),
            dissPlayerCrowd, acid);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 101f, 274f, 22f),
            SettingsText($"{dissPlayerCrowd:000}　厂牌还没拔网线",
                $"{dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        GUI.color = new Color(.035f, .018f, .045f);
        GUI.DrawTexture(new Rect(536f, 112f, 108f, 114f), whiteTexture);
        GUI.color = warning;
        var versusStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(536f, 126f, 108f, 60f), "VS", versusStyle);
        DrawDissCrowdBar(new Rect(559f, 197f, 62f, 10f),
            Mathf.RoundToInt((dissPlayerCrowd + 100 - dissOpponentCrowd) * .5f), acid);
        GUI.color = Color.white;

        var logPanel = new Rect(80f, 266f, 1020f, 112f);
        DrawPhoneInsetPanel(logPanel, new Color(.030f, .022f, .040f), false, false);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 12f, logPanel.width - 36f, 26f),
            dissBattlePhase == 1 ? "DISS BACK // 对方正在组织语言" : "BATTLE FEED",
            subtitleStyle);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 42f, logPanel.width - 310f, 58f),
            dissBattleLog, bodyStyle);
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            GUI.Label(new Rect(logPanel.x + 715f, logPanel.y + 40f, 285f, 58f),
                $"对方：{dissOpponentLastBar}", smallStyle);

        DrawDissKnifeAnimation();

        var command = new Rect(70f, 394f, 1040f, 326f);
        DrawPhoneInsetPanel(command, new Color(.022f, .016f, .030f), false, false);
        if (dissBattlePhase == 0)
        {
            DrawDissRecordingDeck(command);
        }
        else if (dissBattlePhase == 1)
        {
            GUI.Label(new Rect(command.x + 28f, command.y + 30f, command.width - 56f, 42f),
                "现场正在结算押韵、背景命中与对方破防程度……", subtitleStyle);
            DrawDissCrowdBar(new Rect(command.x + 28f, command.y + 92f,
                    command.width - 56f, 24f),
                Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
            GUI.Label(new Rect(command.x + 28f, command.y + 134f, command.width - 56f, 42f),
                $"BACKGROUND HIT ×{dissLastWeakHits}　　RHYME CHAIN ×{dissLastRhymeHits}　　DAMAGE {dissLastDamage}",
                bodyStyle);
        }
        else
        {
            var won = DissPlayerWon();
            GUI.Label(new Rect(command.x + 28f, command.y + 26f, command.width - 56f, 50f),
                won ? "YOU CONTROLLED THE CROWD" : "YOU BECAME A REACTION IMAGE",
                titleStyle);
            GUI.Label(new Rect(command.x + 28f, command.y + 86f, command.width - 56f, 48f),
                !string.IsNullOrWhiteSpace(dissBattleLog)
                    ? dissBattleLog
                    : won
                        ? "观众开始复读你的 Punchline。对手说自己今天状态不好。"
                        : "你输了对战，但节目切片播放量很高。厂牌决定把失败算宣发。",
                bodyStyle);
            if (DrawPhoneActionButton(new Rect(command.x + 28f, command.y + 156f,
                    command.width - 56f, 48f), "返回通讯录 →", true))
                CloseDissBattle();
        }
        GUI.color = Color.white;
    }

    private void DrawDissCrowdBar(Rect rect, int value, Color fill,
        float rotationDegrees = 0f)
    {
        var oldMatrix = GUI.matrix;
        if (Mathf.Abs(rotationDegrees) > .01f)
            GUIUtility.RotateAroundPivot(rotationDegrees, rect.center);

        GUI.color = new Color(.006f, .010f, .016f, .96f);
        GUI.DrawTexture(rect, whiteTexture);

        var track = new Rect(rect.x + 2f, rect.y + 2f,
            Mathf.Max(0f, rect.width - 4f), Mathf.Max(0f, rect.height - 4f));
        GUI.color = new Color(.025f, .035f, .050f, .98f);
        GUI.DrawTexture(track, whiteTexture);

        var ratio = Mathf.Clamp01(value / 100f);
        var filledWidth = track.width * ratio;
        if (filledWidth > .5f)
        {
            var filled = new Rect(track.x, track.y, filledWidth, track.height);
            GUI.color = new Color(fill.r * .76f, fill.g * .76f,
                fill.b * .76f, 1f);
            GUI.DrawTexture(filled, whiteTexture);

            GUI.color = new Color(Mathf.Lerp(fill.r, 1f, .30f),
                Mathf.Lerp(fill.g, 1f, .30f),
                Mathf.Lerp(fill.b, 1f, .30f), .82f);
            GUI.DrawTexture(new Rect(filled.x, filled.y, filled.width, 2f),
                whiteTexture);

            // Hardware-style segment gaps make the meter feel embedded in the
            // illustrated console instead of pasted over it.
            GUI.color = new Color(.006f, .010f, .016f, .70f);
            for (var segment = 1; segment < 10; segment++)
            {
                var gapX = track.x + track.width * segment / 10f;
                if (gapX >= filled.xMax) break;
                GUI.DrawTexture(new Rect(gapX - 1f, track.y, 2f, track.height),
                    whiteTexture);
            }
        }
        GUI.color = Color.white;
        GUI.matrix = oldMatrix;
    }

    private void DrawDissRecordingDeck(Rect command)
    {
        var title = SettingsText("LIVE DISS // 实时唱词", "LIVE DISS // VOICE TRANSCRIPT");
        GUI.Label(new Rect(command.x + 20f, command.y + 10f, 590f, 28f),
            title, subtitleStyle);
        GUI.Label(new Rect(command.x + 615f, command.y + 10f, 395f, 28f),
            SettingsText("录音 → 识别 → 提交 → 伤害",
                "RECORD → RECOGNIZE → SUBMIT → DAMAGE"), phoneNavStyle);

        var controls = new Rect(command.x + 18f, command.y + 42f, 164f, 238f);
        DrawPhoneInsetPanel(controls, new Color(.030f, .020f, .042f),
            isRecording, false);
        GUI.Label(new Rect(controls.x + 10f, controls.y + 8f, controls.width - 20f, 20f),
            isRecording ? "ON AIR" : microphoneInputPreparing ? "CONNECTING" : "MIC READY",
            phoneNavStyle);
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        GUI.Label(new Rect(controls.x + 10f, controls.y + 31f, controls.width - 20f, 27f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            subtitleStyle);
        DrawDissInputMeter(new Rect(controls.x + 16f, controls.y + 64f,
            controls.width - 32f, 14f));

        var recordLabel = isArmingRecording
            ? SettingsText($"取消倒数 {countInBeat}", $"CANCEL {countInBeat}")
            : isRecording ? "STOP"
            : isTranscribing ? SettingsText("重新录", "RETAKE")
            : "RECORD";
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 91f,
                controls.width - 28f, 62f), recordLabel, true))
        {
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (isRecording)
                StopRecording();
            else
                BeginDissRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording &&
                      (isTranscribing || dissTranscriptReady || vocalClip != null);
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 162f,
                controls.width - 28f, 36f), SettingsText("重录", "RETAKE")))
            ResetDissTake();
        GUI.enabled = true;
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 202f,
                controls.width - 28f, 30f), SettingsText("退出", "EXIT")))
            CloseDissBattle();

        var transcriptPanel = new Rect(command.x + 192f, command.y + 42f, 548f, 238f);
        DrawPhoneInsetPanel(transcriptPanel, new Color(.008f, .025f, .030f), false, false);
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = new Rect(transcriptPanel.x + 8f, transcriptPanel.y + 8f,
            transcriptPanel.width - 16f, transcriptPanel.height - 36f);
        var contentHeight = Mathf.Max(viewport.height - 2f, rows.Count * 42f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 18f, contentHeight));
        var rowStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 14,
            richText = false,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 0, 0)
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(12f, 16f, viewport.width - 42f, 52f), empty, smallStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var rowRect = new Rect(2f, index * 42f, viewport.width - 24f, 38f);
            GUI.color = index % 2 == 0
                ? new Color(.025f, .075f, .080f, .92f)
                : new Color(.018f, .050f, .060f, .92f);
            GUI.DrawTexture(rowRect, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(rowRect.x + 5f, rowRect.y, 30f, rowRect.height),
                $"{index + 1:00}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(rowRect.x + 36f, rowRect.y,
                rowRect.width - 82f, rowRect.height), rows[index], rowStyle);
            GUI.Label(new Rect(rowRect.xMax - 43f, rowRect.y,
                38f, rowRect.height), $"{Mathf.Clamp(94 - index * 2, 78, 97)}%", phoneNavStyle);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
        GUI.Label(new Rect(transcriptPanel.x + 10f, transcriptPanel.yMax - 27f,
                transcriptPanel.width - 20f, 20f),
            isTranscribing ? transcriptionStatus : rows.Count > 4
                ? SettingsText($"已保留全部 {rows.Count} 行 · 滚动查看",
                    $"ALL {rows.Count} LINES KEPT · SCROLL TO REVIEW")
                : liveTranscriptionStatus, phoneNavStyle);

        var scorePanel = new Rect(command.x + 750f, command.y + 42f, 272f, 238f);
        DrawPhoneInsetPanel(scorePanel, new Color(.045f, .030f, .020f), false, false);
        GUI.Label(new Rect(scorePanel.x + 10f, scorePanel.y + 7f,
            scorePanel.width - 20f, 22f), SettingsText("DISS 命中点", "DISS TARGETS"),
            phoneNavStyle);
        for (var index = 0; index < 3; index++)
        {
            var chip = new Rect(scorePanel.x + 10f + index * 84f,
                scorePanel.y + 33f, 78f, 35f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            GUI.color = hit ? acid : new Color(.16f, .12f, .18f);
            GUI.DrawTexture(chip, whiteTexture);
            GUI.color = hit ? Color.black : new Color(.72f, .66f, .76f);
            GUI.Label(chip, hit ? $"✓ {dissWeakPointChipLabels[index]}" :
                dissWeakPointChipLabels[index], phoneNavStyle);
            GUI.color = Color.white;
        }

        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 78f, 122f, 39f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 78f, 122f, 39f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.72f, .48f, 1f));
        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 124f, 122f, 39f),
            $"WORDPLAY {dissPreviewWordplay}%", beatIce);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 124f, 122f, 39f),
            $"DMG {dissPreviewDamage:00}", warning);

        GUI.enabled = !isRecording && !isArmingRecording && !isTranscribing &&
                      !dissSemanticAnalysisPending &&
                      !string.IsNullOrWhiteSpace(dissBattleBars);
        if (DrawPhoneActionButton(new Rect(scorePanel.x + 10f, scorePanel.y + 176f,
                scorePanel.width - 20f, 52f),
                SettingsText("SUBMIT // 造成伤害", "SUBMIT // DEAL DAMAGE"), true))
            TrySubmitPlayerDiss();
        GUI.enabled = true;
    }

    private void DrawDissInputMeter(Rect rect)
    {
        GUI.color = new Color(.025f, .018f, .032f);
        GUI.DrawTexture(rect, whiteTexture);
        var normalized = isRecording && liveInputLikelyVoice &&
                         liveInputLevel > .004f
            ? Mathf.Clamp01((liveInputLevel - .004f) * 20f)
            : 0f;
        GUI.color = normalized > .75f ? warning : beatIce;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            (rect.width - 4f) * normalized, rect.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawDissScoreCell(Rect rect, string text, Color accentColor)
    {
        GUI.color = new Color(.018f, .014f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = accentColor }
        };
        GUI.Label(rect, text, style);
    }

    private void BeginDissRecording()
    {
        if (!dissBattleOpen || dissBattlePhase != 0) return;
        ResetDissTake(false);
        StartRecording();
    }

    private void UpdateDissTextDraft(string draft)
    {
        dissBattleBars = draft ?? string.Empty;
        dissTranscriptScroll = Vector2.zero;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        dissSemanticAnalysisPending = false;
        dissSemanticDraftAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissInvalidSubmitPopupUntil = 0f;
        if (string.IsNullOrWhiteSpace(dissBattleBars))
        {
            dissTranscriptReady = false;
            dissPreviewDamage = 0;
            dissPreviewWeakHits = 0;
            dissPreviewRhymeHits = 0;
            dissPreviewWordplay = 0;
            return;
        }
        PrepareDissDamagePreview(false);
        dissBattleLog = !DissWeaknessAnalyzer.IsCompleteAttackSentence(
                dissBattleBars)
            ? Loc("diss.text.incomplete")
            : IsRepeatedDissVerse(dissBattleBars)
            ? Loc("diss.text.repeat")
            : dissPreviewWeakHits > 0
            ? LocFormat("diss.text.hit", dissPreviewWeakHits)
            : Loc("diss.text.refine");
    }

    private void ResetDissTake(bool restartMicrophone = true)
    {
        CancelDissRecording();
        ResetDissMicMeter();
        dissBattleBars = "";
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        dissSemanticAnalysisPending = false;
        dissSemanticDraftAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissTranscriptScroll = Vector2.zero;
        transcribedLyrics = "";
        liveTranscript = "";
        vocalClip = null;
        if (restartMicrophone && dissBattleOpen)
            BeginMicrophoneWarmup();
    }

    private void CancelDissRecording()
    {
        isRecording = false;
        isArmingRecording = false;
        countInBeat = 0;
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        StopMicrophoneInput();
        ResetDissMicMeter();
    }

    private IEnumerator TranscribeDissVocalRoutine(int generation)
    {
        // Live ASR has already processed overlapping snapshots during the
        // performance. A useful phrase is enough to score a Diss, so lock it
        // immediately instead of transcribing the complete Take a second time.
        var fastTranscript = CleanTranscript(liveTranscript);
        if (IsUsefulTranscriptForCurrentTake(fastTranscript, false))
        {
            transcribedLyrics = fastTranscript;
            transcriptionStatus = SettingsText(
                "实时唱词已锁定 · 可立即提交",
                "LIVE TRANSCRIPT LOCKED · READY TO SUBMIT");
        }
        else
        {
            yield return StartCoroutine(TranscribeVocalRoutine(generation));
        }
        // The full recognizer clears this flag itself. The fast live-ASR path
        // above must do the same or every recording control stays disabled
        // forever even though the transcript and Diss analysis are complete.
        if (generation == transcriptionGeneration)
            isTranscribing = false;
        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != transcriptionGeneration)
            yield break;
        dissBattleBars = CleanTranscript(!string.IsNullOrWhiteSpace(transcribedLyrics)
            ? transcribedLyrics : liveTranscript);
        if (string.IsNullOrWhiteSpace(dissBattleBars))
        {
            dissTranscriptReady = false;
            dissBattleLog = SettingsText(
                "没有听清唱词。靠近麦克风重录，这一轮不会自动提交。",
                "THE MIC DIDN'T CATCH THAT. RETAKE—NOTHING WAS SUBMITTED.");
            yield break;
        }
        PrepareDissDamagePreview();
        dissTranscriptScroll.y = 100000f;
        dissBattleLog = !DissWeaknessAnalyzer.IsCompleteAttackSentence(
                dissBattleBars)
            ? Loc("diss.text.incomplete")
            : IsRepeatedDissVerse(dissBattleBars)
            ? Loc("diss.text.repeat")
            : dissPreviewWeakHits > 0
            ? SettingsText($"已听清。真正攻击到 {dissPreviewWeakHits} 个对手弱点，提交后结算伤害。",
                $"TRANSCRIPT LOCKED. {dissPreviewWeakHits} REAL WEAKNESSES HIT—READY TO SUBMIT.")
            : SettingsText("唱词已识别。提到话题不等于攻击弱点；押韵和踩拍仍会造成伤害。",
                "TRANSCRIPT LOCKED. A TOPIC MENTION IS NOT A WEAKNESS HIT; RHYME AND TIMING STILL DEAL DAMAGE.");
    }

    private void PrepareDissDamagePreview(bool refineWithLocalAi = false)
    {
        dissPreviewAnalysis = DissWeaknessAnalyzer.Analyze(dissBattleBars,
            dissOpponentProfileIndex);
        ApplyDissPreviewAnalysis(dissPreviewAnalysis);
        LogDissAnalysis(dissPreviewAnalysis, "Rules");
        if (dissPreviewAnalysis == null ||
            !dissPreviewAnalysis.HasCompleteSentence)
        {
            ZeroRepeatedDissPreview();
            dissSemanticAnalysisPending = false;
            dissTranscriptReady = false;
            return;
        }
        if (IsRepeatedDissVerse(dissBattleBars))
        {
            ZeroRepeatedDissPreview();
            dissSemanticAnalysisPending = false;
            dissTranscriptReady = true;
            return;
        }
        var semanticGeneration = ++dissSemanticAnalysisGeneration;
        if (refineWithLocalAi && localAiEnabled &&
            localAiState == LocalAiState.Online)
            StartCoroutine(RefineDissSemanticAnalysisRoutine(
                semanticGeneration, dissPreviewAnalysis));
        else if (localAiEnabled && localAiState == LocalAiState.Online &&
                 DissAnalysisNeedsAi(dissPreviewAnalysis))
            StartCoroutine(RefineDissDraftAfterPauseRoutine(
                semanticGeneration, dissPreviewAnalysis));
        dissTranscriptReady = true;
    }

    private static bool DissAnalysisNeedsAi(DissVerseAnalysis analysis)
    {
        if (analysis == null) return false;
        for (var index = 0; index < analysis.weaknessMatches.Count; index++)
        {
            var match = analysis.weaknessMatches[index];
            if (match != null && match.ShouldRunAi && !match.aiAvailable)
                return true;
        }
        return false;
    }

    private IEnumerator RefineDissDraftAfterPauseRoutine(int generation,
        DissVerseAnalysis analysis)
    {
        var config = DissWeaknessScoringConfig.Default;
        yield return new WaitForSecondsRealtime(config.aiDraftDebounceSeconds);

        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != dissSemanticAnalysisGeneration ||
            !ReferenceEquals(analysis, dissPreviewAnalysis) ||
            !DissAnalysisNeedsAi(analysis))
            yield break;

        dissSemanticDraftAnalysisPending = true;

        for (var attempt = 0;
             attempt < config.aiDraftMaximumAttempts; attempt++)
        {
            if (!dissBattleOpen || dissBattlePhase != 0 ||
                generation != dissSemanticAnalysisGeneration ||
                !ReferenceEquals(analysis, dissPreviewAnalysis) ||
                !DissAnalysisNeedsAi(analysis))
                yield break;

            yield return StartCoroutine(RefineDissSemanticAnalysisRoutine(
                generation, analysis));
            if (generation != dissSemanticAnalysisGeneration ||
                !ReferenceEquals(analysis, dissPreviewAnalysis))
                yield break;
            if (!DissAnalysisNeedsAi(analysis)) break;

            // If the player submitted during this request, hand control back
            // immediately so submission can perform its one foreground retry.
            if (dissSemanticAnalysisPending) break;

            // A cold model may spend the first budget loading. One quiet retry
            // lets the now-warm model finish while the draft is unchanged.
            yield return new WaitForSecondsRealtime(
                config.aiDraftDebounceSeconds);
        }
        if (generation == dissSemanticAnalysisGeneration &&
            ReferenceEquals(analysis, dissPreviewAnalysis))
            dissSemanticDraftAnalysisPending = false;
    }

    private bool IsRepeatedDissVerse(string bars)
    {
        var key = DissWeaknessAnalyzer.NormalizeForRepeatComparison(bars);
        return key.Length > 0 && dissSubmittedVerseKeys.Contains(key);
    }

    private void ZeroRepeatedDissPreview()
    {
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissPreviewDamage = 0;
    }

    private void ApplyDissPreviewAnalysis(DissVerseAnalysis analysis)
    {
        dissPreviewWeakHits = analysis != null ? analysis.HitCount : 0;
        // Diss used to inspect only the literal last character against a tiny
        // hand-written list. Reuse the recording system's full pronunciation
        // data instead: 26k Mandarin characters plus the CMU English lexicon,
        // with multi-syllable comparison and repeated-word protection.
        var rhymeAnalysis = AnalyzeDissRhymes(dissBattleBars);
        dissPreviewRhymeHits = Mathf.Clamp(rhymeAnalysis.pairCount, 0, 6);
        RecalculateDissWordplayAndDamage(analysis);
    }

    private void RecalculateDissWordplayAndDamage(DissVerseAnalysis analysis)
    {
        if (analysis == null || !analysis.HasCompleteSentence)
        {
            ZeroRepeatedDissPreview();
            return;
        }
        var compactLength = 0;
        var creativeLines = 0;
        if (analysis != null)
            for (var index = 0; index < analysis.lines.Count; index++)
            {
                var line = analysis.lines[index];
                if (line.creativeBonus) creativeLines++;
                var source = line.line ?? string.Empty;
                for (var character = 0; character < source.Length; character++)
                    if (char.IsLetterOrDigit(source[character])) compactLength++;
            }
        dissPreviewWordplay = Mathf.Clamp(compactLength * 2 +
            dissPreviewRhymeHits * 14 + creativeLines * 12, 0, 100);
        dissPreviewDamage = Mathf.Clamp(
            12 + dissPreviewWeakHits * 15 + dissPreviewRhymeHits * 15 +
            Mathf.RoundToInt(dissPreviewWordplay * .12f) +
            DissBandanaAttackBonus(), 12, 100);
    }

    private int DissBandanaAttackBonus()
    {
        return gearEquipped.Length > 2 && gearEquipped[2] ? 10 : 0;
    }

    private bool DissWeakPointHit(string bars, int index)
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        if (string.IsNullOrWhiteSpace(bars) || index < 0 ||
            index >= profile.weaknesses.Length ||
            IsRepeatedDissVerse(bars)) return false;
        return CurrentDissAnalysis(bars).WeaknessHit(
            profile.weaknesses[index].id);
    }

    private void ResolvePlayerDiss()
    {
        if (dissBattlePhase != 0 || !dissTranscriptReady ||
            string.IsNullOrWhiteSpace(dissBattleBars) ||
            dissSemanticAnalysisPending) return;
        if (!DissWeaknessAnalyzer.IsCompleteAttackSentence(dissBattleBars))
        {
            ZeroRepeatedDissPreview();
            dissTranscriptReady = false;
            dissBattleLog = Loc("diss.text.incomplete");
            return;
        }

        // A known repeat never needs the semantic model. Resolve it through
        // the authoritative submit guard immediately so it cannot regain
        // damage while an asynchronous refinement is running.
        if (IsRepeatedDissVerse(dissBattleBars))
        {
            CompletePlayerDissResolution();
            return;
        }

        // Give immediate feedback while the semantic judge or deterministic
        // scorer prepares the visible category breakdown.
        PlayDissSettlementSfx(dissDamageCalculateClip, .82f, .72f);

        // Drafts are judged after a typing pause. Only block submission when
        // the current draft still has an unjudged semantic candidate.
        if (localAiEnabled && localAiState == LocalAiState.Online &&
            dissPreviewAnalysis != null &&
            dissPreviewAnalysis.lines.Count > 0 &&
            DissAnalysisNeedsAi(dissPreviewAnalysis))
        {
            dissSemanticAnalysisPending = true;
            dissSemanticJudgementStartedAt = Time.unscaledTime;
            dissTranscriptReady = false;
            dissBattleLog = Loc("diss.text.semantic_judging");
            if (dissSemanticDraftAnalysisPending)
                StartCoroutine(ResolvePlayerDissAfterDraftAnalysisRoutine(
                    dissSemanticAnalysisGeneration, dissPreviewAnalysis));
            else
            {
                var generation = ++dissSemanticAnalysisGeneration;
                StartCoroutine(ResolvePlayerDissAfterSemanticAnalysisRoutine(
                    generation, dissPreviewAnalysis));
            }
            return;
        }

        CompletePlayerDissResolution();
    }

    private IEnumerator ResolvePlayerDissAfterDraftAnalysisRoutine(
        int generation, DissVerseAnalysis analysis)
    {
        while (dissSemanticDraftAnalysisPending &&
               generation == dissSemanticAnalysisGeneration &&
               ReferenceEquals(analysis, dissPreviewAnalysis))
            yield return null;

        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != dissSemanticAnalysisGeneration ||
            !ReferenceEquals(analysis, dissPreviewAnalysis))
            yield break;

        if (DissAnalysisNeedsAi(analysis))
        {
            yield return StartCoroutine(
                ResolvePlayerDissAfterSemanticAnalysisRoutine(
                    generation, analysis));
            yield break;
        }

        dissSemanticAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissTranscriptReady = true;
        CompletePlayerDissResolution();
    }

    private IEnumerator ResolvePlayerDissAfterSemanticAnalysisRoutine(
        int generation, DissVerseAnalysis analysis)
    {
        yield return StartCoroutine(RefineDissSemanticAnalysisRoutine(
            generation, analysis));
        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != dissSemanticAnalysisGeneration ||
            !ReferenceEquals(analysis, dissPreviewAnalysis))
            yield break;

        dissSemanticAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissTranscriptReady = true;
        CompletePlayerDissResolution();
    }

    private void CompletePlayerDissResolution()
    {
        if (dissBattlePhase != 0 || string.IsNullOrWhiteSpace(dissBattleBars))
            return;
        if (!DissWeaknessAnalyzer.IsCompleteAttackSentence(dissBattleBars))
        {
            ZeroRepeatedDissPreview();
            dissTranscriptReady = false;
            dissBattleLog = Loc("diss.text.incomplete");
            return;
        }
        var verseKey = DissWeaknessAnalyzer.NormalizeForRepeatComparison(
            dissBattleBars);
        dissLastSubmissionRepeated = verseKey.Length > 0 &&
                                     dissSubmittedVerseKeys.Contains(verseKey);
        if (!dissLastSubmissionRepeated && verseKey.Length > 0)
            dissSubmittedVerseKeys.Add(verseKey);

        if (!dissLastSubmissionRepeated)
            DissWeaknessFeedbackLog.RecordAnalysis(dissPreviewAnalysis);

        dissLastWeakHits = dissLastSubmissionRepeated ? 0 : dissPreviewWeakHits;
        dissLastRhymeHits = dissLastSubmissionRepeated ? 0 : dissPreviewRhymeHits;
        dissLastDamage = dissLastSubmissionRepeated ? 0 : dissPreviewDamage;
        // Do not carry the previous round's opponent subtitle into the
        // player's new damage breakdown. A fresh line is assigned only when
        // the opponent's counter phase actually begins.
        dissOpponentLastBar = "";
        dissBattleLog = dissLastSubmissionRepeated
            ? Loc("diss.text.repeat")
            : dissLastWeakHits > 0
            ? $"弱点命中 ×{dissLastWeakHits}！观众听见了不该公开的部分。"
            : dissLastRhymeHits > 0
                ? $"没有查档案，但押韵形成了 ×{dissLastRhymeHits} 连击。"
                : "攻击方向不明。观众礼貌性发出了一声“喔”。";
        dissBattlePhase = 1;
        StopMicrophoneInput();
        dissScoreBreakdownActive = !dissLastSubmissionRepeated;
        dissScoreBreakdownStep = -1;
        if (dissFinalComebackActive)
            StartCoroutine(ResolveDissFinalVerseRoutine(dissBattleGeneration));
        else
            StartCoroutine(ResolveDissRoundRoutine(dissBattleGeneration));
    }

    private int CountDissWeakPointHits(string bars)
    {
        return string.IsNullOrWhiteSpace(bars)
            ? 0 : CurrentDissAnalysis(bars).HitCount;
    }

    private DissVerseAnalysis CurrentDissAnalysis(string bars)
    {
        if (dissPreviewAnalysis == null ||
            dissPreviewAnalysis.opponentIndex != dissOpponentProfileIndex ||
            !string.Equals(dissPreviewAnalysis.sourceText, bars,
                StringComparison.Ordinal))
            dissPreviewAnalysis = DissWeaknessAnalyzer.Analyze(bars,
                dissOpponentProfileIndex);
        return dissPreviewAnalysis;
    }

    private void LogDissAnalysis(DissVerseAnalysis analysis, string source)
    {
        if (analysis == null) return;
        for (var lineIndex = 0; lineIndex < analysis.lines.Count; lineIndex++)
        {
            var line = analysis.lines[lineIndex];
            var candidates = new StringBuilder();
            for (var candidateIndex = 0;
                 candidateIndex < line.candidates.Count; candidateIndex++)
            {
                var candidate = line.candidates[candidateIndex];
                if (candidates.Length > 0) candidates.Append('\n');
                candidates.Append(candidate.weaknessId)
                    .Append(": keyword ")
                    .Append(candidate.keywordScore.ToString("0.00"))
                    .Append(" / semantic ")
                    .Append(candidate.semanticScore.ToString("0.00"));
            }
            Debug.Log($"[DISS ANALYSIS]\nSource: {source}" +
                      $"\nOpponent: {analysis.opponentId}" +
                      $"\nLine: {line.line}" +
                      $"\nCandidate Weaknesses:\n{candidates}" +
                      $"\nMatched: {line.matchedWeaknessId}" +
                      $"\nSemantic: {line.semanticScore:0.00}" +
                      $"\nHIT: {line.hit.ToString().ToUpperInvariant()}" +
                      $"\nCreative: {line.creativeBonus.ToString().ToUpperInvariant()}" +
                      $"\nConfidence: {line.confidence:0.00}" +
                      $"\nReason: {line.reason}");
        }
        for (var index = 0; index < analysis.weaknessMatches.Count; index++)
        {
            var match = analysis.weaknessMatches[index];
            Debug.Log($"[DISS WEAKNESS]\nSource: {source}" +
                      $"\nWeakness: {match.weaknessId}" +
                      $"\nInput: {analysis.sourceText}" +
                      $"\nBest Window: {match.bestWindow}" +
                      $"\nLegacyRuleScore: {match.legacyRuleScore:0.00}" +
                      $"\nConceptScore: {match.conceptScore:0.00}" +
                      $"\nExampleScore: {match.exampleScore:0.00}" +
                      $"\nAI: available={match.aiAvailable.ToString().ToLowerInvariant()} score={match.aiScore:0.00}" +
                      $"\nExplicitTarget: {match.explicitTargetScore:0.00}" +
                      $"\nImplicitTarget: {match.implicitTargetScore:0.00}" +
                      $"\nTargetScore: {match.targetScore:0.00}" +
                      $"\nWeaknessMeaning: {match.weaknessMeaningScore:0.00}" +
                      $"\nWeaknessScore: {match.weaknessScore:0.00}" +
                      $"\nOpponentDirected: {match.opponentDirectedScore:0.00}" +
                      $"\nNegativeIntent: {match.negativeIntentScore:0.00}" +
                      $"\nContradiction: {match.contradictionPenalty:0.00}" +
                      $"\nImplicitPattern: {match.matchedImplicitTargetPatternId}" +
                      $"\nStrongSemanticPattern: {match.strongSemanticPatternEvidence.ToString().ToUpperInvariant()}" +
                      $"\nConcepts: {string.Join(", ", match.matchedConcepts.ToArray())}" +
                      $"\nTerms: {string.Join(", ", match.matchedTerms.ToArray())}" +
                      $"\nAI Reason: {match.aiReason}" +
                      $"\nFinal: {match.finalScore:0.00}" +
                      $"\nResult: {match.state.ToString().ToUpperInvariant()}" +
                      $"\nCounts As Hit: {match.IsHit.ToString().ToUpperInvariant()}");
        }
    }

    private IEnumerator RefineDissSemanticAnalysisRoutine(int generation,
        DissVerseAnalysis analysis)
    {
        if (analysis == null || analysis.lines.Count == 0) yield break;
        var profile = DissWeaknessCatalog.GetProfile(
            dissOpponentProfileIndex);
        var aiDeadline = Time.realtimeSinceStartup +
                         DissWeaknessScoringConfig.Default.aiTimeBudgetSeconds;
        for (var matchIndex = 0;
             matchIndex < analysis.weaknessMatches.Count; matchIndex++)
        {
            if (Time.realtimeSinceStartup >= aiDeadline) break;
            var match = analysis.weaknessMatches[matchIndex];
            if (match == null || !match.ShouldRunAi) continue;
            DissWeakness weakness = null;
            for (var weaknessIndex = 0;
                 weaknessIndex < profile.weaknesses.Length; weaknessIndex++)
                if (string.Equals(profile.weaknesses[weaknessIndex].id,
                        match.weaknessId, StringComparison.OrdinalIgnoreCase))
                {
                    weakness = profile.weaknesses[weaknessIndex];
                    break;
                }
            if (weakness == null) continue;

            var requestData = new OllamaRequest
            {
                prompt = BuildDissSemanticAnalysisPrompt(weakness, match),
                options = new OllamaOptions
                    { temperature = .10f, num_predict = 96 }
            };
            using (var request = CreateOllamaRequest(requestData,
                       Mathf.CeilToInt(
                           DissWeaknessScoringConfig.Default
                               .aiTimeBudgetSeconds)))
            {
                var operation = request.SendWebRequest();
                while (!operation.isDone &&
                       Time.realtimeSinceStartup < aiDeadline)
                {
                    // Typing another character invalidates this draft. Abort
                    // immediately instead of letting stale requests pile up.
                    if (generation != dissSemanticAnalysisGeneration ||
                        !dissBattleOpen || dissBattlePhase != 0 ||
                        !ReferenceEquals(analysis, dissPreviewAnalysis))
                    {
                        request.Abort();
                        yield break;
                    }
                    yield return null;
                }
                if (generation != dissSemanticAnalysisGeneration ||
                    !dissBattleOpen || dissBattlePhase != 0 ||
                    !ReferenceEquals(analysis, dissPreviewAnalysis))
                    yield break;
                if (!operation.isDone)
                {
                    request.Abort();
                    Debug.Log($"[DISS ANALYSIS]\nSource: Ollama fallback" +
                              $"\nWeakness: {match.weaknessId}" +
                              $"\nReason: {DissWeaknessScoringConfig.Default.aiTimeBudgetSeconds:0.0}s semantic budget exceeded");
                    break;
                }
                if (request.result != UnityWebRequest.Result.Success)
                {
                    localAiState = LocalAiState.Offline;
                    Debug.Log($"[DISS ANALYSIS]\nSource: Ollama fallback" +
                              $"\nWeakness: {match.weaknessId}" +
                              $"\nReason: {request.error}");
                    break;
                }

                AiWeaknessJudgement judgement = null;
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(
                        request.downloadHandler.text);
                    var json = ExtractDissSemanticJson(response != null
                        ? response.response : "");
                    if (!IsCompleteAiWeaknessJson(json))
                        throw new FormatException(
                            "AI response did not contain the required fields.");
                    judgement = JsonUtility.FromJson<AiWeaknessJudgement>(json);
                }
                catch (Exception exception)
                {
                    Debug.Log($"[DISS ANALYSIS]\nSource: Ollama rejected" +
                              $"\nWeakness: {match.weaknessId}" +
                              $"\nReason: {exception.Message}");
                }
                if (judgement != null)
                    DissWeaknessAnalyzer.ApplyAiJudgement(analysis,
                        weakness.id, judgement);
            }
        }
        analysis.RebuildHits();
        ApplyDissPreviewAnalysis(analysis);
        RecalculateDissWordplayAndDamage(analysis);
        LogDissAnalysis(analysis, "Evidence fusion + Ollama");
        dissBattleLog = dissPreviewWeakHits > 0
            ? SettingsText(
                $"语义分析完成。命中 {dissPreviewWeakHits} 个真正弱点。",
                $"SEMANTIC CHECK COMPLETE. {dissPreviewWeakHits} WEAKNESSES HIT.")
            : SettingsText(
                "语义分析完成。提到了话题，但还没有真正攻击到弱点。",
                "SEMANTIC CHECK COMPLETE. TOPICS FOUND, BUT NO WEAKNESS ATTACKED.");
    }

    private string BuildDissSemanticAnalysisPrompt(DissWeakness weakness,
        WeaknessMatchResult match)
    {
        var prompt = new StringBuilder();
        prompt.AppendLine("/no_think");
        prompt.AppendLine("You are evaluating whether a rap diss attacks one specific opponent weakness. Judge meaning, not word overlap. Slang, sarcasm, metaphor, implication, mixed Chinese/English, negation, and a target implied across adjacent lines all count. A mention, compliment, self-description, or defense does not count.");
        prompt.AppendLine("WEAKNESS ID: " + weakness.id);
        prompt.AppendLine("MEANING: " + weakness.semanticMeaningEN);
        prompt.AppendLine(weakness.semanticMeaningCN);
        prompt.AppendLine("SHOULD MATCH:");
        var positives = DissWeaknessProfileAdapter.PositiveExamples(weakness);
        for (var index = 0; index < Mathf.Min(6, positives.Length); index++)
            prompt.Append("- ").AppendLine(positives[index]);
        prompt.AppendLine("SHOULD NOT MATCH:");
        var negatives = DissWeaknessProfileAdapter.NegativeExamples(weakness);
        for (var index = 0; index < Mathf.Min(6, negatives.Length); index++)
            prompt.Append("- ").AppendLine(negatives[index]);
        prompt.AppendLine("PLAYER DISS WINDOW:");
        prompt.AppendLine(match.bestWindow);
        prompt.AppendLine("Return JSON only, no markdown:");
        prompt.AppendLine("{\"targetMatched\":true,\"weaknessMatched\":true,\"opponentDirected\":true,\"contradiction\":false,\"confidence\":0.0,\"reason\":\"short explanation\"}");
        return prompt.ToString();
    }

    private static string ExtractDissSemanticJson(string response)
    {
        if (string.IsNullOrWhiteSpace(response)) return "{}";
        var start = response.IndexOf('{');
        var end = response.LastIndexOf('}');
        return start >= 0 && end > start
            ? response.Substring(start, end - start + 1)
            : "{}";
    }

    private static bool IsCompleteAiWeaknessJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        return json.IndexOf("\"targetMatched\"", StringComparison.Ordinal) >= 0 &&
               json.IndexOf("\"weaknessMatched\"", StringComparison.Ordinal) >= 0 &&
               json.IndexOf("\"opponentDirected\"", StringComparison.Ordinal) >= 0 &&
               json.IndexOf("\"contradiction\"", StringComparison.Ordinal) >= 0 &&
               json.IndexOf("\"confidence\"", StringComparison.Ordinal) >= 0;
    }

    private IEnumerator PlayDissArrowVolleySfxRoutine(int generation,
        bool attacksOpponent)
    {
        var launchIndex = 0;
        var impactIndex = 0;
        var startedAt = Time.unscaledTime;
        var directionPitch = attacksOpponent ? 1.04f : .88f;

        while (launchIndex < DissArrowVolleyCount ||
               impactIndex < DissArrowVolleyCount - 1)
        {
            if (!dissBattleOpen || generation != dissBattleGeneration)
                yield break;
            var elapsed = Time.unscaledTime - startedAt;
            while (launchIndex < DissArrowVolleyCount &&
                   elapsed >= launchIndex * DissArrowLaunchInterval)
            {
                // Make the first release unmistakable; the remaining arrows
                // sit underneath it as a quieter rushing tail.
                PlayDissArrowSfx(dissArrowLaunchClip,
                    directionPitch + launchIndex % 4 * .035f,
                    launchIndex == 0 ? .98f :
                        .25f + launchIndex % 3 * .035f,
                    launchIndex == 0,
                    attacksOpponent ? -.48f : .48f);
                launchIndex++;
            }
            while (impactIndex < DissArrowVolleyCount - 1 &&
                   elapsed >= impactIndex * DissArrowLaunchInterval +
                   DissArrowFlightDuration)
            {
                // The leading arrow gets a hard crack on contact. Later
                // impacts stay quieter so the final damage hit has headroom.
                PlayDissArrowSfx(dissArrowImpactClip,
                    directionPitch + impactIndex % 3 * .06f,
                    impactIndex == 0 ? .92f :
                        .20f + impactIndex % 2 * .035f, false,
                    attacksOpponent ? .48f : -.48f);
                impactIndex++;
            }
            yield return null;
        }

        var remaining = DissArrowVolleyHitTime -
                        (Time.unscaledTime - startedAt);
        if (remaining > 0f)
            yield return new WaitForSecondsRealtime(remaining);
        if (!dissBattleOpen || generation != dissBattleGeneration)
            yield break;
        // This is only the projectile contact now. The authored damage stack
        // lands immediately after the health value changes.
        PlayDissArrowSfx(dissArrowFinalImpactClip,
            attacksOpponent ? 1f : .86f, .24f, true,
            attacksOpponent ? .55f : -.55f);
    }

    private IEnumerator ResolveDissRoundRoutine(int generation)
    {
        // Reveal each part of the submitted attack before the hit lands. This
        // makes the scoring rules legible and gives every successful element
        // its own rising pixel-audio confirmation.
        yield return new WaitForSecondsRealtime(.18f);
        if (dissLastSubmissionRepeated)
        {
            if (!dissBattleOpen || generation != dissBattleGeneration)
                yield break;
            dissScoreBreakdownActive = false;
            dissScoreBreakdownStep = -1;
            PlayReleaseSfx(releaseTickClip, .58f, .46f);
            yield return new WaitForSecondsRealtime(.92f);
        }
        else
        {
            var categoryCount = DissBandanaAttackBonus() > 0 ? 5 : 4;
            for (var step = 0; step < categoryCount; step++)
            {
                if (!dissBattleOpen || generation != dissBattleGeneration)
                    yield break;
                dissScoreBreakdownStep = step;
                dissScoreBreakdownStepStartedAt = Time.unscaledTime;
                PlayDissSettlementSfx(dissDamageCalculateClip,
                    .90f + step * .105f, step < 2 ? .96f : .86f,
                    step == 0);
                yield return new WaitForSecondsRealtime(.42f);
            }
            if (!dissBattleOpen || generation != dissBattleGeneration)
                yield break;
            dissScoreBreakdownStep = categoryCount;
            dissScoreBreakdownStepStartedAt = Time.unscaledTime;
            for (var tick = 0; tick < 3; tick++)
            {
                PlayDissSettlementSfx(releaseChartTickClip,
                    1.04f + tick * .16f, .82f);
                yield return new WaitForSecondsRealtime(.10f);
            }
            PlayDissSettlementSfx(dissDamageConfirmClip, 1.02f, 1f, true);
            yield return new WaitForSecondsRealtime(.75f);
            if (!dissBattleOpen || generation != dissBattleGeneration)
                yield break;
            dissScoreBreakdownActive = false;

            dissKnifeTargetsOpponent = true;
            dissKnifeStartedAt = Time.unscaledTime;
            yield return StartCoroutine(PlayDissArrowVolleySfxRoutine(
                generation, true));
            if (!dissBattleOpen || generation != dissBattleGeneration)
                yield break;
            dissOpponentCrowd = Mathf.Max(0,
                dissOpponentCrowd - dissLastDamage);
            dissOpponentHitUntil = Time.unscaledTime + .62f;
            PlayDissDamageImpact(dissLastDamage, dissLastWeakHits > 0,
                false, dissOpponentCrowd <= 0);
            if (dissOpponentCrowd <= 0)
            {
                FinishDissBattle();
                yield break;
            }
        }

        yield return new WaitForSecondsRealtime(.95f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        BuildOpponentDiss(out dissOpponentLastBar, out var opponentDamage,
            out dissOpponentVoiceKey);
        dissLastDamage = opponentDamage;
        dissLastWeakHits = 1;
        dissLastRhymeHits = 1;
        dissBattleLog = SettingsText(
            "DISS BACK！他翻出了你的厂牌旧账。BACKGROUND HIT ×1，RHYME CHAIN ×1。",
            "DISS BACK! HE DUG UP YOUR LABEL'S OLD BUSINESS. BACKGROUND HIT ×1, RHYME CHAIN ×1.");
        yield return StartCoroutine(PlayOpponentDissVoiceRoutine(
            dissOpponentLastBar, generation));
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        // The type-on sound finishing should not also dismiss the line. Hold
        // the complete counter long enough to read, with extra time for the
        // longer English pool, before starting the damage animation.
        var counterReadTime = Mathf.Clamp(
            (dissOpponentLastBar?.Length ?? 0) * .045f, 3f, 5.5f);
        yield return new WaitForSecondsRealtime(counterReadTime);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        dissKnifeTargetsOpponent = false;
        dissKnifeStartedAt = Time.unscaledTime;
        yield return StartCoroutine(PlayDissArrowVolleySfxRoutine(
            generation, false));
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissPlayerCrowd = Mathf.Max(0, dissPlayerCrowd - opponentDamage);
        dissPlayerHitUntil = Time.unscaledTime + .62f;
        PlayDissDamageImpact(opponentDamage, dissLastWeakHits > 0,
            true, dissPlayerCrowd <= 0);
        if (dissPlayerCrowd <= 0 && TryBeginDissFinalComeback()) yield break;
        yield return new WaitForSecondsRealtime(.80f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        dissBattleRound++;
        if (dissPlayerCrowd <= 0)
        {
            FinishDissBattle();
            yield break;
        }

        dissBattleBars = "";
        dissSemanticAnalysisGeneration++;
        dissSemanticAnalysisPending = false;
        dissSemanticDraftAnalysisPending = false;
        dissSemanticJudgementStartedAt = -10f;
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissLastSubmissionRepeated = false;
        dissBattlePhase = 0;
        dissBattleLog = SettingsText(
            $"ROUND {dissBattleRound + 1}：上一轮已经被剪成短视频。继续把场子抢回来。",
            $"ROUND {dissBattleRound + 1}: THE LAST ROUND IS ALREADY A CLIP. TAKE THE ROOM BACK.");
        // Microphone access remains opt-in on each turn; tapping the voice
        // button warms the device and starts the normal countdown.
    }

    private void BuildOpponentDiss(out string opponentBar, out int damage,
        out string voiceKey)
    {
        var opponentKey = dissOpponentProfileIndex == 1 ? "vanta" :
            dissOpponentProfileIndex == 2 ? "static" : "rusty";

        // The first counter in every match carries the same required story
        // fact: KAYO was the old label's remembered name. Each opponent says
        // it in their own voice, but the information can never be skipped.
        if (dissBattleRound == 0)
        {
            voiceKey = opponentKey + "_kayo";
            opponentBar = Loc("diss.opponent." + opponentKey + ".kayo");
            damage = dissOpponentProfileIndex == 2 ? 33 : 32;
            damage = ApplyOddOneOpponentDamage(damage);
            return;
        }

        var triggers = new List<string>();
        if (dissOpponentProfileIndex == 0)
        {
            if (fans < 25) triggers.Add("fans");
            if (cash < 250) triggers.Add("cash");
            if (plays < 2500) triggers.Add("plays");
            if (streetReputation < 25) triggers.Add("street");
        }
        else if (dissOpponentProfileIndex == 1)
        {
            if (flowScore < 55) triggers.Add("flow");
            if (CurrentLyricDraftScore() < 55) triggers.Add("lyrics");
            if (plays < 2500) triggers.Add("plays");
            if (fans < 25) triggers.Add("fans");
            var melodyAverage = (melodyGrooveScore + melodyEmotionScore +
                                 melodyCatchyScore) / 3f;
            if (melodyAverage < 50f) triggers.Add("beat");
        }
        else
        {
            if (fans < 25) triggers.Add("fans");
            if (plays < 2500) triggers.Add("plays");
            if (cash < 250) triggers.Add("cash");
            if (labelHealth < 30 || daysLeft <= 3) triggers.Add("crisis");
            if (HasConsecutiveLowDissRatings()) triggers.Add("ratings");
        }

        var trigger = triggers.Count == 0
            ? "generic"
            : triggers[(dissBattleRound - 1) % triggers.Count];
        voiceKey = opponentKey + "_" + trigger;
        opponentBar = Loc("diss.opponent." + opponentKey + "." + trigger);
        damage = OpponentDissDamage(opponentKey, trigger);
        damage = ApplyOddOneOpponentDamage(damage);
    }

    private bool HasConsecutiveLowDissRatings()
    {
        var count = recentReleaseRatings.Count;
        return count >= 2 && recentReleaseRatings[count - 1] < 58 &&
               recentReleaseRatings[count - 2] < 58;
    }

    private static int OpponentDissDamage(string opponentKey, string trigger)
    {
        if (trigger == "generic") return opponentKey == "static" ? 31 : 30;
        if (trigger == "crisis" || trigger == "beat") return 36;
        if (trigger == "street" || trigger == "flow" || trigger == "ratings")
            return 35;
        if (trigger == "cash" || trigger == "lyrics") return 34;
        if (trigger == "plays") return 33;
        return 32;
    }

    private string VisibleOpponentDissBar()
    {
        if (dissOpponentVoiceQueued)
            return Loc("diss.opponent.counter.preparing");
        if (!dissOpponentVoicePlaying ||
            string.IsNullOrEmpty(dissOpponentLastBar))
            return dissOpponentLastBar;

        var progress = Mathf.Clamp01((Time.unscaledTime -
            dissOpponentVoiceStartedAt) / Mathf.Max(.1f, dissOpponentVoiceDuration));
        var visible = Mathf.Clamp(
            Mathf.CeilToInt(dissOpponentLastBar.Length * progress),
            1, dissOpponentLastBar.Length);
        return dissOpponentLastBar.Substring(0, visible);
    }

    private IEnumerator PlayOpponentDissVoiceRoutine(string text, int generation)
    {
        StopOpponentDissVoice();
        ConfigureOpponentElectronicVoice();
        dissOpponentVoiceGenerating = false;
        if (dialogueBlipClip == null)
            dialogueBlipClip = BuildDialogueBlipClip();

        var barDelay = SecondsUntilNextDissBar();
        if (barDelay > .06f)
        {
            dissOpponentVoiceQueued = true;
            var barStartsAt = Time.unscaledTime + barDelay;
            while (Time.unscaledTime < barStartsAt)
            {
                if (!dissBattleOpen || generation != dissBattleGeneration)
                {
                    StopOpponentDissVoice();
                    yield break;
                }
                yield return null;
            }
            dissOpponentVoiceQueued = false;
        }

        // Opponent dialogue is intentionally not spoken. It uses the familiar
        // RPG-style electronic character blip while the Diss text types on.
        // Latin copy reveals a little faster because it contains more glyphs.
        var secondsPerGlyph = UsesEnglishContent() ? .042f : .065f;
        dissOpponentVoiceDuration = Mathf.Clamp(
            Mathf.Max(1, text?.Length ?? 0) * secondsPerGlyph, 1.8f, 6.5f);
        dissOpponentVoiceStartedAt = Time.unscaledTime;
        dissOpponentVoicePlaying = true;
        var previousBeatVolume = beatSource != null ? beatSource.volume : 0f;
        if (beatSource != null) beatSource.volume = previousBeatVolume * .82f;

        var lastVisibleCount = 0;
        var nextBlipAt = 0f;
        while (Time.unscaledTime - dissOpponentVoiceStartedAt <
               dissOpponentVoiceDuration)
        {
            if (!dissBattleOpen || generation != dissBattleGeneration)
            {
                if (beatSource != null) beatSource.volume = previousBeatVolume;
                StopOpponentDissVoice();
                yield break;
            }

            var progress = Mathf.Clamp01((Time.unscaledTime -
                dissOpponentVoiceStartedAt) / dissOpponentVoiceDuration);
            var visibleCount = Mathf.Clamp(
                Mathf.CeilToInt((text?.Length ?? 0) * progress),
                0, text?.Length ?? 0);
            var character = '\0';
            for (var index = lastVisibleCount;
                 index < visibleCount && index < (text?.Length ?? 0); index++)
            {
                if (char.IsLetterOrDigit(text[index]))
                    character = text[index];
            }
            lastVisibleCount = visibleCount;

            if (character != '\0' && dialogueBlipClip != null &&
                dissOpponentVoiceSource != null &&
                Time.unscaledTime >= nextBlipAt)
            {
                var basePitch = dissOpponentProfileIndex == 1 ? 1.18f :
                    dissOpponentProfileIndex == 2 ? .68f : .88f;
                dissOpponentVoiceSource.pitch = basePitch +
                    character % 6 * .025f;
                dissOpponentVoiceSource.panStereo =
                    dissOpponentProfileIndex == 1 ? .045f :
                    dissOpponentProfileIndex == 2 ? -.035f : 0f;
                var volume = dissOpponentProfileIndex == 2 ? .52f : .60f;
                dissOpponentVoiceSource.PlayOneShot(dialogueBlipClip, volume);
                nextBlipAt = Time.unscaledTime +
                    (UsesEnglishContent() ? .052f : .045f);
            }
            yield return null;
        }
        if (beatSource != null) beatSource.volume = previousBeatVolume;
        dissOpponentVoicePlaying = false;
    }

    private void ConfigureOpponentElectronicVoice()
    {
        if (dissOpponentVoiceSource == null) return;
        var voiceObject = dissOpponentVoiceSource.gameObject;
        var highPass = voiceObject.GetComponent<AudioHighPassFilter>();
        if (highPass == null)
            highPass = voiceObject.AddComponent<AudioHighPassFilter>();
        var lowPass = voiceObject.GetComponent<AudioLowPassFilter>();
        if (lowPass == null)
            lowPass = voiceObject.AddComponent<AudioLowPassFilter>();
        var distortion = voiceObject.GetComponent<AudioDistortionFilter>();
        if (distortion == null)
            distortion = voiceObject.AddComponent<AudioDistortionFilter>();
        var chorus = voiceObject.GetComponent<AudioChorusFilter>();
        if (chorus == null)
            chorus = voiceObject.AddComponent<AudioChorusFilter>();
        var echo = voiceObject.GetComponent<AudioEchoFilter>();
        if (echo == null)
            echo = voiceObject.AddComponent<AudioEchoFilter>();

        // A tiny speaker/filter chain gives the dialogue blips three distinct
        // pixel-character timbres without turning them into spoken audio.
        highPass.cutoffFrequency = dissOpponentProfileIndex == 2 ? 165f : 135f;
        highPass.highpassResonanceQ = 1.35f;
        lowPass.cutoffFrequency = dissOpponentProfileIndex == 1 ? 5600f :
            dissOpponentProfileIndex == 2 ? 3650f : 4450f;
        lowPass.lowpassResonanceQ = dissOpponentProfileIndex == 2 ? 1.55f : 1.25f;
        distortion.distortionLevel = dissOpponentProfileIndex == 0 ? .16f :
            dissOpponentProfileIndex == 1 ? .085f : .13f;
        chorus.dryMix = .82f;
        chorus.wetMix1 = dissOpponentProfileIndex == 1 ? .24f : .16f;
        chorus.wetMix2 = .075f;
        chorus.wetMix3 = .03f;
        chorus.delay = dissOpponentProfileIndex == 1 ? 3.4f : 5.2f;
        chorus.rate = dissOpponentProfileIndex == 2 ? .42f : .78f;
        chorus.depth = dissOpponentProfileIndex == 1 ? .38f : .22f;
        echo.delay = dissOpponentProfileIndex == 2 ? 92f : 58f;
        echo.decayRatio = dissOpponentProfileIndex == 2 ? .22f : .14f;
        echo.dryMix = .94f;
        echo.wetMix = dissOpponentProfileIndex == 2 ? .18f : .11f;
        dissOpponentVoiceSource.bypassEffects = false;
    }

    private AudioClip LoadPreGeneratedOpponentDissTake(string voiceKey)
    {
        var language = UsesEnglishContent() ? "en" : "zh";
        var safeKey = string.IsNullOrWhiteSpace(voiceKey) ? "default" : voiceKey;
        var resourcePath = $"Audio/Diss/Opponent/{language}/{safeKey}";
        var takes = Resources.LoadAll<AudioClip>(resourcePath);
        if (takes == null || takes.Length == 0) return null;
        Array.Sort(takes, (left, right) =>
            string.CompareOrdinal(left.name, right.name));

        var historyKey = $"{language}/{safeKey}";
        dissOpponentVoiceLastTakes.TryGetValue(historyKey, out var lastTake);
        var nextTake = UnityEngine.Random.Range(0, takes.Length);
        if (takes.Length > 1 && dissOpponentVoiceLastTakes.ContainsKey(historyKey))
        {
            nextTake = UnityEngine.Random.Range(0, takes.Length - 1);
            if (nextTake >= lastTake) nextTake++;
        }
        dissOpponentVoiceLastTakes[historyKey] = nextTake;
        return takes[nextTake];
    }

    private float SecondsUntilNextDissBar()
    {
        if (beatSource == null || beatSource.clip == null ||
            !beatSource.isPlaying) return 0f;
        var bpm = Mathf.Max(1f, CurrentPerformanceBpm());
        var barDuration = 240f / bpm;
        var positionInBar = Mathf.Repeat(beatSource.time, barDuration);
        if (positionInBar <= .08f) return 0f;
        var delay = barDuration - positionInBar;
        return delay <= .08f ? 0f : delay;
    }

    private string BuildOpponentPerformanceText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var rawLines = text.Replace("\r", "").Split('\n');
        var lines = new List<string>();
        foreach (var rawLine in rawLines)
        {
            var line = rawLine.Trim();
            if (line.Length > 0) lines.Add(line.TrimEnd('.', ',', '!', '?', '。', '，', '！', '？'));
        }
        if (lines.Count == 0) return text;
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        if (lines.Count == 1) return $"[[rate 182]]{lines[0]}!";
        return $"[[rate 188]]{lines[0]}! [[slnc 170]] " +
               $"[[rate 174]]{string.Join(". [[slnc 130]] ", lines.GetRange(1, lines.Count - 1))}!";
#else
        return string.Join("! ... ", lines) + "!";
#endif
    }

    private void StopOpponentDissVoice()
    {
        dissOpponentVoiceGenerating = false;
        dissOpponentVoicePlaying = false;
        dissOpponentVoiceQueued = false;
        if (dissOpponentVoiceSource != null)
        {
            dissOpponentVoiceSource.Stop();
            dissOpponentVoiceSource.clip = null;
        }
        if (dissOpponentVoiceClip != null && dissOpponentVoiceClipOwned)
        {
            Destroy(dissOpponentVoiceClip);
        }
        dissOpponentVoiceClip = null;
        dissOpponentVoiceClipOwned = false;
    }

    private void FinishDissBattle()
    {
        if (dissBattlePhase != 2)
            dissChainCeremonyStartedAt = Time.unscaledTime;
        dissBattlePhase = 2;
        var won = DissPlayerWon();
        var firstStoryDissVictory = won && !dissStoryComplete &&
                                    dissOpponentProfileIndex ==
                                    FirstStoryDissOpponentProfileIndex;
        var hostLineCount = Mathf.Min(
            Mathf.Min(DissVictoryHostLinesChinese.Length,
                DissVictoryHostLinesEnglish.Length),
            Mathf.Min(DissDefeatHostLinesChinese.Length,
                DissDefeatHostLinesEnglish.Length));
        if (dissResultHostLineIndex < 0 ||
            dissResultHostLineIndex >= hostLineCount)
            dissResultHostLineIndex = UnityEngine.Random.Range(0,
                hostLineCount);
        if (won)
        {
            dissBattleLog = SettingsText(
                DissVictoryHostLinesChinese[dissResultHostLineIndex],
                DissVictoryHostLinesEnglish[dissResultHostLineIndex]);
        }
        else
        {
            dissBattleLog = SettingsText(
                DissDefeatHostLinesChinese[dissResultHostLineIndex],
                DissDefeatHostLinesEnglish[dissResultHostLineIndex]);
        }
        // Every completed Diss match advances the story, regardless of
        // whether it was entered from the main invite or ODD ONE.
        CompleteDissStoryIfNeeded();
        if (won && !livehouseInviteUnlocked)
        {
            livehouseInviteUnlocked = true;
            livehouseInviteUnread = true;
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
            SaveCareerProgress();
        }
        if (firstStoryDissVictory && !threatRockEventPlayed &&
            !threatRockEventPending)
            threatRockEventPending = true;
        // A locked wager settles to cash and a direct-entry win advances the
        // shared ODD ONE round, but neither replaces the standard fame reward:
        // fans, street reputation, and traffic are granted on every victory
        // and deducted on every defeat, no matter which entrance was used.
        var oddOneNote = string.Empty;
        if (oddOneBattleActive)
        {
            ResolveOddOneBattleSettlement(won);
            oddOneNote = status;
        }
        else if (!dissRewardClaimed && won)
        {
            AdvanceOddOneAfterDirectDissVictory();
        }
        if (dissRewardClaimed) return;
        dissRewardClaimed = true;
        var requestedFanDelta = won ? 18 : -8;
        var requestedStreetDelta = won ? 10 : -5;
        var requestedTrafficDelta = won ? 1200 : -480;
        var previousFans = fans;
        var previousStreet = streetReputation;
        var previousTraffic = internetTraffic;
        fans = Mathf.Max(0, fans + requestedFanDelta);
        streetReputation = Mathf.Clamp(
            streetReputation + requestedStreetDelta, 0, 999);
        internetTraffic = Mathf.Max(0,
            internetTraffic + requestedTrafficDelta);
        dissResultFanDelta = fans - previousFans;
        dissResultStreetDelta = streetReputation - previousStreet;
        dissResultTrafficDelta = internetTraffic - previousTraffic;
        if (won) cash += 120;
        var fame = SettingsText(
            $"粉丝 {FormatSignedDissDelta(dissResultFanDelta)} · " +
            $"街头声望 {FormatSignedDissDelta(dissResultStreetDelta)} · " +
            $"流量 {FormatSignedDissDelta(dissResultTrafficDelta)}",
            $"FANS {FormatSignedDissDelta(dissResultFanDelta)} · " +
            $"STREET REP {FormatSignedDissDelta(dissResultStreetDelta)} · " +
            $"TRAFFIC {FormatSignedDissDelta(dissResultTrafficDelta)}");
        status = string.IsNullOrEmpty(oddOneNote)
            ? SettingsText($"DISS 结束 · {fame}",
                $"DISS COMPLETE · {fame}")
            : $"{oddOneNote} · {fame}";
        SaveCareerProgress();
    }

    private void CompleteDissStoryIfNeeded()
    {
        if (dissStoryComplete) return;
        dissStoryComplete = true;
        dissContactNew = false;
        specialDissActive = false;
        briefIndex = 3;
        lyrics = SuggestedLyrics();
        ResetHeartbreakDialogue();
        listenerContactNew = true;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private static string FormatSignedDissDelta(int value)
    {
        return value > 0 ? $"+{value:N0}" : value.ToString("N0");
    }

    private bool DissPlayerWon()
    {
        return dissOpponentCrowd <= 0 && dissPlayerCrowd > 0;
    }

    private void DrawDissKnifeAnimation()
    {
        var elapsed = Time.unscaledTime - dissKnifeStartedAt;
        if (elapsed < 0f ||
            elapsed > DissArrowVolleyHitTime + DissArrowImpactDuration)
            return;
        var from = dissKnifeTargetsOpponent
            ? new Vector2(390f, 345f) : new Vector2(760f, 190f);
        var to = dissKnifeTargetsOpponent
            ? new Vector2(760f, 190f) : new Vector2(390f, 345f);
        var attackColor = dissKnifeTargetsOpponent
            ? new Color(.16f, .78f, 1f)
            : new Color(1f, .10f, .20f);
        var direction = dissKnifeTargetsOpponent ? 1f : -1f;

        for (var index = 0; index < DissArrowVolleyCount; index++)
        {
            var localElapsed = elapsed - index * DissArrowLaunchInterval;
            if (localElapsed < 0f) continue;
            var lane = Mathf.Sin((index + 1f) * 2.37f) * 22f;
            var arrowFrom = from + new Vector2(0f, lane);
            var arrowTo = to + new Vector2(
                Mathf.Sin((index + 1f) * 1.73f) * 7f,
                Mathf.Sin((index + 1f) * 3.11f) * 15f);

            if (localElapsed < DissArrowFlightDuration)
            {
                var progress = Mathf.SmoothStep(0f, 1f,
                    localElapsed / DissArrowFlightDuration);
                var point = Vector2.Lerp(arrowFrom, arrowTo, progress);
                point.y += Mathf.Sin(progress * Mathf.PI) *
                           (dissKnifeTargetsOpponent ? -24f : 20f);
                var visibility = Mathf.Min(
                    Mathf.Clamp01(localElapsed * 14f),
                    Mathf.Clamp01((DissArrowFlightDuration - localElapsed) *
                                  13f));

                GUI.color = new Color(attackColor.r, attackColor.g,
                    attackColor.b, visibility * .18f);
                GUI.DrawTexture(new Rect(point.x - direction * 20f - 14f,
                    point.y - 2f, 28f, 4f), whiteTexture);
                GUI.color = new Color(attackColor.r, attackColor.g,
                    attackColor.b, visibility * .92f);
                GUI.DrawTexture(new Rect(point.x - 15f, point.y - 2f,
                    30f, 4f), whiteTexture);
                GUI.DrawTexture(new Rect(point.x +
                    (direction > 0f ? 10f : -15f), point.y - 6f,
                    5f, 12f), whiteTexture);
            }
            else
            {
                var impactAge = localElapsed - DissArrowFlightDuration;
                if (impactAge >= .16f) continue;
                var fade = 1f - impactAge / .16f;
                GUI.color = new Color(attackColor.r, attackColor.g,
                    attackColor.b, fade * .72f);
                GUI.DrawTexture(new Rect(arrowTo.x - 9f, arrowTo.y - 1f,
                    18f, 2f), whiteTexture);
                GUI.DrawTexture(new Rect(arrowTo.x - 1f, arrowTo.y - 9f,
                    2f, 18f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawContactAvatar(Rect rect, int publisher, bool unlocked)
    {
        if (publisher == LivehouseContactIndex)
        {
            DrawReleaseCommentAvatar(rect, "LIVEHOUSE", beatRose);
            return;
        }
        if (publisher == EmoBoyContactIndex)
        {
            DrawReleaseCommentAvatar(rect, EmoBoyDialogue.ContactName, beatLavender);
            return;
        }
        if (publisher == InternetChallengeContactIndex)
        {
            if (viralInfluencerAvatarTexture != null)
            {
                DrawReleasePortraitFrame(rect, acid);
                var inset = new Rect(rect.x + 4f, rect.y + 4f,
                    rect.width - 8f, rect.height - 8f);
                GUI.color = new Color(.018f, .012f, .027f);
                GUI.DrawTexture(inset, whiteTexture);
                GUI.color = Color.white;
                GUI.DrawTexture(inset, viralInfluencerAvatarTexture,
                    ScaleMode.ScaleAndCrop);
                return;
            }
            DrawReleaseCommentAvatar(rect, "@challenge_kid", acid);
            return;
        }
        if (publisher == UnknownContactIndex)
        {
            DrawReleasePortraitFrame(rect, beatRose);
            var inset = new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f);
            GUI.color = new Color(.018f, .012f, .027f);
            GUI.DrawTexture(inset, whiteTexture);
            if (storyFlags.producerArrivalComplete &&
                feyaAvatarTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(inset, feyaAvatarTexture,
                    ScaleMode.ScaleAndCrop);
                return;
            }
            var questionStyle = new GUIStyle(titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Mathf.Min(32f, rect.height * .48f)),
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = beatRose;
            GUI.Label(inset, "?", questionStyle);
            GUI.color = Color.white;
            return;
        }
        if (publisher == RadioContactIndex)
        {
            EnsureFreestyleVisuals();
            DrawFreestyleHostFrame(rect, FreestyleHostReaction.GoodHit, 0);
            return;
        }
        if (publisher == ListenerContactIndex)
        {
            DrawReleaseCommentAvatar(rect, "@OnlineAt2AM", beatRose);
            return;
        }
        if (publisher == ProducerContactIndex)
        {
            DrawReleaseCommentAvatar(rect, "@808archive", beatLavender);
            return;
        }
        if (publisher == DissContactIndex)
        {
            DrawDissAvatar(rect, false);
            return;
        }
        if (contactAvatars != null)
        {
            // The contact sheet predates the DJ Mike story. Its third portrait
            // is the underground DJ, while the second works better as the
            // later radio contact, so map those two story roles explicitly.
            var avatarIndex = publisher == 1 ? 2 : publisher == 2 ? 1 : publisher;
            GUI.color = unlocked ? Color.white : new Color(.20f, .20f, .24f);
            GUI.DrawTextureWithTexCoords(rect, contactAvatars,
                new Rect(avatarIndex * .25f, 0f, .25f, 1f));
            GUI.color = Color.white;
        }
        else
        {
            GUI.color = unlocked ? new Color(.20f, .10f, .28f) : new Color(.08f, .07f, .09f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
        }
    }

    private bool IsPhoneContactUnlocked(int contact)
    {
        if (contact == LivehouseContactIndex)
            return livehouseInviteUnlocked;
        if (contact == PillSellerContactIndex)
            return PillSellerContactIsUnlocked();
        if (contact == EmoBoyContactIndex) return emoBoyRequest.unlocked;
        if (contact == InternetChallengeContactIndex)
            return InternetChallengeContactIsUnlocked();
        if (contact == RadioContactIndex)
            return novaRadioStory.unlocked || FreestyleContactWasTriggered();
        if (contact == UnknownContactIndex)
            return anonymousContactUnlocked;
        if (IsRetiredPublisher(contact))
            return false;

        // Chapter-two debug entry can unlock the returning client without
        // reconstructing every chapter-one completion flag. The Emo Rap
        // conversation shares the original listener row, so keep that row
        // reachable whenever the request itself says it is unlocked.
        if (contact == ListenerContactIndex && emoBoyRequest.unlocked)
            return true;

        // The debug FEAT offer can arrive before the opening contract. Keep
        // its sender reachable after the popup is opened or dismissed.
        if (DebugTriggerProducerFeatAtCareerStart &&
            contact == ProducerContactIndex &&
            careerEventSeen[ProducerInviteEventIndex])
            return true;
        if (contact == ProducerContactIndex && careerEventPending &&
            careerEventIndex == ProducerInviteEventIndex)
            return true;

        // The first contract is deliberately linear. Until Still Alive is
        // released, only its publisher (the label boss) can be contacted.
        if (!completedTasks[0])
            return contact == briefPublishers[0];

        if (contact == 0)
            return true;
        if (contact == 1)
            // Task 02 belongs to DJ Mike. The old flow only unlocked this
            // contact after the optional kit-reward sequence had fully closed,
            // so the job could exist while its conversation stayed hidden.
            // A pending assignment must always make its sender reachable.
            return djMikeContactUnlocked ||
                   NextAvailableTaskForPublisher(contact) >= 0;
        if (contact == ListenerContactIndex)
            return emoBoyRequest.unlocked ||
                   completedTasks[2] && dissStoryComplete;
        if (contact == DissContactIndex)
            return DissContactWasTriggered();
        if (contact == ProducerContactIndex)
            return careerEventSeen[ProducerInviteEventIndex] ||
                   producerContactAccepted || producerCollabActive ||
                   producerCollabReleased || producerFeatStoryComplete;
        if (!completedTasks[1])
            return false;
        return contact >= 0 && contact < publisherFanRequirements.Length &&
               fans >= publisherFanRequirements[contact];
    }

    private bool FreestyleContactWasTriggered()
    {
        return freestyleStoryComplete || stage == Stage.Freestyle ||
               careerEventSeen != null && careerEventSeen.Length > 0 &&
               careerEventSeen[0];
    }

    private bool DissContactWasTriggered()
    {
        return dissStoryComplete || dissContactNew || dissBattleOpen ||
               specialDissActive ||
               careerEventSeen != null && careerEventSeen.Length > 1 &&
               careerEventSeen[1] ||
               completedTasks != null && completedTasks.Length > 2 &&
               completedTasks[2];
    }

    private int NextAvailableTaskForPublisher(int publisher)
    {
        if (IsRetiredPublisher(publisher)) return -1;
        // A completed DISS battle is authoritative: HEARTBREAK is the next
        // authored assignment. Do not let an older save's missing upstream
        // contact flag make the listener show a disabled mission card.
        if (publisher == ListenerContactIndex && dissStoryComplete &&
            completedTasks != null && completedTasks.Length > 3 &&
            !completedTasks[3])
            return 3;
        // One conversation exposes one assignment. Always finish the earliest
        // pending brief from this contact before they send a later one.
        for (var task = 0; task < AvailableJobCount(); task++)
        {
            if (!IsRetiredCareerBrief(task) && !completedTasks[task] &&
                briefPublishers[task] == publisher)
                return task;
        }
        return -1;
    }

    private bool IsRetiredCareerBrief(int task)
    {
        return !ChapterOneStoryPolicy.IsAuthoredBrief(task) ||
               task < briefPublishers.Length &&
               IsRetiredPublisher(briefPublishers[task]);
    }

    private static bool IsRetiredPublisher(int publisher)
    {
        return publisher == RetiredBlockFmPublisherIndex ||
               publisher == RetiredVantaPublisherIndex;
    }

    private bool FreestyleStoryPrerequisitesComplete()
    {
        return ChapterOneStoryPolicy.CanUnlockFreestyle(
            CurrentChapterOneStoryProgress());
    }

    private ChapterOneStoryProgress CurrentChapterOneStoryProgress()
    {
        var enoughTasks = completedTasks != null && completedTasks.Length > 4;
        return new ChapterOneStoryProgress
        {
            stillAliveComplete = enoughTasks && completedTasks[0],
            newDrumKitUnlocked = oldSchoolDrumKitUnlocked,
            streetStoryComplete = enoughTasks && completedTasks[1],
            firstUnknownContactComplete = storyFlags.producerContact1Complete,
            producerFeatComplete = producerFeatStoryComplete,
            dreamComplete = enoughTasks && completedTasks[2],
            dissBattleComplete = dissStoryComplete,
            heartbreakComplete = enoughTasks && completedTasks[3],
            freestyleComplete = freestyleStoryComplete,
            secondUnknownContactComplete = storyFlags.producerContact2Complete,
            track05Complete = enoughTasks && completedTasks[4] &&
                              storyFlags.producerContact3Complete,
            feyaReturnComplete = storyFlags.producerArrivalComplete
        };
    }

    private void ClearPrematureFreestyleInvite()
    {
        if (careerEventSeen != null && careerEventSeen.Length > 0)
            careerEventSeen[0] = false;
        if (careerEventIndex == 0)
        {
            careerEventIndex = -1;
            careerEventPending = false;
            careerEventResolved = false;
            careerEventResult = "";
        }
        freestyleContactUnread = false;
        if (selectedPublisher == RadioContactIndex)
            selectedPublisher = -1;
    }

    private void DrawPhoneJobs(Rect phone)
    {
        var availableLimit = AvailableJobCount();
        var taskIds = new List<int>();
        for (var task = 0; task < availableLimit; task++)
        {
            if (IsRetiredCareerBrief(task)) continue;
            if (completedTasks[task]) continue;
            // TRACK 05 is accepted and resumed inside UNKNOWN's conversation.
            // Hiding it here prevents the generic Jobs app from bypassing the
            // post-Freestyle dialogue and its Beat-only submission path.
            if (task == 4) continue;
            // Street Story is sent only after the player has answered all
            // three DJ Mike messages. This prevents the Jobs app from
            // bypassing the character-building conversation.
            if (task == 1 && !DjMikeIntroComplete()) continue;
            if (task == 2 &&
                (!DreamAssignmentUnlocked() || !DreamIntroComplete())) continue;
            if (task == 3 && !HeartbreakIntroComplete()) continue;
            if (selectedPublisher >= 0 && briefPublishers[task] != selectedPublisher) continue;
            taskIds.Add(task);
        }
        if (taskIds.Count > 0 && !taskIds.Contains(briefIndex))
        {
            briefIndex = taskIds[0];
            lyrics = SuggestedLyrics();
        }

        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        var scrollArea = new Rect(contentX, phone.y + 100, contentWidth, 452);
        var viewWidth = contentWidth - 18;
        var viewHeight = Mathf.Max(scrollArea.height, taskIds.Count * 158f + 8f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0, shown * 158f, viewWidth - 4, 146f);
            DrawPhoneInsetPanel(card,
                task == briefIndex
                    ? new Color(.11f, .067f, .15f)
                    : new Color(.055f, .041f, .073f),
                false, false);
            GUI.color = task == briefIndex ? acid : new Color(.58f, .34f, .72f);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f, 3f, card.height - 6f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 20, card.y + 12, card.width - 150, 28),
                !completedTasks[0] && task == 0
                    ? SettingsText("新手委托 // ", "FIRST JOB // ") +
                      BriefTitleAt(task)
                    : task == 1
                        ? Loc("phone.job.new_song") + " // " + BriefTitleAt(task)
                        : BriefTitleAt(task), subtitleStyle);
            GUI.Label(new Rect(card.x + 20, card.y + 44, card.width - 40, 36),
                BriefDescriptionAt(task), smallStyle);
            GUI.color = beatIce;
            GUI.Label(new Rect(card.x + 20, card.y + 81, card.width - 40, 22),
                LocFormat("phone.job.direction",
                    UsesEnglishContent() ? briefMoodsEnglish[task] : briefMoods[task]),
                smallStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 20, card.y + 112, card.width - 150, 22),
                $"{PublisherName(briefPublishers[task])}　¥{200 + task * 15}", smallStyle);
            if (DrawPhoneActionButton(new Rect(card.xMax - 108, card.y + 108, 92, 30),
                    task == briefIndex
                        ? SettingsText("已选择", "SELECTED")
                        : SettingsText("选择", "SELECT"), task == briefIndex))
                SelectPhoneJob(task);
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);

        if (taskIds.Count == 0)
        {
            GUI.Label(new Rect(contentX + 12, phone.y + 166, contentWidth - 24, 90),
                SettingsText(
                    selectedPublisher == 0 && DreamMessagePending()
                        ? "先回复老板。Dream 会在聊完后出现。"
                        : selectedPublisher == 1 && !DjMikeIntroComplete()
                        ? "先回一下 DJ 老麦的消息。任务会在聊完后出现。"
                        : selectedPublisher >= 0
                        ? "这个联系人目前没有未完成的工作。\n做过的任务已经移到作品档案。"
                        : "当前没有未完成的任务。\n可以去作品档案查看以前的作品。",
                    selectedPublisher == 0 && DreamMessagePending()
                        ? "ANSWER THE BOSS FIRST. DREAM APPEARS AFTER THE CONVERSATION."
                        : selectedPublisher == 1 && !DjMikeIntroComplete()
                        ? "ANSWER DJ MIKE FIRST. THE JOB APPEARS AFTER THE CONVERSATION."
                        : selectedPublisher >= 0
                        ? "NO UNFINISHED JOBS FROM THIS CONTACT.\nCOMPLETED WORK MOVED TO ARCHIVE."
                        : "NO UNFINISHED JOBS.\nVIEW EARLIER TRACKS IN THE ARCHIVE."),
                bodyStyle);
        }
        else
        {
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 568, contentWidth, 42),
                    SettingsText($"接受《{BriefTitleAt(briefIndex)}》 >",
                        $"ACCEPT // {BriefTitleAt(briefIndex)} >"), true))
                AcceptPhoneTaskToStudio(briefIndex);
        }
    }

    private void AcceptPhoneTaskToStudio(int task)
    {
        task = Mathf.Clamp(task, 0, briefs.Length - 1);
        SelectPhoneJob(task);
        if (briefIndex != task) return;

        PlayDialogueChoiceConfirm();
        studioTaskAccepted = true;
        UnlockStylesForStudioTask(task);
        freeSessionMode = false;
        chapterOneFlowDirectEntry = false;
        beatWorkspaceNeedsFreshStart = true;
        phoneOpen = false;
        phoneAppPage = 1;
        stage = Stage.Brief;
        taskUnread = false;
        studioToast = SettingsText(
            $"任务已接入 · {BriefTitleAt(briefIndex)}",
            $"TASK ACCEPTED · {BriefTitleAt(briefIndex)}");
        studioToastUntil = Time.unscaledTime + 3.2f;
        status = SettingsText(
            "任务已显示在主页 · 从右侧选择制作步骤",
            "TASK SHOWN ON THE STUDIO PAGE · CHOOSE A PRODUCTION STEP ON THE RIGHT");
        SaveCareerProgress();
    }

    private void SelectPhoneJob(int task)
    {
        if (task == 3 && !HeartbreakIntroComplete())
        {
            selectedPublisher = ListenerContactIndex;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回完 @凌晨两点在线的消息。",
                "FINISH THE CONVERSATION WITH @OnlineAt2AM FIRST.");
            return;
        }

        if (task == 2 &&
            (!DreamAssignmentUnlocked() || !DreamIntroComplete()))
        {
            selectedPublisher = 0;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回复老板，他还没把话说完。",
                "ANSWER THE BOSS FIRST. HE HASN'T FINISHED.");
            return;
        }

        if (task == 1 && !DjMikeIntroComplete())
        {
            selectedPublisher = 1;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回复 DJ 老麦，他还没把任务说完。",
                "ANSWER DJ MIKE FIRST. HE HASN'T FINISHED THE PITCH.");
            return;
        }

        if (!completedTasks[0] && task != 0)
        {
            briefIndex = 0;
            status = SettingsText(
                "第一首歌只能选择《Still Alive》。",
                "YOUR FIRST SONG MUST BE STILL ALIVE.");
            return;
        }

        briefIndex = task;
        studioTaskAccepted = false;
        lyrics = SuggestedLyrics();
        taskUnread = false;
        status = SettingsText(
            $"已选择委托：{BriefTitleAt(briefIndex)} · 还没有正式接单",
            $"JOB SELECTED: {BriefTitleAt(briefIndex)} · NOT ACCEPTED YET");
        SaveCareerProgress();
    }

    private void DrawPhoneArchive(Rect phone)
    {
        var taskIds = new List<int>();
        for (var task = 0; task < completedTasks.Length && task < briefs.Length; task++)
            if (completedTasks[task])
                taskIds.Add(task);

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        GUI.Label(new Rect(contentX, phone.y + 92f, contentWidth, 38f),
            SettingsText($"已完成 {taskIds.Count} 个任务",
                $"{taskIds.Count} COMPLETED JOBS"), subtitleStyle);

        if (taskIds.Count == 0)
        {
            DrawPhoneInsetPanel(new Rect(contentX, phone.y + 180f,
                    contentWidth, 132f),
                new Color(.045f, .036f, .060f), false, false);
            GUI.Label(new Rect(contentX + 18f, phone.y + 202f,
                    contentWidth - 36f, 88f),
                SettingsText("档案还是空的。\n先完成一次发行，这里才会留下案底。",
                    "THE ARCHIVE IS EMPTY.\nFINISH A RELEASE TO LEAVE EVIDENCE."),
                bodyStyle);
            return;
        }

        var scrollArea = new Rect(contentX, phone.y + 132f, contentWidth, 426f);
        var viewWidth = contentWidth - 18f;
        var cardHeight = 174f;
        var viewHeight = Mathf.Max(scrollArea.height,
            taskIds.Count * cardHeight + 6f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var archiveGradeStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var archiveScoreStyle = new GUIStyle(archiveGradeStyle)
        {
            fontSize = 22
        };
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0f, shown * cardHeight, viewWidth - 4f, 160f);
            DrawPhoneInsetPanel(card, new Color(.052f, .040f, .070f),
                false, false);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f,
                4f, card.height - 6f), whiteTexture);
            GUI.Label(new Rect(card.x + 18f, card.y + 10f,
                    card.width - 36f, 28f),
                BriefTitleAt(task), subtitleStyle);

            var gradePanel = new Rect(card.x + 18f, card.y + 44f,
                92f, 54f);
            var scorePanel = new Rect(card.x + 120f, card.y + 44f,
                card.width - 138f, 54f);
            DrawPhoneInsetPanel(gradePanel, new Color(.030f, .022f, .040f),
                false, false);
            DrawPhoneInsetPanel(scorePanel, new Color(.030f, .022f, .040f),
                false, false);
            GUI.Label(new Rect(gradePanel.x + 4f, gradePanel.y + 2f,
                    gradePanel.width - 8f, 16f),
                SettingsText("评级", "GRADE"), phoneNavStyle);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.Label(new Rect(gradePanel.x + 4f, gradePanel.y + 14f,
                    gradePanel.width - 8f, 36f),
                string.IsNullOrWhiteSpace(completedTaskGrades[task])
                    ? "—"
                    : completedTaskGrades[task], archiveGradeStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(scorePanel.x + 4f, scorePanel.y + 2f,
                    scorePanel.width - 8f, 16f),
                SettingsText("综合分数", "FINAL SCORE"), phoneNavStyle);
            GUI.Label(new Rect(scorePanel.x + 4f, scorePanel.y + 14f,
                    scorePanel.width - 8f, 36f),
                completedTaskScores[task] > 0
                    ? completedTaskScores[task].ToString("000")
                    : "—", archiveScoreStyle);

            var playRect = new Rect(card.x + 18f, card.y + 110f,
                card.width - 36f, 38f);
            var hasPlayback = completedTaskBeatClips[task] != null ||
                              completedTaskVocalClips[task] != null;
            var playingThis = archivedTaskPlaybackTask == task;
            var archiveControlsEnabled = GUI.enabled;
            GUI.enabled = archiveControlsEnabled && hasPlayback;
            if (DrawPhoneActionButton(playRect,
                    !hasPlayback
                        ? SettingsText("无音频", "NO AUDIO")
                        : playingThis
                        ? SettingsText("停止", "STOP")
                        : SettingsText("播放", "PLAY"),
                    hasPlayback))
                ToggleArchivedTaskPlayback(task);
            GUI.enabled = archiveControlsEnabled;
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);
    }

    private Color GradeColor(string grade)
    {
        switch (grade)
        {
            case "S": return acid;
            case "A": return beatIce;
            case "B": return beatLavender;
            case "C": return new Color(.92f, .67f, .24f);
            default: return beatRose;
        }
    }


    private void ToggleArchivedTaskPlayback(int task)
    {
        if (archivedTaskPlaybackTask == task)
        {
            StopArchivedTaskPlayback();
            return;
        }
        StopArchivedTaskPlayback();
        if (task < 0 || task >= completedTaskBeatClips.Length) return;
        var archivedBeat = completedTaskBeatClips[task];
        var archivedVocal = completedTaskVocalClips[task];
        if (archivedBeat == null && archivedVocal == null) return;

        archivePlaybackPreviousBeatClip = beatSource.clip;
        archivePlaybackPreviousVocalClip = vocalSource.clip;
        archivePlaybackPreviousBeatLoop = beatSource.loop;
        archivePlaybackPreviousVocalLoop = vocalSource.loop;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.enabled = true;
        beatSource.mute = false;
        beatSource.pitch = 1f;
        beatSource.spatialBlend = 0f;
        vocalSource.enabled = true;
        vocalSource.mute = false;
        vocalSource.pitch = 1f;
        vocalSource.spatialBlend = 0f;
        if (lobbyBgmSource != null)
        {
            lobbyBgmSource.Stop();
            lobbyBgmSource.volume = 0f;
        }
        beatSource.clip = archivedBeat;
        beatSource.loop = false;
        beatSource.volume = .55f;
        vocalSource.clip = archivedVocal;
        vocalSource.volume = 1f;
        var offset = completedTaskVocalOffsets[task];
        var dspStart = AudioSettings.dspTime + .08d;
        if (archivedBeat != null)
        {
            beatSource.time = 0f;
            beatSource.PlayScheduled(dspStart);
        }
        if (archivedVocal != null)
        {
            vocalSource.time = Mathf.Clamp(offset < 0f ? -offset : 0f,
                0f, Mathf.Max(0f, archivedVocal.length - .001f));
            vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, offset));
        }
        archivedTaskPlaybackTask = task;
        archivedTaskPlaybackEndsAt = Time.unscaledTime + Mathf.Max(
            archivedBeat != null ? archivedBeat.length : 0f,
            archivedVocal != null
                ? archivedVocal.length + Mathf.Max(0f, offset) : 0f);
        status = SettingsText($"正在播放《{BriefTitleAt(task)}》",
            $"PLAYING {BriefTitleAt(task)}");
    }

    private void UpdateArchivedTaskPlayback()
    {
        if (archivedTaskPlaybackTask < 0 ||
            Time.unscaledTime < archivedTaskPlaybackEndsAt) return;
        StopArchivedTaskPlayback();
    }

    private void StopArchivedTaskPlayback()
    {
        if (archivedTaskPlaybackTask < 0) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.clip = archivePlaybackPreviousBeatClip;
        beatSource.loop = archivePlaybackPreviousBeatLoop;
        vocalSource.clip = archivePlaybackPreviousVocalClip;
        vocalSource.loop = archivePlaybackPreviousVocalLoop;
        if (beatSource.clip != null) beatSource.time = 0f;
        if (vocalSource.clip != null) vocalSource.time = 0f;
        archivedTaskPlaybackTask = -1;
        viralPreviewPlaybackMusicFileId = "";
        archivedTaskPlaybackEndsAt = 0f;
        status = SettingsText("作品播放结束", "ARCHIVE PLAYBACK ENDED");
    }

    private int AvailableJobCount()
    {
        if (!completedTasks[0]) return 1;
        if (!completedTasks[1]) return 2;
        if (!storyFlags.producerContact1Complete ||
            !producerFeatStoryComplete) return 2;
        if (!completedTasks[2]) return 3;
        if (!dissStoryComplete) return 3;
        if (!completedTasks[3]) return 4;
        if (!anonymousTrack05Unlocked) return 4;
        if (!completedTasks[4]) return 5;
        // The authored first chapter ends with TRACK 05 and FEYA's return.
        // Later placeholder briefs must not unlock from fan count.
        return ChapterOneStoryPolicy.AuthoredBriefCount;
    }

    private void DrawSoundrein(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        // phoneNavStyle inherits the body label's eight-pixel vertical
        // padding.  These compact 15-18 px metadata rows cannot accommodate
        // that padding, so their glyphs collapse into a thin clipped strip.
        var soundreinMetaLeftStyle = new GUIStyle(phoneNavStyle)
        {
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleLeft
        };
        var soundreinMetaCenterStyle = new GUIStyle(soundreinMetaLeftStyle)
        {
            alignment = TextAnchor.MiddleCenter
        };
        var soundreinSectionTitleStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = false,
            clipping = TextClipping.Overflow
        };
        var playerCard = new Rect(contentX, phone.y + 94f, contentWidth, 72f);
        var playerHovered = playerCard.Contains(Event.current.mousePosition);
        var playerDrawn = DrawPhoneInsetPanel(playerCard,
            new Color(.050f, .037f, .068f), playerHovered, false);
        DrawPlayerVoiceAvatar(new Rect(playerDrawn.x + 10f, playerDrawn.y + 9f,
            54f, 54f));
        GUI.color = acid;
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 8f,
            150f, 24f), "@" + DisplayPlayerId(), phoneContactNameStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 31f,
            104f, 17f), "UNDERGO", soundreinMetaLeftStyle);
        GUI.color = undergroundChartRank > 0 ? beatIce : acid;
        GUI.Label(new Rect(playerDrawn.xMax - 112f, playerDrawn.y + 8f,
                98f, 18f),
            undergroundChartRank > 0 ? $"#{undergroundChartRank:00}" : "UNRANKED",
            soundreinMetaCenterStyle);
        GUI.color = new Color(.70f, .66f, .76f);
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 49f,
                playerDrawn.width - 92f, 15f),
            SettingsText($"{fans} 粉丝 · {CompletedReleaseCount()} 首歌  >",
                $"{fans} FANS · {CompletedReleaseCount()} TRACKS  >"),
            soundreinMetaLeftStyle);
        GUI.color = Color.white;
        if (playerHovered) UseHandCursor(playerCard);
        if (UiButton(playerCard, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 7;
            phoneScroll = Vector2.zero;
            return;
        }

        GUI.color = acid;
        GUI.Label(new Rect(contentX, phone.y + 173f, contentWidth, 30f),
            SettingsText("热门 RAPPER // 实时讨论", "TRENDING RAPPERS // LIVE"),
            soundreinSectionTitleStyle);
        GUI.color = Color.white;
        var handles = new[] { "@NEONSAINT", PublisherName(ProducerContactIndex), "@MOONWIRE" };
        var ranks = new[] { "#04", "#17", "NEW" };
        var posts = new[]
        {
            SettingsText("到底是 Beat 抬了他，还是他抬了 Beat？",
                "Did the beat carry them, or did they carry the beat?"),
            SettingsText("第二段 Verse 刚刚把地下室房租唱涨了。",
                "That second verse just raised the rent."),
            SettingsText("厂牌工业品，还是地下室奇迹？",
                "Industry plant or basement miracle?")
        };
        var accents = new[] { beatIce, beatRose, acid };
        var baseReplies = new[] { 23, 18, 9 };
        var baseHeat = new[] { 127, 98, 45 };
        for (var i = 0; i < handles.Length; i++)
        {
            var card = new Rect(contentX, phone.y + 205f + i * 94f,
                contentWidth, 86f);
            var threadHovered = card.Contains(Event.current.mousePosition);
            var drawn = DrawPhoneInsetPanel(card,
                new Color(.040f, .031f, .053f), threadHovered, false);
            GUI.color = accents[i];
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
                drawn.height - 6f), whiteTexture);
            DrawReleaseCommentAvatar(
                new Rect(drawn.x + 12f, drawn.y + 13f, 56f, 56f),
                handles[i], accents[i]);
            GUI.color = accents[i];
            GUI.Label(new Rect(drawn.x + 78f, drawn.y + 7f, 42f, 18f),
                ranks[i], soundreinMetaCenterStyle);
            GUI.Label(new Rect(drawn.x + 119f, drawn.y + 6f,
                drawn.width - 130f, 20f), handles[i], phoneContactNameStyle);
            GUI.color = Color.white;
            var threadPostStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                wordWrap = true,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(drawn.x + 79f, drawn.y + 29f,
                drawn.width - 92f, 31f), posts[i], threadPostStyle);
            GUI.color = new Color(.62f, .59f, .70f);
            var discussionGrowth = Mathf.Max(0, ForumDiscussionVolume() - 4);
            GUI.Label(new Rect(drawn.x + 79f, drawn.y + 62f,
                    drawn.width - 92f, 15f),
                SettingsText($"{baseReplies[i] + discussionGrowth} 回复 · 热度 {baseHeat[i] + discussionGrowth * 3}",
                    $"{baseReplies[i] + discussionGrowth} REPLIES · {baseHeat[i] + discussionGrowth * 3} HEAT"),
                soundreinMetaLeftStyle);
            GUI.color = Color.white;
            if (threadHovered) UseHandCursor(card);
            if (UiButton(card, GUIContent.none, GUIStyle.none))
                status = SettingsText($"正在围观 {handles[i]} · 讨论还在增长",
                    $"WATCHING {handles[i]} · THREAD STILL GROWING");
        }

        var chartButton = new Rect(contentX, phone.y + 493f, contentWidth, 46f);
        var hovered = chartButton.Contains(Event.current.mousePosition);
        var chartButtonDrawn = DrawPhoneInsetPanel(chartButton,
            undergroundChartRank > 0
                ? new Color(.085f, .070f, .025f)
                : new Color(.060f, .043f, .080f), hovered, false);
        GUI.color = undergroundChartRank > 0 ? acid : beatLavender;
        GUI.DrawTexture(new Rect(chartButtonDrawn.x + 4f, chartButtonDrawn.y + 4f,
            3f, chartButtonDrawn.height - 8f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(chartButtonDrawn.x + 14f, chartButtonDrawn.y + 8f,
                chartButtonDrawn.width - 28f, 24f),
            SettingsText("查看地下 TOP 50  >", "VIEW UNDERGROUND TOP 50  >"),
            phoneContactNameStyle);
        if (hovered) UseHandCursor(chartButton);
        if (UiButton(chartButton, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 6;
            phoneScroll = Vector2.zero;
            status = SettingsText("地下榜单已打开 · 没上榜也是一种排名",
                "UNDERGROUND CHART OPEN · UNRANKED IS STILL A POSITION");
        }
        GUI.color = beatLavender;
        GUI.Label(new Rect(contentX, phone.y + 544f, contentWidth, 22f),
            undergroundChartRank > 0
                ? SettingsText($"你：#{undergroundChartRank:00} / TOP 50",
                    $"YOU: #{undergroundChartRank:00} / TOP 50")
                : SettingsText("你：... / 未上榜", "YOU: ... / UNRANKED"),
            phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawPlayerVoiceAvatar(Rect rect)
    {
        // SOUNDREIN is the player's public profile, so it should use the same
        // fixed, faceless hooded identity as the Diss arena rather than the
        // old waveform placeholder.
        DrawDissAvatar(rect, true);
    }

    private int CompletedReleaseCount()
    {
        var count = 0;
        for (var task = 0; task < completedTasks.Length && task < briefs.Length; task++)
            if (completedTasks[task]) count++;
        return count;
    }

    private int ForumDiscussionVolume()
    {
        var rankBonus = undergroundChartRank > 0
            ? Mathf.Clamp(6 - undergroundChartRank / 10, 1, 5)
            : 0;
        var fanBonus = fans >= 500 ? 6 : fans >= 100 ? 4 :
            fans >= 25 ? 2 : fans >= 8 ? 1 : 0;
        var controversyBonus = Mathf.Clamp(releaseControversyScore / 22, 0, 5);
        return Mathf.Clamp(4 + fanBonus + rankBonus + controversyBonus,
            4, 20);
    }

    private void DrawSoundreinPlayerProfile(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var soundreinMetaLeftStyle = new GUIStyle(phoneNavStyle)
        {
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleLeft
        };
        var soundreinMetaCenterStyle = new GUIStyle(soundreinMetaLeftStyle)
        {
            alignment = TextAnchor.MiddleCenter
        };
        var profile = new Rect(contentX, phone.y + 94f, contentWidth, 98f);
        DrawPhoneInsetPanel(profile, new Color(.048f, .036f, .066f),
            false, false);
        DrawPlayerVoiceAvatar(new Rect(profile.x + 11f, profile.y + 11f, 76f, 76f));
        GUI.color = acid;
        GUI.Label(new Rect(profile.x + 99f, profile.y + 8f,
            138f, 24f), "@" + DisplayPlayerId(), subtitleStyle);
        GUI.color = undergroundChartRank > 0 ? beatIce : acid;
        GUI.Label(new Rect(profile.xMax - 96f, profile.y + 10f,
                82f, 18f),
            undergroundChartRank > 0 ? $"#{undergroundChartRank:00}" : "UNRANKED",
            soundreinMetaCenterStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(profile.x + 99f, profile.y + 34f,
            140f, 18f), "UNDERGO", phoneContactNameStyle);
        GUI.color = new Color(.68f, .64f, .74f);
        GUI.Label(new Rect(profile.x + 99f, profile.y + 55f,
                profile.width - 112f, 16f),
            SettingsText($"{fans} 粉丝 · {CompletedReleaseCount()} 首歌",
                $"{fans} FANS · {CompletedReleaseCount()} TRACKS"),
            soundreinMetaLeftStyle);
        GUI.Label(new Rect(profile.x + 99f, profile.y + 75f,
                profile.width - 112f, 16f),
            SettingsText("简介：新声音，旧麦克风。",
                "BIO: NEW VOICE. OLD MIC."), soundreinMetaLeftStyle);
        GUI.color = Color.white;

        var releasedTasks = new List<int>();
        for (var task = completedTasks.Length - 1; task >= 0; task--)
            if (task < briefs.Length && completedTasks[task])
                releasedTasks.Add(task);

        var commentCount = Mathf.Max(4, Mathf.Min(6, liveComments.Count));
        var tracksHeight = releasedTasks.Count == 0
            ? 118f
            : releasedTasks.Count * 64f + 34f;
        var wallStart = tracksHeight + 38f;
        var summaryY = wallStart + 32f + commentCount * 64f;
        var viewHeight = summaryY + 62f;
        var scrollArea = new Rect(contentX, phone.y + 202f, contentWidth, 378f);
        var viewWidth = contentWidth - 18f;
        var contentHeight = Mathf.Max(scrollArea.height, viewHeight);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, contentHeight));

        GUI.color = acid;
        GUI.Label(new Rect(0f, 0f, viewWidth, 28f),
            SettingsText("已发行歌曲", "RELEASED TRACKS"), subtitleStyle);
        GUI.color = Color.white;
        if (releasedTasks.Count == 0)
        {
            var empty = new Rect(0f, 31f, viewWidth - 4f, 84f);
            DrawPhoneInsetPanel(empty, new Color(.034f, .029f, .046f),
                false, false);
            DrawPlayerVoiceAvatar(new Rect(empty.center.x - 22f,
                empty.y + 9f, 44f, 38f));
            GUI.color = acid;
            GUI.Label(new Rect(empty.x + 10f, empty.y + 48f,
                empty.width - 20f, 17f),
                SettingsText("还没有发行歌曲", "NO RELEASES YET"), phoneNavStyle);
            GUI.color = new Color(.62f, .59f, .69f);
            GUI.Label(new Rect(empty.x + 10f, empty.y + 64f,
                    empty.width - 20f, 15f),
                SettingsText("先发一首，给他们一点可以吵的。",
                    "DROP A TRACK. GIVE THEM SOMETHING TO ARGUE ABOUT."),
                phoneNavStyle);
        }
        else
        {
            for (var shown = 0; shown < releasedTasks.Count; shown++)
            {
                var task = releasedTasks[shown];
                var track = new Rect(0f, 31f + shown * 64f,
                    viewWidth - 4f, 56f);
                DrawPhoneInsetPanel(track, new Color(.040f, .032f, .054f),
                    false, false);
                GUI.color = GradeColor(completedTaskGrades[task]);
                GUI.DrawTexture(new Rect(track.x + 3f, track.y + 3f,
                    3f, track.height - 6f), whiteTexture);
                GUI.Label(new Rect(track.x + 12f, track.y + 7f,
                    track.width - 62f, 20f), BriefTitleAt(task),
                    phoneContactNameStyle);
                GUI.Label(new Rect(track.xMax - 43f, track.y + 7f,
                    30f, 20f), completedTaskGrades[task] ?? "—", phoneNavStyle);
                GUI.color = new Color(.67f, .64f, .72f);
                GUI.Label(new Rect(track.x + 12f, track.y + 31f,
                        track.width - 24f, 17f),
                    SettingsText(
                        $"综合 {ReleaseScoreText(completedTaskGrades[task] == "--" ? -1 : completedTaskScores[task])} · 演唱 {ReleaseScoreText(completedTaskVocalScores[task])} · BEAT {completedTaskBeatScores[task]:000}",
                        $"FINAL {ReleaseScoreText(completedTaskGrades[task] == "--" ? -1 : completedTaskScores[task])} · VOCAL {ReleaseScoreText(completedTaskVocalScores[task])} · BEAT {completedTaskBeatScores[task]:000}"),
                    phoneNavStyle);
                GUI.color = Color.white;
            }
        }

        GUI.color = acid;
        GUI.Label(new Rect(0f, wallStart, viewWidth, 28f),
            SettingsText("留言墙 // 粉丝 + 黑粉", "WALL // FAN MAIL + HATE MAIL"),
            subtitleStyle);
        GUI.color = Color.white;
        for (var i = 0; i < commentCount; i++)
        {
            var persona = i < liveCommentPersonas.Count
                ? liveCommentPersonas[i]
                : DefaultSoundreinPersona(i);
            var author = i < liveCommentAuthors.Count
                ? liveCommentAuthors[i]
                : DefaultSoundreinAuthor(i);
            var comment = i < liveComments.Count
                ? liveComments[i]
                : DefaultSoundreinComment(i);
            var accentColor = CommentPersonaAccent(persona);
            var row = new Rect(0f, wallStart + 31f + i * 64f,
                viewWidth - 4f, 57f);
            DrawPhoneInsetPanel(row, new Color(.038f, .030f, .050f),
                false, false);
            DrawReleaseCommentAvatar(
                new Rect(row.x + 9f, row.y + 9f, 39f, 39f),
                author, accentColor);
            GUI.color = accentColor;
            GUI.Label(new Rect(row.x + 57f, row.y + 5f, 66f, 17f),
                SoundreinPersonaLabel(persona), phoneNavStyle);
            GUI.Label(new Rect(row.x + 121f, row.y + 5f,
                row.width - 130f, 17f), author, phoneNavStyle);
            GUI.color = Color.white;
            var wallTextStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(row.x + 57f, row.y + 25f,
                row.width - 68f, 26f), comment, wallTextStyle);
        }

        var support = SoundreinSupportPercent();
        var summary = new Rect(0f, summaryY, viewWidth - 4f, 49f);
        DrawPhoneInsetPanel(summary, new Color(.043f, .033f, .058f),
            false, false);
        GUI.color = beatIce;
        GUI.Label(new Rect(summary.x + 9f, summary.y + 7f,
            92f, 17f), $"SUPPORT {support}%", phoneNavStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(summary.x + 108f, summary.y + 7f,
            76f, 17f), $"HATE {100 - support}%", phoneNavStyle);
        GUI.color = acid;
        GUI.Label(new Rect(summary.x + 190f, summary.y + 7f,
                summary.width - 198f, 17f),
            SettingsText($"讨论 {ForumDiscussionVolume()}",
                $"DISCUSSIONS {ForumDiscussionVolume()}"), phoneNavStyle);
        DrawStudioCompactGoalBar(new Rect(summary.x + 10f,
            summary.y + 31f, summary.width - 20f, 4f), support / 100f, beatIce);
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, contentHeight);
        GUI.color = Color.white;
    }

    private static CommentPersona DefaultSoundreinPersona(int index)
    {
        switch (index % 4)
        {
            case 0: return CommentPersona.Fan;
            case 1: return CommentPersona.Hater;
            case 2: return CommentPersona.RapHead;
            default: return CommentPersona.Casual;
        }
    }

    private static string DefaultSoundreinAuthor(int index)
    {
        var ids = new[]
        {
            "@basementangel", "@mutedagain", "@pocketwatcher", "@barcounter_16"
        };
        return ids[index % ids.Length];
    }

    private string DefaultSoundreinComment(int index)
    {
        var comments = new[]
        {
            SettingsText("我在第一首歌之前就在了。",
                "I WAS HERE BEFORE THE FIRST SONG."),
            SettingsText("三个粉丝，其中一个大概是老板。",
                "THREE FANS. ONE IS PROBABLY THE BOSS."),
            SettingsText("还没发歌，这套神秘宣发居然有效。",
                "NO TRACKS YET. THE MYSTERIOUS ROLLOUT IS WORKING."),
            SettingsText("没上榜，但已经有点被高估了。",
                "UNRANKED BUT SOMEHOW ALREADY OVERRATED.")
        };
        return comments[index % comments.Length];
    }

    private string SoundreinPersonaLabel(CommentPersona persona)
    {
        switch (persona)
        {
            case CommentPersona.Fan: return SettingsText("粉丝", "FAN");
            case CommentPersona.Hater: return SettingsText("黑粉", "HATER");
            case CommentPersona.Casual: return SettingsText("路人", "CASUAL");
            default: return SettingsText("专业", "PRO");
        }
    }

    private int SoundreinSupportPercent()
    {
        if (CompletedReleaseCount() == 0) return 50;
        var fanLift = Mathf.Clamp(Mathf.RoundToInt(Mathf.Log10(
            Mathf.Max(1f, fans)) * 5f), 0, 12);
        return Mathf.Clamp(Mathf.RoundToInt(20f + rating * .63f) + fanLift,
            8, 92);
    }

    private void DrawPhoneTop50(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var rankText = undergroundChartRank > 0
            ? $"#{undergroundChartRank:00}"
            : "UNRANKED";
        var playerCard = new Rect(contentX, phone.y + 94f, contentWidth, 72f);
        var playerHovered = playerCard.Contains(Event.current.mousePosition);
        var playerDrawn = DrawPhoneInsetPanel(playerCard,
            undergroundChartRank > 0
                ? new Color(.068f, .060f, .022f)
                : new Color(.052f, .040f, .070f), playerHovered, false);
        DrawPlayerVoiceAvatar(new Rect(playerDrawn.x + 9f,
            playerDrawn.y + 9f, 54f, 54f));
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 75f, playerDrawn.y + 8f,
            150f, 22f), "@" + DisplayPlayerId(), phoneContactNameStyle);
        GUI.color = undergroundChartRank > 0 ? acid : beatLavender;
        GUI.Label(new Rect(playerDrawn.xMax - 98f, playerDrawn.y + 8f,
            84f, 20f), rankText, phoneNavStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 75f, playerDrawn.y + 32f,
                playerDrawn.width - 89f, 25f),
            undergroundChartRank > 0
                ? SettingsText($"UNDERGO · 榜单热度 {undergroundChartScore:000}",
                    $"UNDERGO · CHART HEAT {undergroundChartScore:000}")
                : SettingsText("发行更高评分的歌曲，进入地下 TOP 50",
                    "RELEASE STRONGER TRACKS TO ENTER THE TOP 50"), smallStyle);
        if (playerHovered) UseHandCursor(playerCard);
        if (UiButton(playerCard, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 7;
            phoneScroll = Vector2.zero;
            return;
        }

        GUI.Label(new Rect(contentX, phone.y + 177f, contentWidth, 22f),
            SettingsText("实时榜单 // 每次发行后更新",
                "LIVE CHART // UPDATES AFTER EVERY RELEASE"), phoneNavStyle);
        var scrollArea = new Rect(contentX, phone.y + 203f, contentWidth, 370f);
        var viewWidth = contentWidth - 18f;
        const float rowStep = 43f;
        var viewHeight = 50f * rowStep + 8f;
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        for (var rank = 1; rank <= 50; rank++)
        {
            var isPlayer = undergroundChartRank == rank;
            var row = new Rect(0f, (rank - 1) * rowStep,
                viewWidth - 4f, rowStep - 4f);
            var drawn = DrawPhoneInsetPanel(row,
                isPlayer ? new Color(.090f, .078f, .020f) :
                    new Color(.040f, .032f, .052f), false, false);
            if (isPlayer)
            {
                GUI.color = acid;
                GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
                    drawn.height - 6f), whiteTexture);
            }
            GUI.color = isPlayer ? acid : new Color(.55f, .49f, .66f);
            GUI.Label(new Rect(drawn.x + 10f, drawn.y + 8f, 42f, 22f),
                $"#{rank:00}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(drawn.x + 54f, drawn.y + 6f,
                    drawn.width - 126f, 24f),
                isPlayer ? $"{DisplayPlayerId()} // UNDERGO" : ChartRapperName(rank),
                phoneContactNameStyle);
            var heat = isPlayer ? undergroundChartScore : Mathf.Clamp(101 - rank +
                ((rank * 17) % 9) - 4, 38, 100);
            GUI.color = isPlayer ? acid : beatIce;
            GUI.Label(new Rect(drawn.xMax - 66f, drawn.y + 8f, 52f, 20f),
                heat.ToString("000"), phoneNavStyle);
            if (isPlayer)
            {
                if (row.Contains(Event.current.mousePosition)) UseHandCursor(row);
                if (UiButton(row, GUIContent.none, GUIStyle.none))
                {
                    EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll,
                        viewHeight);
                    phoneAppPage = 7;
                    phoneScroll = Vector2.zero;
                    return;
                }
            }
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);
        GUI.color = Color.white;
    }

    private static string ChartRapperName(int rank)
    {
        var prefixes = new[]
        {
            "LIL", "BABY", "YUNG", "BIG", "SAINT", "DJ", "KID", "MC", "NO", "REAL"
        };
        var names = new[]
        {
            "STATIC", "MOTEL", "ASH", "NEON", "RECEIPT",
            "COBALT", "PIGEON", "MERCY", "DIALTONE", "VHS",
            "PARKING", "RUST", "JUICE", "BASEMENT", "TAXI"
        };
        return $"{prefixes[(rank * 7) % prefixes.Length]} " +
               names[(rank * 11 + rank / 3) % names.Length];
    }

    private void DrawPhoneDock(Rect phone)
    {
        var x = phone.x + 24;
        var y = phone.yMax - 86f;
        var width = phone.width - 48;
        GUI.color = new Color(.025f, .018f, .033f);
        GUI.DrawTexture(new Rect(x - 4f, y - 4f, width + 8f, 48f), whiteTexture);
        GUI.color = new Color(.18f, .10f, .23f);
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        var tabWidth = width / 4f;
        DrawPhoneDockTab(new Rect(x, y, tabWidth - 2f, 40), "HOME", 0);
        DrawPhoneDockTab(new Rect(x + tabWidth, y, tabWidth - 2f, 40), "CONTACTS", 1);
        DrawPhoneDockTab(new Rect(x + tabWidth * 2f, y, tabWidth - 2f, 40), "ODD//ONE", 8);
        DrawPhoneDockTab(new Rect(x + tabWidth * 3f, y, tabWidth, 40), "SOUNDREIN", 3);
    }

    private void DrawPhoneDockTab(Rect rect, string label, int page)
    {
        var selected = phoneAppPage == page ||
                       (page == 1 && (phoneAppPage == 2 || phoneAppPage == 4)) ||
                       (page == 3 && (phoneAppPage == 6 || phoneAppPage == 7));
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.047f, .036f, .060f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.35f, .21f, .43f);
        GUI.DrawTexture(new Rect(drawn.center.x - 3f, drawn.y + 7f, 6f, 6f), whiteTexture);
        if (selected)
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.62f, .59f, .68f);
        var dockLabelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 4f, drawn.y + 14f,
            drawn.width - 8f, 23f), label, dockLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
        {
            if (page == 8 && OddOneSeriesComplete)
            {
                ShowOddOneSeriesCompleteStatus();
                return;
            }
            phoneAppPage = page;
            if (page == 1)
            {
                contactsUnread = false;
                selectedPublisher = -1;
            }
            phoneScroll = Vector2.zero;
        }
    }

    private void DrawProducerContactChat(Rect phone)
    {
        UpdateProducerFeatDialogueReveal();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.027f, .022f, .038f),
            false, false);

        var back = new Rect(identityPanel.x + 8f,
            identityPanel.y + 11f, 48f, 52f);
        if (DrawPhoneActionButton(back, "<"))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatar = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        DrawContactAvatar(avatar, ProducerContactIndex, true);
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var roleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(avatar.xMax + 12f, identityPanel.y + 13f,
            identityPanel.xMax - avatar.xMax - 24f, 27f),
            PublisherName(ProducerContactIndex), nameStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(avatar.xMax + 12f, identityPanel.y + 42f,
                identityPanel.xMax - avatar.xMax - 24f, 19f),
            SettingsText("本地制作人 · 03:17 在线",
                "LOCAL PRODUCER · ONLINE 03:17"), roleStyle);
        GUI.color = Color.white;

        DrawProducerFeatConversation(phone, contentX, contentWidth);
    }

    private void DrawProducerFeatConversation(Rect phone, float contentX,
        float contentWidth)
    {
        var lines = BuildProducerFeatConversation();
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[lines.Count];
        var viewHeight = 4f;
        for (var index = 0; index < lines.Count; index++)
        {
            var textHeight = style.CalcHeight(
                new GUIContent(lines[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var bubbleX = line.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!line.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    ProducerContactIndex, true);
            GUI.color = line.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = line.mine ? beatRose : beatLavender;
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(line.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                line.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        var sequencePending = ProducerFeatDialogueSequencePending();
        if (sequencePending)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), PublisherName(ProducerContactIndex));
            return;
        }

        if (producerFeatOpeningRevealCount >= 2 &&
            producerFeatDialogueStep < 2)
        {
            var options = ProducerFeatReplyOptions(producerFeatDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                var labelled = new DjMikeReplyOption
                {
                    tone = options[option].tone,
                    text = options[option].text
                };
                if (!DrawDjMikeReplyButton(rect, labelled, option))
                    continue;
                SelectProducerFeatReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (producerFeatDialogueStep < 2)
            return;
        if (careerEventPending && !careerEventResolved)
            DrawProducerFeatMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f));
        else if (producerFeatStoryComplete)
            DrawProducerFeatResultCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 152f));
        else
        {
            GUI.color = producerContactAccepted ? acid : beatLavender;
            GUI.Label(new Rect(contentX, phone.y + 521f, contentWidth, 54f),
                producerCollabActive
                    ? SettingsText("FEAT 进行中 // 指定 BEAT",
                        "FEAT ACTIVE // ASSIGNED BEAT")
                    : SettingsText("FEAT 消息已处理", "FEAT MESSAGE COMPLETE"),
                phoneNavStyle);
            GUI.color = Color.white;
            if (producerCollabActive &&
                DrawPhoneActionButton(new Rect(contentX, phone.y + 573f,
                        contentWidth, 38f),
                    SettingsText("继续制作 FEAT >", "CONTINUE FEAT >"), true))
                ResumeProducerFeatVerse();
        }
    }

    private List<DjMikeChatLine> BuildProducerFeatConversation()
    {
        var result = new List<DjMikeChatLine>();
        var opening = new List<DjMikeChatLine>();
        AddDjMikeLine(opening, false, "我听了你最近那首。",
            "HEARD YOUR LATEST TRACK.");
        AddDjMikeLine(opening, false, "词还行，嘴也终于跟上 Beat 了。",
            "BARS ARE SOLID. YOU FINALLY CAUGHT UP WITH THE BEAT.");
        AddRevealedDjMikeLines(result, opening,
            producerFeatOpeningRevealCount);
        if (producerFeatDialogueStep <= 0) return result;

        AddProducerFeatChoice(result, 0);
        var first = ProducerFeatResponseLines(0,
            producerFeatDialogueChoices[0]);
        AddRevealedDjMikeLines(result, first,
            producerFeatDialogueStep == 1
                ? producerFeatResponseRevealCount : first.Count);
        if (producerFeatDialogueStep <= 1) return result;

        AddProducerFeatChoice(result, 1);
        var second = ProducerFeatResponseLines(1,
            producerFeatDialogueChoices[1]);
        AddRevealedDjMikeLines(result, second,
            producerFeatResponseRevealCount);
        if (producerFeatStoryComplete)
        {
            AddDjMikeLine(result, true, "成品发你了。", "MASTER SENT.");
            result.Add(new DjMikeChatLine
            {
                mine = false,
                text = ProducerFeatFollowUpText()
            });
        }
        return result;
    }

    private void AddProducerFeatChoice(List<DjMikeChatLine> target, int step)
    {
        var choice = producerFeatDialogueChoices[step];
        if (choice < 0) return;
        target.Add(new DjMikeChatLine
        {
            mine = true,
            text = ProducerFeatReplyOptions(step)[choice].text
        });
    }

    private DjMikeReplyOption[] ProducerFeatReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "你夸人一直这么费劲？",
                    "COMPLIMENTS ALWAYS THIS PAINFUL FOR YOU?"),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "所以你来找我了。", "AND YET, HERE YOU ARE."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "Beat 跑慢了。", "BEAT SLOWED DOWN.")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "发来。", "SEND IT."),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "他不行，所以想到我？",
                "HE COULDN'T DO IT, SO YOU CALLED ME?"),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "有工资吗？", "THIS COME WITH BENEFITS?")
        };
    }

    private List<DjMikeChatLine> ProducerFeatResponseLines(int step,
        int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false, "我还没开始夸。",
                    "I HAVEN'T COMPLIMENTED YOU YET.");
                AddDjMikeLine(lines, true, "那你继续憋着。",
                    "KEEP HOLDING IT IN.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false, "别急着得意。",
                    "DON'T GET EXCITED.");
                AddDjMikeLine(lines, true, "晚了。", "TOO LATE.");
            }
            else
            {
                AddDjMikeLine(lines, false, "……你一直这样？",
                    "...YOU ALWAYS LIKE THIS?");
                AddDjMikeLine(lines, true, "状态好的时候更严重。",
                    "WORSE ON A GOOD DAY.");
            }
            AddDjMikeLine(lines, false, "不过你那首还是太规矩了。",
                "BUT THAT TRACK WAS STILL TOO CONVENTIONAL.");
            AddDjMikeLine(lines, true, "这也算问题？",
                "THAT'S A PROBLEM?");
            AddDjMikeLine(lines, false,
                "歌里又没规定只能放 Beat 和人声。",
                "NO RULE SAYS A SONG CAN ONLY HAVE A BEAT AND VOCALS.");
            AddDjMikeLine(lines, false,
                "枪声、狗叫、警笛。\n甚至楼上掉了把椅子。",
                "GUNSHOTS, DOG BARKS, SIRENS.\nEVEN A CHAIR DROPPING UPSTAIRS.");
            AddDjMikeLine(lines, false, "放对地方，都能算音乐。",
                "PUT IT IN THE RIGHT PLACE AND IT ALL COUNTS AS MUSIC.");
            AddDjMikeLine(lines, true, "楼上的人同意吗？",
                "DID THE GUY UPSTAIRS AGREE?");
            AddDjMikeLine(lines, false, "他没参与制作。",
                "HE WASN'T INVOLVED IN THE PRODUCTION.");
            AddDjMikeLine(lines, false,
                "我这有个以前用的音效器。\n你拿去。",
                "I'VE GOT AN OLD SFX SAMPLER.\nYOU CAN HAVE IT.");
            AddDjMikeLine(lines, false,
                "正好我手里还有个 Beat。\n本来给另一个 Rapper 留的。",
                "I'VE ALSO GOT A BEAT SITTING AROUND.\nMADE IT FOR ANOTHER RAPPER.");
            AddDjMikeLine(lines, false, "他没接住。",
                "HE COULDN'T HANDLE IT.");
            AddDjMikeLine(lines, false,
                "Beat 叫 Basement Chrome。\n你要不要试试？",
                "THE BEAT IS CALLED BASEMENT CHROME.\nWANNA TAKE A SHOT?");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "就喜欢这种不问难度的。",
                "I LIKE PEOPLE WHO DON'T ASK HOW HARD IT IS.");
            AddDjMikeLine(lines, true, "我也没问能不能反悔。",
                "DIDN'T SAY I COULDN'T BACK OUT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false,
                "不。\n\n他不行。\n我觉得你可能行。",
                "NAH.\n\nHE COULDN'T DO IT.\nI THINK YOU MIGHT.");
            AddDjMikeLine(lines, true, "“可能”可以删掉。",
                "DROP THE ‘MIGHT.’");
        }
        else
        {
            AddDjMikeLine(lines, false, "没做好，没有。",
                "NOT IF YOU MESS IT UP.");
            AddDjMikeLine(lines, true, "那看来是真正的艺术。",
                "REAL ART, THEN.");
        }
        AddDjMikeLine(lines, false, "Beat 放进你的素材库了。",
            "THE BEAT IS IN YOUR LIBRARY.");
        AddDjMikeLine(lines, false, "音效器也给你了。",
            "THE SFX SAMPLER IS YOURS TOO.");
        AddDjMikeLine(lines, false,
            "它自己不会变出声音。\n想往里面塞什么，你自己去买。",
            "IT WON'T INVENT SOUNDS BY ITSELF.\nBUY WHATEVER YOU WANT TO LOAD INTO IT.");
        AddDjMikeLine(lines, false, "枪声、猫叫、爆炸声，随你。",
            "GUNSHOTS, CAT MEOWS, EXPLOSIONS. YOUR CALL.");
        AddDjMikeLine(lines, false,
            "买回来以后装进去，混音的时候就能决定它在哪一秒响。",
            "LOAD IT AFTER YOU BUY IT, THEN CHOOSE THE EXACT SECOND IT HITS IN THE MIX.");
        AddDjMikeLine(lines, false, "还有——", "ONE MORE THING—");
        AddDjMikeLine(lines, false,
            "别因为刚拿到新玩具，就每四秒开一枪。",
            "DON'T FIRE A GUN EVERY FOUR SECONDS JUST BECAUSE YOU GOT A NEW TOY.");
        AddDjMikeLine(lines, true, "三秒呢？", "WHAT ABOUT THREE?");
        AddDjMikeLine(lines, false, "我开始后悔了。",
            "I'M STARTING TO REGRET THIS.");
        AddDjMikeLine(lines, false,
            "交来的歌必须用 Basement Chrome。",
            "THE SONG YOU SEND BACK MUST USE BASEMENT CHROME.");
        AddDjMikeLine(lines, false,
            "歌词、录音、音效都随你。把做好的版本发回来。",
            "LYRICS, RECORDING, AND SFX ARE UP TO YOU. SEND BACK THE MASTER.");
        return lines;
    }

    private void SelectProducerFeatReply(int option,
        ProtagonistReplyTone tone)
    {
        if (producerFeatDialogueStep < 0 ||
            producerFeatDialogueStep >= 2) return;
        PlayDialogueChoiceConfirm();
        producerFeatDialogueChoices[producerFeatDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        producerFeatDialogueStep++;
        producerFeatResponseRevealCount = 0;
        producerFeatNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("@808档案室正在输入……",
            "@808ARCHIVE IS TYPING...");
    }

    private void UpdateProducerFeatDialogueReveal()
    {
        if (!ProducerFeatDialogueSequencePending() ||
            Time.unscaledTime < producerFeatNextRevealAt)
            return;
        if (producerFeatOpeningRevealCount < 2)
            producerFeatOpeningRevealCount++;
        else
            producerFeatResponseRevealCount++;
        var firstResponsePause = producerFeatDialogueStep == 1 &&
            producerFeatResponseRevealCount == 4;
        producerFeatNextRevealAt = Time.unscaledTime +
            (firstResponsePause ? .92f : .72f);
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .93f + producerFeatResponseRevealCount * .02f, .30f);
        if (ProducerFeatDialogueSequencePending()) return;
        var unlockedSamplerNow = producerFeatDialogueStep >= 2 &&
                                 !sfxSamplerUnlocked;
        if (unlockedSamplerNow)
        {
            sfxSamplerUnlocked = true;
            SaveCareerProgress();
        }
        status = producerFeatDialogueStep >= 2
            ? unlockedSamplerNow
                ? SettingsText(
                    "新设备已解锁 // 音效器已放到桌面 · 音效商店现已开放",
                    "NEW DEVICE UNLOCKED // SFX SAMPLER ON DESK · SFX STORE OPEN")
                : SettingsText("NEW COLLAB // FEAT // BASEMENT CHROME",
                    "NEW COLLAB // FEAT // BASEMENT CHROME")
            : SettingsText("@808档案室等你回答。",
                "@808ARCHIVE IS WAITING.");
    }

    private bool ProducerFeatDialogueSequencePending()
    {
        if (producerFeatOpeningRevealCount < 2) return true;
        if (producerFeatDialogueStep <= 0) return false;
        var response = ProducerFeatResponseLines(
            producerFeatDialogueStep - 1,
            producerFeatDialogueChoices[producerFeatDialogueStep - 1]);
        return producerFeatResponseRevealCount < response.Count;
    }

    private void DrawProducerFeatMissionCard(Rect card)
    {
        var drawn = DrawPhoneInsetPanel(card,
            new Color(.050f, .036f, .066f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f, 3f,
            drawn.height - 8f), whiteTexture);
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 7f,
                drawn.width - 30f, 18f),
            "▤  " + ProducerFeatBeatDisplayName,
            new GUIStyle(phoneNavStyle) { fontSize = 10 });
        GUI.color = beatIce;
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 27f,
                drawn.width - 30f, 20f),
            SettingsText("新合作 // FEAT · " + ProducerFeatBeatChineseName,
                "NEW COLLAB // FEAT · BASEMENT CHROME"),
            phoneNavStyle);
        GUI.color = new Color(.82f, .79f, .87f);
        var missionCopyStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 49f,
                drawn.width - 30f, 31f),
            SettingsText(
                "成品包含 Basement Chrome 即可\n无需歌词或录音 · ¥120 / 粉丝 +12",
                "INCLUDE BASEMENT CHROME IN THE MASTER\nNO LYRICS OR RECORDING · ¥120 / FANS +12"),
            missionCopyStyle);
        GUI.color = Color.white;
        if (DrawPhoneActionButton(new Rect(drawn.x + 14f,
                drawn.yMax - 41f, drawn.width - 28f, 34f),
                SettingsText("开始任务 >", "START FEAT >"), true))
        {
            ResolveCareerEvent(true);
            StartProducerFeatVerse();
        }
    }

    private void StartProducerFeatVerse()
    {
        PlayDialogueChoiceConfirm();
        sfxSamplerUnlocked = true;
        ResetSfxSamplerStudioDevicePosition();
        careerEventPending = false;
        careerEventResolved = false;
        producerContactUnread = false;
        phoneOpen = false;
        selectedPublisher = -1;
        freeSessionMode = false;
        tutorialRunActive = false;
        studioTaskAccepted = true;
        chapterOneFlowDirectEntry = false;
        briefIndex = 3;
        EnsureFirstChapterMusicLibrary();
        ResetLyricBuilderSession();
        firstChapterLyricModeSelection = 0;
        lyrics = "";
        stage = Stage.Brief;
        NotifyProducerFeatBeatAdded();
        SaveCareerProgress();
    }

    private void ResumeProducerFeatVerse()
    {
        PlayDialogueChoiceConfirm();
        ResetSfxSamplerStudioDevicePosition();
        phoneOpen = false;
        selectedPublisher = -1;
        freeSessionMode = false;
        studioTaskAccepted = true;
        chapterOneFlowDirectEntry = false;
        stage = Stage.Brief;
        EnsureFirstChapterMusicLibrary();
        status = SettingsText(
            "FEAT 任务已恢复 · 在 Mixer 使用任务 Beat，支持二次混音",
            "FEAT RESUMED · USE THE TASK BEAT IN THE MIXER; NESTED MIXES COUNT");
    }

    private void DrawProducerChatBubble(Rect bubble, string text, bool mine)
    {
        if (!mine)
            DrawContactAvatar(new Rect(bubble.x - 42f, bubble.y + 4f,
                34f, 34f), ProducerContactIndex, true);
        GUI.color = mine
            ? new Color(.14f, .070f, .19f)
            : new Color(.050f, .040f, .070f);
        GUI.DrawTexture(bubble, whiteTexture);
        GUI.color = mine ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(mine ? bubble.xMax - 3f : bubble.x,
            bubble.y, 3f, bubble.height), whiteTexture);
        GUI.DrawTexture(new Rect(bubble.x, bubble.y,
            bubble.width, 1f), whiteTexture);
        var bubbleStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(bubble.x + 11f, bubble.y + 5f,
            bubble.width - 22f, bubble.height - 10f), text, bubbleStyle);
    }

    private void FinishProducerContactEvent()
    {
        careerEventPending = false;
        careerEventResolved = false;
        producerContactUnread = false;
        selectedPublisher = -1;
        phoneAppPage = 1;
        phoneScroll = Vector2.zero;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        status = SettingsText("合作消息已处理 · 新委托已进入联系人",
            "COLLAB MESSAGE HANDLED · NEW JOB AVAILABLE IN CONTACTS");
    }

    private void DrawCareerEventPhone(Rect phone)
    {
        var eventTitles = new[]
        {
            Loc("career.event.freestyle.title"),
            Loc("career.event.diss.title"),
            Loc("career.event.audition.title"),
            Loc("career.event.producer.title")
        };
        var eventSenders = new[]
        {
            Loc("career.event.freestyle.sender"),
            Loc("career.event.diss.sender"),
            Loc("career.event.audition.sender"),
            Loc("career.event.producer.sender")
        };
        var eventBodies = new[]
        {
            Loc("career.event.freestyle.body"),
            Loc("career.event.diss.body"),
            Loc("career.event.audition.body"),
            Loc("career.event.producer.body")
        };
        var eventRewards = new[]
        {
            Loc("career.event.freestyle.reward"),
            Loc("career.event.diss.reward"),
            Loc("career.event.audition.reward"),
            Loc("career.event.producer.reward")
        };

        var index = Mathf.Clamp(careerEventIndex, 0, eventTitles.Length - 1);
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            eventSenders[index] + "　● " + Loc("career.event.time"), smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 134, contentWidth, 44), eventTitles[index], subtitleStyle);

        if (careerEventResolved)
        {
            GUI.color = new Color(.16f, .10f, .24f);
            GUI.DrawTexture(new Rect(contentX, phone.y + 194, contentWidth, 230), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(contentX + 20, phone.y + 214, contentWidth - 40, 188),
                careerEventResult, bodyStyle);
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 450, contentWidth, 52),
                    Loc("career.event.report.close"), true))
            {
                careerEventPending = false;
                careerEventResolved = false;
                phoneOpen = false;
                taskUnread = true;
                contactsUnread = true;
                status = Loc("career.event.report.closed");
            }
            return;
        }

        var freestyleInvite = index == 0;
        var eventBodyStyle = freestyleInvite
            ? new GUIStyle(bodyStyle)
            {
                fontSize = 17,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(8, 8, 4, 4)
            }
            : bodyStyle;
        var bodyHeight = freestyleInvite
            ? Mathf.Ceil(eventBodyStyle.CalcHeight(
                new GUIContent(eventBodies[index]), contentWidth))
            : 94f;
        if (freestyleInvite)
        {
            const float maxInviteBodyHeight = 244f;
            while (bodyHeight > maxInviteBodyHeight &&
                   eventBodyStyle.fontSize > 13)
            {
                eventBodyStyle.fontSize--;
                bodyHeight = Mathf.Ceil(eventBodyStyle.CalcHeight(
                    new GUIContent(eventBodies[index]), contentWidth));
            }
            bodyHeight = Mathf.Min(bodyHeight, maxInviteBodyHeight);
        }
        var rewardY = freestyleInvite
            ? phone.y + 190f + bodyHeight + 12f
            : phone.y + 300f;
        var actionY = freestyleInvite
            ? phone.y + 190f + bodyHeight + 16f
            : phone.y + 430f;
        GUI.Label(new Rect(contentX, phone.y + 190, contentWidth, bodyHeight),
            eventBodies[index], eventBodyStyle);
        if (!freestyleInvite)
        {
            GUI.color = new Color(.16f, .10f, .24f);
            GUI.DrawTexture(new Rect(contentX, rewardY, contentWidth,
                index == 1 ? 112 : 76), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(contentX + 18, rewardY + 12f,
                    contentWidth - 36, index == 1 ? 88 : 52),
                index == 1 ? Loc("career.event.diss.rules") : eventRewards[index],
                smallStyle);
        }
        if (freestyleInvite)
        {
            if (DrawPhoneActionButton(new Rect(contentX, actionY,
                    contentWidth, 52f),
                    Loc("career.event.freestyle.accept"), true))
                ResolveCareerEvent(true);
        }
        else
        {
            var actionWidth = (contentWidth - 14f) * .5f;
            if (DrawPhoneActionButton(new Rect(contentX, actionY,
                    actionWidth, 52f), Loc("career.event.decline")))
                ResolveCareerEvent(false);
            if (DrawPhoneActionButton(new Rect(
                    contentX + actionWidth + 14f, actionY,
                    actionWidth, 52f), Loc("career.event.accept"), true))
                ResolveCareerEvent(true);
        }
        if (!freestyleInvite)
            GUI.Label(new Rect(contentX, phone.y + 496, contentWidth, 34),
                Loc("career.event.footer"), smallStyle);
    }

    private void ResolveCareerEvent(bool accepted)
    {
        // The freestyle invite is a required story beat, not an optional job.
        // Keep the resolver defensive so legacy callers cannot skip it even
        // if they pass the old declined value.
        if (careerEventIndex == 0)
        {
            StartFreestyleInvite();
            return;
        }
        if (accepted && careerEventIndex == 1)
        {
            OpenDissProgramDossier();
            return;
        }
        careerEventResolved = true;
        if (!accepted)
        {
            if (careerEventIndex == ProducerInviteEventIndex)
                producerContactAccepted = false;
            careerEventResult = careerEventIndex == 1
                ? Loc("career.event.diss.declined_result")
                : careerEventIndex == ProducerInviteEventIndex
                    ? Loc("career.event.producer.declined_result")
                    : careerEventIndex == 0
                        ? Loc("career.event.freestyle.declined_result")
                        : Loc("career.event.audition.declined_result");
            if (careerEventIndex == 1) fans = Mathf.Max(0, fans - 2);
            status = Loc("career.event.status.declined");
            return;
        }

        if (careerEventIndex == ProducerInviteEventIndex)
        {
            producerContactAccepted = true;
            producerCollabActive = true;
            sfxSamplerUnlocked = true;
            ResetSfxSamplerStudioDevicePosition();
            producerCollabReleased = false;
            producerCollabSucceeded = false;
            EnsureFirstChapterMusicLibrary();
            careerEventResult = Loc("career.event.producer.accepted_result");
            NotifyProducerFeatBeatAdded();
            return;
        }

        if (careerEventIndex == 0)
        {
            cash += 80;
            fans += 7;
            labelHealth = Mathf.Clamp(labelHealth + 3, 0, 100);
            careerEventResult = Loc("career.event.freestyle.legacy_result");
        }
        else if (careerEventIndex == 1)
        {
            var won = rating >= 76;
            fans += won ? 16 : 6;
            labelHealth = Mathf.Clamp(labelHealth + (won ? 5 : -2), 0, 100);
            careerEventResult = won
                ? Loc("career.event.diss.won_result")
                : Loc("career.event.diss.lost_result");
        }
        else
        {
            cash += 260;
            fans += 24;
            labelHealth = Mathf.Clamp(labelHealth + 8, 0, 100);
            careerEventResult = Loc("career.event.audition.completed_result");
        }
        status = Loc("career.event.status.completed");
    }

    private void SelectDissOpponentProfile()
    {
        var profileCount = DissOpponentNames.Length;
        // The first story Diss establishes the rival who later throws the
        // wrapped threat rock. Keep that identity authored and deterministic;
        // later matches return to the normal rotating opponent pool.
        var selected = !dissStoryComplete
            ? FirstStoryDissOpponentProfileIndex
            : UnityEngine.Random.Range(0, profileCount);
        if (dissStoryComplete && profileCount > 1 &&
            selected == dissLastOpponentProfileIndex)
            selected = (selected + UnityEngine.Random.Range(1, profileCount)) %
                       profileCount;
        dissOpponentProfileIndex = selected;
        dissLastOpponentProfileIndex = selected;
        dissOpponentProfilePrepared = true;
        if (dissOpponentFrameVariants != null &&
            selected < dissOpponentFrameVariants.Length &&
            dissOpponentFrameVariants[selected] != null)
            dissOpponentFramesTexture = dissOpponentFrameVariants[selected];
        RefreshDissWeaknessDisplayData();
    }

    private void RefreshDissWeaknessDisplayData()
    {
        // Repair legacy/in-progress saves that randomized the dossier before
        // this story opponent became fixed. ODD ONE and the normal invitation
        // share the same first rival, portrait and weakness set.
        if (!dissStoryComplete)
        {
            dissOpponentProfileIndex = FirstStoryDissOpponentProfileIndex;
            dissLastOpponentProfileIndex = FirstStoryDissOpponentProfileIndex;
            dissOpponentProfilePrepared = true;
            oddOneOpponentProfileIndex = FirstStoryDissOpponentProfileIndex;
            if (dissOpponentFrameVariants != null &&
                FirstStoryDissOpponentProfileIndex <
                dissOpponentFrameVariants.Length &&
                dissOpponentFrameVariants[
                    FirstStoryDissOpponentProfileIndex] != null)
                dissOpponentFramesTexture = dissOpponentFrameVariants[
                    FirstStoryDissOpponentProfileIndex];
        }

        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var count = profile.weaknesses.Length;
        if (dissWeakPointChipLabels == null ||
            dissWeakPointChipLabels.Length != count)
            dissWeakPointChipLabels = new string[count];
        if (dissWeakPointLabels == null || dissWeakPointLabels.Length != count)
            dissWeakPointLabels = new string[count];
        for (var index = 0; index < count; index++)
        {
            var weakness = profile.weaknesses[index];
            dissWeakPointChipLabels[index] = UsesEnglishContent()
                ? weakness.shortNameEN : weakness.shortNameCN;
            dissWeakPointLabels[index] = UsesEnglishContent()
                ? weakness.dirtEN : weakness.dirtCN;
        }
    }

    private string BuildDissWeaknessNameList()
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var names = new string[profile.weaknesses.Length];
        for (var index = 0; index < names.Length; index++)
            names[index] = UsesEnglishContent()
                ? profile.weaknesses[index].shortNameEN
                : profile.weaknesses[index].shortNameCN;
        return string.Join(" / ", names);
    }

    private string BuildDissDossier()
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var dossier = new StringBuilder(UsesEnglishContent()
            ? "SHOW DOSSIER: " : "节目组档案：");
        dossier.Append(profile.name);
        for (var index = 0; index < profile.weaknesses.Length; index++)
        {
            var weakness = profile.weaknesses[index];
            dossier.Append("\n· ").Append(UsesEnglishContent()
                ? weakness.dirtEN : weakness.dirtCN);
        }
        return dossier.ToString();
    }

    private string SuggestedDissLyrics()
    {
        if (UsesEnglishContent())
        {
            if (dissOpponentProfileIndex == 1)
                return "You call it freestyle, reading every cue\n" +
                       "Every signature flow was somebody else's too\n" +
                       "You mock the charts then pay to push the view\n" +
                       "Your talent, style, and fame all came pre-used";
            if (dissOpponentProfileIndex == 2)
                return "That mask ain't mystery, you're scared to come out\n" +
                       "Tough on camera, silent when the stream cuts out\n" +
                       "Call yourself Ghost while the map gives your route\n" +
                       "Even your delivery guy can track you down";
            return "You call it limited, it looks wholesale\n" +
                   "Claim the whole block, but nobody knows the tale\n" +
                   "You hate every sponsor till they send the mail\n" +
                   "Rusty, every proof that you're real is fake";
        }
        if (dissOpponentProfileIndex == 1)
            return "你说即兴却跟着提词器念\n" +
                   "招牌 Flow 都从别人嘴里借\n" +
                   "嘴上骂热榜转头买了推广\n" +
                   "能力原创和人气全都掺了水";
        if (dissOpponentProfileIndex == 2)
            return "戴着面罩不是神秘只是不敢露脸\n" +
                   "镜头前装狠关了直播就不敢开口\n" +
                   "你叫 Ghost 地图上倒是看得清楚\n" +
                   "外卖小哥都能找到你家门口";
        return "你说限量但它看着像批发\n" +
               "天天喊街头可街头根本不认识你\n" +
               "嘴上不接广告转头直播卖货\n" +
               "你证明自己 REAL 的东西全是假的";
    }

    private void OpenDissProgramDossier()
    {
        careerEventResolved = false;
        dissProgramDossierPending = true;
        if (OddOneDissUnlocked)
        {
            if (PrepareOddOneOpponent())
                SaveCareerProgress();
        }
        else if (!dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        else
            RefreshDissWeaknessDisplayData();
        phoneOpen = true;
        phoneAppPage = 4;
        selectedPublisher = DissContactIndex;
        phoneScroll = Vector2.zero;
        status = SettingsText(
            $"已匹配 {DissOpponent} · 查看对手档案后确认进入",
            $"MATCHED WITH {DissOpponent} · REVIEW THE DOSSIER BEFORE ENTERING");
    }

    private void StartDissProgram()
    {
        dissProgramDossierPending = false;
        careerEventPending = false;
        careerEventResolved = false;
        phoneOpen = false;
        specialDissActive = true;
        // Keep the opponent and intel the player just reviewed on the dossier
        // screen. Only create a match for legacy callers that skipped it.
        if (!dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        else
            RefreshDissWeaknessDisplayData();
        stage = Stage.Lyrics;
        beatIndex = soundUnlocked[3] ? 3 : 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Play();
        lyrics = SuggestedDissLyrics();
        status = SettingsText($"节目组已匹配 {DissOpponent} · 指定 Beat 正在播放",
            $"SHOW MATCHED YOU WITH {DissOpponent} · ASSIGNED BEAT PLAYING");
    }

    private void QueueCareerEvent()
    {
        // FEYA's return is the chapter-one ending. Post-return events remain
        // reserved for a later chapter and must not appear as new missions.
    }

    private bool TryTriggerProducerFeatDebugEvent()
    {
        if (!DebugTriggerProducerFeatAtCareerStart)
            return false;

        careerEventSeen[ProducerInviteEventIndex] = true;
        careerEventIndex = ProducerInviteEventIndex;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        producerContactUnread = true;
        producerContactAccepted = false;
        producerCollabActive = false;
        producerCollabReleased = false;
        producerCollabSucceeded = false;
        ResetProducerFeatDialogue();
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        ShowPhoneMessagePopup(ProducerContactIndex);
        status = SettingsText(
            "FEAT 调试事件已触发 · @808档案室发来了指定 Beat",
            "FEAT DEBUG EVENT TRIGGERED · @808ARCHIVE SENT AN ASSIGNED BEAT");
        Debug.Log("[DEBUG] Producer FEAT event triggered at career start.");
        return true;
    }

    private bool TryTriggerHeartbreakDebugEvent()
    {
        if (!DebugTriggerHeartbreakAtCareerStart)
            return false;

        // Recreate the exact progression state immediately after DREAM without
        // producing fake archive scores or rewards. HEARTBREAK remains the
        // first unfinished fixed song and its listener becomes the active
        // incoming contact.
        completedTasks[0] = true;
        completedTasks[1] = true;
        completedTasks[2] = true;
        completedTasks[3] = false;
        storyFlags.producerContact1Complete = true;
        producerFeatStoryComplete = true;
        dissStoryComplete = true;
        briefIndex = 3;
        lyrics = SuggestedLyrics();
        ResetHeartbreakDialogue();
        listenerContactNew = true;
        djMikeContactNew = false;
        dissContactNew = false;
        careerEventPending = false;
        careerEventResolved = false;
        careerEventIndex = -1;
        producerContactUnread = false;
        producerCollabActive = false;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        selectedPublisher = ListenerContactIndex;
        ShowPhoneMessagePopup(ListenerContactIndex);
        status = SettingsText(
            "HEARTBREAK 调试已触发 · 一位陌生听众发来了消息",
            "HEARTBREAK DEBUG TRIGGERED · A LISTENER SENT A MESSAGE");
        Debug.Log("[DEBUG] HEARTBREAK fixed job triggered at career start.");
        return true;
    }

    private void ResetProducerFeatDialogue()
    {
        producerFeatDialogueStep = 0;
        producerFeatDialogueChoices[0] = -1;
        producerFeatDialogueChoices[1] = -1;
        producerFeatOpeningRevealCount = 0;
        producerFeatResponseRevealCount = 0;
        producerFeatNextRevealAt = Time.unscaledTime + .34f;
    }

    private void DrawStore()
    {
        var launcher = StudioStoreLauncherRect();
        var launcherTooltip = internetStudioActive
            ? SettingsText("互联网 Beat 商店｜购买完整音频并加入 Mixer。",
                "INTERNET BEAT MARKET | BUY MASTERED AUDIO FOR THE MIXER.")
            : Loc("studio.store.launcher");
        if (!storeOpen && !phoneOpen && !notebookOpen && !microphoneInspectOpen &&
            DrawHubLauncher(launcher, 1, launcherTooltip))
        {
            storeOpen = true;
            storePage = 0;
            storeCategory = TaskGuidedStoreCategory();
            storeSelectedItem = TaskGuidedStoreSelectedItem();
            storeSearch = "";
            phoneOpen = false;
            status = internetStudioActive
                ? SettingsText("NET MARKET 已连接 · 所有 Beat 均可试听",
                    "NET MARKET CONNECTED · EVERY BEAT CAN BE PREVIEWED")
                : SettingsText("UNDERGO 地下商城 · 售后由卖家心情决定",
                    "UNDERGO UNDERGROUND SHOP · SUPPORT DEPENDS ON THE SELLER'S MOOD");
        }
        DrawHeartbreakVoiceFxStoreHint(launcher);
        if (notebookOpen || microphoneInspectOpen) return;
        if (!storeOpen) return;

        DrawStoreDesktop();
    }

    // Retained as a reference while save data still uses the original catalog
    // indices. The live shop is drawn by DrawStoreDesktop above.
    private void DrawLegacyStoreWindow()
    {

        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var panel = new Rect(118, 132, 944, 548);
        GUI.color = new Color(.045f, .035f, .06f, .99f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 5), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 62, panel.width, 2), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 28, panel.y + 17, 570, 38),
            internetStudioActive
                ? SettingsText("NET MARKET // 第二章 BEATS",
                    "NET MARKET // CHAPTER TWO BEATS")
                : Loc("studio.store.title"), subtitleStyle);
        var balanceRect = StoreBalanceRect(panel);
        var balanceText = SettingsText($"余额 ¥{cash}", $"BALANCE ¥{cash}");
        GUI.Label(balanceRect, balanceText,
            StoreBalanceStyle(subtitleStyle, balanceRect, balanceText));
        if (UiButton(new Rect(panel.x + 878, panel.y + 13, 48, 42), "×", buttonStyle))
        {
            StopStoreMixerBeatPreview();
            storeOpen = false;
            status = SettingsText("商店已关闭 · 贫穷仍在后台运行",
                "SHOP CLOSED · POVERTY IS STILL RUNNING IN THE BACKGROUND");
        }

        const int itemsPerPage = 4;
        // Free prototype items stay in the data table so their unlock logic
        // can be restored later, but are temporarily hidden from the shop.
        var visibleStoreItems = new List<int>();
        for (var index = 0; index < storeNames.Length; index++)
        {
            if (storePrices[index] <= 0) continue;
            if (index == StoreVoiceChangerIndex &&
                !HeartbreakVoiceFxStoreAvailable()) continue;
            if (IsStoreMixerBeatIndex(index) &&
                !StoreMixerBeatVisibleInCatalog(index)) continue;
            var belongsToSecondChapter =
                index >= SecondChapterStoreItemStartIndex &&
                index < OrganicHipHopStoreItemStartIndex ||
                index >= InternetStoreExpansionStartIndex &&
                index != StoreDogVocalizerIndex &&
                !IsJazzHipHopStoreBeatIndex(index) &&
                !IsFirstChapterVocalStoreIndex(index) &&
                index != FirstChapterWoohSfxStoreIndex &&
                !IsImportedAudioStoreIndex(index);
            if (!StoreItemSharedBetweenChapters(index) &&
                belongsToSecondChapter != internetStudioActive) continue;
            visibleStoreItems.Add(index);
        }
        if (!internetStudioActive)
            visibleStoreItems.Sort((left, right) =>
            {
                var leftIsOrganic = IsStoreMixerBeatIndex(left) &&
                                    left >= OrganicHipHopStoreItemStartIndex;
                var rightIsOrganic = IsStoreMixerBeatIndex(right) &&
                                     right >= OrganicHipHopStoreItemStartIndex;
                if (leftIsOrganic == rightIsOrganic) return left.CompareTo(right);
                return leftIsOrganic ? -1 : 1;
            });
        var pageCount = Mathf.Max(1,
            Mathf.CeilToInt(visibleStoreItems.Count / (float)itemsPerPage));
        storePage = Mathf.Clamp(storePage, 0, pageCount - 1);
        var firstItem = storePage * itemsPerPage;
        var lastItem = Mathf.Min(firstItem + itemsPerPage, visibleStoreItems.Count);
        for (var visibleItem = firstItem; visibleItem < lastItem; visibleItem++)
        {
            var i = visibleStoreItems[visibleItem];
            var visibleIndex = visibleItem - firstItem;
            var column = visibleIndex % 2;
            var row = visibleIndex / 2;
            var card = new Rect(panel.x + 28 + column * 445, panel.y + 86 + row * 205, 420, 182);
            GUI.color = new Color(.10f, .075f, .13f, .98f);
            GUI.DrawTexture(card, whiteTexture);
            GUI.color = i % 2 == 0 ? new Color(.55f, .28f, .92f) : warning;
            GUI.DrawTexture(new Rect(card.x, card.y, 7, card.height), whiteTexture);
            GUI.color = Color.white;
            var nameRect = new Rect(card.x + 22, card.y + 16, 370, 34);
            var descriptionRect = new Rect(card.x + 22, card.y + 53, 370, 61);
            var displayName = StoreDisplayName(i);
            var displayDescription = StoreDisplayDescription(i);
            GUI.Label(nameRect, displayName,
                FitStoreSingleLineStyle(subtitleStyle, nameRect, displayName,
                    13, 0));
            GUI.Label(descriptionRect, displayDescription,
                FitStoreDescriptionStyle(smallStyle, descriptionRect,
                    displayDescription));

            var owned = storePurchased[i];
            var canAfford = cash >= storePrices[i];
            var isSoundPack = i == 0 || i == 1 || i == 3 || i == 4 ||
                              i == StoreBackboardBeatIndex;
            var isMelodyInstrument = IsStoreMelodyInstrument(i);
            var isVocalEffect = i == StoreAutoToneIndex;
            var isGear = i >= StoreGearStartIndex && i <= StoreGearEndIndex;
            var isMixerBeat = IsStoreMixerBeatIndex(i);
            var canSwitchPurchase = owned && (isSoundPack || isMelodyInstrument ||
                                              isVocalEffect || isGear || isMixerBeat);
            GUI.enabled = canSwitchPurchase || (!owned && canAfford);
            var buttonText = StorePrimaryButtonText(i, owned, canAfford);
            var purchaseRect = new Rect(card.x + 22, card.y + 123, 244, 44);
            if (UiButton(purchaseRect, buttonText,
                    FitStoreButtonStyle(buttonStyle, purchaseRect, buttonText)))
            {
                if (owned && isVocalEffect) ToggleAutoTone();
                else if (owned && isMelodyInstrument) SelectMelodyInstrument(StoreMelodyInstrumentIndex(i));
                else if (owned && isGear) ToggleGear(i - StoreGearStartIndex);
                else if (owned && isMixerBeat) PreviewStoreMixerBeat(i);
                else if (owned) PreviewStoreSound(i);
                else BuyStoreItem(i);
            }
            GUI.enabled = true;

            if (!owned && isMixerBeat)
            {
                var previewRect = new Rect(card.x + 276, card.y + 123, 122, 44);
                var previewText = StoreMixerBeatPreviewing(i)
                    ? SettingsText("停止", "STOP")
                    : SettingsText("试听", "PREVIEW");
                if (UiButton(previewRect, previewText,
                        FitStoreButtonStyle(buttonStyle, previewRect,
                            previewText)))
                    PreviewStoreMixerBeat(i);
            }

            if (owned && i == 2 &&
                UiButton(new Rect(card.x + 276, card.y + 123, 122, 44),
                    SettingsText("加载 Beat", "LOAD BEAT"), buttonStyle))
            {
                ApplyProducerPattern();
                RebuildBeat();
                storeOpen = false;
                status = SettingsText("UNKNOWN_02 的 Pattern 已载入 · 工程备注只有“别删”",
                    "UNKNOWN_02 PATTERN LOADED · THE ONLY PROJECT NOTE SAYS 'DO NOT DELETE'");
            }
        }
        GUI.Label(new Rect(panel.x + 28, panel.y + 502, 620, 28),
            StorePurchasePolicyText(),
            smallStyle);
        GUI.enabled = storePage > 0;
        if (UiButton(new Rect(panel.x + 690, panel.y + 494, 72, 38), "←", buttonStyle))
            storePage--;
        GUI.enabled = storePage < pageCount - 1;
        if (UiButton(new Rect(panel.x + 838, panel.y + 494, 72, 38), "→", buttonStyle))
            storePage++;
        GUI.enabled = true;
        GUI.Label(new Rect(panel.x + 767, panel.y + 498, 66, 30),
            $"{storePage + 1}/{pageCount}", smallStyle);
    }

    private string StoreDisplayName(int index)
    {
        if (index < 0 || index >= storeNames.Length) return "";
        var english = index < storeNamesEnglish.Length
            ? storeNamesEnglish[index] : storeNames[index];
        return SettingsText(storeNames[index], english);
    }

    private string StoreDisplayDescription(int index)
    {
        if (index < 0 || index >= storeDescriptions.Length) return "";
        var english = index < storeDescriptionsEnglish.Length
            ? storeDescriptionsEnglish[index] : storeDescriptions[index];
        return SettingsText(storeDescriptions[index], english);
    }

    private string StorePrimaryButtonText(int index, bool owned,
        bool canAfford)
    {
        if (index < 0 || index >= storePrices.Length) return "";
        if (!owned)
        {
            if (storePrices[index] == 0)
                return SettingsText("免费领取并试听", "CLAIM FREE + PREVIEW");
            return canAfford
                ? SettingsText($"购买 ¥{storePrices[index]}",
                    $"BUY ¥{storePrices[index]}")
                : SettingsText($"余额不足 ¥{storePrices[index]}",
                    $"INSUFFICIENT ¥{storePrices[index]}");
        }

        if (IsStoreMixerBeatIndex(index))
            return StoreMixerBeatPreviewing(index)
                ? SettingsText("停止试听", "STOP PREVIEW")
                : IsStoreOneShotSfxIndex(index)
                    ? SettingsText("试听音效", "PREVIEW SFX")
                    : IsStoreVocalHookIndex(index)
                        ? SettingsText("试听人声", "PREVIEW VOCAL")
                        : SettingsText("试听 Beat", "PREVIEW BEAT");
        if (IsStoreMelodyInstrument(index))
            return SettingsText("切换旋律", "SELECT MELODY");
        if (index == StoreAutoToneIndex)
            return autoToneEnabled
                ? SettingsText("关闭效果", "DISABLE EFFECT")
                : SettingsText("启用效果", "ENABLE EFFECT");
        if (index >= StoreGearStartIndex && index <= StoreGearEndIndex)
            return gearEquipped[index - StoreGearStartIndex]
                ? SettingsText("卸下道具", "UNEQUIP")
                : SettingsText("装备道具", "EQUIP");
        var switchableSound = index == 0 || index == 1 || index == 3 ||
                              index == 4 || index == StoreBackboardBeatIndex;
        return switchableSound
            ? SettingsText("切换试听", "SWITCH PREVIEW")
            : SettingsText("已拥有", "OWNED");
    }

    private string StorePurchasePolicyText()
    {
        return SettingsText(
            "购买协议：音色可以退款，但行业尊严不支持退款。",
            "PURCHASE POLICY: SOUNDS ARE REFUNDABLE. INDUSTRY DIGNITY IS NOT.");
    }

    private static GUIStyle FitStoreSingleLineStyle(GUIStyle source,
        Rect rect, string text, int minimumFontSize, int horizontalPadding)
    {
        var style = new GUIStyle(source)
        {
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(horizontalPadding, horizontalPadding, 0, 0)
        };
        var content = new GUIContent(text ?? "");
        while (style.fontSize > minimumFontSize &&
               style.CalcSize(content).x > rect.width)
            style.fontSize--;
        return style;
    }

    private static Rect StoreBalanceRect(Rect panel)
    {
        // Keep the balance completely above the header divider and leave a
        // clear gap before the close button.
        return new Rect(panel.x + 590f, panel.y + 8f, 270f, 46f);
    }

    private static GUIStyle StoreBalanceStyle(GUIStyle source, Rect rect,
        string text)
    {
        var style = FitStoreSingleLineStyle(source, rect, text, 12, 4);
        style.fontSize = Mathf.Min(style.fontSize, 16);
        style.alignment = TextAnchor.MiddleRight;
        style.wordWrap = false;
        style.clipping = TextClipping.Clip;
        style.fixedWidth = 0f;
        style.fixedHeight = 0f;
        style.contentOffset = Vector2.zero;
        return style;
    }

    private static GUIStyle FitStoreButtonStyle(GUIStyle source,
        Rect rect, string text)
    {
        return FitStoreSingleLineStyle(source, rect, text, 11, 8);
    }

    private static GUIStyle FitStoreDescriptionStyle(GUIStyle source,
        Rect rect, string text)
    {
        var style = new GUIStyle(source)
        {
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.UpperLeft
        };
        var content = new GUIContent(text ?? "");
        while (style.fontSize > 11 &&
               style.CalcHeight(content, rect.width) > rect.height)
            style.fontSize--;
        return style;
    }

    private void BuyStoreItem(int index)
    {
        if (index < 0 || index >= storePrices.Length || storePurchased[index] || cash < storePrices[index])
            return;
        if (IsStoreMixerBeatIndex(index) && LoadStoreMixerBeatClip(index) == null)
        {
            status = SettingsText(
                "商店 Beat 素材尚未完整导入 · 未扣除余额",
                "STORE BEAT FILES ARE INCOMPLETE · BALANCE NOT CHARGED");
            return;
        }
        if ((index == StoreCatVocalizerIndex ||
             index == StoreGrumpyCatVocalizerIndex ||
             index == StoreOiiaVocalizerIndex ||
             index == StoreDogVocalizerIndex) &&
            LoadStoreReplacementVocalizerClip(index) == null)
        {
            status = SettingsText(
                "CAT VOCALIZER 猫叫素材尚未完整导入 · 未扣除余额",
                "CAT VOCALIZER AUDIO IS MISSING · BALANCE NOT CHARGED");
            return;
        }
        cash -= storePrices[index];
        storePurchased[index] = true;
        if (index >= StoreGearStartIndex && index <= StoreGearEndIndex)
        {
            gearEquipped[index - StoreGearStartIndex] = true;
            SaveCareerProgress();
            var gearDisplayName = StoreDisplayName(index);
            status = SettingsText(
                $"{storeNames[index]} 已装备 · {GearEffectText(index - StoreGearStartIndex)}",
                $"{gearDisplayName} EQUIPPED · {GearEffectText(index - StoreGearStartIndex)}");
            return;
        }
        if (index == 0) soundUnlocked[3] = true;
        if (index == 1) soundUnlocked[4] = true;
        if (index == 3) soundUnlocked[5] = true;
        if (index == 4) soundUnlocked[6] = true;
        if (index == StoreBackboardBeatIndex)
        {
            soundUnlocked[BackboardBeatIndex] = true;
            RegisterPurchasedBackboardBeat();
            SaveCareerProgress();
            status = SettingsText(
                $"{storeNames[index]} 购买成功 · 已加入作品文档与 Mixer",
                $"{StoreDisplayName(index)} PURCHASED · ADDED TO PROJECT FILES AND MIXER");
            return;
        }
        if (IsStoreMixerBeatIndex(index))
        {
            var alreadyPreviewing = StoreMixerBeatPreviewing(index);
            RegisterPurchasedStoreMixerBeat(index);
            if (!alreadyPreviewing) PreviewStoreMixerBeat(index);
            SaveCareerProgress();
            var mixerDisplayName = StoreDisplayName(index);
            status = index == Track05Required808StoreIndex &&
                     track05MissionAccepted
                ? SettingsText(
                    "RARE 808 购买成功 · 先随意完成一首混音，再用音效器把 808 放进去",
                    "RARE 808 PURCHASED · FINISH ANY MIX, THEN PLACE THE 808 WITH THE SFX SAMPLER")
                : SettingsText(
                    $"{storeNames[index]} 购买成功 · 已加入作品文档与 Mixer",
                    $"{mixerDisplayName} PURCHASED · ADDED TO PROJECT FILES AND MIXER");
            return;
        }
        if (index == StoreAutoToneIndex)
        {
            autoToneUnlocked = true;
            autoToneEnabled = true;
            autoToneClip = null;
            status = SettingsText("AUTO TUNE 已解锁并启用 · 录音页可随时 A/B 对比",
                "AUTO TUNE UNLOCKED AND ENABLED · A/B IT ANY TIME ON THE RECORD PAGE");
            return;
        }
        if (index == StoreVoiceChangerIndex)
        {
            hyperVocalEnabled = false;
            StopStoreMixerBeatPreview();
            storeOpen = false;
            DemoPreferences.ResetHeartbreakVoiceFxMixerGuide();
            SaveCareerProgress();
            status = SettingsText(
                "变音器已放到桌面 · 点击设备查看 Mixer 的人声效果",
                "VOICE CHANGER IS ON YOUR DESK · CLICK IT TO SEE VOICE FX IN MIXER");
            return;
        }
        if (index == StoreCatVocalizerIndex ||
            index == StoreGrumpyCatVocalizerIndex ||
            index == StoreDogVocalizerIndex)
        {
            RegisterPurchasedCatVocalizer(index);
            SaveCareerProgress();
            status = SettingsText(
                $"{storeNames[index]} 已解锁 · 已加入 Mixer 效果器",
                $"{StoreDisplayName(index)} UNLOCKED · ADDED TO MIXER EFFECTS");
            return;
        }
        if (index == StoreOiiaVocalizerIndex)
        {
            RegisterPurchasedOiiaVocalizer();
            SaveCareerProgress();
            status = SettingsText(
                $"{storeNames[index]} 已解锁 · 已加入 Mixer 效果器",
                $"{StoreDisplayName(index)} UNLOCKED · ADDED TO MIXER EFFECTS");
            return;
        }
        if (IsStoreMelodyInstrument(index))
        {
            var instrumentIndex = StoreMelodyInstrumentIndex(index);
            melodyInstrumentUnlocked[instrumentIndex] = true;
            SelectMelodyInstrument(instrumentIndex);
            SaveCareerProgress();
            return;
        }
        if (index == 5)
        {
            UnlockBassTrack();
            return;
        }
        if (index == 2)
        {
            ApplyProducerPattern();
            if (stage == Stage.Beat) RebuildBeat();
        }
        else
        {
            PreviewStoreSound(index);
        }
        var purchaseLabel = storePrices[index] == 0 ? "已免费解锁" : "购买成功";
        var purchaseLabelEn = storePrices[index] == 0 ? "UNLOCKED FOR FREE" : "PURCHASED";
        var purchasedDisplayName = StoreDisplayName(index);
        status = SettingsText(
            $"{storeNames[index]} {purchaseLabel}" +
            (stage == Stage.Beat ? " · 已立即切换试听" : " · 进入编曲页即可试听"),
            $"{purchasedDisplayName} {purchaseLabelEn}" +
            (stage == Stage.Beat ? " · PREVIEWING NOW" : " · AVAILABLE IN BEAT LAB"));
    }

    private static int StoreMelodyInstrumentIndex(int storeIndex)
    {
        if (storeIndex == StoreStartup1995BellIndex)
            return Startup1995BellMelodyInstrument;
        if (storeIndex == StoreFahMelodyIndex)
            return FahMelodyInstrument;
        return storeIndex == StoreNeonDustIndex ? 4 : 2;
    }

    private static bool IsStoreMelodyInstrument(int storeIndex)
    {
        return storeIndex == StoreHulusiIndex ||
               storeIndex == StoreNeonDustIndex ||
               storeIndex == StoreStartup1995BellIndex ||
               storeIndex == StoreFahMelodyIndex;
    }

    private void ToggleGear(int gearIndex)
    {
        if (gearIndex < 0 || gearIndex >= gearEquipped.Length ||
            !storePurchased[gearIndex + StoreGearStartIndex]) return;
        gearEquipped[gearIndex] = !gearEquipped[gearIndex];
        SaveCareerProgress();
        var storeIndex = gearIndex + StoreGearStartIndex;
        status = gearEquipped[gearIndex]
            ? SettingsText($"{storeNames[storeIndex]} 已装备 · {GearEffectText(gearIndex)}",
                $"{StoreDisplayName(storeIndex)} EQUIPPED · {GearEffectText(gearIndex)}")
            : SettingsText($"{storeNames[storeIndex]} 已卸下 · 数据暂时恢复诚实",
                $"{StoreDisplayName(storeIndex)} UNEQUIPPED · STATS ARE HONEST AGAIN");
    }

    private string GearEffectText(int gearIndex)
    {
        if (gearIndex == 0)
            return SettingsText("播放量 +8%", "PLAYS +8%");
        if (gearIndex == 1)
            return SettingsText("发行收入 +12%", "RELEASE INCOME +12%");
        return SettingsText("DISS 攻击伤害 +10", "DISS DAMAGE +10");
    }

    private string EquippedGearSummary()
    {
        var equipped = new List<string>();
        if (gearEquipped[0]) equipped.Add("金链 +8%播放");
        if (gearEquipped[1]) equipped.Add("名表 +12%收入");
        if (gearEquipped[2]) equipped.Add("头巾 +10 DISS伤害");
        return equipped.Count == 0 ? "未装备行头 · 纯靠作品硬撑" : string.Join("　/　", equipped.ToArray());
    }

    private void ToggleAutoTone()
    {
        if (!autoToneUnlocked) return;
        autoToneEnabled = !autoToneEnabled;
        if (autoToneEnabled) autoToneClip = null;
        status = autoToneEnabled
            ? "AUTO TUNE // ON · 下次试听使用硬修音版本"
            : "AUTO TUNE // OFF · 已恢复原始 Take";
    }

    private void SelectMelodyInstrument(int instrumentIndex)
    {
        if (instrumentIndex < 0 || instrumentIndex >= melodyInstrumentUnlocked.Length ||
            !melodyInstrumentUnlocked[instrumentIndex]) return;
        melodyInstrument = instrumentIndex;
        SyncMelodyAttributeScores();
        padPreviewStyle = -1;
        DisposeMelodyPadPreviewClips();
        if (stage == Stage.Beat)
        {
            if (chordModeOpen && IsChordModeUnlocked())
            {
                StopChordModePlaybackForSelection(true);
                status = SettingsText(
                    $"旋律乐器已切换：{melodyInstrumentNames[melodyInstrument]} · 点击 PREVIEW 试听",
                    $"MELODY INSTRUMENT: {melodyInstrumentNames[melodyInstrument]} · PRESS PREVIEW TO LISTEN");
                return;
            }
            RebuildBeat();
            RestartBeatFromDownbeat();
            PreviewSelectedMelodyInstrument();
            status = SettingsText(
                $"旋律乐器已切换：{melodyInstrumentNames[melodyInstrument]} · 已从第 1 拍试听",
                $"MELODY INSTRUMENT: {melodyInstrumentNames[melodyInstrument]} · PREVIEWING FROM BEAT 1");
        }
        else
        {
            status = SettingsText(
                $"旋律乐器已选择：{melodyInstrumentNames[melodyInstrument]}",
                $"MELODY INSTRUMENT SELECTED: {melodyInstrumentNames[melodyInstrument]}");
        }
    }

    private void CycleMelodyInstrument()
    {
        // The Melody knob owns every unlocked timbre, including microphone
        // samples after the player records and names them.
        var cycleStart = Mathf.Clamp(melodyInstrument, 0,
            melodyInstrumentUnlocked.Length - 1);
        for (var offset = 1; offset <= melodyInstrumentUnlocked.Length; offset++)
        {
            var candidate = (cycleStart + offset) % melodyInstrumentUnlocked.Length;
            if (!melodyInstrumentUnlocked[candidate]) continue;
            SelectMelodyInstrument(candidate);
            return;
        }
        status = SettingsText("没有其他已解锁旋律乐器 · 去 SHOP 看看",
            "NO OTHER MELODY INSTRUMENTS UNLOCKED · CHECK THE SHOP");
    }

    private void RestartBeatFromDownbeat()
    {
        if (beatSource == null || beatSource.clip == null) return;
        beatSource.time = 0f;
        beatSource.Play();
        currentBeatStep = 0;
    }

    private void PreviewSelectedMelodyInstrument()
    {
        BuildPadPreviewClips();
        if (padSource == null || padPreviewClips == null ||
            padPreviewClips.Length <= 3 || padPreviewClips[3] == null) return;
        padSource.Stop();
        padSource.PlayOneShot(padPreviewClips[3], 1f);
    }

    private void UnlockBassTrack()
    {
        bassTrackUnlocked = true;
        pattern[4, 0] = pattern[4, 3] = pattern[4, 7] =
            pattern[4, 10] = pattern[4, 14] = true;
        stage = Stage.Beat;
        storeOpen = false;
        ResetRhythmSession();
        RebuildBeat();
        status = SettingsText("NEW TRACK UNLOCKED // 808 BASS · 第 5 行已加入并载入示范 Pattern",
            "NEW TRACK UNLOCKED // 808 BASS · ROW 5 ADDED WITH A DEMO PATTERN");
    }

    private void PreviewStoreSound(int storeIndex)
    {
        var soundIndex = storeIndex == 0 ? 3 :
            storeIndex == 1 ? 4 :
            storeIndex == 3 ? 5 :
            storeIndex == 4 ? 6 :
            storeIndex == StoreBackboardBeatIndex ? BackboardBeatIndex : -1;
        if (soundIndex < 0) return;
        if (soundIndex == BackboardBeatIndex)
            EquipBackboardBeat(stage == Stage.Beat);
        else
        {
            if (beatIndex == BackboardBeatIndex)
                beatIndexBeforeBackboard = -1;
            beatIndex = soundIndex;
            ApplyStylePattern(beatIndex);
        }
        if (stage == Stage.Beat)
        {
            RebuildBeat();
            status = SettingsText($"已切换为 {beatNames[beatIndex]} · 正在试听",
                $"SWITCHED TO {beatNames[beatIndex]} · PREVIEWING");
        }
        else
        {
            status = SettingsText($"已选择 {beatNames[beatIndex]} · 进入编曲页后播放",
                $"SELECTED {beatNames[beatIndex]} · PLAYS IN BEAT LAB");
        }
    }

    private bool StoreMixerBeatPreviewing(int storeIndex)
    {
        if (!IsStoreMixerBeatIndex(storeIndex)) return false;
        var slot = StoreMixerBeatSlot(storeIndex);
        var clip = storeMixerBeatClips[slot];
        return clip != null && storeBeatPreviewSource != null &&
               storeBeatPreviewSource.isPlaying &&
               storeBeatPreviewSource.clip == clip;
    }

    private void PreviewStoreMixerBeat(int storeIndex)
    {
        EnsureStoreBeatPreviewSource();
        var clip = LoadStoreMixerBeatClip(storeIndex);
        if (clip == null || storeBeatPreviewSource == null)
        {
            status = SettingsText("商店 Beat 音频暂时无法读取",
                "STORE BEAT AUDIO COULD NOT BE LOADED");
            return;
        }
        if (storeBeatPreviewSource.isPlaying &&
            storeBeatPreviewSource.clip == clip)
        {
            StopStoreMixerBeatPreview();
            status = SettingsText("商店 Beat 试听已停止",
                "STORE BEAT PREVIEW STOPPED");
            return;
        }
        if (archivedTaskPlaybackTask >= 0)
            StopArchivedTaskPlayback();
        if (vocalSource != null) vocalSource.Stop();
        storeBeatPreviewSource.Stop();
        storeBeatPreviewSource.enabled = true;
        storeBeatPreviewSource.mute = false;
        storeBeatPreviewSource.clip = clip;
        storeBeatPreviewSource.loop = false;
        storeBeatPreviewSource.pitch = 1f;
        storeBeatPreviewSource.panStereo = 0f;
        storeBeatPreviewSource.spatialBlend = 0f;
        storeBeatPreviewSource.volume = .82f;
        storeBeatPreviewSource.time = 0f;
        storeBeatPreviewSource.Play();
        status = SettingsText($"正在试听：{storeNames[storeIndex]}",
            $"PREVIEWING: {StoreDisplayName(storeIndex)}");
    }

    private void EnsureStoreBeatPreviewSource()
    {
        if (storeBeatPreviewSource == null)
            storeBeatPreviewSource = CreatePillMusicAudioSource(
                "Music · Store Preview", PillAudioRole.Beat);
        storeBeatPreviewSource.playOnAwake = false;
        storeBeatPreviewSource.loop = false;
        storeBeatPreviewSource.volume = .82f;
        storeBeatPreviewSource.pitch = 1f;
        storeBeatPreviewSource.spatialBlend = 0f;
        storeBeatPreviewSource.priority = 0;
        storeBeatPreviewSource.ignoreListenerPause = true;
    }

    private void StopStoreMixerBeatPreview()
    {
        if (storeBeatPreviewSource == null) return;
        storeBeatPreviewSource.Stop();
        if (storeBeatPreviewSource.clip != null)
            storeBeatPreviewSource.time = 0f;
    }

    private int UnlockedSoundCount()
    {
        var count = 0;
        for (var i = 0; i < soundUnlocked.Length; i++)
            if (soundUnlocked[i]) count++;
        return count;
    }

    private void SelectNextUnlockedSound()
    {
        for (var offset = 1; offset <= soundUnlocked.Length; offset++)
        {
            var candidate = (beatIndex + offset) % soundUnlocked.Length;
            if (!soundUnlocked[candidate]) continue;
            beatIndex = candidate;
            ApplyStylePattern(beatIndex);
            RebuildBeat();
            RestartBeatFromDownbeat();
            status = SettingsText(
                $"已切换为 {beatNames[beatIndex]} · Pattern 已更换并从第 1 拍播放",
                $"SWITCHED TO {beatNames[beatIndex]} · PATTERN CHANGED AND PLAYING FROM BEAT 1");
            return;
        }
        status = SettingsText("没有其他已解锁音色 · 去右上角 SHOP 看看",
            "NO OTHER SOUNDS UNLOCKED · CHECK THE SHOP IN THE TOP-RIGHT");
    }
}
