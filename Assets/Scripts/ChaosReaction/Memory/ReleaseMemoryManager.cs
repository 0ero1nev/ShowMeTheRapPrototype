using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed class ReleaseMemoryManager
{
    private ReleaseMemoryStoreData store = new ReleaseMemoryStoreData();
    private int recentLimit = 16;

    public ReleaseMemoryStoreData Store => store;

    public void Configure(int limit)
    {
        recentLimit = Math.Max(10, Math.Min(20, limit));
    }

    public void Load(string path)
    {
        store = new ReleaseMemoryStoreData();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try
        {
            var loaded = JsonUtility.FromJson<ReleaseMemoryStoreData>(File.ReadAllText(path));
            if (loaded != null) store = loaded;
            store.recent ??= new List<ReleaseMemoryData>();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Chaos reaction memory load failed: " + exception.Message);
            store = new ReleaseMemoryStoreData();
        }
    }

    public void Save(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, JsonUtility.ToJson(store, true));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Chaos reaction memory save failed: " + exception.Message);
        }
    }

    public void Record(ReleaseReactionProfile profile,
        ChaosAudioFeatureData features, int releaseOrder)
    {
        if (profile == null || string.IsNullOrWhiteSpace(profile.releaseId)) return;
        var memory = new ReleaseMemoryData
        {
            releaseId = profile.releaseId,
            originalTitle = profile.originalTitle,
            displayTitle = profile.displayTitle,
            theme = profile.theme,
            fakeGenre = profile.fakeGenre,
            chaosScore = features?.chaosScore ?? 0f,
            hateScore = profile.hateScore,
            memeScore = profile.memeScore,
            cultScore = profile.cultScore,
            becameMeme = profile.becameMeme,
            becameCult = profile.becameCult,
            memorableElement = profile.memorableElement,
            viralPhrase = profile.viralPhrase,
            commentTemplateIds = CommentTemplateIds(profile),
            commentTexts = CommentTexts(profile),
            releaseOrder = releaseOrder
        };
        store.recent.RemoveAll(item => item.releaseId == memory.releaseId);
        store.recent.Add(memory);
        store.recent = store.recent.OrderBy(item => item.releaseOrder).ToList();
        if (store.recent.Count > recentLimit)
            store.recent.RemoveRange(0, store.recent.Count - recentLimit);
        store.mostMemeRelease = Better(store.mostMemeRelease, memory,
            item => item.memeScore);
        store.mostHatedRelease = Better(store.mostHatedRelease, memory,
            item => item.hateScore);
        store.mostCultRelease = Better(store.mostCultRelease, memory,
            item => item.cultScore);
        store.highestChaosRelease = Better(store.highestChaosRelease, memory,
            item => item.chaosScore);
    }

    public ReleaseMemoryData PreviousRelease() => store.recent == null ||
        store.recent.Count == 0 ? null : store.recent[store.recent.Count - 1];

    public HashSet<string> RecentCommentTemplateIds(int releaseCount = 4)
    {
        return RecentCommentValues(releaseCount,
            item => item.commentTemplateIds);
    }

    public HashSet<string> RecentCommentTexts(int releaseCount = 4)
    {
        return RecentCommentValues(releaseCount, item => item.commentTexts);
    }

    public void RememberCommentSnapshot(ReleaseReactionProfile profile)
    {
        if (profile == null || store.recent == null) return;
        var memory = store.recent.LastOrDefault(item =>
            string.Equals(item.releaseId, profile.releaseId,
                StringComparison.OrdinalIgnoreCase));
        if (memory == null) return;
        memory.commentTemplateIds = CommentTemplateIds(profile);
        memory.commentTexts = CommentTexts(profile);
    }

    public bool HasRecentMemeRelease() => GetRecentMemeRelease() != null;
    public ReleaseMemoryData GetRecentMemeRelease() => store.recent?
        .LastOrDefault(item => item.becameMeme);
    public bool HasCultRelease() => GetCultRelease() != null;
    public ReleaseMemoryData GetCultRelease() => store.mostCultRelease != null &&
        (store.mostCultRelease.becameCult || store.mostCultRelease.cultScore >= 75f)
        ? store.mostCultRelease : null;

    public void Clear()
    {
        store = new ReleaseMemoryStoreData();
    }

    private HashSet<string> RecentCommentValues(int releaseCount,
        Func<ReleaseMemoryData, List<string>> select)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (store.recent == null || store.recent.Count == 0) return result;
        var start = Math.Max(0, store.recent.Count - Math.Max(1, releaseCount));
        for (var index = start; index < store.recent.Count; index++)
        {
            var values = select(store.recent[index]);
            if (values == null) continue;
            foreach (var value in values)
                if (!string.IsNullOrWhiteSpace(value))
                    result.Add(value.Trim());
        }
        return result;
    }

    private static List<string> CommentTemplateIds(
        ReleaseReactionProfile profile)
    {
        return profile.comments == null ? new List<string>() :
            profile.comments.Where(comment => comment != null &&
                    !string.IsNullOrWhiteSpace(comment.templateId))
                .Select(comment => comment.templateId.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> CommentTexts(ReleaseReactionProfile profile)
    {
        return profile.comments == null ? new List<string>() :
            profile.comments.Where(comment => comment != null &&
                    !string.IsNullOrWhiteSpace(comment.text))
                .Select(comment => comment.text.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static ReleaseMemoryData Better(ReleaseMemoryData current,
        ReleaseMemoryData candidate, Func<ReleaseMemoryData, float> score) =>
        current == null || score(candidate) > score(current) ? candidate : current;
}
