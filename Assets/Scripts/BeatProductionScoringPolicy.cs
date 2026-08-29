using System;
using System.Collections.Generic;
using UnityEngine;

public static class BeatProductionScoringPolicy
{
    public const int RhythmMaximum = 25;
    public const int CompatibilityMaximum = 20;
    public const int ArrangementMaximum = 20;
    public const int SoundDesignMaximum = 15;
    public const int TechnicalMaximum = 20;

    public static BeatProductionScoreData Analyze(
        IReadOnlyList<MusicFileData> sourceFiles)
    {
        var sources = new List<MusicFileData>();
        if (sourceFiles != null)
            foreach (var file in sourceFiles)
                if (IsInstrumental(file)) sources.Add(file);

        if (sources.Count == 0)
            return FinalizeScores(new BeatProductionScoreData());

        var completeBeatCount = 0;
        var supportTypes = new HashSet<MusicFileType>();
        var strongestRhythm = 0;
        var technicalTotal = 0f;
        var technicalWeight = 0f;
        var geneIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var energyMinimum = 100f;
        var energyMaximum = 0f;
        var chaosTotal = 0f;

        foreach (var source in sources)
        {
            var completeBeat = source.type == MusicFileType.Beat ||
                               source.type == MusicFileType.FullMix;
            if (completeBeat) completeBeatCount++;
            else supportTypes.Add(source.type);

            var inherited = source.beatProduction;
            var sourceRhythm = inherited != null
                ? inherited.rhythm
                : source.type == MusicFileType.Beat ? RhythmMaximum
                    : source.type == MusicFileType.FullMix ? 20
                    : source.bpm > 0f ? 8 : 3;
            strongestRhythm = Mathf.Max(strongestRhythm, sourceRhythm);

            var sourceTechnical = inherited != null
                ? inherited.technical : ScoreClipTechnical(source.clip);
            var weight = completeBeat ? 1.5f : .75f;
            technicalTotal += sourceTechnical * weight;
            technicalWeight += weight;

            energyMinimum = Mathf.Min(energyMinimum,
                Mathf.Clamp(source.energy, 0f, 100f));
            energyMaximum = Mathf.Max(energyMaximum,
                Mathf.Clamp(source.energy, 0f, 100f));
            chaosTotal += Mathf.Clamp(source.chaos, 0f, 100f);
            if (source.genes == null) continue;
            foreach (var gene in source.genes)
                if (gene != null && !string.IsNullOrWhiteSpace(gene.geneId))
                    geneIds.Add(gene.geneId);
        }

        var result = new BeatProductionScoreData
        {
            instrumentalSourceCount = sources.Count,
            rhythm = Mathf.Clamp(strongestRhythm -
                Mathf.Max(0, completeBeatCount - 2) * 2,
                0, RhythmMaximum),
            compatibility = ScoreCompatibility(sources, completeBeatCount),
            arrangement = ScoreArrangement(sources.Count,
                completeBeatCount, supportTypes.Count),
            soundDesign = ScoreSoundDesign(sources, completeBeatCount,
                supportTypes.Count, geneIds.Count, chaosTotal / sources.Count)
        };

        var technical = technicalTotal /
                        Mathf.Max(.01f, technicalWeight);
        var energySpread = energyMaximum - energyMinimum;
        technical -= Mathf.InverseLerp(20f, 70f, energySpread) * 3f;
        technical -= Mathf.Max(0, completeBeatCount - 2) * 1.5f;
        result.technical = Mathf.Clamp(Mathf.RoundToInt(technical),
            0, TechnicalMaximum);
        return FinalizeScores(result);
    }

    public static BeatProductionScoreData FinalizeScores(
        BeatProductionScoreData scores)
    {
        scores ??= new BeatProductionScoreData();
        scores.rhythm = Mathf.Clamp(scores.rhythm, 0, RhythmMaximum);
        scores.compatibility = Mathf.Clamp(scores.compatibility,
            0, CompatibilityMaximum);
        scores.arrangement = Mathf.Clamp(scores.arrangement,
            0, ArrangementMaximum);
        scores.soundDesign = Mathf.Clamp(scores.soundDesign,
            0, SoundDesignMaximum);
        scores.technical = Mathf.Clamp(scores.technical,
            0, TechnicalMaximum);
        scores.total = Mathf.Clamp(scores.rhythm + scores.compatibility +
                                   scores.arrangement + scores.soundDesign +
                                   scores.technical, 0, 100);
        return scores;
    }

    public static int ScoreClipTechnical(AudioClip clip)
    {
        if (clip == null || clip.samples <= 0 || clip.channels <= 0)
            return 14;

        var totalValues = clip.samples * clip.channels;
        var valueCount = Mathf.Min(totalValues, 262144);
        var values = new float[valueCount];
        var offsetFrames = Mathf.Max(0,
            (totalValues - valueCount) / Mathf.Max(1, clip.channels * 2));
        if (!clip.GetData(values, offsetFrames)) return 14;

        var sumSquares = 0d;
        var peak = 0f;
        var clipped = 0;
        foreach (var sample in values)
        {
            var magnitude = Mathf.Abs(sample);
            sumSquares += sample * sample;
            peak = Mathf.Max(peak, magnitude);
            if (magnitude >= .995f) clipped++;
        }

        var rms = Mathf.Sqrt((float)(sumSquares /
                                     Mathf.Max(1, values.Length)));
        if (peak < .002f || rms < .0005f) return 0;
        var loudness = rms <= .16f
            ? Mathf.InverseLerp(.006f, .16f, rms)
            : 1f - Mathf.InverseLerp(.16f, .62f, rms) * .62f;
        var headroom = peak <= .92f
            ? Mathf.InverseLerp(.10f, .72f, peak)
            : 1f - Mathf.InverseLerp(.92f, 1.12f, peak) * .82f;
        var crest = peak / Mathf.Max(.0001f, rms);
        var dynamics = crest <= 2f
            ? Mathf.InverseLerp(1f, 2f, crest)
            : crest <= 7f ? 1f :
                1f - Mathf.InverseLerp(7f, 16f, crest);
        var clippingRatio = clipped / (float)Mathf.Max(1, values.Length);
        var cleanliness = 1f - Mathf.InverseLerp(.0001f, .025f,
            clippingRatio);
        return Mathf.Clamp(Mathf.RoundToInt(
            loudness * 5f + headroom * 5f + dynamics * 5f +
            cleanliness * 5f), 0, TechnicalMaximum);
    }

    public static bool IsInstrumental(MusicFileData file)
    {
        return file != null && file.type != MusicFileType.Vocal &&
               file.type != MusicFileType.Adlib;
    }

    private static int ScoreCompatibility(List<MusicFileData> sources,
        int completeBeatCount)
    {
        var timed = sources.FindAll(source => source.bpm > 0f &&
            source.type != MusicFileType.SFX);
        if (timed.Count <= 1)
            return completeBeatCount > 0 ? CompatibilityMaximum : 10;

        var penaltyTotal = 0f;
        var comparisons = 0;
        for (var first = 0; first < timed.Count; first++)
        for (var second = first + 1; second < timed.Count; second++)
        {
            var difference = Mathf.Abs(timed[first].bpm - timed[second].bpm);
            var penalty = difference <= 3f ? 0f :
                difference <= 10f ? Mathf.Lerp(1f, 5f,
                    Mathf.InverseLerp(3f, 10f, difference)) :
                difference <= 20f ? Mathf.Lerp(6f, 12f,
                    Mathf.InverseLerp(10f, 20f, difference)) :
                Mathf.Lerp(14f, 20f,
                    Mathf.InverseLerp(20f, 45f, difference));
            if (!string.IsNullOrWhiteSpace(timed[first].key) &&
                !string.IsNullOrWhiteSpace(timed[second].key) &&
                !string.Equals(timed[first].key, timed[second].key,
                    StringComparison.OrdinalIgnoreCase))
                penalty += 2f;
            penaltyTotal += penalty;
            comparisons++;
        }
        return Mathf.Clamp(Mathf.RoundToInt(CompatibilityMaximum -
            penaltyTotal / Mathf.Max(1, comparisons)), 0,
            CompatibilityMaximum);
    }

    private static int ScoreArrangement(int sourceCount,
        int completeBeatCount, int supportTypeCount)
    {
        var score = completeBeatCount == 0 ? 6f :
            completeBeatCount == 1 ? 15f :
            completeBeatCount == 2 ? 17f : 15f;
        score += Mathf.Min(5, supportTypeCount * 2);
        score += Mathf.Min(2, Mathf.Max(0,
            sourceCount - completeBeatCount));
        score -= Mathf.Max(0, completeBeatCount - 2) * 3f;
        score -= Mathf.Max(0, sourceCount - 5) * 2f;
        return Mathf.Clamp(Mathf.RoundToInt(score), 0,
            ArrangementMaximum);
    }

    private static int ScoreSoundDesign(List<MusicFileData> sources,
        int completeBeatCount, int supportTypeCount, int geneCount,
        float averageChaos)
    {
        var score = completeBeatCount > 0 ? 7f : 4f;
        score += Mathf.Min(4f, geneCount * .65f);
        score += Mathf.Min(3f, supportTypeCount * 1.5f);
        if (averageChaos >= 20f && averageChaos <= 68f) score += 1.5f;
        else if (averageChaos > 84f) score -= 2f;
        if (sources.Count >= 2) score += 1f;
        return Mathf.Clamp(Mathf.RoundToInt(score), 0,
            SoundDesignMaximum);
    }
}
