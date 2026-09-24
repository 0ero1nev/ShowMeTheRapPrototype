using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scores every instrumental from decoded audio. Origin, price, store tags and
/// authored step-pattern data deliberately never participate in the score.
/// </summary>
public static class BeatProductionScoringPolicy
{
    public const int CurrentVersion = 4;
    public const int RhythmMaximum = 30;
    public const int PatternStructureMaximum = 25;
    public const int ArrangementMaximum = 15;
    public const int SoundDesignMaximum = 15;
    public const int TechnicalMaximum = 10;
    public const int CompatibilityMaximum = 5;

    private const float MinimumAudiblePeak = .002f;
    private const int AnalysisSeconds = 30;

    private sealed class AudioAnalysis
    {
        public MusicFileData source;
        public int rhythm;
        public int patternStructure;
        public int arrangement;
        public int soundDesign;
        public int technical;
        public float randomness;
        public bool usedPatternEvents;
        public float rms;
        public float weight;
        public bool usable;
    }

    private sealed class PatternScore
    {
        public int groove;
        public int structure;
        public int arrangement;
        public float randomness;
    }

    public static BeatProductionScoreData Analyze(
        IReadOnlyList<MusicFileData> sourceFiles)
    {
        var analyses = new List<AudioAnalysis>();
        if (sourceFiles != null)
        {
            foreach (var file in sourceFiles)
            {
                if (!IsInstrumental(file)) continue;

                // A v2 FullMix report is safe to inherit if its parents are no
                // longer available. Re-reading it could leak vocals into Beat.
                if (file.type == MusicFileType.FullMix &&
                    file.beatProduction != null &&
                    file.beatProduction.version >= CurrentVersion)
                {
                    analyses.Add(FromInherited(file));
                    continue;
                }

                analyses.Add(AnalyzeAudio(file));
            }
        }

        var usable = analyses.FindAll(item => item.usable);
        if (usable.Count == 0)
            return FinalizeScores(new BeatProductionScoreData());

        var result = new BeatProductionScoreData
        {
            version = CurrentVersion,
            instrumentalSourceCount = usable.Count,
            rhythm = WeightedAverage(usable, item => item.rhythm,
                RhythmMaximum),
            patternStructure = WeightedAverage(usable,
                item => item.patternStructure, PatternStructureMaximum),
            arrangement = WeightedAverage(usable, item => item.arrangement,
                ArrangementMaximum),
            soundDesign = WeightedAverage(usable, item => item.soundDesign,
                SoundDesignMaximum),
            technical = WeightedAverage(usable, item => item.technical,
                TechnicalMaximum)
        };
        result.compatibility = ScoreCompatibility(usable);
        result.randomnessScore = WeightedAverageFloat(usable,
            item => item.randomness);
        result.usedPatternEvents = usable.Exists(item =>
            item.usedPatternEvents);
        return FinalizeScores(result);
    }

    public static BeatProductionScoreData FinalizeScores(
        BeatProductionScoreData scores)
    {
        scores ??= new BeatProductionScoreData();
        if (scores.instrumentalSourceCount > 0)
            scores.version = CurrentVersion;
        scores.rhythm = Mathf.Clamp(scores.rhythm, 0, RhythmMaximum);
        scores.patternStructure = Mathf.Clamp(scores.patternStructure,
            0, PatternStructureMaximum);
        scores.compatibility = Mathf.Clamp(scores.compatibility,
            0, CompatibilityMaximum);
        scores.arrangement = Mathf.Clamp(scores.arrangement,
            0, ArrangementMaximum);
        scores.soundDesign = Mathf.Clamp(scores.soundDesign,
            0, SoundDesignMaximum);
        scores.technical = Mathf.Clamp(scores.technical,
            0, TechnicalMaximum);
        scores.randomnessScore = Mathf.Clamp01(scores.randomnessScore);
        var raw = scores.rhythm + scores.patternStructure +
                  scores.arrangement + scores.soundDesign +
                  scores.technical + scores.compatibility;
        raw -= Mathf.RoundToInt(RandomnessPenalty(scores.randomnessScore));
        if (scores.patternStructure < 8) raw = Mathf.Min(raw, 55);
        if (scores.rhythm < 10) raw = Mathf.Min(raw, 50);
        if (scores.randomnessScore > .75f) raw = Mathf.Min(raw, 45);
        scores.total = Mathf.Clamp(raw, 0, 100);
        return scores;
    }

    public static int ScoreClipTechnical(AudioClip clip)
    {
        if (!TryReadMono(clip, out var samples, out _)) return 0;
        return ScoreTechnical(samples, out _);
    }

    public static bool IsInstrumental(MusicFileData file)
    {
        return file != null && file.type != MusicFileType.Vocal &&
               file.type != MusicFileType.Adlib;
    }

    private static AudioAnalysis AnalyzeAudio(MusicFileData source)
    {
        var result = new AudioAnalysis { source = source };
        if (!TryReadMono(source.clip, out var samples, out var sampleRate))
            return result;

        result.technical = ScoreTechnical(samples, out result.rms);
        var peak = 0f;
        foreach (var sample in samples)
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        if (peak < MinimumAudiblePeak || result.rms < .0005f)
            return result;

        BuildEnvelope(samples, sampleRate, out var envelope,
            out var zeroCrossingRates);
        if (envelope.Length < 4) return result;

        var onsetFrames = FindOnsets(envelope);
        var audioRhythm = ScoreAudioRhythm(onsetFrames, envelope,
            source.bpm);
        var audioPattern = ScoreAudioPatternStructure(onsetFrames,
            envelope, source.bpm);
        var audioArrangement = ScoreArrangement(envelope, onsetFrames);
        var audioRandomness = ScoreAudioRandomness(onsetFrames, envelope,
            source.bpm);
        if (TryScorePattern(source.beatPattern, out var patternScore))
        {
            result.rhythm = Mathf.RoundToInt(patternScore.groove * .70f +
                                              audioRhythm * .30f);
            result.patternStructure = Mathf.RoundToInt(
                patternScore.structure * .90f + audioPattern * .10f);
            result.arrangement = Mathf.RoundToInt(
                patternScore.arrangement * .60f +
                audioArrangement * .40f);
            result.randomness = patternScore.randomness;
            result.usedPatternEvents = true;
        }
        else
        {
            result.rhythm = audioRhythm;
            result.patternStructure = audioPattern;
            result.arrangement = audioArrangement;
            result.randomness = audioRandomness;
        }
        result.soundDesign = ScoreSoundDesign(envelope,
            zeroCrossingRates, onsetFrames, peak, result.rms);
        result.weight = Mathf.Clamp(Mathf.Sqrt(samples.Length /
            (float)Mathf.Max(1, sampleRate)), 1f, 5.5f);
        result.usable = true;
        return result;
    }

    private static AudioAnalysis FromInherited(MusicFileData source)
    {
        var score = source.beatProduction;
        return new AudioAnalysis
        {
            source = source,
            rhythm = score.rhythm,
            patternStructure = score.patternStructure,
            arrangement = score.arrangement,
            soundDesign = score.soundDesign,
            technical = score.technical,
            randomness = score.randomnessScore,
            usedPatternEvents = score.usedPatternEvents,
            rms = Mathf.Clamp01(source.energy / 100f) * .2f,
            weight = Mathf.Max(1f, score.instrumentalSourceCount),
            usable = score.instrumentalSourceCount > 0
        };
    }

    private static bool TryReadMono(AudioClip clip, out float[] mono,
        out int sampleRate)
    {
        mono = Array.Empty<float>();
        sampleRate = clip != null ? clip.frequency : 0;
        if (clip == null || clip.samples <= 0 || clip.channels <= 0 ||
            sampleRate <= 0)
            return false;

        var frames = Mathf.Min(clip.samples, sampleRate * AnalysisSeconds);
        var interleaved = new float[frames * clip.channels];
        if (!clip.GetData(interleaved, 0)) return false;

        mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < clip.channels; channel++)
                sum += interleaved[frame * clip.channels + channel];
            mono[frame] = sum / clip.channels;
        }
        return true;
    }

    private static int ScoreTechnical(float[] samples, out float rms)
    {
        var sumSquares = 0d;
        var peak = 0f;
        var clipped = 0;
        foreach (var sample in samples)
        {
            var magnitude = Mathf.Abs(sample);
            sumSquares += sample * sample;
            peak = Mathf.Max(peak, magnitude);
            if (magnitude >= .995f) clipped++;
        }

        rms = Mathf.Sqrt((float)(sumSquares /
                                 Mathf.Max(1, samples.Length)));
        if (peak < MinimumAudiblePeak || rms < .0005f) return 0;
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
        var clippingRatio = clipped / (float)Mathf.Max(1, samples.Length);
        var cleanliness = 1f - Mathf.InverseLerp(.0001f, .025f,
            clippingRatio);
        return Mathf.Clamp(Mathf.RoundToInt(
            loudness * 2.5f + headroom * 2.5f + dynamics * 2.5f +
            cleanliness * 2.5f), 0, TechnicalMaximum);
    }

    private static void BuildEnvelope(float[] samples, int sampleRate,
        out float[] envelope, out float[] zeroCrossingRates)
    {
        var window = Mathf.Max(32, sampleRate / 50); // 20 ms
        var hop = Mathf.Max(16, sampleRate / 100);   // 10 ms
        var count = Mathf.Max(1, 1 + (samples.Length - window) /
                                      Mathf.Max(1, hop));
        envelope = new float[count];
        zeroCrossingRates = new float[count];
        for (var index = 0; index < count; index++)
        {
            var start = Mathf.Min(index * hop,
                Mathf.Max(0, samples.Length - window));
            var end = Mathf.Min(samples.Length, start + window);
            var sumSquares = 0d;
            var crossings = 0;
            for (var sample = start; sample < end; sample++)
            {
                var value = samples[sample];
                sumSquares += value * value;
                if (sample > start && (value >= 0f) !=
                    (samples[sample - 1] >= 0f))
                    crossings++;
            }
            var length = Mathf.Max(1, end - start);
            envelope[index] = Mathf.Sqrt((float)(sumSquares / length));
            zeroCrossingRates[index] = crossings / (float)length;
        }
    }

    private static List<int> FindOnsets(float[] envelope)
    {
        var onsets = new List<int>();
        var mean = Mean(envelope);
        var peak = 0f;
        foreach (var value in envelope) peak = Mathf.Max(peak, value);
        var gate = Mathf.Max(.0025f, Mathf.Max(mean * .32f, peak * .08f));
        var minimumRise = Mathf.Max(.0015f, mean * .10f);
        var last = -6;
        for (var index = 2; index < envelope.Length - 1; index++)
        {
            var rise = envelope[index] -
                       (envelope[index - 1] + envelope[index - 2]) * .5f;
            if (envelope[index] < gate || rise < minimumRise ||
                index - last < 5)
                continue;
            onsets.Add(index);
            last = index;
        }
        return onsets;
    }

    private static bool TryScorePattern(BeatPatternData source,
        out PatternScore result)
    {
        result = null;
        if (source == null || source.events == null ||
            source.stepsPerBar < 4 || source.barCount < 1 ||
            source.trackCount < 1)
            return false;

        var steps = Mathf.Clamp(source.stepsPerBar, 4, 64);
        var bars = Mathf.Clamp(source.barCount, 1, 32);
        var tracks = Mathf.Clamp(source.trackCount, 1, 16);
        var occupied = new bool[tracks, bars, steps];
        var velocities = new float[tracks, bars, steps];
        var eventCount = 0;
        foreach (var item in source.events)
        {
            if (item == null || item.track < 0 || item.track >= tracks ||
                item.bar < 0 || item.bar >= bars || item.step < 0 ||
                item.step >= steps)
                continue;
            if (!occupied[item.track, item.bar, item.step]) eventCount++;
            occupied[item.track, item.bar, item.step] = true;
            velocities[item.track, item.bar, item.step] = Mathf.Max(
                velocities[item.track, item.bar, item.step],
                Mathf.Clamp01(item.velocity));
        }
        if (eventCount == 0)
        {
            // Store loops and imported audio can carry an empty grid solely
            // as serialization scaffolding.  It contains no authored rhythm
            // evidence, so scoring it as a real pattern would replace 70-90%
            // of the audible rhythm/structure analysis with zeroes.
            return false;
        }

        var barSimilarity = MeanPatternBarSimilarity(occupied, tracks,
            bars, steps);
        var motifStability = PatternPeriodicity(occupied, tracks, bars,
            steps);
        var densityStability = PatternDensityStability(occupied, tracks,
            bars, steps);
        var roleClarity = InstrumentRoleClarity(occupied, tracks, bars,
            steps, motifStability);
        var anchorStability = AnchorStability(occupied, tracks, bars, steps,
            roleClarity);
        var intervalEntropy = PatternIntervalEntropy(occupied, tracks, bars,
            steps);
        var controlledVariation = ControlledVariationQuality(barSimilarity,
            motifStability);
        var repeatability = SimilarityQuality(barSimilarity);
        var densityControl = PatternDensityControl(occupied, tracks, bars,
            steps);
        var kickSnare = KickSnareRelationship(occupied, tracks, bars, steps,
            intervalEntropy, densityControl);
        var backbeat = RhythmicAnchorQuality(occupied, tracks, bars, steps,
            motifStability, densityControl);
        var syncopation = SyncopationQuality(occupied, tracks, bars, steps,
            anchorStability);

        var onsetEntropy = PatternOnsetEntropy(occupied, tracks, bars, steps,
            motifStability, roleClarity);
        var barInstability = bars <= 1 ? 0f : 1f - barSimilarity;
        var densityInstability = 1f - densityStability;
        var anchorInstability = 1f - anchorStability;
        var overlap = InstrumentOverlap(occupied, tracks, bars, steps);
        var velocityRandomness = VelocityRandomness(occupied, velocities,
            tracks, bars, steps);
        var randomness = onsetEntropy * .20f + intervalEntropy * .15f +
                         barInstability * .25f +
                         densityInstability * .15f +
                         anchorInstability * .25f;
        randomness = Mathf.Clamp01(randomness * .88f + overlap * .08f +
                                   velocityRandomness * .04f);
        // Repeating one randomly generated 16-step bar makes bar instability
        // zero. This floor catches that case by requiring both a reusable
        // motif and a selective rhythmic anchor.
        var structuralDisorder = (1f - motifStability) * .55f +
                                 (1f - anchorStability) * .45f;
        randomness = Mathf.Max(randomness, structuralDisorder);
        var percussionSaturation = PercussionSaturation(occupied, tracks,
            bars, steps);
        randomness = Mathf.Max(randomness,
            Mathf.InverseLerp(.68f, .95f, percussionSaturation) * .88f);

        var groove = 5f + anchorStability * 6f + kickSnare * 5f +
                     backbeat * 4f + densityControl * 4f +
                     repeatability * 3f + syncopation * 3f;
        var structure = repeatability * 6f + motifStability * 5f +
                        controlledVariation * 5f + roleClarity * 5f +
                        SimilarityQuality(barSimilarity) * 4f;

        // Randomness does not replace the explicit global penalty. It also
        // reduces only the two structure-led dimensions whose evidence it
        // invalidates, so clean mastering and sound design remain truthful.
        var structuralPenalty = Mathf.InverseLerp(.35f, .80f, randomness);
        groove *= 1f - structuralPenalty * .28f;
        structure *= 1f - structuralPenalty * .42f;

        var coverage = PatternCoverage(occupied, tracks, bars, steps);
        var arrangement = coverage * 3f + densityStability * 3f +
                          controlledVariation * 5f + roleClarity * 2f +
                          motifStability * 2f;
        if (barSimilarity > .97f)
            arrangement = Mathf.Min(arrangement, 10f);

        result = new PatternScore
        {
            groove = Mathf.Clamp(Mathf.RoundToInt(groove), 0,
                RhythmMaximum),
            structure = Mathf.Clamp(Mathf.RoundToInt(structure), 0,
                PatternStructureMaximum),
            arrangement = Mathf.Clamp(Mathf.RoundToInt(arrangement), 0,
                ArrangementMaximum),
            randomness = Mathf.Clamp01(randomness)
        };
        return true;
    }

    private static float MeanPatternBarSimilarity(bool[,,] pattern,
        int tracks, int bars, int steps)
    {
        if (bars <= 1) return 1f;
        var total = 0f;
        var pairs = 0;
        // Adjacent bars detect instability; 1/2/4-bar offsets also recognize
        // phrases which deliberately alternate before returning to a motif.
        var offsets = new[] { 1, 2, 4 };
        foreach (var offset in offsets)
        {
            if (offset >= bars) continue;
            for (var bar = offset; bar < bars; bar++)
            {
                total += PatternBarSimilarity(pattern, tracks, steps,
                    bar - offset, bar);
                pairs++;
            }
        }
        return pairs > 0 ? total / pairs : 1f;
    }

    private static float PatternBarSimilarity(bool[,,] pattern, int tracks,
        int steps, int firstBar, int secondBar)
    {
        var intersection = 0;
        var union = 0;
        for (var track = 0; track < tracks; track++)
        for (var step = 0; step < steps; step++)
        {
            var first = pattern[track, firstBar, step];
            var second = pattern[track, secondBar, step];
            if (first || second) union++;
            if (first && second) intersection++;
        }
        return union == 0 ? 1f : intersection / (float)union;
    }

    private static float PatternPeriodicity(bool[,,] pattern, int tracks,
        int bars, int steps)
    {
        var weighted = 0f;
        var weight = 0f;
        var candidateLags = new[]
        {
            Mathf.Max(1, steps / 8), Mathf.Max(1, steps / 4),
            Mathf.Max(1, steps / 2)
        };
        for (var track = 0; track < tracks; track++)
        {
            var trackEvents = CountTrackEvents(pattern, track, bars, steps);
            if (trackEvents == 0) continue;
            var best = 0f;
            foreach (var lag in candidateLags)
            {
                var matches = 0;
                var union = 0;
                for (var bar = 0; bar < bars; bar++)
                for (var step = 0; step < steps; step++)
                {
                    var shifted = (step + lag) % steps;
                    var first = pattern[track, bar, step];
                    var second = pattern[track, bar, shifted];
                    if (first || second) union++;
                    if (first && second) matches++;
                }
                if (union > 0) best = Mathf.Max(best,
                    matches / (float)union);
            }
            var trackWeight = Mathf.Sqrt(trackEvents);
            weighted += best * trackWeight;
            weight += trackWeight;
        }
        return weight > 0f ? weighted / weight : 0f;
    }

    private static float PatternDensityStability(bool[,,] pattern,
        int tracks, int bars, int steps)
    {
        if (bars <= 1) return 1f;
        var instability = 0f;
        var activeTracks = 0;
        for (var track = 0; track < tracks; track++)
        {
            var densities = new float[bars];
            var mean = 0f;
            for (var bar = 0; bar < bars; bar++)
            {
                for (var step = 0; step < steps; step++)
                    if (pattern[track, bar, step]) densities[bar]++;
                mean += densities[bar];
            }
            mean /= bars;
            if (mean <= 0f) continue;
            var deviation = StandardDeviation(densities, mean);
            instability += Mathf.Clamp01(deviation /
                Mathf.Max(1f, mean * .75f));
            activeTracks++;
        }
        return activeTracks == 0 ? 0f : 1f - instability / activeTracks;
    }

    private static float PatternDensityControl(bool[,,] pattern, int tracks,
        int bars, int steps)
    {
        var kick = tracks > 0 ? CountTrackEvents(pattern, 0, bars, steps) /
            (float)bars : 0f;
        var snare = tracks > 1 ? CountTrackEvents(pattern, 1, bars, steps) /
            (float)bars : 0f;
        var hat = tracks > 2 ? CountTrackEvents(pattern, 2, bars, steps) /
            (float)bars : 0f;
        var scale = steps / 16f;
        var kickQuality = RangeQuality(kick, .75f * scale, 2f * scale,
            5f * scale, 8f * scale);
        var snareQuality = RangeQuality(snare, .5f * scale, 1.5f * scale,
            3.5f * scale, 7f * scale);
        var hatQuality = RangeQuality(hat, 1.5f * scale, 4f * scale,
            10f * scale, 15.5f * scale);
        var present = (kick > 0f ? 1 : 0) + (snare > 0f ? 1 : 0) +
                      (hat > 0f ? 1 : 0);
        var diversity = present / 3f;
        return Mathf.Clamp01((kickQuality + snareQuality + hatQuality) /
                             3f * (.45f + diversity * .55f));
    }

    private static float InstrumentRoleClarity(bool[,,] pattern, int tracks,
        int bars, int steps, float motifStability)
    {
        var density = PatternDensityControl(pattern, tracks, bars, steps);
        var kickSnareSeparation = 0f;
        if (tracks > 1)
        {
            var collisions = 0;
            var smaller = Mathf.Min(CountTrackEvents(pattern, 0, bars, steps),
                CountTrackEvents(pattern, 1, bars, steps));
            for (var bar = 0; bar < bars; bar++)
            for (var step = 0; step < steps; step++)
                if (pattern[0, bar, step] && pattern[1, bar, step])
                    collisions++;
            kickSnareSeparation = smaller == 0 ? .15f :
                1f - collisions / (float)smaller;
        }
        var overlap = InstrumentOverlap(pattern, tracks, bars, steps);
        var clarity = density * .55f + kickSnareSeparation * .25f +
                      motifStability * .20f;
        clarity *= .35f + motifStability * .65f;
        clarity *= 1f - overlap * .70f;
        return Mathf.Clamp01(clarity);
    }

    private static float AnchorStability(bool[,,] pattern, int tracks,
        int bars, int steps, float roleClarity)
    {
        var coreTracks = Mathf.Min(2, tracks);
        if (coreTracks == 0) return 0f;
        var stablePositions = 0;
        var stableEvents = 0;
        var coreEvents = 0;
        var quarterStable = 0;
        for (var track = 0; track < coreTracks; track++)
        for (var step = 0; step < steps; step++)
        {
            var count = 0;
            for (var bar = 0; bar < bars; bar++)
                if (pattern[track, bar, step]) count++;
            coreEvents += count;
            if (count < Mathf.CeilToInt(bars * .75f)) continue;
            stablePositions++;
            stableEvents += count;
            if (step % Mathf.Max(1, steps / 4) == 0) quarterStable++;
        }
        if (coreEvents == 0 || stablePositions == 0) return 0f;
        var recurrence = stableEvents / (float)coreEvents;
        var scale = steps / 16f;
        var selectivity = RangeQuality(stablePositions, .5f,
            2f * scale, 5f * scale, 8f * scale);
        var quarterSupport = quarterStable / (float)stablePositions;
        return Mathf.Clamp01(recurrence * selectivity *
            (.55f + roleClarity * .25f + quarterSupport * .20f));
    }

    private static float KickSnareRelationship(bool[,,] pattern, int tracks,
        int bars, int steps, float intervalEntropy, float densityControl)
    {
        if (tracks < 2) return 0f;
        var kicks = CountTrackEvents(pattern, 0, bars, steps);
        var snares = CountTrackEvents(pattern, 1, bars, steps);
        if (kicks == 0 || snares == 0) return .08f * densityControl;
        var collisions = 0;
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
            if (pattern[0, bar, step] && pattern[1, bar, step]) collisions++;
        var separation = 1f - collisions /
            (float)Mathf.Max(1, Mathf.Min(kicks, snares));
        var recurrence = (TrackRecurrence(pattern, 0, bars, steps) +
                          TrackRecurrence(pattern, 1, bars, steps)) * .5f;
        var regularity = 1f - intervalEntropy;
        return Mathf.Clamp01(separation * .35f + recurrence * .20f +
                             densityControl * .20f + regularity * .25f);
    }

    private static float RhythmicAnchorQuality(bool[,,] pattern, int tracks,
        int bars, int steps, float motifStability, float densityControl)
    {
        if (tracks < 2) return 0f;
        var snareEvents = CountTrackEvents(pattern, 1, bars, steps);
        if (snareEvents == 0) return 0f;
        var snareRepeat = TrackRecurrence(pattern, 1, bars, steps);
        var snarePerBar = snareEvents / (float)bars;
        var scale = steps / 16f;
        var selective = RangeQuality(snarePerBar, .5f * scale,
            1.5f * scale, 3.5f * scale, 6f * scale);
        return Mathf.Clamp01(snareRepeat * selective *
            (.55f + motifStability * .25f + densityControl * .20f));
    }

    private static float SyncopationQuality(bool[,,] pattern, int tracks,
        int bars, int steps, float anchorStability)
    {
        if (tracks == 0) return 0f;
        var kicks = CountTrackEvents(pattern, 0, bars, steps);
        if (kicks == 0) return 0f;
        var offQuarter = 0;
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
            if (pattern[0, bar, step] &&
                step % Mathf.Max(1, steps / 4) != 0)
                offQuarter++;
        var share = offQuarter / (float)kicks;
        var shaped = share <= .55f
            ? .45f + Mathf.InverseLerp(.08f, .55f, share) * .55f
            : 1f - Mathf.InverseLerp(.55f, .92f, share) * .75f;
        return Mathf.Clamp01(shaped * (.35f + anchorStability * .65f));
    }

    private static float PatternOnsetEntropy(bool[,,] pattern, int tracks,
        int bars, int steps, float motifStability, float roleClarity)
    {
        var histogram = new float[steps];
        var total = 0f;
        for (var track = 0; track < tracks; track++)
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
            if (pattern[track, bar, step])
            {
                histogram[step]++;
                total++;
            }
        var entropy = NormalizedEntropy(histogram, total);
        return Mathf.Clamp01(entropy * (1f - motifStability * .55f) +
                             (1f - roleClarity) * .45f);
    }

    private static float PatternIntervalEntropy(bool[,,] pattern,
        int tracks, int bars, int steps)
    {
        var total = 0f;
        var active = 0;
        for (var track = 0; track < tracks; track++)
        {
            var histogram = new float[steps + 1];
            var intervalCount = 0f;
            for (var bar = 0; bar < bars; bar++)
            {
                var positions = new List<int>();
                for (var step = 0; step < steps; step++)
                    if (pattern[track, bar, step]) positions.Add(step);
                if (positions.Count < 2) continue;
                for (var index = 0; index < positions.Count; index++)
                {
                    var next = positions[(index + 1) % positions.Count];
                    var interval = (next - positions[index] + steps) % steps;
                    if (interval == 0) interval = steps;
                    histogram[interval]++;
                    intervalCount++;
                }
            }
            if (intervalCount <= 0f) continue;
            total += NormalizedEntropy(histogram, intervalCount);
            active++;
        }
        return active == 0 ? 1f : total / active;
    }

    private static float InstrumentOverlap(bool[,,] pattern, int tracks,
        int bars, int steps)
    {
        var activeSteps = 0;
        var activeTrackTotal = 0;
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
        {
            var count = 0;
            for (var track = 0; track < tracks; track++)
                if (pattern[track, bar, step]) count++;
            if (count == 0) continue;
            activeSteps++;
            activeTrackTotal += count;
        }
        if (activeSteps == 0) return 0f;
        var average = activeTrackTotal / (float)activeSteps;
        return Mathf.InverseLerp(1.65f, 2.8f, average);
    }

    private static float VelocityRandomness(bool[,,] pattern,
        float[,,] velocities, int tracks, int bars, int steps)
    {
        if (bars <= 1) return 0f;
        var total = 0f;
        var recurring = 0;
        for (var track = 0; track < tracks; track++)
        for (var step = 0; step < steps; step++)
        {
            var values = new List<float>();
            for (var bar = 0; bar < bars; bar++)
                if (pattern[track, bar, step])
                    values.Add(velocities[track, bar, step]);
            if (values.Count < 2) continue;
            var mean = 0f;
            foreach (var value in values) mean += value;
            mean /= values.Count;
            var variance = 0f;
            foreach (var value in values)
                variance += (value - mean) * (value - mean);
            total += Mathf.Clamp01(Mathf.Sqrt(variance / values.Count) /
                                   .32f);
            recurring++;
        }
        return recurring == 0 ? 0f : total / recurring;
    }

    private static float PatternCoverage(bool[,,] pattern, int tracks,
        int bars, int steps)
    {
        var active = 0;
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
        {
            var any = false;
            for (var track = 0; track < tracks; track++)
                any |= pattern[track, bar, step];
            if (any) active++;
        }
        var ratio = active / (float)Mathf.Max(1, bars * steps);
        if (ratio <= .72f) return Mathf.InverseLerp(.12f, .72f, ratio);
        return 1f - Mathf.InverseLerp(.72f, 1f, ratio) * .35f;
    }

    private static float PercussionSaturation(bool[,,] pattern, int tracks,
        int bars, int steps)
    {
        var percussionTracks = Mathf.Min(3, tracks);
        var events = 0;
        for (var track = 0; track < percussionTracks; track++)
            events += CountTrackEvents(pattern, track, bars, steps);
        return events / (float)Mathf.Max(1,
            percussionTracks * bars * steps);
    }

    private static int CountTrackEvents(bool[,,] pattern, int track,
        int bars, int steps)
    {
        var count = 0;
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
            if (pattern[track, bar, step]) count++;
        return count;
    }

    private static float TrackRecurrence(bool[,,] pattern, int track,
        int bars, int steps)
    {
        if (bars <= 1) return 1f;
        var events = 0;
        var recurrent = 0;
        for (var step = 0; step < steps; step++)
        {
            var count = 0;
            for (var bar = 0; bar < bars; bar++)
                if (pattern[track, bar, step]) count++;
            events += count;
            if (count >= Mathf.CeilToInt(bars * .75f)) recurrent += count;
        }
        return events == 0 ? 0f : recurrent / (float)events;
    }

    private static float ControlledVariationQuality(float similarity,
        float motifStability)
    {
        if (similarity < .30f) return 0f;
        if (similarity < .50f)
            return Mathf.InverseLerp(.30f, .50f, similarity) *
                   .40f * motifStability;
        if (similarity <= .90f)
        {
            var center = 1f - Mathf.Abs(similarity - .72f) / .22f;
            return Mathf.Clamp01((.62f + Mathf.Clamp01(center) * .38f) *
                                 (.45f + motifStability * .55f));
        }
        return Mathf.Lerp(.72f, .20f,
            Mathf.InverseLerp(.90f, 1f, similarity)) *
            (.45f + motifStability * .55f);
    }

    private static float SimilarityQuality(float similarity)
    {
        if (similarity < .30f)
            return Mathf.InverseLerp(0f, .30f, similarity) * .25f;
        if (similarity < .50f)
            return Mathf.Lerp(.25f, .65f,
                Mathf.InverseLerp(.30f, .50f, similarity));
        if (similarity <= .90f) return 1f;
        return Mathf.Lerp(1f, .82f,
            Mathf.InverseLerp(.90f, 1f, similarity));
    }

    private static float RangeQuality(float value, float minimum,
        float idealMinimum, float idealMaximum, float maximum)
    {
        if (value <= minimum || value >= maximum) return 0f;
        if (value < idealMinimum)
            return Mathf.InverseLerp(minimum, idealMinimum, value);
        if (value <= idealMaximum) return 1f;
        return 1f - Mathf.InverseLerp(idealMaximum, maximum, value);
    }

    private static float NormalizedEntropy(float[] histogram, float total)
    {
        if (histogram == null || histogram.Length < 2 || total <= 0f)
            return 0f;
        var entropy = 0f;
        var nonZero = 0;
        foreach (var value in histogram)
        {
            if (value <= 0f) continue;
            nonZero++;
            var probability = value / total;
            entropy -= probability * Mathf.Log(probability);
        }
        if (nonZero <= 1) return 0f;
        return Mathf.Clamp01(entropy / Mathf.Log(nonZero));
    }

    private static int ScoreAudioRhythm(List<int> onsets, float[] envelope,
        float bpm)
    {
        if (onsets.Count < 2 || bpm <= 0f) return 0;
        const float envelopeHopSeconds = .01f;
        var sixteenthSeconds = 60f / Mathf.Clamp(bpm, 35f, 260f) / 4f;
        var alignment = 0f;
        foreach (var onset in onsets)
        {
            var time = onset * envelopeHopSeconds;
            var phase = time % sixteenthSeconds;
            var distance = Mathf.Min(phase, sixteenthSeconds - phase);
            alignment += 1f - Mathf.Clamp01(distance /
                                             (sixteenthSeconds * .5f));
        }
        alignment /= onsets.Count;

        var intervalFit = 0f;
        for (var index = 1; index < onsets.Count; index++)
        {
            var interval = (onsets[index] - onsets[index - 1]) *
                           envelopeHopSeconds;
            var units = interval / sixteenthSeconds;
            intervalFit += 1f - Mathf.Clamp01(Mathf.Abs(units -
                Mathf.Round(units)) / .5f);
        }
        intervalFit /= Mathf.Max(1, onsets.Count - 1);

        // A random sequencer pattern is also perfectly quantized. Reward a
        // readable accent hierarchy so equal-strength clicks cannot farm the
        // whole rhythm category merely by landing on grid cells.
        var totalOnsetEnergy = 0f;
        var quarterBeatEnergy = 0f;
        foreach (var onset in onsets)
        {
            var energy = envelope[Mathf.Clamp(onset, 0,
                envelope.Length - 1)];
            totalOnsetEnergy += energy;
            var time = onset * envelopeHopSeconds;
            var grid = Mathf.RoundToInt(time / sixteenthSeconds);
            if ((grid % 4 + 4) % 4 == 0)
                quarterBeatEnergy += energy;
        }
        var quarterEnergyShare = quarterBeatEnergy /
                                 Mathf.Max(.0001f, totalOnsetEnergy);
        var accentHierarchy = Mathf.InverseLerp(.16f, .48f,
            quarterEnergyShare);

        var duration = Mathf.Max(.01f, envelope.Length *
                                       envelopeHopSeconds);
        var rate = onsets.Count / duration;
        var beatRate = bpm / 60f;
        var densityMinimum = beatRate * 1.25f;
        var densityMaximum = beatRate * 6f;
        var density = rate < densityMinimum
            ? Mathf.Clamp01(rate / densityMinimum)
            : rate <= densityMaximum ? 1f :
                1f - Mathf.InverseLerp(densityMaximum,
                    densityMaximum * 2.5f, rate) * .85f;

        var barSimilarity = AudioBarSimilarity(onsets, envelope.Length *
            envelopeHopSeconds, bpm, out _);
        var repetition = SimilarityQuality(barSimilarity);
        return Mathf.Clamp(Mathf.RoundToInt(alignment * 5f +
            intervalFit * 5f + density * 5f + accentHierarchy * 5f +
            repetition * 10f),
            0, RhythmMaximum);
    }

    private static int ScoreAudioPatternStructure(List<int> onsets,
        float[] envelope, float bpm)
    {
        var similarity = AudioBarSimilarity(onsets, envelope.Length * .01f,
            bpm, out var grid);
        if (grid == null) return Mathf.Clamp(onsets.Count / 2, 0, 8);
        var bars = grid.GetLength(0);
        var steps = grid.GetLength(1);
        var motif = AudioPatternPeriodicity(grid, bars, steps);
        var controlled = ControlledVariationQuality(similarity, motif);
        var density = 0f;
        foreach (var active in grid) if (active) density++;
        density /= Mathf.Max(1, bars * steps);
        var densityQuality = density <= .55f
            ? Mathf.InverseLerp(.06f, .55f, density)
            : 1f - Mathf.InverseLerp(.55f, .95f, density) * .65f;
        return Mathf.Clamp(Mathf.RoundToInt(
            SimilarityQuality(similarity) * 6f + motif * 5f +
            controlled * 5f + SimilarityQuality(similarity) * 4f +
            densityQuality * 5f), 0, PatternStructureMaximum);
    }

    private static float ScoreAudioRandomness(List<int> onsets,
        float[] envelope, float bpm)
    {
        var similarity = AudioBarSimilarity(onsets, envelope.Length * .01f,
            bpm, out var grid);
        if (grid == null || onsets.Count < 3) return 0f;
        var bars = grid.GetLength(0);
        var steps = grid.GetLength(1);
        var motif = AudioPatternPeriodicity(grid, bars, steps);
        var histogram = new float[steps];
        var total = 0f;
        var densities = new float[bars];
        for (var bar = 0; bar < bars; bar++)
        for (var step = 0; step < steps; step++)
            if (grid[bar, step])
            {
                histogram[step]++;
                densities[bar]++;
                total++;
            }
        var onsetEntropy = Mathf.Clamp01(
            NormalizedEntropy(histogram, total) * (1f - motif * .60f));
        var intervalHistogram = new float[steps + 1];
        var intervalTotal = 0f;
        for (var index = 1; index < onsets.Count; index++)
        {
            var seconds = (onsets[index] - onsets[index - 1]) * .01f;
            var sixteenth = 60f / Mathf.Clamp(bpm, 35f, 260f) / 4f;
            var units = Mathf.Clamp(Mathf.RoundToInt(seconds / sixteenth),
                1, steps);
            intervalHistogram[units]++;
            intervalTotal++;
        }
        var intervalEntropy = NormalizedEntropy(intervalHistogram,
            intervalTotal);
        var densityMean = Mean(densities);
        var densityInstability = densityMean <= 0f ? 0f : Mathf.Clamp01(
            StandardDeviation(densities, densityMean) /
            Mathf.Max(1f, densityMean * .75f));
        var barInstability = 1f - similarity;
        var structuralDisorder = (1f - motif) * .60f +
                                 barInstability * .40f;
        var randomness = onsetEntropy * .25f + intervalEntropy * .20f +
                         barInstability * .30f +
                         densityInstability * .25f;
        return Mathf.Clamp01(Mathf.Max(randomness, structuralDisorder));
    }

    private static float AudioBarSimilarity(List<int> onsets,
        float duration, float bpm, out bool[,] grid)
    {
        grid = null;
        if (onsets == null || onsets.Count < 2 || bpm <= 0f) return 0f;
        var barSeconds = 60f / Mathf.Clamp(bpm, 35f, 260f) * 4f;
        var bars = Mathf.Clamp(Mathf.FloorToInt(duration / barSeconds), 1, 8);
        if (bars < 2) return .50f;
        const int steps = 16;
        grid = new bool[bars, steps];
        foreach (var onset in onsets)
        {
            var time = onset * .01f;
            var bar = Mathf.FloorToInt(time / barSeconds);
            if (bar < 0 || bar >= bars) continue;
            var position = (time - bar * barSeconds) / barSeconds;
            var step = Mathf.RoundToInt(position * steps) % steps;
            grid[bar, step] = true;
        }
        var total = 0f;
        var pairs = 0;
        for (var bar = 1; bar < bars; bar++)
        {
            var intersection = 0;
            var union = 0;
            for (var step = 0; step < steps; step++)
            {
                var first = grid[bar - 1, step];
                var second = grid[bar, step];
                if (first || second) union++;
                if (first && second) intersection++;
            }
            total += union == 0 ? 1f : intersection / (float)union;
            pairs++;
        }
        return pairs > 0 ? total / pairs : .50f;
    }

    private static float AudioPatternPeriodicity(bool[,] grid, int bars,
        int steps)
    {
        var best = 0f;
        var lags = new[] { 2, 4, 8 };
        foreach (var lag in lags)
        {
            var intersection = 0;
            var union = 0;
            for (var bar = 0; bar < bars; bar++)
            for (var step = 0; step < steps; step++)
            {
                var first = grid[bar, step];
                var second = grid[bar, (step + lag) % steps];
                if (first || second) union++;
                if (first && second) intersection++;
            }
            if (union > 0) best = Mathf.Max(best,
                intersection / (float)union);
        }
        return best;
    }

    private static int ScoreArrangement(float[] envelope,
        List<int> onsets)
    {
        const int sectionCount = 16;
        var sections = SegmentMeans(envelope, sectionCount);
        var maximum = 0f;
        foreach (var value in sections) maximum = Mathf.Max(maximum, value);
        if (maximum <= 0f) return 0;

        var active = 0;
        foreach (var value in sections)
            if (value >= maximum * .14f) active++;
        var coverageRatio = active / (float)sectionCount;
        var coverage = Mathf.InverseLerp(.25f, .75f, coverageRatio);
        if (coverageRatio > .98f) coverage *= .88f;

        var quarterMeans = SegmentMeans(envelope, 4);
        var quarterMean = Mean(quarterMeans);
        var quarterSpread = StandardDeviation(quarterMeans, quarterMean) /
                            Mathf.Max(.0001f, quarterMean);
        var balance = 1f - Mathf.InverseLerp(.45f, 1.25f,
            quarterSpread);

        var normalizedChange = 0f;
        for (var index = 1; index < sections.Length; index++)
            normalizedChange += Mathf.Abs(sections[index] -
                                          sections[index - 1]);
        normalizedChange /= Mathf.Max(.0001f,
            (sections.Length - 1) * Mean(sections));
        var controlledVariation = normalizedChange <= .28f
            ? Mathf.InverseLerp(.025f, .28f, normalizedChange)
            : 1f - Mathf.InverseLerp(.28f, 1.1f,
                normalizedChange) * .8f;

        var firstHalf = 0f;
        var secondHalf = 0f;
        for (var index = 0; index < sectionCount / 2; index++)
        {
            firstHalf += sections[index];
            secondHalf += sections[index + sectionCount / 2];
        }
        var halfDifference = Mathf.Abs(firstHalf - secondHalf) /
                             Mathf.Max(.0001f, firstHalf + secondHalf);
        var development = halfDifference <= .22f
            ? .35f + Mathf.InverseLerp(0f, .22f, halfDifference) * .65f
            : 1f - Mathf.InverseLerp(.22f, .75f, halfDifference) * .8f;

        var onsetCoverage = Mathf.Clamp01(onsets.Count /
            (float)Mathf.Max(4, sectionCount));
        var score = Mathf.Clamp(Mathf.RoundToInt(coverage * 4f +
            balance * 3f + controlledVariation * 4f +
            development * 3f + onsetCoverage), 0,
            ArrangementMaximum);

        // Compare corresponding slices across four normalized blocks. A
        // perfectly copied short loop remains usable, but cannot be mistaken
        // for a developed arrangement.
        var repeatedDifference = 0f;
        for (var index = 0; index < sectionCount - 4; index++)
            repeatedDifference += Mathf.Abs(sections[index + 4] -
                                             sections[index]);
        repeatedDifference /= Mathf.Max(.0001f,
            (sectionCount - 4) * Mean(sections));
        if (repeatedDifference < .025f) score = Mathf.Min(score, 10);
        else if (repeatedDifference < .06f) score = Mathf.Min(score, 13);
        return score;
    }

    private static int ScoreSoundDesign(float[] envelope, float[] zcr,
        List<int> onsets, float peak, float rms)
    {
        var envelopeMean = Mean(envelope);
        var dynamicVariation = StandardDeviation(envelope, envelopeMean) /
                               Mathf.Max(.0001f, envelopeMean);
        var dynamics = dynamicVariation <= .65f
            ? Mathf.InverseLerp(.05f, .65f, dynamicVariation)
            : 1f - Mathf.InverseLerp(.65f, 2.2f,
                dynamicVariation) * .65f;

        var zcrMean = Mean(zcr);
        var spectralBalance = zcrMean <= .18f
            ? Mathf.InverseLerp(.008f, .18f, zcrMean)
            : 1f - Mathf.InverseLerp(.18f, .55f, zcrMean) * .8f;
        var zcrVariation = StandardDeviation(zcr, zcrMean) /
                           Mathf.Max(.002f, zcrMean);
        var timbralVariation = zcrVariation <= .8f
            ? Mathf.InverseLerp(.04f, .8f, zcrVariation)
            : 1f - Mathf.InverseLerp(.8f, 2.5f,
                zcrVariation) * .65f;

        var crest = peak / Mathf.Max(.0001f, rms);
        var transientClarity = crest <= 5f
            ? Mathf.InverseLerp(1.4f, 5f, crest)
            : 1f - Mathf.InverseLerp(5f, 16f, crest) * .65f;
        var onsetPresence = Mathf.Clamp01(onsets.Count /
            (float)Mathf.Max(6, envelope.Length / 80));

        return Mathf.Clamp(Mathf.RoundToInt(spectralBalance * 4f +
            timbralVariation * 4f + dynamics * 3f +
            transientClarity * 2f + onsetPresence * 2f), 0,
            SoundDesignMaximum);
    }

    private static int ScoreCompatibility(List<AudioAnalysis> analyses)
    {
        // A single layer has no meaningful inter-layer compatibility. Give it
        // only a small neutral value instead of recycling its other scores.
        if (analyses.Count == 1)
            return 3;

        var pairScore = 0f;
        var pairs = 0;
        for (var first = 0; first < analyses.Count; first++)
        for (var second = first + 1; second < analyses.Count; second++)
        {
            var a = analyses[first];
            var b = analyses[second];
            var tempo = TempoCompatibility(a.source.bpm, b.source.bpm);
            var key = KeyCompatibility(a.source.key, b.source.key);
            var energyDifference = Mathf.Abs(a.rms - b.rms) /
                                   Mathf.Max(.001f, Mathf.Max(a.rms, b.rms));
            var energy = 1f - Mathf.InverseLerp(.18f, .85f,
                energyDifference);
            var combinedRms = a.rms + b.rms;
            var layerSpace = 1f - Mathf.InverseLerp(.30f, .70f,
                combinedRms);
            pairScore += tempo * .40f + key * .25f + energy * .20f +
                         layerSpace * .15f;
            pairs++;
        }
        pairScore /= Mathf.Max(1, pairs);
        return Mathf.Clamp(Mathf.RoundToInt(pairScore *
            CompatibilityMaximum), 0,
            CompatibilityMaximum);
    }

    private static float TempoCompatibility(float first, float second)
    {
        if (first <= 0f || second <= 0f) return .55f;
        var difference = Mathf.Min(Mathf.Abs(first - second),
            Mathf.Min(Mathf.Abs(first * 2f - second),
                Mathf.Abs(first - second * 2f)));
        return 1f - Mathf.InverseLerp(2f, 18f, difference);
    }

    private static float KeyCompatibility(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first) ||
            string.IsNullOrWhiteSpace(second))
            return .65f;
        return string.Equals(first.Trim(), second.Trim(),
            StringComparison.OrdinalIgnoreCase) ? 1f : .35f;
    }

    private static int WeightedAverage(List<AudioAnalysis> analyses,
        Func<AudioAnalysis, int> selector, int maximum)
    {
        var total = 0f;
        var weight = 0f;
        foreach (var analysis in analyses)
        {
            total += selector(analysis) * analysis.weight;
            weight += analysis.weight;
        }
        return Mathf.Clamp(Mathf.RoundToInt(total /
            Mathf.Max(.001f, weight)), 0, maximum);
    }

    private static float WeightedAverageFloat(List<AudioAnalysis> analyses,
        Func<AudioAnalysis, float> selector)
    {
        var total = 0f;
        var weight = 0f;
        foreach (var analysis in analyses)
        {
            total += selector(analysis) * analysis.weight;
            weight += analysis.weight;
        }
        return Mathf.Clamp01(total / Mathf.Max(.001f, weight));
    }

    private static float RandomnessPenalty(float randomness)
    {
        if (randomness < .35f) return 0f;
        if (randomness < .50f)
            return Mathf.InverseLerp(.35f, .50f, randomness) * 5f;
        if (randomness < .65f)
            return 5f + Mathf.InverseLerp(.50f, .65f, randomness) * 10f;
        if (randomness < .80f)
            return 15f + Mathf.InverseLerp(.65f, .80f, randomness) * 15f;
        return 30f;
    }

    private static float[] SegmentMeans(float[] values, int segments)
    {
        var result = new float[segments];
        for (var segment = 0; segment < segments; segment++)
        {
            var start = segment * values.Length / segments;
            var end = Mathf.Max(start + 1,
                (segment + 1) * values.Length / segments);
            end = Mathf.Min(end, values.Length);
            var total = 0f;
            for (var index = start; index < end; index++)
                total += values[index];
            result[segment] = total / Mathf.Max(1, end - start);
        }
        return result;
    }

    private static float Mean(float[] values)
    {
        if (values == null || values.Length == 0) return 0f;
        var total = 0f;
        foreach (var value in values) total += value;
        return total / values.Length;
    }

    private static float StandardDeviation(float[] values, float mean)
    {
        if (values == null || values.Length == 0) return 0f;
        var total = 0f;
        foreach (var value in values)
        {
            var difference = value - mean;
            total += difference * difference;
        }
        return Mathf.Sqrt(total / values.Length);
    }
}
