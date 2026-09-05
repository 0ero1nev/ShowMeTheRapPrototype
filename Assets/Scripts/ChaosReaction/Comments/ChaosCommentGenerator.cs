using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed class ChaosCommentGenerator
{
    private readonly ChaosReactionConfig config;
    private readonly CommentTemplateDatabase database;
    private readonly bool english;

    public ChaosCommentGenerator(ChaosReactionConfig config,
        CommentTemplateDatabase database, bool english)
    {
        this.config = config;
        this.database = database;
        this.english = english;
    }

    public List<CommentEntry> Generate(ReleaseReactionProfile profile,
        ChaosAudioFeatureData features, ReleaseMemoryData previous,
        int baseCommentCount, ReactionRandomContext random,
        ISet<string> recentTemplateIds = null,
        ISet<string> recentCommentTexts = null)
    {
        var modifier = config.ForOutcome(profile.outcome);
        var multiplier = modifier?.commentMultiplier ?? 1f;
        var count = Math.Max(config.minimumComments, Math.Min(config.maximumComments,
            (int)Math.Round(Math.Max(1, baseCommentCount) * multiplier)));
        var level = config.ForLevel(profile.chaosLevel);
        var featureChance = Lerp(config.featureCommentChanceMin,
            config.featureCommentChanceMax, (int)profile.chaosLevel / 5f);
        var themeChance = profile.theme == ReleaseTheme.None ? 0f :
            random.Range(level.themeReferenceMin, level.themeReferenceMax);
        var callbackChance = previous == null ? 0f : random.Range(
            config.callbackChanceMin, config.callbackChanceMax);
        var callbackBudget = previous == null ? 0 : Math.Max(1,
            (int)Math.Round(count * callbackChance));
        var themeBudget = (int)Math.Round(count * themeChance);
        var featureBudget = (int)Math.Round(count * featureChance);
        var comments = new List<CommentEntry>();
        var usedTemplates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < count; index++)
        {
            var makeCallback = callbackBudget > 0 && random.Chance(.62f);
            var archetype = makeCallback ? CommentArchetype.Callback :
                PickArchetype(profile, modifier, random);
            var candidates = database.Candidates(archetype, features, profile);
            if (makeCallback)
            {
                candidates = candidates.Where(template =>
                    CallbackHasRequiredHistory(template, previous)).ToList();
                if (candidates.Count == 0)
                {
                    makeCallback = false;
                    archetype = PickArchetype(profile, modifier, random);
                    candidates = database.Candidates(archetype, features,
                        profile);
                }
            }
            if (candidates.Count == 0)
                candidates = database.Candidates(CommentArchetype.Confused,
                    features, profile);

            var preferFeature = featureBudget > 0;
            var preferTheme = themeBudget > 0;
            var filtered = FilterCandidates(candidates, usedTemplates,
                recentTemplateIds, recentCommentTexts, preferFeature,
                preferTheme, true);
            if (filtered.Count == 0 && preferFeature)
                filtered = FilterCandidates(candidates, usedTemplates,
                    recentTemplateIds, recentCommentTexts, true, false, true);
            if (filtered.Count == 0 && preferTheme)
                filtered = FilterCandidates(candidates, usedTemplates,
                    recentTemplateIds, recentCommentTexts, false, true, true);
            if (filtered.Count == 0)
                filtered = FilterCandidates(candidates, usedTemplates,
                    recentTemplateIds, recentCommentTexts, false, false, true);
            // A recent template may be reused only after the current
            // archetype has exhausted every fresh compatible alternative.
            if (filtered.Count == 0)
                filtered = FilterCandidates(candidates, usedTemplates,
                    recentTemplateIds, recentCommentTexts, preferFeature,
                    preferTheme, false);
            if (filtered.Count == 0)
                filtered = FilterCandidates(candidates, usedTemplates,
                    recentTemplateIds, recentCommentTexts, false, false, false);
            if (filtered.Count == 0) filtered = candidates;

            var template = PickTemplate(filtered, random);
            if (template == null) continue;
            usedTemplates.Add(template.id);
            if (HasFeatureRequirement(template.requirements)) featureBudget--;
            if (HasThemeRequirement(template.requirements)) themeBudget--;
            if (makeCallback) callbackBudget--;
            var id = profile.releaseId + "_comment_" + index.ToString("00",
                CultureInfo.InvariantCulture);
            var entry = new CommentEntry
            {
                id = id,
                templateId = template.id,
                archetype = archetype,
                username = Username(index, random),
                text = Expand(template.text, profile, features, previous, random),
                likeRatio = random.Range(.05f, .98f),
                referencedFeature = ReferencedFeature(template.requirements),
                isCallback = makeCallback
            };
            comments.Add(entry);
        }

        if (level.threadChance > 0f && comments.Count > 0 &&
            random.Chance(level.threadChance))
            AddThread(comments, profile, features, previous, random,
                recentTemplateIds, recentCommentTexts);
        return comments;
    }

    private static List<ChaosCommentTemplate> FilterCandidates(
        IEnumerable<ChaosCommentTemplate> candidates,
        ISet<string> usedTemplateIds, ISet<string> recentTemplateIds,
        ISet<string> recentCommentTexts, bool requireFeature,
        bool requireTheme, bool avoidRecent)
    {
        return candidates.Where(template =>
            !usedTemplateIds.Contains(template.id) &&
            (!requireFeature || HasFeatureRequirement(template.requirements)) &&
            (!requireTheme || HasThemeRequirement(template.requirements)) &&
            (!avoidRecent || !WasRecentlyUsed(template, recentTemplateIds,
                recentCommentTexts))).ToList();
    }

    private static bool WasRecentlyUsed(ChaosCommentTemplate template,
        ISet<string> recentTemplateIds, ISet<string> recentCommentTexts)
    {
        if (template == null) return false;
        if (recentTemplateIds != null &&
            recentTemplateIds.Contains(template.id)) return true;
        if (recentCommentTexts == null || string.IsNullOrWhiteSpace(template.text))
            return false;
        var text = template.text.Trim();
        return recentCommentTexts.Any(recent => string.Equals(
            recent?.Trim(), text, StringComparison.OrdinalIgnoreCase));
    }

    private static bool CallbackHasRequiredHistory(
        ChaosCommentTemplate template, ReleaseMemoryData previous)
    {
        if (template == null || previous == null) return false;
        var text = template.text ?? "";
        if (text.Contains("{fakeGenre}") &&
            string.IsNullOrWhiteSpace(previous.fakeGenre)) return false;
        if (text.Contains("{viralPhrase}") &&
            string.IsNullOrWhiteSpace(previous.viralPhrase)) return false;
        if (text.Contains("{previousSong}") &&
            string.IsNullOrWhiteSpace(previous.displayTitle)) return false;
        return true;
    }

    private CommentArchetype PickArchetype(ReleaseReactionProfile profile,
        OutcomeModifier modifier, ReactionRandomContext random)
    {
        var id = random.PickWeighted(config.ArchetypeWeights(profile.chaosLevel),
            weight => ModifierFor(modifier, weight.id));
        return Enum.TryParse(id, true, out CommentArchetype result)
            ? result : CommentArchetype.Confused;
    }

    private static float ModifierFor(OutcomeModifier modifier, string id)
    {
        var item = modifier?.archetypeMultipliers?.Find(weight =>
            string.Equals(weight.id, id, StringComparison.OrdinalIgnoreCase));
        return item?.weight ?? 1f;
    }

    private static ChaosCommentTemplate PickTemplate(
        IReadOnlyList<ChaosCommentTemplate> candidates,
        ReactionRandomContext random)
    {
        if (candidates == null || candidates.Count == 0) return null;
        var weights = candidates.Select(item => new NamedWeight
            { id = item.id, weight = Math.Max(.01f, item.weight) }).ToList();
        var id = random.PickWeighted(weights);
        return candidates.First(item => item.id == id);
    }

    private string Username(int index, ReactionRandomContext random)
    {
        if (database.data.usernames == null || database.data.usernames.Count == 0)
            return "@offline_" + (index + 1);
        var offset = random.Range(0, database.data.usernames.Count);
        return database.data.usernames[(index + offset) % database.data.usernames.Count];
    }

    private void AddThread(List<CommentEntry> comments,
        ReleaseReactionProfile profile, ChaosAudioFeatureData features,
        ReleaseMemoryData previous, ReactionRandomContext random,
        ISet<string> recentTemplateIds, ISet<string> recentCommentTexts)
    {
        var templates = database.ThreadCandidates(features, profile);
        if (templates.Count == 0) return;
        var fresh = templates.Where(template =>
            (recentTemplateIds == null ||
             !recentTemplateIds.Contains("thread:" + template.id)) &&
            (recentCommentTexts == null ||
             !recentCommentTexts.Any(text => string.Equals(text?.Trim(),
                 template.root?.Trim(), StringComparison.OrdinalIgnoreCase))))
            .ToList();
        var thread = random.Pick(fresh.Count > 0 ? fresh : templates);
        var rootIndex = random.Range(0, comments.Count);
        var root = comments[rootIndex];
        root.templateId = "thread:" + thread.id;
        root.text = Expand(thread.root, profile, features, previous, random);
        root.replies.Clear();
        for (var index = 0; index < thread.replies.Count; index++)
        {
            root.replies.Add(new CommentEntry
            {
                id = root.id + "_reply_" + index,
                archetype = index % 2 == 0
                    ? CommentArchetype.ArgumentStarter : CommentArchetype.Confused,
                username = Username(rootIndex + index + 1, random),
                text = Expand(thread.replies[index], profile, features,
                    previous, random),
                likeRatio = random.Range(.08f, .92f),
                isReply = true,
                parentId = root.id
            });
        }
    }

    private string Expand(string text, ReleaseReactionProfile profile,
        ChaosAudioFeatureData features, ReleaseMemoryData previous,
        ReactionRandomContext random)
    {
        var sfx = features.sfxTypes != null && features.sfxTypes.Count > 0
            ? random.Pick(features.sfxTypes) : english ? "sound" : "声音";
        var timestamp = Timestamp(features.durationSeconds, random);
        return (text ?? "")
            .Replace("{timestamp}", timestamp)
            .Replace("{theme}", ThemeLabel(profile.theme))
            .Replace("{fakeGenre}", previous?.fakeGenre ?? profile.fakeGenre ?? "")
            .Replace("{songTitle}", profile.displayTitle ?? profile.originalTitle ?? "")
            .Replace("{sfx}", sfx)
            .Replace("{repeatCount}", Math.Max(3,
                (int)Math.Round(3 + features.repetitionAmount * 14)).ToString())
            .Replace("{previousSong}", previous?.displayTitle ?? "that song")
            .Replace("{viralPhrase}", previous?.viralPhrase ?? profile.viralPhrase ?? "that part")
            .Trim();
    }

    private string ThemeLabel(ReleaseTheme theme)
    {
        if (english) return theme.ToString().ToLowerInvariant();
        return theme switch
        {
            ReleaseTheme.Cat => "猫",
            ReleaseTheme.Dog => "狗",
            ReleaseTheme.Printer => "打印机",
            ReleaseTheme.Microwave => "微波炉",
            ReleaseTheme.Horse => "马",
            ReleaseTheme.Fish => "鱼",
            ReleaseTheme.Anime => "二次元",
            ReleaseTheme.Windows => "Windows",
            ReleaseTheme.JPEG => "糊图",
            ReleaseTheme.StockPhoto => "素材图",
            ReleaseTheme.Office => "办公室",
            _ => theme.ToString()
        };
    }

    private static string Timestamp(float duration, ReactionRandomContext random)
    {
        var safeDuration = Math.Max(12f, duration > 0f ? duration : 75f);
        var seconds = random.Range(6, Math.Max(7, (int)safeDuration));
        return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" +
               (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    private static bool HasFeatureRequirement(List<string> requirements) =>
        requirements != null && requirements.Exists(value =>
            value.StartsWith("sfx:", StringComparison.OrdinalIgnoreCase) ||
            value == "repetition" || value == "many_voices" || value == "clipping");

    private static bool HasThemeRequirement(List<string> requirements) =>
        requirements != null && requirements.Exists(value =>
            value.StartsWith("theme:", StringComparison.OrdinalIgnoreCase));

    private static string ReferencedFeature(List<string> requirements)
    {
        if (requirements == null) return "";
        return requirements.Find(value =>
            value.StartsWith("sfx:", StringComparison.OrdinalIgnoreCase) ||
            value == "repetition" || value == "many_voices" || value == "clipping") ?? "";
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) *
        Math.Max(0f, Math.Min(1f, t));
}
