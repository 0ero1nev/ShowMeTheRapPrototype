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
    private int stitchCopyClipIndex = -1;
    private int stitchClipDragColumnOffset;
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

    private bool CanUseStitchMode()
    {
        // Beat stitching is introduced with the internet chapter. Keep the
        // feature unavailable throughout chapter one, even if an old editor
        // session or direct method call tries to enter it early.
        return internetDistrictStoryUnlocked;
    }

    private static Rect StitchCellRect(int track, int column)
    {
        const float startX = 1112f;
        const float startY = 246f;
        const float cellWidth = 26f;
        const float rowHeight = 58f;
        return MixDesktopRect(startX + column * cellWidth,
            startY + track * rowHeight, cellWidth, 48f);
    }

    private void EnterStitchMode()
    {
        if (!CanUseStitchMode()) return;
        StopAlchemySourcePreview();
        StopStitchPreview();
        CancelMixDesktopDrag();
        stitchMode.Reset();
        stitchSelectedClipIndex = -1;
        stitchDraggingClipIndex = -1;
        stitchCopyClipIndex = -1;
        stitchClipDragColumnOffset = 0;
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
        stitchCopyClipIndex = -1;
        stitchClipDragColumnOffset = 0;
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
            case "TRACK_OVERLAP":
                return SettingsText("这里已经有素材了。",
                    "THIS TRACK SPACE IS ALREADY OCCUPIED.");
            case "OUT_OF_BOUNDS":
                return SettingsText("后面空间不够，素材会超出第 16 格。",
                    "NOT ENOUGH SPACE AFTER THIS CELL; THE CLIP WOULD EXTEND PAST COLUMN 16.");
            default:
                return SettingsText("这个音频文件暂时无法读取。",
                    "THIS AUDIO FILE COULD NOT BE READ.");
        }
    }

    private static string StitchFileDescriptor(MusicFileData file)
    {
        if (file == null) return "";
        EnsureMusicFileClip(file);
        var descriptor = MusicFileDescriptor(file);
        if (file.clip == null) return descriptor;
        var bpm = file.bpm > 0f ? file.bpm : StitchModeController.DefaultBpm;
        var bars = StitchModeController.EstimateLengthInColumns(file.clip, bpm);
        return $"{descriptor} · {bars} BAR{(bars == 1 ? "" : "S")}";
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

    private void PlayStitchPreviewFromStart()
    {
        if (!stitchMode.HasContent)
        {
            stitchMessage = SettingsText("先拖入至少一个素材。",
                "DROP AT LEAST ONE FILE ONTO THE BOARD.");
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
            stitchMode.EffectiveBpm);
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
        stitchCopyClipIndex = -1;
        mixDesktopFilter = 0;
        mixDesktopPage = 0;
        PlayAlchemyClick(1.12f);
    }

    private void DrawStitchBoard(bool canEdit)
    {
        MixDesktopLabel(MixDesktopRect(995, 181, 180, 31),
            SettingsText("拼接板", "STITCH BOARD"), mixDesktopTextStyle);
        MixDesktopLabel(MixDesktopRect(1176, 183, 132, 26),
            "1 BAR / CELL", mixDesktopSmallStyle);
        if (MixDesktopButton(MixDesktopRect(1315, 180, 38, 30), "−",
                canEdit, MixDesktopSilver,
                SettingsText("降低 1 BPM；按住 Shift 点击降低 5 BPM",
                    "LOWER 1 BPM; SHIFT-CLICK FOR 5 BPM")))
            ChangeStitchBpm(Event.current.shift ? -5 : -1);
        var headerAlignment = mixDesktopSmallStyle.alignment;
        mixDesktopSmallStyle.alignment = TextAnchor.MiddleCenter;
        MixDesktopLabel(MixDesktopRect(1357, 183, 128, 26),
            $"BPM {stitchMode.EffectiveBpm:0}", mixDesktopSmallStyle,
            SettingsText("拼接试听与保存都会使用这个 BPM",
                "PREVIEW AND SAVE USE THIS PROJECT BPM"));
        mixDesktopSmallStyle.alignment = headerAlignment;
        if (MixDesktopButton(MixDesktopRect(1489, 180, 38, 30), "+",
                canEdit, MixDesktopSilver,
                SettingsText("提高 1 BPM；按住 Shift 点击提高 5 BPM",
                    "RAISE 1 BPM; SHIFT-CLICK FOR 5 BPM")))
            ChangeStitchBpm(Event.current.shift ? 5 : 1);
        var activeColumn = ActiveStitchColumn();
        var hasDropPreview = TryGetStitchPlacementPreview(out var previewTrack,
            out var previewStart, out var previewLength, out var previewValid);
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
                var inPreview = hasDropPreview && track == previewTrack &&
                                column >= previewStart &&
                                column < previewStart + previewLength;
                var fill = inPreview
                    ? previewValid ? new Color(.78f, .94f, .63f) :
                        new Color(.96f, .58f, .67f)
                    : column == activeColumn
                        ? new Color(.91f, .80f, .92f)
                        : new Color(.86f, .83f, .89f);
                var edge = inPreview
                    ? previewValid ? acid : beatRose : MixDesktopEdge;
                MixDesktopPanel(cell, fill, edge);
            }
        }

        // Four-bar phrasing guides; the centre divider is stronger so the
        // whole arrangement reads immediately as bars 1–8 and 9–16.
        var gridTop = StitchCellRect(0, 0).y - MixDesktopRect(0, 0, 0, 3).height;
        var gridBottom = StitchCellRect(StitchModeController.TrackCount - 1,
            StitchModeController.ColumnCount - 1).yMax;
        foreach (var boundary in new[] { 4, 8, 12 })
        {
            var x = StitchCellRect(0, boundary).x;
            var width = MixDesktopRect(0, 0, boundary == 8 ? 4f : 2f, 0).width;
            MixDesktopFill(new Rect(x - width * .5f, gridTop, width,
                gridBottom - gridTop), boundary == 8 ? beatRose :
                    new Color(.47f, .34f, .57f));
        }

        if (HandleStitchCopyPlacement(canEdit)) return;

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
            var tooltip = StitchBlockTooltip(file, placement);
            if (placement.lengthInColumns >= 3)
            {
                MixDesktopLabel(new Rect(block.x + 4f, block.y + 2f,
                        block.width - 8f, block.height * .55f),
                    MixDesktopShortName(name, block.width - 8f,
                        mixDesktopSmallStyle), mixDesktopSmallStyle, tooltip);
                MixDesktopLabel(new Rect(block.x + 4f,
                        block.y + block.height * .48f, block.width - 8f,
                        block.height * .45f),
                    $"{placement.lengthInColumns} BARS",
                    mixDesktopSmallStyle, tooltip);
            }
            else
                MixDesktopLabel(new Rect(block.x + 3f, block.y + 3f,
                        block.width - 6f, block.height - 6f),
                    MixDesktopShortName(name, block.width - 6f,
                        mixDesktopSmallStyle), mixDesktopSmallStyle, tooltip);
            mixDesktopSmallStyle.alignment = oldAlignment;
            if (HandleStitchBlockInput(block, index, canEdit)) return;
        }
        DrawStitchCopyGhost();
    }

    private void ChangeStitchBpm(int delta)
    {
        StopStitchPreview();
        stitchMode.SetProjectBpm(stitchMode.EffectiveBpm + delta);
        stitchMessage = SettingsText(
            $"项目速度已设为 {stitchMode.EffectiveBpm:0} BPM",
            $"PROJECT TEMPO SET TO {stitchMode.EffectiveBpm:0} BPM");
    }

    private bool TryGetStitchPlacementPreview(out int track, out int start,
        out int length, out bool valid)
    {
        track = start = -1;
        length = 1;
        valid = false;
        var copying = stitchCopyClipIndex >= 0 &&
                      stitchCopyClipIndex < stitchMode.Project.clips.Count;
        if (!copying && !mixAlchemyDragging) return false;
        var pointer = copying
            ? GUIUtility.GUIToScreenPoint(Event.current.mousePosition)
            : mixAlchemyDragPointerScreen;
        if (!TryFindStitchCell(pointer, out track, out var hoveredColumn))
            return false;

        if (copying)
        {
            var source = FindMusicFile(stitchMode.Project
                .clips[stitchCopyClipIndex].sourceFileId);
            EnsureMusicFileClip(source);
            start = hoveredColumn;
            valid = stitchMode.CanAdd(source, track, start,
                out length, out _);
            return true;
        }

        if (stitchDraggingClipIndex >= 0)
        {
            valid = stitchMode.CanMoveFromGrabbedCell(
                stitchDraggingClipIndex, track, hoveredColumn,
                stitchClipDragColumnOffset, out start, out length, out _);
            return true;
        }

        var file = FindMusicFile(mixAlchemyDragFileId);
        EnsureMusicFileClip(file);
        start = hoveredColumn;
        valid = stitchMode.CanAdd(file, track, start, out length, out _);
        return true;
    }

    private bool HandleStitchCopyPlacement(bool canEdit)
    {
        if (stitchCopyClipIndex < 0) return false;
        if (stitchCopyClipIndex >= stitchMode.Project.clips.Count)
        {
            stitchCopyClipIndex = -1;
            return false;
        }
        var current = Event.current;
        if (!canEdit || current.type != EventType.MouseDown ||
            current.button != 0) return false;
        var pointer = GUIUtility.GUIToScreenPoint(current.mousePosition);
        if (!TryFindStitchCell(pointer, out var track, out var column))
            return false;
        var source = FindMusicFile(stitchMode.Project
            .clips[stitchCopyClipIndex].sourceFileId);
        EnsureMusicFileClip(source);
        StopStitchPreview();
        if (!stitchMode.TryAdd(source, track, column, out var error))
        {
            stitchMessage = StitchErrorText(error);
            current.Use();
            return true;
        }
        stitchSelectedClipIndex = stitchMode.Project.clips.Count - 1;
        stitchCopyClipIndex = -1;
        stitchMessage = SettingsText(
            $"已复制到 TRACK {track + 1} · 第 {column + 1:00} 格",
            $"COPIED TO TRACK {track + 1} · COLUMN {column + 1:00}");
        PlayMixDesktopDropSfx(false);
        current.Use();
        return true;
    }

    private void DrawStitchCopyGhost()
    {
        if (stitchCopyClipIndex < 0 ||
            stitchCopyClipIndex >= stitchMode.Project.clips.Count) return;
        var source = FindMusicFile(stitchMode.Project
            .clips[stitchCopyClipIndex].sourceFileId);
        if (source == null) return;
        var pointer = Event.current.mousePosition;
        var ghost = new Rect(pointer.x + 10f, pointer.y + 10f,
            MixDesktopRect(0, 0, 150f, 36f).width,
            MixDesktopRect(0, 0, 0, 36f).height);
        MixDesktopPanel(ghost, MixDesktopPaper, MusicFileAccent(source.type));
        MixDesktopLabel(new Rect(ghost.x + 5f, ghost.y + 2f,
                ghost.width - 10f, ghost.height - 4f),
            MixDesktopShortName(Path.GetFileNameWithoutExtension(
                source.displayName), ghost.width - 10f, mixDesktopSmallStyle),
            mixDesktopSmallStyle, source.displayName);
    }

    private string StitchBlockTooltip(MusicFileData file,
        StitchClipData placement)
    {
        if (file == null || placement == null) return "";
        var lines = new List<string> { file.displayName };
        if (file.bpm > 0f) lines.Add($"{file.bpm:0} BPM");
        if (!string.IsNullOrWhiteSpace(file.key)) lines.Add(file.key);
        lines.Add($"{placement.lengthInColumns} BAR" +
                  (placement.lengthInColumns == 1 ? "" : "S"));
        var projectKey = StitchProjectKey(file.id);
        if (!string.IsNullOrWhiteSpace(projectKey) &&
            !string.IsNullOrWhiteSpace(file.key) &&
            !string.Equals(projectKey, file.key,
                StringComparison.OrdinalIgnoreCase))
            lines.Add(SettingsText("调性不太搭，可能会听起来很怪",
                "KEYS MAY CLASH; THIS COULD SOUND STRANGE"));
        return string.Join("\n", lines);
    }

    private string StitchProjectKey(string excludingFileId = "")
    {
        foreach (var placement in stitchMode.Project.clips)
        {
            if (placement == null || placement.sourceFileId == excludingFileId)
                continue;
            var file = FindMusicFile(placement.sourceFileId);
            if (!string.IsNullOrWhiteSpace(file?.key)) return file.key;
        }
        return "";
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
                var placement = stitchMode.Project.clips[index];
                mixAlchemyDragFileId = placement.sourceFileId;
                stitchClipDragColumnOffset = 0;
                if (TryFindStitchCell(stitchClipDragStartScreen,
                        out _, out var grabbedColumn))
                    stitchClipDragColumnOffset = Mathf.Clamp(
                        grabbedColumn - placement.startColumn, 0,
                        placement.lengthInColumns - 1);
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
                        if (!stitchMode.TryMoveFromGrabbedCell(index, track,
                                column, stitchClipDragColumnOffset,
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
                stitchClipDragColumnOffset = 0;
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
            SettingsText("4 轨 × 16 Bars · 往右 = 晚一点响 · 放下面 = 一起响",
                "4 TRACKS × 16 BARS · RIGHT = LATER · ANOTHER TRACK = TOGETHER"),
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
        if (MixDesktopButton(MixDesktopRect(995, 642, 150, 42),
                SettingsText("▶ 从头播放", "▶ PLAY FROM START"),
                canEdit && stitchMode.HasContent, acid))
            PlayStitchPreviewFromStart();
        if (MixDesktopButton(MixDesktopRect(1155, 642, 110, 42),
                SettingsText("■ 停止", "■ STOP"),
                canEdit && previewing, MixDesktopSilver))
            StopStitchPreview();
        if (MixDesktopButton(MixDesktopRect(1275, 642, 260, 42),
                SettingsText("保存为 Beat", "SAVE AS BEAT"),
                canEdit && stitchMode.HasContent,
                new Color(.91f, .72f, .89f))) SaveStitchAsBeat();
        if (MixDesktopButton(MixDesktopRect(995, 703, 120, 36),
                SettingsText("清空", "CLEAR"),
                canEdit && stitchMode.HasContent, MixDesktopSilver))
        {
            StopStitchPreview();
            stitchCopyClipIndex = -1;
            stitchClearConfirmOpen = true;
        }
        if (MixDesktopButton(MixDesktopRect(1125, 703, 120, 36),
                stitchCopyClipIndex >= 0
                    ? SettingsText("取消复制", "CANCEL COPY")
                    : SettingsText("复制所选", "COPY"), canEdit &&
                    stitchSelectedClipIndex >= 0 &&
                    stitchSelectedClipIndex < stitchMode.Project.clips.Count,
                MixDesktopSilver))
        {
            StopStitchPreview();
            stitchCopyClipIndex = stitchCopyClipIndex >= 0 ? -1 :
                stitchSelectedClipIndex;
            stitchMessage = stitchCopyClipIndex >= 0
                ? SettingsText("复制模式 · 点击一个空闲格放置副本",
                    "COPY MODE · CLICK A FREE CELL TO PLACE THE COPY")
                : "";
        }
        if (MixDesktopButton(MixDesktopRect(1255, 703, 120, 36),
                SettingsText("移除所选", "REMOVE"), canEdit &&
                    stitchSelectedClipIndex >= 0 &&
                    stitchSelectedClipIndex < stitchMode.Project.clips.Count,
                MixDesktopSilver))
        {
            StopStitchPreview();
            stitchMode.RemoveAt(stitchSelectedClipIndex);
            stitchSelectedClipIndex = -1;
            stitchCopyClipIndex = -1;
            stitchMessage = SettingsText("已从拼接板移除素材。",
                "CLIP REMOVED FROM THE BOARD.");
        }
        if (MixDesktopButton(MixDesktopRect(1385, 703, 150, 36),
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
                stitchCopyClipIndex = -1;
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
