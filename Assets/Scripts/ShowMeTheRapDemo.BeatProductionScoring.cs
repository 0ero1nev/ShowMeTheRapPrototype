using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private BeatProductionScoreData EnsureBeatProductionScore(
        MusicFileData master)
    {
        if (master == null) return null;
        if (master.beatProduction != null)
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

    private BeatProductionScoreData AnalyzeCurrentPatternBeatProduction(
        AudioClip renderedBeat)
    {
        var kickHits = CountReleasePatternHits(0);
        var snareHits = CountReleasePatternHits(1);
        var hatHits = CountReleasePatternHits(2);
        var melodyHits = CountReleasePatternHits(3);
        var bassHits = bassTrackUnlocked ? CountReleasePatternHits(4) : 0;
        var drumHits = kickHits + snareHits + hatHits;
        if (drumHits == 0 && melodyHits == 0 && bassHits == 0)
            return BeatProductionScoringPolicy.FinalizeScores(
                new BeatProductionScoreData());

        var layer = Mathf.Clamp01(kickHits / 2f) * 7f +
                    Mathf.Clamp01(snareHits / 2f) * 7f +
                    Mathf.Clamp01(hatHits / 4f) * 7f;
        if (kickHits > 0 && snareHits > 0 && hatHits > 0) layer += 4f;
        var density = drumHits <= 14
            ? drumHits / 14f * 18f
            : Mathf.Lerp(18f, 7f,
                Mathf.InverseLerp(14f, 36f, drumHits));
        var structure = 0f;
        if (kickHits > 0)
        {
            if (pattern[0, 0]) structure += 4f;
            if (pattern[0, 8]) structure += 3f;
            if (HasReleasePatternHitOnQuarterBeat(0)) structure += 2f;
        }
        if (snareHits > 0)
        {
            if (pattern[1, 4]) structure += 5f;
            if (pattern[1, 12]) structure += 5f;
            if (!pattern[1, 4] && !pattern[1, 12]) structure += 1f;
        }
        structure += ReleaseDrumHalfSimilarity() * 9f;

        var roles = (kickHits > 0 ? 1 : 0) +
                    (snareHits > 0 ? 1 : 0) +
                    (hatHits > 0 ? 1 : 0);
        var arrangement = roles * 3f;
        if (melodyHits > 0)
            arrangement += Mathf.Min(6f, 2f + melodyHits);
        if (bassHits > 0)
            arrangement += Mathf.Min(5f, 1f + bassHits);
        var soundDesign = 5f + roles;
        if (melodyHits > 0) soundDesign += 2f;
        if (bassHits > 0) soundDesign += 2f;
        if (melodyInstrument >= 4) soundDesign += 3f;

        return BeatProductionScoringPolicy.FinalizeScores(
            new BeatProductionScoreData
            {
                instrumentalSourceCount = 1,
                rhythm = Mathf.RoundToInt((layer + density + structure) /
                                          71f * 25f),
                compatibility =
                    BeatProductionScoringPolicy.CompatibilityMaximum,
                arrangement = Mathf.RoundToInt(arrangement),
                soundDesign = Mathf.RoundToInt(soundDesign),
                technical = BeatProductionScoringPolicy.ScoreClipTechnical(
                    renderedBeat)
            });
    }
}
