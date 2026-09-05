using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Scores authored vocal assets from their audio and metadata. These values
/// are production evidence, not claims about a player's delivery, diction or
/// lyric accuracy.
/// </summary>
public static class VocalProductionScoringPolicy
{
    private const float RhythmWeight = .20f;
    private const float TechnicalWeight = .20f;
    private const float EnergyWeight = .15f;
    private const float PitchWeight = .15f;
    private const float ContentWeight = .10f;
    private const float BeatFitWeight = .20f;

    private sealed class SourceAnalysis
    {
        public int rhythm;
        public int technical;
        public int energy;
        public int pitch;
        public int content;
        public float weight;
        public bool usable;
    }

    public static VocalProductionScoreData Analyze(
        IReadOnlyList<MusicFileData> vocalSources,
        IReadOnlyList<MusicFileData> instrumentalSources)
    {
        var vocals = vocalSources == null
            ? new List<MusicFileData>()
            : vocalSources.Where(IsVocal).ToList();
        if (vocals.Count == 0) return FinalizeScores(
            new VocalProductionScoreData());

        var analyzed = vocals.Select(AnalyzeSource).ToArray();
        var usable = analyzed.Where(value => value.usable).ToArray();
        if (usable.Length == 0) return FinalizeScores(
            new VocalProductionScoreData());

        var weight = Mathf.Max(.01f, usable.Sum(value => value.weight));
        var result = new VocalProductionScoreData
        {
            vocalSourceCount = usable.Length,
            rhythm = Weighted(usable, value => value.rhythm, weight),
            technical = Weighted(usable, value => value.technical, weight),
            energy = Weighted(usable, value => value.energy, weight),
            pitch = Weighted(usable, value => value.pitch, weight),
            content = Weighted(usable, value => value.content, weight),
            beatFit = ScoreBeatFit(vocals, instrumentalSources)
        };
        return FinalizeScores(result);
    }

    public static VocalProductionScoreData FinalizeScores(
        VocalProductionScoreData scores)
    {
        scores ??= new VocalProductionScoreData();
        scores.rhythm = Clamp(scores.rhythm);
        scores.technical = Clamp(scores.technical);
        scores.energy = Clamp(scores.energy);
        scores.pitch = Clamp(scores.pitch);
        scores.content = Clamp(scores.content);
        scores.beatFit = Clamp(scores.beatFit);
        if (scores.vocalSourceCount <= 0)
        {
            scores.total = 0;
            return scores;
        }
        scores.total = Clamp(Mathf.RoundToInt(
            scores.rhythm * RhythmWeight +
            scores.technical * TechnicalWeight +
            scores.energy * EnergyWeight +
            scores.pitch * PitchWeight +
            scores.content * ContentWeight +
            scores.beatFit * BeatFitWeight));
        return scores;
    }

    private static SourceAnalysis AnalyzeSource(MusicFileData file)
    {
        var result = new SourceAnalysis();
        var clip = file?.clip;
        if (clip == null || clip.samples <= 0 || clip.channels <= 0 ||
            clip.frequency <= 0) return result;

        float[] interleaved;
        try
        {
            var frameCount = Mathf.Min(clip.samples, clip.frequency * 60);
            interleaved = new float[frameCount * clip.channels];
            if (!clip.GetData(interleaved, 0)) return result;
        }
        catch (Exception)
        {
            return result;
        }

        var mono = ToMono(interleaved, clip.channels);
        if (mono.Length == 0) return result;
        var envelope = BuildEnvelope(mono, clip.frequency, out var hopSeconds);
        if (envelope.Count == 0) return result;
        var peakEnvelope = envelope.Max();
        var activityGate = Mathf.Max(.0035f, peakEnvelope * .14f);
        var active = envelope.Where(value => value >= activityGate).ToArray();
        if (active.Length == 0 || peakEnvelope < .0035f) return result;

        var onsets = DetectOnsets(envelope, activityGate, hopSeconds);
        var activeRatio = active.Length / (float)envelope.Count;
        var duration = mono.Length / (float)clip.frequency;
        var rms = Rms(mono);
        var peak = mono.Max(value => Mathf.Abs(value));
        var activeMean = active.Average();
        var activeDeviation = StandardDeviation(active, activeMean);
        var dynamics = Mathf.Clamp01(activeDeviation /
                                     Mathf.Max(.004f, activeMean) / .75f);
        var attack = AverageAttack(envelope, onsets);

        result.rhythm = ScoreRhythm(onsets, hopSeconds, file.bpm);
        result.technical = BeatProductionScoringPolicy.ScoreClipTechnical(
            clip) * 5;
        var loudness = rms <= .10f
            ? Mathf.InverseLerp(.005f, .10f, rms)
            : 1f - Mathf.InverseLerp(.10f, .48f, rms) * .60f;
        var headroom = 1f - Mathf.InverseLerp(.90f, 1f, peak) * .45f;
        result.energy = Clamp(Mathf.RoundToInt(
            (loudness * .50f + dynamics * .30f + attack * .20f) *
            100f * headroom));
        result.pitch = ScorePitch(clip, activeRatio);
        var activity = Mathf.InverseLerp(.05f, .38f, activeRatio);
        if (activeRatio > .96f) activity *= .90f;
        var durationScore = Mathf.InverseLerp(.65f, 6f, duration);
        var phraseScore = Mathf.InverseLerp(1f, 6f, onsets.Count);
        result.content = Clamp(Mathf.RoundToInt(
            (activity * .55f + durationScore * .30f +
             phraseScore * .15f) * 100f));
        result.weight = Mathf.Clamp(duration, .5f, 12f);
        result.usable = true;
        return result;
    }

    private static int ScoreRhythm(IReadOnlyList<int> onsets,
        float hopSeconds, float bpm)
    {
        if (onsets == null || onsets.Count < 2) return 45;
        if (bpm <= 0f) return 55;
        var sixteenth = 60f / Mathf.Clamp(bpm, 40f, 260f) / 4f;
        var alignment = 0f;
        foreach (var onset in onsets)
        {
            var time = onset * hopSeconds;
            var steps = time / sixteenth;
            var distance = Mathf.Abs(steps - Mathf.Round(steps));
            alignment += 1f - Mathf.Clamp01(distance / .5f);
        }
        alignment /= onsets.Count;

        var intervalFit = 0f;
        for (var index = 1; index < onsets.Count; index++)
        {
            var interval = (onsets[index] - onsets[index - 1]) *
                           hopSeconds / sixteenth;
            var nearest = Mathf.Max(1f, Mathf.Round(interval));
            intervalFit += 1f - Mathf.Clamp01(
                Mathf.Abs(interval - nearest) / .5f);
        }
        intervalFit /= onsets.Count - 1;
        return Clamp(Mathf.RoundToInt(
            (alignment * .60f + intervalFit * .40f) * 100f));
    }

    private static int ScorePitch(AudioClip clip, float activeRatio)
    {
        var analysis = VocalPitchAnalyzer.Analyze(clip);
        if (analysis == null || !analysis.sourceReadable) return 40;
        var allPoints = analysis.regions
            .Where(region => region != null && region.pitchCurve != null)
            .SelectMany(region => region.pitchCurve).ToArray();
        var points = allPoints.Where(point => point != null &&
            point.hasDetectedPitch && point.detectedPitchHz > 0f).ToArray();
        if (points.Length < 2) return activeRatio >= .15f ? 45 : 30;

        var coverage = points.Length / (float)Mathf.Max(1, allPoints.Length);
        var confidence = points.Average(point =>
            Mathf.Clamp01(point.pitchConfidence));
        var movements = new List<float>();
        for (var index = 1; index < points.Length; index++)
            movements.Add(Mathf.Abs(12f * Mathf.Log(
                points[index].detectedPitchHz /
                Mathf.Max(1f, points[index - 1].detectedPitchHz), 2f)));
        var averageMovement = movements.Count > 0
            ? movements.Average() : 0f;
        var control = 1f - Mathf.InverseLerp(3f, 15f, averageMovement);
        var frequencies = points.Select(point => point.detectedPitchHz).ToArray();
        var range = 12f * Mathf.Log(frequencies.Max() /
            Mathf.Max(1f, frequencies.Min()), 2f);
        var expression = range <= 18f
            ? Mathf.InverseLerp(1f, 8f, range)
            : 1f - Mathf.InverseLerp(18f, 36f, range) * .60f;
        return Clamp(Mathf.RoundToInt(
            coverage * 35f + confidence * 35f + control * 20f +
            expression * 10f));
    }

    private static int ScoreBeatFit(IReadOnlyList<MusicFileData> vocals,
        IReadOnlyList<MusicFileData> instrumentalSources)
    {
        var instruments = instrumentalSources == null
            ? new List<MusicFileData>()
            : instrumentalSources.Where(file =>
                BeatProductionScoringPolicy.IsInstrumental(file) &&
                file.type != MusicFileType.SFX).ToList();
        if (instruments.Count == 0) return 60;

        var total = 0f;
        var comparisons = 0;
        foreach (var vocal in vocals)
        foreach (var instrumental in instruments)
        {
            var tempo = TempoFit(vocal.bpm, instrumental.bpm);
            var energy = 100f - Mathf.Abs(vocal.energy - instrumental.energy);
            var key = KeyFit(vocal.key, instrumental.key);
            total += tempo * .75f + energy * .15f + key * .10f;
            comparisons++;
        }
        return Clamp(Mathf.RoundToInt(total / Mathf.Max(1, comparisons)));
    }

    private static float TempoFit(float first, float second)
    {
        if (first <= 0f || second <= 0f) return 60f;
        var bestDifference = float.MaxValue;
        for (var octave = -2; octave <= 2; octave++)
        {
            var adjusted = first * Mathf.Pow(2f, octave);
            bestDifference = Mathf.Min(bestDifference,
                Mathf.Abs(adjusted - second));
        }
        if (bestDifference <= 2f) return 100f;
        if (bestDifference <= 6f)
            return Mathf.Lerp(100f, 84f,
                Mathf.InverseLerp(2f, 6f, bestDifference));
        if (bestDifference <= 12f)
            return Mathf.Lerp(84f, 62f,
                Mathf.InverseLerp(6f, 12f, bestDifference));
        if (bestDifference <= 24f)
            return Mathf.Lerp(62f, 28f,
                Mathf.InverseLerp(12f, 24f, bestDifference));
        return 12f;
    }

    private static float KeyFit(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first) ||
            string.IsNullOrWhiteSpace(second)) return 65f;
        var left = PitchClass(first);
        var right = PitchClass(second);
        if (left < 0 || right < 0) return 65f;
        var distance = Mathf.Abs(left - right);
        distance = Mathf.Min(distance, 12 - distance);
        if (distance == 0) return 100f;
        if (distance == 5 || distance == 7) return 84f;
        if (distance == 3 || distance == 4 || distance == 8 || distance == 9)
            return 68f;
        return 38f;
    }

    private static int PitchClass(string key)
    {
        var normalized = key.Trim().ToUpperInvariant();
        if (normalized.Length == 0) return -1;
        var note = normalized[0].ToString();
        if (normalized.Length > 1 &&
            (normalized[1] == '#' || normalized[1] == 'B'))
            note += normalized[1];
        switch (note)
        {
            case "C": return 0;
            case "C#": case "DB": return 1;
            case "D": return 2;
            case "D#": case "EB": return 3;
            case "E": case "FB": return 4;
            case "F": case "E#": return 5;
            case "F#": case "GB": return 6;
            case "G": return 7;
            case "G#": case "AB": return 8;
            case "A": return 9;
            case "A#": case "BB": return 10;
            case "B": case "CB": return 11;
            default: return -1;
        }
    }

    private static float[] ToMono(float[] values, int channels)
    {
        var frames = values.Length / Mathf.Max(1, channels);
        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                var value = values[frame * channels + channel];
                if (!float.IsNaN(value) && !float.IsInfinity(value))
                    sum += value;
            }
            mono[frame] = sum / channels;
        }
        return mono;
    }

    private static List<float> BuildEnvelope(float[] mono, int sampleRate,
        out float hopSeconds)
    {
        var window = Mathf.Max(64, Mathf.RoundToInt(sampleRate * .02f));
        var hop = Mathf.Max(32, Mathf.RoundToInt(sampleRate * .01f));
        hopSeconds = hop / (float)sampleRate;
        var result = new List<float>();
        for (var start = 0; start < mono.Length; start += hop)
        {
            var end = Mathf.Min(mono.Length, start + window);
            double sum = 0d;
            for (var index = start; index < end; index++)
                sum += mono[index] * mono[index];
            result.Add(Mathf.Sqrt((float)(sum /
                Mathf.Max(1, end - start))));
        }
        return result;
    }

    private static List<int> DetectOnsets(IReadOnlyList<float> envelope,
        float gate, float hopSeconds)
    {
        var result = new List<int>();
        var spacing = Mathf.Max(1, Mathf.RoundToInt(.055f / hopSeconds));
        var minimumRise = Mathf.Max(.0015f, gate * .12f);
        for (var index = 1; index < envelope.Count; index++)
        {
            var rise = envelope[index] - envelope[index - 1];
            if (envelope[index] < gate || rise < minimumRise) continue;
            if (result.Count > 0 && index - result[result.Count - 1] < spacing)
            {
                if (rise > envelope[result[result.Count - 1]] -
                    envelope[Mathf.Max(0, result[result.Count - 1] - 1)])
                    result[result.Count - 1] = index;
                continue;
            }
            result.Add(index);
        }
        return result;
    }

    private static float AverageAttack(IReadOnlyList<float> envelope,
        IReadOnlyList<int> onsets)
    {
        if (onsets == null || onsets.Count == 0) return 0f;
        var total = 0f;
        foreach (var index in onsets)
            total += Mathf.InverseLerp(.0015f, .04f,
                envelope[index] - envelope[Mathf.Max(0, index - 1)]);
        return total / onsets.Count;
    }

    private static float Rms(IReadOnlyList<float> values)
    {
        double sum = 0d;
        for (var index = 0; index < values.Count; index++)
            sum += values[index] * values[index];
        return Mathf.Sqrt((float)(sum / Mathf.Max(1, values.Count)));
    }

    private static float StandardDeviation(IReadOnlyList<float> values,
        float mean)
    {
        var variance = 0f;
        for (var index = 0; index < values.Count; index++)
            variance += (values[index] - mean) * (values[index] - mean);
        return Mathf.Sqrt(variance / Mathf.Max(1, values.Count));
    }

    private static int Weighted(IReadOnlyList<SourceAnalysis> sources,
        Func<SourceAnalysis, int> select, float weight)
    {
        var total = 0f;
        foreach (var source in sources) total += select(source) * source.weight;
        return Clamp(Mathf.RoundToInt(total / weight));
    }

    private static bool IsVocal(MusicFileData file)
        => file != null && file.type == MusicFileType.Vocal;

    private static int Clamp(int value) => Mathf.Clamp(value, 0, 100);
}
