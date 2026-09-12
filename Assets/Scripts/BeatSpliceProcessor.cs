using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MixingAlchemyMode
{
    NormalMix,
    Stitch
}

[Serializable]
public sealed class StitchClipData
{
    public string sourceFileId;
    public int trackIndex;
    public int startColumn;
    public int lengthInColumns = 1;

    public StitchClipData Clone()
    {
        return new StitchClipData
        {
            sourceFileId = sourceFileId,
            trackIndex = trackIndex,
            startColumn = startColumn,
            lengthInColumns = lengthInColumns
        };
    }
}

[Serializable]
public sealed class StitchProjectData
{
    public List<StitchClipData> clips = new List<StitchClipData>();
    public int trackCount = StitchModeController.TrackCount;
    public int columnCount = StitchModeController.ColumnCount;
    public float bpm;

    public StitchProjectData Clone()
    {
        return new StitchProjectData
        {
            clips = clips == null ? new List<StitchClipData>() :
                clips.Where(clip => clip != null)
                    .Select(clip => clip.Clone()).ToList(),
            trackCount = trackCount,
            columnCount = columnCount,
            bpm = bpm
        };
    }
}

/// <summary>
/// Owns the small 3 x 8 board's rules. UI code supplies files and snapped
/// grid coordinates; this class owns compatibility and collision decisions.
/// </summary>
public sealed class StitchModeController
{
    public const int TrackCount = 3;
    public const int ColumnCount = 8;
    public const int BeatsPerBar = 4;
    public const float DefaultBpm = 120f;
    public const float AllowedBpmDelta = 2f;

    public StitchProjectData Project { get; private set; } = NewProject();
    public bool HasContent => Project.clips != null && Project.clips.Count > 0;

    public void Reset()
    {
        Project = NewProject();
    }

    public bool ContainsSource(string sourceFileId)
    {
        return !string.IsNullOrWhiteSpace(sourceFileId) &&
               Project.clips.Any(clip => clip != null &&
                   clip.sourceFileId == sourceFileId);
    }

    public bool TryAdd(MusicFileData source, int track, int startColumn,
        out string error)
    {
        error = "";
        if (source?.clip == null)
        {
            error = "SOURCE_UNREADABLE";
            return false;
        }
        var targetBpm = Project.bpm > 0f ? Project.bpm :
            source.bpm > 0f ? source.bpm : DefaultBpm;
        if (!BpmCompatible(source, targetBpm, out error)) return false;
        var length = EstimateLengthInColumns(source.clip, targetBpm);
        if (!CanOccupy(track, startColumn, length, -1, out error)) return false;
        Project.bpm = targetBpm;
        Project.clips.Add(new StitchClipData
        {
            sourceFileId = source.id,
            trackIndex = track,
            startColumn = startColumn,
            lengthInColumns = length
        });
        return true;
    }

    public bool TryMove(int clipIndex, int track, int startColumn,
        out string error)
    {
        error = "";
        if (clipIndex < 0 || clipIndex >= Project.clips.Count ||
            Project.clips[clipIndex] == null)
        {
            error = "CLIP_MISSING";
            return false;
        }
        var clip = Project.clips[clipIndex];
        if (!CanOccupy(track, startColumn, clip.lengthInColumns, clipIndex,
                out error)) return false;
        clip.trackIndex = track;
        clip.startColumn = startColumn;
        return true;
    }

    public void RemoveAt(int clipIndex)
    {
        if (clipIndex >= 0 && clipIndex < Project.clips.Count)
            Project.clips.RemoveAt(clipIndex);
    }

    public static bool RequiresBpmMatch(MusicFileData source)
    {
        if (source == null) return false;
        if (source.type == MusicFileType.SFX ||
            source.type == MusicFileType.FX ||
            source.type == MusicFileType.Sample ||
            source.type == MusicFileType.Vocal ||
            source.type == MusicFileType.Adlib) return false;
        if (source.tags != null && source.tags.Any(tag =>
                string.Equals(tag, "one-shot", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "vocal-chop", StringComparison.OrdinalIgnoreCase)))
            return false;
        return source.type == MusicFileType.Beat ||
               source.type == MusicFileType.FullMix ||
               source.type == MusicFileType.Melody ||
               source.type == MusicFileType.Instrument ||
               source.tags != null && source.tags.Any(tag =>
                   string.Equals(tag, "loop", StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsBpmCompatible(float sourceBpm, float targetBpm)
    {
        return sourceBpm > 0f && targetBpm > 0f &&
               Mathf.Abs(sourceBpm - targetBpm) <= AllowedBpmDelta;
    }

    public static float SecondsPerColumn(float bpm)
    {
        return 60f / Mathf.Max(1f, bpm) * BeatsPerBar;
    }

    public static int EstimateLengthInColumns(AudioClip clip, float bpm)
    {
        if (clip == null) return 1;
        return Mathf.Clamp(Mathf.RoundToInt(
            clip.length / SecondsPerColumn(bpm)), 1, ColumnCount);
    }

    private static StitchProjectData NewProject()
    {
        return new StitchProjectData
        {
            trackCount = TrackCount,
            columnCount = ColumnCount,
            clips = new List<StitchClipData>()
        };
    }

    private static bool BpmCompatible(MusicFileData source, float targetBpm,
        out string error)
    {
        error = "";
        if (!RequiresBpmMatch(source)) return true;
        if (IsBpmCompatible(source.bpm, targetBpm)) return true;
        error = "BPM_MISMATCH";
        return false;
    }

    private bool CanOccupy(int track, int start, int length, int ignoredIndex,
        out string error)
    {
        error = "";
        if (track < 0 || track >= TrackCount || start < 0 ||
            length < 1 || start + length > ColumnCount)
        {
            error = "OUT_OF_BOUNDS";
            return false;
        }
        var end = start + length;
        for (var index = 0; index < Project.clips.Count; index++)
        {
            if (index == ignoredIndex) continue;
            var existing = Project.clips[index];
            if (existing == null || existing.trackIndex != track) continue;
            var existingEnd = existing.startColumn + existing.lengthInColumns;
            if (start < existingEnd && end > existing.startColumn)
            {
                error = "TRACK_OVERLAP";
                return false;
            }
        }
        return true;
    }
}

/// <summary>Offline renderer used by preview, save, and WAV-cache recovery.</summary>
public static class StitchRenderService
{
    private const float EdgeFadeSeconds = .005f;

    public static AudioClip Render(StitchProjectData project,
        Func<string, MusicFileData> resolve, string clipName = "Stitch Preview")
    {
        if (project?.clips == null || project.clips.Count == 0 ||
            resolve == null) return null;
        var resolved = project.clips
            .Where(placement => placement != null)
            .Select(placement => new
            {
                placement,
                source = resolve(placement.sourceFileId)
            })
            .Where(item => item.source?.clip != null).ToList();
        if (resolved.Count == 0) return null;

        var bpm = project.bpm > 0f ? project.bpm : StitchModeController.DefaultBpm;
        var sampleRate = resolved.Max(item => item.source.clip.frequency);
        var channels = resolved.Max(item => item.source.clip.channels);
        var framesPerColumn = Mathf.Max(1, Mathf.RoundToInt(
            StitchModeController.SecondsPerColumn(bpm) * sampleRate));
        var totalFrames = checked(StitchModeController.ColumnCount *
                                  framesPerColumn);
        var output = new float[checked(totalFrames * channels)];

        foreach (var item in resolved)
        {
            var source = item.source.clip;
            var samples = new float[source.samples * source.channels];
            if (!source.GetData(samples, 0)) return null;
            var startFrame = item.placement.startColumn * framesPerColumn;
            var blockFrames = item.placement.lengthInColumns * framesPerColumn;
            var availableFrames = Mathf.Min(blockFrames, (int)Math.Ceiling(
                source.samples * (double)sampleRate / source.frequency));
            var fadeFrames = Mathf.Min(Mathf.RoundToInt(
                EdgeFadeSeconds * sampleRate), availableFrames / 2);
            for (var localFrame = 0; localFrame < availableFrames; localFrame++)
            {
                var destinationFrame = startFrame + localFrame;
                if (destinationFrame < 0 || destinationFrame >= totalFrames)
                    continue;
                var envelope = EdgeEnvelope(localFrame, availableFrames,
                    fadeFrames);
                for (var channel = 0; channel < channels; channel++)
                    output[destinationFrame * channels + channel] +=
                        SampleAt(source, samples, localFrame, sampleRate,
                            channel) * envelope;
            }
        }

        var peak = 0f;
        for (var index = 0; index < output.Length; index++)
            peak = Mathf.Max(peak, Mathf.Abs(output[index]));
        if (peak > .98f)
        {
            var scale = .98f / peak;
            for (var index = 0; index < output.Length; index++)
                output[index] *= scale;
        }

        var result = AudioClip.Create(clipName, totalFrames, channels,
            sampleRate, false);
        result.SetData(output, 0);
        return result;
    }

    private static float EdgeEnvelope(int frame, int total, int fadeFrames)
    {
        if (fadeFrames <= 0) return 1f;
        var fadeIn = Mathf.Clamp01(frame / (float)fadeFrames);
        var fadeOut = Mathf.Clamp01((total - 1 - frame) /
                                     (float)fadeFrames);
        return Mathf.Min(fadeIn, fadeOut);
    }

    private static float SampleAt(AudioClip clip, float[] samples,
        int outputFrame, int outputRate, int outputChannel)
    {
        var position = outputFrame * (double)clip.frequency / outputRate;
        if (position < 0d || position >= clip.samples) return 0f;
        var firstFrame = Mathf.Min((int)position, clip.samples - 1);
        var secondFrame = Mathf.Min(firstFrame + 1, clip.samples - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = clip.channels == 1 ? 0 :
            outputChannel % clip.channels;
        var first = samples[firstFrame * clip.channels + sourceChannel];
        var second = samples[secondFrame * clip.channels + sourceChannel];
        return Mathf.Lerp(first, second, blend);
    }
}
