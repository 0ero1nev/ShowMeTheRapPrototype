using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string StoreBackboardBeatMusicFileId =
        "store_backboard_beat";
    private const string BuiltInRapVocalMusicFileId = "builtin_rap_vocal";
    private const string BuiltInRapVocalResource =
        "Audio/Vocals/rap_vocal";
    private const string BuiltInRapVocalFileName = "rap_vocal.wav";
    private readonly List<MusicFileData> firstChapterMusicLibrary =
        new List<MusicFileData>();
    private readonly List<string> mixAlchemySlotIds =
        new List<string> { "", "", "", "", "" };
    private readonly float[] mixAlchemySlotVolumes = { 1f, 1f, 1f, 1f, 1f };
    // Zero means "use the source file's authored BPM". Values are kept on
    // mixer slots so tempo experiments never rewrite library metadata.
    private readonly float[] mixAlchemySlotBpms = { 0f, 0f, 0f, 0f, 0f };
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
    private AudioClip mixAlchemyAlteredPreviewClip;
    private string mixAlchemyDragFileId = "";
    private bool mixAlchemyDragging;
    private Vector2 mixAlchemyDragStartScreen;
    private Vector2 mixAlchemyDragPointerScreen;
    private readonly Rect[] mixAlchemySlotDropScreenRects = new Rect[5];
    private Rect mixAlchemyInsertEffectDropScreenRect;
    private string mixAlchemyInsertEffectId = "";
    private float mixAlchemyInsertEffectTimeNormalized = .5f;
    // Give the click/pressed state one short beat to paint, then begin the
    // real render. The old 2.4-second timer was only a presentation delay: the
    // expensive offline render did not start until it reached 100%, so players
    // paid the fake wait and the real wait back-to-back.
    private const float MixAlchemyRenderDuration = .18f;
    private bool mixAlchemyRendering;
    private bool mixAlchemyRenderFinalizing;
    private float mixAlchemyRenderStartedAt;
    private int mixAlchemyRenderCue;
    private readonly List<string> mixAlchemyPendingInputIds =
        new List<string>();
    private readonly List<float> mixAlchemyPendingInputVolumes =
        new List<float>();
    private readonly List<float> mixAlchemyPendingInputBpms =
        new List<float>();
    private string mixAlchemyPendingInsertEffectId = "";
    private float mixAlchemyPendingInsertEffectTimeNormalized = .5f;
    [SerializeField] private float hyperVocalChaosWeight = 30f;
    private bool hyperVocalEnabled;
    private float hyperVocalTune = HyperVocalEffect.DefaultTune;
    private float hyperVocalPitchSemitones =
        HyperVocalEffect.DefaultPitchSemitones;
    private float hyperVocalFormantSemitones =
        HyperVocalEffect.DefaultFormantSemitones;
    private float hyperVocalCrush = HyperVocalEffect.DefaultCrush;
    private float hyperVocalWidth = HyperVocalEffect.DefaultWidth;
    private float hyperVocalCorrectionMacro =
        HyperVocalEffect.DefaultCorrectionMacro;
    private float hyperVocalTextureMacro =
        HyperVocalEffect.DefaultTextureMacro;
    private float hyperVocalSpaceMacro =
        HyperVocalEffect.DefaultSpaceMacro;
    private float hyperVocalVoiceMacro =
        HyperVocalEffect.DefaultVoiceMacro;
    private Task mixAlchemyResultWriteTask;
    private Task<float[]> mixAlchemyResultWriteBufferTask;
    private AudioClip mixAlchemyResultWriteClip;
    private float[] mixAlchemyResultWriteSamples;
    private float[] mixAlchemyResultWriteChunk;
    private int mixAlchemyResultWriteFrameOffset;
    private int mixAlchemyResultWriteChannels;
    private int mixAlchemyResultWriteSampleRate;
    private string mixAlchemyResultWritePath = "";
    private const int MixAlchemyWriteFramesPerUpdate = 32768;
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
            // Keep names and descriptors inside the space between the slot
            // number and remove button. Explicit shortening is more reliable
            // than IMGUI clipping for the pixel font used by this panel.
            var textRight = remove.x - 6f;
            var textWidth = Mathf.Max(0f, textRight - (row.x + 42f));
            var displayName = MixDesktopShortName(file.displayName,
                textWidth, mixAlchemySlotNameStyle);
            GUI.Label(new Rect(row.x + 42f, row.y + 2f,
                    textWidth, 19f),
                new GUIContent(displayName, file.displayName),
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
                mixAlchemySlotVolumes[slot] = 1f;
                mixAlchemySlotBpms[slot] = 0f;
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
                          vocalSource != null && vocalSource.isPlaying;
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
                if (StitchModeActive) stitchCopyClipIndex = -1;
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
        if (StitchModeActive)
        {
            DropProjectFileIntoStitchBoard(file);
            return;
        }
        if (TryDropMixDesktopFileInTrash(fileId)) return;
        if (mixAlchemyInsertEffectDropScreenRect.Contains(
                mixAlchemyDragPointerScreen))
        {
            if (!sfxSamplerUnlocked)
            {
                status = SettingsText(
                    "音效器尚未解锁 · 完成前置任务并接下 FEAT 合作",
                    "SFX SAMPLER LOCKED · FINISH THE EARLIER TASKS AND ACCEPT THE FEAT COLLAB");
                return;
            }
            if (IsReplacementVocalizerFile(file))
            {
                status = SettingsText(
                    "替声器需要放入普通混音槽，不能作为单次插入音效",
                    "VOCALIZERS BELONG IN A MIX SLOT, NOT THE ONE-SHOT LANE");
                return;
            }
            var previous = mixAlchemySlotIds.IndexOf(fileId);
            if (previous >= 0)
            {
                mixAlchemySlotIds[previous] = "";
                mixAlchemySlotVolumes[previous] = 1f;
                mixAlchemySlotBpms[previous] = 0f;
            }
            mixAlchemyInsertEffectId = fileId;
            mixAlchemyResult = null;
            PlayMixDesktopDropSfx(false);
            status = SettingsText($"已装入插入音效 · {file.displayName}",
                $"INSERT EFFECT LOADED · {file.displayName}");
            return;
        }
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
        var movedVolume = previousSlot >= 0
            ? mixAlchemySlotVolumes[previousSlot] : 1f;
        var movedBpm = previousSlot >= 0
            ? mixAlchemySlotBpms[previousSlot] : 0f;
        if (previousSlot >= 0 && previousSlot != targetSlot)
        {
            mixAlchemySlotIds[previousSlot] = "";
            mixAlchemySlotVolumes[previousSlot] = 1f;
            mixAlchemySlotBpms[previousSlot] = 0f;
        }
        if (mixAlchemyInsertEffectId == fileId)
            mixAlchemyInsertEffectId = "";
        mixAlchemySlotIds[targetSlot] = fileId;
        mixAlchemySlotVolumes[targetSlot] = movedVolume;
        mixAlchemySlotBpms[targetSlot] = movedBpm > 0f
            ? movedBpm : DefaultMixSlotBpm(file);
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
        var canMix = MixAlchemyInputsMeetCurrentMinimum(inputs, null);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 13f,
                rect.width - 36f, 24f),
            SettingsText($"已装入 {inputs.Count}/5 个文件",
                $"{inputs.Count}/5 FILES LOADED"), phoneButtonLabelStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 41f,
                rect.width - 36f, 35f),
            producerCollabActive
                ? SettingsText(
                    "FEAT 可单独使用指定 Beat；其他混音仍需两条素材。",
                    "FEAT CAN USE THE ASSIGNED BEAT ALONE; OTHER MIXES STILL NEED 2 FILES.")
                : SettingsText(
                    "装入两条普通素材；定时音效请在独立音效器页面添加。",
                    "LOAD 2 REGULAR TRACKS; ADD TIMED SOUNDS IN THE SFX SAMPLER."),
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
        {
            mixAlchemySlotIds[slot] = "";
            mixAlchemySlotVolumes[slot] = 1f;
            mixAlchemySlotBpms[slot] = 0f;
        }
        mixAlchemyInsertEffectId = "";
        mixAlchemyInsertEffectTimeNormalized = .5f;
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
        existing.beatPattern = sourceFile != null
            ? sourceFile.beatPattern?.Clone()
            : BuildCurrentBeatPatternData();
        existing.chordModeData = sourceFile != null
            ? sourceFile.chordModeData?.Clone()
            : committedChordModeData?.Clone();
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
        if (beatIndex == 1)
            existing.tags.AddRange(new[] { "boom-bap", "old-school", "90s" });
        if (oldSchoolDrumKitEquipped)
            existing.tags.AddRange(new[] { "boom-bap", "old-school", "warm" });
        if (melodyInstrument == 0)
            existing.tags.Add("jazz");
        if (melodyInstrument == 1)
            existing.tags.Add("electric-piano");
        if (melodyInstrument >= 4) existing.tags.Add("internet");
        existing.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(existing);
        existing.musicDNA = new MusicDNA();
        MusicDNASystem.EnsureAssetDNA(existing);
        // Snapshot the melody-timbre expression evidence at save time, then
        // fuse it with the tag/DNA evidence through BeatVibeResolver — the
        // material vibe is ONE evidence source, not a wholesale override,
        // leaving room for future drum/808/SFX/sample vibe sources.
        var timbre = ActiveMelodyTimbreAttributes();
        var material = MelodyTimbreVibePolicy.Evaluate(timbre.timbreVibe,
            melodyGrooveScore, melodyEmotionScore, melodyCatchyScore);
        existing.melodyMaterialVibe = material.materialVibe;
        existing.melodyTimbreQuality = timbre.timbreQuality;
        var tagEvidence = existing.vibeProfile;
        existing.vibeProfile = BeatVibeResolver.Resolve(tagEvidence,
            material.materialVibe);
        existing.vibeManualOverride = true;
        existing.vibeAutoGenerated = false;
        existing.vibeConfidence = .82f;
        if (MelodyTimbreVibePolicy.DebugLoggingEnabled)
            Debug.Log(MelodyTimbreVibePolicy.BuildDebugReport(
                timbre.grade, timbre.timbreVibe, melodyGrooveScore,
                melodyEmotionScore, melodyCatchyScore, material,
                existing.vibeProfile));
        // v3 uses the raw event snapshot for authored Beats and decoded audio
        // as the common fallback for licensed or legacy material.
        existing.beatProduction = BeatProductionScoringPolicy.Analyze(
            new[] { existing });
        WriteMusicFileClip(existing);
        SaveFirstChapterMusicLibrary();
    }

    private void CaptureCurrentVocalMusicFile()
    {
        CaptureVocalTakeAnalysis(false);
    }

    /// <summary>
    /// Hot-reload persistence entry: the notebook session fields are already
    /// gone by the time Unity reloads assemblies, so this variant must not
    /// re-run the take analysis — it only makes sure the audio survives.
    /// </summary>
    private void CaptureCurrentVocalMusicFilePreservingTake()
    {
        CaptureVocalTakeAnalysis(true);
    }

    /// <summary>
    /// The lyric the player committed for this task (LyricBuilder stores the
    /// finished lines before recording starts). It is the authoritative
    /// wording for a take recorded against the same brief, and unlike the
    /// notebook session field it is independent of editor reloads.
    /// </summary>
    private string TaskCommittedLyricDraft(int taskIndex)
    {
        if (taskIndex < 0 || taskIndex >= taskSongData.Length) return "";
        var lines = taskSongData[taskIndex]?.lyrics;
        if (lines == null || lines.Length == 0) return "";
        var committed = string.Join("\n", lines);
        return string.IsNullOrWhiteSpace(committed) ? "" : committed;
    }

    private void CaptureVocalTakeAnalysis(bool preserveTakeAnalysis)
    {
        var source = ActiveVocalClip();
        if (source == null) return;
        EnsureFirstChapterMusicLibrary();
        var existing = FindMusicFile(currentVocalMusicFileId);
        // Re-analyzing an already-captured take here would overwrite its
        // fused lyric vibe with an empty-lyrics fallback profile.
        if (preserveTakeAnalysis && existing != null &&
            (existing.clip != null || existing.vibeManualOverride))
        {
            existing.clip = source;
            WriteMusicFileClip(existing);
            SaveFirstChapterMusicLibrary();
            return;
        }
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
        existing.bpm = recordedTakeUsedBacking
            ? CurrentRecordingBackingBpm() : 0f;
        existing.energy = Mathf.Clamp(Mathf.Max(38f, recordingEnergyScore), 0f, 100f);
        existing.chaos = vocalIsFallback ? 48f : 18f;
        existing.aggression = Mathf.Clamp(35f + flowScore * .55f, 0f, 100f);
        // A take keeps the best-known words: live notebook draft, the task's
        // committed lyric, the fresh recognition of what was just sung,
        // then whatever the file already saved. A domain reload clears the
        // session fields, so the later tiers are what make re-records and
        // hot-reload captures keep their lyric vibe.
        existing.lyricDraft = LyricsVibeResolver
            .ResolveCapturedDraftFromSources(
                lyrics, TaskCommittedLyricDraft(briefIndex),
                transcribedLyrics, existing.lyricDraft,
                existing.lyricTranscript);
        existing.vocalDensity = source.length > .1f
            ? Mathf.Clamp(existing.lyricDraft.Length / source.length * 2.4f,
                0f, 100f)
            : 0f;
        existing.lyricTranscript = LyricsVibeResolver.ResolveCapturedDraft(
            transcribedLyrics, existing.lyricTranscript);
        existing.lyricTaskIndex = briefIndex;
        var completedSong = briefIndex >= 0 && briefIndex < taskSongData.Length
            ? taskSongData[briefIndex] : null;
        existing.lyricTaskRelevanceScore = completedSong != null &&
            completedSong.taskRelevanceScore >= 0
                ? completedSong.taskRelevanceScore
                : TaskLyricRelevancePolicy.ScoreCompletedDraft(
                    briefIndex, existing.lyricDraft);
        existing.lyricTaskRelevanceScoreVersion =
            TaskLyricRelevancePolicy.CurrentCompletedDraftScoreVersion;
        existing.vocalEvidence = CaptureVocalEvidence(existing.id);
        existing.tags = new List<string> { "vocal", "rap" };
        if (briefIndex <= 1) existing.tags.Add("old-school");
        if (!vocalIsFallback)
        {
            existing.tags.Add("microphone");
            existing.tags.Add("noise-cleaned-v2");
        }
        if (vocalIsFallback) existing.tags.Add("weird");
        existing.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(existing);
        var pitchAnalysis = VocalPitchAnalyzer.Analyze(source);
        var detectedPitches = pitchAnalysis.regions
            .SelectMany(region => region.pitchCurve)
            .Where(point => point.hasDetectedPitch && point.detectedPitchHz > 0f)
            .Select(point => point.detectedPitchHz).ToList();
        var pitchVariation = 0f;
        if (detectedPitches.Count >= 2)
        {
            var minimumPitch = detectedPitches.Min();
            var maximumPitch = detectedPitches.Max();
            pitchVariation = Mathf.Clamp(
                Mathf.Log(maximumPitch / Mathf.Max(1f, minimumPitch), 2f) * 50f,
                0f, 100f);
        }
        existing.audioDNA = new MusicDNA();
        existing.audioDNA.Set("tone_darkness", existing.darkness);
        existing.audioDNA.Set("rawness", vocalIsFallback ? 55f : 90f);
        existing.audioDNA.Set("clarity", recordingPronunciationScore);
        existing.audioDNA.Set("emotion", recordingEmotionScore);
        existing.performanceDNA = LyricsDNAAnalyzer.Performance(
            recordingTimingScore, recordingEnergyScore, recordingFlowScore,
            pitchVariation, flowRhymeComplexity);
        var lyricAnalysis = LyricsDNAAnalyzer.Analyze(
            existing.lyricDraft, flowRhymeComplexity);
        existing.lyricsDNA = lyricAnalysis.dna;
        existing.musicDNA = new MusicDNA();
        MusicDNASystem.EnsureAssetDNA(existing);
        ApplyVocalExpressionVibe(existing, lyricAnalysis);
        MusicDNASystem.ComposeVocalDNA(existing);
        WriteMusicFileClip(existing);
        SaveFirstChapterMusicLibrary();
    }

    /// <summary>
    /// Fuses the vocal's four expression sources into its vibe profile:
    /// lyrics lead when they mean something, performance carries otherwise,
    /// and the tag/DNA resolver result stays as the small recording baseline.
    /// Mixer Voice FX are applied later to the finished master so its ON/OFF
    /// state always matches the values shown on the naming screen. Gibberish caps the
    /// semantic lanes so shouted nonsense never fakes deep emotion.
    /// </summary>
    private void ApplyVocalExpressionVibe(MusicFileData vocal,
        LyricsDNAAnalysis lyricAnalysis)
    {
        if (vocal == null) return;
        var lyrics = LyricsVibeResolver.Evaluate(lyricAnalysis,
            vocal.lyricDraft);

        // Lyrics name the direction, the delivered performance decides how
        // hard that direction is expressed. The changer only decorates.
        var expression = new VocalExpressionProfile
        {
            lyricsVibe = lyrics.vibe,
            lyricMeaningConfidence = lyricAnalysis.meaningConfidence,
            energyScore = recordingEnergyScore,
            emotionScore = recordingEmotionScore,
            clarityScore = recordingPronunciationScore,
            rhythmScore = recordingRhythmScore,
            flowScore = recordingFlowScore,
            vocalDensity = vocal.vocalDensity
        };
        vocal.vibeProfile = expression.Fuse();
        vocal.vibeManualOverride = true;
        vocal.vibeAutoGenerated = false;
        vocal.vibeConfidence = expression.LyricLed ? .9f : .55f;
        if (VoiceChangerVibePolicy.DebugLoggingEnabled)
        {
            var debug = new System.Text.StringBuilder("[LYRIC DEBUG]\n");
            debug.Append("Text: ").AppendLine(vocal.lyricDraft);
            foreach (var id in new[] { "sad", "love", "dream", "struggle",
                         "street", "storytelling", "introspection",
                         "authenticity" })
                debug.Append(id).Append(": ")
                    .AppendLine(lyricAnalysis.dna.Get(id).ToString("0"));
            debug.Append("confidence: ").AppendLine(
                lyricAnalysis.meaningConfidence.ToString("0"));
            Debug.Log(expression.BuildDebugReport(lyrics,
                $"energy {recordingEnergyScore} " +
                $"emotion {recordingEmotionScore} " +
                $"clarity {recordingPronunciationScore} " +
                $"rhythm {recordingRhythmScore} " +
                $"flow {recordingFlowScore}"));
            Debug.Log(debug.ToString());
        }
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

    private static bool MixAlchemyInputsMeetMinimum(
        IReadOnlyList<MusicFileData> inputs, MusicFileData insertEffect)
    {
        if (inputs == null) return false;
        if (inputs.Count >= 2) return true;
        if (inputs.Count != 1 || insertEffect == null ||
            insertEffect.type != MusicFileType.SFX ||
            IsReplacementVocalizerFile(insertEffect)) return false;
        var type = inputs[0]?.type ?? MusicFileType.Sample;
        return type == MusicFileType.Beat || type == MusicFileType.Vocal;
    }

    private bool MixAlchemyInputsMeetCurrentMinimum(
        IReadOnlyList<MusicFileData> inputs, MusicFileData insertEffect)
    {
        if (producerCollabActive && insertEffect == null &&
            inputs != null && inputs.Count == 1 && inputs[0] != null)
        {
            var sources = MusicFileProvenancePolicy.CollectSources(inputs,
                FindMusicFile);
            if (sources.Contains(
                    MusicFileProvenancePolicy.ProducerFeatBeatId))
                return true;
        }
        return MixAlchemyInputsMeetMinimum(inputs, insertEffect);
    }

    private void BeginMixAlchemyRender(List<MusicFileData> inputs)
    {
        if (mixAlchemyRendering || inputs == null) return;
        StopAlchemySourcePreview();
        for (var index = 0; index < inputs.Count; index++)
            EnsureMusicFileClip(inputs[index]);
        inputs.RemoveAll(file => file == null || file.clip == null);
        MusicFileData insertEffect = null;
        EnsureMusicFileClip(insertEffect);
        if (!MixAlchemyInputsMeetCurrentMinimum(inputs, insertEffect) ||
            inputs.Count == 1 && insertEffect != null &&
            insertEffect.clip == null)
        {
            PlayAlchemyClick(.72f);
            status = SettingsText(
                producerCollabActive
                    ? "FEAT 可单独使用 BASEMENT CHROME；其他混音需要两条可读取素材"
                    : "需要两条可读取素材 · 定时音效请使用独立音效器",
                producerCollabActive
                    ? "FEAT CAN USE BASEMENT CHROME ALONE; OTHER MIXES NEED 2 READABLE FILES"
                    : "LOAD 2 READABLE TRACKS · USE THE SFX SAMPLER FOR TIMED SOUNDS");
            return;
        }
        var replacementEffectCount = inputs.Count(IsReplacementVocalizerFile);
        if (replacementEffectCount > 1)
        {
            PlayAlchemyClick(.72f);
            status = SettingsText("每次混音最多装入一个替声效果器",
                "LOAD ONLY ONE REPLACEMENT VOCAL EFFECT PER MIX");
            return;
        }
        if (replacementEffectCount > 0 &&
            !inputs.Any(file => file != null && file.type == MusicFileType.Vocal))
        {
            PlayAlchemyClick(.72f);
            status = SettingsText("CAT VOCALIZER 需要同时装入一条 Vocal",
                "CAT VOCALIZER REQUIRES A VOCAL FILE IN THE MIX");
            return;
        }

        mixAlchemyPendingInputIds.Clear();
        mixAlchemyPendingInputIds.AddRange(inputs.Select(file => file.id));
        mixAlchemyPendingInputVolumes.Clear();
        mixAlchemyPendingInputVolumes.AddRange(
            inputs.Select(AlchemyVolumeForFile));
        mixAlchemyPendingInputBpms.Clear();
        mixAlchemyPendingInputBpms.AddRange(
            inputs.Select(AlchemyBpmForFile));
        mixAlchemyPendingInsertEffectId = insertEffect != null
            ? insertEffect.id : "";
        mixAlchemyPendingInsertEffectTimeNormalized =
            mixAlchemyInsertEffectTimeNormalized;
        mixAlchemyRendering = true;
        mixAlchemyRenderFinalizing = false;
        mixAlchemyRenderStartedAt = Time.unscaledTime;
        mixAlchemyRenderCue = 0;
        mixAlchemyResult = null;
        PlayMixAlchemyProcessSfx(false);
        status = SettingsText("Mixer 正在拆分频段并合并音轨……",
            "MIXER IS SPLITTING BANDS AND COMBINING TRACKS...");
    }

    private void UpdateMixAlchemyRenderProcess()
    {
        ObserveMixAlchemyResultWrite();
        if (!mixAlchemyRendering) return;
        // The offline render has finished, but keep the completed processing
        // surface alive for one repaint before opening the naming modal.
        if (mixAlchemyRenderFinalizing) return;
        var progress = Mathf.Clamp01((Time.unscaledTime -
            mixAlchemyRenderStartedAt) / MixAlchemyRenderDuration);
        var cue = Mathf.Min(6, Mathf.FloorToInt(progress * 7f));
        if (cue > mixAlchemyRenderCue)
        {
            mixAlchemyRenderCue = cue;
            PlayReleaseSfx(releaseTickClip, .76f + cue * .075f, .24f);
        }
        if (progress < 1f) return;

        var inputs = mixAlchemyPendingInputIds
            .Select(FindMusicFile)
            .Where(file => file != null)
            .ToList();
        var inputVolumes = new List<float>(mixAlchemyPendingInputVolumes);
        var inputBpms = new List<float>(mixAlchemyPendingInputBpms);
        mixAlchemyPendingInputIds.Clear();
        mixAlchemyPendingInputVolumes.Clear();
        mixAlchemyPendingInputBpms.Clear();
        var insertEffect = FindMusicFile(mixAlchemyPendingInsertEffectId);
        var insertTimeNormalized = mixAlchemyPendingInsertEffectTimeNormalized;
        mixAlchemyPendingInsertEffectId = "";
        RenderMixAlchemyResult(inputs, insertEffect, insertTimeNormalized,
            inputVolumes, inputBpms);
        // A successful render owns the finalizing flag until its coroutine has
        // painted one settled 100% frame. Failures can leave immediately.
        if (!mixAlchemyRenderFinalizing)
            mixAlchemyRendering = false;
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
        mixAlchemyRenderFinalizing = false;
        mixAlchemyRenderCue = 0;
        mixAlchemyPendingInputIds.Clear();
        mixAlchemyPendingInputVolumes.Clear();
        mixAlchemyPendingInputBpms.Clear();
        mixAlchemyPendingInsertEffectId = "";
    }

    private void RenderMixAlchemyResult(List<MusicFileData> inputs,
        MusicFileData insertEffect = null, float insertTimeNormalized = .5f,
        IReadOnlyList<float> inputVolumes = null,
        IReadOnlyList<float> inputBpms = null)
    {
        StopAlchemySourcePreview();
        if (!sfxSamplerUnlocked) insertEffect = null;
        for (var index = 0; index < inputs.Count; index++)
            EnsureMusicFileClip(inputs[index]);
        inputs.RemoveAll(file => file == null || file.clip == null);
        EnsureMusicFileClip(insertEffect);
        if (!MixAlchemyInputsMeetCurrentMinimum(inputs, insertEffect) ||
            inputs.Count == 1 && insertEffect != null &&
            insertEffect.clip == null)
        {
            status = SettingsText(
                producerCollabActive
                    ? "FEAT 可单独使用 BASEMENT CHROME；其他混音需要两条可读取素材"
                    : "需要两条可读取素材，或 1 条 Beat/Vocal + 可读取的插入音效",
                producerCollabActive
                    ? "FEAT CAN USE BASEMENT CHROME ALONE; OTHER MIXES NEED 2 READABLE FILES"
                    : "LOAD 2 READABLE TRACKS, OR 1 BEAT/VOCAL + READABLE INSERT SFX");
            return;
        }

        mixAlchemyVariation++;
        var seed = Environment.TickCount ^ mixAlchemyVariation * 7919;
        var analysis = AnalyzeMixAtSelectedBpms(inputs, inputBpms, seed);
        var pillFxLevel = CurrentPillFxLevel();
        var alchemyIngredients = (bool[])activeFoodMix.Clone();
        var applyVoiceChanger = hyperVocalEnabled && VoiceChangerUnlocked();
        var hasVoiceChangerVocal = inputs.Any(file => file != null &&
            (file.type == MusicFileType.Vocal ||
             file.type == MusicFileType.Adlib));
        var voiceFx = HyperVocalEffect.ResolveMacros(applyVoiceChanger,
            hyperVocalCorrectionMacro, hyperVocalTextureMacro,
            hyperVocalSpaceMacro, hyperVocalVoiceMacro);
        // Preserve the old DSP fields as the resolved internal controls. They
        // remain available if an Advanced Voice FX panel is introduced later.
        hyperVocalTune = voiceFx.tuneStrength;
        hyperVocalPitchSemitones = voiceFx.pitchSemitones;
        hyperVocalFormantSemitones = voiceFx.formantSemitones;
        hyperVocalCrush = voiceFx.crush;
        hyperVocalWidth = voiceFx.width;
        if (applyVoiceChanger && hasVoiceChangerVocal)
        {
            analysis.chaos = Mathf.Clamp(analysis.chaos +
                HyperVocalEffect.ChaosContribution(hyperVocalTextureMacro,
                    hyperVocalChaosWeight), 0f, 100f);
            if (!analysis.effects.Contains("HYPER VOCAL"))
                analysis.effects.Add("HYPER VOCAL");
            if (!analysis.resultTags.Contains("hyper-vocal"))
                analysis.resultTags.Add("hyper-vocal");
            analysis.resultTags.Add($"voicefx-correction:{Mathf.RoundToInt(hyperVocalCorrectionMacro * 100f)}");
            analysis.resultTags.Add($"voicefx-texture:{Mathf.RoundToInt(hyperVocalTextureMacro * 100f)}");
            analysis.resultTags.Add($"voicefx-space:{Mathf.RoundToInt(hyperVocalSpaceMacro * 100f)}");
            analysis.resultTags.Add($"voicefx-voice:{Mathf.RoundToInt(hyperVocalVoiceMacro * 100f)}");
        }
        ReplacementEffectResult catVocalizerResult;
        var clip = RenderMixAlchemyAudio(inputs, analysis, seed,
            applyVoiceChanger, inputVolumes, hyperVocalTune,
            hyperVocalPitchSemitones, hyperVocalFormantSemitones,
            hyperVocalCrush, hyperVocalWidth,
            out catVocalizerResult, inputBpms,
            hyperVocalCorrectionMacro, hyperVocalTextureMacro,
            hyperVocalSpaceMacro, hyperVocalVoiceMacro, pillFxLevel);
        if (clip == null)
        {
            status = catVocalizerResult != null
                ? CatVocalizerFailureStatus(catVocalizerResult.failureReason)
                : SettingsText("离线混音失败 · 请更换素材组合",
                    "OFFLINE MIX FAILED · TRY ANOTHER COMBINATION");
            return;
        }
        var pillEvents = new List<PsychedelicFxEvent>();
        if (pillFxLevel > 0)
        {
            var treated = PsychedelicFxProcessor.Process(clip, pillFxLevel,
                seed ^ 0x51A7, out pillEvents);
            if (treated != null && treated != clip)
            {
                DestroyTransientAlchemyClip(clip);
                clip = treated;
            }
            ApplyPillGenesAndTags(analysis, pillFxLevel, pillEvents);
        }
        var insertEffectApplied = false;
        if (insertEffect != null)
        {
            EnsureMusicFileClip(insertEffect);
            var longestInputSeconds = inputs
                .Where(file => file?.clip != null)
                .Select(file => file.clip.length)
                .DefaultIfEmpty(clip.length)
                .Max();
            var insertSeconds = Mathf.Clamp01(insertTimeNormalized) *
                                Mathf.Min(clip.length, longestInputSeconds);
            var withInsert = AudioMixProcessor.InsertOneShot(clip,
                insertEffect.clip, insertSeconds, .72f);
            if (withInsert != null && withInsert != clip)
            {
                DestroyTransientAlchemyClip(clip);
                clip = withInsert;
                insertEffectApplied = true;
                if (!analysis.effects.Contains("TIMELINE SFX"))
                    analysis.effects.Add("TIMELINE SFX");
                if (!analysis.resultTags.Contains("inserted-sfx"))
                    analysis.resultTags.Add("inserted-sfx");
            }
        }
        if (catVocalizerResult != null)
        {
            var oiia = inputs.Any(IsOiiaVocalizerFile);
            var dog = inputs.Any(IsDogVocalizerFile);
            var effectName = oiia ? "OIIA VOCALIZER" :
                dog ? "DOG VOCALIZER" : "CAT VOCALIZER";
            var effectTag = oiia ? "oiia-vocalizer" :
                dog ? "dog-vocalizer" : "cat-vocalizer";
            if (!analysis.effects.Contains(effectName))
                analysis.effects.Add(effectName);
            if (!analysis.resultTags.Contains(effectTag))
                analysis.resultTags.Add(effectTag);
            if (!analysis.resultTags.Contains("replacement-vocal"))
                analysis.resultTags.Add("replacement-vocal");
        }

        var id = NewMusicFileId("mix");
        var alchemyVibeResult = ApplyAlchemyVibeSfx(ref clip, analysis, id,
            pillFxLevel, alchemyIngredients);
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
        var inheritedLyricTaskRelevanceScore = inputs
            .Where(file => file != null &&
                ResolveMusicFileLyricTaskIndex(file) == inheritedTaskIndex)
            .Select(file => file.lyricTaskRelevanceScore)
            .Where(score => score >= 0)
            .DefaultIfEmpty(-1)
            .First();
        var inheritedLyricTaskRelevanceScoreVersion = inputs
            .Where(file => file != null &&
                ResolveMusicFileLyricTaskIndex(file) == inheritedTaskIndex &&
                file.lyricTaskRelevanceScore >= 0)
            .Select(file => file.lyricTaskRelevanceScoreVersion)
            .DefaultIfEmpty(0)
            .First();
        mixAlchemyResult = new MusicFileData
        {
            id = id,
            displayName = UniqueMusicFileName(
                GameLocalization.LocalizeGeneratedMixFileName(
                    CurrentUiLanguage(), analysis.fileName)),
            type = MusicFileType.FullMix,
            bpm = SelectedMixBpm(inputs, inputBpms, analysis.anchorIndex),
            key = inputs[analysis.anchorIndex].key,
            energy = analysis.energy,
            chaos = analysis.chaos,
            weirdness = analysis.chaos,
            aggression = analysis.energy,
            generation = analysis.generation,
            genes = analysis.genes.Select(gene => gene.Clone()).ToList(),
            musicDNA = analysis.musicDNA.Clone(),
            mixDNA = analysis.mixDNA.Clone(),
            evaluationDNA = new MusicDNA(),
            mixHistory = analysis.mixHistory.ToList(),
            psychedelicFxLevel = pillFxLevel,
            psychedelicFxEvents = pillEvents,
            drugTaskSong = pillFxLevel > 0,
            drugFx = DrugSongPostProcessor.Plan(id, clip.length,
                pillFxLevel),
            parentIds = new List<string>(analysis.parentIds),
            sourceFileIds = MusicFileProvenancePolicy.CollectSources(inputs,
                FindMusicFile),
            mixQuality = analysis.quality,
            mixArchetype = analysis.archetype,
            voiceFx = applyVoiceChanger ? voiceFx.Clone() : null,
            beatProduction = BuildBeatProductionScoreAtSelectedBpms(inputs,
                inputBpms),
            vocalProduction = BuildVocalProductionScoreAtSelectedBpms(inputs,
                inputBpms),
            emoRapTraits = EmoRapBeatPolicy.Inherit(inputs, analysis),
            vocalEvidence = BuildMixedVocalEvidence(inputs),
            tags = new List<string>(analysis.resultTags),
            lyricTranscript = string.Join("\n", inheritedTranscripts),
            lyricDraft = string.Join("\n", inheritedDrafts),
            lyricTaskIndex = inheritedTaskIndex,
            lyricTaskRelevanceScore = inheritedLyricTaskRelevanceScore,
            lyricTaskRelevanceScoreVersion =
                inheritedLyricTaskRelevanceScoreVersion,
            clip = clip
        };
        mixAlchemyResult.alteredStateData = SongAlteredStateData.Create(
            pillFxLevel, mixAlchemyResult.drugFx);
        // The master's vibe is a type-weighted blend of its input materials, so
        // a store-authored Beat + Vocal keep their signatures instead of
        // collapsing into the generic energy/dark/aggression auto-profile.
        var vibeMaterials = new List<MusicFileData>(inputs);
        var vibeInfluences = new List<float>();
        for (var i = 0; i < inputs.Count; i++) vibeInfluences.Add(1f);
        if (insertEffectApplied && insertEffect != null)
        {
            vibeMaterials.Add(insertEffect);
            vibeInfluences.Add(FinalVibeResolver.MixInsertInfluence);
        }
        mixAlchemyResult.vibeProfile = FinalVibeResolver.Resolve(vibeMaterials,
            vibeInfluences);
        // Voice FX are mixer controls, so apply the current switch and macros
        // to this render. This keeps the audible treatment and the values on
        // the naming screen in sync, including when an older vocal is loaded.
        if (applyVoiceChanger && hasVoiceChangerVocal && voiceFx != null)
        {
            var voiceSideEffects = VoiceChangerVibePolicy.Evaluate(voiceFx);
            var vibeBeforeVoiceFx = mixAlchemyResult.vibeProfile;
            mixAlchemyResult.vibeProfile = VoiceChangerVibePolicy.Blend(
                vibeBeforeVoiceFx, voiceSideEffects.modifier);
            // Broken Texture chaos was already added to analysis before the
            // audio render. Do not charge the same Voice FX setting twice.
            if (VoiceChangerVibePolicy.DebugLoggingEnabled)
                Debug.Log(VoiceChangerVibePolicy.BuildDebugReport(voiceFx,
                    voiceSideEffects, vibeBeforeVoiceFx,
                    mixAlchemyResult.vibeProfile));
        }
        mixAlchemyResult.vibeManualOverride = true;
        mixAlchemyResult.vibeAutoGenerated = false;
        mixAlchemyResult.vibeConfidence = .82f;
        if (insertEffectApplied &&
            !mixAlchemyResult.sourceFileIds.Contains(insertEffect.id))
            mixAlchemyResult.sourceFileIds.Add(insertEffect.id);
        // Capture the dose on the finished master first, then consume the
        // player's one-mix state. Failed renders return before reaching here.
        BeginMixAlchemyResultWrite(mixAlchemyResult);
        PlayMixAlchemyProcessSfx(true);
        if (mixAlchemyRendering)
        {
            mixAlchemyRenderFinalizing = true;
            StartCoroutine(OpenMixAlchemyNamingAfterSettledFrame(
                mixAlchemyResult, alchemyVibeResult, pillFxLevel));
        }
        else
        {
            // Direct editor/test entry points retain their immediate naming
            // behavior; the player-facing render path uses the settled frame.
            BeginMusicFileNaming(mixAlchemyResult, 3);
            StartCoroutine(FinishMixAlchemyResultAfterNamingFrame(
                mixAlchemyResult, alchemyVibeResult, pillFxLevel));
        }
    }

    private IEnumerator OpenMixAlchemyNamingAfterSettledFrame(
        MusicFileData completedMix, AlchemyVibeResult alchemyVibeResult,
        int pillFxLevel)
    {
        // The expensive AudioClip render has just returned. Let OnGUI present
        // its already-complete processing frame before changing modal state.
        yield return null;
        if (!mixAlchemyRenderFinalizing || completedMix == null ||
            !ReferenceEquals(completedMix, mixAlchemyResult)) yield break;

        mixAlchemyRenderFinalizing = false;
        mixAlchemyRendering = false;
        BeginMusicFileNaming(completedMix, 3);
        StartCoroutine(FinishMixAlchemyResultAfterNamingFrame(
            completedMix, alchemyVibeResult, pillFxLevel));
    }

    private IEnumerator FinishMixAlchemyResultAfterNamingFrame(
        MusicFileData completedMix, AlchemyVibeResult alchemyVibeResult,
        int pillFxLevel)
    {
        // Give the modal two stable repaints before optional discovery/pill
        // cleanup performs a synchronous career save.
        yield return null;
        yield return null;
        if (completedMix == null) yield break;

        var discoveredAlchemySfx = FinalizeAlchemyVibeSfx(
            alchemyVibeResult, completedMix);
        // Both discovery systems share the same collection. Limit a completed
        // mix to one newly unlocked sound even when both systems are eligible.
        if (!discoveredAlchemySfx)
            TryDiscoverAlteredExclusiveSfx(completedMix, pillFxLevel);
        CompletePillEffectAfterSuccessfulMix(pillFxLevel);
    }

    private void BeginMixAlchemyResultWrite(MusicFileData file)
    {
        if (suppressCareerSaveForTitleReload || file?.clip == null) return;
        try
        {
            Directory.CreateDirectory(MusicLibraryDirectory());
            if (string.IsNullOrWhiteSpace(file.audioPath))
                file.audioPath = Path.Combine(MusicLibraryDirectory(),
                    $"{file.id}.wav");

            // AudioClip.GetData belongs on Unity's main thread. Reading the
            // whole master here delayed the first naming-modal frame, so only
            // prepare the capture now; Update copies a small PCM chunk per
            // frame and starts encoding/writing on a worker afterwards.
            mixAlchemyResultWriteClip = file.clip;
            mixAlchemyResultWriteChannels = Mathf.Max(1, file.clip.channels);
            mixAlchemyResultWriteSampleRate = file.clip.frequency;
            mixAlchemyResultWritePath = file.audioPath;
            mixAlchemyResultWriteFrameOffset = 0;
            var totalSampleCount = file.clip.samples *
                                   mixAlchemyResultWriteChannels;
            mixAlchemyResultWriteSamples = null;
            mixAlchemyResultWriteBufferTask = Task.Run(() =>
                new float[totalSampleCount]);
            var chunkFrames = Mathf.Min(MixAlchemyWriteFramesPerUpdate,
                file.clip.samples);
            mixAlchemyResultWriteChunk = new float[
                chunkFrames * mixAlchemyResultWriteChannels];
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music file write failed: {exception.Message}");
            ClearMixAlchemyResultWriteCapture();
        }
    }

    private void UpdateMixAlchemyResultWriteCapture()
    {
        ObserveMixAlchemyResultWrite();
        var clip = mixAlchemyResultWriteClip;
        if (clip == null) return;

        if (mixAlchemyResultWriteSamples == null)
        {
            if (mixAlchemyResultWriteBufferTask == null ||
                !mixAlchemyResultWriteBufferTask.IsCompleted) return;
            if (mixAlchemyResultWriteBufferTask.IsFaulted)
            {
                var message = mixAlchemyResultWriteBufferTask.Exception?
                    .GetBaseException().Message ?? "buffer allocation failed";
                Debug.LogWarning($"Music file write failed: {message}");
                ClearMixAlchemyResultWriteCapture();
                return;
            }
            mixAlchemyResultWriteSamples =
                mixAlchemyResultWriteBufferTask.Result;
            mixAlchemyResultWriteBufferTask = null;
        }

        try
        {
            var remainingFrames = clip.samples -
                                  mixAlchemyResultWriteFrameOffset;
            if (remainingFrames <= 0)
            {
                FinishMixAlchemyResultWriteCapture();
                return;
            }

            var frameCount = Mathf.Min(MixAlchemyWriteFramesPerUpdate,
                remainingFrames);
            var sampleCount = frameCount * mixAlchemyResultWriteChannels;
            var chunk = mixAlchemyResultWriteChunk;
            if (chunk == null || chunk.Length != sampleCount)
                chunk = new float[sampleCount];
            if (!clip.GetData(chunk, mixAlchemyResultWriteFrameOffset))
                throw new InvalidOperationException(
                    "Unable to read mixed-master samples");

            Array.Copy(chunk, 0, mixAlchemyResultWriteSamples,
                mixAlchemyResultWriteFrameOffset *
                mixAlchemyResultWriteChannels, sampleCount);
            mixAlchemyResultWriteFrameOffset += frameCount;
            if (mixAlchemyResultWriteFrameOffset >= clip.samples)
                FinishMixAlchemyResultWriteCapture();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music file write failed: {exception.Message}");
            ClearMixAlchemyResultWriteCapture();
        }
    }

    private void FinishMixAlchemyResultWriteCapture()
    {
        var samples = mixAlchemyResultWriteSamples;
        var channels = mixAlchemyResultWriteChannels;
        var sampleRate = mixAlchemyResultWriteSampleRate;
        var path = mixAlchemyResultWritePath;
        ClearMixAlchemyResultWriteCapture();
        if (samples == null || samples.Length == 0 ||
            string.IsNullOrWhiteSpace(path)) return;
        mixAlchemyResultWriteTask = Task.Run(() =>
            WavAudioFile.WriteSamples(samples, channels, sampleRate, path));
    }

    private void ClearMixAlchemyResultWriteCapture()
    {
        mixAlchemyResultWriteClip = null;
        mixAlchemyResultWriteBufferTask = null;
        mixAlchemyResultWriteSamples = null;
        mixAlchemyResultWriteChunk = null;
        mixAlchemyResultWriteFrameOffset = 0;
        mixAlchemyResultWriteChannels = 0;
        mixAlchemyResultWriteSampleRate = 0;
        mixAlchemyResultWritePath = "";
    }

    private void ObserveMixAlchemyResultWrite()
    {
        if (mixAlchemyResultWriteTask == null ||
            !mixAlchemyResultWriteTask.IsCompleted) return;
        if (mixAlchemyResultWriteTask.IsFaulted)
        {
            var message = mixAlchemyResultWriteTask.Exception?
                .GetBaseException().Message ?? "unknown write error";
            Debug.LogWarning($"Music file write failed: {message}");
        }
        mixAlchemyResultWriteTask = null;
    }

    private static AudioClip RenderMixAlchemyAudio(
        IReadOnlyList<MusicFileData> inputs, MixAnalysisResult analysis,
        int seed, bool hyperEnabled, IReadOnlyList<float> inputVolumes,
        float hyperTune, float hyperPitchSemitones,
        float hyperFormantSemitones, float hyperCrush, float hyperWidth,
        out ReplacementEffectResult catVocalizerResult,
        IReadOnlyList<float> inputBpms = null,
        float? correctionMacro = null, float? textureMacro = null,
        float? spaceMacro = null, float? voiceMacro = null,
        int psychedelicFxLevel = 0)
    {
        catVocalizerResult = null;
        if (inputs == null || analysis == null) return null;
        var effect = inputs.FirstOrDefault(IsReplacementVocalizerFile);
        if (effect == null)
            return AudioMixProcessor.Render(inputs, analysis, seed,
                hyperEnabled, .5f, inputVolumes, hyperTune,
                HyperVocalEffect.DefaultChild, hyperCrush, hyperWidth,
                inputBpms, hyperPitchSemitones, hyperFormantSemitones,
                correctionMacro, textureMacro, spaceMacro, voiceMacro,
                psychedelicFxLevel);

        var target = inputs.FirstOrDefault(file =>
            file != null && file.type == MusicFileType.Vocal);
        if (target == null)
        {
            catVocalizerResult = new ReplacementEffectResult
                { failureReason = "VOCAL_TARGET_MISSING" };
            return null;
        }

        if (effect.id == StoreOiiaVocalizerMusicFileId)
        {
            catVocalizerResult = OIIAVocalizerProcessor.Process(target.clip,
                Resources.Load<AudioClip>(
                    "Audio/ReplacementEffects/OIIA/O"),
                Resources.Load<AudioClip>(
                    "Audio/ReplacementEffects/OIIA/II"),
                Resources.Load<AudioClip>(
                    "Audio/ReplacementEffects/OIIA/A"),
                new VocalAnalysisSettings
                {
                    windowSeconds = .025f,
                    hopSeconds = .008f,
                    detectionThreshold = .04f,
                    minimumRegionSeconds = .04f,
                    mergeGapSeconds = .025f,
                    enableRapEventSegmentation = true,
                    rapMinimumEventSeconds = .08f,
                    rapMaximumEventSeconds = .30f,
                    rapFeatureWindowSeconds = .023f,
                    rapFeatureHopSeconds = .005f,
                    rapSpectralFluxThreshold = 1.45f,
                    rapOnsetRiseThreshold = 1.30f,
                    rapEnergyValleyThreshold = .18f,
                    rapActivityThresholdScale = .55f,
                    pitchFrameSizeSamples = 2048,
                    pitchHopSizeSamples = 256,
                    yinThreshold = .15f,
                    minimumPitchConfidence = .80f,
                    octaveCorrectionToleranceSemitones = 2.5f,
                    medianSmoothingFrames = 5,
                    minPitchHz = 70f,
                    maxPitchHz = 350f,
                    pitchWindowSeconds = .04f,
                    pitchHopSeconds = .0075f,
                    pitchSamplesPerRegion = 32,
                    maximumPitchPointsPerRegion = 4096
                }, new OIIAVocalizerSettings
                {
                    globalPitchOffsetSemitones = -5f,
                    melodyFollowAmount = 1.5f,
                    melodyReadability = .65f,
                    phraseBasedRendering = true,
                    useSourceAmplitudeEnvelope = true,
                    minimumOnsetIntervalSeconds = .12f,
                    maximumSyllableDurationSeconds = .60f,
                    continuationValleyThreshold = .82f,
                    splitSustainTails = true,
                    minimumPhonemeHoldSeconds = .22f,
                    maximumPhonemeHoldSeconds = .60f,
                    minimumPitchShiftSemitones = -18f,
                    maximumPitchShiftSemitones = 18f,
                    minimumPlaybackRatio = .5f,
                    maximumPlaybackRatio = 2f,
                    minimumPlaybackDurationSeconds = .08f,
                    maximumPlaybackDurationSeconds = .30f,
                    phonemeOverlapSeconds = .025f,
                    protectedAttackSeconds = .035f,
                    oOriginalReleaseSeconds = .05f,
                    iOriginalReleaseSeconds = .08f,
                    aOriginalReleaseSeconds = .08f,
                    attackBodyCrossfadeSeconds = .015f,
                    bodyReleaseCrossfadeSeconds = .022f,
                    minimumTimeStretchRatio = .8f,
                    maximumTimeStretchRatio = 2.5f,
                    stablePitchEdgeTrimSeconds = .025f,
                    attackFadeSeconds = .015f,
                    releaseSeconds = .04f,
                    outputGain = 1f,
                    tailPitchStartRatio = .65f,
                    tailPitchOffsetClampSemitones = 3f,
                    pitchCurveFollowAmount = .25f,
                    pitchCurveOffsetClampSemitones = 2f,
                    pitchCurveMedianWindow = 5,
                    pitchCurveSmoothingSeconds = .14f,
                    pitchCurveIgnoreAttackSeconds = .04f,
                    pitchCurveIgnoreReleaseSeconds = .03f,
                    maxPitchChangeSemitonesPerSecond = 8f
                });
        }
        else
        {
            catVocalizerResult = ReplacementEffectProcessor.Process(target.clip,
                effect.clip, new VocalAnalysisSettings
            {
                windowSeconds = .025f,
                hopSeconds = .008f,
                detectionThreshold = .04f,
                // Audio-MAD mode needs short syllable-sized regions; a small
                // real gap starts a fresh meow instead of one long phrase.
                minimumRegionSeconds = .04f,
                mergeGapSeconds = .025f,
                // Keep the established Cat Vocalizer region behaviour intact.
                // The husky source is intended for the dense built-in rap vocal,
                // so only Dog Vocalizer opts into onset-driven rap splitting here.
                enableRapEventSegmentation = IsDogVocalizerFile(effect),
                rapMinimumEventSeconds = .08f,
                rapMaximumEventSeconds = .30f,
                rapFeatureWindowSeconds = .023f,
                rapFeatureHopSeconds = .005f,
                rapSpectralFluxThreshold = 1.45f,
                rapOnsetRiseThreshold = 1.30f,
                rapEnergyValleyThreshold = .18f,
                rapActivityThresholdScale = .55f,
                pitchWindowSeconds = .055f,
                pitchHopSeconds = .02f,
                envelopeWindowSeconds = .02f,
                pitchFrameSizeSamples = 2048,
                pitchHopSizeSamples = 256,
                yinThreshold = .15f,
                minimumPitchConfidence = .80f,
                octaveCorrectionToleranceSemitones = 2.5f,
                medianSmoothingFrames = 5,
                minPitchHz = 70f,
                maxPitchHz = 800f,
                pitchSamplesPerRegion = 5,
                maximumPitchPointsPerRegion = 2048
            },
            new ReplacementEffectProcessingSettings
            {
                perRegionTrigger = true,
                matchRegionDuration = false,
                maximumOneShotSeconds = .30f,
                useAudioPitchEstimatorStableRegionPitch = true,
                stablePitchEdgeTrimSeconds = .025f,
                useRelativeMelodyPitchMapping = true,
                maximumRelativePitchSemitones = 9f,
                melodyExaggeration = 1.35f,
                followPitch = true,
                // One detected region gets one stable target pitch. Following
                // the frame curve here would turn the hit back into a synth.
                followPitchCurve = false,
                muteUnvoicedPitch = false,
                followRhythm = true,
                pitchFollowAmount = 1f,
                envelopeFollowAmount = 1f,
                // Each source has a measured reference pitch. Sharing one
                // value would transpose the two cats by more than an octave.
                basePitchHz = ReplacementVocalizerBasePitch(effect),
                outputGain = 1f,
                originalGain = 0f,
                useRegionOverallGain = true,
                regionGainCompensation = 4f,
                minimumRegionGain = .5f,
                maximumRegionGain = 1f,
                followIntensity = false,
                fadeSeconds = 0f,
                releaseSeconds = .008f,
                loopCrossfadeSeconds = 0f,
                loopReplacement = false,
                // Relative melody mapping keeps the cat centered on its own
                // natural pitch while preserving Vocal rises and falls.
                minimumPitchRatio = .5946036f,
                maximumPitchRatio = 1.681793f,
                maximumPitchJumpSemitones = 7f,
                trimSilenceThreshold = .002f
                });
        }
        if (catVocalizerResult.clip == null ||
            !catVocalizerResult.replacementApplied)
        {
            if (string.IsNullOrWhiteSpace(catVocalizerResult.failureReason))
                catVocalizerResult.failureReason = "VOCAL_ACTIVITY_MISSING";
            DestroyTransientAlchemyClip(catVocalizerResult.clip);
            catVocalizerResult.clip = null;
            return null;
        }

        // Keep the original list shape and ordering so the already-computed
        // anchor and per-input influence indexes remain valid. The Vocal slot
        // becomes the synthesized meow track, while the effect's source slice
        // becomes a one-frame silent control input instead of leaking one raw
        // cat call into the output.
        var replacementTrack = new MusicFileData
        {
            id = target.id,
            displayName = target.displayName,
            type = MusicFileType.Vocal,
            bpm = target.bpm,
            clip = catVocalizerResult.clip,
            preserveRenderPitch = true
        };
        var controlClip = AudioClip.Create("Cat Vocalizer Control", 1,
            Mathf.Max(1, target.clip.channels),
            Mathf.Max(1, target.clip.frequency), false);
        var silentControl = new MusicFileData
        {
            id = effect.id,
            displayName = effect.displayName,
            type = MusicFileType.SFX,
            clip = controlClip
        };
        var renderInputs = new List<MusicFileData>(inputs.Count);
        foreach (var input in inputs)
            renderInputs.Add(ReferenceEquals(input, target)
                ? replacementTrack : ReferenceEquals(input, effect)
                    ? silentControl : input);

        AudioClip output;
        try
        {
            output = AudioMixProcessor.Render(renderInputs, analysis, seed,
                hyperEnabled, .5f, inputVolumes, hyperTune,
                HyperVocalEffect.DefaultChild, hyperCrush, hyperWidth,
                inputBpms, hyperPitchSemitones, hyperFormantSemitones,
                correctionMacro, textureMacro, spaceMacro, voiceMacro,
                psychedelicFxLevel);
        }
        finally
        {
            DestroyTransientAlchemyClip(controlClip);
            DestroyTransientAlchemyClip(catVocalizerResult.clip);
            catVocalizerResult.clip = null;
        }
        return output;
    }

    private static void DestroyTransientAlchemyClip(AudioClip clip)
    {
        if (clip == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(clip);
        else UnityEngine.Object.DestroyImmediate(clip);
    }

    private static float ReplacementVocalizerBasePitch(MusicFileData effect)
    {
        if (effect == null) return 680f;
        if (effect.id == StoreGrumpyCatVocalizerMusicFileId) return 315f;
        if (effect.id == StoreDogVocalizerMusicFileId) return 440f;
        return 680f;
    }

    private string CatVocalizerFailureStatus(string reason)
    {
        if (reason == "VOCAL_TARGET_MISSING")
            return SettingsText("CAT VOCALIZER 需要同时装入一条 Vocal",
                "CAT VOCALIZER REQUIRES A VOCAL FILE IN THE MIX");
        if (reason == "VOCAL_ACTIVITY_MISSING")
            return SettingsText("Vocal 中没有检测到可替换的人声片段",
                "NO REPLACEABLE VOCAL ACTIVITY WAS DETECTED");
        return SettingsText("猫叫替声处理失败 · 请检查 Vocal 和效果器素材",
            "CAT VOCALIZER FAILED · CHECK THE VOCAL AND EFFECT FILES");
    }

    private void SaveAlchemyResult()
    {
        if (mixAlchemyResult == null) return;
        var firstSave = FindMusicFile(mixAlchemyResult.id) == null;
        if (firstSave)
            firstChapterMusicLibrary.Add(mixAlchemyResult);
        EnsureMusicFileAlbumCover(mixAlchemyResult);
        SaveFirstChapterMusicLibrary();
        status = SettingsText($"已保存到文件库 · {mixAlchemyResult.displayName}",
            $"SAVED TO LIBRARY · {mixAlchemyResult.displayName}");
        RequireMusicLibraryCapacity(mixAlchemyResult.type);
    }

    private void ThrowAlchemyResultBackIn()
    {
        if (!HasPlayableAlchemyResult()) return;
        SaveAlchemyResult();
        var id = mixAlchemyResult.id;
        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
        {
            mixAlchemySlotIds[slot] = "";
            mixAlchemySlotVolumes[slot] = 1f;
            mixAlchemySlotBpms[slot] = 0f;
        }
        mixAlchemySlotIds[0] = id;
        mixAlchemySlotBpms[0] = DefaultMixSlotBpm(FindMusicFile(id));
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
        // parentIds describe the editable document chain, while sourceFileIds
        // are the immutable render-time ancestry snapshot. SFX rendering and
        // capacity cleanup can remove an intermediate parent, so task Vocal
        // evidence must be recoverable from either chain.
        var ancestryIds = (file.parentIds ?? new List<string>())
            .Concat(file.sourceFileIds ?? new List<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct();
        return string.Join("\n", ancestryIds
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
        var ancestryIds = (file.parentIds ?? new List<string>())
            .Concat(file.sourceFileIds ?? new List<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct();
        foreach (var id in ancestryIds)
        {
            var inherited = ResolveMusicFileLyricTaskIndex(
                FindMusicFile(id), visited);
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

    private float AlchemyVolumeForFile(MusicFileData file)
    {
        if (file == null) return 1f;
        var slot = mixAlchemySlotIds.IndexOf(file.id);
        return slot >= 0 ? Mathf.Clamp01(mixAlchemySlotVolumes[slot]) : 1f;
    }

    private float AlchemyBpmForFile(MusicFileData file)
    {
        if (!CanAdjustMixSlotBpm(file))
            return 0f;
        var slot = mixAlchemySlotIds.IndexOf(file.id);
        return slot >= 0 && mixAlchemySlotBpms[slot] > 0f
            ? ClampMixSlotBpm(mixAlchemySlotBpms[slot])
            : ClampMixSlotBpm(file.bpm);
    }

    private static float DefaultMixSlotBpm(MusicFileData file)
    {
        return CanAdjustMixSlotBpm(file)
            ? ClampMixSlotBpm(file.bpm) : 0f;
    }

    private static bool CanAdjustMixSlotBpm(MusicFileData file)
    {
        return file != null && file.bpm > 0f &&
               (file.type == MusicFileType.Beat ||
                file.type == MusicFileType.Vocal);
    }

    private static float ClampMixSlotBpm(float bpm)
    {
        return Mathf.Round(Mathf.Clamp(bpm, 60f, 200f));
    }

    private static float SelectedMixBpm(IReadOnlyList<MusicFileData> inputs,
        IReadOnlyList<float> inputBpms, int index)
    {
        if (inputs == null || index < 0 || index >= inputs.Count) return 0f;
        var selected = inputBpms != null && index < inputBpms.Count
            ? inputBpms[index] : 0f;
        if (selected > 0f) return ClampMixSlotBpm(selected);
        if (inputs[index] != null && inputs[index].bpm > 0f)
            return inputs[index].bpm;
        for (var candidate = 0; candidate < inputs.Count; candidate++)
        {
            var candidateBpm = inputBpms != null && candidate < inputBpms.Count
                ? inputBpms[candidate] : 0f;
            if (candidateBpm > 0f) return ClampMixSlotBpm(candidateBpm);
            if (inputs[candidate] != null &&
                inputs[candidate].type == MusicFileType.Beat &&
                inputs[candidate].bpm > 0f)
                return inputs[candidate].bpm;
        }
        return 0f;
    }

    private static MixAnalysisResult AnalyzeMixAtSelectedBpms(
        IReadOnlyList<MusicFileData> inputs, IReadOnlyList<float> inputBpms,
        int seed)
    {
        if (inputs == null) return MixAlchemyPolicy.Analyze(inputs, seed);
        var originals = new float[inputs.Count];
        try
        {
            for (var index = 0; index < inputs.Count; index++)
            {
                var file = inputs[index];
                if (file == null) continue;
                originals[index] = file.bpm;
                var selected = inputBpms != null && index < inputBpms.Count
                    ? inputBpms[index] : 0f;
                if (CanAdjustMixSlotBpm(file) && selected > 0f)
                    file.bpm = ClampMixSlotBpm(selected);
            }
            return MixAlchemyPolicy.Analyze(inputs, seed);
        }
        finally
        {
            for (var index = 0; index < inputs.Count; index++)
                if (inputs[index] != null) inputs[index].bpm = originals[index];
        }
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
        if (mixAlchemyPreviewFileId == file.id && vocalSource.isPlaying)
        {
            StopAlchemySourcePreview();
            status = SettingsText("素材试听已停止", "SOURCE PREVIEW STOPPED");
            return;
        }

        beatSource.Stop();
        vocalSource.Stop();
        ReleaseAlchemyAlteredPreview();
        var previewClip = BuildAlchemyAlteredPreview(file);
        var printedPreview = previewClip != null && previewClip != file.clip;
        pillAudioFX.SetPrintedAudition(vocalSource, printedPreview);
        vocalSource.clip = previewClip ?? file.clip;
        vocalSource.loop = file.type == MusicFileType.Beat ||
                           file.type == MusicFileType.FullMix;
        vocalSource.volume = .88f * AlchemyVolumeForFile(file);
        var selectedBpm = AlchemyBpmForFile(file);
        vocalSource.pitch = selectedBpm > 0f && file.bpm > 0f
            ? selectedBpm / file.bpm : 1f;
        vocalSource.time = 0f;
        if (!printedPreview) PreparePillAudioAudition(vocalSource, file);
        vocalSource.Play();
        mixAlchemyPreviewFileId = file.id;
        var pillLevel = CurrentPillFxLevel();
        status = pillLevel > 0
            ? SettingsText($"药效试听 ×{pillLevel} · {file.displayName}",
                $"ALTERED PREVIEW ×{pillLevel} · {file.displayName}")
            : SettingsText($"正在试听 · {file.displayName}",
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
        ReleaseAlchemyAlteredPreview();
    }

    private AudioClip BuildAlchemyAlteredPreview(MusicFileData file)
    {
        var level = CurrentPillFxLevel();
        if (file?.clip == null || level <= 0 ||
            !playerAlteredState.IsActive) return file?.clip;
        var seed = StableCommentSeed((file.id ?? "") +
            "|altered-preview|" + level);
        List<PsychedelicFxEvent> ignored;
        var previewClip = PsychedelicFxProcessor.BuildPreview(
            file.clip, file.type, level, seed, out ignored);
        // BuildPreview intentionally falls back to the library clip if PCM data
        // cannot be read. Only own/destroy a clip that we actually generated.
        mixAlchemyAlteredPreviewClip = previewClip != file.clip
            ? previewClip : null;
        return previewClip;
    }

    private void ReleaseAlchemyAlteredPreview()
    {
        pillAudioFX.SetPrintedAudition(vocalSource, false);
        if (mixAlchemyAlteredPreviewClip == null) return;
        if (vocalSource != null &&
            vocalSource.clip == mixAlchemyAlteredPreviewClip)
            vocalSource.clip = null;
        DestroyTransientAlchemyClip(mixAlchemyAlteredPreviewClip);
        mixAlchemyAlteredPreviewClip = null;
    }

    private static bool IsStoreMixerBeatIndex(int storeIndex)
    {
        return storeIndex >= StoreMixerBeatStartIndex &&
               storeIndex < StoreMixerBeatStartIndex + OriginalStoreMixerBeatCount ||
               storeIndex >= InternetStoreExpansionStartIndex &&
               storeIndex < InternetStoreExpansionStartIndex +
                            InternetStoreExpansionCount ||
               storeIndex >= InternetStoreMelodicExpansionStartIndex &&
               storeIndex < InternetStoreMelodicExpansionStartIndex +
                            InternetStoreMelodicExpansionCount ||
               storeIndex >= InternetStoreSfxExpansionStartIndex &&
               storeIndex < InternetStoreSfxExpansionStartIndex +
                            InternetStoreSfxExpansionCount ||
               storeIndex >= InternetStoreVocalExpansionStartIndex &&
               storeIndex < InternetStoreVocalExpansionStartIndex +
                            InternetStoreVocalExpansionCount ||
               IsJazzHipHopStoreBeatIndex(storeIndex) ||
               IsFirstChapterVocalStoreIndex(storeIndex) ||
               storeIndex == FirstChapterWoohSfxStoreIndex ||
               IsArcadeSfxStoreIndex(storeIndex) ||
               IsImportedAudioStoreIndex(storeIndex) ||
               storeIndex == StoreThudSfxIndex;
    }

    private static bool IsArcadeSfxStoreIndex(int storeIndex)
    {
        return storeIndex >= ArcadeSfxStoreStartIndex &&
               storeIndex < ArcadeSfxStoreStartIndex + ArcadeSfxStoreCount;
    }

    private static bool IsImportedAudioStoreIndex(int storeIndex)
    {
        return storeIndex >= ImportedAudioStoreStartIndex &&
               storeIndex < ImportedAudioStoreStartIndex +
                            ImportedAudioStoreCount;
    }

    private static bool IsImportedAudioStoreSfxIndex(int storeIndex)
    {
        return storeIndex == ImportedAudioStoreStartIndex ||
               storeIndex == ImportedAudioStoreStartIndex + 2 ||
               storeIndex == ImportedAudioStoreStartIndex + 3;
    }

    private bool VoiceChangerUnlocked()
    {
        return StoreVoiceChangerIndex >= 0 &&
               StoreVoiceChangerIndex < storePurchased.Length &&
               storePurchased[StoreVoiceChangerIndex];
    }

    private static bool IsFirstChapterVocalStoreIndex(int storeIndex)
    {
        return storeIndex == FirstChapterMaleVocalStoreIndex ||
               storeIndex == FirstChapterClubVocalStoreIndex;
    }

    private static bool IsJazzHipHopStoreBeatIndex(int storeIndex)
    {
        return storeIndex >= JazzHipHopStoreBeatStartIndex &&
               storeIndex < JazzHipHopStoreBeatStartIndex +
                            JazzHipHopStoreBeatCount;
    }

    private static int StoreMixerBeatSlot(int storeIndex)
    {
        if (storeIndex == StoreThudSfxIndex)
            return StoreMixerBeatCount - 1;
        if (IsImportedAudioStoreIndex(storeIndex))
            return StoreMixerBeatCountBeforeImportedAudio + storeIndex -
                   ImportedAudioStoreStartIndex;
        if (IsArcadeSfxStoreIndex(storeIndex))
            return StoreMixerBeatCountBeforeArcadeSfx + storeIndex -
                   ArcadeSfxStoreStartIndex;
        if (IsJazzHipHopStoreBeatIndex(storeIndex))
            return StoreMixerBeatCountBeforeJazz + storeIndex -
                   JazzHipHopStoreBeatStartIndex;
        if (storeIndex >= InternetStoreVocalExpansionStartIndex)
            return OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
                   InternetStoreMelodicExpansionCount +
                   InternetStoreSfxExpansionCount + storeIndex -
                   InternetStoreVocalExpansionStartIndex;
        if (storeIndex >= InternetStoreSfxExpansionStartIndex)
            return OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
                   InternetStoreMelodicExpansionCount + storeIndex -
                   InternetStoreSfxExpansionStartIndex;
        if (storeIndex >= InternetStoreMelodicExpansionStartIndex)
            return OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
                   storeIndex - InternetStoreMelodicExpansionStartIndex;
        return storeIndex >= InternetStoreExpansionStartIndex
            ? OriginalStoreMixerBeatCount + storeIndex -
              InternetStoreExpansionStartIndex
            : storeIndex - StoreMixerBeatStartIndex;
    }

    private static int StoreMixerBeatStoreIndex(int slot)
    {
        if (slot == StoreMixerBeatCount - 1)
            return StoreThudSfxIndex;
        if (slot >= StoreMixerBeatCountBeforeImportedAudio)
            return ImportedAudioStoreStartIndex + slot -
                   StoreMixerBeatCountBeforeImportedAudio;
        if (slot >= StoreMixerBeatCountBeforeArcadeSfx)
            return ArcadeSfxStoreStartIndex + slot -
                   StoreMixerBeatCountBeforeArcadeSfx;
        if (slot >= StoreMixerBeatCountBeforeJazz)
            return JazzHipHopStoreBeatStartIndex + slot -
                   StoreMixerBeatCountBeforeJazz;
        if (slot >= OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
                    InternetStoreMelodicExpansionCount +
                    InternetStoreSfxExpansionCount)
            return InternetStoreVocalExpansionStartIndex + slot -
                   OriginalStoreMixerBeatCount - InternetStoreExpansionCount -
                   InternetStoreMelodicExpansionCount -
                   InternetStoreSfxExpansionCount;
        if (slot >= OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
                    InternetStoreMelodicExpansionCount)
            return InternetStoreSfxExpansionStartIndex + slot -
                   OriginalStoreMixerBeatCount - InternetStoreExpansionCount -
                   InternetStoreMelodicExpansionCount;
        if (slot >= OriginalStoreMixerBeatCount + InternetStoreExpansionCount)
            return InternetStoreMelodicExpansionStartIndex + slot -
                   OriginalStoreMixerBeatCount - InternetStoreExpansionCount;
        return slot >= OriginalStoreMixerBeatCount
            ? InternetStoreExpansionStartIndex + slot -
              OriginalStoreMixerBeatCount
            : StoreMixerBeatStartIndex + slot;
    }

    private bool StoreMixerBeatContentAvailable(int storeIndex)
    {
        if (!IsStoreMixerBeatIndex(storeIndex)) return false;
        var slot = StoreMixerBeatSlot(storeIndex);
        if (storeMixerBeatContentAvailability[slot] != 0)
            return storeMixerBeatContentAvailability[slot] > 0;

        var primary = LoadStoreMixerBeatAsset(storeMixerBeatResources[slot]);
        var companionPath = StoreMixerBeatCompanionResource(slot);
        var companion = string.IsNullOrEmpty(companionPath)
            ? null
            : LoadStoreMixerBeatAsset(companionPath);
        var available = primary != null &&
                        (string.IsNullOrEmpty(companionPath) || companion != null);
        storeMixerBeatContentAvailability[slot] = (sbyte)(available ? 1 : -1);
        return available;
    }

    private bool StoreMixerBeatVisibleInCatalog(int storeIndex)
    {
        if (!StoreMixerBeatContentAvailable(storeIndex)) return false;
        var slot = StoreMixerBeatSlot(storeIndex);
        var primaryPath = storeMixerBeatResources[slot];
        var companionPath = StoreMixerBeatCompanionResource(slot) ?? "";
        var primary = LoadStoreMixerBeatAsset(primaryPath);
        var minimumDuration = IsStoreOneShotSfxIndex(storeIndex)
            ? .25f : MinimumStoreMixerBeatCatalogSeconds;
        if (primary == null || primary.length < minimumDuration)
            return false;

        // Protect the catalog from future aliases as well as the retired
        // CRATE DROP 09 slot. Two-stem products only count as duplicates when
        // both their primary and companion resources match.
        for (var earlier = 0; earlier < slot; earlier++)
        {
            if (!string.Equals(storeMixerBeatResources[earlier], primaryPath,
                    StringComparison.Ordinal)) continue;
            var earlierCompanion = StoreMixerBeatCompanionResource(earlier) ?? "";
            if (string.Equals(earlierCompanion, companionPath,
                    StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private AudioClip LoadStoreMixerBeatClip(int storeIndex)
    {
        if (!StoreMixerBeatContentAvailable(storeIndex)) return null;
        var slot = StoreMixerBeatSlot(storeIndex);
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
        if (string.IsNullOrEmpty(resourcePath)) return null;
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
        RequireMusicLibraryCapacity(StoreMixerMusicFileType(storeIndex));
    }

    private void RegisterPurchasedCatVocalizer(int storeIndex)
    {
        EnsureFirstChapterMusicLibrary();
        RegisterPurchasedCatVocalizerLoaded(storeIndex);
    }

    private bool RegisterPurchasedCatVocalizerLoaded(int storeIndex)
    {
        var grumpy = storeIndex == StoreGrumpyCatVocalizerIndex;
        var dog = storeIndex == StoreDogVocalizerIndex;
        var clip = LoadStoreReplacementVocalizerClip(storeIndex);
        if (clip == null) return false;
        var fileId = dog ? StoreDogVocalizerMusicFileId :
            grumpy ? StoreGrumpyCatVocalizerMusicFileId :
                StoreCatVocalizerMusicFileId;
        var file = FindMusicFile(fileId);
        var added = file == null;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = fileId,
                type = MusicFileType.SFX,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        file.displayName = dog ? "Dog Vocalizer.effect" : grumpy
            ? "Grumpy Cat Vocalizer.effect" : "Cat Vocalizer.effect";
        file.energy = dog ? 78f : grumpy ? 68f : 58f;
        file.chaos = dog ? 48f : grumpy ? 52f : 42f;
        file.cuteness = dog ? 64f : grumpy ? 42f : 88f;
        file.weirdness = dog ? 74f : grumpy ? 78f : 72f;
        // Public tags stay route-neutral: Cat Vocalizer may still land in a
        // Clean mix. Meme remains an injected gene instead of forcing the
        // Internet route merely because the effect was selected.
        file.tags = new List<string>
        {
            dog ? "dog" : "cat", "weird"
        };
        file.clip = clip;
        file.audioPath = "";
        file.genes = new List<AudioGene>
        {
            new AudioGene
            {
                sourceId = fileId,
                geneId = dog ? "dog" : "cat", type = GeneType.Texture,
                dominance = 100f, survival = .72f,
                tags = new List<string> { dog ? "dog" : "cat" }
            },
            new AudioGene
            {
                sourceId = fileId,
                geneId = "meme", type = GeneType.Style,
                dominance = 35f, survival = .62f,
                tags = new List<string> { "meme" }
            },
            new AudioGene
            {
                sourceId = fileId,
                geneId = "weird", type = GeneType.Texture,
                dominance = 30f, survival = .58f,
                tags = new List<string> { "weird" }
            }
        };
        if (added) SaveFirstChapterMusicLibrary();
        return added;
    }

    private void RegisterPurchasedOiiaVocalizer()
    {
        EnsureFirstChapterMusicLibrary();
        RegisterPurchasedOiiaVocalizerLoaded();
    }

    private bool RegisterPurchasedOiiaVocalizerLoaded()
    {
        var clip = LoadStoreOiiaVocalizerClip();
        if (clip == null) return false;
        var file = FindMusicFile(StoreOiiaVocalizerMusicFileId);
        var added = file == null;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = StoreOiiaVocalizerMusicFileId,
                type = MusicFileType.SFX,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        file.displayName = "OIIA Vocalizer.effect";
        file.energy = 72f;
        file.chaos = 68f;
        file.cuteness = 76f;
        file.weirdness = 94f;
        file.tags = new List<string> { "oiia", "meme", "weird" };
        file.clip = clip;
        file.audioPath = "";
        file.genes = new List<AudioGene>
        {
            new AudioGene
            {
                sourceId = StoreOiiaVocalizerMusicFileId,
                geneId = "oiia", type = GeneType.Texture,
                dominance = 100f, survival = .78f,
                tags = new List<string> { "oiia", "meme" }
            },
            new AudioGene
            {
                sourceId = StoreOiiaVocalizerMusicFileId,
                geneId = "meme", type = GeneType.Style,
                dominance = 70f, survival = .70f,
                tags = new List<string> { "meme" }
            }
        };
        if (added) SaveFirstChapterMusicLibrary();
        return added;
    }

    private void RegisterPurchasedBackboardBeat()
    {
        EnsureFirstChapterMusicLibrary();
        RegisterPurchasedBackboardBeatLoaded();
        RequireMusicLibraryCapacity(MusicFileType.Beat);
    }

    private bool RegisterPurchasedBackboardBeatLoaded()
    {
        var clip = LoadBeatClip(BackboardBeatIndex, false);
        if (clip == null) return false;
        var file = FindMusicFile(StoreBackboardBeatMusicFileId);
        var added = file == null;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = StoreBackboardBeatMusicFileId,
                type = MusicFileType.Beat,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        file.displayName = "Backboard Beat.wav";
        file.bpm = beatBpms[BackboardBeatIndex];
        file.energy = 72f;
        file.chaos = 18f;
        file.darkness = 46f;
        file.aggression = 58f;
        file.tags = new List<string> { "beat", "store", "mastered" };
        file.clip = clip;
        file.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(file);
        file.vibeProfile = StoreDesktopAuthoredVibeProfile(file,
            StoreBackboardBeatIndex);
        file.vibeManualOverride = true;
        file.vibeAutoGenerated = false;
        file.vibeConfidence = .94f;
        file.beatProduction = BeatProductionScoringPolicy.Analyze(
            new[] { file });
        var needsAudioCopy = string.IsNullOrWhiteSpace(file.audioPath) ||
                             !File.Exists(file.audioPath);
        if (needsAudioCopy) WriteMusicFileClip(file);
        if (added || needsAudioCopy) SaveFirstChapterMusicLibrary();
        return added;
    }

    private bool RegisterPurchasedStoreMixerBeatLoaded(int storeIndex)
    {
        if (!StoreMixerBeatContentAvailable(storeIndex)) return false;
        var slot = StoreMixerBeatSlot(storeIndex);
        var id = $"store_mixer_beat_{slot + 1:00}";
        var file = FindMusicFile(id);
        var added = file == null;
        var desiredType = StoreMixerMusicFileType(storeIndex);
        var classificationChanged = file != null && file.type != desiredType;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = id,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        PopulateStoreMixerBeatMetadata(file, storeIndex, slot);
        file.clip = LoadStoreMixerBeatClip(storeIndex) ?? file.clip;
        var hadVocalProduction = file.vocalProduction != null &&
                                 file.vocalProduction.vocalSourceCount > 0;
        file.beatProduction = desiredType == MusicFileType.Beat
            ? BeatProductionScoringPolicy.Analyze(new[] { file }) : null;
        file.vocalProduction = desiredType == MusicFileType.Vocal
            ? VocalProductionScoringPolicy.Analyze(new[] { file }, null) : null;
        var needsAudioCopy = file.clip != null &&
                             (string.IsNullOrWhiteSpace(file.audioPath) ||
                              !File.Exists(file.audioPath));
        if (needsAudioCopy) WriteMusicFileClip(file);
        if (added || classificationChanged || needsAudioCopy ||
            desiredType == MusicFileType.Vocal && !hadVocalProduction)
            SaveFirstChapterMusicLibrary();
        return added;
    }

    private void PopulateStoreMixerBeatMetadata(MusicFileData file,
        int storeIndex, int slot)
    {
        if (file == null || slot < 0 || slot >= StoreMixerBeatCount) return;
        var desiredType = StoreMixerMusicFileType(storeIndex);
        file.type = desiredType;
        file.displayName = storeMixerBeatFileNames[slot];
        file.bpm = storeMixerBeatBpms[slot];
        var storeBeatKey = StoreMixerBeatKey(slot);
        if (!string.IsNullOrEmpty(storeBeatKey)) file.key = storeBeatKey;
        file.energy = new[]
            { 82f, 68f, 90f, 74f, 86f, 78f, 80f, 76f, 74f,
              88f, 74f, 60f, 66f, 70f, 62f, 84f, 92f, 78f, 64f,
              58f, 64f, 56f, 52f, 72f, 76f, 68f, 80f, 92f, 86f,
              74f, 72f, 74f, 62f, 86f, 68f, 62f, 58f, 62f, 76f, 72f,
              68f,
              72f, 74f, 58f, 82f, 84f, 90f, 48f, 76f, 96f, 88f,
              88f, 72f, 66f, 76f, 82f }[slot];
        file.chaos = new[]
            { 22f, 15f, 30f, 18f, 28f, 20f, 22f, 18f, 16f,
              26f, 16f, 10f, 18f, 22f, 12f, 20f, 24f, 20f, 14f,
              8f, 10f, 20f, 12f, 16f, 12f, 20f, 24f, 32f, 26f,
              14f, 20f, 24f, 14f, 26f, 18f, 12f, 9f, 10f, 16f, 20f,
              22f,
              62f, 38f, 32f, 54f, 70f, 74f, 18f, 58f, 86f, 78f,
              18f, 24f, 12f, 26f, 18f }[slot];
        file.darkness = new[]
            { 68f, 38f, 54f, 72f, 58f, 48f, 52f, 62f, 66f,
              54f, 66f, 48f, 58f, 62f, 72f, 46f, 50f, 68f, 64f,
              38f, 44f, 56f, 48f, 34f, 26f, 38f, 48f, 72f, 66f,
              30f, 32f, 38f, 30f, 58f, 72f, 68f, 30f, 34f, 54f, 46f,
              34f,
              46f, 22f, 62f, 56f, 72f, 76f, 28f, 68f, 70f, 42f,
              54f, 42f, 34f, 58f, 64f }[slot];
        file.aggression = new[]
            { 76f, 52f, 84f, 62f, 82f, 72f, 74f, 68f, 64f,
              80f, 64f, 52f, 66f, 70f, 58f, 78f, 88f, 74f, 60f,
              42f, 48f, 38f, 34f, 44f, 38f, 50f, 76f, 88f, 82f,
              46f, 40f, 46f, 42f, 82f, 56f, 42f, 28f, 32f, 68f, 64f,
              40f,
              38f, 20f, 30f, 62f, 72f, 82f, 12f, 76f, 98f, 86f,
              82f, 58f, 44f, 62f, 88f }[slot];
        file.tags = desiredType == MusicFileType.SFX
            ? storeIndex == FirstChapterWoohSfxStoreIndex
                ? new List<string>
                    { "sfx", "one-shot", "vocal-shot", "wooh", "store" }
                : IsArcadeSfxStoreIndex(storeIndex) ||
                  IsImportedAudioStoreSfxIndex(storeIndex) ||
                  storeIndex == StoreThudSfxIndex
                    ? new List<string>
                        { "sfx", "one-shot", "store", "sound-effect" }
                    : new List<string> { "sfx", "one-shot", "internet" }
            : desiredType == MusicFileType.Vocal
                ? storeIndex == FirstChapterMaleVocalStoreIndex
                    ? new List<string>
                        { "vocal", "male", "dry", "loop", "break", "store" }
                    : storeIndex == FirstChapterClubVocalStoreIndex
                        ? new List<string>
                            { "vocal", "dry", "loop", "club", "store" }
                    : storeIndex == ImportedAudioStoreStartIndex + 1
                        ? new List<string>
                        {
                            "vocal", "male", "dry", "loop", "freestyle",
                            "store"
                        }
                    : new List<string> { "vocal", "hook", "internet" }
                : IsJazzHipHopStoreBeatIndex(storeIndex)
                    ? new List<string>
                    {
                        "beat", "jazz", "jazz-hiphop", "boom-bap", "organic",
                        "vinyl", slot == StoreMixerBeatCountBeforeJazz
                            ? "piano" : "electric-piano", "chord-loop"
                    }
                : slot >= OriginalStoreMixerBeatCount +
                    InternetStoreExpansionCount
                    ? new List<string>
                        { "beat", "internet", "melodic-loop", "stutter" }
                : slot >= 19 && slot <= 22
            ? new List<string> { "beat", "organic", "hip-hop", "stem-kit" }
                : slot >= OriginalStoreMixerBeatCount
                ? new List<string> { "beat", "internet", "vocal-sample" }
                : new List<string> { "beat" };
        // This imported one-shot is the Track 05 authored 808. Keep its
        // production role as metadata instead of relying on its filename.
        if (storeIndex == Track05Required808StoreIndex)
            file.tags.Add("808");
        if (desiredType == MusicFileType.Beat ||
            desiredType == MusicFileType.Vocal)
        {
            // The store's visible style label is also production data. This
            // lets matching Beat and Vocal purchases contribute to contracts
            // such as DREAM's required Trap style.
            var styleTag = StoreDesktopStyleTag(storeIndex, true)
                .Trim().ToLowerInvariant().Replace(' ', '_');
            if (!string.IsNullOrEmpty(styleTag)) file.tags.Add(styleTag);
            file.musicDNA = new MusicDNA();
            MusicDNASystem.EnsureAssetDNA(file);
        }
        file.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(file);
        if (IsJazzHipHopStoreBeatIndex(storeIndex))
        {
            file.musicDNA = new MusicDNA();
            MusicDNASystem.EnsureAssetDNA(file);
            file.musicDNA.Set("jazz_hiphop", 90f);
            file.musicDNA.Set("boom_bap", 78f);
            file.musicDNA.Set("swing", 82f);
            file.musicDNA.Set("groove", 76f);
            file.musicDNA.Set("warmth", 84f);
            file.musicDNA.Set("rawness", 66f);
            file.musicDNA.Set(slot == StoreMixerBeatCountBeforeJazz
                ? "acoustic_piano" : "electric_piano", 88f);
        }
        if (StoreDesktopHasCreativeMeta(storeIndex))
        {
            file.vibeProfile = StoreDesktopAuthoredVibeProfile(file,
                storeIndex);
            file.vibeManualOverride = true;
            file.vibeAutoGenerated = false;
            file.vibeConfidence = .94f;
        }
        else
        {
            file.vibeManualOverride = false;
            VibeProfileResolver.RebuildMaterialVibe(file);
        }
    }

    private static bool IsStoreOneShotSfxIndex(int storeIndex)
    {
        return storeIndex == StoreMixerBeatStartIndex + 11 ||
               storeIndex == InternetStoreExpansionStartIndex ||
               storeIndex == InternetStoreExpansionStartIndex + 1 ||
               storeIndex == InternetStoreExpansionStartIndex + 2 ||
               storeIndex == InternetStoreExpansionStartIndex + 6 ||
               storeIndex >= InternetStoreSfxExpansionStartIndex &&
               storeIndex < InternetStoreSfxExpansionStartIndex +
                            InternetStoreSfxExpansionCount ||
               storeIndex == FirstChapterWoohSfxStoreIndex ||
               IsImportedAudioStoreSfxIndex(storeIndex) ||
               IsArcadeSfxStoreIndex(storeIndex) ||
               storeIndex == StoreThudSfxIndex;
    }

    private static bool IsStoreVocalHookIndex(int storeIndex)
    {
        return storeIndex == StoreMixerBeatStartIndex + 12 ||
               storeIndex == StoreMixerBeatStartIndex + 13 ||
               storeIndex >= InternetStoreVocalExpansionStartIndex &&
               storeIndex < InternetStoreVocalExpansionStartIndex +
                            InternetStoreVocalExpansionCount ||
               IsFirstChapterVocalStoreIndex(storeIndex) ||
               storeIndex == ImportedAudioStoreStartIndex + 1;
    }

    private static MusicFileType StoreMixerMusicFileType(int storeIndex)
    {
        return IsStoreOneShotSfxIndex(storeIndex) ? MusicFileType.SFX :
            IsStoreVocalHookIndex(storeIndex) ? MusicFileType.Vocal :
            MusicFileType.Beat;
    }

    private static string StoreMixerBeatKey(int slot)
    {
        switch (slot)
        {
            case 12: return "E minor";
            case 13: return "F# minor";
            case 19: return "D minor";
            case 20: return "C minor";
            case 21: return "D minor";
            case 22: return "A minor";
            case 27:
            case 28: return "G# minor";
            case 30: return "C";
            case 31: return "B";
            case 36:
            case 37: return "Eb major";
            case StoreMixerBeatCountBeforeArcadeSfx + 3:
                return "C# minor";
            case StoreMixerBeatCountBeforeImportedAudio: return "F";
            case StoreMixerBeatCountBeforeImportedAudio + 1: return "D#";
            default: return "";
        }
    }

    private void SyncPurchasedStoreBeats()
    {
        MigrateRetiredStoreBeatPurchases();
        var removedLockedContent = false;
        if (BackboardBeatOwned)
            RegisterPurchasedBackboardBeatLoaded();
        else
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null && file.id == StoreBackboardBeatMusicFileId) > 0;
        for (var slot = 0; slot < StoreMixerBeatCount; slot++)
        {
            var storeIndex = StoreMixerBeatStoreIndex(slot);
            if (StoreMixerBeatContentAvailable(storeIndex) &&
                storeIndex < storePurchased.Length && storePurchased[storeIndex])
            {
                RegisterPurchasedStoreMixerBeatLoaded(storeIndex);
                continue;
            }

            var lockedId = $"store_mixer_beat_{slot + 1:00}";
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null && file.id == lockedId) > 0;
        }
        if (StoreCatVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreCatVocalizerIndex])
            RegisterPurchasedCatVocalizerLoaded(StoreCatVocalizerIndex);
        else
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null && file.id == StoreCatVocalizerMusicFileId) > 0;
        if (StoreGrumpyCatVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreGrumpyCatVocalizerIndex])
            RegisterPurchasedCatVocalizerLoaded(StoreGrumpyCatVocalizerIndex);
        else
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null &&
                file.id == StoreGrumpyCatVocalizerMusicFileId) > 0;
        if (StoreOiiaVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreOiiaVocalizerIndex])
            RegisterPurchasedOiiaVocalizerLoaded();
        else
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null &&
                file.id == StoreOiiaVocalizerMusicFileId) > 0;
        if (StoreDogVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreDogVocalizerIndex])
            RegisterPurchasedCatVocalizerLoaded(StoreDogVocalizerIndex);
        else
            removedLockedContent |= firstChapterMusicLibrary.RemoveAll(file =>
                file != null &&
                file.id == StoreDogVocalizerMusicFileId) > 0;
        if (removedLockedContent) SaveFirstChapterMusicLibrary();
    }

    private void MigrateRetiredStoreBeatPurchases()
    {
        if (DuplicateCrateDrop09StoreIndex >= storePurchased.Length ||
            CanonicalCrateBeat09StoreIndex >= storePurchased.Length ||
            !storePurchased[DuplicateCrateDrop09StoreIndex]) return;
        storePurchased[CanonicalCrateBeat09StoreIndex] = true;
        storePurchased[DuplicateCrateDrop09StoreIndex] = false;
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
        if (context == 3 || context == 4)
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
                : context == 4
                    ? file.type == MusicFileType.Beat
                        ? SettingsText("音效编排已完成 · 请为新 BEAT 命名",
                            "SFX ARRANGEMENT COMPLETE · NAME YOUR NEW BEAT")
                        : SettingsText("音效编排已完成 · 请为新成品命名",
                            "SFX ARRANGEMENT COMPLETE · NAME YOUR NEW MASTER")
                    : SettingsText("混音已完成 · 请为成品命名",
                        "MIX COMPLETE · NAME YOUR MASTER");
    }

    private void DrawMusicFileNamingModal()
    {
        if (!MusicFileNamingOpen()) return;
        GUI.enabled = true;
        GUI.color = new Color(.001f, .002f, .007f, .92f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        // One shared save surface for Beat, vocal and master documents.  Its
        // proportions intentionally mirror the wide hardware card used by
        // the rest of the production UI, while leaving the work visible
        // behind the modal.
        var panel = new Rect(125f, 114f, 930f, 532f);
        DrawBeatChassisPanel(panel, true);
        GUI.color = new Color(.006f, .008f, .017f, .99f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 12f,
            panel.width - 24f, panel.height - 24f), whiteTexture);
        GUI.color = Color.white;

        var typeLabel = pendingMusicFileNameContext == 1
            ? SettingsText("BEAT 作品", "BEAT FILE")
            : pendingMusicFileNameContext == 2
                ? SettingsText("人声录音", "VOCAL TAKE")
                : pendingMusicFileNameContext == 4
                    ? pendingMusicFileNameTarget.type == MusicFileType.Beat
                        ? SettingsText("带音效的 BEAT", "SFX BEAT")
                        : SettingsText("音效成品", "SFX MASTER")
                    : SettingsText("混音成品", "MIXED MASTER");
        var headingStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.Label(new Rect(panel.x + 52f, panel.y + 34f,
                panel.width - 104f, 38f),
            SettingsText($"命名 // {typeLabel}", $"NAME // {typeLabel}"),
            headingStyle);

        var field = new Rect(panel.x + 52f, panel.y + 82f,
            panel.width - 104f, 70f);
        GUI.color = new Color(.055f, .055f, .085f, .99f);
        GUI.DrawTexture(field, whiteTexture);
        GUI.color = new Color(.54f, .62f, 1f);
        DrawOutline(field, 2f);
        GUI.color = Color.white;
        var inputStyle = new GUIStyle(GUI.skin.textField)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(20, 20, 10, 10),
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

        DrawMusicFileNamingVibes(panel);

        var cancel = MusicFileNamingButtonRect(panel, true);
        var confirm = MusicFileNamingButtonRect(panel, false);
        var waitingForVocalTranscript = pendingMusicFileNameContext == 2 &&
                                        isTranscribing;
        var cancelLabel = SettingsText("取消\nCANCEL", "CANCEL");
        var confirmLabel = waitingForVocalTranscript
            ? SettingsText("等待完整转录…\nWAITING", "WAITING FOR TRANSCRIPT…")
            : SettingsText("确认保存\nSAVE", "SAVE");
        if (UiButton(cancel, cancelLabel,
                MusicFileNamingButtonStyle(cancel, cancelLabel)))
            CancelMusicFileNaming();
        var namingWasEnabled = GUI.enabled;
        GUI.enabled = namingWasEnabled && !waitingForVocalTranscript;
        if (UiButton(confirm, confirmLabel,
                MusicFileNamingButtonStyle(confirm, confirmLabel)))
            CommitMusicFileName(false);
        GUI.enabled = namingWasEnabled;

        if (MusicFileNamingOpen() && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter) &&
            !waitingForVocalTranscript)
        {
            CommitMusicFileName(false);
            Event.current.Use();
        }
        GUI.color = Color.white;
    }

    private void DrawMusicFileNamingVibes(Rect panel)
    {
        var profile = pendingMusicFileNameTarget?.vibeProfile;
        if (pendingMusicFileNameTarget != null &&
            !pendingMusicFileNameTarget.vibeManualOverride &&
            !pendingMusicFileNameTarget.vibeAutoGenerated)
        {
            VibeProfileResolver.RebuildMaterialVibe(
                pendingMusicFileNameTarget);
            profile = pendingMusicFileNameTarget.vibeProfile;
        }

        // A finished mixer master also exposes the genre inferred from its
        // final eight-dimensional vibe profile. Beat and vocal documents keep
        // the simpler naming surface because they are ingredients, not songs.
        var showsGenre = pendingMusicFileNameContext == 3 &&
                         pendingMusicFileNameTarget?.type ==
                         MusicFileType.FullMix;
        if (showsGenre)
        {
            var genre = SongGenreResolver.Resolve(profile);
            var genreName = SongGenreResolver.GenreLabel(genre.genre,
                UsesEnglishContent());
            if (genre.secondaryGenre != SongGenre.Undefined)
                genreName += " + " + SongGenreResolver.GenreLabel(
                    genre.secondaryGenre, UsesEnglishContent());
            var genreRect = new Rect(panel.x + 52f, panel.y + 170f,
                panel.width - 104f, 36f);
            GUI.color = new Color(.09f, .055f, .14f, .98f);
            GUI.DrawTexture(genreRect, whiteTexture);
            GUI.color = new Color(.72f, .40f, .94f);
            DrawOutline(genreRect, 1f);
            GUI.color = Color.white;
            var genreStyle = new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false
            };
            genreStyle.normal.textColor = new Color(.96f, .55f, .78f);
            GUI.Label(genreRect,
                SettingsText($"风格判定 // {genreName}",
                    $"STYLE // {genreName}"), genreStyle);
        }

        var genreOffset = showsGenre ? 40f : 0f;

        var sectionStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        sectionStyle.normal.textColor = new Color(.82f, .76f, .94f);
        GUI.Label(new Rect(panel.x + 52f, panel.y + 182f + genreOffset,
                panel.width - 104f, 30f),
            SettingsText("主要氛围 // TOP 3 VIBE",
                "PRIMARY VIBES // TOP 3"), sectionStyle);

        var top = StoreDesktopTopVibeIndices(profile);
        var rowColors = new[]
        {
            new Color(.92f, .28f, .60f),
            new Color(.60f, .28f, .96f),
            new Color(1f, .36f, .16f)
        };
        var labelStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        labelStyle.normal.textColor = new Color(.82f, .79f, .92f);
        var scoreStyle = new GUIStyle(labelStyle)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleRight
        };

        for (var rank = 0; rank < 3; rank++)
        {
            var value = Mathf.Clamp(StoreDesktopVibeValue(profile, top[rank]),
                0f, 100f);
            var y = panel.y + 226f + genreOffset + rank * 45f;
            GUI.Label(new Rect(panel.x + 116f, y, 205f, 30f),
                StoreDesktopVibeLabel(top[rank]), labelStyle);

            var track = new Rect(panel.x + 330f, y + 4f, 420f, 22f);
            GUI.color = new Color(.12f, .09f, .18f);
            GUI.DrawTexture(track, whiteTexture);
            GUI.color = new Color(.27f, .21f, .36f);
            DrawOutline(track, 1f);
            GUI.color = rowColors[rank];
            GUI.DrawTexture(new Rect(track.x, track.y,
                track.width * value / 100f, track.height), whiteTexture);
            GUI.color = Color.white;

            scoreStyle.normal.textColor = rowColors[rank];
            GUI.Label(new Rect(panel.x + 772f, y - 1f, 60f, 34f),
                Mathf.RoundToInt(value).ToString(), scoreStyle);
        }
    }

    private static Rect MusicFileNamingButtonRect(Rect panel, bool useDefault)
    {
        const float sideInset = 52f;
        const float gap = 20f;
        const float height = 76f;
        const float bottomInset = 38f;
        var width = Mathf.Max(1f,
            (panel.width - sideInset * 2f - gap) * .5f);
        var x = useDefault
            ? panel.x + sideInset
            : panel.xMax - sideInset - width;
        return new Rect(x, panel.yMax - bottomInset - height,
            width, height);
    }

    private GUIStyle MusicFileNamingButtonStyle(Rect rect, string label)
    {
        var style = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 19,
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

    private void CancelMusicFileNaming()
    {
        var context = pendingMusicFileNameContext;
        if (!MusicFileNamingOpen()) return;

        pendingMusicFileNameTarget = null;
        pendingMusicFileNameContext = 0;
        pendingMusicFileNameInput = "";
        pendingMusicFileNameFocus = false;
        GUI.FocusControl("");

        status = context == 1
            ? SettingsText("已取消命名 · 返回 BEAT 制作",
                "NAMING CANCELED · BACK TO BEAT MAKER")
            : context == 2
                ? SettingsText("已取消命名 · 返回录音页面",
                    "NAMING CANCELED · BACK TO RECORDING")
                : context == 4
                    ? SettingsText("已取消命名 · 返回音效器",
                        "NAMING CANCELED · BACK TO SFX SAMPLER")
                    : SettingsText("已取消命名 · 返回混音页面",
                        "NAMING CANCELED · BACK TO MIXER");
        if (context == 1 && stage == Stage.Beat)
            RestartBeatFromDownbeat();
    }

    private void CommitMusicFileName(bool useDefault)
    {
        var file = pendingMusicFileNameTarget;
        var context = pendingMusicFileNameContext;
        if (file == null || context <= 0) return;
        if (context == 2 && isTranscribing)
        {
            status = SettingsText(
                "正在等待完整 Take 转录 · 完成后即可确认名称",
                "WAITING FOR THE FULL-TAKE TRANSCRIPT · CONFIRM WHEN IT FINISHES");
            return;
        }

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
            status = context == 4
                ? file.type == MusicFileType.Beat
                    ? SettingsText($"带音效的 BEAT 已命名并保存 · {file.displayName}",
                        $"SFX BEAT NAMED AND SAVED · {file.displayName}")
                    : SettingsText($"音效成品已命名并保存 · {file.displayName}",
                        $"SFX MASTER NAMED AND SAVED · {file.displayName}")
                : SettingsText($"混音成品已命名并保存 · {file.displayName}",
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

    private static bool IsReplacementVocalizerFile(MusicFileData file)
    {
        return file != null &&
               (file.id == StoreCatVocalizerMusicFileId ||
                file.id == StoreGrumpyCatVocalizerMusicFileId ||
                file.id == StoreOiiaVocalizerMusicFileId ||
                file.id == StoreDogVocalizerMusicFileId);
    }

    private static bool IsOiiaVocalizerFile(MusicFileData file)
    {
        return file != null && file.id == StoreOiiaVocalizerMusicFileId;
    }

    private static bool IsDogVocalizerFile(MusicFileData file)
    {
        return file != null && file.id == StoreDogVocalizerMusicFileId;
    }

    private static bool IsProtectedStoreMixerFile(MusicFileData file)
    {
        return IsProtectedStoreMixerBeat(file) ||
               IsReplacementVocalizerFile(file);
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
                    row.width - 284f, 24f),
                new GUIContent(file.displayName, file.displayName),
                phoneButtonLabelStyle);
            GUI.Label(new Rect(row.x + 18f, row.y + 31f,
                    row.width - 284f, 18f), MusicFileDescriptor(file),
                phoneNavStyle);

            var playRect = new Rect(row.xMax - 254f, row.y + 8f, 92f, 40f);
            var playText = SettingsText("试听", "PLAY");
            if (UiButton(playRect, playText,
                    FitStoreButtonStyle(buttonStyle, playRect, playText)))
                ToggleAlchemySourcePreview(file);

            var protectedFile = IsProtectedStoreMixerFile(file);
            GUI.enabled = !protectedFile;
            var deleteRect = new Rect(row.xMax - 148f, row.y + 8f, 136f, 40f);
            var deleteText = protectedFile
                ? SettingsText("保留素材", "PROTECTED")
                : SettingsText("删除", "DELETE");
            if (UiButton(deleteRect, deleteText,
                    FitStoreButtonStyle(buttonStyle, deleteRect, deleteText)))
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
        if (file == null || IsProtectedStoreMixerFile(file)) return;
        StopAlchemySourcePreview();
        if (StitchModeActive)
        {
            StopStitchPreview();
            for (var index = stitchMode.Project.clips.Count - 1;
                 index >= 0; index--)
                if (stitchMode.Project.clips[index]?.sourceFileId == file.id)
                    stitchMode.RemoveAt(index);
            stitchSelectedClipIndex = -1;
        }
        // Result playback has no source-preview ID, so stop and detach it too.
        if (vocalSource != null && file.clip != null && vocalSource.clip == file.clip)
        {
            vocalSource.Stop();
            vocalSource.clip = null;
        }

        for (var slot = 0; slot < mixAlchemySlotIds.Count; slot++)
            if (mixAlchemySlotIds[slot] == file.id)
            {
                mixAlchemySlotIds[slot] = "";
                mixAlchemySlotVolumes[slot] = 1f;
                mixAlchemySlotBpms[slot] = 0f;
            }
        if (mixAlchemyInsertEffectId == file.id)
            mixAlchemyInsertEffectId = "";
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
        studioToastCenteredUntil = studioToastUntil;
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
            // With play-mode hot reload the non-serialized list can be rebuilt
            // before the delayed career restore clears the loaded flag. Reload
            // durable metadata before any ownership sync is allowed to save.
            if (firstChapterMusicLibrary.Count == 0 &&
                File.Exists(MusicLibraryMetadataPath()))
            {
                firstChapterMusicLibraryLoaded = false;
                EnsureFirstChapterMusicLibrary();
                return;
            }
            // Domain reload can preserve this bool while recreating the
            // readonly list. Career ownership is authoritative, so repair any
            // purchased store files that are missing from the live library.
            if (PurchasedStoreBeatLibraryNeedsRepair())
                SyncPurchasedStoreBeats();
            if (AlteredExclusiveSfxLibraryNeedsRepair())
                SyncAlteredExclusiveSfxLibrary();
            EnsureProducerFeatTaskBeat();
            EnsureBuiltInRapVocal();
            var recoveredOrphanedAudio = RecoverOrphanedMusicAudioRecords();
            if (UpgradeSavedTaskRelevanceScores() || recoveredOrphanedAudio)
                SaveFirstChapterMusicLibrary();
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
                var migratedAlteredSongMetadata = false;
                firstChapterMusicLibrary.AddRange(validFiles);
                foreach (var file in firstChapterMusicLibrary)
                {
                    if (file.alteredStateData == null &&
                        EnsureAlteredSongMetadata(file))
                        migratedAlteredSongMetadata = true;
                    file.RestoreReactionProfile();
                    MixGeneticsSystem.EnsureSeedGenes(file);
                    VibeProfileResolver.RebuildMaterialVibe(file);
                    EnsureMusicFileClip(file);
                }
                // A rendered stitch normally loads its cached WAV like any
                // other Beat. If missing, rebuild after source files load.
                for (var pass = 0; pass < firstChapterMusicLibrary.Count; pass++)
                {
                    var rebuiltAny = false;
                    foreach (var file in firstChapterMusicLibrary)
                    {
                        if (file?.stitchProject == null || file.clip != null)
                            continue;
                        if (TryRebuildStitchClip(file)) rebuiltAny = true;
                    }
                    if (!rebuiltAny) break;
                }
                var repairedTaskRelevance = UpgradeSavedTaskRelevanceScores();
                if (removedCorruptFiles || migratedAlteredSongMetadata ||
                    repairedTaskRelevance)
                    SaveFirstChapterMusicLibrary();
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Music library load failed: {exception.Message}");
        }
        SyncPurchasedStoreBeats();
        SyncAlteredExclusiveSfxLibrary();
        EnsureProducerFeatTaskBeat();
        EnsureBuiltInRapVocal();
        if (RecoverOrphanedMusicAudioRecords())
            SaveFirstChapterMusicLibrary();
        RefreshMusicLibraryCapacityState();
    }

    private bool RecoverOrphanedMusicAudioRecords()
    {
        var directory = MusicLibraryDirectory();
        if (!Directory.Exists(directory)) return false;
        var changed = false;
        foreach (var path in Directory.GetFiles(directory, "*.wav")
                     .OrderBy(value => value, StringComparer.Ordinal))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(id) || FindMusicFile(id) != null ||
                id.StartsWith("store_", StringComparison.OrdinalIgnoreCase) ||
                id.StartsWith("builtin_", StringComparison.OrdinalIgnoreCase))
                continue;

            MusicFileType type;
            var tags = new List<string>();
            if (id.StartsWith("vocal_", StringComparison.OrdinalIgnoreCase))
            {
                type = MusicFileType.Vocal;
                tags.Add("vocal");
                tags.Add("recovered");
            }
            else if (id.StartsWith("beat_", StringComparison.OrdinalIgnoreCase))
            {
                type = MusicFileType.Beat;
                tags.Add("beat");
                tags.Add("recovered");
            }
            else if (id.StartsWith("mix_", StringComparison.OrdinalIgnoreCase) ||
                     id.StartsWith("sfxmix_", StringComparison.OrdinalIgnoreCase))
            {
                type = MusicFileType.FullMix;
                tags.Add("mix");
                tags.Add("recovered");
            }
            else continue;

            var releasedIds = modularRoomController == null ||
                              modularRoomController.CurrentState == null
                ? Array.Empty<string>()
                : modularRoomController.CurrentState.releasedSongIds ??
                  Array.Empty<string>();
            var file = new MusicFileData
            {
                id = id,
                displayName = Path.GetFileName(path),
                type = type,
                audioPath = path,
                generation = 0,
                tags = tags,
                hasBeenReleased = Array.IndexOf(releasedIds, id) >= 0
            };
            firstChapterMusicLibrary.Add(file);
            EnsureMusicFileClip(file);
            MixGeneticsSystem.EnsureSeedGenes(file);
            VibeProfileResolver.RebuildMaterialVibe(file);
            changed = true;
        }
        return changed;
    }

    private bool UpgradeSavedTaskRelevanceScores()
    {
        var changed = false;
        foreach (var file in firstChapterMusicLibrary)
        {
            if (file == null || file.lyricTaskRelevanceScore < 0 ||
                file.lyricTaskRelevanceScoreVersion >=
                TaskLyricRelevancePolicy.CurrentCompletedDraftScoreVersion)
                continue;
            var taskIndex = ResolveMusicFileLyricTaskIndex(file);
            if (taskIndex != 3) continue;
            var draft = ResolveMusicFileLyrics(file, false);
            var repaired = TaskLyricRelevancePolicy
                .ReconcileSavedCompletedDraftScore(taskIndex, draft,
                    file.lyricTaskRelevanceScore,
                    file.lyricTaskRelevanceScoreVersion);
            if (!TaskReleaseReadinessPolicy.HasCompleteLyricDraft(draft))
                continue;
            file.lyricTaskRelevanceScore = repaired;
            file.lyricTaskRelevanceScoreVersion =
                TaskLyricRelevancePolicy.CurrentCompletedDraftScoreVersion;
            changed = true;
        }
        return changed;
    }

    private bool EnsureBuiltInRapVocal()
    {
        var clip = Resources.Load<AudioClip>(BuiltInRapVocalResource);
        if (clip == null) return false;
        var file = FindMusicFile(BuiltInRapVocalMusicFileId);
        var added = file == null;
        if (file == null)
        {
            file = new MusicFileData
            {
                id = BuiltInRapVocalMusicFileId,
                type = MusicFileType.Vocal,
                generation = 0
            };
            firstChapterMusicLibrary.Add(file);
        }
        file.displayName = BuiltInRapVocalFileName;
        file.type = MusicFileType.Vocal;
        file.bpm = 146f;
        file.key = "C# minor";
        file.energy = 72f;
        file.chaos = 12f;
        file.darkness = 54f;
        file.aggression = 74f;
        file.vocalDensity = 88f;
        file.tags = new List<string>
            { "vocal", "rap", "dry", "built-in" };
        file.clip = clip;
        if (file.genes == null) file.genes = new List<AudioGene>();
        MixGeneticsSystem.EnsureSeedGenes(file);
        var needsAudioCopy = string.IsNullOrWhiteSpace(file.audioPath) ||
                             !File.Exists(file.audioPath);
        if (needsAudioCopy) WriteMusicFileClip(file);
        if (added || needsAudioCopy) SaveFirstChapterMusicLibrary();
        return added;
    }

    private bool PurchasedStoreBeatLibraryNeedsRepair()
    {
        MigrateRetiredStoreBeatPurchases();
        if (StoreCatVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreCatVocalizerIndex] &&
            FindMusicFile(StoreCatVocalizerMusicFileId) == null)
            return true;
        if (StoreGrumpyCatVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreGrumpyCatVocalizerIndex] &&
            FindMusicFile(StoreGrumpyCatVocalizerMusicFileId) == null)
            return true;
        if (StoreOiiaVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreOiiaVocalizerIndex] &&
            FindMusicFile(StoreOiiaVocalizerMusicFileId) == null)
            return true;
        if (StoreDogVocalizerIndex < storePurchased.Length &&
            storePurchased[StoreDogVocalizerIndex] &&
            FindMusicFile(StoreDogVocalizerMusicFileId) == null)
            return true;
        if (BackboardBeatOwned &&
            FindMusicFile(StoreBackboardBeatMusicFileId) == null)
            return true;
        for (var slot = 0; slot < StoreMixerBeatCount; slot++)
        {
            var storeIndex = StoreMixerBeatStoreIndex(slot);
            if (!StoreMixerBeatContentAvailable(storeIndex)) continue;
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

    private void SaveFirstChapterMusicLibrary(bool allowDuringHotReload = false)
    {
        // The pre-reload callback gets one explicit write while the complete
        // live list still exists. All post-reload sync writes wait until the
        // durable library has been restored, otherwise they can replace it
        // with only built-in/recovered files and erase BPM/name provenance.
        if (suppressCareerSaveForTitleReload ||
            (!allowDuringHotReload && CareerSaveSuppressedForHotReload()))
            return;
        try
        {
            Directory.CreateDirectory(MusicLibraryDirectory());
            foreach (var file in firstChapterMusicLibrary)
            {
                if (file == null) continue;
                VibeProfileResolver.RebuildMaterialVibe(file);
                file.CaptureReactionProfile();
            }
            var data = new MusicFileLibraryData
                { files = new List<MusicFileData>(firstChapterMusicLibrary) };
            var path = MusicLibraryMetadataPath();
            var temporaryPath = path + ".tmp";
            var backupPath = path + ".bak";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Copy(path, backupPath, true);
            File.Copy(temporaryPath, path, true);
            File.Delete(temporaryPath);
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
        if (IsReplacementVocalizerFile(file))
            return "VOCAL FX";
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
        {
            mixAlchemySlotIds[slot] = "";
            mixAlchemySlotVolumes[slot] = 1f;
            mixAlchemySlotBpms[slot] = 0f;
        }
        mixAlchemyInsertEffectId = "";
        mixAlchemyInsertEffectTimeNormalized = .5f;
    }
}
