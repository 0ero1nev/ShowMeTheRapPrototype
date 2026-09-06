using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private BeatPatternData BuildCurrentBeatPatternData()
    {
        const int renderedBars = 4;
        var snapshot = new BeatPatternData
        {
            version = 1,
            stepsPerBar = pattern.GetLength(1),
            barCount = renderedBars,
            trackCount = pattern.GetLength(0),
            events = new List<BeatPatternEventData>()
        };
        for (var bar = 0; bar < renderedBars; bar++)
        for (var track = 0; track < pattern.GetLength(0); track++)
        for (var step = 0; step < pattern.GetLength(1); step++)
        {
            if (!pattern[track, step]) continue;
            snapshot.events.Add(new BeatPatternEventData
            {
                bar = bar,
                step = step,
                track = track,
                velocity = track < trackVolumes.Length
                    ? Mathf.Clamp01(trackVolumes[track] / 1.8f)
                    : 1f
            });
        }
        return snapshot;
    }

    private BeatProductionScoreData EnsureBeatProductionScore(
        MusicFileData master)
    {
        if (master == null) return null;
        if (master.beatProduction != null &&
            master.beatProduction.version >=
            BeatProductionScoringPolicy.CurrentVersion)
            return master.beatProduction;
        var instrumentalSources = new List<MusicFileData>();
        CollectInstrumentalSources(master, instrumentalSources,
            new HashSet<string>());
        master.beatProduction = BeatProductionScoringPolicy.Analyze(
            instrumentalSources);
        return master.beatProduction;
    }

    private BeatProductionScoreData BuildBeatProductionScore(
        IReadOnlyList<MusicFileData> inputs)
    {
        var instrumentalSources = new List<MusicFileData>();
        var visited = new HashSet<string>();
        if (inputs != null)
            foreach (var input in inputs)
                CollectInstrumentalSources(input, instrumentalSources, visited);
        return BeatProductionScoringPolicy.Analyze(instrumentalSources);
    }

    private BeatProductionScoreData BuildBeatProductionScoreAtSelectedBpms(
        IReadOnlyList<MusicFileData> inputs, IReadOnlyList<float> selectedBpms)
    {
        if (inputs == null || selectedBpms == null)
            return BuildBeatProductionScore(inputs);

        var originalBpms = new float[inputs.Count];
        for (var index = 0; index < inputs.Count; index++)
        {
            var input = inputs[index];
            if (input == null) continue;
            originalBpms[index] = input.bpm;
            if (CanAdjustMixSlotBpm(input) &&
                index < selectedBpms.Count && selectedBpms[index] > 0f)
                input.bpm = ClampMixSlotBpm(selectedBpms[index]);
        }

        try
        {
            return BuildBeatProductionScore(inputs);
        }
        finally
        {
            for (var index = 0; index < inputs.Count; index++)
                if (inputs[index] != null)
                    inputs[index].bpm = originalBpms[index];
        }
    }

    private void CollectInstrumentalSources(MusicFileData file,
        List<MusicFileData> result, HashSet<string> visited)
    {
        if (!BeatProductionScoringPolicy.IsInstrumental(file)) return;
        var identity = string.IsNullOrWhiteSpace(file.id)
            ? "anonymous_" + result.Count : file.id;
        if (!visited.Add(identity)) return;

        if (file.type == MusicFileType.FullMix && file.parentIds != null &&
            file.parentIds.Count > 0)
        {
            var resolvedParent = false;
            foreach (var parentId in file.parentIds)
            {
                var parent = FindMusicFile(parentId);
                if (parent == null) continue;
                resolvedParent = true;
                CollectInstrumentalSources(parent, result, visited);
            }
            if (resolvedParent) return;
        }

        EnsureMusicFileClip(file);
        result.Add(file);
    }

}
