using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class MusicDNAValue
{
    public string id;
    public float value;
    public MusicDNAValue Clone() => new MusicDNAValue { id = id, value = value };
}

[Serializable]
public sealed class MusicDNA
{
    // JsonUtility does not serialize dictionaries, so this remains portable
    // across player saves and ScriptableObject assets.
    public List<MusicDNAValue> values = new List<MusicDNAValue>();

    public float Get(string id)
    {
        var item = values?.FirstOrDefault(v => v != null &&
            string.Equals(v.id, id, StringComparison.OrdinalIgnoreCase));
        return item == null ? 0f : item.value;
    }

    public void Set(string id, float value)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        if (values == null) values = new List<MusicDNAValue>();
        var item = values.FirstOrDefault(v => v != null &&
            string.Equals(v.id, id, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            item = new MusicDNAValue { id = id.Trim().ToLowerInvariant() };
            values.Add(item);
        }
        item.value = Mathf.Clamp(value, 0f, 100f);
    }

    public void Add(string id, float delta) => Set(id, Get(id) + delta);
    public void SetDelta(string id, float value)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        if (values == null) values = new List<MusicDNAValue>();
        var item = values.FirstOrDefault(v => v != null &&
            string.Equals(v.id, id, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            item = new MusicDNAValue { id = id.Trim().ToLowerInvariant() };
            values.Add(item);
        }
        item.value = value;
    }
    public MusicDNA Clone()
    {
        var copy = new MusicDNA();
        if (values != null) copy.values.AddRange(values.Where(v => v != null)
            .Select(v => v.Clone()));
        return copy;
    }
}

[Serializable]
public sealed class MixHistoryEvent
{
    public float time;
    public string action;
    public string targetId;
    public float value;
    public MusicDNA dnaDelta = new MusicDNA();
}

[Serializable]
public sealed class SongDNATarget
{
    public string id;
    public float target;
    public float weight = 1f;
    public float tolerance = 25f;
}

[Serializable]
public sealed class SongTaskDNA
{
    public string taskId;
    public string title;
    public float minimumBpm;
    public float maximumBpm;
    public List<SongDNATarget> targets = new List<SongDNATarget>();
}

[Serializable]
public sealed class SongEvaluationResult
{
    public string taskId;
    public float styleMatch;
    public float authenticity;
    public int taskScore;
    public float bpmScore;
    public MusicDNA differences = new MusicDNA();
    public List<string> feedbackKeys = new List<string>();
}

public static class MusicDNASystem
{
    public static void EnsureAssetDNA(MusicFileData file)
    {
        if (file == null) return;
        if (file.musicDNA == null) file.musicDNA = new MusicDNA();
        if (file.musicDNA.values != null && file.musicDNA.values.Count > 0)
        {
            if (file.type == MusicFileType.Vocal)
            {
                if (file.audioDNA == null) file.audioDNA = new MusicDNA();
                if (file.performanceDNA == null) file.performanceDNA = new MusicDNA();
                if (file.lyricsDNA == null) file.lyricsDNA = new MusicDNA();
                if (file.lyricsDNA.values == null || file.lyricsDNA.values.Count == 0)
                    file.lyricsDNA = LyricsDNAAnalyzer.Analyze(
                        string.IsNullOrWhiteSpace(file.lyricTranscript)
                            ? (file.displayName ?? "") + " " +
                              string.Join(" ", file.tags ?? new List<string>())
                            : file.lyricTranscript).dna;
                ComposeVocalDNA(file);
            }
            VibeProfileResolver.RebuildMaterialVibe(file);
            return;
        }
        file.musicDNA.Set("energy", file.energy);
        file.musicDNA.Set("darkness", file.darkness);
        file.musicDNA.Set("aggression", file.aggression);
        file.musicDNA.Set("clarity", file.type == MusicFileType.Vocal ? 75f : 65f);
        foreach (var tag in file.tags ?? new List<string>()) SeedTag(file.musicDNA, tag);
        if (file.type == MusicFileType.Beat)
        {
            file.musicDNA.Set("groove", 72f);
            file.musicDNA.Set("swing", HasTag(file, "boom_bap") ? 80f : 55f);
            file.musicDNA.Set("rawness", HasTag(file, "mastered") ? 45f : 70f);
            file.musicDNA.Set("warmth", HasTag(file, "organic") ? 78f : 58f);
        }
        else if (file.type == MusicFileType.Vocal)
        {
            file.musicDNA.Set("old_school_rap", HasTag(file, "old_school") ? 80f : 45f);
            file.musicDNA.Set("storytelling", 65f);
            file.musicDNA.Set("rawness", 72f);
            if (file.audioDNA == null) file.audioDNA = new MusicDNA();
            if (file.performanceDNA == null) file.performanceDNA = new MusicDNA();
            if (file.lyricsDNA == null) file.lyricsDNA = new MusicDNA();
            if (file.audioDNA.values == null || file.audioDNA.values.Count == 0)
            {
                file.audioDNA.Set("tone_darkness", file.darkness);
                file.audioDNA.Set("rawness", 72f);
                file.audioDNA.Set("clarity", 75f);
            }
            // Store vocals can ship authored tags/transcripts; player vocals
            // overwrite these snapshots with measured and analyzed values.
            if (file.lyricsDNA.values == null || file.lyricsDNA.values.Count == 0)
                file.lyricsDNA = LyricsDNAAnalyzer.Analyze(
                    string.IsNullOrWhiteSpace(file.lyricTranscript)
                        ? (file.displayName ?? "") + " " +
                          string.Join(" ", file.tags ?? new List<string>())
                        : file.lyricTranscript).dna;
            ComposeVocalDNA(file);
        }
        VibeProfileResolver.RebuildMaterialVibe(file);
    }

    public static void ComposeVocalDNA(MusicFileData vocal)
    {
        if (vocal == null) return;
        var parts = new[] { vocal.audioDNA, vocal.performanceDNA, vocal.lyricsDNA };
        var aggregate = vocal.musicDNA ?? new MusicDNA();
        foreach (var part in parts)
            foreach (var trait in part?.values ?? new List<MusicDNAValue>())
            {
                if (trait == null) continue;
                // Each branch owns different traits in normal use. If two
                // branches express one trait, preserve the strongest signal.
                aggregate.Set(trait.id, Mathf.Max(aggregate.Get(trait.id), trait.value));
            }
        vocal.musicDNA = aggregate;
    }

    public static MusicDNA Combine(IReadOnlyList<MusicFileData> files,
        IReadOnlyList<float> influences = null)
    {
        var totals = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        var weights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; files != null && index < files.Count; index++)
        {
            var file = files[index];
            if (file == null) continue;
            EnsureAssetDNA(file);
            var weight = SourceWeight(file.type) * (influences != null &&
                index < influences.Count ? influences[index] : 1f);
            foreach (var gene in file.musicDNA.values ?? new List<MusicDNAValue>())
            {
                if (gene == null || string.IsNullOrWhiteSpace(gene.id)) continue;
                totals[gene.id] = totals.TryGetValue(gene.id, out var total)
                    ? total + gene.value * weight : gene.value * weight;
                weights[gene.id] = weights.TryGetValue(gene.id, out var old)
                    ? old + weight : weight;
            }
        }
        var result = new MusicDNA();
        foreach (var pair in totals) result.Set(pair.Key, pair.Value / weights[pair.Key]);
        return result;
    }

    public static MusicDNA ApplyMixHistory(MusicDNA source,
        IEnumerable<MixHistoryEvent> history, out MusicDNA mixDNA)
    {
        var result = source?.Clone() ?? new MusicDNA();
        mixDNA = new MusicDNA();
        foreach (var entry in history ?? Enumerable.Empty<MixHistoryEvent>())
            foreach (var delta in entry?.dnaDelta?.values ?? new List<MusicDNAValue>())
            {
                result.Add(delta.id, delta.value);
                mixDNA.SetDelta(delta.id, mixDNA.Get(delta.id) + delta.value);
            }
        return result;
    }

    public static MixHistoryEvent Effect(string action, float time = 0f)
    {
        var entry = new MixHistoryEvent { action = action, time = time };
        switch ((action ?? "").Trim().ToLowerInvariant().Replace(' ', '_'))
        {
            case "reverb": case "short_reverb":
                Delta(entry, "space", 20); Delta(entry, "warmth", 10);
                Delta(entry, "clarity", -10); Delta(entry, "intimacy", -15); break;
            case "distortion":
                Delta(entry, "rawness", 25); Delta(entry, "aggression", 10);
                Delta(entry, "clarity", -20); break;
            case "compression": case "light_compression": case "hard_compression":
                Delta(entry, "energy", 10); Delta(entry, "punch", 20);
                Delta(entry, "dynamic_range", -20); break;
            case "vinyl": case "vinyl_effect":
                Delta(entry, "era_90s", 20); Delta(entry, "warmth", 20);
                Delta(entry, "rawness", 15); Delta(entry, "clarity", -5); break;
        }
        return entry;
    }

    private static void Delta(MixHistoryEvent entry, string id, float value) => entry.dnaDelta.SetDelta(id, value);
    private static float SourceWeight(MusicFileType type) => type == MusicFileType.Beat
        ? 1.5f : type == MusicFileType.Vocal ? 1.2f : type == MusicFileType.FullMix ? 1.35f : .8f;
    private static bool HasTag(MusicFileData file, string value) =>
        (file.tags ?? new List<string>()).Any(tag => tag != null &&
            tag.Replace('-', '_').IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0);
    private static void SeedTag(MusicDNA dna, string raw)
    {
        var tag = (raw ?? "").Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
        if (tag.Contains("boom") && tag.Contains("bap")) dna.Set("boom_bap", 80f);
        if (tag.Contains("jazz")) dna.Set("jazz_hiphop", 72f);
        if (tag.Contains("trap")) dna.Set("trap", 75f);
        if (tag.Contains("old_school") || tag.Contains("90s")) dna.Set("era_90s", 85f);
        if (tag.Contains("vinyl")) { dna.Set("warmth", 82f); dna.Set("rawness", 78f); }
    }
}

public static class SongDNAEvaluationPolicy
{
    public static SongEvaluationResult Evaluate(MusicDNA song, float bpm, SongTaskDNA task)
    {
        var result = new SongEvaluationResult { taskId = task?.taskId ?? "" };
        if (song == null || task?.targets == null || task.targets.Count == 0) return result;
        var weighted = 0f; var totalWeight = 0f;
        foreach (var target in task.targets)
        {
            var actual = song.Get(target.id);
            result.differences.SetDelta(target.id, actual - target.target);
            var match = 100f * (1f - Mathf.Clamp01(Mathf.Abs(actual - target.target) /
                Mathf.Max(1f, target.tolerance)));
            var weight = Mathf.Max(.01f, target.weight);
            weighted += match * weight; totalWeight += weight;
        }
        result.styleMatch = weighted / totalWeight;
        result.bpmScore = task.maximumBpm <= task.minimumBpm ? 100f :
            bpm >= task.minimumBpm && bpm <= task.maximumBpm ? 100f :
            Mathf.Clamp(100f - Mathf.Min(Mathf.Abs(bpm - task.minimumBpm),
                Mathf.Abs(bpm - task.maximumBpm)) * 5f, 0f, 100f);
        result.authenticity = Mathf.Clamp(song.Get("rawness") * .30f +
            song.Get("warmth") * .15f + song.Get("swing") * .10f +
            song.Get("authenticity") * .30f + song.Get("introspection") * .15f,
            0f, 100f);
        result.taskScore = Mathf.RoundToInt(result.styleMatch * .65f +
            result.authenticity * .25f + result.bpmScore * .10f);
        if (song.Get("boom_bap") >= 65 && song.Get("rawness") >= 65)
            result.feedbackKeys.Add("drums_alive_real_room");
        if (song.Get("jazz_hiphop") >= 60) result.feedbackKeys.Add("interesting_sample_choice");
        if (task.taskId == "still_alive" && song.Get("trap") >= 60 &&
            song.Get("boom_bap") < 50)
            result.feedbackKeys.Add("wrong_sound_trap");
        if (task.taskId == "dream")
            result.feedbackKeys.Add(song.Get("trap") >= 60
                ? "trap_style_match" : "trap_style_missing");
        if (song.Get("struggle") >= 60 && song.Get("authenticity") >= 60)
            result.feedbackKeys.Add("lived_this");
        if (song.Get("commercial") >= 60 && song.Get("struggle") < 40)
            result.feedbackKeys.Add("technically_good_not_us");
        if (result.feedbackKeys.Count == 0) result.feedbackKeys.Add(
            result.styleMatch >= 70 ? "dna_close" : "dna_needs_focus");
        return result;
    }

    public static string Feedback(SongEvaluationResult result, bool english)
    {
        if (result?.feedbackKeys == null) return "";
        var lines = new List<string>();
        foreach (var key in result.feedbackKeys)
            if (key == "drums_alive_real_room") lines.Add(english
                ? "The drums feel alive. This sounds like something made in a real room."
                : "鼓点是活的。听起来像是在一间真正的房间里做出来的。");
            else if (key == "interesting_sample_choice") lines.Add(english
                ? "The sample choice was interesting. You actually listened to the music."
                : "Sample 选得很有意思。你是真的在听音乐。");
            else if (key == "wrong_sound_trap") lines.Add(english
                ? "It's not bad. But this isn't the sound we were looking for."
                : "不差，但这不是我们要找的声音。");
            else if (key == "trap_style_match") lines.Add(english
                ? "The Trap direction is clear. The Beat and Vocal fit the brief."
                : "Trap 方向很明确，Beat 和 Vocal 都贴合任务要求。");
            else if (key == "trap_style_missing") lines.Add(english
                ? "The Dream is there, but the track still needs a clearer Trap identity."
                : "梦想写进去了，但整首歌还需要更明确的 Trap 风格。");
            else if (key == "lived_this") lines.Add(english
                ? "That's what I wanted. It feels like someone actually lived this."
                : "这就是我想要的。听起来像是真的有人经历过这些。");
            else if (key == "technically_good_not_us") lines.Add(english
                ? "Technically good. But it doesn't sound like us."
                : "技术上不错，但它听起来不像我们。");
            else lines.Add(english ? (result.styleMatch >= 70
                ? "The character is close to the brief." : "The song needs a clearer identity.")
                : (result.styleMatch >= 70 ? "这首歌的性格已经接近任务目标。" : "这首歌还需要更明确的性格。"));
        return string.Join("\n", lines);
    }
}

public static class ChapterOneDNATasks
{
    public static SongTaskDNA ForIndex(int index)
    {
        if (index == 0) return new SongTaskDNA
        {
            taskId = "still_alive", title = "STILL ALIVE", minimumBpm = 85f,
            maximumBpm = 100f, targets = new List<SongDNATarget>
            {
                T("boom_bap",80,1.5f), T("jazz_hiphop",70,1.25f), T("rawness",75,1.2f),
                T("warmth",70,1.1f), T("swing",75,1.1f), T("energy",45,.8f,30),
                T("storytelling",80,1.2f,35), T("struggle",70,1.2f,35),
                T("authenticity",80,1.35f,35), T("introspection",65,.8f,40), T("trap",20,.7f)
            }
        };
        if (index == 1) return new SongTaskDNA
        {
            taskId = "street_story", title = "STREET STORY",
            targets = new List<SongDNATarget>
            {
                T("storytelling",80,1.35f,30),
                T("authenticity",80,1.35f,25),
                T("personal_sample",100,1.8f,10),
                T("rawness",70,1.05f,30),
                T("nostalgia",60,.9f,35)
            }
        };
        if (index == 2) return new SongTaskDNA
        {
            taskId = "dream", title = "DREAM",
            targets = new List<SongDNATarget>
            {
                T("trap",75,1.8f,25)
            }
        };
        return null;
    }
    private static SongDNATarget T(string id, float target, float weight, float tolerance = 25f) =>
        new SongDNATarget { id = id, target = target, weight = weight, tolerance = tolerance };
}
