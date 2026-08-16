using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    private void ResetRecordingDna()
    {
        recordingRhythmScore = 0;
        recordingFlowScore = 0;
        recordingTimingScore = 0;
        recordingEnergyScore = 0;
        recordingPronunciationScore = 0;
        recordingEmotionScore = 0;
        recordingLyricsAccuracyScore = 0;
        recordingPerformanceScore = 0;
        recordingLyricsAccuracyAvailable = false;
    }

    private bool UsesFreestyleVocalCalibration()
    {
        return stage == Stage.Freestyle;
    }

    private float VerifiedVoiceRatioForScoring(float clipSeconds,
        float amplitudeActiveSeconds)
    {
        // A Freestyle take naturally contains pauses between four short bars.
        // Compare verified speech with the section that actually contains
        // sustained audio instead of treating every silent second as a miss.
        var evidenceDuration = UsesFreestyleVocalCalibration()
            ? Mathf.Max(.1f, amplitudeActiveSeconds)
            : Mathf.Max(.1f, clipSeconds);
        return Mathf.Clamp01(flowDetectedVoiceSeconds / evidenceDuration);
    }

    private void UpdateRecordingDnaLive()
    {
        recordingRhythmScore = vocalRhythmStabilityScore;
        recordingTimingScore = flowRhythmAttempts > 0
            ? Mathf.Clamp(Mathf.RoundToInt(
                flowTimingQualityTotal / flowRhythmAttempts * 100f), 0, 100)
            : 0;

        // Until the finished clip is available, the level envelope is the
        // honest live proxy. Finalization replaces this with windowed RMS,
        // dynamics and transient analysis from the actual take.
        recordingEnergyScore = Mathf.Clamp(Mathf.RoundToInt(
            vocalClarityScore * .55f + vocalActivityScore * .45f), 0, 100);
        recordingPronunciationScore = vocalClarityScore;
        recordingEmotionScore = Mathf.Clamp(Mathf.RoundToInt(
            recordingEnergyScore * .55f + vocalActivityScore * .45f), 0, 100);
        recordingFlowScore = Mathf.Clamp(Mathf.RoundToInt(
            recordingRhythmScore * .45f + recordingTimingScore * .40f +
            vocalCompletenessScore * .15f), 0, 100);
        recordingPerformanceScore = Mathf.Clamp(Mathf.RoundToInt(
            recordingEnergyScore * .35f + recordingEmotionScore * .25f +
            vocalActivityScore * .20f + vocalCompletenessScore * .20f), 0, 100);
    }

    private void AnalyzeFinishedRecordingDna()
    {
        UpdateRecordingDnaLive();
        if (vocalClip == null || vocalClip.samples <= 0) return;

        var channels = Mathf.Max(1, vocalClip.channels);
        var samples = new float[vocalClip.samples * channels];
        if (!vocalClip.GetData(samples, 0)) return;

        var windowFrames = Mathf.Max(128, vocalClip.frequency / 50); // 20 ms
        var envelope = new List<float>();
        var peak = 0f;
        for (var frameStart = 0; frameStart < vocalClip.samples;
             frameStart += windowFrames)
        {
            var frameEnd = Mathf.Min(vocalClip.samples, frameStart + windowFrames);
            double windowEnergy = 0d;
            var values = 0;
            for (var frame = frameStart; frame < frameEnd; frame++)
            for (var channel = 0; channel < channels; channel++)
            {
                var value = samples[frame * channels + channel];
                var magnitude = Mathf.Abs(value);
                windowEnergy += value * value;
                peak = Mathf.Max(peak, magnitude);
                values++;
            }
            envelope.Add(Mathf.Sqrt((float)(windowEnergy / Mathf.Max(1, values))));
        }

        if (envelope.Count == 0) return;
        var gate = Mathf.Max(.006f, recordingGateThreshold * .75f);
        var sustained = new bool[envelope.Count];
        var runStart = -1;
        for (var index = 0; index <= envelope.Count; index++)
        {
            var aboveGate = index < envelope.Count && envelope[index] >= gate;
            if (aboveGate && runStart < 0) runStart = index;
            if (aboveGate || runStart < 0) continue;
            // Ten 20 ms windows: isolated knocks never become vocal evidence.
            if (index - runStart >= 10)
                for (var mark = runStart; mark < index; mark++)
                    sustained[mark] = true;
            runStart = -1;
        }
        var active = new List<float>();
        for (var index = 0; index < envelope.Count; index++)
            if (sustained[index]) active.Add(envelope[index]);

        var mean = 0f;
        foreach (var value in active) mean += value;
        mean /= Mathf.Max(1, active.Count);
        var sustainedEnergy = 0f;
        foreach (var value in active) sustainedEnergy += value * value;
        var rms = active.Count > 0
            ? Mathf.Sqrt(sustainedEnergy / active.Count)
            : 0f;
        var variance = 0f;
        foreach (var value in active)
            variance += (value - mean) * (value - mean);
        var deviation = Mathf.Sqrt(variance / Mathf.Max(1, active.Count));
        var dynamics = Mathf.Clamp01(deviation / Mathf.Max(.006f, mean) / .85f);

        var onsetWindows = new List<int>();
        var attackTotal = 0f;
        for (var index = 1; index < envelope.Count; index++)
        {
            var rise = envelope[index] - envelope[index - 1];
            if (!sustained[index] || envelope[index] < gate || rise < .004f ||
                envelope[index] < envelope[index - 1] * 1.35f) continue;
            if (onsetWindows.Count > 0 &&
                index - onsetWindows[onsetWindows.Count - 1] < 6) continue;
            onsetWindows.Add(index);
            attackTotal += Mathf.InverseLerp(.004f, .04f, rise);
        }
        var attack = onsetWindows.Count > 0
            ? attackTotal / onsetWindows.Count
            : 0f;
        var burstRate = Mathf.Clamp01(onsetWindows.Count /
                                      Mathf.Max(2f, vocalClip.length * 2.4f));
        var loudness = Mathf.InverseLerp(.004f, .045f, rms);
        var headroom = 1f - Mathf.InverseLerp(.88f, 1f, peak);
        recordingEnergyScore = Mathf.Clamp(Mathf.RoundToInt(
            (loudness * .45f + dynamics * .25f + attack * .20f +
             burstRate * .10f) * 100f * Mathf.Lerp(.72f, 1f, headroom)), 0, 100);
        recordingEmotionScore = Mathf.Clamp(Mathf.RoundToInt(
            (dynamics * .50f + attack * .30f + burstRate * .20f) * 100f), 0, 100);

        var grooveScore = 50f;
        if (onsetWindows.Count >= 4)
        {
            var intervalMean = 0f;
            for (var index = 1; index < onsetWindows.Count; index++)
                intervalMean += onsetWindows[index] - onsetWindows[index - 1];
            intervalMean /= onsetWindows.Count - 1;
            var intervalVariance = 0f;
            for (var index = 1; index < onsetWindows.Count; index++)
            {
                var interval = onsetWindows[index] - onsetWindows[index - 1];
                intervalVariance += (interval - intervalMean) * (interval - intervalMean);
            }
            var intervalCv = Mathf.Sqrt(intervalVariance /
                Mathf.Max(1, onsetWindows.Count - 1)) / Mathf.Max(1f, intervalMean);
            // Some variation creates groove; almost none sounds mechanical,
            // while extreme variation loses the pocket.
            grooveScore = 100f * Mathf.Clamp01(1f -
                Mathf.Abs(intervalCv - .38f) / .55f);
        }

        recordingRhythmScore = Mathf.Clamp(Mathf.RoundToInt(
            vocalRhythmStabilityScore * .70f + grooveScore * .30f), 0, 100);
        recordingPronunciationScore = Mathf.Clamp(Mathf.RoundToInt(
            vocalClarityScore * .72f +
            Mathf.InverseLerp(.10f, .55f, active.Count / (float)envelope.Count) * 28f),
            0, 100);
        UpdateRecordingDnaTextMetrics(grooveScore);
        recordingPerformanceScore = Mathf.Clamp(Mathf.RoundToInt(
            recordingEnergyScore * .30f + recordingEmotionScore * .25f +
            vocalActivityScore * .20f + vocalCompletenessScore * .15f +
            attack * 10f), 0, 100);

        // Final score confidence comes from voice-like audio verified during
        // capture, not merely amplitude. This sharply reduces scores from
        // repeated knocks while leaving sustained rap delivery unchanged.
        var amplitudeActiveSeconds = active.Count /
                                     (float)Mathf.Max(1, envelope.Count) *
                                     vocalClip.length;
        var verifiedVoiceRatio = VerifiedVoiceRatioForScoring(
            vocalClip.length, amplitudeActiveSeconds);
        var voiceEvidence = UsesFreestyleVocalCalibration()
            ? Mathf.InverseLerp(.08f, .42f, verifiedVoiceRatio)
            : Mathf.InverseLerp(.025f, .28f, verifiedVoiceRatio);
        var evidenceScale = UsesFreestyleVocalCalibration()
            ? Mathf.Lerp(.55f, 1f, voiceEvidence)
            : Mathf.Lerp(.18f, 1f, voiceEvidence);
        recordingTimingScore = Mathf.RoundToInt(recordingTimingScore * evidenceScale);
        recordingRhythmScore = Mathf.RoundToInt(recordingRhythmScore * evidenceScale);
        recordingFlowScore = Mathf.RoundToInt(recordingFlowScore * evidenceScale);
        recordingEnergyScore = Mathf.RoundToInt(recordingEnergyScore * evidenceScale);
        recordingPronunciationScore = Mathf.RoundToInt(
            recordingPronunciationScore * evidenceScale);
        recordingEmotionScore = Mathf.RoundToInt(recordingEmotionScore * evidenceScale);
        recordingPerformanceScore = Mathf.RoundToInt(
            recordingPerformanceScore * evidenceScale);
    }

    private void UpdateRecordingDnaTextMetrics(float grooveScore = -1f)
    {
        var reference = lyrics ?? "";
        var actual = transcribedLyrics ?? "";
        recordingLyricsAccuracyAvailable = transcriptionUsesLyricGuide &&
                                           !string.IsNullOrWhiteSpace(reference) &&
                                           !string.IsNullOrWhiteSpace(actual);
        if (recordingLyricsAccuracyAvailable)
            recordingLyricsAccuracyScore = TextSimilarityScore(reference, actual);

        var delivery = grooveScore >= 0f ? grooveScore : recordingRhythmScore;
        var densityScore = 50f;
        if (!string.IsNullOrWhiteSpace(actual) && vocalClip != null && vocalClip.length > .5f)
        {
            var units = CountDeliveryUnits(actual);
            var density = units / Mathf.Max(.5f, vocalClip.length);
            var target = Mathf.Lerp(2.8f, 5.8f,
                Mathf.InverseLerp(75f, 160f, beatBpms[beatIndex]));
            densityScore = 100f * Mathf.Clamp01(1f -
                Mathf.Abs(density - target) / Mathf.Max(2.2f, target));
        }
        recordingFlowScore = Mathf.Clamp(Mathf.RoundToInt(
            recordingTimingScore * .38f + recordingRhythmScore * .27f +
            delivery * .20f + densityScore * .15f), 0, 100);
    }

    private int RecordingDnaOverall()
    {
        var lyricWeight = recordingLyricsAccuracyAvailable ? .10f : 0f;
        var weight = 1f + lyricWeight;
        var sum = recordingTimingScore * .15f + recordingRhythmScore * .15f +
                  recordingFlowScore * .15f + recordingEnergyScore * .08f +
                  recordingPronunciationScore * .12f +
                  recordingPerformanceScore * .06f +
                  recordingEmotionScore * .04f + vocalActivityScore * .14f +
                  vocalCompletenessScore * .11f +
                  recordingLyricsAccuracyScore * lyricWeight;
        var overall = sum / Mathf.Max(.01f, weight);
        if (vocalClip != null && !quietModeTake && !vocalIsFallback)
        {
            var verifiedRatio = Mathf.Clamp01(flowDetectedVoiceSeconds /
                                               Mathf.Max(.1f, vocalClip.length));
            var confidence = Mathf.InverseLerp(.02f, .22f, verifiedRatio);
            overall *= Mathf.Lerp(.25f, 1f, confidence);
        }
        return Mathf.Clamp(Mathf.RoundToInt(overall), 0, 100);
    }

    private static string RecordingDnaGrade(int score)
    {
        if (score >= 92) return "S";
        if (score >= 85) return "A+";
        if (score >= 78) return "A";
        if (score >= 70) return "A-";
        if (score >= 62) return "B+";
        if (score >= 54) return "B";
        if (score >= 45) return "B-";
        if (score >= 35) return "C";
        return "D";
    }

    private static int TextSimilarityScore(string expected, string actual)
    {
        var left = NormalizeScoringText(expected);
        var right = NormalizeScoringText(actual);
        if (left.Length == 0 || right.Length == 0) return 0;
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var column = 0; column <= right.Length; column++) previous[column] = column;
        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var substitution = previous[column - 1] +
                                   (left[row - 1] == right[column - 1] ? 0 : 1);
                current[column] = Math.Min(Math.Min(previous[column] + 1,
                    current[column - 1] + 1), substitution);
            }
            var swap = previous;
            previous = current;
            current = swap;
        }
        var distance = previous[right.Length];
        return Mathf.Clamp(Mathf.RoundToInt((1f -
            distance / (float)Mathf.Max(left.Length, right.Length)) * 100f), 0, 100);
    }

    private static string NormalizeScoringText(string value)
    {
        var builder = new StringBuilder(value == null ? 0 : value.Length);
        foreach (var character in value ?? "")
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private static int CountDeliveryUnits(string value)
    {
        var count = 0;
        var insideLatinWord = false;
        foreach (var character in value ?? "")
        {
            var cjk = character >= 0x3400 && character <= 0x9fff;
            if (cjk) count++;
            var latin = character >= 'A' && character <= 'Z' ||
                        character >= 'a' && character <= 'z';
            if (latin && !insideLatinWord) count++;
            insideLatinWord = latin;
        }
        return count;
    }
}
