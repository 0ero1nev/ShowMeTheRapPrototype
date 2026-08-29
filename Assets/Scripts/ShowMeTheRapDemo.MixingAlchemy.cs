using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private readonly List<MusicFileData> firstChapterMusicLibrary =
        new List<MusicFileData>();
    private readonly List<string> mixAlchemySlotIds =
        new List<string> { "", "", "", "", "" };
    private bool firstChapterMusicLibraryLoaded;
    private bool mixAlchemySessionPrepared;
    private string currentBeatMusicFileId = "";
    private string currentVocalMusicFileId = "";
    private string transcribingVocalMusicFileId = "";
    private MusicFileData mixAlchemyResult;
    private int mixAlchemyVariation = 1;
    private Vector2 mixAlchemyBeatScroll;
    private Vector2 mixAlchemyVocalScroll;
    private Vector2 mixAlchemyMixScroll;
    private string mixAlchemyPreviewFileId = "";
    private string mixAlchemyDragFileId = "";
    private bool mixAlchemyDragging;
    private Vector2 mixAlchemyDragStartScreen;
    private Vector2 mixAlchemyDragPointerScreen;
    private readonly Rect[] mixAlchemySlotDropScreenRects = new Rect[5];
    private const float MixAlchemyRenderDuration = 2.4f;
    private bool mixAlchemyRendering;
    private float mixAlchemyRenderStartedAt;
    private int mixAlchemyRenderCue;
    private readonly List<string> mixAlchemyPendingInputIds =
        new List<string>();
    private AudioClip mixAlchemyStartSfxClip;
    private AudioClip mixAlchemyCompleteSfxClip;
    private AudioSource mixAlchemyCompleteSfxSource;
    private AudioSource mixDesktopDropSfxSource;
    private AudioClip mixDesktopSlotDropClip;
    private AudioClip mixDesktopTrashDropClip;
    private string selectedReleaseMusicFileId = "";
    // -1 = choose a route, 0 = current task, 1 = free release.
    private int releaseRouteSelection = -1;
    private Vector2 releaseMixPickerScroll;
    // 1 = Beat, 2 = vocal take, 3 = final mix.
    private MusicFileData pendingMusicFileNameTarget;
    private int pendingMusicFileNameContext;
    private string pendingMusicFileNameInput = "";
    private bool pendingMusicFileNameFocus;
    // A value below zero means the archive is within its limits. When a
    // category overflows this becomes a mandatory modal: the new file has
    // already been saved, but the player must choose one file to remove.
    private int musicLibraryOverflowType = -1;
    private Vector2 musicLibraryOverflowScroll;
    private GUIStyle mixAlchemySlotNameStyle;
    private GUIStyle mixAlchemySlotMetaStyle;
    private GUIStyle mixAlchemySectionHeaderStyle;
    private GUIStyle mixAlchemyHeaderStyle;
    private GUIStyle mixAlchemyLibraryHeaderStyle;
    private GUIStyle mixAlchemySourceTitleStyle;
    private GUIStyle mixAlchemySourceCountStyle;
    private GUIStyle mixAlchemySourceArrowStyle;
    private const float MixAlchemySourcePagingWidth = 76f;

    private void DrawMix()
    {
        DrawMixDesktop();
    }

    private void EnsureMixAlchemyHeaderStyles()
    {
        if (mixAlchemyHeaderStyle == null)
            mixAlchemyHeaderStyle = new GUIStyle(beatHeaderStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 22
            };
        if (mixAlchemyLibraryHeaderStyle == null)
            mixAlchemyLibraryHeaderStyle = new GUIStyle(phoneButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };

        // Reassert colors every frame so Unity play-mode hot reload cannot
        // preserve an older cached GUIStyle with black label states.
        mixAlchemyHeaderStyle.normal.textColor = Color.white;
        mixAlchemyHeaderStyle.onNormal.textColor = Color.white;
        mixAlchemyLibraryHeaderStyle.normal.textColor = Color.white;
        mixAlchemyLibraryHeaderStyle.onNormal.textColor = Color.white;
    }

    private void DrawAlchemySlots(Rect rect)
    {
        EnsureMixAlchemySlotStyles();
        DrawAlchemyPanel(rect, beatLavender);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 5f,
            rect.width - 32f, 27f),
            SettingsText("已选素材 // 拖入槽位", "SELECTED FILES // DROP INTO A SLOT"),
            mixAlchemySectionHeaderStyle);
        const float gap = 8f;
        var cardWidth = (rect.width - 32f - gap * 4f) / 5f;
        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
        {
            var row = new Rect(rect.x + 16f + slot * (cardWidth + gap),
                rect.y + 34f, cardWidth, 42f);
            mixAlchemySlotDropScreenRects[slot] = GuiRectToScreenRect(row);
            var file = FindMusicFile(mixAlchemySlotIds[slot]);
            var dropHovered = mixAlchemyDragging &&
                              mixAlchemySlotDropScreenRects[slot].Contains(
                                  mixAlchemyDragPointerScreen);
            GUI.color = dropHovered
                ? new Color(.08f, .12f, .14f, .99f)
                : new Color(.014f, .016f, .029f, .98f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = dropHovered ? beatIce : file == null
                ? new Color(.28f, .25f, .36f)
                : MusicFileAccent(file.type);
            GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
            if (dropHovered) DrawOutline(row, 2f);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 12f, row.y + 3f, 28f, 18f),
                $"{slot + 1:00}", phoneNavStyle);
            if (file == null)
            {
                GUI.Label(new Rect(row.x + 42f, row.y + 8f,
                    row.width - 54f, 24f), "[ EMPTY ]",
                    mixAlchemySlotNameStyle);
                continue;
            }

            var remove = new Rect(row.xMax - 28f, row.y + 7f, 22f, 28f);
            // Keep long names and descriptors inside the space between the
            // slot number and remove button. Centered clipping makes long
            // metadata appear to run underneath both neighbouring controls.
            var textRight = remove.x - 6f;
            var textWidth = Mathf.Max(0f, textRight - (row.x + 42f));
            GUI.Label(new Rect(row.x + 42f, row.y + 2f,
                    textWidth, 19f),
                new GUIContent(file.displayName, file.displayName),
                mixAlchemySlotNameStyle);
            GUI.Label(new Rect(row.x + 42f, row.y + 22f,
                    textWidth, 16f),
                new GUIContent(MusicFileDescriptor(file),
                    MusicFileDescriptor(file)),
                mixAlchemySlotMetaStyle);
            var preview = new Rect(row.x, row.y,
                Mathf.Max(0f, remove.x - row.x - 3f), row.height);
            if (preview.Contains(Event.current.mousePosition))
                UseHandCursor(preview);
            if (UiButton(preview,
                    new GUIContent("", SettingsText(
                        "点击试听", "Click to preview")), GUIStyle.none))
            {
                PlayAlchemyClick(.98f);
                ToggleAlchemySourcePreview(file);
            }
            if (remove.Contains(Event.current.mousePosition))
                UseHandCursor(remove);
            if (UiButton(remove, "×", buttonStyle))
            {
                PlayAlchemyClick(.86f);
                mixAlchemySlotIds[slot] = "";
                mixAlchemyResult = null;
            }
        }
    }

    private void EnsureMixAlchemySlotStyles()
    {
        if (mixAlchemySlotNameStyle == null)
            mixAlchemySlotNameStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 10
            };
        if (mixAlchemySlotMetaStyle == null)
            mixAlchemySlotMetaStyle = new GUIStyle(mixAlchemySlotNameStyle)
            {
                fontSize = 9
            };
        if (mixAlchemySectionHeaderStyle == null)
            mixAlchemySectionHeaderStyle = new GUIStyle(phoneButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 13,
                padding = new RectOffset(0, 0, 0, 0)
            };

        var slotText = new Color(.78f, .76f, .84f);
        mixAlchemySlotNameStyle.normal.textColor =
            slotText;
        mixAlchemySlotNameStyle.onNormal.textColor = slotText;
        mixAlchemySlotMetaStyle.normal.textColor = slotText;
        mixAlchemySlotMetaStyle.onNormal.textColor = slotText;
        mixAlchemySectionHeaderStyle.normal.textColor = Color.white;
        mixAlchemySectionHeaderStyle.onNormal.textColor = Color.white;
    }

    private void DrawAlchemySourceRows(Rect rect)
    {
        EnsureMixAlchemySourceStyles();
        DrawAlchemyPanel(rect, beatIce);
        DrawAlchemySourceRow(new Rect(rect.x + 10f, rect.y + 8f,
                rect.width - 20f, 72f), MusicFileType.Beat,
            ref mixAlchemyBeatScroll,
            SettingsText("BEAT 文档", "BEAT FILES"), beatIce);
        DrawAlchemySourceRow(new Rect(rect.x + 10f, rect.y + 90f,
                rect.width - 20f, 72f), MusicFileType.Vocal,
            ref mixAlchemyVocalScroll,
            SettingsText("人声录音", "VOCAL TAKES"), beatRose);
        DrawAlchemySourceRow(new Rect(rect.x + 10f, rect.y + 172f,
                rect.width - 20f, 72f), MusicFileType.FullMix,
            ref mixAlchemyMixScroll,
            SettingsText("成品歌曲", "FINISHED SONGS"), acid);
    }

    private void EnsureMixAlchemySourceStyles()
    {
        if (mixAlchemySourceTitleStyle == null)
            mixAlchemySourceTitleStyle = new GUIStyle(phoneButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 14,
                padding = new RectOffset(0, 0, 0, 0)
            };
        if (mixAlchemySourceCountStyle == null)
            mixAlchemySourceCountStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 11
            };
        if (mixAlchemySourceArrowStyle == null)
            mixAlchemySourceArrowStyle = new GUIStyle(phoneButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0)
            };

        mixAlchemySourceTitleStyle.normal.textColor = Color.white;
        mixAlchemySourceTitleStyle.onNormal.textColor = Color.white;
        var countText = new Color(.68f, .66f, .76f);
        mixAlchemySourceCountStyle.normal.textColor = countText;
        mixAlchemySourceCountStyle.onNormal.textColor = countText;
        mixAlchemySourceArrowStyle.normal.background = null;
        mixAlchemySourceArrowStyle.hover.background = null;
        mixAlchemySourceArrowStyle.active.background = null;
        mixAlchemySourceArrowStyle.normal.textColor = Color.white;
        mixAlchemySourceArrowStyle.hover.textColor = Color.white;
        mixAlchemySourceArrowStyle.active.textColor = Color.white;
    }

    private void DrawAlchemySourceRow(Rect rect, MusicFileType type,
        ref Vector2 scroll, string title, Color accent)
    {
        GUI.color = new Color(.014f, .012f, .027f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 4f, rect.height), whiteTexture);
        GUI.color = Color.white;

        var files = firstChapterMusicLibrary
            .Where(file => MusicFileRecordIsVisible(file) && file.type == type)
            .ToList();
        GUI.Label(new Rect(rect.x + 15f, rect.y + 4f, 112f, 31f),
            title, mixAlchemySourceTitleStyle);
        GUI.Label(new Rect(rect.x + 15f, rect.y + 36f, 112f, 25f),
            SettingsText($"{files.Count} 个文件", $"{files.Count} FILES"),
            mixAlchemySourceCountStyle);

        var viewport = new Rect(rect.x + 132f, rect.y + 5f,
            rect.width - 142f, rect.height - 10f);
        if (files.Count == 0)
        {
            GUI.Label(new Rect(viewport.x + 14f, viewport.y + 15f,
                    viewport.width - 28f, 26f),
                type == MusicFileType.Beat
                    ? SettingsText("暂无 Beat · 请先回主页制作并保存",
                        "NO BEATS YET · CREATE AND SAVE ONE FROM HOME")
                    : type == MusicFileType.Vocal
                        ? SettingsText("暂无人声 · 请先回主页录制并保存",
                            "NO VOCALS YET · RECORD AND SAVE ONE FROM HOME")
                        : SettingsText("暂无歌曲", "NO SONGS"),
                phoneNavStyle);
            return;
        }

        const float cardWidth = 190f;
        const float cardGap = 8f;
        var cardStride = cardWidth + cardGap;
        var rawContentWidth = files.Count * cardStride + 4f;
        var needsPaging = rawContentWidth > viewport.width;
        var listViewport = AlchemySourceListViewport(viewport, needsPaging);
        var maxScroll = Mathf.Max(0f, rawContentWidth - listViewport.width);
        scroll.x = Mathf.Clamp(scroll.x, 0f, maxScroll);
        scroll.y = 0f;

        // This row behaves like a compact carousel. A clipped group avoids
        // Unity's large platform scrollbar. Reserve both navigation buttons so
        // clipped cards never extend underneath either hit area.
        GUI.BeginGroup(listViewport);
        for (var index = 0; index < files.Count; index++)
        {
            // Newest documents appear first, closest to the row label.
            var file = files[files.Count - 1 - index];
            var card = new Rect(4f + index * cardStride - scroll.x,
                2f, cardWidth, 43f);
            var selected = mixAlchemySlotIds.Contains(file.id);
            var playing = mixAlchemyPreviewFileId == file.id &&
                          vocalSource != null && vocalSource.isPlaying &&
                          vocalSource.clip == file.clip;
            GUI.color = selected
                ? new Color(.025f, .038f, .045f, .96f)
                : new Color(.020f, .014f, .034f, .98f);
            GUI.DrawTexture(card, whiteTexture);
            GUI.color = selected ? accent : MusicFileAccent(file.type);
            GUI.DrawTexture(new Rect(card.x, card.y, 4f, card.height), whiteTexture);
            if (selected)
            {
                GUI.DrawTexture(new Rect(card.x, card.y, card.width, 2f), whiteTexture);
                GUI.DrawTexture(new Rect(card.x, card.yMax - 2f, card.width, 2f), whiteTexture);
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 12f, card.y + 3f,
                card.width - 24f, 18f), file.displayName, phoneNavStyle);
            GUI.Label(new Rect(card.x + 12f, card.y + 22f,
                card.width - 24f, 16f), playing
                    ? SettingsText("▶ 播放中 · 点击停止", "▶ PLAYING · CLICK TO STOP")
                    : selected
                    ? SettingsText("✓ 已装入 · 点击试听", "✓ LOADED · CLICK TO PREVIEW")
                    : MusicFileDescriptor(file), phoneNavStyle);
            if (card.Contains(Event.current.mousePosition)) UseHandCursor(card);
            HandleAlchemySourceCardInput(card, file);
        }
        GUI.EndGroup();

        if (needsPaging)
        {
            if (DrawAlchemySourcePagingButton(
                    AlchemySourcePagingButtonRect(viewport, true), accent,
                    true, scroll.x > 0f))
            {
                PlayAlchemyClick(.94f);
                scroll.x = AlchemySourcePageOffset(scroll.x, maxScroll, cardStride, true);
            }
            if (DrawAlchemySourcePagingButton(
                    AlchemySourcePagingButtonRect(viewport, false), accent,
                    false, scroll.x < maxScroll))
            {
                PlayAlchemyClick(.94f);
                scroll.x = AlchemySourcePageOffset(scroll.x, maxScroll, cardStride, false);
            }
        }
    }

    private static Rect AlchemySourceListViewport(Rect viewport, bool needsPaging)
    {
        var inset = needsPaging ? MixAlchemySourcePagingWidth + 10f : 0f;
        return new Rect(viewport.x + inset, viewport.y,
            viewport.width - inset * 2f,
            viewport.height);
    }

    private static Rect AlchemySourcePagingButtonRect(Rect viewport, bool previous)
    {
        return new Rect(previous ? viewport.x : viewport.xMax - MixAlchemySourcePagingWidth,
            viewport.center.y - 27f, MixAlchemySourcePagingWidth, 54f);
    }

    private static float AlchemySourcePageOffset(float current, float maximum,
        float stride, bool previous)
    {
        maximum = Mathf.Max(0f, maximum);
        current = Mathf.Clamp(current, 0f, maximum);
        return Mathf.Clamp(current + (previous ? -stride : stride), 0f, maximum);
    }

    private bool DrawAlchemySourcePagingButton(Rect rect, Color accent,
        bool previous, bool canPage)
    {
        var previousColor = GUI.color;
        var previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && canPage;
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var highlight = !GUI.enabled ? new Color(.34f, .32f, .42f) : hovered ? acid : accent;
        GUI.color = new Color(.015f, .024f, .039f, 1f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(highlight.r, highlight.g, highlight.b,
            hovered ? .24f : .12f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        GUI.color = highlight;
        DrawOutline(rect, hovered ? 3f : 2f);

        // Chunky pixel chevrons stay legible even with the game's bitmap font.
        // Directions stay fixed; the unavailable end is visibly disabled.
        for (var chevron = 0; chevron < 2; chevron++)
        for (var row = 0; row < 7; row++)
        {
            var indent = (3 - Mathf.Abs(row - 3)) * 3f;
            var x = rect.center.x - 15f + chevron * 15f +
                    (previous ? 9f - indent : indent);
            GUI.DrawTexture(new Rect(x, rect.y + 7f + row * 3f, 4f, 3f),
                whiteTexture);
        }
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 5f, rect.y + 31f, rect.width - 10f, 18f),
            previous ? SettingsText("上一页", "PREV") : SettingsText("下一页", "NEXT"),
            mixAlchemySourceArrowStyle);
        if (hovered) UseHandCursor(rect);
        var clicked = UiButton(rect, new GUIContent("", previous
                ? SettingsText("查看前面的素材", "SHOW PREVIOUS FILES")
                : SettingsText("查看后面的素材", "SHOW NEXT FILES")), GUIStyle.none);
        GUI.enabled = previousEnabled;
        GUI.color = previousColor;
        return clicked;
    }

    private void HandleAlchemySourceCardInput(Rect card, MusicFileData file)
    {
        if (file == null) return;
        var controlId = GUIUtility.GetControlID(
            (file.id ?? "").GetHashCode(), FocusType.Passive, card);
        var current = Event.current;
        switch (current.GetTypeForControl(controlId))
        {
            case EventType.MouseDown:
                if (!GUI.enabled || current.button != 0 ||
                    !card.Contains(current.mousePosition)) return;
                GUIUtility.hotControl = controlId;
                mixAlchemyDragFileId = file.id;
                mixAlchemyDragging = false;
                mixAlchemyDragStartScreen = CurrentAlchemyPointerScreen();
                mixAlchemyDragPointerScreen = mixAlchemyDragStartScreen;
                current.Use();
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl != controlId ||
                    mixAlchemyDragFileId != file.id) return;
                mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
                if (!mixAlchemyDragging && Vector2.Distance(
                        mixAlchemyDragStartScreen,
                        mixAlchemyDragPointerScreen) >= 7f)
                {
                    mixAlchemyDragging = true;
                    PlayAlchemyClick(.96f);
                }
                current.Use();
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl != controlId || current.button != 0)
                    return;
                mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
                if (mixAlchemyDragging)
                    DropAlchemyFileIntoHoveredSlot(file.id);
                else
                {
                    PlayAlchemyClick(.98f);
                    ToggleAlchemySourcePreview(file);
                }
                GUIUtility.hotControl = 0;
                mixAlchemyDragFileId = "";
                mixAlchemyDragging = false;
                current.Use();
                break;
        }
    }

    private void DropAlchemyFileIntoHoveredSlot(string fileId)
    {
        if (mixAlchemyRendering || settingsOpen || phoneOpen || storeOpen ||
            MixDesktopDeleteConfirmationOpen() || MusicFileNamingOpen() || MusicLibraryCapacityOpen())
            return;
        var file = FindMusicFile(fileId);
        if (file == null) return;
        if (TryDropMixDesktopFileInTrash(fileId)) return;
        var targetSlot = -1;
        for (var slot = 0; slot < mixAlchemySlotDropScreenRects.Length; slot++)
        {
            if (!mixAlchemySlotDropScreenRects[slot].Contains(
                    mixAlchemyDragPointerScreen)) continue;
            targetSlot = slot;
            break;
        }
        if (targetSlot < 0)
        {
            status = SettingsText("未装入 · 请拖到右侧槽位内",
                "NOT LOADED · DROP THE FILE INSIDE A SLOT");
            return;
        }

        var previousSlot = mixAlchemySlotIds.IndexOf(fileId);
        if (previousSlot >= 0 && previousSlot != targetSlot)
            mixAlchemySlotIds[previousSlot] = "";
        mixAlchemySlotIds[targetSlot] = fileId;
        mixAlchemyResult = null;
        PlayMixDesktopDropSfx(false);
        status = SettingsText(
            $"已装入槽位 {targetSlot + 1:00} · {file?.displayName}",
            $"LOADED INTO SLOT {targetSlot + 1:00} · {file?.displayName}");
    }

    private void DrawAlchemyDragOverlay()
    {
        if (!mixAlchemyDragging || string.IsNullOrWhiteSpace(
                mixAlchemyDragFileId)) return;
        var file = FindMusicFile(mixAlchemyDragFileId);
        if (file == null) return;

        mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
        var pointer = GUIUtility.ScreenToGUIPoint(mixAlchemyDragPointerScreen);
        var ghost = new Rect(pointer.x - 95f, pointer.y - 22f, 190f, 44f);
        GUI.color = new Color(.012f, .018f, .030f, .94f);
        GUI.DrawTexture(ghost, whiteTexture);
        GUI.color = MusicFileAccent(file.type);
        DrawOutline(ghost, 2f);
        GUI.DrawTexture(new Rect(ghost.x, ghost.y, 4f, ghost.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(ghost.x + 12f, ghost.y + 3f,
            ghost.width - 24f, 18f), file.displayName, phoneNavStyle);
        GUI.Label(new Rect(ghost.x + 12f, ghost.y + 22f,
                ghost.width - 24f, 16f),
            SettingsText("拖到下方槽位", "DROP INTO A SLOT"), phoneNavStyle);
    }

    private static Vector2 CurrentAlchemyPointerScreen()
    {
        // Use the same IMGUI transform as the drop targets. Input.mousePosition
        // is Game View-relative in the Editor and can disagree after resizing
        // or when the renderer is hosted in an EditorWindow.
        if (Event.current != null)
            return GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
        var pointer = Input.mousePosition;
        return new Vector2(pointer.x, Screen.height - pointer.y);
    }

    private static Rect GuiRectToScreenRect(Rect rect)
    {
        var minimum = GUIUtility.GUIToScreenPoint(
            new Vector2(rect.xMin, rect.yMin));
        var maximum = GUIUtility.GUIToScreenPoint(
            new Vector2(rect.xMax, rect.yMax));
        return Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
    }

    private void DrawAlchemyMixControl(Rect rect)
    {
        DrawAlchemyPanel(rect, beatRose);
        var inputs = CurrentAlchemyInputs();
        var canMix = inputs.Count >= 2;
        GUI.Label(new Rect(rect.x + 18f, rect.y + 13f,
                rect.width - 36f, 24f),
            SettingsText($"已装入 {inputs.Count}/5 个文件",
                $"{inputs.Count}/5 FILES LOADED"), phoneButtonLabelStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 41f,
                rect.width - 36f, 35f),
            SettingsText("装入任意两个或更多文件即可混音。",
                "LOAD ANY TWO OR MORE FILES TO MIX."),
            phoneNavStyle);
        var mixButton = new Rect(rect.x + 18f, rect.y + 91f,
            rect.width - 36f, 60f);
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && canMix;
        if (UiButton(mixButton,
                SettingsText("开始混音", "START MIXING"),
                buttonStyle))
            BeginMixAlchemyRender(inputs);
        GUI.enabled = wasEnabled;
    }

    private void DrawAlchemyResult(Rect rect)
    {
        DrawAlchemyPanel(rect, acid);
        if (mixAlchemyRendering)
        {
            DrawMixAlchemyRenderAnimation(rect);
            return;
        }
        if (!HasPlayableAlchemyResult())
        {
            GUI.Label(new Rect(rect.x + 22f, rect.y + 44f,
                    rect.width - 44f, 70f),
                "EMPTY",
                phoneButtonLabelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 16f, rect.y + 8f,
            rect.width - 32f, 25f), "MIX COMPLETE", phoneButtonLabelStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 34f,
            rect.width - 32f, 22f), mixAlchemyResult.displayName, phoneNavStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 57f,
                rect.width - 32f, 22f),
            string.Join("  ·  ", mixAlchemyResult.tags), phoneNavStyle);

        var y = rect.y + 100f;
        var play = new Rect(rect.x + 16f, y, rect.width - 32f, 48f);
        if (UiButton(play, vocalSource != null && vocalSource.isPlaying
                ? "STOP" : "▶ PLAY", buttonStyle))
        {
            PlayAlchemyClick(vocalSource != null && vocalSource.isPlaying
                ? .82f : 1.04f);
            ToggleAlchemyResultPreview();
        }
    }

    private bool HasPlayableAlchemyResult()
    {
        return mixAlchemyResult != null &&
               mixAlchemyResult.type == MusicFileType.FullMix &&
               !string.IsNullOrWhiteSpace(mixAlchemyResult.id) &&
               mixAlchemyResult.clip != null;
    }

    private void DrawMixAlchemyRenderAnimation(Rect rect)
    {
        var progress = Mathf.Clamp01((Time.unscaledTime -
            mixAlchemyRenderStartedAt) / MixAlchemyRenderDuration);
        var phase = Mathf.Min(2, Mathf.FloorToInt(progress * 3f));
        var labels = new[]
        {
            SettingsText("拆分频段", "SPLITTING BANDS"),
            SettingsText("合并音轨", "COMBINING TRACKS"),
            SettingsText("离线渲染", "OFFLINE RENDER")
        };

        var pulse = .72f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7.5f)) * .28f;
        GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 9f,
            rect.width - 32f, 24f), "MIX ENGINE // PROCESSING", phoneButtonLabelStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 16f, rect.y + 35f,
                rect.width - 112f, 22f),
            $"0{phase + 1}/03  {labels[phase]}", phoneNavStyle);
        GUI.Label(new Rect(rect.xMax - 92f, rect.y + 35f, 76f, 22f),
            $"{Mathf.RoundToInt(progress * 100f):00}%", phoneNavStyle);

        var waveform = new Rect(rect.x + 16f, rect.y + 65f,
            rect.width - 32f, 50f);
        GUI.color = new Color(.025f, .035f, .046f, .98f);
        GUI.DrawTexture(waveform, whiteTexture);
        const int barCount = 28;
        var gap = 3f;
        var barWidth = (waveform.width - gap * (barCount + 1)) / barCount;
        for (var index = 0; index < barCount; index++)
        {
            var wave = Mathf.Abs(Mathf.Sin(index * 1.37f +
                Time.unscaledTime * (8f + phase * 2f)));
            var active = index / (float)(barCount - 1) <= progress;
            var height = 5f + wave * (waveform.height - 12f);
            GUI.color = active
                ? new Color(acid.r, acid.g, acid.b, .42f + wave * .48f)
                : new Color(.24f, .20f, .34f, .42f);
            GUI.DrawTexture(new Rect(waveform.x + gap + index * (barWidth + gap),
                waveform.center.y - height * .5f, barWidth, height), whiteTexture);
        }

        var track = new Rect(rect.x + 16f, rect.y + 130f,
            rect.width - 32f, 20f);
        GUI.color = new Color(.11f, .09f, .16f, 1f);
        GUI.DrawTexture(track, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(track.x + 2f, track.y + 2f,
            (track.width - 4f) * progress, track.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawAlchemyPanel(Rect rect, Color accentColor)
    {
        GUI.color = new Color(.010f, .008f, .020f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .58f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void PrepareMixAlchemySession()
    {
        EnsureFirstChapterMusicLibrary();
        if (mixAlchemySessionPrepared) return;
        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
            mixAlchemySlotIds[slot] = "";
        mixAlchemySessionPrepared = true;
        mixAlchemyResult = null;
    }

    private void CaptureCurrentBeatMusicFile()
    {
        if (beatSource == null || beatSource.clip == null) return;
        EnsureFirstChapterMusicLibrary();
        var existing = FindMusicFile(currentBeatMusicFileId);
        if (existing == null)
        {
            currentBeatMusicFileId = NewMusicFileId("beat");
            existing = new MusicFileData
            {
                id = currentBeatMusicFileId,
                type = MusicFileType.Beat,
                displayName = UniqueMusicFileName($"beat_{briefIndex + 1:00}.wav"),
                generation = 0
            };
            firstChapterMusicLibrary.Add(existing);
        }
        existing.clip = beatSource.clip;
        // Capturing a backing track is only provenance when that audio is
        // actually being saved, never merely because a FEAT task is active.
        var sourceFile = firstChapterMusicLibrary.Find(file =>
            file != null && file != existing && file.clip == existing.clip);
        existing.parentIds = sourceFile != null
            ? new List<string> { sourceFile.id } : new List<string>();
        existing.sourceFileIds = MusicFileProvenancePolicy.CollectSources(
            new[] { sourceFile }, FindMusicFile);
        existing.emoRapTraits = renderedEmoRapTraits.TryGetValue(existing.clip, out var renderedTraits)
            ? renderedTraits.Clone() : EmoRapBeatPolicy.ReadTraits(sourceFile ?? existing);
        existing.vocalEvidence = sourceFile != null ? EnsureMusicVocalEvidence(sourceFile).Clone()
            : new MusicVocalEvidence { version = 1 };
        existing.bpm = beatBpms[Mathf.Clamp(beatIndex, 0, beatBpms.Length - 1)];
        var hits = 0;
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            if (pattern[track, step]) hits++;
        existing.energy = Mathf.Clamp(35f + hits * 1.8f, 0f, 100f);
        existing.chaos = Mathf.Clamp(8f + Mathf.Abs(hits - 16) * 1.4f, 0f, 100f);
        existing.darkness = beatIndex == 0 ? 62f : 42f;
        existing.aggression = Mathf.Clamp(30f + hits * 2f, 0f, 100f);
        existing.weirdness = melodyInstrument >= 4 ? 68f : 18f;
        existing.tags = new List<string> { "beat", "offline" };
        if (melodyInstrument >= 4) existing.tags.Add("internet");
        existing.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(existing);
        if (BackboardBeatArrangementLocked)
        {
            // BACKBOARD is a complete instrumental whose editable pattern is
            // intentionally empty. Analyze its audio/metadata like any other
            // imported production instead of manufacturing a zero report.
            existing.beatProduction = null;
            existing.beatProduction = BeatProductionScoringPolicy.Analyze(
                new[] { existing });
        }
        else
            existing.beatProduction = AnalyzeCurrentPatternBeatProduction(
                existing.clip);
        WriteMusicFileClip(existing);
        SaveFirstChapterMusicLibrary();
    }

    private void CaptureCurrentVocalMusicFile()
    {
        var source = ActiveVocalClip();
        if (source == null) return;
        EnsureFirstChapterMusicLibrary();
        var existing = FindMusicFile(currentVocalMusicFileId);
        if (existing == null)
        {
            currentVocalMusicFileId = NewMusicFileId("vocal");
            existing = new MusicFileData
            {
                id = currentVocalMusicFileId,
                type = MusicFileType.Vocal,
                displayName = UniqueMusicFileName($"vocal_{briefIndex + 1:00}.wav"),
                generation = 0
            };
            firstChapterMusicLibrary.Add(existing);
        }
        existing.clip = source;
        existing.bpm = CurrentRecordingBackingBpm();
        existing.energy = Mathf.Clamp(Mathf.Max(38f, recordingEnergyScore), 0f, 100f);
        existing.chaos = vocalIsFallback ? 48f : 18f;
        existing.aggression = Mathf.Clamp(35f + flowScore * .55f, 0f, 100f);
        existing.vocalDensity = source.length > .1f
            ? Mathf.Clamp((lyrics ?? "").Length / source.length * 2.4f, 0f, 100f)
            : 0f;
        existing.lyricTranscript = transcribedLyrics ?? "";
        existing.lyricDraft = lyrics ?? "";
        existing.lyricTaskIndex = briefIndex;
        existing.vocalEvidence = CaptureVocalEvidence(existing.id);
        existing.tags = new List<string> { "vocal", "rap" };
        if (vocalIsFallback) existing.tags.Add("weird");
        existing.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(existing);
        WriteMusicFileClip(existing);
        SaveFirstChapterMusicLibrary();
    }

    private void SyncTranscriptToCapturedVocalFile()
    {
        var file = FindMusicFile(transcribingVocalMusicFileId);
        if (file == null || file.type != MusicFileType.Vocal) return;
        file.lyricTranscript = transcribedLyrics ?? "";
        // The draft/task were captured when this take was saved; recognition
        // must not replace them with a later session's notebook.
        var evidence = EnsureMusicVocalEvidence(file);
        foreach (var take in evidence.takes)
        {
            take.transcript = file.lyricTranscript;
            take.accuracyAvailable = !string.IsNullOrWhiteSpace(take.draft) &&
                !string.IsNullOrWhiteSpace(take.transcript);
            take.accuracy = take.accuracyAvailable ? TextSimilarityScore(take.draft, take.transcript) : 0;
            if (currentVocalMusicFileId == file.id && file.clip == ActiveVocalClip() && stage != Stage.Release)
            {
                take.flow = recordingFlowScore;
                take.overall = RecordingDnaOverall();
                take.rhymeHits = flowRhymeHits;
                take.rhymeAccuracy = flowRhymeAccuracy;
            }
        }
        SyncVocalEvidenceToDescendants(file);
        SaveFirstChapterMusicLibrary();
    }

    private void BeginMixAlchemyRender(List<MusicFileData> inputs)
    {
        if (mixAlchemyRendering || inputs == null) return;
        StopAlchemySourcePreview();
        for (var index = 0; index < inputs.Count; index++)
            EnsureMusicFileClip(inputs[index]);
        inputs.RemoveAll(file => file == null || file.clip == null);
        if (inputs.Count < 2)
        {
            PlayAlchemyClick(.72f);
            status = SettingsText("至少需要两个可读取的音频文件",
                "AT LEAST TWO READABLE AUDIO FILES ARE REQUIRED");
            return;
        }

        mixAlchemyPendingInputIds.Clear();
        mixAlchemyPendingInputIds.AddRange(inputs.Select(file => file.id));
        mixAlchemyRendering = true;
        mixAlchemyRenderStartedAt = Time.unscaledTime;
        mixAlchemyRenderCue = 0;
        mixAlchemyResult = null;
        PlayMixAlchemyProcessSfx(false);
        status = SettingsText("Mixer 正在拆分频段并合并音轨……",
            "MIXER IS SPLITTING BANDS AND COMBINING TRACKS...");
    }

    private void UpdateMixAlchemyRenderProcess()
    {
        if (!mixAlchemyRendering) return;
        var progress = Mathf.Clamp01((Time.unscaledTime -
            mixAlchemyRenderStartedAt) / MixAlchemyRenderDuration);
        var cue = Mathf.Min(6, Mathf.FloorToInt(progress * 7f));
        if (cue > mixAlchemyRenderCue)
        {
            mixAlchemyRenderCue = cue;
            PlayReleaseSfx(releaseTickClip, .76f + cue * .075f, .24f);
        }
        if (progress < 1f) return;

        mixAlchemyRendering = false;
        var inputs = mixAlchemyPendingInputIds
            .Select(FindMusicFile)
            .Where(file => file != null)
            .ToList();
        mixAlchemyPendingInputIds.Clear();
        RenderMixAlchemyResult(inputs);
    }

    private void PlayAlchemyClick(float pitch)
    {
        StopUiButtonSfxLayer();
        PlayReleaseSfx(releaseTickClip, pitch, .34f);
    }

    private void PlayMixDesktopDropSfx(bool trash)
    {
        // Dedicated, cached clips make drop feedback independent of the release
        // tick's initialization and of music/source-preview playback.
        if (trash && mixDesktopTrashDropClip == null)
            mixDesktopTrashDropClip = BuildMixDesktopDropSfx(true);
        // Hot reload can retain the old synthesized clip in an open session.
        if (!trash && (mixDesktopSlotDropClip == null ||
            mixDesktopSlotDropClip.name != "Mixer Slot Drop - Soft Tap"))
            mixDesktopSlotDropClip = BuildMixDesktopDropSfx(false);
        if (mixDesktopDropSfxSource == null)
            mixDesktopDropSfxSource = gameObject.AddComponent<AudioSource>();
        StopUiButtonSfxLayer();
        if (releaseSfxSource != null) releaseSfxSource.Stop();
        mixDesktopDropSfxSource.Stop();
        mixDesktopDropSfxSource.enabled = true;
        mixDesktopDropSfxSource.mute = false;
        mixDesktopDropSfxSource.playOnAwake = false;
        mixDesktopDropSfxSource.loop = false;
        mixDesktopDropSfxSource.spatialBlend = 0f;
        mixDesktopDropSfxSource.ignoreListenerPause = true;
        mixDesktopDropSfxSource.priority = 8;
        mixDesktopDropSfxSource.pitch = 1f;
        mixDesktopDropSfxSource.volume = trash ? .76f : .52f;
        mixDesktopDropSfxSource.clip = trash ? mixDesktopTrashDropClip : mixDesktopSlotDropClip;
        // Inactive editor fixtures can inspect routing without emitting warnings.
        if (mixDesktopDropSfxSource.gameObject.activeInHierarchy)
            mixDesktopDropSfxSource.Play();
    }

    private static AudioClip BuildMixDesktopDropSfx(bool trash)
    {
        if (!trash) return BuildMixDesktopSlotDropSfx();
        const int sampleRate = 44100;
        const float duration = .24f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        var phase = 0f;
        for (var i = 0; i < samples.Length; i++)
        {
            var time = i / (float)sampleRate;
            var progress = i / (float)(samples.Length - 1);
            // Keep the existing descending trash cue unchanged.
            var frequency = Mathf.Lerp(780f, 180f, progress);
            phase += frequency * Mathf.PI * 2f / sampleRate;
            var attack = Mathf.SmoothStep(0f, 1f, time / .005f);
            var release = Mathf.SmoothStep(0f, 1f, (samples.Length - 1 - i) / (sampleRate * .025f));
            var tone = (Mathf.Sin(phase) + .14f * Mathf.Sin(phase * 2f)) / 1.14f;
            samples[i] = tone * attack * release * Mathf.Exp(-time * 4f) * .44f;
        }
        var clip = AudioClip.Create("Mixer Trash Drop",
            samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildMixDesktopSlotDropSfx()
    {
        const int sampleRate = 44100;
        const float duration = .075f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        var random = new System.Random(7319);
        var softenedNoise = 0f;
        for (var i = 0; i < samples.Length; i++)
        {
            var time = i / (float)sampleRate;
            var attack = Mathf.SmoothStep(0f, 1f, time / .0015f);
            var release = Mathf.SmoothStep(0f, 1f,
                (samples.Length - 1 - i) / (sampleRate * .012f));
            softenedNoise = Mathf.Lerp(softenedNoise,
                (float)random.NextDouble() * 2f - 1f, .16f);
            // A damped contact sound: brief low body and a soft surface tick.
            // Fixed frequencies, no rising chirp, ringing tail or reverb.
            var body = Mathf.Sin(time * 240f * Mathf.PI * 2f) * Mathf.Exp(-time * 100f) * .32f;
            var tick = Mathf.Sin(time * 1240f * Mathf.PI * 2f) * Mathf.Exp(-time * 150f) * .09f;
            var texture = softenedNoise * Mathf.Exp(-time * 190f) * .12f;
            samples[i] = (body + tick + texture) * attack * release;
        }
        var clip = AudioClip.Create("Mixer Slot Drop - Soft Tap", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayMixAlchemyProcessSfx(bool complete)
    {
        if (complete)
        {
            // Use one short, deterministic confirmation instead of the legacy
            // scrambled MP3 / four-strike fallback. Stop the process tick tail
            // before the result lands so the two cues cannot collide.
            StopUiButtonSfxLayer();
            if (releaseSfxSource != null) releaseSfxSource.Stop();
            if (mixAlchemyCompleteSfxClip == null)
                mixAlchemyCompleteSfxClip = BuildMixAlchemyProcessSfx(true);
            if (mixAlchemyCompleteSfxSource == null)
                mixAlchemyCompleteSfxSource = gameObject.AddComponent<AudioSource>();
            mixAlchemyCompleteSfxSource.Stop();
            mixAlchemyCompleteSfxSource.enabled = true;
            mixAlchemyCompleteSfxSource.mute = false;
            mixAlchemyCompleteSfxSource.playOnAwake = false;
            mixAlchemyCompleteSfxSource.loop = false;
            mixAlchemyCompleteSfxSource.spatialBlend = 0f;
            mixAlchemyCompleteSfxSource.ignoreListenerPause = true;
            mixAlchemyCompleteSfxSource.priority = 8;
            mixAlchemyCompleteSfxSource.pitch = 1f;
            mixAlchemyCompleteSfxSource.volume = .64f;
            mixAlchemyCompleteSfxSource.PlayOneShot(mixAlchemyCompleteSfxClip);
            return;
        }

        if (mixAlchemyStartSfxClip == null)
            mixAlchemyStartSfxClip = BuildMixAlchemyProcessSfx(false);
        PlayReleaseSfx(mixAlchemyStartSfxClip, 1f, .76f);
    }

    private static AudioClip BuildMixAlchemyProcessSfx(bool complete)
    {
        if (complete) return BuildMixAlchemyCompletionSfx();
        const int sampleRate = 22050;
        const float duration = .58f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        var filteredNoise = 0f;
        var random = new System.Random(4177);

        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (float)sampleRate;
            var progress = index / (float)sampleCount;
            var attack = Mathf.Clamp01(time / .012f);
            var release = Mathf.Pow(Mathf.Clamp01(1f - progress), 1.5f);
            // Preserve the existing start cue; only the completion changes.
            var sweep = Mathf.Lerp(105f, 760f,
                Mathf.SmoothStep(0f, 1f, progress));
            var square = Mathf.Sin(time * sweep * Mathf.PI * 2f) >= 0f
                ? 1f : -1f;
            var noise = (float)(random.NextDouble() * 2.0 - 1.0);
            filteredNoise += (noise - filteredNoise) * .09f;
            var pulse = Mathf.Sin(time * 18f * Mathf.PI * 2f) > .15f
                ? 1f : .28f;
            var signal = (Mathf.Sin(time * sweep * Mathf.PI * 2f) * .55f +
                          square * .16f + filteredNoise * .22f) * pulse;

            samples[index] = signal * attack * release * .48f;
        }

        var clip = AudioClip.Create("Mixer Process Start SFX",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildMixAlchemyCompletionSfx()
    {
        const int sampleRate = 44100;
        const float duration = .40f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        for (var index = 0; index < samples.Length; index++)
        {
            var time = index / (float)sampleRate;
            // Two warm notes a perfect fifth apart, with overlapping natural
            // decays. No noise, detuning, pitch sweep or hard envelope resets.
            var first = MixCompletionNote(time, 523.251f, .24f);
            var second = MixCompletionNote(time - .10f, 784.0f, .30f);
            var fadeOut = Mathf.SmoothStep(0f, 1f,
                (samples.Length - 1 - index) / (sampleRate * .06f));
            samples[index] = (first * .30f + second * .34f) * fadeOut;
        }
        var clip = AudioClip.Create("Mixer Complete - Soft Double Chime",
            samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float MixCompletionNote(float time, float frequency,
        float duration)
    {
        if (time <= 0f || time >= duration) return 0f;
        var attack = Mathf.SmoothStep(0f, 1f, time / .012f);
        var release = Mathf.SmoothStep(0f, 1f, (duration - time) / .08f);
        var phase = time * frequency * Mathf.PI * 2f;
        return (Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * .08f) *
               attack * release * Mathf.Exp(-time * 11f);
    }

    private void CancelMixAlchemyRender()
    {
        mixAlchemyRendering = false;
        mixAlchemyRenderCue = 0;
        mixAlchemyPendingInputIds.Clear();
    }

    private void RenderMixAlchemyResult(List<MusicFileData> inputs)
    {
        StopAlchemySourcePreview();
        for (var index = 0; index < inputs.Count; index++)
            EnsureMusicFileClip(inputs[index]);
        inputs.RemoveAll(file => file == null || file.clip == null);
        if (inputs.Count < 2)
        {
            status = SettingsText("至少需要两个可读取的音频文件",
                "AT LEAST TWO READABLE AUDIO FILES ARE REQUIRED");
            return;
        }

        mixAlchemyVariation++;
        var seed = Environment.TickCount ^ mixAlchemyVariation * 7919;
        var analysis = MixAlchemyPolicy.Analyze(inputs, seed);
        var clip = AudioMixProcessor.Render(inputs, analysis, seed);
        if (clip == null)
        {
            status = SettingsText("离线混音失败 · 请更换素材组合",
                "OFFLINE MIX FAILED · TRY ANOTHER COMBINATION");
            return;
        }

        var id = NewMusicFileId("mix");
        var inheritedTranscripts = inputs
            .Select(file => ResolveMusicFileLyrics(file, true))
            .Where(value => !string.IsNullOrWhiteSpace(value));
        var inheritedDrafts = inputs
            .Select(file => ResolveMusicFileLyrics(file, false))
            .Where(value => !string.IsNullOrWhiteSpace(value));
        var inheritedTaskIndex = inputs
            .Select(ResolveMusicFileLyricTaskIndex)
            .Where(index => index >= 0)
            .DefaultIfEmpty(-1)
            .First();
        mixAlchemyResult = new MusicFileData
        {
            id = id,
            displayName = UniqueMusicFileName(
                GameLocalization.LocalizeGeneratedMixFileName(
                    CurrentUiLanguage(), analysis.fileName)),
            type = MusicFileType.FullMix,
            bpm = inputs[analysis.anchorIndex].bpm,
            energy = analysis.energy,
            chaos = analysis.chaos,
            weirdness = analysis.chaos,
            aggression = analysis.energy,
            generation = analysis.generation,
            genes = analysis.genes.Select(gene => gene.Clone()).ToList(),
            parentIds = new List<string>(analysis.parentIds),
            sourceFileIds = MusicFileProvenancePolicy.CollectSources(inputs,
                FindMusicFile),
            mixQuality = analysis.quality,
            mixArchetype = analysis.archetype,
            beatProduction = BuildBeatProductionScore(inputs),
            emoRapTraits = EmoRapBeatPolicy.Inherit(inputs, analysis),
            vocalEvidence = BuildMixedVocalEvidence(inputs),
            tags = new List<string>(analysis.resultTags),
            lyricTranscript = string.Join("\n", inheritedTranscripts),
            lyricDraft = string.Join("\n", inheritedDrafts),
            lyricTaskIndex = inheritedTaskIndex,
            clip = clip
        };
        WriteMusicFileClip(mixAlchemyResult);
        BeginMusicFileNaming(mixAlchemyResult, 3);
        PlayMixAlchemyProcessSfx(true);
    }

    private void SaveAlchemyResult()
    {
        if (mixAlchemyResult == null) return;
        if (FindMusicFile(mixAlchemyResult.id) == null)
            firstChapterMusicLibrary.Add(mixAlchemyResult);
        EnsureMusicFileAlbumCover(mixAlchemyResult);
        SaveFirstChapterMusicLibrary();
        status = SettingsText($"已保存到文件库 · {mixAlchemyResult.displayName}",
            $"SAVED TO LIBRARY · {mixAlchemyResult.displayName}");
        RequireMusicLibraryCapacity(MusicFileType.FullMix);
    }

    private void ThrowAlchemyResultBackIn()
    {
        if (!HasPlayableAlchemyResult()) return;
        SaveAlchemyResult();
        var id = mixAlchemyResult.id;
        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
            mixAlchemySlotIds[slot] = "";
        mixAlchemySlotIds[0] = id;
        mixAlchemyResult = null;
        status = SettingsText("新 Mix 已放回槽位 01 · 再加一个素材继续套娃",
            "THE NEW MIX IS IN SLOT 01 · ADD ANOTHER FILE TO KEEP STACKING");
    }

    private void ToggleAlchemyResultPreview()
    {
        if (mixAlchemyResult?.clip == null || vocalSource == null) return;
        mixAlchemyPreviewFileId = "";
        if (vocalSource.isPlaying && vocalSource.clip == mixAlchemyResult.clip)
        {
            vocalSource.Stop();
            return;
        }
        if (beatSource != null) beatSource.Stop();
        vocalSource.Stop();
        vocalSource.clip = mixAlchemyResult.clip;
        vocalSource.volume = 1f;
        vocalSource.pitch = 1f;
        vocalSource.time = 0f;
        vocalSource.Play();
    }

    private void OpenReleaseTerminalForMix(MusicFileData file)
    {
        RememberVisibleLegacyRelease();
        // Task release is the default route. The player can still switch to
        // Free Release, but never has to clear an extra route-selection gate.
        selectedReleaseMusicFileId = "";
        releaseRouteSelection = 0;
        freeSessionMode = false;
        releaseMixPickerScroll = Vector2.zero;
        releaseGeneration++;
        aiGenerating = false;
        releaseUploadPending = true;
        releaseSequenceStartedAt = -100f;
        releaseSequenceCueMask = 0;
        releaseVisibleCommentCount = 0;
        releaseScoreAcknowledged = false;
        releaseResultAcknowledged = false;
        stage = Stage.Release;
        status = SettingsText("已默认选择发行任务曲 · 请选择混音成品",
            "TASK RELEASE SELECTED BY DEFAULT · CHOOSE A MIXED MASTER");
    }

    private void PrepareReleaseTerminalFromLibrary()
    {
        EnsureFirstChapterMusicLibrary();
        // The release terminal must never silently choose the newest master.
        // Route and song selection both belong to the player.
        OpenReleaseTerminalForMix(null);
    }

    private MusicFileData SelectedReleaseMusicFile()
    {
        var file = FindMusicFile(selectedReleaseMusicFileId);
        if (file != null) EnsureMusicFileClip(file);
        return file;
    }

    private string ResolveMusicFileLyrics(MusicFileData file,
        bool transcript)
    {
        return ResolveMusicFileLyrics(file, transcript, new HashSet<string>());
    }

    private string ResolveMusicFileLyrics(MusicFileData file, bool transcript,
        HashSet<string> visited)
    {
        if (file == null || !visited.Add(file.id ?? "")) return "";
        var direct = transcript ? file.lyricTranscript : file.lyricDraft;
        if (file.vocalEvidence != null)
        {
            var savedText = VocalEvidenceText(file.vocalEvidence, transcript);
            if (!string.IsNullOrWhiteSpace(savedText)) return savedText;
        }
        if (!string.IsNullOrWhiteSpace(direct)) return direct;
        if (file.parentIds == null || file.parentIds.Count == 0) return "";
        return string.Join("\n", file.parentIds
            .Select(FindMusicFile)
            .Select(parent => ResolveMusicFileLyrics(parent, transcript, visited))
            .Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private int ResolveMusicFileLyricTaskIndex(MusicFileData file)
    {
        return ResolveMusicFileLyricTaskIndex(file, new HashSet<string>());
    }

    private int ResolveMusicFileLyricTaskIndex(MusicFileData file,
        HashSet<string> visited)
    {
        if (file == null || !visited.Add(file.id ?? "")) return -1;
        if (file.lyricTaskIndex >= 0) return file.lyricTaskIndex;
        if (file.parentIds == null) return -1;
        for (var index = 0; index < file.parentIds.Count; index++)
        {
            var inherited = ResolveMusicFileLyricTaskIndex(
                FindMusicFile(file.parentIds[index]), visited);
            if (inherited >= 0) return inherited;
        }
        return -1;
    }

    private List<MusicFileData> CurrentAlchemyInputs()
    {
        var result = new List<MusicFileData>();
        foreach (var id in mixAlchemySlotIds)
        {
            var file = FindMusicFile(id);
            if (file != null) result.Add(file);
        }
        return result;
    }

    private void ToggleAlchemySourcePreview(MusicFileData file)
    {
        if (file == null || vocalSource == null) return;
        EnsureMusicFileClip(file);
        if (file.clip == null)
        {
            status = SettingsText("这个音频文件暂时无法读取",
                "THIS AUDIO FILE COULD NOT BE LOADED");
            return;
        }
        if (mixAlchemyPreviewFileId == file.id && vocalSource.isPlaying &&
            vocalSource.clip == file.clip)
        {
            StopAlchemySourcePreview();
            status = SettingsText("素材试听已停止", "SOURCE PREVIEW STOPPED");
            return;
        }

        beatSource.Stop();
        vocalSource.Stop();
        vocalSource.clip = file.clip;
        vocalSource.loop = file.type == MusicFileType.Beat ||
                           file.type == MusicFileType.FullMix;
        vocalSource.volume = .88f;
        vocalSource.pitch = 1f;
        vocalSource.time = 0f;
        vocalSource.Play();
        mixAlchemyPreviewFileId = file.id;
        status = SettingsText($"正在试听 · {file.displayName}",
            $"PREVIEWING · {file.displayName}");
    }

    private void StopAlchemySourcePreview()
    {
        if (vocalSource != null && !string.IsNullOrEmpty(mixAlchemyPreviewFileId))
        {
            vocalSource.Stop();
            if (vocalSource.clip != null) vocalSource.time = 0f;
            vocalSource.loop = false;
        }
        mixAlchemyPreviewFileId = "";
    }

    private static bool IsStoreMixerBeatIndex(int storeIndex)
    {
        return storeIndex >= StoreMixerBeatStartIndex &&
               storeIndex < StoreMixerBeatStartIndex + StoreMixerBeatCount;
    }

    private AudioClip LoadStoreMixerBeatClip(int storeIndex)
    {
        if (!IsStoreMixerBeatIndex(storeIndex)) return null;
        var slot = storeIndex - StoreMixerBeatStartIndex;
        if (storeMixerBeatClips[slot] != null)
            return storeMixerBeatClips[slot];
        var resourcePath = storeMixerBeatResources[slot];
        var clip = LoadStoreMixerBeatAsset(resourcePath);
        var ownsClip = false;
        var companionPath = StoreMixerBeatCompanionResource(slot);
        if (!string.IsNullOrEmpty(companionPath))
        {
            var companion = LoadStoreMixerBeatAsset(companionPath);
            // An Organic Session product represents the advertised two-stem
            // composition. Never silently preview or sell only half the kit.
            if (clip == null || companion == null) return null;
            clip = MixStoreBeatStems(clip, companion,
                storeMixerBeatFileNames[slot]);
            ownsClip = clip != null;
        }

        var normalized = NormalizeQuietStoreBeat(clip, out var ownsNormalized);
        if (ownsClip && normalized != clip && clip != null) Destroy(clip);
        storeMixerBeatClips[slot] = normalized;
        storeMixerBeatClipOwned[slot] = ownsClip || ownsNormalized;
        return storeMixerBeatClips[slot];
    }

    private static AudioClip LoadStoreMixerBeatAsset(string resourcePath)
    {
        var clip = Resources.Load<AudioClip>(resourcePath);
#if UNITY_EDITOR
        if (clip == null)
        {
            var extensions = new[] { ".wav", ".mp3", ".aiff", ".ogg" };
            for (var index = 0; index < extensions.Length && clip == null; index++)
                clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                    $"Assets/Resources/{resourcePath}{extensions[index]}");
        }
#endif
        return clip;
    }

    private static string StoreMixerBeatCompanionResource(int slot)
    {
        switch (slot)
        {
            case 19:
                return "Audio/StoreBeats/OrganicHipHopSessions/" +
                       "SS_ohhs_78_keys_loop_soulboi_piano1_d";
            case 20:
                return "Audio/StoreBeats/OrganicHipHopSessions/" +
                       "SS_ohhs_86_guitar_loop_promise_guitar1_c";
            case 21:
                return "Audio/StoreBeats/OrganicHipHopSessions/" +
                       "SS_ohhs_86_music_loop_loose_bass_&_guitar_d";
            case 22:
                return "Audio/StoreBeats/OrganicHipHopSessions/" +
                       "SS_ohhs_80_synth_loop_galaxy_synth1_a";
            default:
                return null;
        }
    }

    private static AudioClip MixStoreBeatStems(AudioClip drums,
        AudioClip music, string clipName)
    {
        if (drums == null || music == null || drums.samples <= 0 ||
            music.samples <= 0) return null;
        var sampleRate = Mathf.Max(drums.frequency, music.frequency);
        var channels = Mathf.Clamp(Mathf.Max(drums.channels, music.channels), 1, 2);
        var duration = Mathf.Max(drums.length, music.length);
        var frameCount = Mathf.Max(1, Mathf.CeilToInt(duration * sampleRate));
        var drumSamples = new float[drums.samples * drums.channels];
        var musicSamples = new float[music.samples * music.channels];
        if (!drums.GetData(drumSamples, 0) || !music.GetData(musicSamples, 0))
            return null;

        var output = new float[frameCount * channels];
        var peak = .0001f;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var time = frame / (double)sampleRate;
            for (var channel = 0; channel < channels; channel++)
            {
                var value = StoreStemSampleAt(drums, drumSamples, time, channel) * .78f +
                            StoreStemSampleAt(music, musicSamples, time, channel) * .78f;
                output[frame * channels + channel] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }
        }
        var gain = peak > .90f ? .90f / peak : 1f;
        if (gain < 1f)
            for (var index = 0; index < output.Length; index++)
                output[index] *= gain;

        var result = AudioClip.Create(clipName, frameCount, channels,
            sampleRate, false);
        if (result.SetData(output, 0))
        {
            result.hideFlags = HideFlags.DontSave;
            return result;
        }
        Destroy(result);
        return null;
    }

    private static float StoreStemSampleAt(AudioClip clip, float[] samples,
        double time, int outputChannel)
    {
        if (time < 0d || time >= clip.length) return 0f;
        var position = time * clip.frequency;
        var firstFrame = Math.Min((int)position, clip.samples - 1);
        var secondFrame = Math.Min(firstFrame + 1, clip.samples - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = clip.channels == 1 ? 0 : outputChannel % clip.channels;
        var first = samples[firstFrame * clip.channels + sourceChannel];
        var second = samples[secondFrame * clip.channels + sourceChannel];
        return Mathf.Lerp(first, second, blend);
    }

    private static AudioClip NormalizeQuietStoreBeat(AudioClip source,
        out bool ownsResult)
    {
        ownsResult = false;
        if (source == null || source.samples <= 0 || source.channels <= 0)
            return source;

        var samples = new float[source.samples * source.channels];
        if (!source.GetData(samples, 0)) return source;
        var peak = 0f;
        for (var index = 0; index < samples.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));

        // Imported store tracks already near normal listening level are left
        // untouched. NIGHT CRATE 01 peaks around .30 (-10.5 dB), so bringing
        // quiet sources to .90 makes the preview audible without clipping.
        if (peak <= .0001f || peak >= .50f) return source;
        var gain = Mathf.Min(4f, .90f / peak);
        for (var index = 0; index < samples.Length; index++)
            samples[index] = Mathf.Clamp(samples[index] * gain, -.95f, .95f);

        var normalized = AudioClip.Create(
            $"{source.name} (Store Level Matched)", source.samples,
            source.channels, source.frequency, false);
        if (!normalized.SetData(samples, 0))
        {
            Destroy(normalized);
            return source;
        }
        normalized.hideFlags = HideFlags.DontSave;
        ownsResult = true;
        return normalized;
    }

    private void RegisterPurchasedStoreMixerBeat(int storeIndex)
    {
        if (!IsStoreMixerBeatIndex(storeIndex)) return;
        EnsureFirstChapterMusicLibrary();
        RegisterPurchasedStoreMixerBeatLoaded(storeIndex);
        RequireMusicLibraryCapacity(MusicFileType.Beat);
    }

    private bool RegisterPurchasedStoreMixerBeatLoaded(int storeIndex)
    {
        if (!IsStoreMixerBeatIndex(storeIndex)) return false;
        var slot = storeIndex - StoreMixerBeatStartIndex;
        var id = $"store_mixer_beat_{slot + 1:00}";
        var file = FindMusicFile(id);
        var added = file == null;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = id,
                type = MusicFileType.Beat,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        file.displayName = storeMixerBeatFileNames[slot];
        file.bpm = storeMixerBeatBpms[slot];
        var storeBeatKey = StoreMixerBeatKey(slot);
        if (!string.IsNullOrEmpty(storeBeatKey)) file.key = storeBeatKey;
        file.energy = new[]
            { 82f, 68f, 90f, 74f, 86f, 78f, 80f, 76f, 74f,
              88f, 74f, 60f, 66f, 70f, 62f, 84f, 92f, 78f, 64f,
              58f, 64f, 56f, 52f }[slot];
        file.chaos = new[]
            { 22f, 15f, 30f, 18f, 28f, 20f, 22f, 18f, 16f,
              26f, 16f, 10f, 18f, 22f, 12f, 20f, 24f, 20f, 14f,
              8f, 10f, 20f, 12f }[slot];
        file.darkness = new[]
            { 68f, 38f, 54f, 72f, 58f, 48f, 52f, 62f, 66f,
              54f, 66f, 48f, 58f, 62f, 72f, 46f, 50f, 68f, 64f,
              38f, 44f, 56f, 48f }[slot];
        file.aggression = new[]
            { 76f, 52f, 84f, 62f, 82f, 72f, 74f, 68f, 64f,
              80f, 64f, 52f, 66f, 70f, 58f, 78f, 88f, 74f, 60f,
              42f, 48f, 38f, 34f }[slot];
        file.tags = slot >= 19
            ? new List<string> { "beat", "organic", "hip-hop", "stem-kit" }
            : new List<string> { "beat" };
        file.clip = LoadStoreMixerBeatClip(storeIndex) ?? file.clip;
        file.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(file);
        file.beatProduction = BeatProductionScoringPolicy.Analyze(
            new[] { file });
        var needsAudioCopy = file.clip != null &&
                             (string.IsNullOrWhiteSpace(file.audioPath) ||
                              !File.Exists(file.audioPath));
        if (needsAudioCopy) WriteMusicFileClip(file);
        if (added || needsAudioCopy) SaveFirstChapterMusicLibrary();
        return added;
    }

    private static string StoreMixerBeatKey(int slot)
    {
        switch (slot)
        {
            case 19: return "D minor";
            case 20: return "C minor";
            case 21: return "D minor";
            case 22: return "A minor";
            default: return "";
        }
    }

    private void SyncPurchasedStoreMixerBeats()
    {
        var removedLockedBeat = false;
        for (var slot = 0; slot < StoreMixerBeatCount; slot++)
        {
            var storeIndex = StoreMixerBeatStartIndex + slot;
            if (storeIndex != DuplicateCrateDrop09StoreIndex &&
                storeIndex < storePurchased.Length && storePurchased[storeIndex])
            {
                RegisterPurchasedStoreMixerBeatLoaded(storeIndex);
                continue;
            }

            var lockedId = $"store_mixer_beat_{slot + 1:00}";
            removedLockedBeat |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null && file.id == lockedId) > 0;
        }
        if (removedLockedBeat) SaveFirstChapterMusicLibrary();
    }

    private void FinishBeatDocumentSave()
    {
        var file = FindMusicFile(currentBeatMusicFileId);
        if (file == null) return;
        BeginMusicFileNaming(file, 1);
    }

    private void FinishVocalDocumentSave()
    {
        var file = FindMusicFile(currentVocalMusicFileId);
        if (file == null) return;
        // Returning to the studio is a hard boundary for the recording
        // machine. Stop both halves of the take so the backing beat cannot
        // leak into the hub after the vocal has been saved.
        if (beatSource != null)
        {
            beatSource.Stop();
            if (beatSource.clip != null) beatSource.time = 0f;
        }
        if (vocalSource != null)
        {
            vocalSource.Stop();
            if (vocalSource.clip != null) vocalSource.time = 0f;
        }
        StopMicrophoneInput();
        BeginMusicFileNaming(file, 2);
    }

    private bool MusicFileNamingOpen()
    {
        return pendingMusicFileNameTarget != null &&
               pendingMusicFileNameContext > 0;
    }

    private void BeginMusicFileNaming(MusicFileData file, int context)
    {
        if (file == null) return;
        if (context == 3)
            file.displayName = UniqueMusicFileName(
                GameLocalization.LocalizeGeneratedMixFileName(
                    CurrentUiLanguage(), file.displayName), file.id);
        pendingMusicFileNameTarget = file;
        pendingMusicFileNameContext = context;
        pendingMusicFileNameInput = Path.GetFileNameWithoutExtension(
            file.displayName ?? "");
        pendingMusicFileNameFocus = true;
        status = context == 1
            ? SettingsText("BEAT 已完成 · 请为作品命名",
                "BEAT COMPLETE · NAME YOUR FILE")
            : context == 2
                ? SettingsText("人声已录制 · 请为 Take 命名",
                    "VOCAL RECORDED · NAME YOUR TAKE")
                : SettingsText("混音已完成 · 请为成品命名",
                    "MIX COMPLETE · NAME YOUR MASTER");
    }

    private void DrawMusicFileNamingModal()
    {
        if (!MusicFileNamingOpen()) return;
        GUI.enabled = true;
        GUI.color = new Color(.001f, .002f, .007f, .92f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = new Rect(255f, 205f, 670f, 300f);
        DrawBeatChassisPanel(panel, true);
        GUI.color = new Color(.006f, .008f, .017f, .99f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 12f,
            panel.width - 24f, panel.height - 24f), whiteTexture);
        GUI.color = Color.white;

        var typeLabel = pendingMusicFileNameContext == 1
            ? SettingsText("BEAT 作品", "BEAT FILE")
            : pendingMusicFileNameContext == 2
                ? SettingsText("人声录音", "VOCAL TAKE")
                : SettingsText("混音成品", "MIXED MASTER");
        GUI.Label(new Rect(panel.x + 38f, panel.y + 32f,
                panel.width - 76f, 36f),
            SettingsText($"命名 // {typeLabel}", $"NAME // {typeLabel}"),
            beatHeaderStyle);
        GUI.Label(new Rect(panel.x + 40f, panel.y + 76f,
                panel.width - 80f, 25f),
            SettingsText("名称会显示在作品文档中（无需输入 .wav）",
                "THIS NAME WILL APPEAR IN PROJECT FILES (.WAV IS ADDED AUTOMATICALLY)"),
            phoneNavStyle);

        var field = new Rect(panel.x + 40f, panel.y + 116f,
            panel.width - 80f, 58f);
        GUI.color = new Color(.002f, .009f, .015f, .99f);
        GUI.DrawTexture(field, whiteTexture);
        GUI.color = beatIce;
        DrawOutline(field, 2f);
        GUI.color = Color.white;
        var inputStyle = new GUIStyle(GUI.skin.textField)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(16, 16, 9, 9),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        inputStyle.normal.background = null;
        inputStyle.hover.background = null;
        inputStyle.active.background = null;
        inputStyle.focused.background = null;
        inputStyle.normal.textColor = Color.white;
        inputStyle.hover.textColor = Color.white;
        inputStyle.active.textColor = Color.white;
        inputStyle.focused.textColor = Color.white;
        GUI.SetNextControlName("MusicFileNameField");
        pendingMusicFileNameInput = GUI.TextField(field,
            pendingMusicFileNameInput ?? "", 40, inputStyle);
        if (pendingMusicFileNameFocus)
        {
            GUI.FocusControl("MusicFileNameField");
            pendingMusicFileNameFocus = false;
        }

        var useDefault = MusicFileNamingButtonRect(panel, true);
        var confirm = MusicFileNamingButtonRect(panel, false);
        var defaultLabel = SettingsText("使用默认名称", "USE DEFAULT NAME");
        var confirmLabel = SettingsText("确认名称", "CONFIRM NAME");
        if (UiButton(useDefault, defaultLabel,
                MusicFileNamingButtonStyle(useDefault, defaultLabel)))
            CommitMusicFileName(true);
        if (UiButton(confirm, confirmLabel,
                MusicFileNamingButtonStyle(confirm, confirmLabel)))
            CommitMusicFileName(false);

        if (MusicFileNamingOpen() && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitMusicFileName(false);
            Event.current.Use();
        }
        GUI.color = Color.white;
    }

    private static Rect MusicFileNamingButtonRect(Rect panel, bool useDefault)
    {
        return new Rect(useDefault ? panel.x + 40f : panel.xMax - 300f,
            panel.y + 205f, 260f, 55f);
    }

    private GUIStyle MusicFileNamingButtonStyle(Rect rect, string label)
    {
        var style = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        var content = new GUIContent(label);
        // CalcSize includes padding: the whole caption must fit between the
        // button's insets, not just inside its outer bounds.
        while (style.fontSize > 12 &&
               (style.CalcSize(content).x > rect.width ||
                style.CalcSize(content).y > rect.height))
            style.fontSize--;
        return style;
    }

    private void CommitMusicFileName(bool useDefault)
    {
        var file = pendingMusicFileNameTarget;
        var context = pendingMusicFileNameContext;
        if (file == null || context <= 0) return;

        var requested = useDefault ? Path.GetFileNameWithoutExtension(file.displayName) :
            SanitizeMusicFileName(pendingMusicFileNameInput);
        if (string.IsNullOrWhiteSpace(requested))
            requested = context == 1 ? $"beat_{briefIndex + 1:00}" :
                context == 2 ? $"vocal_{briefIndex + 1:00}" :
                Path.GetFileNameWithoutExtension(
                    GameLocalization.LocalizeGeneratedMixFileName(
                        CurrentUiLanguage(), "final_mix.wav"));
        file.displayName = UniqueMusicFileName(requested + ".wav", file.id);
        SaveFirstChapterMusicLibrary();

        pendingMusicFileNameTarget = null;
        pendingMusicFileNameContext = 0;
        pendingMusicFileNameInput = "";
        pendingMusicFileNameFocus = false;
        GUI.FocusControl("");

        if (context == 1)
        {
            recordingBackingMusicFileId = file.id;
            currentBeatMusicFileId = "";
            beatWorkspaceNeedsFreshStart = true;
            ReturnSavedProductionFileToStudio(file);
        }
        else if (context == 2)
        {
            currentVocalMusicFileId = "";
            ReturnSavedProductionFileToStudio(file);
        }
        else
        {
            mixAlchemyResult = file;
            SaveAlchemyResult();
            status = SettingsText($"混音成品已命名并保存 · {file.displayName}",
                $"MIX NAMED AND SAVED · {file.displayName}");
        }

        // Beat and vocal files are created before the naming step so their
        // audio cannot be lost. Wait until naming is complete before opening
        // the mandatory archive-management modal.
        RequireMusicLibraryCapacity(file.type);
    }

    private static int MusicLibraryLimit(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.FullMix: return 10;
            case MusicFileType.Beat:
            case MusicFileType.Vocal: return 15;
            default: return int.MaxValue;
        }
    }

    private int MusicLibraryFileCount(MusicFileType type)
    {
        return firstChapterMusicLibrary.Count(file =>
            MusicFileRecordIsVisible(file) && file.type == type &&
            file.id != MusicFileProvenancePolicy.ProducerFeatBeatId);
    }

    private bool MusicLibraryCapacityOpen()
    {
        return musicLibraryOverflowType >= 0;
    }

    private void RequireMusicLibraryCapacity(MusicFileType type)
    {
        var limit = MusicLibraryLimit(type);
        if (limit == int.MaxValue || MusicLibraryFileCount(type) <= limit)
            return;
        musicLibraryOverflowType = (int)type;
        musicLibraryOverflowScroll = Vector2.zero;
        StopAlchemySourcePreview();
        status = SettingsText("作品库已满 · 必须删除一个文件才能继续",
            "PROJECT LIBRARY FULL · DELETE ONE FILE TO CONTINUE");
    }

    private void RefreshMusicLibraryCapacityState()
    {
        var checkedTypes = new[]
        {
            MusicFileType.FullMix,
            MusicFileType.Vocal,
            MusicFileType.Beat
        };
        foreach (var type in checkedTypes)
        {
            if (MusicLibraryFileCount(type) <= MusicLibraryLimit(type))
                continue;
            musicLibraryOverflowType = (int)type;
            return;
        }
        musicLibraryOverflowType = -1;
        musicLibraryOverflowScroll = Vector2.zero;
    }

    private string MusicLibraryTypeLabel(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.FullMix:
                return SettingsText("成品歌曲", "FINISHED SONGS");
            case MusicFileType.Vocal:
                return SettingsText("人声录音", "VOCAL TAKES");
            default:
                return "BEAT";
        }
    }

    private static bool IsProtectedStoreMixerBeat(MusicFileData file)
    {
        return file != null && !string.IsNullOrEmpty(file.id) &&
               (file.id == MusicFileProvenancePolicy.ProducerFeatBeatId ||
                file.id.StartsWith("store_mixer_beat_",
                    StringComparison.Ordinal));
    }

    private void DrawMusicLibraryCapacityModal()
    {
        if (!MusicLibraryCapacityOpen()) return;
        var type = (MusicFileType)musicLibraryOverflowType;
        var limit = MusicLibraryLimit(type);
        var files = firstChapterMusicLibrary
            .Where(file => MusicFileRecordIsVisible(file) && file.type == type &&
                file.id != MusicFileProvenancePolicy.ProducerFeatBeatId)
            .ToList();
        if (files.Count <= limit)
        {
            RefreshMusicLibraryCapacityState();
            return;
        }

        GUI.color = new Color(0f, 0f, 0f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;
        var panel = new Rect(210f, 92f, 760f, 560f);
        DrawBeatChassisPanel(panel, true);
        GUI.color = new Color(.004f, .007f, .012f, .99f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 12f,
            panel.width - 24f, panel.height - 24f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 38f, panel.y + 32f,
                panel.width - 76f, 42f),
            SettingsText("作品库已满", "PROJECT LIBRARY FULL"),
            beatHeaderStyle);
        var category = MusicLibraryTypeLabel(type);
        GUI.Label(new Rect(panel.x + 38f, panel.y + 78f,
                panel.width - 76f, 52f),
            SettingsText(
                $"{category} {files.Count}/{limit} · 请选择删除一个文件后继续",
                $"{category} {files.Count}/{limit} · DELETE ONE FILE TO CONTINUE"),
            bodyStyle);

        var viewport = new Rect(panel.x + 38f, panel.y + 140f,
            panel.width - 76f, 330f);
        var contentHeight = Mathf.Max(viewport.height - 4f, files.Count * 66f);
        musicLibraryOverflowScroll = GUI.BeginScrollView(viewport,
            musicLibraryOverflowScroll,
            new Rect(0f, 0f, viewport.width - 18f, contentHeight));
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            var row = new Rect(0f, index * 66f, viewport.width - 24f, 56f);
            GUI.color = new Color(.018f, .016f, .032f, .99f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = MusicFileAccent(file.type);
            GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 18f, row.y + 6f,
                    row.width - 250f, 24f),
                new GUIContent(file.displayName, file.displayName),
                phoneButtonLabelStyle);
            GUI.Label(new Rect(row.x + 18f, row.y + 31f,
                    row.width - 250f, 18f), MusicFileDescriptor(file),
                phoneNavStyle);

            if (UiButton(new Rect(row.xMax - 220f, row.y + 8f, 92f, 40f),
                    SettingsText("试听", "PLAY"), buttonStyle))
                ToggleAlchemySourcePreview(file);

            var protectedBeat = IsProtectedStoreMixerBeat(file);
            GUI.enabled = !protectedBeat;
            if (UiButton(new Rect(row.xMax - 116f, row.y + 8f, 104f, 40f),
                    protectedBeat
                        ? SettingsText("保留素材", "PROTECTED")
                        : SettingsText("删除", "DELETE"), buttonStyle))
            {
                GUI.enabled = true;
                DeleteMusicLibraryFile(file);
                GUI.EndScrollView();
                GUI.color = Color.white;
                return;
            }
            GUI.enabled = true;
        }
        GUI.EndScrollView();

        GUI.Label(new Rect(panel.x + 38f, panel.yMax - 70f,
                panel.width - 76f, 34f),
            SettingsText("该窗口不能跳过；商店和任务 Beat 不会被删除。",
                "THIS STEP CANNOT BE SKIPPED. STORE AND TASK BEATS ARE PROTECTED."),
            phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DeleteMusicLibraryFile(MusicFileData file)
    {
        if (file == null || IsProtectedStoreMixerBeat(file)) return;
        StopAlchemySourcePreview();
        // Result playback has no source-preview ID, so stop and detach it too.
        if (vocalSource != null && file.clip != null && vocalSource.clip == file.clip)
        {
            vocalSource.Stop();
            vocalSource.clip = null;
        }

        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
            if (mixAlchemySlotIds[slot] == file.id)
                mixAlchemySlotIds[slot] = "";
        if (mixAlchemyResult?.id == file.id) mixAlchemyResult = null;
        if (selectedReleaseMusicFileId == file.id)
            selectedReleaseMusicFileId = "";
        if (currentBeatMusicFileId == file.id) currentBeatMusicFileId = "";
        if (recordingBackingMusicFileId == file.id) recordingBackingMusicFileId = "";
        if (currentVocalMusicFileId == file.id) currentVocalMusicFileId = "";
        if (transcribingVocalMusicFileId == file.id)
            transcribingVocalMusicFileId = "";
        if (mixAlchemyDragFileId == file.id)
        {
            mixAlchemyDragFileId = "";
            mixAlchemyDragging = false;
        }

        // Preserve legacy mixes' ancestry before removing a parent document.
        foreach (var remaining in firstChapterMusicLibrary)
            if (remaining != null && remaining != file &&
                remaining.type == MusicFileType.FullMix)
            {
                EnsureMusicVocalEvidence(remaining);
                remaining.sourceFileIds = MusicFileProvenancePolicy.CollectSources(
                    new[] { remaining }, FindMusicFile);
            }
        firstChapterMusicLibrary.Remove(file);
        if (!suppressCareerSaveForTitleReload) DeleteMusicLibraryAudioFile(file.audioPath);
        SaveFirstChapterMusicLibrary();
        status = SettingsText($"已删除 · {file.displayName}",
            $"DELETED · {file.displayName}");
        RefreshMusicLibraryCapacityState();
    }

    private static void DeleteMusicLibraryAudioFile(string audioPath)
    {
        if (string.IsNullOrWhiteSpace(audioPath)) return;
        try
        {
            var root = Path.GetFullPath(MusicLibraryDirectory())
                .TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(audioPath);
            if (!candidate.StartsWith(root, StringComparison.Ordinal) ||
                !File.Exists(candidate)) return;
            File.Delete(candidate);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music file delete failed: {exception.Message}");
        }
    }

    private static string SanitizeMusicFileName(string requested)
    {
        var name = Path.GetFileNameWithoutExtension((requested ?? "").Trim());
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new System.Text.StringBuilder();
        foreach (var character in name)
        {
            if (character == '/' || character == '\\' ||
                Array.IndexOf(invalid, character) >= 0) continue;
            cleaned.Append(character);
        }
        return cleaned.ToString().Trim().Trim('.');
    }

    private void ReturnSavedProductionFileToStudio(MusicFileData file)
    {
        mixAlchemySessionPrepared = false;
        mixAlchemyResult = null;
        chapterOneFlowDirectEntry = false;
        phoneOpen = false;
        stage = Stage.Brief;
        studioToast = SettingsText(
            $"已保存到作品文档 · {file.displayName}",
            $"SAVED TO PROJECT FILES · {file.displayName}");
        studioToastUntil = Time.unscaledTime + 3.4f;
        status = studioToast;
    }

    private MusicFileData FindMusicFile(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return firstChapterMusicLibrary.Find(file => file != null && file.id == id);
    }

    private void EnsureFirstChapterMusicLibrary()
    {
        if (firstChapterMusicLibraryLoaded)
        {
            // Domain reload can preserve this bool while recreating the
            // readonly list. Career ownership is authoritative, so repair any
            // purchased store files that are missing from the live library.
            if (PurchasedStoreMixerBeatLibraryNeedsRepair())
                SyncPurchasedStoreMixerBeats();
            EnsureProducerFeatTaskBeat();
            RefreshMusicLibraryCapacityState();
            return;
        }
        firstChapterMusicLibraryLoaded = true;
        var path = MusicLibraryMetadataPath();
        if (File.Exists(path)) try
        {
            var data = JsonUtility.FromJson<MusicFileLibraryData>(File.ReadAllText(path));
            if (data?.files != null)
            {
                var validFiles = data.files
                    .Where(MusicFileRecordIsVisible)
                    .ToList();
                var removedCorruptFiles = validFiles.Count != data.files.Count;
                firstChapterMusicLibrary.AddRange(validFiles);
                foreach (var file in firstChapterMusicLibrary)
                {
                    file.RestoreReactionProfile();
                    MixGeneticsSystem.EnsureSeedGenes(file);
                    EnsureMusicFileClip(file);
                }
                if (removedCorruptFiles) SaveFirstChapterMusicLibrary();
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music library load failed: {exception.Message}");
        }
        SyncPurchasedStoreMixerBeats();
        EnsureProducerFeatTaskBeat();
        RefreshMusicLibraryCapacityState();
    }

    private bool PurchasedStoreMixerBeatLibraryNeedsRepair()
    {
        for (var slot = 0; slot < StoreMixerBeatCount; slot++)
        {
            var storeIndex = StoreMixerBeatStartIndex + slot;
            if (storeIndex == DuplicateCrateDrop09StoreIndex) continue;
            if (storeIndex >= storePurchased.Length ||
                !storePurchased[storeIndex]) continue;
            if (FindMusicFile($"store_mixer_beat_{slot + 1:00}") == null)
                return true;
        }
        return false;
    }

    private void ReloadFirstChapterMusicLibraryAfterHotReload()
    {
        DisposeAlbumCovers();
        StopAlchemySourcePreview();
        firstChapterMusicLibrary.Clear();
        firstChapterMusicLibraryLoaded = false;
        EnsureFirstChapterMusicLibrary();
        RememberVisibleLegacyRelease();
    }

    private static bool MusicFileRecordIsVisible(MusicFileData file)
    {
        return file != null &&
               !string.IsNullOrWhiteSpace(file.id) &&
               !string.IsNullOrWhiteSpace(file.displayName);
    }

    private void SaveFirstChapterMusicLibrary()
    {
        if (suppressCareerSaveForTitleReload) return;
        try
        {
            Directory.CreateDirectory(MusicLibraryDirectory());
            foreach (var file in firstChapterMusicLibrary)
                file?.CaptureReactionProfile();
            var data = new MusicFileLibraryData
                { files = new List<MusicFileData>(firstChapterMusicLibrary) };
            File.WriteAllText(MusicLibraryMetadataPath(),
                JsonUtility.ToJson(data, true));
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music library save failed: {exception.Message}");
        }
    }

    private void WriteMusicFileClip(MusicFileData file)
    {
        if (suppressCareerSaveForTitleReload || file?.clip == null) return;
        try
        {
            Directory.CreateDirectory(MusicLibraryDirectory());
            if (string.IsNullOrWhiteSpace(file.audioPath))
                file.audioPath = Path.Combine(MusicLibraryDirectory(),
                    $"{file.id}.wav");
            WavAudioFile.Write(file.clip, file.audioPath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music file write failed: {exception.Message}");
        }
    }

    private static void EnsureMusicFileClip(MusicFileData file)
    {
        if (file == null || file.clip != null ||
            string.IsNullOrWhiteSpace(file.audioPath)) return;
        file.clip = WavAudioFile.Read(file.audioPath, file.displayName);
    }

    private static string MusicLibraryDirectory()
    {
        return Path.Combine(Application.persistentDataPath, CareerResetStorage.LibraryDirectoryName);
    }

    private static string MusicLibraryMetadataPath()
    {
        return Path.Combine(MusicLibraryDirectory(), "library.json");
    }

    private static string NewMusicFileId(string prefix)
    {
        return $"{prefix}_{DateTime.UtcNow.Ticks:x}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
    }

    private string UniqueMusicFileName(string requested, string excludedId = null)
    {
        var stem = Path.GetFileNameWithoutExtension(requested);
        var extension = Path.GetExtension(requested);
        if (string.IsNullOrWhiteSpace(extension)) extension = ".wav";
        var candidate = stem + extension;
        var copy = 2;
        while (firstChapterMusicLibrary.Exists(file => file != null &&
               file.id != excludedId &&
               string.Equals(file.displayName, candidate,
                   StringComparison.OrdinalIgnoreCase)))
            candidate = $"{stem}_{copy++}{extension}";
        return candidate;
    }

    private static Color MusicFileAccent(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.Beat: return new Color(.30f, .90f, .96f);
            case MusicFileType.Vocal: return new Color(.98f, .28f, .62f);
            case MusicFileType.FullMix: return new Color(.76f, 1f, .18f);
            case MusicFileType.SFX: return new Color(.88f, .55f, 1f);
            default: return new Color(.65f, .58f, .78f);
        }
    }

    private static string MusicFileDescriptor(MusicFileData file)
    {
        var bpm = file.bpm > 0f ? $" · {file.bpm:0} BPM" : "";
        var typeLabel = file.type == MusicFileType.FullMix
            ? "SONG"
            : file.type.ToString().ToUpperInvariant();
        var beatScore = file.type == MusicFileType.FullMix &&
                        file.beatProduction != null &&
                        file.beatProduction.instrumentalSourceCount > 0
            ? $" · BEAT {file.beatProduction.total:000}"
            : "";
        return $"{typeLabel}{bpm}{beatScore}";
    }

    private void ResetMixAlchemySongSession()
    {
        // A release ends the current workstation session only. Library files,
        // including the uploaded master, remain persisted and can be dragged
        // into a future mix.
        currentBeatMusicFileId = "";
        currentVocalMusicFileId = "";
        mixAlchemySessionPrepared = false;
        mixAlchemyResult = null;
        CancelMixAlchemyRender();
        selectedReleaseMusicFileId = "";
        StopAlchemySourcePreview();
        releaseRouteSelection = -1;
        releaseMixPickerScroll = Vector2.zero;
        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
            mixAlchemySlotIds[slot] = "";
    }
}
