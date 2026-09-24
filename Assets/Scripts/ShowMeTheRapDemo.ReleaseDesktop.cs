using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private GUIStyle releaseDesktopText;
    private GUIStyle releaseDesktopSmall;
    private GUIStyle releaseDesktopHeading;
    private GUIStyle releaseDesktopTiny;
    private GUIStyle releaseDesktopTableHeader;
    private GUIStyle releaseDesktopTableCell;
    private GUIStyle releaseDesktopTableCellCenter;
    private GUIStyle releaseDesktopTitleBarText;
    private GUIStyle releaseDesktopTitleBarSmall;
    [NonSerialized] private bool releaseDesktopStylesReady;
    private Vector2 releaseDesktopSongScroll;
    private MusicFileData releaseDesktopHoveredMix;
    [NonSerialized] private bool releaseDesktopCommentAutoScrollPending;
    private static readonly Color ReleaseDesktopPaper = new Color(.86f, .845f, .89f);
    private static readonly Color ReleaseDesktopSilver = new Color(.73f, .70f, .79f);
    private static readonly Color ReleaseDesktopInk = new Color(.11f, .08f, .16f);
    private static readonly Color ReleaseDesktopBlue = new Color(.12f, .035f, .48f);

    private static Rect ReleaseDesktopRect(float x, float y, float width, float height)
    {
        return new Rect(x * 1180f / 1600f, y * 708f / 900f,
            width * 1180f / 1600f, height * 708f / 900f);
    }

    private static Rect ReleaseDesktopScreenRect()
    {
        // Keep a narrow CRT surround and reserve the top bezel for Settings.
        // The software should occupy the screen, not shrink with the chassis.
        return new Rect(20f, 64f, 1140f, 624f);
    }

    private static Rect ReleaseDesktopMonitorRect()
    {
        // Zoom the original artwork around its glass instead of squeezing
        // the software into the full monitor's thick bezel and side controls.
        var screen = ReleaseDesktopScreenRect();
        var sx = screen.width / 1324f;
        var sy = screen.height / 724f;
        return new Rect(screen.x - 134f * sx, screen.y - 102f * sy,
            1672f * sx, 941f * sy);
    }

    private static Matrix4x4 ReleaseDesktopScreenMatrix()
    {
        var screen = ReleaseDesktopScreenRect();
        return Matrix4x4.TRS(new Vector3(screen.x, screen.y, 0f),
            Quaternion.identity, new Vector3(screen.width / 1180f, screen.height / 708f, 1f));
    }

    private static Rect ReleaseDesktopContentRect(Rect desktopRect)
    {
        var matrix = ReleaseDesktopScreenMatrix();
        var min = matrix.MultiplyPoint3x4(desktopRect.min);
        var max = matrix.MultiplyPoint3x4(desktopRect.max);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void EnsureReleaseDesktopStyles()
    {
        if (releaseDesktopStylesReady && releaseDesktopText != null && releaseDesktopTableHeader != null &&
            releaseDesktopTableCell != null && releaseDesktopTableCellCenter != null &&
            releaseDesktopTitleBarText != null && releaseDesktopTitleBarSmall != null)
        {
            // GUIStyle instances can survive Editor hot reloads. Reassert the
            // optical baseline so an older cached title style cannot return.
            releaseDesktopTitleBarText.contentOffset = Vector2.zero;
            releaseDesktopTitleBarSmall.contentOffset = Vector2.zero;
            return;
        }
        releaseDesktopText = CreateReleaseDesktopTextStyle(phoneNavStyle, 16);
        releaseDesktopSmall = new GUIStyle(releaseDesktopText) { fontSize = 14 };
        releaseDesktopTiny = new GUIStyle(releaseDesktopText) { fontSize = 12 };
        releaseDesktopHeading = new GUIStyle(releaseDesktopText)
            { fontSize = 18, fontStyle = FontStyle.Bold };
        releaseDesktopTableCell = new GUIStyle(releaseDesktopText)
        {
            alignment = TextAnchor.MiddleLeft,
            fixedHeight = 0f,
            stretchHeight = true,
            margin = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(0, 0, 0, 0),
            overflow = new RectOffset(0, 0, 0, 0),
            contentOffset = new Vector2(0f, 2f)
        };
        releaseDesktopTableCellCenter = new GUIStyle(releaseDesktopTableCell)
            { alignment = TextAnchor.MiddleCenter };
        releaseDesktopTableHeader = new GUIStyle(releaseDesktopTableCellCenter)
            { fontSize = 14, fontStyle = FontStyle.Bold, contentOffset = new Vector2(0f, 1f) };
        releaseDesktopTitleBarText = new GUIStyle(releaseDesktopTableCell)
        {
            fontSize = 16,
            contentOffset = Vector2.zero
        };
        releaseDesktopTitleBarSmall = new GUIStyle(releaseDesktopTitleBarText)
            { fontSize = 14 };
        releaseDesktopStylesReady = true;
    }

    private static GUIStyle CreateReleaseDesktopTextStyle(GUIStyle source, int fontSize)
    {
        // Keep the font, but not the phone skin's layout metrics. Every label
        // must center within the supplied control rect, including after reload.
        return new GUIStyle(source)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleLeft,
            fixedWidth = 0f,
            fixedHeight = 0f,
            stretchHeight = true,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            border = new RectOffset(0, 0, 0, 0),
            overflow = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
    }

    private static Rect ReleaseDesktopSongNameCell(Rect row)
    {
        return new Rect(row.x + 37f, row.y, row.width - 232f, row.height);
    }

    private static Rect ReleaseDesktopSongDurationCell(Rect row)
    {
        return new Rect(row.xMax - 190f, row.y, 85f, row.height);
    }

    private static Rect ReleaseDesktopSongModifiedCell(Rect row)
    {
        return new Rect(row.xMax - 100f, row.y, 100f, row.height);
    }

    private void ReleaseDesktopFill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
    }

    private void ReleaseDesktopPanel(Rect rect, Color fill, Color border)
    {
        ReleaseDesktopFill(rect, fill);
        GUI.color = border;
        DrawOutline(rect, 1f);
        GUI.color = Color.white;
    }

    private void ReleaseDesktopLabel(Rect rect, string text, GUIStyle style,
        Color? color = null, string tooltip = "")
    {
        var old = style.normal.textColor;
        var oldHover = style.hover.textColor;
        // The phone skin's white hover captions disappear on pale windows.
        // Static labels retain their readable color when the pointer crosses.
        style.normal.textColor = style.hover.textColor = color ?? ReleaseDesktopInk;
        GUI.Label(rect, new GUIContent(text ?? "", tooltip), style);
        style.normal.textColor = old;
        style.hover.textColor = oldHover;
    }

    private bool ReleaseDesktopButton(Rect rect, string text, bool enabled,
        Color? fill = null)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var baseColor = fill ?? ReleaseDesktopSilver;
        ReleaseDesktopFill(rect, hovered ? Color.Lerp(baseColor, Color.white, .18f) : baseColor);
        ReleaseDesktopFill(new Rect(rect.x, rect.y, rect.width, 1.5f), Color.white);
        ReleaseDesktopFill(new Rect(rect.x, rect.y, 1.5f, rect.height), Color.white);
        ReleaseDesktopFill(new Rect(rect.x, rect.yMax - 1.5f, rect.width, 1.5f), new Color(.31f, .25f, .40f));
        ReleaseDesktopFill(new Rect(rect.xMax - 1.5f, rect.y, 1.5f, rect.height), new Color(.31f, .25f, .40f));
        var align = releaseDesktopText.alignment;
        releaseDesktopText.alignment = TextAnchor.MiddleCenter;
        ReleaseDesktopLabel(rect, text, releaseDesktopText,
            enabled ? ReleaseDesktopInk : new Color(.42f, .38f, .47f));
        releaseDesktopText.alignment = align;
        var previous = GUI.enabled;
        GUI.enabled = enabled;
        if (hovered) UseHandCursor(rect);
        var clicked = UiButton(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = previous;
        return clicked;
    }

    private void DrawReleaseDesktop()
    {
        if (firstReleaseKitEventActive)
        {
            DrawFirstReleaseKitEvent();
            return;
        }
        var enabled = GUI.enabled;
        var color = GUI.color;
        var content = GUI.contentColor;
        var matrix = GUI.matrix;
        try
        {
            GUI.enabled = true;
            GUI.color = GUI.contentColor = Color.white;
            EnsureReleaseDesktopStyles();
            EnsureFirstChapterMusicLibrary();
            if (releaseForumPlateTexture != null)
                GUI.DrawTexture(ReleaseDesktopMonitorRect(), releaseForumPlateTexture,
                    ScaleMode.StretchToFill);
            else
                ReleaseDesktopFill(new Rect(0f, 0f, 1180f, 708f), ReleaseDesktopInk);

            // Transform the whole desktop, including fonts, scrolling and
            // pointer hit tests, into the original monitor's screen.
            GUI.matrix = matrix * ReleaseDesktopScreenMatrix();
            GUI.BeginGroup(new Rect(0f, 0f, 1180f, 708f));
            try
            {
                DrawReleaseDesktopShell(releaseResultAcknowledged
                    ? ReleaseForumBrand(UsesEnglishContent()) + " v1.0"
                    : "RAPORDIE PUBLISHER v1.02");
                if (releaseUploadPending) DrawReleaseDesktopPublish();
                else if (ReleaseDesktopIntroActive()) DrawReleaseDesktopIntro();
                else if (!releaseResultAcknowledged) DrawReleaseDesktopResult();
                else DrawReleaseDesktopThread();
                DrawReleaseDesktopTaskbar();
            }
            finally { GUI.EndGroup(); }
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.enabled = enabled;
            GUI.color = color;
            GUI.contentColor = content;
        }
    }

    private void DrawReleaseDesktopShell(string title)
    {
        ReleaseDesktopFill(ReleaseDesktopRect(0, 0, 1600, 900), new Color(.025f, .018f, .065f));
        ReleaseDesktopPanel(ReleaseDesktopRect(10, 17, 1580, 827),
            new Color(.79f, .77f, .84f), new Color(.94f, .91f, .98f));
        ReleaseDesktopFill(ReleaseDesktopRect(17, 25, 1566, 45), ReleaseDesktopBlue);
        ReleaseDesktopLabel(ReleaseDesktopRect(32, 25, 720, 45), title,
            releaseDesktopTitleBarText, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(760, 25, 360, 45), "• LOCAL / OFFLINE",
            releaseDesktopTitleBarSmall, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(1328, 25, 190, 45),
            DateTime.Now.ToString("hh:mm tt"), releaseDesktopTitleBarSmall, Color.white);
        foreach (var pair in new[] { ("—", 1500f), ("□", 1530f) })
            ReleaseDesktopButton(ReleaseDesktopRect(pair.Item2, 31, 24, 27), pair.Item1, true);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1560, 31, 24, 27), "×", true))
            ReturnDirectProductionFlowToStudio();
        ReleaseDesktopFill(ReleaseDesktopRect(18, 70, 1564, 48), new Color(.87f, .85f, .89f));
        ReleaseDesktopLabel(ReleaseDesktopRect(35, 73, 540, 39),
            SettingsText("文件(F)　 编辑(E)　 查看(V)　 帮助(H)",
                "FILE(F)   EDIT(E)   VIEW(V)   HELP(H)"), releaseDesktopSmall);
    }

    private void DrawReleaseDesktopTaskbar()
    {
        ReleaseDesktopPanel(ReleaseDesktopRect(0, 850, 1600, 50),
            new Color(.18f, .14f, .29f), new Color(.61f, .54f, .73f));
        ReleaseDesktopButton(ReleaseDesktopRect(12, 856, 78, 37), SettingsText("开始", "START"), true);
        ReleaseDesktopLabel(ReleaseDesktopRect(1450, 856, 135, 37),
            DateTime.Now.ToString("hh:mm tt"), releaseDesktopSmall, Color.white);
    }

    private List<MusicFileData> ReleaseDesktopMixes()
    {
        return firstChapterMusicLibrary.FindAll(file => MusicFileRecordIsVisible(file) &&
            file.type == MusicFileType.FullMix);
    }

    private void DrawReleaseDesktopPublish()
    {
        releaseDesktopHoveredMix = null;
        var list = ReleaseDesktopRect(31, 137, 655, 515);
        ReleaseDesktopPanel(list, ReleaseDesktopPaper, new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(48, 143, 600, 38),
            SettingsText("选择要发布的成品", "SELECT A MIXED MASTER"),
            releaseDesktopHeading);
        var mixes = ReleaseDesktopMixes();
        var viewport = ReleaseDesktopRect(49, 222, 615, 364);
        var headerRow = ReleaseDesktopRect(49, 189, 615, 30);
        headerRow.width = viewport.width - 20f;
        ReleaseDesktopLabel(ReleaseDesktopSongNameCell(headerRow),
            SettingsText("名称", "NAME"), releaseDesktopTableHeader);
        ReleaseDesktopLabel(ReleaseDesktopSongDurationCell(headerRow),
            SettingsText("时长", "DURATION"), releaseDesktopTableHeader);
        ReleaseDesktopLabel(ReleaseDesktopSongModifiedCell(headerRow),
            SettingsText("状态", "STATUS"), releaseDesktopTableHeader);
        var contentHeight = Mathf.Max(viewport.height, mixes.Count * 48f * 708f / 900f);
        releaseDesktopSongScroll = GUI.BeginScrollView(viewport, releaseDesktopSongScroll,
            new Rect(0, 0, viewport.width - 17f, contentHeight));
        for (var i = 0; i < mixes.Count; i++)
        {
            var file = mixes[mixes.Count - 1 - i];
            var row = new Rect(0, i * 38f, viewport.width - 20f, 36f);
            var selected = selectedReleaseMusicFileId == file.id;
            if (selected) ReleaseDesktopFill(row, new Color(.25f, .10f, .62f));
            DrawMusicFileDesktopIcon(new Rect(row.x + 7, row.y + 5, 23, 23), file);
            ReleaseDesktopLabel(ReleaseDesktopSongNameCell(row),
                file.displayName, releaseDesktopTableCell,
                selected ? Color.white : ReleaseDesktopInk);
            var duration = file.clip != null ? TimeSpan.FromSeconds(file.clip.length).ToString(@"mm\:ss") : "--:--";
            ReleaseDesktopLabel(ReleaseDesktopSongDurationCell(row), duration,
                releaseDesktopTableCellCenter, selected ? Color.white : ReleaseDesktopInk);
            ReleaseDesktopLabel(ReleaseDesktopSongModifiedCell(row),
                ReleaseMasterAlreadyPublished(file) ? SettingsText("已发行", "RELEASED")
                    : SettingsText("未发行", "NEW"), releaseDesktopTableCellCenter,
                selected ? Color.white : ReleaseDesktopInk);
            if (row.Contains(Event.current.mousePosition))
            {
                releaseDesktopHoveredMix = file;
                UseHandCursor(row);
            }
            if (UiButton(row, GUIContent.none, GUIStyle.none))
            {
                selectedReleaseMusicFileId = selected ? "" : file.id;
                if (!selected) EnsureMusicFileClip(file);
            }
        }
        GUI.EndScrollView();
        ReleaseDesktopLabel(ReleaseDesktopRect(52, 608, 260, 27),
            SettingsText($"共 {mixes.Count} 个文件", $"{mixes.Count} FILES"), releaseDesktopSmall);
        ReleaseDesktopButton(ReleaseDesktopRect(521, 597, 143, 39),
            SettingsText("刷新(R)", "REFRESH(R)"), true);

        var selectedMix = SelectedReleaseMusicFile();
        DrawReleaseDesktopPublishInfo(selectedMix);
        DrawReleaseDesktopPublishSettings();

        ReleaseDesktopPanel(ReleaseDesktopRect(32, 677, 870, 93),
            new Color(.78f, .72f, .89f), new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(61, 687, 800, 27), "TIPS",
            releaseDesktopHeading, new Color(.18f, .08f, .49f));
        ReleaseDesktopLabel(ReleaseDesktopRect(61, 718, 800, 38),
            ReleaseMasterAlreadyPublished(selectedMix) ? ReleaseAlreadyPublishedMessage()
                : track05MissionAccepted && briefIndex == 4
                    ? SettingsText(
                        "TRACK 05 只要求成品包含 RARE 808 落点；无需歌词或录音。",
                        "TRACK 05 ONLY REQUIRES THE RARE 808 PLACEMENT IN THE MASTER; LYRICS AND RECORDING ARE OPTIONAL.")
                : producerCollabActive && IsTaskReleaseRoute()
                    ? SettingsText(
                        "FEAT 只要求成品包含指定 Beat；无需歌词或录音。",
                        "FEAT ONLY REQUIRES THE ASSIGNED BEAT IN THE MASTER; LYRICS AND RECORDING ARE OPTIONAL.")
                : SettingsText("任务发布需要先完成写词、录音的任务模式。",
                    "COMPLETE LYRICS AND RECORDING IN TASK MODE BEFORE A TASK RELEASE."),
            new GUIStyle(releaseDesktopSmall) { wordWrap = true });
        var canUpload = CanPublishReleaseMaster(selectedMix);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1027, 677, 528, 93),
                ReleaseMasterAlreadyPublished(selectedMix) ? SettingsText("此版本已发行", "ALREADY RELEASED")
                    : SettingsText("发布 / UPLOAD", "PUBLISH / UPLOAD"), canUpload,
                new Color(.66f, .57f, .87f)))
        {
            if (GenerateRelease())
            {
                releaseUploadPending = false;
                BeginReleaseCommentsFromCaller();
                status = SettingsText("母带已上传 · 查看发行结算", "MASTER UPLOADED · VIEW RELEASE RESULT");
            }
        }
        DrawReleaseDesktopMixHoverCard();
    }

    private void DrawReleaseDesktopMixHoverCard()
    {
        var file = releaseDesktopHoveredMix;
        if (file == null) return;
        if (!file.vibeManualOverride && !file.vibeAutoGenerated)
            VibeProfileResolver.RebuildMaterialVibe(file);
        var profile = file.vibeProfile;

        var size = ReleaseDesktopRect(0f, 0f, 390f,
            profile == null ? 150f : 260f).size;
        var pointer = Event.current.mousePosition;
        var popup = new Rect(pointer.x + 14f, pointer.y + 14f,
            size.x, size.y);
        // Keep the card above the persistent taskbar, which is drawn after
        // the publish window and would otherwise cover its bottom edge.
        var screen = ReleaseDesktopRect(0f, 0f, 1600f, 842f);
        if (popup.xMax > screen.xMax - 8f)
            popup.x = pointer.x - popup.width - 14f;
        if (popup.yMax > screen.yMax - 8f)
            popup.y = pointer.y - popup.height - 14f;
        popup.x = Mathf.Clamp(popup.x, screen.x + 8f,
            screen.xMax - popup.width - 8f);
        popup.y = Mathf.Clamp(popup.y, screen.y + 8f,
            screen.yMax - popup.height - 8f);

        ReleaseDesktopPanel(popup, new Color(.92f, .90f, .95f),
            new Color(.24f, .12f, .48f));
        var header = new Rect(popup.x + 1f, popup.y + 1f,
            popup.width - 2f, 31f);
        ReleaseDesktopFill(header, ReleaseDesktopBlue);
        var titleStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        ReleaseDesktopLabel(new Rect(header.x + 10f, header.y,
                header.width - 20f, header.height), file.displayName,
            titleStyle, Color.white);

        var resolvedStyle = profile == null
            ? SettingsText("未定型", "UNDEFINED")
            : SongGenreResolver.HeaderLabel(
                SongGenreResolver.Resolve(profile), UsesEnglishContent());
        var metaStyle = new GUIStyle(releaseDesktopTiny)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 39f,
                popup.width - 24f, 21f),
            SettingsText("风格 · ", "STYLE · ") + resolvedStyle,
            metaStyle, new Color(.24f, .12f, .48f));

        if (profile == null)
        {
            ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 69f,
                    popup.width - 24f, 24f),
                SettingsText("暂无 Vibe 数据", "NO VIBE DATA"),
                releaseDesktopTiny, new Color(.42f, .36f, .50f));
            return;
        }

        ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 65f,
                popup.width - 24f, 19f), "VIBE", metaStyle,
            new Color(.43f, .31f, .57f));
        var top = StoreDesktopTopVibeIndices(profile);
        for (var rank = 0; rank < top.Length; rank++)
        {
            var value = Mathf.Clamp(
                StoreDesktopVibeValue(profile, top[rank]), 0f, 100f);
            var row = new Rect(popup.x + 12f,
                popup.y + 90f + rank * 29f, popup.width - 24f, 24f);
            ReleaseDesktopPanel(row, new Color(.73f, .69f, .80f),
                new Color(.29f, .17f, .47f));
            ReleaseDesktopFill(new Rect(row.x + 1f, row.y + 1f,
                    Mathf.Max(0f, (row.width - 2f) * value / 100f),
                    row.height - 2f),
                rank == 0 ? new Color(.43f, .20f, .72f) :
                    new Color(.54f, .34f, .76f));
            var labelStyle = new GUIStyle(metaStyle)
            {
                alignment = TextAnchor.MiddleLeft
            };
            var scoreStyle = new GUIStyle(labelStyle)
            {
                alignment = TextAnchor.MiddleRight
            };
            ReleaseDesktopLabel(new Rect(row.x + 8f, row.y,
                    row.width - 72f, row.height),
                StoreDesktopVibeLabel(top[rank]), labelStyle, Color.white);
            ReleaseDesktopLabel(new Rect(row.x, row.y,
                    row.width - 8f, row.height),
                $"{Mathf.RoundToInt(value)}/100", scoreStyle,
                Color.white);
        }
    }

    private void DrawReleaseDesktopPublishSettings()
    {
        ReleaseDesktopPanel(ReleaseDesktopRect(707, 450, 848, 202),
            ReleaseDesktopPaper, new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(724, 456, 790, 34),
            SettingsText("发布设置 / PUBLISH SETTINGS", "PUBLISH SETTINGS"), releaseDesktopHeading);
        DrawReleaseDesktopRoute(ReleaseDesktopRect(733, 502, 380, 60), 0,
            SettingsText("任务发布 (Still Alive)", "TASK RELEASE"));
        DrawReleaseDesktopRoute(ReleaseDesktopRect(733, 571, 380, 60), 1,
            SettingsText("自由发布", "FREE RELEASE"));
        ReleaseDesktopLabel(ReleaseDesktopRect(1139, 498, 155, 28),
            SettingsText("发布到", "PUBLISH TO"), releaseDesktopSmall);
        DrawReleaseDesktopSettingValue(ReleaseDesktopRect(1135, 526, 385, 42),
            SettingsText("UNDERGO 论坛（本地节点）",
                "UNDERGO BBS  (LOCAL NODE)"));
        ReleaseDesktopLabel(ReleaseDesktopRect(1139, 576, 155, 28),
            SettingsText("可见范围", "VISIBILITY"), releaseDesktopSmall);
        DrawReleaseDesktopSettingValue(ReleaseDesktopRect(1135, 603, 385, 34),
            SettingsText("公开 / PUBLIC", "PUBLIC"));
    }

    private void DrawReleaseDesktopSettingValue(Rect rect, string value)
    {
        ReleaseDesktopPanel(rect, Color.white, new Color(.34f, .27f, .43f));
        var inset = ReleaseDesktopRect(0, 0, 15, 0).width;
        ReleaseDesktopLabel(new Rect(rect.x + inset, rect.y, rect.width - 2f * inset, rect.height),
            value, releaseDesktopSmall);
    }

    private void DrawReleaseDesktopRoute(Rect rect, int route, string label)
    {
        var selected = releaseRouteSelection == route;
        if (selected) ReleaseDesktopPanel(rect, new Color(.81f, .77f, .90f), ReleaseDesktopBlue);
        ReleaseDesktopLabel(new Rect(rect.x + 43, rect.y, rect.width - 43, rect.height), label,
            releaseDesktopSmall);
        ReleaseDesktopPanel(new Rect(rect.x + 10, rect.center.y - 7, 14, 14), Color.white, ReleaseDesktopBlue);
        if (selected) ReleaseDesktopFill(new Rect(rect.x + 13, rect.center.y - 4, 8, 8), ReleaseDesktopBlue);
        if (rect.Contains(Event.current.mousePosition)) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            SelectReleaseRoute(route);
    }

    private static Rect ReleaseDesktopPublishCoverRect()
    {
        var bounds = ReleaseDesktopRect(727f, 194f, 240f, 210f);
        var screen = ReleaseDesktopScreenRect();
        var sx = screen.width / 1180f;
        var sy = screen.height / 708f;
        var side = Mathf.Min(bounds.width * sx, bounds.height * sy);
        // The desktop scales differently on each axis; the visible cover must
        // still be square, with no distortion of the song's existing artwork.
        return new Rect(bounds.center.x - side / sx * .5f, bounds.y, side / sx, side / sy);
    }

    private static Rect ReleaseDesktopPublishInfoRowsRect()
    {
        return ReleaseDesktopRect(990f, 194f, 530f, 206f);
    }

    private void DrawReleaseDesktopPublishInfo(MusicFileData file)
    {
        ReleaseDesktopPanel(ReleaseDesktopRect(707, 137, 848, 300),
            ReleaseDesktopPaper, new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(724, 143, 790, 38),
            SettingsText("作品信息 / INFO", "FILE INFO / INFO"), releaseDesktopHeading);
        DrawReleaseDesktopPublishCover(file);
        DrawReleaseDesktopInfoRows(file, ReleaseDesktopPublishInfoRowsRect());
    }

    private void DrawReleaseDesktopPublishCover(MusicFileData file)
    {
        var cover = ReleaseDesktopPublishCoverRect();
        ReleaseDesktopPanel(cover, ReleaseDesktopSilver, new Color(.34f, .27f, .43f));
        var drawn = false;
        if (file != null)
        {
            var matrix = GUI.matrix;
            var screen = ReleaseDesktopScreenRect();
            var aspect = (screen.width / 1180f) / (screen.height / 708f);
            try
            {
                // Reuse the same saved/cached cover as the library and result
                // pages, compensating only the texture's vertical scale.
                GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(1f, aspect, 1f));
                drawn = DrawMusicFileAlbumCover(new Rect(cover.x + 2f,
                    cover.y / aspect + 2f, cover.width - 4f, cover.height / aspect - 4f), file);
            }
            finally { GUI.matrix = matrix; }
        }
        if (!drawn)
            ReleaseDesktopLabel(cover, file == null
                    ? SettingsText("未选择作品", "SELECT A SONG")
                    : SettingsText("封面暂不可用", "COVER UNAVAILABLE"),
                new GUIStyle(releaseDesktopSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = true });
        ReleaseDesktopLabel(ReleaseDesktopRect(727f, 408f, 240f, 24f),
            SettingsText("封面 / COVER", "COVER"),
            new GUIStyle(releaseDesktopSmall) { alignment = TextAnchor.MiddleCenter });
    }

    private void DrawReleaseDesktopInfoRows(MusicFileData file, float x, float y, float width)
    {
        DrawReleaseDesktopInfoRows(file, ReleaseDesktopRect(x, y, width, 206f));
    }

    private void DrawReleaseDesktopInfoRows(MusicFileData file, Rect bounds)
    {
        var values = file == null
            ? new[] { "--", "--", "--", "--", "--", "--" }
            : new[] { ReactionDisplayTitle(file), file.clip == null ? "--:--" : TimeSpan.FromSeconds(file.clip.length).ToString(@"mm\:ss"),
                file.bpm > 0 ? file.bpm.ToString("0") : "--", "Dm",
                string.IsNullOrWhiteSpace(ReactionFakeGenre(file)) ? "Boom Bap" : ReactionFakeGenre(file),
                file.clip == null ? "--" : (file.clip.samples * file.clip.channels * 2f / 1048576f).ToString("0.0") + " MB" };
        var labels = SettingsText("文件名:|时长:|BPM:|KEY:|风格:|大小:",
            "FILE:|LENGTH:|BPM:|KEY:|STYLE:|SIZE:").Split('|');
        for (var i = 0; i < values.Length; i++)
        {
            var row = new Rect(bounds.x, bounds.y + ReleaseDesktopRect(0, i * 35, 0, 0).y,
                bounds.width, ReleaseDesktopRect(0, 0, 0, 31).height);
            ReleaseDesktopFill(new Rect(row.x, row.yMax - 1, row.width, 1), new Color(.55f, .50f, .61f));
            ReleaseDesktopLabel(new Rect(row.x + 8, row.y, 90, row.height), labels[i], releaseDesktopSmall);
            ReleaseDesktopLabel(new Rect(row.x + 105, row.y, row.width - 115, row.height), values[i],
                releaseDesktopSmall, null, values[i]);
        }
    }

    private void DrawReleaseDesktopResult()
    {
        DrawReleaseDesktopResultContent(100f, false);
    }

    private void DrawReleaseDesktopResultContent(float elapsed, bool animating)
    {
        ReleaseDesktopLabel(ReleaseDesktopRect(35, 126, 900, 35),
            "RELEASE RESULT // FINAL MASTER", releaseDesktopHeading);
        DrawReleaseDesktopCover(ReleaseDesktopRect(56, 177, 335, 270));
        var master = SelectedReleaseMusicFile();
        ReleaseDesktopLabel(ReleaseDesktopRect(57, 465, 620, 40),
            ReactionDisplayTitle(master) ?? "FINAL_MASTER.WAV", releaseDesktopHeading);
        DrawReleaseDesktopInfoRows(master, 52, 511, 535);
        ReleaseDesktopPanel(ReleaseDesktopRect(420, 177, 330, 270),
            ReleaseDesktopPaper, new Color(.58f, .53f, .64f));
        ReleaseDesktopLabel(ReleaseDesktopRect(453, 190, 265, 38),
            SettingsText("综合等级", "OVERALL GRADE"), releaseDesktopHeading);
        var gradePop = 1f + .18f * (1f - ReleaseDesktopRevealProgress(elapsed, .30f, .72f));
        var grade = new GUIStyle(releaseDesktopHeading)
            { fontSize = Mathf.RoundToInt(62f * gradePop), alignment = TextAnchor.MiddleCenter };
        ReleaseDesktopLabel(ReleaseDesktopGradeValueRect(),
            elapsed >= .30f ? ReleaseGrade() : "--", grade,
            elapsed < .30f ? ReleaseDesktopSilver : !ReleaseOverallGradeAvailable
                ? ReleaseDesktopInk : new Color(.32f, .65f, .02f));
        if (elapsed >= .30f && !ReleaseOverallGradeAvailable)
            ReleaseDesktopLabel(ReleaseDesktopGradeNoteRect(), ReleaseOverallGradeNote,
                new GUIStyle(releaseDesktopSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = true });

        ReleaseDesktopPanel(ReleaseDesktopRect(773, 177, 782, 270),
            ReleaseDesktopPaper, new Color(.58f, .53f, .64f));
        ReleaseDesktopLabel(ReleaseDesktopRect(796, 188, 730, 35),
            ReleaseVocalScoreHeading, releaseDesktopHeading);
        for (var i = 0; i < 8; i++)
        {
            var reveal = ReleaseDesktopRevealProgress(elapsed, .92f + i * .105f, 1.06f + i * .105f);
            var cell = ReleaseDesktopRect(798 + i % 4 * 180, 232 + i / 4 * 84, 165, 70);
            var score = ReleaseDisplayedVocalScore(i);
            ReleaseDesktopPanel(cell, new Color(.82f, .80f, .86f),
                new Color(.50f, .45f, .56f));
            ReleaseDesktopLabel(new Rect(cell.x + 8, cell.y + 3, cell.width - 16, 25),
                ReleaseVocalMetricLabel(i), releaseDesktopSmall);
            var accent = score < 0 ? new Color(.44f, .40f, .49f) : new Color(.02f, .40f, .50f);
            ReleaseDesktopLabel(new Rect(cell.x + 8, cell.y + 27 + (1f - reveal) * 6f, cell.width - 16, 34),
                reveal <= 0f || score < 0 ? "--" : RecordingDnaGrade(score),
                releaseDesktopHeading, Color.Lerp(ReleaseDesktopSilver, accent, reveal));
        }
        if (elapsed >= .92f && !ReleaseOverallGradeAvailable)
            ReleaseDesktopLabel(ReleaseDesktopRect(798, 401, 730, 34), ReleaseMissingPerformanceHint,
                new GUIStyle(releaseDesktopTiny) { wordWrap = true });
        var showsTaskRelevance = releaseTaskRelevanceScore >= 0;
        if (showsTaskRelevance)
            ReleaseDesktopLabel(ReleaseDesktopRect(612, 454, 943, 25),
                ReleaseTaskRelevanceHint(), releaseDesktopTiny,
                releaseTaskRelevanceScore < 60
                    ? new Color(.62f, .16f, .30f) : ReleaseDesktopBlue);
        var scoreY = showsTaskRelevance
            ? new[] { 484f, 527f, 570f, 613f }
            : new[] { 494f, 548f, 602f };
        DrawReleaseDesktopScoreBar(ReleaseDesktopRect(612, scoreY[0], 805, 31),
            SettingsText("BEAT 评分", "BEAT SCORE"),
            Mathf.RoundToInt(ReleaseBeatScore() * ReleaseDesktopRevealProgress(elapsed, 2.02f, 2.92f)), acid);
        DrawReleaseDesktopScoreBar(ReleaseDesktopRect(612, scoreY[1], 805, 31),
            SettingsText("实验性", "EXPERIMENTAL"),
            Mathf.RoundToInt(ReleaseExperimentalScore() *
                ReleaseDesktopRevealProgress(elapsed, 2.62f, 3.52f)), beatLavender);
        var overallIndex = 2;
        if (showsTaskRelevance)
        {
            DrawReleaseDesktopScoreBar(ReleaseDesktopRect(612, scoreY[2], 805, 31),
                SettingsText("歌词相关度", "LYRIC RELEVANCE"),
                Mathf.RoundToInt(releaseTaskRelevanceScore *
                    ReleaseDesktopRevealProgress(elapsed, 2.92f, 3.72f)), beatIce);
            overallIndex = 3;
        }
        DrawReleaseDesktopScoreBar(ReleaseDesktopRect(612, scoreY[overallIndex], 805, 31),
            SettingsText("综合评分", "OVERALL SCORE"),
            ReleaseOverallGradeAvailable
                ? Mathf.RoundToInt(rating * ReleaseDesktopRevealProgress(elapsed, 3.12f, 4.02f)) : -1, beatRose);
        DrawReleaseDesktopRewards(ReleaseDesktopRect(612, 656, 943, 69),
            ReleaseDesktopRevealProgress(elapsed, 4.30f, 5.38f));
        if (animating)
        {
            if (releaseScoreAcknowledged && elapsed >= 5.42f)
                DrawReleaseDesktopChartReveal(elapsed);
            return;
        }
        if (ReleaseDesktopButton(ReleaseDesktopRect(927, 752, 330, 48),
                SettingsText("查看评论页面 [ENTER]", "VIEW THREAD [ENTER]"), true,
                new Color(.68f, .60f, .86f))) OpenReleaseDesktopThread();
        if (ReleaseDesktopButton(ReleaseDesktopRect(1275, 752, 280, 48),
                SettingsText("返回工作室 [ESC]", "BACK TO STUDIO [ESC]"), true))
            ContinueAfterReleaseResult(true);
    }

    private void OpenReleaseDesktopThread()
    {
        // Enter/tutorial actions during the reveal only finish the animation.
        // Reading comments always requires a separate action on the result.
        if (ReleaseDesktopIntroActive())
        {
            FinishReleaseDesktopIntro();
            return;
        }
        if (!releaseScoreAcknowledged) { SkipReleaseSequence(); AcknowledgeReleaseScore(); }
        if (!releaseResultAcknowledged) { SkipReleaseRankReveal(); AcknowledgeReleaseResult(); }
    }

    private bool ReleaseDesktopIntroActive()
    {
        return !releaseUploadPending && !firstReleaseKitEventActive &&
               releaseSequenceStartedAt != -100f && !releaseResultAcknowledged &&
               (!releaseScoreAcknowledged || ReleaseSequenceRawElapsed() < ReleaseResultHoldAt - .02f);
    }

    private void UpdateReleaseDesktopIntro()
    {
        if (!releaseUploadPending && !firstReleaseKitEventActive &&
            releaseSequenceStartedAt != -100f &&
            !releaseResultAcknowledged && !releaseScoreAcknowledged &&
            ReleaseSequenceRawElapsed() >= ReleaseScoreHoldAt)
            AcknowledgeReleaseScore();
    }

    private void FinishReleaseDesktopIntro()
    {
        if (!ReleaseDesktopIntroActive()) return;
        if (!releaseScoreAcknowledged)
        {
            SkipReleaseSequence();
            AcknowledgeReleaseScore();
        }
        SkipReleaseRankReveal();
    }

    private static Rect ReleaseDesktopIntroSkipRect() => ReleaseDesktopRect(1275, 752, 280, 48);

    private void DrawReleaseDesktopIntro()
    {
        // Animate the desktop's own cards, meters and rewards. Only the
        // original timing/audio is shared with the legacy presentation.
        DrawReleaseDesktopResultContent(ReleaseSequenceElapsed(), true);
        if (ReleaseDesktopButton(ReleaseDesktopIntroSkipRect(),
                SettingsText("跳过动画 [空格]", "SKIP ANIMATION [SPACE]"), true))
            FinishReleaseDesktopIntro();
    }

    private static float ReleaseDesktopRevealProgress(float elapsed, float start, float end)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, elapsed));
    }

    private void DrawReleaseDesktopChartReveal(float elapsed)
    {
        // The chart replaces the upper result cards inside the same window;
        // the cover, file information, score meters and rewards stay in place.
        ReleaseDesktopPanel(ReleaseDesktopRect(420, 177, 1135, 270),
            ReleaseDesktopPaper, new Color(.58f, .53f, .64f));
        ReleaseDesktopLabel(ReleaseDesktopRect(453, 190, 1060, 38),
            SettingsText("地下榜 TOP 50 / 榜单更新", "UNDERGROUND TOP 50 / CHART UPDATE"),
            releaseDesktopHeading);
        var progress = ReleaseDesktopRevealProgress(elapsed, 5.48f, 6.30f);
        var rank = Mathf.RoundToInt(Mathf.Lerp(releaseChartRankBefore > 0 ? releaseChartRankBefore : 50,
            releaseChartRankAfter, progress));
        var before = releaseChartRankBefore > 0 ? $"#{releaseChartRankBefore:00}" : SettingsText("未上榜", "UNRANKED");
        var after = releaseChartRankAfter > 0 ? $"#{rank:00}" : SettingsText("未上榜", "UNRANKED");
        var caption = new GUIStyle(releaseDesktopSmall) { alignment = TextAnchor.MiddleCenter };
        var number = new GUIStyle(releaseDesktopHeading) { fontSize = 44, alignment = TextAnchor.MiddleCenter };
        for (var i = 0; i < 2; i++)
        {
            var card = ReleaseDesktopRect(i == 0 ? 453 : 1060, 238, 450, 140);
            ReleaseDesktopPanel(card, new Color(.82f, .80f, .86f), new Color(.50f, .45f, .56f));
            ReleaseDesktopLabel(new Rect(card.x, card.y + 5, card.width, 25),
                i == 0 ? SettingsText("发布前", "PREVIOUS") : SettingsText("当前排名", "CURRENT RANK"), caption);
            ReleaseDesktopLabel(new Rect(card.x, card.y + 30, card.width, card.height - 35),
                i == 0 ? before : after, number, i == 0 ? ReleaseDesktopInk : ReleaseDesktopBlue);
        }
        ReleaseDesktopLabel(ReleaseDesktopRect(920, 275, 120, 80), "→", number, ReleaseDesktopBlue);
        var movement = releaseChartRankAfter <= 0
            ? SettingsText($"榜单指数 {undergroundChartScore:000} · 至少需要 040", $"CHART INDEX {undergroundChartScore:000} · NEED 040")
            : releaseChartRankBefore <= 0 ? SettingsText("首次上榜", "NEW ENTRY")
            : releaseChartRankAfter < releaseChartRankBefore
                ? SettingsText($"上升 {releaseChartRankBefore - releaseChartRankAfter} 名", $"UP {releaseChartRankBefore - releaseChartRankAfter}")
                : releaseChartRankAfter > releaseChartRankBefore
                    ? SettingsText($"下降 {releaseChartRankAfter - releaseChartRankBefore} 名", $"DOWN {releaseChartRankAfter - releaseChartRankBefore}")
                    : SettingsText("排名保持", "HOLD");
        ReleaseDesktopLabel(ReleaseDesktopRect(453, 391, 1060, 38),
            progress >= 1f ? movement : SettingsText("正在更新榜单…", "UPDATING CHART…"), caption, ReleaseDesktopBlue);
    }

    private static Rect ReleaseDesktopGradeValueRect() => ReleaseDesktopRect(462, 236, 245, 118);
    private static Rect ReleaseDesktopGradeNoteRect() => ReleaseDesktopRect(438, 370, 295, 62);

    private static string ReleaseScoreText(int score) => score < 0 ? "--" : score.ToString("000");

    private string ReleaseTaskRelevanceHint()
    {
        if (releaseTaskRelevanceScore < 0) return "";
        if (releaseTaskRelevanceScore < 60)
            return SettingsText(
                "已根据完成歌词整体评定 · 整段与任务主题的联系较弱，相关度限制综合等级",
                "COMPLETED LYRIC REVIEWED · THE VERSE HAS TOO LITTLE CONNECTION TO THE TASK THEME · RELEVANCE CAPS THE GRADE");
        return SettingsText(
            "已根据完成歌词整体评定 · 整段歌词回应了任务主题",
            "COMPLETED LYRIC REVIEWED · THE VERSE ANSWERS THE TASK THEME");
    }

    private static Rect ReleaseDesktopScoreLabelRect(Rect row)
    {
        return new Rect(row.x, row.y, row.width * .30f, row.height);
    }

    private static Rect ReleaseDesktopScoreMeterRect(Rect row)
    {
        const float meterHeight = 14f;
        return new Rect(row.x + row.width * .32f, row.center.y - meterHeight * .5f,
            row.width * .55f, meterHeight);
    }

    private static Rect ReleaseDesktopScoreValueRect(Rect row)
    {
        var meter = ReleaseDesktopScoreMeterRect(row);
        return new Rect(meter.xMax + 18f, row.y, row.width * .15f, row.height);
    }

    private void DrawReleaseDesktopScoreBar(Rect rect, string label, int score, Color accent)
    {
        // All three columns share a centerline; leave room for OVERALL SCORE
        // before starting the meter so the heading cannot overlap its fill.
        ReleaseDesktopLabel(ReleaseDesktopScoreLabelRect(rect), label,
            releaseDesktopHeading);
        var meter = ReleaseDesktopScoreMeterRect(rect);
        ReleaseDesktopFill(meter, new Color(.15f, .13f, .25f));
        ReleaseDesktopFill(new Rect(meter.x, meter.y, meter.width * Mathf.Clamp01(score / 100f), meter.height), accent);
        for (var x = meter.x + 9; x < meter.xMax; x += 10)
            ReleaseDesktopFill(new Rect(x, meter.y, 1, meter.height), ReleaseDesktopInk);
        ReleaseDesktopLabel(ReleaseDesktopScoreValueRect(rect),
            score < 0 ? "--" : $"{score:000} / 100", releaseDesktopHeading,
            score < 0 ? ReleaseDesktopInk : ReleaseDesktopReadableAccent(accent));
    }

    private static Color ReleaseDesktopReadableAccent(Color accent)
    {
        return Color.Lerp(accent, ReleaseDesktopInk, .55f);
    }

    private void DrawReleaseDesktopRewards(Rect rect, float progress = 1f)
    {
        var labels = (rect.width < 350f
            ? SettingsText("粉丝|声望|流量", "FANS|REP|TRAFFIC")
            : SettingsText("粉丝|街头声望|流量", "FANS|STREET REP|TRAFFIC")).Split('|');
        var values = new[] { releaseFanGain, releaseLabelGain, plays };
        for (var i = 0; i < 3; i++)
        {
            var cell = new Rect(rect.x + rect.width / 3f * i, rect.y, rect.width / 3f - 8, rect.height);
            ReleaseDesktopPanel(cell, ReleaseDesktopPaper, new Color(.50f, .45f, .56f));
            var align = releaseDesktopSmall.alignment;
            releaseDesktopSmall.alignment = TextAnchor.MiddleCenter;
            ReleaseDesktopLabel(new Rect(cell.x, cell.y + 4, cell.width, Mathf.Min(29, cell.height * .38f)),
                labels[i], releaseDesktopSmall);
            var value = new GUIStyle(releaseDesktopHeading) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            ReleaseDesktopLabel(new Rect(cell.x, cell.y + cell.height * .38f, cell.width,
                    cell.height * .58f), $"+{Mathf.RoundToInt(values[i] * progress):N0}", value,
                i == 1 ? new Color(.72f, .25f, .02f) : new Color(.32f, .62f, .04f));
            releaseDesktopSmall.alignment = align;
        }
    }

    private void DrawReleaseDesktopCover(Rect rect)
    {
        if (DrawMusicFileAlbumCover(rect, SelectedReleaseMusicFile())) return;
        ReleaseDesktopPanel(rect, new Color(.055f, .025f, .25f), new Color(.35f, .23f, .55f));
        ReleaseDesktopFill(new Rect(rect.x + rect.width * .18f, rect.y + rect.height * .18f,
            rect.width * .64f, rect.height * .48f), new Color(.93f, .31f, .58f));
        ReleaseDesktopFill(new Rect(rect.x, rect.y + rect.height * .62f, rect.width, rect.height * .38f),
            new Color(.02f, .015f, .08f));
        for (var i = 0; i < 12; i++)
        {
            var width = rect.width / 15f;
            var height = rect.height * (.18f + (i * 37 % 51) / 100f);
            ReleaseDesktopFill(new Rect(rect.x + i * rect.width / 12f,
                rect.yMax - height, width, height), new Color(.025f, .02f, .10f));
        }
        ReleaseDesktopFill(new Rect(rect.center.x - rect.width * .16f, rect.y + rect.height * .46f,
            rect.width * .32f, rect.height * .54f), new Color(.005f, .008f, .012f));
        ReleaseDesktopFill(new Rect(rect.center.x - rect.width * .09f, rect.y + rect.height * .39f,
            rect.width * .18f, rect.width * .18f), new Color(.005f, .008f, .012f));
        ReleaseDesktopFill(new Rect(rect.center.x - rect.width * .12f, rect.y + rect.height * .66f,
            rect.width * .24f, 4f), acid);
    }

    private void DrawReleaseDesktopThread()
    {
        DrawReleaseDesktopCover(ReleaseDesktopRect(48, 148, 330, 260));
        ReleaseDesktopPanel(ReleaseDesktopRect(45, 426, 338, 260), ReleaseDesktopPaper,
            new Color(.49f, .43f, .56f));
        ReleaseDesktopLabel(ReleaseDesktopRect(62, 435, 305, 31),
            SettingsText("发布成绩 / RESULT", "RELEASE RESULT"), releaseDesktopHeading);
        var gradeStyle = new GUIStyle(releaseDesktopHeading)
            { fontSize = 42, alignment = TextAnchor.MiddleCenter };
        ReleaseDesktopLabel(ReleaseDesktopRect(65, 476, 105, 104), ReleaseGrade(), gradeStyle,
            ReleaseOverallGradeAvailable ? new Color(.35f, .64f, .04f) : ReleaseDesktopInk);
        if (!ReleaseOverallGradeAvailable)
            ReleaseDesktopLabel(ReleaseDesktopRect(62, 577, 112, 24),
                SettingsText("暂无法评级", "NOT RATED"),
                new GUIStyle(releaseDesktopSmall) { alignment = TextAnchor.MiddleCenter });
        DrawReleaseDesktopCompactScore(ReleaseDesktopRect(177, 483, 189, 45), "BEAT", ReleaseBeatScore(), acid);
        DrawReleaseDesktopCompactScore(ReleaseDesktopRect(177, 535, 189, 45),
            SettingsText("实验性", "EXPERIMENTAL"), ReleaseExperimentalScore(), beatLavender);
        DrawReleaseDesktopCompactScore(ReleaseDesktopRect(177, 587, 189, 45),
            SettingsText("综合", "OVERALL"), ReleaseOverallScore, beatRose);
        DrawReleaseDesktopRewards(ReleaseDesktopRect(60, 639, 310, 43));
        var master = SelectedReleaseMusicFile();
        var publicGenre = string.IsNullOrWhiteSpace(ReactionFakeGenre(master))
            ? "Boom Bap" : ReactionFakeGenre(master);
        ReleaseDesktopLabel(ReleaseDesktopRect(51, 700, 335, 105),
            SettingsText($"歌曲名：　{ReactionDisplayTitle(master)}\n发布者：　Rapordie\n假流派：　{publicGenre}\n发布到：　UNDERGO 论坛",
                $"SONG:  {ReactionDisplayTitle(master)}\nARTIST: RAPORDIE\nGENRE: {publicGenre}\nNODE: UNDERGO BBS"),
            releaseDesktopSmall);

        var online = Mathf.Clamp(18 + releaseCommentTarget * 4 + (undergroundChartRank > 0 ? 12 : 0), 18, 199);
        ReleaseDesktopLabel(ReleaseDesktopRect(444, 126, 1080, 35),
            SettingsText($"置顶　　　　　　　　　　　　在线 {online}　　　　回复 {releaseVisibleCommentCount}/{releaseCommentTarget}　　　　帖子 #{briefIndex + 1:0001}",
                $"PINNED　　　　　　　　　　 ONLINE {online}　　 REPLIES {releaseVisibleCommentCount}/{releaseCommentTarget}　　 THREAD #{briefIndex + 1:0001}"),
            releaseDesktopSmall);
        DrawReleaseBossAvatar(ReleaseDesktopRect(425, 169, 58, 68));
        ReleaseDesktopLabel(ReleaseDesktopRect(496, 163, 210, 30),
            SettingsText("厂牌老板", "LABEL BOSS"), releaseDesktopHeading);
        var bossReview = ReleaseBossReview();
        var bossReviewStyle = new GUIStyle(releaseDesktopSmall)
        {
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        var bossReviewWidth = ReleaseDesktopRect(0, 0, 620, 1).width;
        var releaseDesktopScaleY = ReleaseDesktopRect(0, 0, 1, 1).height;
        var bossReviewHeight = Mathf.Clamp(
            Mathf.Ceil(bossReviewStyle.CalcHeight(new GUIContent(bossReview), bossReviewWidth) /
                       Mathf.Max(.001f, releaseDesktopScaleY)) + 4f,
            70f, 170f);
        ReleaseDesktopLabel(ReleaseDesktopRect(687, 163, 620, bossReviewHeight), bossReview,
            bossReviewStyle);

        // Long localized producer notes need more than the original fixed
        // 70-pixel slot. Move the thread down with the measured note so its
        // final line cannot collide with the first audience comment.
        const float commentBottom = 754f;
        var commentTop = Mathf.Max(254f, 163f + bossReviewHeight + 16f);
        var commentAreaHeight = commentBottom - commentTop;
        var visible = Mathf.Min(releaseVisibleCommentCount, liveComments.Count);
        var panel = ReleaseDesktopRect(405, commentTop, 890, commentAreaHeight);
        var style = new GUIStyle(releaseDesktopSmall)
        {
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.UpperLeft
        };
        var maxFirst = ReleaseDesktopFirstVisibleForLatest(
            liveComments, liveCommentReplies, visible, style, commentAreaHeight);
        if (releaseDesktopCommentAutoScrollPending)
        {
            releaseCommentFirstVisible = maxFirst;
            releaseDesktopCommentAutoScrollPending = false;
        }
        if (panel.Contains(Event.current.mousePosition) && Event.current.type == EventType.ScrollWheel)
        {
            releaseCommentFirstVisible = Mathf.Clamp(releaseCommentFirstVisible +
                (Event.current.delta.y > 0 ? 1 : -1), 0, maxFirst);
            Event.current.Use();
        }
        if (visible > 0)
        {
            var pageSize = Mathf.Max(1f, visible - maxFirst);
            var scrollValue = GUI.VerticalScrollbar(
                ReleaseDesktopRect(1280, commentTop, 15, commentAreaHeight),
                releaseCommentFirstVisible, pageSize, 0f, visible);
            releaseCommentFirstVisible = Mathf.Clamp(
                Mathf.RoundToInt(scrollValue), 0, maxFirst);
        }
        var first = Mathf.Clamp(releaseCommentFirstVisible, 0, maxFirst);
        var y = commentTop + 4f;
        for (var index = first; index < visible; index++)
        {
            var author = index < liveCommentAuthors.Count ? liveCommentAuthors[index] : "@offline_user";
            var persona = index < liveCommentPersonas.Count ? liveCommentPersonas[index] : CommentPersona.Casual;
            var comment = liveComments[index];
            var rowHeight = Mathf.Min(500f,
                ReleaseDesktopCommentRowHeight(comment, style));
            if (y - 4f + rowHeight > commentBottom) break;
            DrawReleaseCommentAvatar(ReleaseDesktopRect(420, y, 48, 48), author,
                CommentPersonaAccent(persona));
            ReleaseDesktopLabel(ReleaseDesktopRect(480, y - 5, 195, 28),
                ReleaseCommentAuthorDisplayName(author, UsesEnglishContent()),
                releaseDesktopSmall,
                ReleaseDesktopReadableAccent(CommentPersonaAccent(persona)));
            var rowRect = ReleaseDesktopRect(626, y - 4, 650, rowHeight);
            ReleaseDesktopFill(new Rect(rowRect.x, rowRect.yMax, rowRect.width, 1), new Color(.55f, .50f, .61f));
            ReleaseDesktopLabel(rowRect, comment, style);
            y += rowHeight + 11f;
        }
        ReleaseDesktopPanel(ReleaseDesktopRect(1320, 254, 230, 380), ReleaseDesktopPaper,
            new Color(.50f, .45f, .56f));
        ReleaseDesktopLabel(ReleaseDesktopRect(1337, 265, 195, 35),
            SettingsText("论坛信息 / INFO", "FORUM INFO"), releaseDesktopHeading);
        ReleaseDesktopLabel(ReleaseDesktopRect(1337, 316, 195, 170),
            SettingsText($"版块：UNDERGO 论坛\n主题：发布讨论区\n浏览：{plays:N0}\n参与：{online}",
                $"BOARD: UNDERGO BBS\nTOPIC: RELEASE THREAD\nVIEWS: {plays:N0}\nONLINE: {online}"),
            new GUIStyle(releaseDesktopSmall) { wordWrap = true });
        ReleaseDesktopPanel(ReleaseDesktopRect(1337, 501, 195, 82),
            new Color(.84f, .82f, .88f), new Color(.50f, .45f, .56f));
        ReleaseDesktopLabel(ReleaseDesktopRect(1348, 506, 174, 72),
            SettingsText("把你的作品发布到 UNDERGO，听听真实的声音。",
                "POST TO UNDERGO AND HEAR THE REAL RESPONSE."),
            new GUIStyle(releaseDesktopTiny) { wordWrap = true });
        var ready = ReleaseSequenceComplete();
        if (ReleaseDesktopButton(ReleaseDesktopRect(1328, 652, 214, 56),
                ready ? SettingsText("返回工作室", "BACK TO STUDIO") :
                    SettingsText("评论加载中…", "LOADING COMMENTS…"), ready,
                new Color(.68f, .60f, .86f))) ContinueAfterReleaseResult(true);
        if (tutorialRunActive) tutorialReleaseFinishRect = TutorialContentRect(
            ReleaseDesktopContentRect(ReleaseDesktopRect(1328, 652, 214, 56)));
    }

    private static float ReleaseDesktopCommentRowHeight(string text,
        GUIStyle style)
    {
        var width = ReleaseDesktopRect(0f, 0f, 650f, 1f).width;
        var scaleY = ReleaseDesktopRect(0f, 0f, 1f, 1f).height;
        var measured = style.CalcHeight(new GUIContent(text ?? ""), width);
        return Mathf.Max(68f,
            Mathf.Ceil(measured / Mathf.Max(.001f, scaleY)) + 8f);
    }

    private static int ReleaseDesktopFirstVisibleForLatest(
        IList<string> comments, IList<string> replies, int visibleCount,
        GUIStyle style, float availableHeight)
    {
        var visible = Mathf.Clamp(visibleCount, 0,
            comments == null ? 0 : comments.Count);
        if (visible == 0) return 0;

        const float rowGap = 11f;
        var usedHeight = 0f;
        var first = visible - 1;
        for (var index = visible - 1; index >= 0; index--)
        {
            var comment = comments[index] ?? "";
            var rowHeight = Mathf.Min(availableHeight,
                ReleaseDesktopCommentRowHeight(comment, style));
            var candidateHeight = rowHeight +
                (usedHeight > 0f ? rowGap + usedHeight : 0f);
            if (candidateHeight > availableHeight + .01f) break;
            usedHeight = candidateHeight;
            first = index;
        }
        return first;
    }

    private void DrawReleaseDesktopCompactScore(Rect rect, string label, int score, Color accent)
    {
        ReleaseDesktopLabel(new Rect(rect.x, rect.y, rect.width, rect.height * .42f),
            label, releaseDesktopSmall);
        var meter = new Rect(rect.x, rect.y + rect.height * .50f,
            rect.width - 52f, Mathf.Max(7f, rect.height * .22f));
        ReleaseDesktopFill(meter, new Color(.15f, .13f, .25f));
        ReleaseDesktopFill(new Rect(meter.x, meter.y,
            meter.width * Mathf.Clamp01(score / 100f), meter.height), accent);
        for (var x = meter.x + 7; x < meter.xMax; x += 8)
            ReleaseDesktopFill(new Rect(x, meter.y, 1, meter.height), ReleaseDesktopInk);
        ReleaseDesktopLabel(new Rect(meter.xMax + 4, meter.y - 7, 48, meter.height + 14),
            ReleaseScoreText(score), releaseDesktopSmall, ReleaseDesktopReadableAccent(accent));
    }
}
