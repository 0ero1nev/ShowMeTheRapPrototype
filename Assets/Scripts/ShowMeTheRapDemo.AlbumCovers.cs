using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    [NonSerialized] private AlbumCoverService albumCoverService;
    private readonly HashSet<string> albumCoverFailures = new HashSet<string>();

    private AlbumCoverService CoverService()
    {
        if (albumCoverService == null) albumCoverService = new AlbumCoverService(AlbumCoverService.LoadCatalog());
        return albumCoverService;
    }

    private AlbumCoverContext AlbumCoverContextFor(MusicFileData file, bool publish)
    {
        var task = publish ? (IsTaskReleaseRoute() ? briefIndex : -1) : file.lyricTaskIndex;
        var reaction = publish ? file.reactionProfile : null;
        var coverTags = file.tags == null
            ? new List<string>() : new List<string>(file.tags);
        if (reaction != null)
        {
            coverTags.Add("reaction_" + reaction.coverMode.ToString().ToLowerInvariant());
            if (reaction.theme != ReleaseTheme.None)
                coverTags.Add(reaction.theme.ToString().ToLowerInvariant());
            if (!string.IsNullOrWhiteSpace(reaction.fakeGenre))
                coverTags.Add(reaction.fakeGenre);
        }
        return new AlbumCoverContext
        {
            songId = file.id,
            title = reaction?.displayTitle ?? file.displayName,
            key = file.key, bpm = file.bpm,
            genre = string.Join(" ", coverTags),
            tags = coverTags,
            lyrics = !string.IsNullOrWhiteSpace(file.lyricTranscript) ? file.lyricTranscript : file.lyricDraft,
            taskRelease = task >= 0,
            taskTheme = task >= 0 && task < briefTitlesEnglish.Length ? briefTitlesEnglish[task] : "",
            energy = file.energy, chaos = file.chaos, darkness = file.darkness,
            aggression = file.aggression, cuteness = file.cuteness,
            beatScore = file.beatProduction?.total ?? 0,
            vocalScore = publish ? Mathf.RoundToInt(recordingPerformanceScore) : Mathf.RoundToInt(file.vocalDensity)
        };
    }

    private bool EnsureMusicFileAlbumCover(MusicFileData file, bool publish = false)
    {
        if (file == null || file.type != MusicFileType.FullMix) return false;
        if (!publish && albumCoverFailures.Contains(file.id)) return false;
        try
        {
            var service = CoverService();
            var changed = service.PrepareWithAncestors(file, FindMusicFile, AlbumCoverContextFor, publish);
            service.Get(file.albumCover, MusicLibraryDirectory(), !suppressCareerSaveForTitleReload, changed);
            if (changed && FindMusicFile(file.id) != null) SaveFirstChapterMusicLibrary();
            albumCoverFailures.Remove(file.id);
            return true;
        }
        catch (Exception exception)
        {
            if (albumCoverFailures.Add(file.id)) Debug.LogWarning("Local album cover unavailable: " + exception.Message);
            return false; // Audio, rewards, and story progress must not be lost to an artwork failure.
        }
    }

    private bool DrawMusicFileAlbumCover(Rect rect, MusicFileData file)
    {
        if (file == null || file.type != MusicFileType.FullMix) return false;
        // Rendering only happens during Repaint; no PNG I/O on hover/Layout.
        if (Event.current.type != EventType.Repaint) return file.albumCover != null;
        if (!EnsureMusicFileAlbumCover(file)) return false;
        var texture = CoverService().Get(file.albumCover, MusicLibraryDirectory(), !suppressCareerSaveForTitleReload);
        var old = GUI.color;
        GUI.color = Color.white;
        var side = Mathf.Min(rect.width, rect.height);
        var square = new Rect(rect.center.x - side / 2, rect.center.y - side / 2, side, side);
        GUI.DrawTexture(square, texture, ScaleMode.ScaleToFit, false);
        GUI.color = old;
        return true;
    }

    private void DrawMusicFileDesktopIcon(Rect rect, MusicFileData file)
    {
        if (DrawMusicFileAlbumCover(rect, file)) return;
        EnsureMixDesktopStyles();
        DrawMixDesktopIcon(rect, file == null ? 2 : MixDesktopFileIcon(file.type));
    }

    private void DisposeAlbumCovers()
    {
        DisposeRecordStoreCoverEditor();
        albumCoverService?.Dispose(); albumCoverService = null; albumCoverFailures.Clear();
    }
}
