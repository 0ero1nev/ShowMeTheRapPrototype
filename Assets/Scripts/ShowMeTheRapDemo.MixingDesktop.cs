using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Coordinates follow the approved 1600 x 900 Figma desktop. The production
    // canvas owns the outer screen scaling, so hit testing uses the same map.
    private const int MixDesktopPageSize = 6;
    private int mixDesktopFilter = -1;
    private int mixDesktopPage;
    private Rect mixDesktopTrashDropScreenRect;
    private string mixDesktopPendingDeleteId = "";
    private readonly List<MusicFileData> mixDesktopFiles = new List<MusicFileData>();
    private readonly Texture2D[] mixDesktopIcons = new Texture2D[7];
    private readonly float[] mixDesktopWaveSamples = new float[256];
    private MusicFileData mixDesktopHoveredFile;
    private GUIStyle mixDesktopTextStyle;
    private GUIStyle mixDesktopSmallStyle;
    private GUIStyle mixDesktopControlHintStyle;
    private GUIStyle mixDesktopVoiceLabelStyle;
    private GUIStyle mixDesktopVoiceHintStyle;
    private GUIStyle mixDesktopHeadingStyle;
    private GUIStyle mixDesktopWhiteStyle;
    private static readonly Color MixDesktopInk = new Color(.145f, .09f, .19f);
    private static readonly Color MixDesktopPaper = new Color(.90f, .875f, .923f);
    private static readonly Color MixDesktopSilver = new Color(.79f, .75f, .855f);
    private static readonly Color MixDesktopEdge = new Color(.32f, .16f, .43f);
    private const float MixDesktopSlotControlLabelWidth = 26f;
    private const float MixDesktopSlotControlTrackOffset = 28f;

    private static Rect MixDesktopRect(float x, float y, float width, float height)
    {
        return new Rect(x * 1180f / 1600f, y * 708f / 900f,
            width * 1180f / 1600f, height * 708f / 900f);
    }

    private static Rect MixDesktopSlotRect(int index)
    {
        return MixDesktopRect(995f, 226f + index * 61f, 550f, 48f);
    }

    private static Rect MixDesktopSlotsPanelRect()
    {
        return MixDesktopRect(976f, 170f, 580f, 392f);
    }

    private static Rect MixDesktopFilesPanelRect()
    {
        return MixDesktopRect(236f, 170f, 720f, 392f);
    }

    private static Rect MixDesktopSlotNameRect(int index)
    {
        // Stop before the remove control. Long user-authored names are then
        // shortened inside a guaranteed clear lane instead of being painted
        // underneath the button.
        var remove = MixDesktopSlotRemoveRect(index);
        var name = MixDesktopRect(1088f, 229f + index * 61f, 1f, 24f);
        name.width = Mathf.Max(0f, remove.x - name.x - MixDesktopRect(
            0f, 0f, 16f, 0f).width);
        return name;
    }

    private static Rect MixDesktopSlotDescriptorRect(int index,
        bool adjustableBpm)
    {
        return MixDesktopRect(1088f, 251f + index * 61f,
            adjustableBpm ? 64f : 205f, 20f);
    }

    private static Rect MixDesktopSlotBpmRect(int index)
    {
        return MixDesktopRect(1157f, 249f + index * 61f, 148f, 23f);
    }

    private static Rect MixDesktopSlotVolumeRect(int index,
        bool adjustableBpm)
    {
        return MixDesktopRect(adjustableBpm ? 1313f : 1300f,
            249f + index * 61f, adjustableBpm ? 185f : 198f, 23f);
    }

    private static Rect MixDesktopSlotRemoveRect(int index)
    {
        return MixDesktopRect(1510f, 234f + index * 61f, 31f, 31f);
    }

    private static Rect MixDesktopSlotControlLabelRect(Rect rect)
    {
        return new Rect(rect.x, rect.y, MixDesktopSlotControlLabelWidth,
            rect.height);
    }

    private static Rect MixDesktopSlotVolumeInputRect(Rect rect)
    {
        // Preserve the value box gutter on the right while giving the label
        // enough room for the complete "VOL" glyphs at the runtime font size.
        return new Rect(rect.x + MixDesktopSlotControlTrackOffset, rect.y,
            rect.width - MixDesktopSlotControlTrackOffset - 35f, rect.height);
    }

    private static Rect MixDesktopSlotBpmTrackRect(Rect rect)
    {
        // BPM is the widest control label. Keep a two-pixel clear lane before
        // the track so its final letter can never be painted under the knob.
        return new Rect(rect.x + MixDesktopSlotControlTrackOffset,
            rect.center.y - 3f,
            rect.width - MixDesktopSlotControlTrackOffset - 33f, 6f);
    }

    private static Rect MixDesktopTrashRect()
    {
        return MixDesktopRect(29, 675, 143, 109);
    }

    private static Rect MixDesktopVoiceChangerPanelRect()
    {
        return MixDesktopRect(550f, 591f, 383f, 120f);
    }

    private static Rect MixDesktopVoiceControlRect(int index)
    {
        return MixDesktopRect(564f, 623f + Mathf.Clamp(index, 0, 3) * 22f,
            352f, 21f);
    }

    private static Rect MixDesktopVoiceLabelRect(int index)
    {
        return MixDesktopRect(564f, 623f + Mathf.Clamp(index, 0, 3) * 22f,
            92f, 21f);
    }

    private static Rect MixDesktopVoiceLowHintRect(int index)
    {
        return MixDesktopRect(663f, 623f + Mathf.Clamp(index, 0, 3) * 22f,
            64f, 21f);
    }

    private static Rect MixDesktopVoiceSliderRect(int index)
    {
        return MixDesktopRect(735f, 626f + Mathf.Clamp(index, 0, 3) * 22f,
            80f, 15f);
    }

    private static Rect MixDesktopVoiceHighHintRect(int index)
    {
        return MixDesktopRect(825f, 623f + Mathf.Clamp(index, 0, 3) * 22f,
            42f, 21f);
    }

    private static Rect MixDesktopVoiceValueRect(int index)
    {
        return MixDesktopRect(875f, 623f + Mathf.Clamp(index, 0, 3) * 22f,
            41f, 21f);
    }

    private static Rect MixDesktopStartMixingButtonRect()
    {
        return MixDesktopRect(745f, 716f, 188f, 42f);
    }

    private static Rect MixDesktopControlPanelRect()
    {
        return MixDesktopRect(236f, 582f, 720f, 182f);
    }

    private static Rect MixDesktopPreviewPanelRect()
    {
        return MixDesktopRect(976f, 582f, 580f, 182f);
    }

    private static Rect MixDesktopInsertEffectDropRect()
    {
        return MixDesktopRect(257f, 650f, 220f, 55f);
    }

    private static Rect MixDesktopInsertEffectTimelineRect()
    {
        return MixDesktopRect(497f, 650f, 476f, 55f);
    }

    private static Rect MixDesktopFileRect(int index)
    {
        return MixDesktopRect(253f + index % 3 * 238f,
            218f + index / 3 * 146f, 221f, 119f);
    }

    private static int MixDesktopPageCount(int fileCount)
    {
        return Mathf.Max(1, (fileCount + MixDesktopPageSize - 1) / MixDesktopPageSize);
    }

    private static int MixDesktopFileCategory(MusicFileType type)
    {
        // FullMix is enum value 6; icon/filter order must not cast the enum.
        return type == MusicFileType.Beat ? 0 : type == MusicFileType.Vocal ? 1 :
            type == MusicFileType.FullMix ? 2 : type == MusicFileType.SFX ? 3 : -1;
    }

    private static int MixDesktopFileIcon(MusicFileType type)
    {
        return type == MusicFileType.SFX ? 1 : MixDesktopFileCategory(type);
    }

    private static int MixDesktopFileIconForFile(MusicFileData file)
    {
        // Replacement vocalizers are stored as SFX for audio processing, but
        // visually they are effect pedals rather than vocal recordings.
        return IsReplacementVocalizerFile(file) ? 6 :
            MixDesktopFileIcon(file == null ? MusicFileType.FullMix : file.type);
    }

    private static int MixDesktopFileCategoryForFile(MusicFileData file)
    {
        if (file == null) return -1;
        return IsReplacementVocalizerFile(file) ? 4 :
            MixDesktopFileCategory(file.type);
    }

    private void EnsureMixDesktopStyles()
    {
        if (mixDesktopTextStyle == null)
        {
            mixDesktopTextStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 12, alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip, wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            mixDesktopSmallStyle = new GUIStyle(mixDesktopTextStyle) { fontSize = 10 };
            mixDesktopHeadingStyle = new GUIStyle(mixDesktopTextStyle)
                { fontSize = 14, fontStyle = FontStyle.Bold };
            mixDesktopWhiteStyle = new GUIStyle(mixDesktopTextStyle);
        }
        // A live Unity domain can retain the older desktop styles while this
        // newly added style is still null after a hot reload.
        if (mixDesktopControlHintStyle == null)
            mixDesktopControlHintStyle = new GUIStyle(mixDesktopSmallStyle)
            {
                fontSize = 9, alignment = TextAnchor.MiddleCenter
            };
        if (mixDesktopVoiceLabelStyle == null)
            mixDesktopVoiceLabelStyle = new GUIStyle(mixDesktopSmallStyle)
            {
                fontSize = 8, alignment = TextAnchor.MiddleLeft
            };
        if (mixDesktopVoiceHintStyle == null)
            mixDesktopVoiceHintStyle = new GUIStyle(mixDesktopControlHintStyle)
            {
                fontSize = 7, alignment = TextAnchor.MiddleCenter
            };
        // Hot reload can retain earlier GUIStyle instances, so apply the
        // compact row typography on every draw as well as on creation.
        mixDesktopVoiceLabelStyle.fontSize = 8;
        mixDesktopVoiceLabelStyle.alignment = TextAnchor.MiddleLeft;
        mixDesktopVoiceHintStyle.fontSize = 7;
        mixDesktopTextStyle.normal.textColor = MixDesktopInk;
        mixDesktopSmallStyle.normal.textColor = new Color(.31f, .25f, .37f);
        mixDesktopControlHintStyle.normal.textColor = new Color(.31f, .25f, .37f);
        mixDesktopVoiceLabelStyle.normal.textColor = mixDesktopSmallStyle.normal.textColor;
        mixDesktopVoiceHintStyle.normal.textColor = mixDesktopControlHintStyle.normal.textColor;
        mixDesktopHeadingStyle.normal.textColor = MixDesktopInk;
        mixDesktopWhiteStyle.normal.textColor = new Color(.96f, .92f, 1f);
        var paths = new[]
            { "beat", "vocal", "song", "folder", "trash", "sfx", "effects" };
        for (var i = 0; i < paths.Length; i++)
            if (mixDesktopIcons[i] == null)
                mixDesktopIcons[i] = LoadBundledTexture("UI/MixingDesktop/" + paths[i]);
    }

    private void DrawMixDesktop()
    {
        var enabled = GUI.enabled;
        var color = GUI.color;
        var content = GUI.contentColor;
        var background = GUI.backgroundColor;
        try
        {
            GUI.enabled = true;
            GUI.color = GUI.contentColor = GUI.backgroundColor = Color.white;
            EnsureMixDesktopStyles();
            EnsureFirstChapterMusicLibrary();
            mixDesktopHoveredFile = null;
            if (StitchModeActive && !CanUseStitchMode())
                LeaveStitchMode(true);
            // One-shot placement now lives on the standalone SFX Sampler.
            // Clear legacy single-insert state whenever the live mixer opens.
            mixAlchemyInsertEffectId = "";
            UpdateMixAlchemyRenderProcess();
            var canInteract = !settingsOpen && !phoneOpen && !storeOpen &&
                              !MixDesktopDeleteConfirmationOpen() &&
                              !StitchConfirmationOpen;
            // Refresh all five screen-space targets BEFORE source MouseUp,
            // including after a window resize or the first frame on this page.
            for (var i = 0; i < 5; i++)
                mixAlchemySlotDropScreenRects[i] = GuiRectToScreenRect(MixDesktopSlotRect(i));
            if (StitchModeActive) UpdateStitchGridDropTargets();
            mixAlchemyInsertEffectDropScreenRect =
                new Rect(-10000f, -10000f, 1f, 1f);
            mixDesktopTrashDropScreenRect = GuiRectToScreenRect(MixDesktopTrashRect());
            DrawMixDesktopBackground();
            if (DrawMixDesktopChrome(canInteract)) return;
            var canEdit = canInteract && !mixAlchemyRendering;
            DrawMixDesktopFolders(canEdit);
            DrawMixDesktopFiles(canEdit);
            if (StitchModeActive)
            {
                DrawStitchBoard(canEdit);
                DrawStitchModeHelp();
                DrawStitchPreviewPanel(canEdit);
            }
            else
            {
                DrawMixDesktopSlots(canEdit);
                DrawMixDesktopControl(canEdit);
                DrawMixDesktopPreview(canInteract);
            }
            DrawMixDesktopDragGhost();
            DrawMixDesktopVibeHover();
            DrawMixDesktopDeleteConfirmation();
            DrawStitchToast();
            DrawStitchConfirmation();
        }
        finally
        {
            GUI.enabled = enabled;
            GUI.color = color;
            GUI.contentColor = content;
            GUI.backgroundColor = background;
        }
    }

    private void MixDesktopFill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
    }

    private void MixDesktopPanel(Rect rect, Color fill, Color border)
    {
        MixDesktopFill(rect, fill);
        GUI.color = border;
        DrawOutline(rect, 1f);
        GUI.color = Color.white;
    }

    private void MixDesktopLabel(Rect rect, string value, GUIStyle style, string tooltip = "")
    {
        GUI.color = Color.white;
        GUI.Label(rect, new GUIContent(value, tooltip), style);
    }

    private bool MixDesktopButton(Rect rect, string label, bool enabled,
        Color fill, string tooltip = "")
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        MixDesktopFill(rect, hovered ? Color.Lerp(fill, Color.white, .18f) : fill);
        MixDesktopFill(new Rect(rect.x, rect.y, rect.width, 1.5f),
            new Color(.96f, .92f, 1f));
        MixDesktopFill(new Rect(rect.x, rect.y, 1.5f, rect.height),
            new Color(.96f, .92f, 1f));
        MixDesktopFill(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f),
            new Color(.48f, .40f, .56f));
        MixDesktopFill(new Rect(rect.xMax - 1.5f, rect.y, 1.5f, rect.height),
            new Color(.48f, .40f, .56f));
        var oldAlignment = mixDesktopTextStyle.alignment;
        var oldColor = mixDesktopTextStyle.normal.textColor;
        mixDesktopTextStyle.alignment = TextAnchor.MiddleCenter;
        mixDesktopTextStyle.normal.textColor = enabled ? MixDesktopInk : new Color(.46f, .40f, .53f);
        MixDesktopLabel(rect, label, mixDesktopTextStyle, tooltip);
        mixDesktopTextStyle.alignment = oldAlignment;
        mixDesktopTextStyle.normal.textColor = oldColor;
        if (hovered) UseHandCursor(rect);
        var oldEnabled = GUI.enabled;
        GUI.enabled = enabled;
        var clicked = UiButton(rect, new GUIContent("", tooltip), GUIStyle.none);
        GUI.enabled = oldEnabled;
        return clicked;
    }

    private void DrawMixDesktopBackground()
    {
        MixDesktopFill(MixDesktopRect(0, 0, 1600, 900), new Color(.205f, .105f, .29f));
        MixDesktopPanel(MixDesktopRect(18, 19, 1564, 824),
            new Color(.29f, .16f, .405f), new Color(.55f, .38f, .66f));
        MixDesktopLabel(MixDesktopRect(42, 29, 720, 31),
            "RAPORDIE_OS // STUDIO DESKTOP", mixDesktopWhiteStyle);
        MixDesktopLabel(MixDesktopRect(1460, 30, 90, 27),
            DateTime.Now.ToString("HH:mm"), mixDesktopWhiteStyle);
        MixDesktopFill(MixDesktopRect(227, 90, 1340, 710), new Color(.11f, .045f, .17f));
        MixDesktopPanel(MixDesktopRect(215, 78, 1355, 710), MixDesktopSilver,
            new Color(.95f, .9f, 1f));
        MixDesktopFill(MixDesktopRect(220, 83, 1340, 40), MixDesktopEdge);
        MixDesktopLabel(MixDesktopRect(234, 84, 730, 35),
            StitchModeActive ? "MIXING ALCHEMY.EXE // STITCH MODE" :
                "MIXING ALCHEMY.EXE", mixDesktopWhiteStyle);
        MixDesktopPanel(MixDesktopFilesPanelRect(), MixDesktopPaper,
            MixDesktopEdge);
        MixDesktopPanel(MixDesktopSlotsPanelRect(),
            new Color(.735f, .69f, .80f), MixDesktopEdge);
        MixDesktopPanel(MixDesktopControlPanelRect(),
            new Color(.815f, .75f, .835f), beatRose);
        MixDesktopPanel(MixDesktopPreviewPanelRect(),
            new Color(.17f, .105f, .23f), acid);
        MixDesktopPanel(MixDesktopRect(0, 842, 1600, 58),
            new Color(.67f, .61f, .755f), new Color(.92f, .87f, .98f));
    }

    private bool DrawMixDesktopChrome(bool canInteract)
    {
        var category = mixDesktopFilter < 0 ? "ALL" :
            mixDesktopFilter == 0 ? "BEATS" : mixDesktopFilter == 1 ? "VOCALS" :
            mixDesktopFilter == 2 ? "SONGS" : mixDesktopFilter == 3 ? "SFX" :
            mixDesktopFilter == 4 ? "EFFECTS" : "OTHER";
        MixDesktopLabel(MixDesktopRect(237, 132, 1010, 26),
            "C:\\RAPORDIE\\PROJECTS\\" + category + "\\", mixDesktopSmallStyle);
        var close = MixDesktopButton(MixDesktopRect(1475, 88, 74, 29),
            StitchModeActive ? SettingsText("返回 ×", "BACK ×") :
                SettingsText("退出 ×", "EXIT ×"), canInteract, MixDesktopSilver);
        if (MixDesktopButton(MixDesktopRect(13, 851, 130, 40),
                SettingsText("全部文件", "ALL FILES"), canInteract && !mixAlchemyRendering,
                MixDesktopSilver)) SetMixDesktopFilter(-1);
        MixDesktopLabel(MixDesktopRect(160, 853, 600, 37),
            StitchModeActive ? "[ STITCH MODE ]" : "[ MIXING ALCHEMY ]",
            mixDesktopWhiteStyle);
        MixDesktopLabel(MixDesktopRect(1322, 853, 260, 37),
            "VOL  NET  " + DateTime.Now.ToString("HH:mm"), mixDesktopWhiteStyle);
        if (!close) return false;
        PlayAlchemyClick(.78f);
        if (StitchModeActive)
        {
            RequestLeaveStitchMode();
            return false;
        }
        CancelMixDesktopDrag();
        ReturnDirectProductionFlowToStudio();
        return true;
    }

    private void SetMixDesktopFilter(int filter)
    {
        CancelMixDesktopDrag();
        mixDesktopFilter = filter;
        mixDesktopPage = 0;
        PlayAlchemyClick(.94f);
    }

    private void CancelMixDesktopDrag()
    {
        if (!string.IsNullOrEmpty(mixAlchemyDragFileId)) GUIUtility.hotControl = 0;
        mixAlchemyDragging = false;
        mixAlchemyDragFileId = "";
        stitchDraggingClipIndex = -1;
        stitchClipDragColumnOffset = 0;
        stitchCopyClipIndex = -1;
    }

    private void DrawMixDesktopFolders(bool canEdit)
    {
        var labels = StitchModeActive
            ? new[] { SettingsText("伴奏", "BEATS"),
                SettingsText("人声", "VOCALS"), SettingsText("成品", "SONGS"),
                SettingsText("效果器", "EFFECTS"),
                SettingsText("其他素材", "OTHER") }
            : new[] { SettingsText("伴奏", "BEATS"),
                SettingsText("人声", "VOCALS"), SettingsText("成品", "SONGS"),
                SettingsText("效果器", "EFFECTS") };
        var filters = StitchModeActive
            ? new[] { 0, 1, 2, 4, 5 }
            : new[] { 0, 1, 2, 4 };
        for (var i = 0; i < labels.Length; i++)
        {
            var hit = MixDesktopRect(29, 79 + i * 112, 139, 107);
            var filter = filters[i];
            if (mixDesktopFilter == filter)
                MixDesktopPanel(hit, new Color(.39f, .27f, .50f), beatLavender);
            if (i < 3)
            {
                DrawMixDesktopIcon(MixDesktopRect(43, 84 + i * 112, 72, 72), 3);
                DrawMixDesktopIcon(MixDesktopRect(86, 120 + i * 112, 30, 30), i);
            }
            else if (i == 3)
                DrawMixDesktopIcon(MixDesktopRect(43, 84 + i * 112, 72, 72),
                    6);
            else
                DrawMixDesktopIcon(MixDesktopRect(43, 84 + i * 112, 72, 72),
                    3);
            MixDesktopLabel(MixDesktopRect(40, 151 + i * 112, 122, 27),
                labels[i], mixDesktopWhiteStyle);
            if (canEdit && hit.Contains(Event.current.mousePosition)) UseHandCursor(hit);
            var wasEnabled = GUI.enabled;
            GUI.enabled = canEdit;
            if (UiButton(hit, new GUIContent("", SettingsText("点击筛选；再次点击显示全部",
                    "FILTER FILES; CLICK AGAIN TO SHOW ALL")), GUIStyle.none))
                SetMixDesktopFilter(mixDesktopFilter == filter ? -1 : filter);
            GUI.enabled = wasEnabled;
        }
        var trash = MixDesktopTrashRect();
        var hovered = canEdit && mixAlchemyDragging &&
                      trash.Contains(Event.current.mousePosition);
        var protectedFile = IsProtectedStoreMixerFile(FindMusicFile(mixAlchemyDragFileId));
        if (hovered)
            MixDesktopPanel(trash, new Color(.39f, .20f, .40f), protectedFile ? beatLavender : beatRose);
        DrawMixDesktopIcon(MixDesktopRect(43, 677, 72, 72), 4);
        MixDesktopLabel(MixDesktopRect(40, 750, 132, 26),
            hovered ? protectedFile ? SettingsText("受保护", "PROTECTED") :
                SettingsText("松开删除", "DROP TO DELETE") : SettingsText("垃圾桶", "TRASH"),
            mixDesktopWhiteStyle, SettingsText("拖入文件以删除；松手后需要确认",
                "DRAG A FILE HERE TO DELETE. CONFIRM AFTER DROPPING."));
    }

    private bool MixDesktopDeleteConfirmationOpen()
    {
        return !string.IsNullOrEmpty(mixDesktopPendingDeleteId);
    }

    private bool TryDropMixDesktopFileInTrash(string fileId)
    {
        if (!mixDesktopTrashDropScreenRect.Contains(mixAlchemyDragPointerScreen)) return false;
        // Consume trash drops even when deletion is blocked; never fall through
        // into slot movement. Only confirmation is allowed to mutate the library.
        if (mixAlchemyRendering || settingsOpen || phoneOpen || storeOpen ||
            MixDesktopDeleteConfirmationOpen() || MusicFileNamingOpen() || MusicLibraryCapacityOpen())
            return true;
        var file = FindMusicFile(fileId);
        if (file == null) return true;
        if (IsProtectedStoreMixerFile(file))
        {
            status = SettingsText("商店效果器、商店和任务 Beat 受保护，不能删除",
                "STORE EFFECTS, STORE BEATS AND TASK BEATS ARE PROTECTED");
            return true;
        }
        mixDesktopPendingDeleteId = file.id;
        PlayMixDesktopDropSfx(true);
        return true;
    }

    private void ResolveMixDesktopDelete(bool confirmed)
    {
        var file = FindMusicFile(mixDesktopPendingDeleteId);
        mixDesktopPendingDeleteId = "";
        if (!confirmed || file == null || IsProtectedStoreMixerFile(file) || mixAlchemyRendering)
            return;
        DeleteMusicLibraryFile(file);
        CollectMixDesktopFiles(); // Clamp the last page after its final file is deleted.
    }

    private void DrawMixDesktopDeleteConfirmation()
    {
        if (!MixDesktopDeleteConfirmationOpen()) return;
        var file = FindMusicFile(mixDesktopPendingDeleteId);
        if (file == null)
        {
            ResolveMixDesktopDelete(false);
            return;
        }
        var current = Event.current;
        if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
        {
            ResolveMixDesktopDelete(false);
            current.Use();
            return;
        }
        MixDesktopFill(MixDesktopRect(0, 0, 1600, 900), new Color(.06f, .02f, .10f, .70f));
        MixDesktopPanel(MixDesktopRect(442, 282, 730, 312), MixDesktopSilver, Color.white);
        MixDesktopFill(MixDesktopRect(448, 288, 718, 38), MixDesktopEdge);
        MixDesktopLabel(MixDesktopRect(464, 289, 680, 36),
            SettingsText("删除文件 // 确认", "DELETE FILE // CONFIRM"), mixDesktopWhiteStyle);
        DrawMixDesktopIcon(MixDesktopRect(464, 346, 78, 78), 4);
        var name = MixDesktopRect(561, 347, 566, 38);
        MixDesktopLabel(name, MixDesktopShortName(file.displayName, name.width, mixDesktopHeadingStyle),
            mixDesktopHeadingStyle, file.displayName);
        MixDesktopLabel(MixDesktopRect(561, 392, 566, 30),
            SettingsText("将从作品库和混音槽位删除此文件。", "REMOVE THIS FILE FROM THE LIBRARY AND MIX SLOTS."),
            mixDesktopTextStyle);
        MixDesktopLabel(MixDesktopRect(466, 448, 664, 30),
            SettingsText("此操作无法撤销；其他素材与已生成的作品不受影响。",
                "CANNOT BE UNDONE. OTHER FILES AND EXISTING MIXES ARE KEPT."), mixDesktopSmallStyle);
        if (MixDesktopButton(MixDesktopRect(752, 516, 172, 46),
                SettingsText("取消", "CANCEL"), true, MixDesktopPaper))
            ResolveMixDesktopDelete(false);
        if (MixDesktopButton(MixDesktopRect(944, 516, 196, 46),
                SettingsText("确认删除", "DELETE FILE"), true, new Color(.96f, .57f, .75f)))
            ResolveMixDesktopDelete(true);
        // No mouse or keyboard event may reach controls behind the dialog.
        if (current.isMouse || current.isKey || current.type == EventType.ScrollWheel) current.Use();
    }

    private void DrawMixDesktopIcon(Rect rect, int icon)
    {
        GUI.color = Color.white;
        var texture = mixDesktopIcons[Mathf.Clamp(icon, 0,
            mixDesktopIcons.Length - 1)];
        if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
    }

    private void CollectMixDesktopFiles()
    {
        mixDesktopFiles.Clear();
        for (var i = firstChapterMusicLibrary.Count - 1; i >= 0; i--)
        {
            var file = firstChapterMusicLibrary[i];
            // Timeline sound effects belong to the standalone SFX sampler.
            // The Mixer EFFECTS folder is reserved for store effect products
            // such as the replacement vocalizers, in both normal and stitch
            // modes.
            if (file != null &&
                file.type == MusicFileType.SFX &&
                !IsReplacementVocalizerFile(file))
                continue;
            var category = MixDesktopFileCategoryForFile(file);
            var stitchCategory = file == null ? -1 :
                file.type == MusicFileType.Adlib ? 1 :
                file.type == MusicFileType.Melody ||
                file.type == MusicFileType.Instrument ||
                file.type == MusicFileType.Sample ? 5 : category;
            var visibleCategory = StitchModeActive ? stitchCategory : category;
            if (MusicFileRecordIsVisible(file) && visibleCategory >= 0 &&
                (mixDesktopFilter < 0 || visibleCategory == mixDesktopFilter))
                mixDesktopFiles.Add(file);
        }
        mixDesktopPage = Mathf.Clamp(mixDesktopPage, 0,
            MixDesktopPageCount(mixDesktopFiles.Count) - 1);
    }

    private void DrawMixDesktopFiles(bool canEdit)
    {
        CollectMixDesktopFiles();
        MixDesktopLabel(MixDesktopRect(253, 180, 510, 30),
            SettingsText("作品文件", "PROJECT FILES"), mixDesktopTextStyle);
        MixDesktopLabel(MixDesktopRect(616, 181, 150, 28),
            SettingsText($"{mixDesktopFiles.Count} 个文件", $"{mixDesktopFiles.Count} FILES"),
            mixDesktopSmallStyle);
        if (CanUseStitchMode() && MixDesktopButton(
            MixDesktopRect(774, 176, 163, 35),
            StitchModeActive ? SettingsText("返回混音", "BACK TO MIX") :
                SettingsText("+ 拼接 Beat", "+ STITCH BEAT"), canEdit,
            new Color(.91f, .77f, .91f),
            StitchModeActive ? SettingsText("返回普通混音模式",
                "RETURN TO NORMAL MIXING") :
                SettingsText("进入拼接模式", "ENTER STITCH MODE")))
        {
            if (StitchModeActive) RequestLeaveStitchMode();
            else EnterStitchMode();
        }
        var first = mixDesktopPage * MixDesktopPageSize;
        for (var i = 0; i < MixDesktopPageSize && first + i < mixDesktopFiles.Count; i++)
        {
            var file = mixDesktopFiles[first + i];
            var rect = MixDesktopFileRect(i);
            var selected = StitchModeActive
                ? stitchMode.ContainsSource(file.id)
                : mixAlchemySlotIds.Contains(file.id) ||
                  mixAlchemyInsertEffectId == file.id;
            var playing = MixDesktopFilePlaying(file);
            if (selected || playing)
                MixDesktopPanel(rect, new Color(.80f, .76f, .87f), MusicFileAccent(file.type));
            var x = 253 + i % 3 * 238;
            var y = 218 + i / 3 * 146;
            DrawMusicFileDesktopIcon(MixDesktopRect(x + 17, y + 2, 72, 72), file);
            var labelRect = MixDesktopRect(x + 3, y + 77, 212, 23);
            MixDesktopLabel(labelRect, MixDesktopShortName(file.displayName,
                labelRect.width, mixDesktopTextStyle), mixDesktopTextStyle);
            var descriptor = StitchModeActive
                ? StitchFileDescriptor(file) : MusicFileDescriptor(file);
            MixDesktopLabel(MixDesktopRect(x + 3, y + 101, 212, 19),
                playing ? SettingsText("播放中 · 点击停止", "PLAYING · CLICK TO STOP") :
                descriptor, mixDesktopSmallStyle);
            if (selected) MixDesktopLabel(MixDesktopRect(x + 143, y + 14, 72, 26),
                SettingsText("已装入", "LOADED"), mixDesktopSmallStyle);
            var enabled = GUI.enabled;
            GUI.enabled = canEdit;
            if (rect.Contains(Event.current.mousePosition))
            {
                mixDesktopHoveredFile = file;
                if (canEdit) UseHandCursor(rect);
            }
            HandleAlchemySourceCardInput(rect, file);
            GUI.enabled = enabled;
        }
        if (mixDesktopFiles.Count == 0)
            MixDesktopLabel(MixDesktopRect(261, 300, 706, 65),
                SettingsText("暂无文件 · 回工作室制作并保存素材", "NO FILES — CREATE AND SAVE AUDIO IN THE STUDIO"),
                mixDesktopTextStyle);
        var pages = MixDesktopPageCount(mixDesktopFiles.Count);
        if (MixDesktopButton(MixDesktopRect(253, 515, 116, 35),
                SettingsText("‹ 上一页", "‹ PREV"), canEdit && mixDesktopPage > 0, MixDesktopSilver))
        {
            CancelMixDesktopDrag();
            mixDesktopPage--;
            PlayAlchemyClick(.94f);
        }
        MixDesktopLabel(MixDesktopRect(392, 516, 430, 32),
            StitchModeActive
                ? SettingsText($"{mixDesktopPage + 1}/{pages} 页 · 拖到右侧格子",
                    $"{mixDesktopPage + 1}/{pages} · DRAG TO THE GRID")
                : SettingsText($"{mixDesktopPage + 1}/{pages} 页 · 拖入槽位混音 / 垃圾桶删除",
                    $"{mixDesktopPage + 1}/{pages} · DRAG TO MIX / TRASH TO DELETE"),
            mixDesktopSmallStyle);
        if (MixDesktopButton(MixDesktopRect(821, 515, 116, 35),
                SettingsText("下一页 ›", "NEXT ›"), canEdit && mixDesktopPage + 1 < pages, MixDesktopSilver))
        {
            CancelMixDesktopDrag();
            mixDesktopPage++;
            PlayAlchemyClick(.94f);
        }
    }

    private static string MixDesktopShortName(string value, float width, GUIStyle style)
    {
        if (string.IsNullOrEmpty(value) || style.CalcSize(new GUIContent(value)).x <= width) return value;
        var end = value.Length;
        while (end > 0 && style.CalcSize(new GUIContent(value.Substring(0, end) + "…")).x > width) end--;
        return value.Substring(0, end) + "…";
    }

    private bool MixDesktopFilePlaying(MusicFileData file)
    {
        return file != null && vocalSource != null && vocalSource.isPlaying &&
               (mixAlchemyPreviewFileId == file.id || mixAlchemyResult == file);
    }

    private void DrawMixDesktopSlots(bool canEdit)
    {
        MixDesktopLabel(MixDesktopRect(995, 181, 400, 31),
            SettingsText($"混音槽位  {CurrentAlchemyInputs().Count}/5",
                $"MIX SLOTS  {CurrentAlchemyInputs().Count}/5"), mixDesktopTextStyle);
        if (MixDesktopButton(MixDesktopRect(1460, 183, 80, 28),
                SettingsText("清空", "CLEAR"), canEdit &&
                (CurrentAlchemyInputs().Count > 0 ||
                 !string.IsNullOrEmpty(mixAlchemyInsertEffectId)),
                MixDesktopSilver, SettingsText("清空槽位，不删除文件", "CLEAR SLOTS; KEEP ALL FILES")))
        {
            CancelMixDesktopDrag();
            for (var i = 0; i < 5; i++)
            {
                mixAlchemySlotIds[i] = "";
                mixAlchemySlotVolumes[i] = 1f;
                mixAlchemySlotBpms[i] = 0f;
            }
            mixAlchemyInsertEffectId = "";
            mixAlchemyInsertEffectTimeNormalized = .5f;
            mixAlchemyResult = null;
            StopAlchemySourcePreview();
            if (vocalSource != null) vocalSource.Stop();
        }
        for (var i = 0; i < 5; i++)
        {
            var row = MixDesktopSlotRect(i);
            var file = FindMusicFile(mixAlchemySlotIds[i]);
            if (file != null && row.Contains(Event.current.mousePosition))
                mixDesktopHoveredFile = file;
            var hovered = mixAlchemyDragging && row.Contains(Event.current.mousePosition);
            MixDesktopPanel(row, hovered ? new Color(.85f, .82f, .94f) :
                new Color(.85f, .815f, .895f), hovered ? beatIce :
                file == null ? new Color(.47f, .40f, .55f) : MusicFileAccent(file.type));
            var y = 226 + i * 61;
            MixDesktopLabel(MixDesktopRect(1007, y + 9, 30, 28), $"{i + 1:00}", mixDesktopSmallStyle);
            if (file == null)
            {
                MixDesktopLabel(MixDesktopRect(1058, y + 8, 420, 29),
                    hovered ? SettingsText("松开以装入", "DROP HERE") :
                    SettingsText("[ 空槽位 ]", "[ EMPTY ]"), mixDesktopTextStyle);
                continue;
            }
            DrawMusicFileDesktopIcon(MixDesktopRect(1040, y + 3, 43, 43), file);
            var nameRect = MixDesktopSlotNameRect(i);
            MixDesktopLabel(nameRect, MixDesktopShortName(file.displayName, nameRect.width,
                mixDesktopSmallStyle), mixDesktopSmallStyle);
            var adjustableBpm = CanAdjustMixSlotBpm(file);
            MixDesktopLabel(MixDesktopSlotDescriptorRect(i, adjustableBpm),
                adjustableBpm
                    ? file.type == MusicFileType.Vocal ? "VOCAL" : "BEAT"
                    : MusicFileDescriptor(file),
                mixDesktopSmallStyle);
            var oldEnabled = GUI.enabled;
            GUI.enabled = canEdit;
            var hit = MixDesktopRect(996, y + 1, 156, 46);
            if (canEdit && hit.Contains(Event.current.mousePosition)) UseHandCursor(hit);
            HandleAlchemySourceCardInput(hit, file);
            if (adjustableBpm)
            {
                var previousBpm = mixAlchemySlotBpms[i] > 0f
                    ? mixAlchemySlotBpms[i] : DefaultMixSlotBpm(file);
                mixAlchemySlotBpms[i] = DrawMixDesktopSlotBpm(
                    MixDesktopSlotBpmRect(i), previousBpm,
                    MusicFileAccent(file.type), canEdit, i);
                if (!Mathf.Approximately(previousBpm, mixAlchemySlotBpms[i]))
                {
                    mixAlchemyResult = null;
                    var tempoType = file.type == MusicFileType.Vocal
                        ? SettingsText("人声", "VOCAL")
                        : SettingsText("节拍", "BEAT");
                    if (vocalSource != null && vocalSource.isPlaying &&
                        mixAlchemyPreviewFileId == file.id)
                        vocalSource.pitch = mixAlchemySlotBpms[i] / file.bpm;
                    status = SettingsText(
                        $"槽位 {i + 1:00} · {tempoType} 调整为 {mixAlchemySlotBpms[i]:0} BPM",
                        $"SLOT {i + 1:00} · {tempoType} SET TO {mixAlchemySlotBpms[i]:0} BPM");
                }
            }
            var previousVolume = mixAlchemySlotVolumes[i];
            mixAlchemySlotVolumes[i] = DrawMixDesktopSlotVolume(
                MixDesktopSlotVolumeRect(i, adjustableBpm), previousVolume,
                MusicFileAccent(file.type), canEdit, i);
            GUI.enabled = oldEnabled;
            if (!Mathf.Approximately(previousVolume,
                    mixAlchemySlotVolumes[i]))
            {
                mixAlchemyResult = null;
                if (vocalSource != null && vocalSource.isPlaying &&
                    mixAlchemyPreviewFileId == file.id)
                    vocalSource.volume = .88f * mixAlchemySlotVolumes[i];
            }
            if (MixDesktopButton(MixDesktopSlotRemoveRect(i), "×", canEdit,
                    MixDesktopSilver, SettingsText("移出槽位", "REMOVE FROM SLOT")))
            {
                mixAlchemySlotIds[i] = "";
                mixAlchemySlotVolumes[i] = 1f;
                mixAlchemySlotBpms[i] = 0f;
                mixAlchemyResult = null;
                PlayAlchemyClick(.86f);
            }
        }
    }

    private void DrawMixDesktopVibeHover()
    {
        var file = mixDesktopHoveredFile;
        if (file == null || mixAlchemyDragging ||
            MixDesktopDeleteConfirmationOpen() || StitchConfirmationOpen)
            return;
        if (!file.vibeManualOverride && !file.vibeAutoGenerated)
            VibeProfileResolver.RebuildMaterialVibe(file);
        var profile = file.vibeProfile;
        if (profile == null) return;

        var showSongGenre = file.type == MusicFileType.FullMix;
        var popupSize = MixDesktopRect(0f, 0f, 342f,
            showSongGenre ? 182f : 145f).size;
        var pointer = Event.current.mousePosition;
        var popup = new Rect(pointer.x + 12f, pointer.y + 12f,
            popupSize.x, popupSize.y);
        var screen = MixDesktopRect(0f, 0f, 1600f, 900f);
        if (popup.xMax > screen.xMax - 8f)
            popup.x = pointer.x - popup.width - 12f;
        if (popup.yMax > screen.yMax - 8f)
            popup.y = pointer.y - popup.height - 12f;
        popup.x = Mathf.Clamp(popup.x, 8f, screen.xMax - popup.width - 8f);
        popup.y = Mathf.Clamp(popup.y, 8f, screen.yMax - popup.height - 8f);

        MixDesktopPanel(popup, new Color(.16f, .08f, .24f), beatLavender);
        var headerHeight = MixDesktopRect(0f, 0f, 0f, 31f).height;
        MixDesktopFill(new Rect(popup.x, popup.y, popup.width, headerHeight),
            new Color(.25f, .10f, .43f));
        var headerStyle = new GUIStyle(mixDesktopSmallStyle)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        headerStyle.normal.textColor = Color.white;
        var insetX = MixDesktopRect(0f, 0f, 11f, 0f).width;
        // A released single's hover header is just its rating — no genre,
        // no maturity tier. Unreleased mixes keep the genre header.
        var releasedGrade = file.releasedRating > 0
            ? EnglishReleaseReviewPolicy.GradeForRating(file.releasedRating)
            : "";
        var header = showSongGenre && releasedGrade == ""
            ? SongGenreResolver.HeaderLabel(
                SongGenreResolver.Resolve(profile), UsesEnglishContent())
            : showSongGenre
                ? SettingsText("评级 ", "RATED ") + releasedGrade
                : SettingsText("素材 VIBE · 最高三项",
                    "MATERIAL VIBE · TOP 3");
        MixDesktopLabel(new Rect(popup.x + insetX, popup.y,
                popup.width - insetX * 2f, headerHeight),
            header, headerStyle);

        if (showSongGenre)
        {
            var vibeCaptionStyle = new GUIStyle(mixDesktopSmallStyle)
            {
                alignment = TextAnchor.MiddleLeft
            };
            vibeCaptionStyle.normal.textColor = new Color(.70f, .60f, .84f);
            MixDesktopLabel(new Rect(popup.x + insetX,
                    popup.y + headerHeight, popup.width - insetX * 2f,
                    MixDesktopRect(0f, 0f, 0f, 20f).height),
                "VIBE", vibeCaptionStyle);
        }

        var top = StoreDesktopTopVibeIndices(profile);
        var rowTop = MixDesktopRect(0f, 0f, 0f,
            showSongGenre ? 54f : 38f).height;
        var rowStride = MixDesktopRect(0f, 0f, 0f, 34f).height;
        var rowHeight = MixDesktopRect(0f, 0f, 0f, 28f).height;
        var rightInset = MixDesktopRect(0f, 0f, 12f, 0f).width;
        for (var rank = 0; rank < top.Length; rank++)
        {
            var value = Mathf.Clamp(StoreDesktopVibeValue(profile, top[rank]),
                0f, 100f);
            var row = new Rect(popup.x + insetX,
                popup.y + rowTop + rank * rowStride,
                popup.width - insetX - rightInset, rowHeight);
            MixDesktopPanel(row, new Color(.47f, .39f, .58f),
                new Color(.72f, .58f, .88f));
            MixDesktopFill(new Rect(row.x + 1f, row.y + 1f,
                    Mathf.Max(0f, (row.width - 2f) * value / 100f),
                    row.height - 2f),
                rank == 0 ? new Color(.48f, .20f, .75f) :
                    new Color(.39f, .24f, .58f));
            var labelStyle = new GUIStyle(mixDesktopSmallStyle)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            labelStyle.normal.textColor = Color.white;
            var scoreStyle = new GUIStyle(labelStyle)
            {
                alignment = TextAnchor.MiddleRight
            };
            MixDesktopLabel(new Rect(row.x + insetX, row.y,
                    row.width - MixDesktopRect(0f, 0f, 88f, 0f).width,
                    row.height), StoreDesktopVibeLabel(top[rank]), labelStyle);
            MixDesktopLabel(new Rect(row.x, row.y,
                    row.width - insetX, row.height),
                $"{Mathf.RoundToInt(value)}/100", scoreStyle);
        }
    }

    private string MixDesktopVibeHoverText(MusicFileData file)
    {
        if (file == null) return "";
        if (!file.vibeManualOverride && !file.vibeAutoGenerated)
            VibeProfileResolver.RebuildMaterialVibe(file);
        if (file.vibeProfile == null) return "";
        var top = StoreDesktopTopVibeIndices(file.vibeProfile);
        var values = new string[top.Length];
        for (var rank = 0; rank < top.Length; rank++)
            values[rank] = StoreDesktopVibeLabel(top[rank]) + " " +
                           Mathf.RoundToInt(StoreDesktopVibeValue(
                               file.vibeProfile, top[rank])) + "/100";
        return string.Join(" · ", values);
    }

    private float DrawMixDesktopSlotVolume(Rect rect, float value,
        Color accent, bool enabled, int slot)
    {
        value = Mathf.Clamp01(value);
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var controlId = GUIUtility.GetControlID(
            "MixDesktopSlotVolume".GetHashCode() + slot, FocusType.Passive,
            rect);
        var inputRect = MixDesktopSlotVolumeInputRect(rect);
        var inputEvent = Event.current.GetTypeForControl(controlId);
        if (enabled && inputEvent == EventType.MouseDown &&
            Event.current.button == 0 && inputRect.Contains(Event.current.mousePosition))
        {
            GUIUtility.hotControl = controlId;
            value = Mathf.InverseLerp(inputRect.x, inputRect.xMax,
                Event.current.mousePosition.x);
            Event.current.Use();
        }
        else if (enabled && inputEvent == EventType.MouseDrag &&
                 GUIUtility.hotControl == controlId)
        {
            value = Mathf.InverseLerp(inputRect.x, inputRect.xMax,
                Event.current.mousePosition.x);
            Event.current.Use();
        }
        else if (inputEvent == EventType.MouseUp &&
                 GUIUtility.hotControl == controlId)
        {
            GUIUtility.hotControl = 0;
            Event.current.Use();
        }

        var labelColor = mixDesktopSmallStyle.normal.textColor;
        var labelAlignment = mixDesktopSmallStyle.alignment;
        mixDesktopSmallStyle.normal.textColor = enabled
            ? new Color(.30f, .22f, .36f) : new Color(.47f, .42f, .51f);
        mixDesktopSmallStyle.alignment = TextAnchor.MiddleLeft;
        MixDesktopLabel(MixDesktopSlotControlLabelRect(rect), "VOL",
            mixDesktopSmallStyle);

        var track = new Rect(inputRect.x, rect.center.y - 3f,
            inputRect.width, 6f);
        if (hovered || GUIUtility.hotControl == controlId)
            MixDesktopFill(new Rect(track.x - 2f, track.y - 2f,
                track.width + 4f, track.height + 4f),
                new Color(accent.r, accent.g, accent.b, .20f));
        MixDesktopPanel(track, new Color(.20f, .13f, .25f),
            new Color(.43f, .32f, .49f));
        var fillWidth = Mathf.Max(2f, (track.width - 2f) * value);
        MixDesktopFill(new Rect(track.x + 1f, track.y + 1f, fillWidth,
            track.height - 2f), enabled ? accent : new Color(.48f, .43f, .52f));

        var knobX = Mathf.Lerp(track.x, track.xMax, value);
        var knob = new Rect(knobX - 4.5f, rect.center.y - 7f, 9f, 14f);
        MixDesktopFill(new Rect(knob.x + 1.5f, knob.y + 2f,
            knob.width, knob.height), new Color(.17f, .10f, .22f, .45f));
        MixDesktopPanel(knob,
            enabled ? Color.Lerp(Color.white, accent, .13f) : MixDesktopSilver,
            hovered || GUIUtility.hotControl == controlId ? accent : MixDesktopEdge);
        MixDesktopFill(new Rect(knob.x + 2f, knob.y + 2f,
            knob.width - 4f, 1.5f), new Color(1f, 1f, 1f, .78f));

        var valueRect = new Rect(rect.xMax - 32f, rect.y + 1f, 32f,
            rect.height - 2f);
        MixDesktopPanel(valueRect, new Color(.75f, .70f, .81f),
            new Color(.49f, .39f, .57f));
        mixDesktopSmallStyle.alignment = TextAnchor.MiddleCenter;
        mixDesktopSmallStyle.normal.textColor = MixDesktopInk;
        MixDesktopLabel(valueRect, $"{Mathf.RoundToInt(value * 100f)}%",
            mixDesktopSmallStyle);
        mixDesktopSmallStyle.alignment = labelAlignment;
        mixDesktopSmallStyle.normal.textColor = labelColor;
        if (hovered) UseHandCursor(rect);
        return value;
    }

    private float DrawMixDesktopSlotBpm(Rect rect, float value,
        Color accent, bool enabled, int slot)
    {
        value = ClampMixSlotBpm(value);
        var track = MixDesktopSlotBpmTrackRect(rect);
        var controlId = GUIUtility.GetControlID(
            "MixDesktopSlotBpm".GetHashCode() + slot, FocusType.Passive,
            rect);
        var inputEvent = Event.current.GetTypeForControl(controlId);
        if (enabled && inputEvent == EventType.MouseDown &&
            Event.current.button == 0 && track.Contains(Event.current.mousePosition))
        {
            GUIUtility.hotControl = controlId;
            value = MixDesktopBpmAtPointer(track, Event.current.mousePosition.x);
            Event.current.Use();
        }
        else if (enabled && inputEvent == EventType.MouseDrag &&
                 GUIUtility.hotControl == controlId)
        {
            value = MixDesktopBpmAtPointer(track, Event.current.mousePosition.x);
            Event.current.Use();
        }
        else if (inputEvent == EventType.MouseUp &&
                 GUIUtility.hotControl == controlId)
        {
            GUIUtility.hotControl = 0;
            Event.current.Use();
        }
        else if (enabled && inputEvent == EventType.ScrollWheel &&
                 rect.Contains(Event.current.mousePosition))
        {
            value = ClampMixSlotBpm(value - Mathf.Sign(Event.current.delta.y));
            Event.current.Use();
        }

        var oldColor = mixDesktopSmallStyle.normal.textColor;
        var oldAlignment = mixDesktopSmallStyle.alignment;
        mixDesktopSmallStyle.normal.textColor = enabled
            ? new Color(.30f, .22f, .36f) : new Color(.47f, .42f, .51f);
        mixDesktopSmallStyle.alignment = TextAnchor.MiddleLeft;
        MixDesktopLabel(MixDesktopSlotControlLabelRect(rect), "BPM",
            mixDesktopSmallStyle);
        MixDesktopPanel(track, new Color(.20f, .13f, .25f),
            new Color(.43f, .32f, .49f));
        var normalized = Mathf.InverseLerp(60f, 200f, value);
        var knobX = Mathf.Lerp(track.x, track.xMax, normalized);
        var knob = new Rect(knobX - 3.5f, rect.center.y - 6f, 7f, 12f);
        MixDesktopPanel(knob,
            enabled ? Color.Lerp(Color.white, accent, .18f) : MixDesktopSilver,
            GUIUtility.hotControl == controlId ? accent : MixDesktopEdge);

        var valueRect = new Rect(rect.xMax - 28f, rect.y + 1f, 28f,
            rect.height - 2f);
        MixDesktopPanel(valueRect, new Color(.75f, .70f, .81f),
            new Color(.49f, .39f, .57f));
        mixDesktopSmallStyle.alignment = TextAnchor.MiddleCenter;
        mixDesktopSmallStyle.normal.textColor = MixDesktopInk;
        MixDesktopLabel(valueRect, $"{value:0}", mixDesktopSmallStyle);
        mixDesktopSmallStyle.alignment = oldAlignment;
        mixDesktopSmallStyle.normal.textColor = oldColor;
        if (enabled && rect.Contains(Event.current.mousePosition))
            UseHandCursor(rect);
        return value;
    }

    private static float MixDesktopBpmAtPointer(Rect track, float pointerX)
    {
        return ClampMixSlotBpm(Mathf.Lerp(60f, 200f,
            Mathf.InverseLerp(track.x, track.xMax, pointerX)));
    }

    private void DrawMixDesktopInsertEffect(bool canEdit)
    {
        var effect = FindMusicFile(mixAlchemyInsertEffectId);
        var duration = MixAlchemyLongestInputSeconds();
        var drop = MixDesktopInsertEffectDropRect();
        var timeline = MixDesktopInsertEffectTimelineRect();
        if (!sfxSamplerUnlocked)
        {
            MixDesktopPanel(drop, new Color(.72f, .69f, .77f),
                new Color(.42f, .35f, .50f));
            MixDesktopPanel(timeline, new Color(.13f, .10f, .17f),
                new Color(.42f, .35f, .50f));
            MixDesktopLabel(new Rect(drop.x + 10f, drop.y + 6f,
                    drop.width - 20f, drop.height - 12f),
                SettingsText("[ 音效器未解锁 ]", "[ SFX SAMPLER LOCKED ]"),
                mixDesktopTextStyle);
            MixDesktopLabel(new Rect(timeline.x + 12f, timeline.y + 18f,
                    timeline.width - 24f, 25f),
                SettingsText("完成前置任务后，通过 FEAT 合作获得",
                    "EARN IT THROUGH THE FEAT COLLAB AFTER THE EARLIER TASKS"),
                mixDesktopWhiteStyle);
            return;
        }
        var dropHovered = mixAlchemyDragging &&
                          drop.Contains(Event.current.mousePosition);

        MixDesktopPanel(drop,
            dropHovered ? new Color(.85f, .82f, .94f) :
            new Color(.85f, .815f, .895f),
            dropHovered ? acid : effect == null
                ? new Color(.47f, .40f, .55f) : MusicFileAccent(effect.type));
        if (effect == null)
        {
            MixDesktopLabel(MixDesktopRect(271f, 664f, 190f, 27f),
                dropHovered ? SettingsText("松开以装入", "DROP EFFECT HERE") :
                SettingsText("[ 放入音效 ]", "[ DROP SFX ]"),
                mixDesktopTextStyle);
        }
        else
        {
            DrawMusicFileDesktopIcon(MixDesktopRect(263f, 655f, 44f, 44f),
                effect);
            var effectName = MixDesktopRect(313f, 655f, 126f, 23f);
            MixDesktopLabel(effectName, MixDesktopShortName(effect.displayName,
                effectName.width, mixDesktopSmallStyle), mixDesktopSmallStyle,
                effect.displayName);
            MixDesktopLabel(MixDesktopRect(313f, 680f, 126f, 19f),
                SettingsText("单次播放", "ONE SHOT"), mixDesktopSmallStyle);
            if (MixDesktopButton(MixDesktopRect(442f, 662f, 27f, 31f), "×",
                    canEdit, MixDesktopSilver,
                    SettingsText("移除插入音效", "REMOVE INSERT EFFECT")))
            {
                mixAlchemyInsertEffectId = "";
                mixAlchemyResult = null;
                PlayAlchemyClick(.86f);
            }
        }

        MixDesktopPanel(timeline, new Color(.16f, .10f, .22f),
            effect == null ? new Color(.42f, .35f, .50f) : acid);
        for (var tick = 0; tick <= 8; tick++)
        {
            var x = timeline.x + timeline.width * tick / 8f;
            MixDesktopFill(new Rect(x, timeline.y + timeline.height -
                (tick % 2 == 0 ? 13f : 8f), 1f,
                tick % 2 == 0 ? 13f : 8f), new Color(.68f, .62f, .75f));
        }
        var markerX = Mathf.Clamp(timeline.x + timeline.width *
            mixAlchemyInsertEffectTimeNormalized,
            timeline.x + 2f, timeline.xMax - 2f);
        MixDesktopFill(new Rect(markerX - 2f, timeline.y + 20f, 4f,
            timeline.height - 23f), effect == null ? MixDesktopSilver : acid);
        var insertSeconds = duration * mixAlchemyInsertEffectTimeNormalized;
        var oldAlignment = mixDesktopWhiteStyle.alignment;
        MixDesktopLabel(new Rect(timeline.x + 9f, timeline.y + 22f,
                70f, 18f), "0:00", mixDesktopWhiteStyle);
        mixDesktopWhiteStyle.alignment = TextAnchor.MiddleRight;
        MixDesktopLabel(new Rect(timeline.xMax - 79f, timeline.y + 22f,
                70f, 18f),
            duration > 0f ? StoreDesktopTime(duration) : "--:--",
            mixDesktopWhiteStyle);
        mixDesktopWhiteStyle.alignment = TextAnchor.MiddleCenter;
        var oldMarkerColor = mixDesktopWhiteStyle.normal.textColor;
        mixDesktopWhiteStyle.normal.textColor = effect == null
            ? MixDesktopSilver : acid;
        var markerLabelX = Mathf.Clamp(markerX - 62f,
            timeline.x + 4f, timeline.xMax - 128f);
        MixDesktopLabel(new Rect(markerLabelX, timeline.y + 2f,
                124f, 18f),
            duration > 0f
                ? $"INSERT {StoreDesktopTime(insertSeconds)}"
                : SettingsText("等待素材", "WAITING"),
            mixDesktopWhiteStyle);
        mixDesktopWhiteStyle.normal.textColor = oldMarkerColor;
        mixDesktopWhiteStyle.alignment = oldAlignment;

        if (canEdit && effect != null && duration > 0f &&
            timeline.Contains(Event.current.mousePosition))
        {
            UseHandCursor(timeline);
            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0)
            {
                mixAlchemyInsertEffectTimeNormalized = Mathf.Clamp01(
                    (Event.current.mousePosition.x - timeline.x) /
                    timeline.width);
                mixAlchemyResult = null;
                PlayAlchemyClick(1.08f);
                Event.current.Use();
            }
        }
    }

    private float MixAlchemyLongestInputSeconds()
    {
        var duration = 0f;
        var inputs = CurrentAlchemyInputs();
        for (var index = 0; index < inputs.Count; index++)
        {
            EnsureMusicFileClip(inputs[index]);
            if (inputs[index]?.clip != null)
                duration = Mathf.Max(duration, inputs[index].clip.length);
        }
        return Mathf.Min(60f, duration);
    }

    private void DrawMixDesktopControl(bool canEdit)
    {
        var inputs = CurrentAlchemyInputs();
        var voiceChangerUnlocked = VoiceChangerUnlocked();
        if (!voiceChangerUnlocked) hyperVocalEnabled = false;
        var infoWidth = voiceChangerUnlocked ? 270f : 680f;
        MixDesktopLabel(MixDesktopRect(257, 594, infoWidth, 31),
            SettingsText($"已装入 {inputs.Count}/5 个文件", $"LOADED {inputs.Count}/5 FILES"),
            mixDesktopHeadingStyle);
        MixDesktopLabel(MixDesktopRect(257, 624, infoWidth, 23),
            SettingsText("普通混音需要 2 条素材",
                "NORMAL MIXES NEED 2 FILES"),
            mixDesktopSmallStyle);
        MixDesktopLabel(MixDesktopRect(257, 658, infoWidth, 32),
            sfxSamplerUnlocked
                ? SettingsText("定时音效请使用桌面音效器",
                    "USE THE DESKTOP SFX SAMPLER FOR TIMED SOUNDS")
                : SettingsText("音效器将在 FEAT 合作后解锁",
                    "SFX SAMPLER UNLOCKS AFTER THE FEAT COLLAB"),
            mixDesktopSmallStyle);
        if (voiceChangerUnlocked)
            DrawMixDesktopVoiceChanger(canEdit);
        var ready = canEdit && MixAlchemyInputsMeetCurrentMinimum(inputs, null);
        if (MixDesktopButton(MixDesktopStartMixingButtonRect(),
                mixAlchemyRendering ? SettingsText("正在混音…", "MIXING…") :
                SettingsText("开始混音", "START MIXING"), ready,
                ready ? acid : new Color(.60f, .53f, .67f)))
            BeginMixAlchemyRender(inputs);
    }

    private void DrawMixDesktopVoiceChanger(bool canEdit)
    {
        var panel = MixDesktopVoiceChangerPanelRect();
        MixDesktopPanel(panel, new Color(.82f, .785f, .875f),
            hyperVocalEnabled ? acid : new Color(.48f, .38f, .56f));
        MixDesktopLabel(MixDesktopRect(564, 596, 210, 25),
            SettingsText("人声效果", "VOICE FX"), mixDesktopHeadingStyle,
            SettingsText("下面四个滑杆只改变人声，不会改变 Beat。",
                "THE FOUR SLIDERS BELOW CHANGE VOCALS, NOT THE BEAT."));
        var switchTooltip = SettingsText(
            "人声效果总开关：关掉后，下面四种效果都不会加入最终混音。",
            "VOCAL FX MASTER SWITCH: WHEN OFF, NONE OF THE FOUR EFFECTS ARE ADDED TO THE FINAL MIX.");
        if (MixDesktopButton(MixDesktopRect(832, 596, 84, 25),
                hyperVocalEnabled ? SettingsText("效果：开", "FX: ON") :
                SettingsText("效果：关", "FX: OFF"), canEdit,
                hyperVocalEnabled ? acid : new Color(.60f, .53f, .67f),
                switchTooltip))
        {
            hyperVocalEnabled = !hyperVocalEnabled;
            mixAlchemyResult = null;
            PlayAlchemyClick(hyperVocalEnabled ? 1.12f : .92f);
        }

        DrawMixDesktopMacroControl(0, "修音", "CORRECT", "自然", "NATURAL",
            "修", "TUNED", SettingsText(
                "同时控制音准修正强度与速度：左边保留原唱，右边更准、更有 AutoTune 吸附感。",
                "CONTROLS BOTH PITCH-CORRECTION STRENGTH AND SPEED: NATURAL ON THE LEFT, TIGHTER AUTOTUNE ON THE RIGHT."),
            ref hyperVocalCorrectionMacro, canEdit);
        DrawMixDesktopMacroControl(1, "质感", "TEXTURE", "干净", "CLEAN",
            "破碎", "BROKEN", SettingsText(
                "同时控制饱和、压缩、暗色调和跟随人声的沙感：右边更粗糙、更破碎。",
                "CONTROLS SATURATION, COMPRESSION, DARK TONE AND VOCAL-FOLLOWING GRIT: ROUGHER AND MORE BROKEN TO THE RIGHT."),
            ref hyperVocalTextureMacro, canEdit);
        DrawMixDesktopMacroControl(2, "空间", "SPACE", "集中", "CENTER",
            "宽", "WIDE", SettingsText(
                "中心主唱保持清楚，只把延迟和轻微变调的影子铺到左右两侧。",
                "KEEPS THE DRY LEAD CLEAR IN THE CENTER AND SPREADS QUIET DELAYED, SLIGHTLY DETUNED SHADOWS TO THE SIDES."),
            ref hyperVocalSpaceMacro, canEdit);
        DrawMixDesktopMacroControl(3, "音高", "PITCH", "低沉", "DEEP",
            "高音", "HIGH", SettingsText(
                "50 保持原声；向右同时抬高音高与共振峰，声音更高、更尖亮；向左变得更低沉、厚重。",
                "50 KEEPS THE ORIGINAL VOICE; RIGHT RAISES PITCH AND FORMANTS FOR A HIGHER, SHARPER VOICE, LEFT MAKES IT DEEPER AND HEAVIER."),
            ref hyperVocalVoiceMacro, canEdit);
    }

    private void DrawMixDesktopMacroControl(int index, string chineseLabel,
        string englishLabel, string chineseLow, string englishLow,
        string chineseHigh, string englishHigh, string tooltip,
        ref float value, bool canEdit)
    {
        var row = MixDesktopVoiceControlRect(index);
        MixDesktopLabel(MixDesktopVoiceLabelRect(index),
            SettingsText(chineseLabel, englishLabel),
            mixDesktopVoiceLabelStyle, tooltip);
        var low = MixDesktopVoiceLowHintRect(index);
        MixDesktopLabel(low, SettingsText(chineseLow, englishLow),
            mixDesktopVoiceHintStyle, tooltip);
        var oldValue = value;
        var oldEnabled = GUI.enabled;
        GUI.enabled = canEdit;
        var slider = MixDesktopVoiceSliderRect(index);
        value = GUI.HorizontalSlider(slider,
            value, 0f, 1f);
        GUI.enabled = oldEnabled;
        var high = MixDesktopVoiceHighHintRect(index);
        MixDesktopLabel(high, SettingsText(chineseHigh, englishHigh),
            mixDesktopVoiceHintStyle, tooltip);
        var valueRect = MixDesktopVoiceValueRect(index);
        MixDesktopFill(valueRect, new Color(.72f, .68f, .79f));
        var oldAlignment = mixDesktopVoiceLabelStyle.alignment;
        mixDesktopVoiceLabelStyle.alignment = TextAnchor.MiddleCenter;
        MixDesktopLabel(valueRect, $"{Mathf.RoundToInt(value * 100f)}",
            mixDesktopVoiceLabelStyle, tooltip);
        mixDesktopVoiceLabelStyle.alignment = oldAlignment;
        MixDesktopLabel(row, "", GUIStyle.none, tooltip);
        if (!Mathf.Approximately(oldValue, value)) mixAlchemyResult = null;
    }

    private void DrawMixDesktopPreview(bool canInteract)
    {
        var result = HasPlayableAlchemyResult();
        var progress = mixAlchemyRendering ? Mathf.Clamp01((Time.unscaledTime -
            mixAlchemyRenderStartedAt) / MixAlchemyRenderDuration) : 0f;
        var title = mixAlchemyRendering ? SettingsText("正在混音", "MIX ENGINE") +
            $"  {Mathf.RoundToInt(progress * 100f):00}%" : result ?
            SettingsText("混音完成", "MIX COMPLETE") : SettingsText("波形预览", "WAVEFORM PREVIEW");
        var old = mixDesktopWhiteStyle.normal.textColor;
        mixDesktopWhiteStyle.normal.textColor = acid;
        MixDesktopLabel(MixDesktopRect(995, 598, 540, 27), title,
            mixDesktopWhiteStyle);
        mixDesktopWhiteStyle.normal.textColor = old;
        if (result && !mixAlchemyRendering)
        {
            DrawMusicFileDesktopIcon(MixDesktopRect(992, 628, 54, 54),
                mixAlchemyResult);
            var name = MixDesktopRect(1054, 630, 480, 29);
            MixDesktopLabel(name, MixDesktopShortName(mixAlchemyResult.displayName,
                name.width, mixDesktopWhiteStyle), mixDesktopWhiteStyle, mixAlchemyResult.displayName);
            var resultStatus = mixAlchemyResult.psychedelicFxLevel > 0
                ? SettingsText(
                    $"药效已写入 · 人声 / BEAT · {mixAlchemyResult.psychedelicFxEvents.Count} 个变异点",
                    $"PILL FX PRINTED · VOCAL / BEAT · {mixAlchemyResult.psychedelicFxEvents.Count} EVENTS")
                : FindMusicFile(mixAlchemyResult.id) != null
                    ? SettingsText("已保存至成品文件夹", "SAVED TO SONGS")
                    : SettingsText("已生成 · 命名后保存至成品", "NEW MIX · SAVED AFTER NAMING");
            MixDesktopLabel(MixDesktopRect(1054, 660, 480, 21),
                resultStatus, mixDesktopWhiteStyle);
            if (MixDesktopButton(MixDesktopRect(995, 694, 540, 37),
                    MixDesktopFilePlaying(mixAlchemyResult) ? SettingsText("■ 停止", "■ STOP") :
                    SettingsText("▶ 试听新作品", "▶ PLAY MIX"), canInteract, acid))
                ToggleAlchemyResultPreview();
            return;
        }
        var playing = vocalSource != null && vocalSource.isPlaying && vocalSource.clip != null;
        if (playing && Event.current.type == EventType.Repaint)
            vocalSource.GetOutputData(mixDesktopWaveSamples, 0);
        const int bars = 24;
        for (var i = 0; i < bars; i++)
        {
            var level = playing ? Mathf.Clamp01(Mathf.Abs(mixDesktopWaveSamples[i * 10]) * 5f) :
                mixAlchemyRendering ? Mathf.Abs(Mathf.Sin(i * 1.7f + Time.unscaledTime * 9f)) :
                .15f + (i * 17 % 47) / 100f;
            var height = 8f + level * 49f;
            var pillOffset = PillWaveformVisualOffset(i);
            MixDesktopFill(MixDesktopRect(999 + i * 14 + pillOffset.x,
                    711 - height + pillOffset.y, 6, height),
                playing || mixAlchemyRendering ? acid : new Color(.32f, .42f, .16f));
        }
        var previewFile = FindMusicFile(mixAlchemyPreviewFileId);
        var caption = mixAlchemyRendering ? SettingsText("拆分频段 / 合并音轨 / 离线渲染",
                "SPLIT BANDS / COMBINE / RENDER") : playing && previewFile != null ? previewFile.displayName :
            SettingsText("单击文件试听", "CLICK A FILE TO PREVIEW");
        var captionRect = MixDesktopRect(995, 719, 540, 22);
        MixDesktopLabel(captionRect, MixDesktopShortName(caption, captionRect.width,
            mixDesktopWhiteStyle), mixDesktopWhiteStyle, caption);
    }

    private void DrawMixDesktopDragGhost()
    {
        if (!mixAlchemyDragging || string.IsNullOrEmpty(mixAlchemyDragFileId)) return;
        var file = FindMusicFile(mixAlchemyDragFileId);
        if (file == null) return;
        mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
        var pointer = GUIUtility.ScreenToGUIPoint(mixAlchemyDragPointerScreen);
        var rect = new Rect(pointer.x + 12f, pointer.y + 12f, 200f, 46f);
        MixDesktopPanel(rect, MixDesktopPaper, MusicFileAccent(file.type));
        DrawMusicFileDesktopIcon(new Rect(rect.x + 3, rect.y + 2, 40, 40), file);
        var label = new Rect(rect.x + 47, rect.y + 2, 145, 22);
        MixDesktopLabel(label, MixDesktopShortName(file.displayName, label.width,
            mixDesktopSmallStyle), mixDesktopSmallStyle);
        MixDesktopLabel(new Rect(label.x, rect.y + 24, 145, 19),
            StitchModeActive
                ? stitchDraggingClipIndex >= 0
                    ? SettingsText("吸附到格子 / 拖出删除", "SNAP / DRAG OUT TO REMOVE")
                    : SettingsText("拖到右侧格子", "DROP ON THE GRID")
                : mixDesktopTrashDropScreenRect.Contains(mixAlchemyDragPointerScreen)
                ? IsProtectedStoreMixerFile(file) ? SettingsText("受保护，不能删除", "PROTECTED FILE") :
                    SettingsText("松开后确认删除", "DROP TO CONFIRM DELETE")
                : SettingsText("拖入槽位 / 垃圾桶", "DROP INTO SLOT / TRASH"), mixDesktopSmallStyle);
    }
}
