using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

public enum ListenerReactionTag
{
    Replay,
    Like,
    ReluctantLike,
    Dislike,
    Confused,
    Weird,
    Emotional,
    Funny,
    Share,
    Curious,
    Hooked,
    Bored,
    Rough,
    Hype,
    LateNight,
    LyricCaught,
    Surprised
}

[Serializable]
public sealed class ListenerReactionEntry
{
    public string id;
    public ListenerReactionTag tag;
    public string identity;
    public string zh;
    public string en;
    public float baseWeight = 1f;
    public bool allowHighGrade = true;
    public bool allowMidGrade = true;
    public bool allowLowGrade = true;
    public bool requireVocal;
    public bool requireBeat;
    public bool rare;
    public string family;
    public bool contrarian;
    public bool lowInformation;
    public bool requireNoVocal;
    public bool requireLyrics;
    public bool technical;
}

/// <summary>
/// Produces ordinary forum reactions from complete authored comments. Song
/// analysis changes reaction probabilities only; it is never rendered as prose.
/// </summary>
public static class ListenerReactionCommentPolicy
{
    public const string ResourcePath = "Data/listener_reaction_comments";
    public const int FamilyLimit = 2;
    public const int MaxTechnicalCommentsPerRelease = 1;

    private static List<ListenerReactionEntry> cachedEntries;

    public static List<CommentReaction> Generate(int count,
        AudiencePerception perception, string grade, bool english, int seed)
    {
        count = Math.Max(0, count);
        var result = new List<CommentReaction>();
        if (count == 0) return result;

        var entries = LoadEntries();
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var familyCounts = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);
        var random = new StableRandom(seed);
        var lowInformationTarget = (int)Math.Ceiling(count * .40f);
        var technicalCount = 0;

        for (var index = 0; index < count; index++)
        {
            var requireLowInformation = index < lowInformationTarget;
            var contrarian = random.NextFloat() < .12f;
            var identity = PickListenerIdentity(perception, random);
            var weights = BuildReactionWeights(perception, grade, identity,
                contrarian);
            ListenerReactionEntry entry = null;
            var selectedWeight = 0f;

            // A selected tag may have exhausted its family. Retry with the tag
            // removed while preserving deterministic weighted selection.
            for (var attempt = 0; attempt < 24 && entry == null; attempt++)
            {
                var tag = PickTag(weights, entries, perception, grade, identity,
                    contrarian, requireLowInformation, usedIds, familyCounts,
                    technicalCount, count, random);
                if (!tag.HasValue) break;
                entry = PickEntry(entries, tag.Value, perception, grade,
                    identity, contrarian, requireLowInformation, usedIds,
                    familyCounts, technicalCount, count, random);
                if (entry == null) weights[tag.Value] = 0f;
                else selectedWeight = weights[tag.Value] * entry.baseWeight *
                    (entry.rare ? .28f : 1f);
            }

            // The authored pool intentionally contains low-information entries
            // for every broad sentiment. This relaxation is only an emergency
            // path for malformed or partially missing resource data.
            if (entry == null && requireLowInformation)
                entry = PickAnyEntry(entries, perception, grade, identity,
                    contrarian, false, usedIds, familyCounts, technicalCount,
                    count, random, out selectedWeight);
            if (entry == null)
                entry = BuiltInFallback(index, english);
            if (entry == null) break;

            usedIds.Add(entry.id);
            var family = string.IsNullOrWhiteSpace(entry.family)
                ? entry.tag.ToString().ToLowerInvariant() : entry.family.Trim();
            familyCounts[family] = familyCounts.TryGetValue(family,
                out var familyCount) ? familyCount + 1 : 1;
            if (entry.technical) technicalCount++;
            var text = english ? entry.en : entry.zh;
            result.Add(new CommentReaction
            {
                text = text,
                identity = identity,
                reactionType = LegacyReactionType(entry.tag),
                lengthBand = LengthBand(text, english),
                listenerReaction = true,
                listenerReactionTag = entry.tag,
                reactionPoolId = entry.id,
                reactionFamily = family,
                reactionWeight = selectedWeight,
                contrarianReaction = contrarian,
                lowInformationReaction = entry.lowInformation,
                technicalReaction = entry.technical
            });
        }

        // Low-information comments should not always occupy the top of the UI.
        for (var index = result.Count - 1; index > 0; index--)
        {
            var swap = random.NextInt(index + 1);
            var value = result[index];
            result[index] = result[swap];
            result[swap] = value;
        }
        return result;
    }

    public static Dictionary<ListenerReactionTag, float> BuildReactionWeights(
        AudiencePerception perception, string grade,
        ListenerIdentityId identity = ListenerIdentityId.RandomScroller,
        bool contrarian = false)
    {
        var weights = Enum.GetValues(typeof(ListenerReactionTag))
            .Cast<ListenerReactionTag>().ToDictionary(tag => tag, tag => 1f);
        var traits = perception?.traits ?? new List<AudiencePerceivedTrait>();

        ApplyTrait(weights, traits, AudienceTraitId.Catchy,
            Bonus(ListenerReactionTag.Replay, 1.25f),
            Bonus(ListenerReactionTag.Hooked, 1.75f),
            Bonus(ListenerReactionTag.Share, .55f),
            Bonus(ListenerReactionTag.Like, .45f),
            Bonus(ListenerReactionTag.Bored, -.60f));
        ApplyTrait(weights, traits, AudienceTraitId.RepetitiveHook,
            Bonus(ListenerReactionTag.Replay, 1.10f),
            Bonus(ListenerReactionTag.Hooked, 1.45f),
            Bonus(ListenerReactionTag.Share, .45f),
            Bonus(ListenerReactionTag.Like, .30f),
            Bonus(ListenerReactionTag.Bored, -.40f));
        ApplyTrait(weights, traits, AudienceTraitId.StrangeVocal,
            Bonus(ListenerReactionTag.Weird, 1.55f),
            Bonus(ListenerReactionTag.Confused, 1.05f),
            Bonus(ListenerReactionTag.Funny, .65f),
            Bonus(ListenerReactionTag.Share, .45f),
            Bonus(ListenerReactionTag.Curious, .55f),
            Bonus(ListenerReactionTag.ReluctantLike, .35f));
        ApplyTrait(weights, traits, AudienceTraitId.DistinctiveSample,
            Bonus(ListenerReactionTag.Weird, .80f),
            Bonus(ListenerReactionTag.Surprised, 1.15f),
            Bonus(ListenerReactionTag.Funny, .40f),
            Bonus(ListenerReactionTag.Share, .45f),
            Bonus(ListenerReactionTag.Curious, .45f));
        ApplyTrait(weights, traits, AudienceTraitId.RawEmotion,
            Bonus(ListenerReactionTag.Emotional, 1.65f),
            Bonus(ListenerReactionTag.LateNight, 1.20f),
            Bonus(ListenerReactionTag.Replay, .40f),
            Bonus(ListenerReactionTag.Like, .30f));
        ApplyTrait(weights, traits, AudienceTraitId.HeavyBass,
            Bonus(ListenerReactionTag.Hype, 1.35f),
            Bonus(ListenerReactionTag.Replay, .50f),
            Bonus(ListenerReactionTag.Like, .35f),
            Bonus(ListenerReactionTag.Funny, .25f));
        ApplyTrait(weights, traits, AudienceTraitId.StrongGroove,
            Bonus(ListenerReactionTag.Hype, 1.25f),
            Bonus(ListenerReactionTag.Replay, .55f),
            Bonus(ListenerReactionTag.Like, .50f));
        ApplyMixProblem(weights, traits, AudienceTraitId.CrowdedMix);
        ApplyMixProblem(weights, traits, AudienceTraitId.OvercompressedMix);
        ApplyMixProblem(weights, traits, AudienceTraitId.VocalBuriedByBass);
        ApplyTrait(weights, traits, AudienceTraitId.ChaoticMix,
            Bonus(ListenerReactionTag.Rough, 1.10f),
            Bonus(ListenerReactionTag.Confused, .80f),
            Bonus(ListenerReactionTag.Weird, .50f),
            Bonus(ListenerReactionTag.Dislike, .45f));
        ApplyTrait(weights, traits, AudienceTraitId.LooseFlow,
            Bonus(ListenerReactionTag.Rough, .65f),
            Bonus(ListenerReactionTag.Confused, .45f),
            Bonus(ListenerReactionTag.Dislike, .25f));
        ApplyTrait(weights, traits, AudienceTraitId.ComplexFlow,
            Bonus(ListenerReactionTag.Hype, .55f),
            Bonus(ListenerReactionTag.Surprised, .45f),
            Bonus(ListenerReactionTag.Replay, .30f));
        ApplyTrait(weights, traits, AudienceTraitId.StrongStory,
            Bonus(ListenerReactionTag.LyricCaught, 1.55f),
            Bonus(ListenerReactionTag.Curious, .70f),
            Bonus(ListenerReactionTag.Emotional, .55f),
            Bonus(ListenerReactionTag.Replay, .35f));

        var hasLyrics = HasLyricSignal(traits);
        if (perception?.hasAudibleVocal != true || !hasLyrics)
            weights[ListenerReactionTag.LyricCaught] = 0f;
        if (perception != null && !perception.hasAudibleVocal)
        {
            weights[ListenerReactionTag.Confused] += 1.4f;
            weights[ListenerReactionTag.Curious] += 1.0f;
            weights[ListenerReactionTag.Bored] += .7f;
        }

        ApplyIdentityModifiers(weights, identity);
        ApplyGradeModifiers(weights, contrarian ? InvertedGrade(grade) : grade);
        foreach (var tag in weights.Keys.ToList())
            weights[tag] = Math.Max(0f, weights[tag]);
        return weights;
    }

    public static bool IsPositiveTag(ListenerReactionTag tag) =>
        tag == ListenerReactionTag.Replay || tag == ListenerReactionTag.Like ||
        tag == ListenerReactionTag.ReluctantLike || tag == ListenerReactionTag.Share ||
        tag == ListenerReactionTag.Hooked || tag == ListenerReactionTag.Hype;

    public static bool IsNegativeTag(ListenerReactionTag tag) =>
        tag == ListenerReactionTag.Dislike || tag == ListenerReactionTag.Bored ||
        tag == ListenerReactionTag.Rough;

    public static List<ListenerReactionEntry> Parse(string csv)
    {
        var result = new List<ListenerReactionEntry>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        var lines = csv.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 1; index < lines.Length; index++)
        {
            var fields = ParseRow(lines[index]);
            if (fields.Count < 7 ||
                !Enum.TryParse(fields[1].Trim(), true,
                    out ListenerReactionTag tag))
                continue;
            var entry = new ListenerReactionEntry
            {
                id = fields[0].Trim(),
                tag = tag,
                identity = fields[2].Trim().ToLowerInvariant(),
                zh = fields[3].Trim(),
                en = fields[4].Trim(),
                baseWeight = Float(fields[5], 1f),
                family = fields[6].Trim(),
                allowHighGrade = Bool(fields, 7, true),
                allowMidGrade = Bool(fields, 8, true),
                allowLowGrade = Bool(fields, 9, true),
                requireVocal = Bool(fields, 10),
                requireBeat = Bool(fields, 11),
                rare = Bool(fields, 12),
                contrarian = Bool(fields, 13),
                lowInformation = Bool(fields, 14),
                requireNoVocal = Bool(fields, 15),
                requireLyrics = Bool(fields, 16),
                technical = Bool(fields, 17)
            };
            if (entry.id.Length > 0 && entry.zh.Length > 0 && entry.en.Length > 0)
                result.Add(entry);
        }
        return result;
    }

    private static List<ListenerReactionEntry> LoadEntries()
    {
        if (cachedEntries != null && cachedEntries.Count > 0)
            return cachedEntries;
        var asset = Resources.Load<TextAsset>(ResourcePath);
        cachedEntries = Parse(asset != null ? asset.text : "");
        if (cachedEntries.Count == 0)
            cachedEntries = Enumerable.Range(0, 17)
                .Select(index => BuiltInFallback(index, false)).ToList();
        return cachedEntries;
    }

    private static ListenerReactionEntry PickAnyEntry(
        List<ListenerReactionEntry> entries, AudiencePerception perception,
        string grade, ListenerIdentityId identity, bool contrarian,
        bool requireLowInformation, HashSet<string> usedIds,
        Dictionary<string, int> familyCounts, int technicalCount, int count,
        StableRandom random, out float selectedWeight)
    {
        var candidates = EligibleEntries(entries, perception, grade, identity,
            contrarian, requireLowInformation, usedIds, familyCounts,
            technicalCount, count).ToList();
        var selected = WeightedEntry(candidates, random);
        selectedWeight = selected?.baseWeight ?? 0f;
        return selected;
    }

    private static ListenerReactionTag? PickTag(
        Dictionary<ListenerReactionTag, float> weights,
        List<ListenerReactionEntry> entries, AudiencePerception perception,
        string grade, ListenerIdentityId identity, bool contrarian,
        bool requireLowInformation, HashSet<string> usedIds,
        Dictionary<string, int> familyCounts, int technicalCount, int count,
        StableRandom random)
    {
        var available = weights.Where(pair => pair.Value > 0f &&
            EligibleEntries(entries, perception, grade, identity, contrarian,
                requireLowInformation, usedIds, familyCounts, technicalCount,
                count).Any(entry => entry.tag == pair.Key)).ToList();
        if (available.Count == 0) return null;
        var total = available.Sum(pair => pair.Value);
        var roll = random.NextFloat() * total;
        foreach (var pair in available)
        {
            roll -= pair.Value;
            if (roll <= 0f) return pair.Key;
        }
        return available[available.Count - 1].Key;
    }

    private static ListenerReactionEntry PickEntry(
        List<ListenerReactionEntry> entries, ListenerReactionTag tag,
        AudiencePerception perception, string grade, ListenerIdentityId identity,
        bool contrarian, bool requireLowInformation, HashSet<string> usedIds,
        Dictionary<string, int> familyCounts, int technicalCount, int count,
        StableRandom random)
    {
        var candidates = EligibleEntries(entries, perception, grade, identity,
            contrarian, requireLowInformation, usedIds, familyCounts,
            technicalCount, count).Where(entry => entry.tag == tag).ToList();
        return WeightedEntry(candidates, random);
    }

    private static IEnumerable<ListenerReactionEntry> EligibleEntries(
        IEnumerable<ListenerReactionEntry> entries, AudiencePerception perception,
        string grade, ListenerIdentityId identity, bool contrarian,
        bool requireLowInformation, HashSet<string> usedIds,
        Dictionary<string, int> familyCounts, int technicalCount, int count)
    {
        var hasVocal = perception?.hasAudibleVocal == true;
        var hasBeat = perception?.hasBeat == true;
        var hasLyrics = HasLyricSignal(perception?.traits);
        var identityName = identity.ToString().ToLowerInvariant();
        foreach (var entry in entries)
        {
            if (entry == null || usedIds.Contains(entry.id) ||
                requireLowInformation && !entry.lowInformation ||
                entry.requireVocal && !hasVocal ||
                entry.requireNoVocal && hasVocal ||
                entry.requireBeat && !hasBeat ||
                entry.requireLyrics && (!hasVocal || !hasLyrics) ||
                entry.contrarian && !contrarian ||
                entry.technical && (count < 6 ||
                    technicalCount >= MaxTechnicalCommentsPerRelease) ||
                !GradeAllowed(entry, grade) ||
                !string.Equals(entry.identity, "any",
                    StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(entry.identity, identityName,
                    StringComparison.OrdinalIgnoreCase))
                continue;
            var family = string.IsNullOrWhiteSpace(entry.family)
                ? entry.tag.ToString() : entry.family;
            if (familyCounts.TryGetValue(family, out var familyCount) &&
                familyCount >= FamilyLimit)
                continue;
            yield return entry;
        }
    }

    private static ListenerReactionEntry WeightedEntry(
        List<ListenerReactionEntry> entries, StableRandom random)
    {
        if (entries == null || entries.Count == 0) return null;
        var total = entries.Sum(entry => Math.Max(.01f, entry.baseWeight) *
            (entry.rare ? .28f : 1f));
        var roll = random.NextFloat() * total;
        foreach (var entry in entries)
        {
            roll -= Math.Max(.01f, entry.baseWeight) * (entry.rare ? .28f : 1f);
            if (roll <= 0f) return entry;
        }
        return entries[entries.Count - 1];
    }

    private static ListenerIdentityId PickListenerIdentity(
        AudiencePerception perception, StableRandom random)
    {
        var identities = new[]
        {
            ListenerIdentityId.RandomScroller, ListenerIdentityId.LoyalFan,
            ListenerIdentityId.LateNightListener, ListenerIdentityId.HookLooper,
            ListenerIdentityId.LyricResonator, ListenerIdentityId.Skeptic,
            ListenerIdentityId.Producer, ListenerIdentityId.FlowWatcher,
            ListenerIdentityId.BarReader
        };
        var weights = new[] { 4.2f, 1.15f, 1.1f, 1f, .9f, 1.1f, .45f, .35f, .35f };
        if (HasTrait(perception?.traits, AudienceTraitId.RawEmotion)) weights[2] += .8f;
        if (HasTrait(perception?.traits, AudienceTraitId.Catchy) ||
            HasTrait(perception?.traits, AudienceTraitId.RepetitiveHook)) weights[3] += .7f;
        if (HasTrait(perception?.traits, AudienceTraitId.StrongStory)) weights[4] += .7f;
        var total = weights.Sum();
        var roll = random.NextFloat() * total;
        for (var index = 0; index < identities.Length; index++)
        {
            roll -= weights[index];
            if (roll <= 0f) return identities[index];
        }
        return ListenerIdentityId.RandomScroller;
    }

    private static void ApplyIdentityModifiers(
        Dictionary<ListenerReactionTag, float> weights,
        ListenerIdentityId identity)
    {
        switch (identity)
        {
            case ListenerIdentityId.RandomScroller:
                Multiply(weights, ListenerReactionTag.Confused, 1.16f);
                Multiply(weights, ListenerReactionTag.Funny, 1.12f);
                Multiply(weights, ListenerReactionTag.Weird, 1.12f);
                break;
            case ListenerIdentityId.LoyalFan:
                Multiply(weights, ListenerReactionTag.Like, 1.22f);
                Multiply(weights, ListenerReactionTag.Replay, 1.16f);
                break;
            case ListenerIdentityId.LateNightListener:
                Multiply(weights, ListenerReactionTag.Emotional, 1.25f);
                Multiply(weights, ListenerReactionTag.LateNight, 1.35f);
                break;
            case ListenerIdentityId.HookLooper:
                Multiply(weights, ListenerReactionTag.Hooked, 1.30f);
                Multiply(weights, ListenerReactionTag.Replay, 1.22f);
                break;
            case ListenerIdentityId.LyricResonator:
            case ListenerIdentityId.BarReader:
                Multiply(weights, ListenerReactionTag.LyricCaught, 1.25f);
                Multiply(weights, ListenerReactionTag.Curious, 1.12f);
                break;
            case ListenerIdentityId.Skeptic:
                Multiply(weights, ListenerReactionTag.Dislike, 1.22f);
                Multiply(weights, ListenerReactionTag.Bored, 1.14f);
                break;
            case ListenerIdentityId.Producer:
                Multiply(weights, ListenerReactionTag.Rough, 1.22f);
                Multiply(weights, ListenerReactionTag.Curious, 1.12f);
                break;
        }
    }

    private static void ApplyGradeModifiers(
        Dictionary<ListenerReactionTag, float> weights, string grade)
    {
        grade = (grade ?? "B").Trim().ToUpperInvariant();
        var positive = grade == "S" || grade == "A" ? 1.58f :
            grade == "B" ? 1.28f : grade == "C" ? .78f : .38f;
        var negative = grade == "S" || grade == "A" ? .58f :
            grade == "B" ? .78f : grade == "C" ? 1.22f : 1.78f;
        var neutral = grade == "C" ? 1.12f : 1f;
        foreach (var tag in weights.Keys.ToList())
            weights[tag] *= IsPositiveTag(tag) ? positive :
                IsNegativeTag(tag) ? negative : neutral;
    }

    private static string InvertedGrade(string grade)
    {
        switch ((grade ?? "B").Trim().ToUpperInvariant())
        {
            case "S":
            case "A": return "D";
            case "D": return "A";
            case "B": return "C";
            case "C": return "B";
            default: return "B";
        }
    }

    private static void ApplyMixProblem(
        Dictionary<ListenerReactionTag, float> weights,
        IEnumerable<AudiencePerceivedTrait> traits, AudienceTraitId id)
    {
        ApplyTrait(weights, traits, id,
            Bonus(ListenerReactionTag.Rough, 1.20f),
            Bonus(ListenerReactionTag.Dislike, .58f),
            Bonus(ListenerReactionTag.Bored, .38f),
            Bonus(ListenerReactionTag.Confused, .28f));
    }

    private static KeyValuePair<ListenerReactionTag, float> Bonus(
        ListenerReactionTag tag, float amount) =>
        new KeyValuePair<ListenerReactionTag, float>(tag, amount);

    private static void ApplyTrait(
        Dictionary<ListenerReactionTag, float> weights,
        IEnumerable<AudiencePerceivedTrait> traits, AudienceTraitId id,
        params KeyValuePair<ListenerReactionTag, float>[] modifiers)
    {
        var trait = traits?.FirstOrDefault(item => item != null && item.id == id);
        if (trait == null) return;
        var scale = Mathf.Clamp01(trait.salience / 100f);
        foreach (var modifier in modifiers)
            weights[modifier.Key] += modifier.Value * scale;
    }

    private static bool HasTrait(IEnumerable<AudiencePerceivedTrait> traits,
        AudienceTraitId id) => traits != null &&
        traits.Any(item => item != null && item.id == id);

    private static bool HasLyricSignal(IEnumerable<AudiencePerceivedTrait> traits) =>
        HasTrait(traits, AudienceTraitId.StrongStory) ||
        HasTrait(traits, AudienceTraitId.ThinStory) ||
        HasTrait(traits, AudienceTraitId.RepetitiveHook);

    private static void Multiply(Dictionary<ListenerReactionTag, float> weights,
        ListenerReactionTag tag, float value) => weights[tag] *= value;

    private static bool GradeAllowed(ListenerReactionEntry entry, string grade)
    {
        grade = (grade ?? "B").Trim().ToUpperInvariant();
        if (grade == "S" || grade == "A") return entry.allowHighGrade;
        if (grade == "D") return entry.allowLowGrade;
        return entry.allowMidGrade;
    }

    private static ReactionType LegacyReactionType(ListenerReactionTag tag)
    {
        switch (tag)
        {
            case ListenerReactionTag.Dislike:
            case ListenerReactionTag.Bored:
            case ListenerReactionTag.Rough: return ReactionType.Critical;
            case ListenerReactionTag.Confused: return ReactionType.Confused;
            case ListenerReactionTag.Funny: return ReactionType.Funny;
            case ListenerReactionTag.Emotional:
            case ListenerReactionTag.LateNight: return ReactionType.Emotional;
            case ListenerReactionTag.Curious:
            case ListenerReactionTag.LyricCaught: return ReactionType.Curious;
            case ListenerReactionTag.Like:
            case ListenerReactionTag.ReluctantLike: return ReactionType.Defensive;
            default: return ReactionType.Shock;
        }
    }

    private static ReleaseAudienceLengthBand LengthBand(string text, bool english)
    {
        var length = string.IsNullOrWhiteSpace(text) ? 0 : english
            ? text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length
            : text.Count(character => !char.IsWhiteSpace(character));
        if (length <= 4) return ReleaseAudienceLengthBand.Micro;
        if (length <= (english ? 9 : 7)) return ReleaseAudienceLengthBand.Short;
        if (length <= (english ? 16 : 15)) return ReleaseAudienceLengthBand.Medium;
        return ReleaseAudienceLengthBand.Long;
    }

    private static ListenerReactionEntry BuiltInFallback(int index, bool english)
    {
        var tags = (ListenerReactionTag[])Enum.GetValues(typeof(ListenerReactionTag));
        var tag = tags[Math.Abs(index) % tags.Length];
        var zh = new[] { "又听了一遍", "有点东西", "好怪 但我没关", "不太行",
            "这啥", "好怪", "谁懂", "笑了", "发群里了", "还有吗",
            "在脑子里了", "先走了", "有点乱", "可以啊", "半夜别放",
            "等下这句", "刚才那下可以" }[Math.Abs(index) % 17];
        var en = new[] { "running it back", "wait this works", "weirdly i stayed",
            "not for me", "what is this", "so weird", "who gets this", "ok lol",
            "sent this to the group", "is there more", "stuck in my head",
            "im out", "kind of messy", "ok go off", "not at this hour",
            "wait that line", "that part got me" }[Math.Abs(index) % 17];
        return new ListenerReactionEntry
        {
            id = "reaction_fallback_" + (index + 1).ToString("00"),
            tag = tag, identity = "any", zh = zh, en = en,
            family = tag.ToString().ToLowerInvariant(),
            lowInformation = true
        };
    }

    private static float Float(string value, float fallback) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture,
            out var parsed) ? parsed : fallback;

    private static bool Bool(IList<string> fields, int index,
        bool fallback = false) => index < fields.Count
        ? bool.TryParse(fields[index].Trim(), out var parsed) ? parsed : fallback
        : fallback;

    private static List<string> ParseRow(string row)
    {
        var fields = new List<string>();
        var current = "";
        var quoted = false;
        for (var index = 0; index < row.Length; index++)
        {
            var character = row[index];
            if (character == '"')
            {
                if (quoted && index + 1 < row.Length && row[index + 1] == '"')
                {
                    current += '"';
                    index++;
                }
                else quoted = !quoted;
            }
            else if (character == ',' && !quoted)
            {
                fields.Add(current);
                current = "";
            }
            else current += character;
        }
        fields.Add(current);
        return fields;
    }

    private sealed class StableRandom
    {
        private uint state;

        public StableRandom(int seed)
        {
            state = unchecked((uint)seed) ^ 0x9E3779B9u;
            if (state == 0u) state = 0xA341316Cu;
        }

        private uint Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        public float NextFloat() => (Next() & 0x00FFFFFFu) / 16777216f;
        public int NextInt(int maximum) => maximum <= 1
            ? 0 : (int)(Next() % (uint)maximum);
    }
}
