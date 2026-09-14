using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Never use the selected master while capturing/analyzing a new take.
    private MusicFileData ReleaseEvidenceMaster => stage == Stage.Release
        ? FindMusicFile(selectedReleaseMusicFileId) : null;
    private string ReleaseTranscript => ReleaseEvidenceMaster != null
        ? VocalEvidenceText(EnsureMusicVocalEvidence(ReleaseEvidenceMaster), true) : transcribedLyrics ?? "";
    private string ReleaseLyricDraft => ReleaseEvidenceMaster != null
        ? ResolveMusicFileLyrics(ReleaseEvidenceMaster, false) : lyrics ?? "";
    private int ReleaseVocalContentMode => ReleaseEvidenceMaster != null
        ? PrimaryVocalTake(EnsureMusicVocalEvidence(ReleaseEvidenceMaster))?.contentMode ?? 0 : vocalContentMode;
    private bool ReleaseUsesRecognizedLyricsOnly => freeSessionMode ||
        ReleaseVocalContentMode == 2;
    private string ReleaseLyricCommentText => ReleaseUsesRecognizedLyricsOnly
        ? ReleaseTranscript ?? ""
        : !string.IsNullOrWhiteSpace(ReleaseTranscript)
            ? ReleaseTranscript : ReleaseLyricDraft ?? "";
    private int ReleaseLyricScore => ReleaseUsesRecognizedLyricsOnly
        ? ScoreSavedLyricText(ReleaseTranscript)
        : ReleaseEvidenceMaster != null
            ? SavedLyricScore(EnsureMusicVocalEvidence(ReleaseEvidenceMaster),
                ReleaseLyricDraft)
            : CurrentLyricDraftScore();

    private int ReleaseCompletedLyricRelevanceScore(MusicFileData master,
        string draft)
    {
        if (!ScoresStandardTaskTheme()) return -1;
        if (master != null &&
            ResolveMusicFileLyricTaskIndex(master) == briefIndex &&
            master.lyricTaskRelevanceScore >= 0)
            return Mathf.Clamp(
                TaskLyricRelevancePolicy.ReconcileSavedCompletedDraftScore(
                    briefIndex, draft, master.lyricTaskRelevanceScore,
                    master.lyricTaskRelevanceScoreVersion),
                0, 100);
        return TaskLyricRelevancePolicy.ScoreCompletedDraft(briefIndex, draft);
    }
    private bool ReleaseLyricScoreAvailable => ReleaseUsesRecognizedLyricsOnly
        ? !string.IsNullOrWhiteSpace(ReleaseTranscript)
        : !string.IsNullOrWhiteSpace(ReleaseLyricDraft) ||
          !string.IsNullOrWhiteSpace(ReleaseTranscript);
    private string ReleaseLyricScoreLabel => string.IsNullOrWhiteSpace(ReleaseTranscript)
        ? SettingsText("词作", "WRITING") : SettingsText("歌词", "LYRICS");

    private static string VocalEvidenceText(MusicVocalEvidence evidence, bool transcript)
        => string.Join("\n", evidence.takes.Where(t => t != null)
            .Select(t => transcript ? t.transcript : t.draft)
            .Where(text => !string.IsNullOrWhiteSpace(text)).Distinct());

    private static MusicVocalTake PrimaryVocalTake(MusicVocalEvidence evidence)
        => evidence.takes.Where(t => t != null).OrderByDescending(t =>
            t.kind == ReleaseVocalEvidence.Usable ? 4 : t.kind == ReleaseVocalEvidence.Fragmented ? 3
            : t.kind == ReleaseVocalEvidence.Quiet || t.kind == ReleaseVocalEvidence.Simulated ? 2 : 0)
            .ThenByDescending(t => t.duration * t.activeRatio).FirstOrDefault();

    private static int SavedLyricScore(MusicVocalEvidence evidence, string draft)
    {
        var scores = evidence.takes.Where(t => t != null && t.lyricScore >= 0 &&
            (!string.IsNullOrWhiteSpace(t.draft) || !string.IsNullOrWhiteSpace(t.transcript)))
            .Select(t => t.lyricScore).ToArray();
        if (scores.Length > 0) return Mathf.Clamp(Mathf.RoundToInt((float)scores.Average()), 0, 100);
        return ScoreSavedLyricText(string.IsNullOrWhiteSpace(draft) ? VocalEvidenceText(evidence, true) : draft);
    }

    // Legacy text has no builder checkpoint. Evaluate only its own structure,
    // rhyme, repetition and coherence, never the currently open task's lyrics.
    private static int ScoreSavedLyricText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var analysis = BossLyricsAnalyzer.Analyze(lines, "");
        var completeness = Mathf.Clamp01(lines.Length / 4f);
        var length = Mathf.Clamp01(NormalizeScoringText(text).Length / 48f);
        return Mathf.Clamp(Mathf.RoundToInt(completeness * 30f + length * 20f +
            analysis.rhymeScore * 25f + (1f - analysis.nonsenseScore) * 15f +
            (1f - analysis.repetitionScore) * 10f), 0, 100);
    }

    private MusicVocalEvidence CaptureVocalEvidence(string sourceId)
    {
        var kind = AnalyzeCurrentVocalTake(out var rms, out var activity);
        var capturedLyricScore = vocalContentMode == 2
            ? string.IsNullOrWhiteSpace(transcribedLyrics)
                ? -1 : ScoreSavedLyricText(transcribedLyrics)
            : string.IsNullOrWhiteSpace(lyrics)
                ? -1 : CurrentLyricDraftScore();
        return new MusicVocalEvidence { version = 1, takes = new List<MusicVocalTake> {
            new MusicVocalTake { sourceId = sourceId, kind = ToReleaseVocalEvidence(kind),
                rms = rms, activeRatio = activity, duration = vocalClip != null ? vocalClip.length : 0,
                measured = true, rhythm = recordingRhythmScore, flow = recordingFlowScore,
                timing = recordingTimingScore, energy = recordingEnergyScore,
                pronunciation = recordingPronunciationScore, emotion = recordingEmotionScore,
                performance = recordingPerformanceScore, overall = RecordingDnaOverall(),
                transcript = transcribedLyrics ?? "", draft = lyrics ?? "", contentMode = vocalContentMode,
                accuracyAvailable = recordingLyricsAccuracyAvailable, accuracy = recordingLyricsAccuracyScore,
                rhymeHits = flowRhymeHits, rhymeAccuracy = flowRhymeAccuracy,
                lyricScore = capturedLyricScore }
        } };
    }

    private MusicVocalEvidence EnsureMusicVocalEvidence(MusicFileData file)
        => ResolveMusicVocalEvidence(file, new HashSet<MusicFileData>());

    private MusicVocalEvidence ResolveMusicVocalEvidence(MusicFileData file, HashSet<MusicFileData> visited)
    {
        if (file == null) return new MusicVocalEvidence { version = 1, unknown = true };
        if (file.vocalEvidence != null && (file.vocalEvidence.version >= 1 ||
            file.vocalEvidence.takes != null && file.vocalEvidence.takes.Count > 0))
        {
            if (file.vocalEvidence.takes == null) file.vocalEvidence.takes = new List<MusicVocalTake>();
            file.vocalEvidence.version = 1;
            return file.vocalEvidence;
        }
        if (!visited.Add(file)) return new MusicVocalEvidence { version = 1, unknown = true };
        var evidence = new MusicVocalEvidence { version = 1 };
        if (file.type == MusicFileType.Vocal || file.type == MusicFileType.Adlib)
        {
            EnsureMusicFileClip(file);
            var kind = AnalyzeVocalAudio(file.clip, file.lyricDraft, false, false,
                -1f, false, out var rms, out var activity);
            evidence.takes.Add(new MusicVocalTake { sourceId = file.id,
                kind = file.clip == null ? ReleaseVocalEvidence.Usable : ToReleaseVocalEvidence(kind),
                rms = rms, activeRatio = activity, duration = file.clip != null ? file.clip.length : 0,
                transcript = file.lyricTranscript ?? "", draft = file.lyricDraft ?? "",
                // No old live metrics exist. Do not turn amplitude into a performance grade.
                lyricScore = ScoreSavedLyricText(!string.IsNullOrWhiteSpace(file.lyricDraft) ? file.lyricDraft : file.lyricTranscript) });
        }
        else if (file.type == MusicFileType.FullMix)
        {
            var ids = (file.parentIds ?? new List<string>()).Concat(file.sourceFileIds ?? new List<string>()).Distinct();
            var resolved = false;
            foreach (var id in ids)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                var parent = FindMusicFile(id);
                if (parent == null || parent == file)
                {
                    // A surviving beat does not prove that a lost source had no vocals.
                    evidence.unknown = true;
                    continue;
                }
                resolved = true;
                MergeVocalEvidence(evidence, ResolveMusicVocalEvidence(parent, visited));
            }
            // Voice genes are supporting provenance for old flattened mixes,
            // never inferred from the master waveform or a notebook alone.
            var voiceGene = file.genes != null && file.genes.Any(g => g != null &&
                (g.geneId == "vocal" || g.geneId == "rap") && g.dominance > 0f);
            if (evidence.takes.Count == 0 && voiceGene)
                evidence.takes.Add(new MusicVocalTake { sourceId = file.id,
                    kind = ReleaseVocalEvidence.Usable, transcript = file.lyricTranscript ?? "",
                    draft = file.lyricDraft ?? "", lyricScore = ScoreSavedLyricText(file.lyricDraft) });
            if (!resolved && !voiceGene) evidence.unknown = true;
        }
        file.vocalEvidence = evidence;
        return evidence;
    }

    private static void MergeVocalEvidence(MusicVocalEvidence target, MusicVocalEvidence source)
    {
        target.unknown |= source.unknown;
        foreach (var take in source.takes)
            if (take != null && !target.takes.Any(t => t.sourceId == take.sourceId)) target.takes.Add(take.Clone());
    }

    private MusicVocalEvidence BuildMixedVocalEvidence(IReadOnlyList<MusicFileData> inputs)
    {
        var evidence = new MusicVocalEvidence { version = 1 };
        foreach (var file in inputs) MergeVocalEvidence(evidence, EnsureMusicVocalEvidence(file));
        return evidence;
    }

    private VocalTakeKind SavedVocalTakeKind(MusicVocalEvidence evidence, out float rms, out float activity)
    {
        var take = PrimaryVocalTake(evidence);
        rms = take?.rms ?? 0f;
        activity = take?.activeRatio ?? 0f;
        if (take == null) return evidence.unknown ? VocalTakeKind.Unknown : VocalTakeKind.Missing;
        switch (take.kind)
        {
            case ReleaseVocalEvidence.Missing: return evidence.unknown ? VocalTakeKind.Unknown : VocalTakeKind.Missing;
            case ReleaseVocalEvidence.Silent: return evidence.unknown ? VocalTakeKind.Unknown : VocalTakeKind.Silent;
            case ReleaseVocalEvidence.Fragmented: return VocalTakeKind.Fragmented;
            case ReleaseVocalEvidence.Simulated: return VocalTakeKind.Simulated;
            case ReleaseVocalEvidence.Quiet: return VocalTakeKind.Quiet;
            default: return string.IsNullOrWhiteSpace(take.draft) && string.IsNullOrWhiteSpace(take.transcript)
                ? VocalTakeKind.Unscripted : VocalTakeKind.Performed;
        }
    }

    private void ApplyReleaseVocalScores(MusicFileData file)
    {
        var take = PrimaryVocalTake(EnsureMusicVocalEvidence(file));
        ResetRecordingDna();
        vocalRhythmStabilityScore = vocalActivityScore = vocalClarityScore = vocalCompletenessScore = 0;
        flowScore = flowRhymeHits = flowRhymeAccuracy = 0;
        if (take == null) return;
        flowRhymeHits = take.rhymeHits;
        flowRhymeAccuracy = take.rhymeAccuracy;
        if (take.measured)
        {
            recordingRhythmScore = take.rhythm; recordingFlowScore = take.flow;
            recordingTimingScore = take.timing; recordingEnergyScore = take.energy;
            recordingPronunciationScore = take.pronunciation; recordingEmotionScore = take.emotion;
            recordingPerformanceScore = take.performance; flowScore = take.overall;
        }
        recordingLyricsAccuracyAvailable = take.accuracyAvailable;
        recordingLyricsAccuracyScore = take.accuracy;
    }

    private bool ReleaseHasMeasuredVocal => ReleaseEvidenceMaster == null ||
        PrimaryVocalTake(EnsureMusicVocalEvidence(ReleaseEvidenceMaster))?.measured == true;

    private VocalProductionScoreData ReleaseAuthoredVocalProduction =>
        ReleaseEvidenceMaster != null
            ? EnsureVocalProductionScore(ReleaseEvidenceMaster) : null;

    private bool ReleaseUsesAuthoredVocalScore => !ReleaseHasMeasuredVocal &&
        ReleaseAuthoredVocalProduction != null &&
        ReleaseAuthoredVocalProduction.vocalSourceCount > 0;

    private string ReleaseVocalScoreHeading => ReleaseUsesAuthoredVocalScore
        ? SettingsText("Vocal 素材评分", "VOCAL ASSET QUALITY")
        : SettingsText("演唱特征评分", "VOCAL PERFORMANCE");

    // Audibility and a lyric sheet do not establish rhythm, timing or delivery.
    // The numeric release outcome may still drive distribution/rewards, but
    // cannot be presented as a complete assessment without these measurements.
    private bool ReleaseOverallGradeAvailable => ReleaseHasMeasuredVocal ||
                                                 ReleaseUsesAuthoredVocalScore;
    private int ReleaseOverallScore => ReleaseOverallGradeAvailable ? rating : -1;
    private string ReleaseOverallGradeNote => ReleaseOverallGradeAvailable ? "" : SettingsText(
        "暂无法评级\n缺少演唱评分记录", "NOT RATED\nVocal scores unavailable");
    private string ReleaseMissingPerformanceHint => ReleaseOverallGradeAvailable ? "" : SettingsText(
        "-- 表示评分记录缺失，并非没有人声；需重新录音并混音保存。",
        "Missing scores, not missing vocals. Re-record, then save a new mix.");
    private string ReleaseOverallPromptEvidence => ReleaseOverallGradeAvailable
        ? SettingsText($"综合评分：{rating}/100", $"Overall rating: {rating}/100")
        : SettingsText("综合评分不可用：缺少演唱评分记录，禁止推断等级或演唱好坏。",
            "Overall rating unavailable: vocal scores were not saved. Do not infer a grade or delivery quality.");

    private int ReleaseDisplayedVocalScore(int index)
    {
        if (index == 6) return ReleaseLyricScoreAvailable ? ReleaseLyricScore : -1;
        if (ReleaseUsesAuthoredVocalScore)
        {
            var production = ReleaseAuthoredVocalProduction;
            var authored = new[]
            {
                production.rhythm, production.beatFit, production.technical,
                production.energy, production.pitch, production.content, 0,
                production.total
            };
            return index >= 0 && index < authored.Length ? authored[index] : -1;
        }
        if (ReleaseEvidenceMaster != null)
        {
            var take = PrimaryVocalTake(EnsureMusicVocalEvidence(ReleaseEvidenceMaster));
            if (take?.measured != true) return -1;
            var saved = new[] { take.rhythm, take.flow, take.timing, take.energy,
                take.pronunciation, take.emotion, 0, take.performance };
            return saved[index];
        }
        var scores = new[] { recordingRhythmScore, recordingFlowScore, recordingTimingScore,
            recordingEnergyScore, recordingPronunciationScore, recordingEmotionScore, 0, recordingPerformanceScore };
        return scores[index];
    }

    private string ReleaseVocalMetricLabel(int index)
    {
        if (ReleaseUsesAuthoredVocalScore)
        {
            var labels = SettingsText(
                "节奏|Beat适配|技术|能量|音准|有效内容|歌词|Vocal总分",
                "RHYTHM|BEAT FIT|TECHNICAL|ENERGY|PITCH|CONTENT|LYRICS|VOCAL TOTAL")
                .Split('|');
            return index >= 0 && index < labels.Length ? labels[index] : "";
        }
        var performanceLabels = new[]
        {
            SettingsText("节奏", "RHYTHM"), SettingsText("FLOW", "FLOW"),
            SettingsText("卡拍", "TIMING"), SettingsText("能量", "ENERGY"),
            SettingsText("咬字", "PRONUNCIATION"), SettingsText("情绪", "EMOTION"),
            ReleaseLyricScoreLabel, SettingsText("表现", "PERFORMANCE")
        };
        return index >= 0 && index < performanceLabels.Length
            ? performanceLabels[index] : "";
    }

    private string UnknownVocalComment(CommentPersona persona)
    {
        switch (persona)
        {
            case CommentPersona.Fan: return SettingsText("先收藏，戴上耳机再听一遍。", "saved it, giving this another listen with headphones");
            case CommentPersona.Hater: return SettingsText("这个版本我还得再消化一下。", "i need a minute with this version");
            case CommentPersona.RapHead: return SettingsText("先听整体，不急着给分轨下结论。", "listening to the whole mix before judging individual parts");
            default: return SettingsText("路过，先放一遍。", "just passing through, giving it a listen");
        }
    }

    private void SyncVocalEvidenceToDescendants(MusicFileData vocal)
    {
        // The asynchronous transcript belongs to this saved take, not whichever
        // song the player happens to have selected when recognition finishes.
        if (vocal.vocalEvidence == null || vocal.vocalEvidence.takes.Count == 0) return;
        var updated = vocal.vocalEvidence.takes[0];
        foreach (var mix in firstChapterMusicLibrary.Concat(new[] { mixAlchemyResult }).Distinct())
        {
            if (mix == null || mix.type != MusicFileType.FullMix) continue;
            var evidence = EnsureMusicVocalEvidence(mix);
            var index = evidence.takes.FindIndex(t => t.sourceId == updated.sourceId);
            if (index < 0) continue;
            evidence.takes[index] = updated.Clone();
            mix.lyricTranscript = VocalEvidenceText(evidence, true);
            mix.lyricDraft = VocalEvidenceText(evidence, false);
        }
    }
}
