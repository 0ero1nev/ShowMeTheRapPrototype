using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool chaosReactionMemoryLoaded;

    private static string ChaosReactionMemoryPath() => Path.Combine(
        MusicLibraryDirectory(), "chaos_reaction_memory.json");

    private void PrepareChaosReactionRelease(MusicFileData master)
    {
        if (master == null || master.type != MusicFileType.FullMix ||
            !ShouldUseSpecializedChaosReaction(master))
            return;
        try
        {
            var manager = ChaosReactionManager.Instance;
            if (!chaosReactionMemoryLoaded)
            {
                manager.Memory.Load(ChaosReactionMemoryPath());
                chaosReactionMemoryLoaded = true;
            }
            if (master.reactionProfile == null)
            {
                var features = BuildChaosAudioFeatures(master);
                master.reactionProfile = manager.GenerateReaction(master.id,
                    features, ChaosReactionBaseCommentCount(),
                    UsesEnglishContent(), releaseCount + 1);
                master.CaptureReactionProfile();
                manager.Memory.Save(ChaosReactionMemoryPath());

                // The pre-publish preview is allowed to be conventional. Once
                // the profile exists, rebuild the public artwork from the same
                // theme/mode snapshot and persist its rendered PNG.
                master.albumCover = null;
                if (EnsureMusicFileAlbumCover(master, true) &&
                    master.albumCover != null)
                {
                    ChaosAlbumCoverAdapter.Apply(master.albumCover,
                        master.reactionProfile);
                    CoverService().Get(master.albumCover,
                        MusicLibraryDirectory(),
                        !suppressCareerSaveForTitleReload, true);
                }
                SaveFirstChapterMusicLibrary();
            }
        }
        catch (Exception exception)
        {
            // Reactions are presentation. A malformed optional content pack
            // must never cancel rewards, story checkpoints, or publication.
            Debug.LogWarning("Chaos reaction generation failed: " +
                             exception.Message);
        }
    }

    private ChaosAudioFeatureData BuildChaosAudioFeatures(MusicFileData master)
    {
        var sources = ResolveChaosReactionSources(master);
        var sfxTypes = new List<string>();
        var inherited = new List<string>();
        foreach (var source in sources.Append(master))
        {
            if (source == null) continue;
            AddUnique(inherited, source.tags);
            if (source.genes != null)
                AddUnique(inherited, source.genes.Where(gene => gene != null)
                    .Select(gene => gene.geneId));
            if (source.type == MusicFileType.SFX)
            {
                AddUnique(sfxTypes, source.tags);
                if (source.genes != null)
                    AddUnique(sfxTypes, source.genes.Where(gene => gene != null)
                        .Select(gene => gene.geneId));
                if (!string.IsNullOrWhiteSpace(source.displayName))
                    AddRecognizedSfxName(sfxTypes, source.displayName);
            }
        }
        foreach (var gene in master.genes ?? new List<AudioGene>())
            if (gene != null && IsRecognizedReactionSfx(gene.geneId))
                AddUnique(sfxTypes, new[] { gene.geneId });

        var lowerTraits = inherited.Select(value => value.ToLowerInvariant()).ToList();
        var repetition = lowerTraits.Any(value => value.Contains("stutter") ||
            value.Contains("repeat") || value.Contains("loop")) ? .82f :
            Mathf.Clamp01(master.vocalDensity / 140f);
        var clipping = lowerTraits.Any(value => value.Contains("clip") ||
            value.Contains("overblown")) ? .85f : 0f;
        var distortion = lowerTraits.Any(value => value.Contains("distort") ||
            value.Contains("glitch")) ? .80f : 0f;
        var strange = new List<string>();
        if (currentReleaseOverblown808) strange.Add("broken_808");
        if (master.generation >= 2) strange.Add("multi_generation");
        var measuredVocals = sources.Count(file =>
            file.type == MusicFileType.Vocal || file.type == MusicFileType.Adlib);
        measuredVocals = Mathf.Max(measuredVocals,
            master.vocalEvidence?.takes?.Count ?? 0);
        var measuredBeats = sources.Count(file => file.type == MusicFileType.Beat);
        measuredBeats = Mathf.Max(measuredBeats,
            master.beatProduction?.instrumentalSourceCount ?? 0);
        return new ChaosAudioFeatureData
        {
            chaosScore = Mathf.Clamp(master.chaos, 0f, 100f),
            vocalTrackCount = measuredVocals,
            beatTrackCount = measuredBeats,
            sfxCount = sources.Count(file => file.type == MusicFileType.SFX),
            sfxTypes = sfxTypes,
            dominantGenre = DominantReactionGenre(master),
            clippingAmount = clipping,
            repetitionAmount = repetition,
            distortionAmount = distortion,
            durationSeconds = master.clip == null ? 0f : master.clip.length,
            inheritedTraits = inherited,
            strangeEvents = strange,
            playerSongTitle = master.displayName
        };
    }

    private List<MusicFileData> ResolveChaosReactionSources(MusicFileData master)
    {
        var result = new List<MusicFileData>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in master.sourceFileIds ?? new List<string>())
            if (!string.IsNullOrWhiteSpace(id)) ids.Add(id);
        foreach (var id in master.parentIds ?? new List<string>())
            if (!string.IsNullOrWhiteSpace(id)) ids.Add(id);
        foreach (var gene in master.genes ?? new List<AudioGene>())
            if (gene != null && !string.IsNullOrWhiteSpace(gene.sourceId))
                ids.Add(gene.sourceId);
        foreach (var id in ids)
        {
            var file = FindMusicFile(id);
            if (file != null && file != master && !result.Contains(file))
                result.Add(file);
        }
        return result;
    }

    private static void AddUnique(List<string> target,
        IEnumerable<string> values)
    {
        if (values == null) return;
        foreach (var raw in values)
        {
            var value = (raw ?? "").Trim().ToLowerInvariant();
            if (value.Length > 0 && !target.Exists(existing =>
                    string.Equals(existing, value,
                        StringComparison.OrdinalIgnoreCase)))
                target.Add(value);
        }
    }

    private static void AddRecognizedSfxName(List<string> target,
        string displayName)
    {
        var source = displayName.ToLowerInvariant();
        var keys = new[] { "cat", "dog", "printer", "microwave", "horse",
            "fish", "anime", "windows", "jpeg" };
        foreach (var key in keys)
            if (source.Contains(key)) AddUnique(target, new[] { key });
    }

    private static bool IsRecognizedReactionSfx(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        switch (value.Trim().ToLowerInvariant())
        {
            case "cat": case "dog": case "printer": case "microwave":
            case "horse": case "fish": case "anime": case "windows":
            case "jpeg": return true;
            default: return false;
        }
    }

    private static string DominantReactionGenre(MusicFileData master)
    {
        if (master.tags == null) return "";
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "clean", "loud", "coherent", "chaotic", "overcooked",
              "unstable", "weirdly good", "internet", "glitchy" };
        return master.tags.FirstOrDefault(tag => !string.IsNullOrWhiteSpace(tag) &&
            !ignored.Contains(tag)) ?? "";
    }

    private int ChaosReactionBaseCommentCount()
    {
        var heat = Mathf.Log10(Mathf.Max(10f, plays + fans + 1f));
        return Mathf.Clamp(4 + Mathf.RoundToInt(heat * 2f), 4, 12);
    }

    private bool ShouldUseSpecializedChaosReaction(MusicFileData master)
    {
        if (master == null ||
            !ChaosReactionManager.ShouldUseSpecializedReaction(master.chaos))
            return false;
        var directSourceCount = master.parentIds?.Count ?? 0;
        var insertedSfx = master.tags != null &&
                          master.tags.Contains("inserted-sfx");
        var voiceFxChaos = master.voiceFx?.enabled == true
            ? HyperVocalEffect.ChaosContribution(
                master.voiceFx.textureMacro, hyperVocalChaosWeight)
            : 0f;
        var intentionalExperimentalScore = ExperimentalScoringPolicy.ScoreRelease(
            master.chaos, SongAlteredStateLevel(master), directSourceCount,
            insertedSfx, voiceFxChaos);
        var specializedThreshold = ExperimentalScoringPolicy.Score(
            ChaosReactionManager.MinimumSpecializedReactionChaos);
        return intentionalExperimentalScore >= specializedThreshold;
    }

    private bool TryPopulateChaosReactionComments()
    {
        var selected = SelectedReleaseMusicFile();
        if (!ShouldUseSpecializedChaosReaction(selected))
            return false;
        var profile = selected.reactionProfile;
        if (profile?.comments == null || profile.comments.Count == 0)
            return false;
        var validComments = profile.comments.Where(entry =>
            entry != null && !string.IsNullOrWhiteSpace(entry.text)).ToList();
        if (validComments.Count == 0)
            return false;
        // Older immutable snapshots predate template-id persistence. Remember
        // their visible text when opened so the next release can still avoid
        // repeating those comments.
        ChaosReactionManager.Instance.Memory.RememberCommentSnapshot(profile);
        if (!suppressCareerSaveForTitleReload)
            ChaosReactionManager.Instance.Memory.Save(
                ChaosReactionMemoryPath());
        foreach (var entry in validComments)
        {
            liveCommentAuthors.Add(string.IsNullOrWhiteSpace(entry.username)
                ? "@offline_user" : entry.username);
            liveCommentPersonas.Add(ChaosCommentPersona(entry.archetype));
            liveComments.Add(entry.text.Trim());
            liveCommentReplies.Add("");
            var trace = SpecialEventTrace("ChaosReactionSnapshot", "mix",
                "MusicFileData.reactionProfile.comments");
            trace.releaseId = CurrentReleaseTraceId();
            trace.chosenAccount = liveCommentAuthors[liveCommentAuthors.Count - 1];
            trace.rawTemplate = entry.text.Trim();
            trace.filledText = entry.text.Trim();
            trace.finalText = entry.text.Trim();
            liveCommentTraces.Add(trace);
            occupiedDiscussionFamilies.Add("mix");
            LogReleaseCommentTrace(trace, liveComments.Count - 1);
        }
        releaseCommentFirstVisible = 0;
        commentsScroll = Vector2.zero;
        aiGenerating = false;
        aiCommentStatus = SettingsText(
            $"评论区已加载 {liveComments.Count} 条",
            $"{liveComments.Count} COMMENTS LOADED");
        // An "Ignored" chaos outcome may intentionally create a very small
        // immutable snapshot. Preserve those reactions, then let the ordinary
        // grade-aware pipeline fill the feed up to its existing target.
        return liveComments.Count >= releaseCommentTarget;
    }

    private static CommentPersona ChaosCommentPersona(
        CommentArchetype archetype)
    {
        switch (archetype)
        {
            case CommentArchetype.Hater: return CommentPersona.Hater;
            case CommentArchetype.MusicReview:
            case CommentArchetype.Pretentious: return CommentPersona.RapHead;
            case CommentArchetype.IronicFan:
            case CommentArchetype.CultFan: return CommentPersona.Fan;
            default: return CommentPersona.Casual;
        }
    }

    private static string ReactionDisplayTitle(MusicFileData file) =>
        string.IsNullOrWhiteSpace(file?.reactionProfile?.displayTitle)
            ? file?.displayName : file.reactionProfile.displayTitle;

    private static string ReactionFakeGenre(MusicFileData file) =>
        file?.reactionProfile?.fakeGenre ?? "";
}
