using System;
using System.Collections.Generic;

public static class MusicFileProvenancePolicy
{
    public const string ProducerFeatBeatId = "task_beat_producer_feat_basement_chrome";

    public static List<string> CollectSources(IEnumerable<MusicFileData> files,
        Func<string, MusicFileData> resolve)
    {
        var sources = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<MusicFileData>();
        var pending = new Stack<MusicFileData>();
        if (files != null)
            foreach (var file in files)
                if (file != null) pending.Push(file);
        while (pending.Count > 0)
        {
            var file = pending.Pop();
            if (!visited.Add(file)) continue;
            if (!string.IsNullOrWhiteSpace(file.id)) sources.Add(file.id);
            if (file.sourceFileIds != null)
                foreach (var id in file.sourceFileIds)
                    if (!string.IsNullOrWhiteSpace(id)) sources.Add(id);
            if (file.parentIds == null) continue;
            foreach (var id in file.parentIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                sources.Add(id);
                var parent = resolve?.Invoke(id);
                if (parent != null) pending.Push(parent);
            }
        }
        var result = new List<string>(sources);
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public static bool CanSubmit(bool taskRelease, string requiredBeatId,
        MusicFileData master, Func<string, MusicFileData> resolve)
    {
        if (!taskRelease || string.IsNullOrEmpty(requiredBeatId)) return true;
        return master != null && master.type == MusicFileType.FullMix &&
               CollectSources(new[] { master }, resolve).Contains(requiredBeatId);
    }
}
