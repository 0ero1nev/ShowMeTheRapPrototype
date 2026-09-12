using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private MixingAlchemyMode mixingAlchemyMode = MixingAlchemyMode.NormalMix;
    private readonly StitchModeController stitchMode = new StitchModeController();
    private readonly Rect[,] stitchCellScreenRects =
        new Rect[StitchModeController.TrackCount, StitchModeController.ColumnCount];
    private int stitchSelectedClipIndex = -1;
    private int stitchDraggingClipIndex = -1;
    private Vector2 stitchClipDragStartScreen;
    private bool stitchClearConfirmOpen;
    private bool stitchExitConfirmOpen;
    private AudioClip stitchPreviewClip;
    private string stitchMessage = "";
    private string stitchToast = "";
    private float stitchToastUntil;

    private bool StitchModeActive => mixingAlchemyMode == MixingAlchemyMode.Stitch;
    private bool StitchConfirmationOpen => stitchClearConfirmOpen ||
                                           stitchExitConfirmOpen;

    private static Rect StitchCellRect(int track, int column)
    {
        const float startX = 1112f;
        const float startY = 258f;
        const float cellWidth = 52f;
        const float rowHeight = 74f;
        return MixDesktopRect(startX + column * cellWidth,
            startY + track * rowHeight, cellWidth, 60f);
    }

    private void EnterStitchMode()
    {
        StopAlchemySourcePreview();
        StopStitchPreview();
        CancelMixDesktopDrag();
        stitchMode.Reset();
        stitchSelectedClipIndex = -1;
        stitchDraggingClipIndex = -1;
        stitchClearConfirmOpen = false;
        stitchExitConfirmOpen = false;
        stitchMessage = "";
        mixingAlchemyMode = MixingAlchemyMode.Stitch;
        PlayAlchemyClick(.98f);
    }

    private void RequestLeaveStitchMode()
    {
        StopStitchPreview();
        CancelMixDesktopDrag();
        if (stitchMode.HasContent)
        {
            stitchExitConfirmOpen = true;
            return;
        }
        LeaveStitchMode(true);
    }

    private void LeaveStitchMode(bool discard)
    {
        StopStitchPreview();
        StopAlchemySourcePreview();
        CancelMixDesktopDrag();
        if (discard) stitchMode.Reset();
        stitchSelectedClipIndex = -1;
        stitchDraggingClipIndex = -1;
        stitchClearConfirmOpen = false;
        stitchExitConfirmOpen = false;
        stitchMessage = "";
        mixingAlchemyMode = MixingAlchemyMode.NormalMix;
    }

    private void UpdateStitchGridDropTargets()
    {
        for (var track = 0; track < StitchModeController.TrackCount; track++)
        for (var column = 0; column < StitchModeController.ColumnCount; column++)
            stitchCellScreenRects[track, column] =
                GuiRectToScreenRect(StitchCellRect(track, column));
    }

    private bool TryFindStitchCell(Vector2 screenPoint, out int track,
        out int column)
    {
        for (track = 0; track < StitchModeController.TrackCount; track++)
        for (column = 0; column < StitchModeController.ColumnCount; column++)
            if (stitchCellScreenRects[track, column].Contains(screenPoint))
                return true;
        track = column = -1;
        return false;
    }

    private void DropProjectFileIntoStitchBoard(MusicFileData file)
    {
        if (file == null) return;
        if (mixDesktopTrashDropScreenRect.Contains(mixAlchemyDragPointerScreen))
        {
            TryDropMixDesktopFileInTrash(file.id);
            return;
        }
        if (!TryFindStitchCell(mixAlchemyDragPointerScreen, out var track,
                out var column))
        {
            stitchMessage = SettingsText("请把素材拖到右侧格子里。",
                "DROP THE FILE ONTO A GRID CELL.");
            return;
        }
        EnsureMusicFileClip(file);
        StopStitchPreview();
        if (!stitchMode.TryAdd(file, track, column, out var error))
        {
            stitchMessage = StitchErrorText(error);
            return;
        }
        stitchSelectedClipIndex = stitchMode.Project.clips.Count - 1;
        stitchMessage = SettingsText(
            $"已放入 TRACK {track + 1} · 第 {column + 1:00} 格",
            $"PLACED ON TRACK {track + 1} · COLUMN {column + 1:00}");
        PlayMixDesktopDropSfx(false);
    }

    private string StitchErrorText(string error)
    {
        switch (error)
        {
            case "BPM_MISMATCH":
                return SettingsText("BPM 差太多，不能放进这个拼接。",
                    "BPM IS TOO FAR FROM THIS STITCH.");
            case "TRACK_OVERLAP":
                return SettingsText("这里已经有素材了。",
                    "THIS TRACK SPACE IS ALREADY OCCUPIED.");
            case "OUT_OF_BOUNDS":
                return SettingsText("素材太长，放在这里会超出第 8 格。",
                    "THE CLIP WOULD EXTEND PAST COLUMN 08.");
            default:
                return SettingsText("这个音频文件暂时无法读取。",
                    "THIS AUDIO FILE COULD NOT BE READ.");
        }
    }

    private void StopStitchPreview()
    {
        if (vocalSource != null && vocalSource.clip == stitchPreviewClip)
        {
            vocalSource.Stop();
            vocalSource.loop = false;
            vocalSource.clip = null;
        }
        if (stitchPreviewClip == null) return;
        Destroy(stitchPreviewClip);
        stitchPreviewClip = null;
    }

    private MusicFileData ResolveStitchSource(string id)
    {
        var file = FindMusicFile(id);
        if (file != null) EnsureMusicFileClip(file);
        return file;
    }

    private void ToggleStitchPreview()
    {
        if (!stitchMode.HasContent)
        {
            stitchMessage = SettingsText("先拖入至少一个素材。",
                "DROP AT LEAST ONE FILE ONTO THE BOARD.");
            return;
        }
        if (stitchPreviewClip != null && vocalSource != null &&
            vocalSource.clip == stitchPreviewClip && vocalSource.isPlaying)
        {
            StopStitchPreview();
            return;
        }
        StopAlchemySourcePreview();
        StopStitchPreview();
        stitchPreviewClip = StitchRenderService.Render(stitchMode.Project,
            ResolveStitchSource);
        if (stitchPreviewClip == null)
        {
            stitchMessage = SettingsText("拼接试听构建失败。",
                "STITCH PREVIEW COULD NOT BE BUILT.");
            return;
        }
        beatSource.Stop();
        vocalSource.Stop();
        vocalSource.clip = stitchPreviewClip;
        vocalSource.loop = false;
        vocalSource.pitch = 1f;
        vocalSource.volume = .9f;
        vocalSource.time = 0f;
        vocalSource.Play();
        stitchMessage = "";
    }

    private int ActiveStitchColumn()
    {
        if (stitchPreviewClip == null || vocalSource == null ||
            vocalSource.clip != stitchPreviewClip || !vocalSource.isPlaying)
            return -1;
        var seconds = StitchModeController.SecondsPerColumn(
            stitchMode.Project.bpm);
        return Mathf.Clamp(Mathf.FloorToInt(vocalSource.time / seconds),
            0, StitchModeController.ColumnCount - 1);
    }

    private void SaveStitchAsBeat()
    {
        if (!stitchMode.HasContent)
        {
            stitchMessage = SettingsText("先拖入至少一个素材。",
                "DROP AT LEAST ONE FILE ONTO THE BOARD.");
            return;
        }
        StopAlchemySourcePreview();
        StopStitchPreview();
        var number = 1;
        string displayName;
        do displayName = $"STITCH_{number++:00}.wav";
        while (firstChapterMusicLibrary.Exists(file => file != null &&
            string.Equals(file.displayName, displayName,
                StringComparison.OrdinalIgnoreCase)));
        var clip = StitchRenderService.Render(stitchMode.Project,
            ResolveStitchSource, Path.GetFileNameWithoutExtension(displayName));
        if (clip == null)
        {
            stitchMessage = SettingsText("拼接渲染失败，请检查素材。",
                "STITCH RENDER FAILED. CHECK THE SOURCE FILES.");
            return;
        }
        var sources = stitchMode.Project.clips
            .Select(item => FindMusicFile(item.sourceFileId))
            .Where(file => file != null).ToList();
        var generated = new MusicFileData
        {
            id = NewMusicFileId("stitch"),
            displayName = displayName,
            type = MusicFileType.Beat,
            bpm = stitchMode.Project.bpm > 0f ? stitchMode.Project.bpm :
                StitchModeController.DefaultBpm,
            energy = sources.Count == 0 ? 50f : sources.Average(f => f.energy),
            chaos = sources.Count == 0 ? 20f : sources.Average(f => f.chaos),
            darkness = sources.Count == 0 ? 40f : sources.Average(f => f.darkness),
            cuteness = sources.Count == 0 ? 20f : sources.Average(f => f.cuteness),
            aggression = sources.Count == 0 ? 40f : sources.Average(f => f.aggression),
            weirdness = sources.Count == 0 ? 20f : sources.Average(f => f.weirdness),
            generation = sources.Count == 0 ? 1 :
                sources.Max(f => f.generation) + 1,
            tags = new List<string> { "beat", "stitch", "player-made" },
            stitchProject = stitchMode.Project.Clone(),
            clip = clip
        };
        MixGeneticsSystem.EnsureSeedGenes(generated);
        firstChapterMusicLibrary.Add(generated);
        WriteMusicFileClip(generated);
        SaveFirstChapterMusicLibrary();
        RequireMusicLibraryCapacity(MusicFileType.Beat);
        stitchToast = SettingsText(
            $"拼接完成 · {displayName} · 已保存到「伴奏」",
            $"STITCH COMPLETE · {displayName} · SAVED TO BEATS");
        stitchToastUntil = Time.unscaledTime + 4.5f;
        status = stitchToast;
        stitchMode.Reset();
        mixingAlchemyMode = MixingAlchemyMode.NormalMix;
        stitchSelectedClipIndex = -1;
        mixDesktopFilter = 0;
        mixDesktopPage = 0;
        PlayAlchemyClick(1.12f);
    }

    private void DrawStitchBoard(bool canEdit)
    {
        MixDesktopLabel(MixDesktopRect(995, 181, 280, 31),
            SettingsText("拼接板", "STITCH BOARD"), mixDesktopTextStyle);
        MixDesktopLabel(MixDesktopRect(1284, 183, 248, 26),
            stitchMode.Project.bpm > 0f
                ? $"{stitchMode.Project.bpm:0} BPM · 1 BAR / CELL"
                : "1 BAR / CELL", mixDesktopSmallStyle);
        var activeColumn = ActiveStitchColumn();
        for (var column = 0; column < StitchModeController.ColumnCount; column++)
        {
            var cell = StitchCellRect(0, column);
            var label = new Rect(cell.x, cell.y - MixDesktopRect(0, 0, 0, 30).height,
                cell.width, MixDesktopRect(0, 0, 0, 25).height);
            var oldAlignment = mixDesktopSmallStyle.alignment;
            mixDesktopSmallStyle.alignment = TextAnchor.MiddleCenter;
            MixDesktopLabel(label, $"{column + 1:00}", mixDesktopSmallStyle);
            mixDesktopSmallStyle.alignment = oldAlignment;
        }
        for (var track = 0; track < StitchModeController.TrackCount; track++)
        {
            var firstCell = StitchCellRect(track, 0);
            MixDesktopLabel(new Rect(MixDesktopRect(993, 0, 108, 0).x,
                firstCell.y, MixDesktopRect(0, 0, 108, 0).width,
                firstCell.height), $"TRACK {track + 1}", mixDesktopSmallStyle);
            for (var column = 0; column < StitchModeController.ColumnCount; column++)
            {
                var cell = StitchCellRect(track, column);
                MixDesktopPanel(cell, column == activeColumn
                    ? new Color(.91f, .80f, .92f)
                    : new Color(.86f, .83f, .89f), MixDesktopEdge);
            }
        }

        for (var index = 0; index < stitchMode.Project.clips.Count; index++)
        {
            var placement = stitchMode.Project.clips[index];
            var file = FindMusicFile(placement.sourceFileId);
            if (file == null) continue;
            var first = StitchCellRect(placement.trackIndex,
                placement.startColumn);
            var last = StitchCellRect(placement.trackIndex,
                Mathf.Min(StitchModeController.ColumnCount - 1,
                    placement.startColumn + placement.lengthInColumns - 1));
            var block = Rect.MinMaxRect(first.x + 2f, first.y + 3f,
                last.xMax - 2f, last.yMax - 3f);
            MixDesktopPanel(block, Color.Lerp(MusicFileAccent(file.type),
                Color.white, .58f), index == stitchSelectedClipIndex
                    ? acid : MusicFileAccent(file.type));
            var oldAlignment = mixDesktopSmallStyle.alignment;
            mixDesktopSmallStyle.alignment = TextAnchor.MiddleCenter;
            var name = Path.GetFileNameWithoutExtension(file.displayName);
            MixDesktopLabel(new Rect(block.x + 5f, block.y + 4f,
                    block.width - 10f, block.height - 8f),
                MixDesktopShortName(name, block.width - 10f,
                    mixDesktopSmallStyle), mixDesktopSmallStyle,
                file.displayName);
            mixDesktopSmallStyle.alignment = oldAlignment;
            if (HandleStitchBlockInput(block, index, canEdit)) return;
        }
    }

    private bool HandleStitchBlockInput(Rect block, int index, bool canEdit)
    {
        var id = GUIUtility.GetControlID(0x57A700 + index,
            FocusType.Passive, block);
        var current = Event.current;
        switch (current.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (!canEdit || current.button != 0 ||
                    !block.Contains(current.mousePosition)) return false;
                GUIUtility.hotControl = id;
                stitchDraggingClipIndex = index;
                stitchClipDragStartScreen = CurrentAlchemyPointerScreen();
                mixAlchemyDragPointerScreen = stitchClipDragStartScreen;
                mixAlchemyDragFileId =
                    stitchMode.Project.clips[index].sourceFileId;
                mixAlchemyDragging = false;
                current.Use();
                return false;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl != id ||
                    stitchDraggingClipIndex != index) return false;
                mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
                if (!mixAlchemyDragging && Vector2.Distance(
                        stitchClipDragStartScreen,
                        mixAlchemyDragPointerScreen) >= 7f)
                {
                    mixAlchemyDragging = true;
                    PlayAlchemyClick(.96f);
                }
                current.Use();
                return false;
            case EventType.MouseUp:
                if (GUIUtility.hotControl != id || current.button != 0)
                    return false;
                mixAlchemyDragPointerScreen = CurrentAlchemyPointerScreen();
                if (mixAlchemyDragging)
                {
                    StopStitchPreview();
                    if (TryFindStitchCell(mixAlchemyDragPointerScreen,
                            out var track, out var column))
                    {
                        if (!stitchMode.TryMove(index, track, column,
                                out var error))
                            stitchMessage = StitchErrorText(error);
                        else
                        {
                            stitchSelectedClipIndex = index;
                            stitchMessage = "";
                            PlayMixDesktopDropSfx(false);
                        }
                    }
                    else
                    {
                        stitchMode.RemoveAt(index);
                        stitchSelectedClipIndex = -1;
                        stitchMessage = SettingsText("已从拼接板移除素材。",
                            "CLIP REMOVED FROM THE BOARD.");
                    }
                }
                else stitchSelectedClipIndex = index;
                GUIUtility.hotControl = 0;
                stitchDraggingClipIndex = -1;
                mixAlchemyDragFileId = "";
                mixAlchemyDragging = false;
                current.Use();
                return true;
        }
        return false;
    }

    private void DrawStitchModeHelp()
    {
        MixDesktopLabel(MixDesktopRect(260, 602, 650, 29),
            SettingsText("声音积木板", "SOUND BLOCK BOARD"),
            mixDesktopHeadingStyle);
        MixDesktopLabel(MixDesktopRect(260, 643, 650, 24),
            SettingsText("往右 = 晚一点响    放下面 = 一起响",
                "MOVE RIGHT = LATER    ANOTHER TRACK = TOGETHER"),
            mixDesktopTextStyle);
        MixDesktopLabel(MixDesktopRect(260, 681, 650, 23),
            SettingsText("拖出网格即可移除 · 同一轨道不能重叠",
                "DRAG OUT TO REMOVE · NO OVERLAP ON ONE TRACK"),
            mixDesktopSmallStyle);
        if (!string.IsNullOrEmpty(stitchMessage))
            MixDesktopLabel(MixDesktopRect(260, 723, 650, 28),
                stitchMessage, mixDesktopSmallStyle);
    }

    private void DrawStitchPreviewPanel(bool canEdit)
    {
        var old = mixDesktopWhiteStyle.normal.textColor;
        mixDesktopWhiteStyle.normal.textColor = acid;
        MixDesktopLabel(MixDesktopRect(995, 598, 540, 27),
            SettingsText("拼接试听", "STITCH PREVIEW"), mixDesktopWhiteStyle);
        mixDesktopWhiteStyle.normal.textColor = old;
        var previewing = stitchPreviewClip != null && vocalSource != null &&
                         vocalSource.clip == stitchPreviewClip &&
                         vocalSource.isPlaying;
        if (MixDesktopButton(MixDesktopRect(995, 642, 254, 42),
                previewing ? SettingsText("■ 停止", "■ STOP") :
                    SettingsText("▶ 试听", "▶ PREVIEW"),
                canEdit && stitchMode.HasContent, acid))
            ToggleStitchPreview();
        if (MixDesktopButton(MixDesktopRect(1270, 642, 265, 42),
                SettingsText("保存为 Beat", "SAVE AS BEAT"),
                canEdit && stitchMode.HasContent,
                new Color(.91f, .72f, .89f))) SaveStitchAsBeat();
        if (MixDesktopButton(MixDesktopRect(995, 703, 163, 36),
                SettingsText("清空", "CLEAR"),
                canEdit && stitchMode.HasContent, MixDesktopSilver))
        {
            StopStitchPreview();
            stitchClearConfirmOpen = true;
        }
        if (MixDesktopButton(MixDesktopRect(1173, 703, 163, 36),
                SettingsText("移除所选", "REMOVE"), canEdit &&
                    stitchSelectedClipIndex >= 0 &&
                    stitchSelectedClipIndex < stitchMode.Project.clips.Count,
                MixDesktopSilver))
        {
            StopStitchPreview();
            stitchMode.RemoveAt(stitchSelectedClipIndex);
            stitchSelectedClipIndex = -1;
            stitchMessage = SettingsText("已从拼接板移除素材。",
                "CLIP REMOVED FROM THE BOARD.");
        }
        if (MixDesktopButton(MixDesktopRect(1350, 703, 185, 36),
                SettingsText("返回混音", "BACK TO MIX"), canEdit,
                MixDesktopSilver)) RequestLeaveStitchMode();
    }

    private void DrawStitchConfirmation()
    {
        if (!StitchConfirmationOpen) return;
        var current = Event.current;
        MixDesktopFill(MixDesktopRect(0, 0, 1600, 900),
            new Color(.05f, .015f, .08f, .72f));
        MixDesktopPanel(MixDesktopRect(500, 310, 600, 260),
            MixDesktopSilver, Color.white);
        MixDesktopFill(MixDesktopRect(506, 316, 588, 40), MixDesktopEdge);
        MixDesktopLabel(MixDesktopRect(530, 318, 540, 36),
            stitchClearConfirmOpen ? SettingsText("清空当前拼接？",
                "CLEAR THIS STITCH?") : SettingsText("放弃当前拼接？",
                "DISCARD THIS STITCH?"), mixDesktopWhiteStyle);
        MixDesktopLabel(MixDesktopRect(530, 389, 540, 40),
            stitchClearConfirmOpen ? SettingsText("所有声音块都会被移除。",
                "ALL SOUND BLOCKS WILL BE REMOVED.") :
                SettingsText("未保存的拼接内容会丢失。",
                    "UNSAVED STITCH CONTENT WILL BE LOST."),
            mixDesktopTextStyle);
        if (MixDesktopButton(MixDesktopRect(625, 487, 185, 43),
                SettingsText("继续编辑", "KEEP EDITING"), true,
                MixDesktopPaper))
        {
            stitchClearConfirmOpen = false;
            stitchExitConfirmOpen = false;
        }
        if (MixDesktopButton(MixDesktopRect(831, 487, 220, 43),
                stitchClearConfirmOpen ? SettingsText("确认清空", "CLEAR") :
                    SettingsText("放弃", "DISCARD"), true,
                new Color(.96f, .60f, .78f)))
        {
            if (stitchClearConfirmOpen)
            {
                stitchMode.Reset();
                stitchSelectedClipIndex = -1;
                stitchClearConfirmOpen = false;
                stitchMessage = "";
            }
            else LeaveStitchMode(true);
        }
        if (current.isMouse || current.isKey ||
            current.type == EventType.ScrollWheel) current.Use();
    }

    private bool TryRebuildStitchClip(MusicFileData file)
    {
        if (file?.stitchProject == null || file.clip != null ||
            file.stitchProject.clips == null) return file?.clip != null;
        foreach (var placement in file.stitchProject.clips)
        {
            var source = FindMusicFile(placement?.sourceFileId);
            if (source == null) return false;
            EnsureMusicFileClip(source);
            if (source.clip == null) return false;
        }
        file.clip = StitchRenderService.Render(file.stitchProject,
            FindMusicFile, Path.GetFileNameWithoutExtension(file.displayName));
        if (file.clip == null) return false;
        WriteMusicFileClip(file);
        return true;
    }

    private void DrawStitchToast()
    {
        if (string.IsNullOrEmpty(stitchToast) ||
            Time.unscaledTime >= stitchToastUntil) return;
        MixDesktopPanel(MixDesktopRect(455, 132, 895, 58),
            new Color(.94f, .82f, .94f), acid);
        MixDesktopLabel(MixDesktopRect(476, 141, 850, 39),
            stitchToast, mixDesktopTextStyle);
    }
}
