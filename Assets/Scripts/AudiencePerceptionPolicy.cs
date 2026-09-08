using System;
using System.Collections.Generic;
using System.Linq;

public enum AudienceTraitId
{
    RawEmotion,
    ThinStory,
    RepetitiveHook,
    HeavyBass,
    VocalBuriedByBass,
    ComplexFlow,
    LooseFlow,
    StrangeVocal,
    OvercompressedMix,
    ChaoticMix,
    Catchy,
    StrongGroove,
    StrongStory,
    DistinctiveSample,
    MissingVocal,
    SparseArrangement,
    BeatOnly,
    EmptyRecording,
    CrowdedMix
}

public enum AudienceReactionType
{
    Confused,
    Surprised,
    Impressed,
    Laughing,
    Addicted,
    Defensive,
    Critical,
    Curious
}

public enum AudienceCommentCategory
{
    LyricRelationship,
    EmotionalReaction,
    SoundMoment,
    CommunityInteraction,
    ProductionAnalysis
}

public enum AudienceReactionMotivation
{
    QuoteLyric,
    InterpretLyric,
    ProjectSelf,
    ShareFeeling,
    ReplayMoment,
    AskCommunity,
    DefendArtist,
    DismissSong,
    MakeJoke,
    ReplaySong,
    ExplainProduction
}

public enum ListenerIdentityId
{
    LyricResonator,
    BarReader,
    LateNightListener,
    RandomScroller,
    Producer,
    FlowWatcher,
    HookLooper,
    LoyalFan,
    Skeptic
}

[Serializable]
public sealed class AudiencePerceptionInput
{
    public bool english;
    public float emotion;
    public float story;
    public float repetition;
    public float bass;
    public float vocalPresence;
    public float flow;
    public float pitchVariation;
    public float compression;
    public float chaos;
    public float dynamicRange;
    public float arrangementDensity;
    public bool actualMaskingDetected;
    public float catchy;
    public float groove;
    public float samplePresence;
    public float explicitMomentSeconds = -1f;
    public string explicitMomentElement;
    public bool memeViral;
    public bool lyricEvidenceAllowed;
    // Scores describe qualities only after source existence has been proven.
    // presenceEvidenceProvided distinguishes an explicit false from legacy
    // callers that predate these fields.
    public bool presenceEvidenceProvided;
    public bool hasAudibleVocal;
    public bool hasBeat;
    public int audibleBeatElementCount;
}

[Serializable]
public sealed class AudiencePerceivedTrait
{
    public AudienceTraitId id;
    public string gene;
    public float salience;
    public ReleaseAudienceCommentPurpose purpose;
    public AudienceReactionType reaction;
    public string label;
    public string text;
    public string triggerReason;
}

[Serializable]
public class AudiencePerceptionFacet
{
    public List<string> impressions = new List<string>();
    public List<AudienceReactionMotivation> motivations =
        new List<AudienceReactionMotivation>();
}

[Serializable]
public sealed class LyricPerception : AudiencePerceptionFacet { }

[Serializable]
public sealed class VocalPerception : AudiencePerceptionFacet { }

[Serializable]
public sealed class MusicPerception : AudiencePerceptionFacet { }

[Serializable]
public sealed class CulturePerception : AudiencePerceptionFacet { }

[Serializable]
public sealed class AudienceMemorableMoment
{
    // Empty means the song has a clearly perceived moment but no trustworthy
    // structural timestamp. The forum must not invent seconds in that case.
    public string timestamp;
    public string element;
    public float intensity;
    public string description;
    public string focusGene;
}

/// <summary>
/// Converts private measurements into the small set of things a listener can
/// plausibly notice. Forum generation consumes this result, never raw scores.
/// </summary>
[Serializable]
public sealed class AudiencePerception
{
    // Public DTO requested by the release/forum boundary. These contain no
    // scores or internal evaluation vocabulary and are safe to serialize.
    public List<string> signatureTraits = new List<string>();
    public List<string> reactions = new List<string>();
    public bool english;
    public float controversy;
    public float discussionPotential;
    public List<string> noticeableElements = new List<string>();
    // Semantic trigger tags are public listener-facing meanings, not scores.
    // The curated CSV uses these to select a tiny relevant sample pool.
    public List<string> contextTags = new List<string>();
    public bool presenceEvidenceProvided;
    public bool hasAudibleVocal;
    public bool hasBeat;
    public int audibleBeatElementCount;
    public bool hasMultipleAudibleElements;
    public int audibleLayerCount;
    public float debugBass;
    public float debugCompression;
    public float debugChaos;
    public float debugDynamicRange;
    public float debugVocalPresence;
    public float debugArrangementDensity;
    public bool actualMaskingDetected;
    public bool mixCollisionTriggered;
    public string mixCollisionTriggerReason;
    public LyricPerception lyric = new LyricPerception();
    public VocalPerception vocal = new VocalPerception();
    public MusicPerception music = new MusicPerception();
    public CulturePerception culture = new CulturePerception();
    public List<AudienceMemorableMoment> memorableMoments =
        new List<AudienceMemorableMoment>();

    // Typed companions keep planning deterministic without asking the model
    // to infer an enum back from localized copy.
    public List<AudiencePerceivedTrait> traits =
        new List<AudiencePerceivedTrait>();

    public IEnumerable<string> PublicFacts()
    {
        foreach (var text in traits.Where(trait => trait != null)
                     .Select(trait => trait.text)
                     .Where(text => !string.IsNullOrWhiteSpace(text)))
            yield return text;
        if (controversy >= 65f)
            yield return english
                ? "The same audible feature may make some listeners pull away and others replay it."
                : "同一个听感可能让一部分人劝退，也让另一部分人忍不住重播。";
        if (discussionPotential >= 72f)
            yield return HasMissingElementState
                ? english
                    ? "The audible absence is clear enough for listeners to notice without guessing its cause."
                    : "可听到的空缺很明显，但无法据此推断具体原因。"
                : english
                    ? "The song leaves an obvious moment for listeners to ask about, quote, or argue over."
                    : "这首歌留下了一个很容易被追问、复述或争论的瞬间。";
    }

    public List<ReleaseAudienceCommentPurpose> PreferredPurposes()
    {
        var result = traits.Where(trait => trait != null)
            .OrderByDescending(trait => trait.salience)
            .Select(trait => trait.purpose).Distinct().ToList();
        return result;
    }

    public bool Has(AudienceTraitId id) =>
        traits.Any(trait => trait != null && trait.id == id);

    public bool HasMissingElementState => traits.Any(trait => trait != null &&
        (trait.id == AudienceTraitId.MissingVocal ||
         trait.id == AudienceTraitId.SparseArrangement ||
         trait.id == AudienceTraitId.BeatOnly ||
         trait.id == AudienceTraitId.EmptyRecording));

    public void AddContextTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return;
        tag = tag.Trim().ToLowerInvariant();
        if (!contextTags.Contains(tag)) contextTags.Add(tag);
    }
}

[Serializable]
public sealed class CommenterPreference
{
    public string author;
    public ListenerIdentityId identity;
    public string commentStyle;
    public List<string> preferredGenes = new List<string>();
    public List<string> ignoredGenes = new List<string>();
    public List<ReactionType> preferredReactions = new List<ReactionType>();
}

[Serializable]
public sealed class ReactionCommentTemplate
{
    public string type;
    public string personality;
    public AudienceReactionType reaction;
    public AudienceCommentCategory category;
    public AudienceReactionMotivation motivation;
    public ListenerIdentityId identity;
    public List<string> triggerGenes = new List<string>();
    public ReleaseAudienceLengthBand length;
    public List<string> templates = new List<string>();
}

public static class AudienceReactionTemplateLibrary
{
    public static string Pick(AudienceReactionType reaction, bool english,
        int seed)
    {
        var templates = Templates(english).FirstOrDefault(item =>
            item.reaction == reaction);
        if (templates == null || templates.templates.Count == 0) return "";
        return templates.templates[Math.Abs(seed) % templates.templates.Count];
    }

    public static List<ReactionCommentTemplate> Templates(bool english)
    {
        string[][] copy = english ? new[]
        {
            new[] { "wait what", "I don't get it but I kept listening", "what is happening" },
            new[] { "okay that got me", "wait that part actually hit", "where did that come from" },
            new[] { "okay this has something", "that part is genuinely hard", "I can't even hate on that" },
            new[] { "bro 😭", "this cannot be a real song", "the replies are writing themselves" },
            new[] { "played it again already", "why am I on listen four", "this got stuck immediately" },
            new[] { "you all are doing too much", "still here still defending this", "it's rough but leave him alone" },
            new[] { "you all really think this sounds good", "nah record that again", "this needed another pass" },
            new[] { "what is that sound", "who made that noise", "I need to know what happened there" }
        } : new[]
        {
            new[] { "等等？？", "没听懂但我还在听", "这是什么东西" },
            new[] { "等等 这段抓到我了", "这一下哪来的", "有点东西" },
            new[] { "这个真有东西", "这段确实狠", "这下真黑不动" },
            new[] { "哥们😭", "这真的是歌吗", "评论区自己会写了" },
            new[] { "我已经点第二遍了", "怎么第四遍了", "这段直接赖脑子里了" },
            new[] { "你们真没必要黑成这样", "还在听 还在护", "是有点糙但别急" },
            new[] { "你们真觉得这个好听？", "这遍还是重录吧", "这真的还差一遍" },
            new[] { "开头那个声音是什么", "谁弄的这个动静", "我只想知道那下怎么来的" }
        };
        var result = new List<ReactionCommentTemplate>();
        foreach (AudienceReactionType reaction in Enum.GetValues(
                     typeof(AudienceReactionType)))
            result.Add(new ReactionCommentTemplate
            {
                type = "listener_reaction",
                personality = "community",
                reaction = reaction,
                category = TemplateCategory(reaction),
                motivation = TemplateMotivation(reaction),
                identity = TemplateIdentity(reaction),
                triggerGenes = TemplateGenes(reaction),
                length = ReleaseAudienceLengthBand.Short,
                templates = new List<string>(copy[(int)reaction])
            });
        return result;
    }

    private static AudienceCommentCategory TemplateCategory(
        AudienceReactionType reaction)
    {
        return reaction == AudienceReactionType.Impressed
            ? AudienceCommentCategory.ProductionAnalysis
            : reaction == AudienceReactionType.Confused ||
              reaction == AudienceReactionType.Surprised
                ? AudienceCommentCategory.SoundMoment
                : AudienceCommentCategory.CommunityInteraction;
    }

    private static AudienceReactionMotivation TemplateMotivation(
        AudienceReactionType reaction)
    {
        switch (reaction)
        {
            case AudienceReactionType.Laughing:
                return AudienceReactionMotivation.MakeJoke;
            case AudienceReactionType.Addicted:
                return AudienceReactionMotivation.ReplaySong;
            case AudienceReactionType.Defensive:
                return AudienceReactionMotivation.DefendArtist;
            case AudienceReactionType.Critical:
                return AudienceReactionMotivation.DismissSong;
            case AudienceReactionType.Curious:
                return AudienceReactionMotivation.AskCommunity;
            case AudienceReactionType.Impressed:
                return AudienceReactionMotivation.ExplainProduction;
            default:
                return AudienceReactionMotivation.ReplayMoment;
        }
    }

    private static ListenerIdentityId TemplateIdentity(
        AudienceReactionType reaction)
    {
        switch (reaction)
        {
            case AudienceReactionType.Addicted: return ListenerIdentityId.HookLooper;
            case AudienceReactionType.Defensive: return ListenerIdentityId.LoyalFan;
            case AudienceReactionType.Critical: return ListenerIdentityId.Skeptic;
            case AudienceReactionType.Impressed: return ListenerIdentityId.Producer;
            default: return ListenerIdentityId.RandomScroller;
        }
    }

    private static List<string> TemplateGenes(AudienceReactionType reaction)
    {
        switch (reaction)
        {
            case AudienceReactionType.Confused:
                return new List<string> { "vocal.pitch_variation", "mix.chaos" };
            case AudienceReactionType.Surprised:
                return new List<string> { "beat.sample", "vocal.emotion", "moment" };
            case AudienceReactionType.Impressed:
                return new List<string> { "beat", "mix", "performance.flow" };
            case AudienceReactionType.Laughing:
                return new List<string> { "meme", "mix.chaos", "vocal.pitch_variation" };
            case AudienceReactionType.Addicted:
                return new List<string> { "hook.catchy", "hook.repetition" };
            case AudienceReactionType.Defensive:
                return new List<string> { "artist", "controversy" };
            case AudienceReactionType.Critical:
                return new List<string> { "flaw", "mix", "performance" };
            default:
                return new List<string> { "beat.sample", "vocal.pitch_variation", "discussion" };
        }
    }
}

public static class CommenterPreferencePolicy
{
    private static readonly CommenterPreference[] Profiles =
    {
        Profile("@barcounter_16", ListenerIdentityId.BarReader,
            "reads bars closely and points to one concrete writing choice",
            new[] { "lyrics", "rhyme", "punchline", "story" },
            new[] { "mix", "808", "bass" }),
        Profile("@808archive", ListenerIdentityId.Producer,
            "brief and technical, but only about production details they hear",
            new[] { "808", "bass", "drums", "arrangement", "sound_design", "mix" },
            new[] { "lyrics", "story" }),
        Profile("@pocketwatcher", ListenerIdentityId.FlowWatcher,
            "notices pocket, rhythm, and delivery before anything else",
            new[] { "flow", "delivery", "rhythm", "vocal" },
            new[] { "lyrics", "story" }),
        Profile("@hook_stuck", ListenerIdentityId.HookLooper,
            "reports replays and earworms in short messages",
            new[] { "hook", "repetition", "catchy" }, new string[0]),
        Profile("@nightbus.mp3", ListenerIdentityId.LateNightListener,
            "turns the song into a late-night feeling or memory",
            new[] { "emotion", "story", "melody" }, new string[0]),
        Profile("@basementkid", ListenerIdentityId.LyricResonator,
            "relates lyrics to personal experience and metaphor",
            new[] { "lyrics", "story", "emotion" }, new[] { "mix" }),
        Profile("@scrollingpast", ListenerIdentityId.RandomScroller,
            "very short, impulsive, emotional, and sometimes joking",
            new[] { "meme", "weird", "moment" }, new string[0]),
        Profile("@busstop.wav", ListenerIdentityId.RandomScroller,
            "sounds undecided and often admits replaying one moment",
            new[] { "moment", "hook", "emotion" }, new string[0]),
        Profile("@basementangel", ListenerIdentityId.LoyalFan,
            "supports the artist and pushes back on dogpiling",
            new[] { "artist", "emotion" }, new string[0]),
        Profile("@skipbutton", ListenerIdentityId.Skeptic,
            "dismissive, blunt, and unwilling to over-explain",
            new[] { "flaw", "chaos" }, new string[0]),
        Profile("@refundmyears", ListenerIdentityId.Skeptic,
            "reacts negatively with short jokes",
            new[] { "flaw", "weird" }, new string[0])
    };

    public static int Affinity(string author, string gene)
    {
        if (string.IsNullOrWhiteSpace(gene)) return 0;
        var profile = Profiles.FirstOrDefault(item => string.Equals(
            item.author, author, StringComparison.OrdinalIgnoreCase));
        if (profile == null) return 0;
        if (profile.ignoredGenes.Any(item => GeneMatches(item, gene))) return -100;
        return profile.preferredGenes.Any(item => GeneMatches(item, gene)) ? 100 : 0;
    }

    public static int ReactionAffinity(string author, ReactionType reaction)
    {
        var profile = Profiles.FirstOrDefault(item => string.Equals(
            item.author, author, StringComparison.OrdinalIgnoreCase));
        return profile != null && profile.preferredReactions.Contains(reaction)
            ? 40 : 0;
    }

    public static int IdentityAffinity(string author,
        ListenerIdentityId identity)
    {
        var profile = Profiles.FirstOrDefault(item => string.Equals(
            item.author, author, StringComparison.OrdinalIgnoreCase));
        return profile != null && profile.identity == identity ? 70 : 0;
    }

    public static IEnumerable<string> Authors() =>
        Profiles.Select(item => item.author);

    public static ListenerIdentityId IdentityFor(string author,
        ListenerIdentityId fallback)
    {
        var profile = Profiles.FirstOrDefault(item => string.Equals(
            item.author, author, StringComparison.OrdinalIgnoreCase));
        return profile == null ? fallback : profile.identity;
    }

    public static string StyleFor(string author)
    {
        var profile = Profiles.FirstOrDefault(item => string.Equals(
            item.author, author, StringComparison.OrdinalIgnoreCase));
        return profile?.commentStyle ?? "short ordinary forum speech";
    }

    private static bool GeneMatches(string preference, string gene) =>
        gene.IndexOf(preference, StringComparison.OrdinalIgnoreCase) >= 0 ||
        preference.IndexOf(gene, StringComparison.OrdinalIgnoreCase) >= 0;

    private static CommenterPreference Profile(string author,
        ListenerIdentityId identity, string commentStyle,
        IEnumerable<string> preferred, IEnumerable<string> ignored)
    {
        var result = new CommenterPreference
        {
            author = author,
            identity = identity,
            commentStyle = commentStyle
        };
        result.preferredGenes.AddRange(preferred);
        result.ignoredGenes.AddRange(ignored);
        result.preferredReactions.AddRange(DefaultReactions(identity));
        return result;
    }

    private static IEnumerable<ReactionType> DefaultReactions(
        ListenerIdentityId identity)
    {
        switch (identity)
        {
            case ListenerIdentityId.BarReader:
                return new[] { ReactionType.Analytical, ReactionType.Curious,
                    ReactionType.Emotional };
            case ListenerIdentityId.Producer:
            case ListenerIdentityId.FlowWatcher:
                return new[] { ReactionType.Analytical, ReactionType.Critical,
                    ReactionType.Shock };
            case ListenerIdentityId.HookLooper:
                return new[] { ReactionType.Shock, ReactionType.Funny,
                    ReactionType.Emotional };
            case ListenerIdentityId.LateNightListener:
            case ListenerIdentityId.LyricResonator:
                return new[] { ReactionType.Emotional, ReactionType.Nostalgic,
                    ReactionType.Curious };
            case ListenerIdentityId.LoyalFan:
                return new[] { ReactionType.Defensive, ReactionType.Emotional };
            case ListenerIdentityId.Skeptic:
                return new[] { ReactionType.Critical, ReactionType.Funny,
                    ReactionType.Confused };
            default:
                return new[] { ReactionType.Shock, ReactionType.Funny,
                    ReactionType.Confused, ReactionType.Curious };
        }
    }
}

public static class AudiencePerceptionPolicy
{
    public const float MinimumAudibleVocalPresence = 20f;

    public static string ChineseLyricReactionExcerpt(string anchor,
        int maximumCharacters = 28)
    {
        if (string.IsNullOrWhiteSpace(anchor)) return "那句";
        var normalized = anchor.Trim().Trim('“', '”', '\"', '。', '！', '？');
        if (normalized.Length == 0) return "那句";
        maximumCharacters = Math.Max(2, maximumCharacters);
        if (normalized.Length <= maximumCharacters)
            return normalized;
        // An ellipsis makes it explicit that this is an excerpt rather than a
        // complete sentence. Prefer a natural phrase boundary when one exists,
        // and never present an arbitrary four-character cut as a full lyric.
        var cut = maximumCharacters;
        for (var index = maximumCharacters - 1;
             index >= maximumCharacters / 2; index--)
            if (normalized[index] == '，' || normalized[index] == '；' ||
                normalized[index] == '、' || normalized[index] == ',' ||
                normalized[index] == ';')
            {
                cut = index;
                break;
            }
        return normalized.Substring(0, cut).TrimEnd() + "…";
    }

    public static AudiencePerception Build(AudiencePerceptionInput input)
    {
        input = input ?? new AudiencePerceptionInput();
        var candidates = new List<AudiencePerceivedTrait>();
        var hasAudibleVocal = input.presenceEvidenceProvided
            ? input.hasAudibleVocal &&
              input.vocalPresence >= MinimumAudibleVocalPresence
            : input.vocalPresence >= MinimumAudibleVocalPresence;
        var hasBeat = input.presenceEvidenceProvided
            ? input.hasBeat
            : input.bass > 0f || input.groove > 0f ||
              input.samplePresence > 0f || input.compression > 0f ||
              input.chaos > 0f;
        var audibleBeatElements = hasBeat
            ? Math.Max(1, input.audibleBeatElementCount) : 0;
        var hasMultipleAudibleElements = hasAudibleVocal && hasBeat ||
                                         audibleBeatElements >= 2;
        var audibleLayerCount = audibleBeatElements +
                                (hasAudibleVocal ? 1 : 0);
        var compressionHighAndDynamicRangeLow = input.compression >= 82f &&
                                                input.dynamicRange <= 28f;
        var arrangementDensityHigh = input.arrangementDensity >= 78f;
        var crowdedByMasking = input.actualMaskingDetected;
        var crowdedByArrangement = audibleLayerCount >= 3 &&
                                   arrangementDensityHigh;
        var crowdedByCompression = audibleLayerCount >= 3 &&
                                   compressionHighAndDynamicRangeLow;
        var mixCollisionTriggered = hasMultipleAudibleElements &&
            (crowdedByMasking || crowdedByArrangement ||
             crowdedByCompression);
        var mixCollisionTriggerReason = !mixCollisionTriggered
            ? "Not triggered: requires multiple audible layers plus masking, dense arrangement, or high compression with low dynamic range."
            : crowdedByMasking
                ? "Triggered because ActualMaskingDetected = true AND HasMultipleAudibleLayers = true"
                : crowdedByArrangement
                    ? $"Triggered because ArrangementDensity >= 78 ({input.arrangementDensity:0.0}) AND AudibleLayerCount >= 3 ({audibleLayerCount})"
                    : $"Triggered because Compression >= 82 ({input.compression:0.0}) AND DynamicRange <= 28 ({input.dynamicRange:0.0}) AND AudibleLayerCount >= 3 ({audibleLayerCount})";

        if (input.presenceEvidenceProvided && !hasAudibleVocal)
        {
            Add(candidates, hasBeat ? AudienceTraitId.BeatOnly
                    : AudienceTraitId.EmptyRecording,
                100f, ReleaseAudienceCommentPurpose.BeatReaction,
                hasBeat
                    ? input.english
                        ? "The backing track stays present while the vocal is barely audible."
                        : "伴奏一直在，人声几乎没怎么进来。"
                    : input.english
                        ? "There is almost no clearly audible content in this version."
                        : "这版几乎没有清楚可听的内容。",
                true);
            if (hasBeat && audibleBeatElements <= 1)
                Add(candidates, AudienceTraitId.SparseArrangement,
                    88f, ReleaseAudienceCommentPurpose.BeatReaction,
                    input.english
                        ? "The middle sounds noticeably open, as if one layer is absent."
                        : "中间空得很明显，像是少了一层。",
                    true);
        }

        Add(candidates, AudienceTraitId.RawEmotion,
            Extreme(input.emotion) + Contrast(input.emotion, input.story) * .45f,
            ReleaseAudienceCommentPurpose.EmotionalReaction,
            input.english ? "The performance sounds emotionally exposed rather than polished."
                : "人声听起来像情绪直接漏了出来，不像精心表演。",
            hasAudibleVocal && input.emotion >= 72f);
        Add(candidates, AudienceTraitId.ThinStory,
            ExtremeLow(input.story) + Contrast(input.emotion, input.story) * .55f,
            input.lyricEvidenceAllowed ? ReleaseAudienceCommentPurpose.LyricReaction
                : ReleaseAudienceCommentPurpose.VocalReaction,
            input.english ? "It feels more like an emotional outburst than a complete story."
                : "听感更像一次情绪爆发，不像一个完整故事。",
            hasAudibleVocal && input.story <= 46f && input.emotion >= 64f);
        Add(candidates, AudienceTraitId.RepetitiveHook,
            Extreme(input.repetition) + input.catchy * .18f,
            input.memeViral ? ReleaseAudienceCommentPurpose.Meme
                : ReleaseAudienceCommentPurpose.HookReaction,
            input.english ? "One phrase keeps returning until it starts to feel like a mantra."
                : "有一句反复出现，听到后面像一句甩不掉的咒语。",
            hasAudibleVocal && input.repetition >= 72f &&
            input.lyricEvidenceAllowed);
        Add(candidates, AudienceTraitId.VocalBuriedByBass,
            Math.Min(input.bass, 100f - input.vocalPresence) +
            Contrast(input.bass, input.vocalPresence) * .35f,
            ReleaseAudienceCommentPurpose.BeatReaction,
            input.english ? "The low end sits so far forward that the vocal has to fight through it."
                : "低频冲得太靠前，人声得从里面硬挤出来。",
            hasAudibleVocal && hasBeat && input.bass >= 72f &&
            input.vocalPresence >= MinimumAudibleVocalPresence &&
            input.vocalPresence <= 55f,
            $"Triggered because Bass >= 72 ({input.bass:0.0}) AND VocalPresence <= 55 ({input.vocalPresence:0.0}) AND audible vocal/beat are confirmed");
        Add(candidates, AudienceTraitId.HeavyBass, Extreme(input.bass),
            ReleaseAudienceCommentPurpose.BeatReaction,
            input.english ? "The low end is the first thing the room notices."
                : "低频一进来，重量最先被听见。",
            hasBeat && input.bass >= 76f);
        Add(candidates, AudienceTraitId.ComplexFlow, Extreme(input.flow),
            ReleaseAudienceCommentPurpose.VocalReaction,
            input.english ? "The delivery keeps changing its route around the drums."
                : "唱法一直在鼓点周围换路线，听起来很忙。",
            hasAudibleVocal && input.flow >= 78f);
        Add(candidates, AudienceTraitId.LooseFlow, ExtremeLow(input.flow),
            ReleaseAudienceCommentPurpose.VocalReaction,
            input.english ? "The vocal keeps arriving just beside the pocket."
                : "人声总落在拍子的旁边，像一直差半步。",
            hasAudibleVocal && input.flow <= 42f);
        Add(candidates, AudienceTraitId.StrangeVocal,
            Extreme(input.pitchVariation), ReleaseAudienceCommentPurpose.WeirdSoundReaction,
            input.english ? "The vocal shape is strange enough to become the memorable part."
                : "人声形状怪得很具体，反而成了最容易记住的部分。",
            hasAudibleVocal && input.pitchVariation >= 78f);
        Add(candidates, AudienceTraitId.OvercompressedMix,
            Extreme(input.compression), ReleaseAudienceCommentPurpose.MixReaction,
            input.english ? "The level stays pinned and the dynamics barely open up."
                : "整体电平一直顶着，强弱动态几乎没有打开。",
            hasMultipleAudibleElements && input.compression >= 78f,
            $"Compression >= 78 ({input.compression:0.0}); describes flattened dynamics, not layer collision");
        Add(candidates, AudienceTraitId.ChaoticMix, Extreme(input.chaos),
            input.memeViral ? ReleaseAudienceCommentPurpose.Meme
                : ReleaseAudienceCommentPurpose.MixReaction,
            input.english ? "The relationship between sounds keeps changing before it can settle."
                : "声音之间的关系一直在变，还没稳定就又换了方向。",
            hasMultipleAudibleElements && input.chaos >= 68f,
            $"Chaos >= 68 ({input.chaos:0.0}); describes unstable relationships, not masking");
        Add(candidates, AudienceTraitId.CrowdedMix,
            Math.Max(input.arrangementDensity,
                Math.Max(input.compression - input.dynamicRange,
                    input.actualMaskingDetected ? 92f : 0f)),
            ReleaseAudienceCommentPurpose.MixReaction,
            input.english
                ? "Multiple audible layers compete for the same space."
                : "多个可听声部确实在争抢同一块空间。",
            mixCollisionTriggered, mixCollisionTriggerReason);
        Add(candidates, AudienceTraitId.Catchy, Extreme(input.catchy),
            input.memeViral ? ReleaseAudienceCommentPurpose.Meme
                : ReleaseAudienceCommentPurpose.HookReaction,
            input.english ? "A small part sticks after the song has stopped."
                : "歌停了以后，还有一小段赖在脑子里。",
            (hasBeat || hasAudibleVocal) && input.catchy >= 80f);
        Add(candidates, AudienceTraitId.StrongGroove, Extreme(input.groove),
            ReleaseAudienceCommentPurpose.BeatReaction,
            input.english ? "The rhythm makes the body react before the opinion arrives."
                : "还没想好喜不喜欢，身体已经先跟着动了。",
            hasBeat && input.groove >= 80f);
        Add(candidates, AudienceTraitId.StrongStory, Extreme(input.story),
            ReleaseAudienceCommentPurpose.LyricReaction,
            input.english ? "The writing leaves a concrete scene instead of only naming a feeling."
                : "唱词留下了一个具体画面，不只是把情绪名字说出来。",
            hasAudibleVocal && input.story >= 78f &&
            input.lyricEvidenceAllowed);
        Add(candidates, AudienceTraitId.DistinctiveSample,
            Extreme(input.samplePresence), ReleaseAudienceCommentPurpose.WeirdSoundReaction,
            input.english ? "A sample near the front catches the ear before anything else."
                : "靠前的一个Sample比其他东西更早抓住耳朵。",
            hasBeat && input.samplePresence >= 76f);

        var perception = new AudiencePerception();
        perception.english = input.english;
        perception.presenceEvidenceProvided = input.presenceEvidenceProvided;
        perception.hasAudibleVocal = hasAudibleVocal;
        perception.hasBeat = hasBeat;
        perception.audibleBeatElementCount = audibleBeatElements;
        perception.hasMultipleAudibleElements = hasMultipleAudibleElements;
        perception.audibleLayerCount = audibleLayerCount;
        perception.debugBass = input.bass;
        perception.debugCompression = input.compression;
        perception.debugChaos = input.chaos;
        perception.debugDynamicRange = input.dynamicRange;
        perception.debugVocalPresence = input.vocalPresence;
        perception.debugArrangementDensity = input.arrangementDensity;
        perception.actualMaskingDetected = input.actualMaskingDetected;
        perception.mixCollisionTriggered = mixCollisionTriggered;
        perception.mixCollisionTriggerReason = mixCollisionTriggerReason;
        perception.traits.AddRange(candidates
            .OrderByDescending(trait => trait.salience)
            .ThenBy(trait => trait.id)
            .Take(3));
        foreach (var trait in perception.traits)
        {
            trait.gene = TraitGene(trait.id);
            trait.reaction = TraitReaction(trait.id, input.memeViral);
            trait.label = TraitLabel(trait.id, input.english);
            perception.signatureTraits.Add(trait.label);
            AddUnique(perception.reactions,
                ReactionLabel(trait.reaction, input.english));
            AddUnique(perception.noticeableElements,
                ElementLabel(trait.id, input.english));
            var facet = FacetFor(perception, trait.gene);
            AddUnique(facet.impressions, trait.text);
            AddUnique(facet.motivations, MotivationFor(trait.id));
            AddTraitContextTags(perception, trait.id);
        }
        if (input.lyricEvidenceAllowed)
        {
            perception.AddContextTag("key_line_exists");
            perception.AddContextTag("memorable_line");
        }
        var contrast = hasAudibleVocal
            ? Contrast(input.emotion, input.story) : 0f;
        var mixControversy = hasMultipleAudibleElements ? input.chaos : 0f;
        var vocalMasking = hasAudibleVocal && hasBeat
            ? input.bass - input.vocalPresence : 0f;
        perception.controversy = Clamp(Math.Max(mixControversy,
            Math.Max(contrast, vocalMasking)) +
            (input.memeViral ? 15f : 0f));
        var salienceAverage = perception.traits.Count == 0 ? 0f :
            perception.traits.Average(trait => trait.salience);
        perception.discussionPotential = Clamp(salienceAverage * .68f +
            perception.controversy * .32f);
        if (perception.controversy >= 65f)
        {
            perception.AddContextTag("controversy_high");
            perception.AddContextTag("controversial");
            AddUnique(perception.culture.impressions, input.english
                ? "Listeners are likely to split over the same audible feature."
                : "同一个明显听感会让评论区自然分成两边。");
            AddUnique(perception.culture.motivations,
                AudienceReactionMotivation.AskCommunity);
        }
        if (input.memeViral)
        {
            perception.AddContextTag("viral_high");
            perception.AddContextTag("weird_gene");
            AddUnique(perception.culture.impressions, input.english
                ? "The strange part is easy to repeat as a joke."
                : "最怪的部分很容易被拿来复述和玩梗。");
            AddUnique(perception.culture.motivations,
                AudienceReactionMotivation.MakeJoke);
        }
        if (perception.discussionPotential >= 72f)
        {
            AddUnique(perception.culture.impressions,
                perception.HasMissingElementState
                    ? input.english
                        ? "The audible absence is noticeable without assigning a technical cause."
                        : "可听到的空缺很明显，但不能据此判断技术原因。"
                    : input.english
                        ? "There is an obvious moment people can quote, question, or argue over."
                        : "有一个明显瞬间很容易被追问、复述或争论。");
            AddUnique(perception.culture.motivations,
                AudienceReactionMotivation.AskCommunity);
        }
        var momentTrait = perception.traits.FirstOrDefault();
        if (momentTrait != null && !perception.HasMissingElementState)
            perception.memorableMoments.Add(new AudienceMemorableMoment
            {
                timestamp = input.explicitMomentSeconds >= 0f
                    ? Timestamp(input.explicitMomentSeconds) : "",
                element = string.IsNullOrWhiteSpace(input.explicitMomentElement)
                    ? MomentElement(momentTrait.id, input.english)
                    : input.explicitMomentElement,
                intensity = momentTrait.salience,
                description = MomentDescription(momentTrait.id, input.english),
                focusGene = momentTrait.gene
            });
        return perception;
    }

    private static void AddTraitContextTags(AudiencePerception perception,
        AudienceTraitId id)
    {
        string[] tags;
        switch (id)
        {
            case AudienceTraitId.RawEmotion:
                tags = new[] { "emotion_high", "rawness_high", "raw_vocal" };
                break;
            case AudienceTraitId.ThinStory:
                tags = new[] { "lyrics_low", "weak_lyrics" };
                break;
            case AudienceTraitId.RepetitiveHook:
                tags = new[] { "repetition_high", "repeat_hook", "hook_high", "hook_catchy" };
                break;
            case AudienceTraitId.HeavyBass:
                tags = new[] { "808_high", "strong_808", "strong_bass", "drum_impact_high" };
                break;
            case AudienceTraitId.VocalBuriedByBass:
                tags = new[] { "mix_bad", "mix_low", "mix_problem" };
                break;
            case AudienceTraitId.ComplexFlow:
                tags = new[] { "flow_good", "flow", "vocal_style_unique" };
                break;
            case AudienceTraitId.LooseFlow:
                tags = new[] { "flow_bad", "flow" };
                break;
            case AudienceTraitId.StrangeVocal:
                tags = new[] { "weird_voice", "strange_vocal", "unique_voice",
                    "vocal_identity_high", "vocal_style_unique", "vocal_character",
                    "signature_sound", "new_sound", "weird_gene", "weirdness_high",
                    "unusual_song", "unusual" };
                break;
            case AudienceTraitId.OvercompressedMix:
                tags = new[] { "mix_bad", "mix_low", "mix_problem", "weird_gene",
                    "compression_high", "dynamic_range_low" };
                break;
            case AudienceTraitId.ChaoticMix:
                tags = new[] { "mix_bad", "mix_low", "mix_problem", "weird_gene",
                    "weirdness_high", "unusual", "unusual_song", "experimental_high",
                    "experimental", "chaos_high" };
                break;
            case AudienceTraitId.CrowdedMix:
                tags = new[] { "mix_bad", "mix_low", "mix_problem",
                    "mix_collision", "crowded_mix", "layer_masking" };
                break;
            case AudienceTraitId.Catchy:
                tags = new[] { "hook_high", "hook_catchy", "catchy", "catchy_voice" };
                break;
            case AudienceTraitId.StrongGroove:
                tags = new[] { "drum_impact_high", "strong_drums", "arrangement_good" };
                break;
            case AudienceTraitId.StrongStory:
                tags = new[] { "story_depth_high", "story", "deep_lyrics", "story_exists",
                    "life_story", "personal_theme" };
                break;
            case AudienceTraitId.DistinctiveSample:
                tags = new[] { "sample_good", "sample_choice", "signature_sound", "new_sound" };
                break;
            case AudienceTraitId.MissingVocal:
                tags = new[] { "missing_vocal", "vocal_inaudible" };
                break;
            case AudienceTraitId.SparseArrangement:
                tags = new[] { "sparse_arrangement", "open_space" };
                break;
            case AudienceTraitId.BeatOnly:
                tags = new[] { "beat_only", "missing_vocal", "vocal_inaudible" };
                break;
            case AudienceTraitId.EmptyRecording:
                tags = new[] { "empty_recording", "missing_vocal", "vocal_inaudible" };
                break;
            default:
                tags = new string[0];
                break;
        }
        foreach (var tag in tags) perception.AddContextTag(tag);
    }

    private static AudiencePerceptionFacet FacetFor(
        AudiencePerception perception, string gene)
    {
        if (gene.StartsWith("lyrics", StringComparison.OrdinalIgnoreCase) ||
            gene.StartsWith("hook", StringComparison.OrdinalIgnoreCase))
            return perception.lyric;
        if (gene.StartsWith("vocal", StringComparison.OrdinalIgnoreCase) ||
            gene.StartsWith("performance", StringComparison.OrdinalIgnoreCase))
            return perception.vocal;
        return perception.music;
    }

    private static AudienceReactionMotivation MotivationFor(AudienceTraitId id)
    {
        switch (id)
        {
            case AudienceTraitId.StrongStory:
            case AudienceTraitId.ThinStory:
                return AudienceReactionMotivation.InterpretLyric;
            case AudienceTraitId.RawEmotion:
                return AudienceReactionMotivation.ShareFeeling;
            case AudienceTraitId.RepetitiveHook:
            case AudienceTraitId.Catchy:
                return AudienceReactionMotivation.ReplaySong;
            default:
                return AudienceReactionMotivation.ReplayMoment;
        }
    }

    private static string MomentElement(AudienceTraitId id, bool english)
    {
        if (english)
            switch (id)
            {
                case AudienceTraitId.RepetitiveHook:
                case AudienceTraitId.Catchy: return "hook entrance";
                case AudienceTraitId.DistinctiveSample: return "opening sample";
                case AudienceTraitId.HeavyBass:
                case AudienceTraitId.StrongGroove: return "drum entrance";
                case AudienceTraitId.RawEmotion: return "vocal lift";
                default: return "the most noticeable sound change";
            }
        switch (id)
        {
            case AudienceTraitId.RepetitiveHook:
            case AudienceTraitId.Catchy: return "副歌进入";
            case AudienceTraitId.DistinctiveSample: return "开头Sample";
            case AudienceTraitId.HeavyBass:
            case AudienceTraitId.StrongGroove: return "鼓和低频进入";
            case AudienceTraitId.RawEmotion: return "人声情绪抬起";
            default: return "最明显的声音变化";
        }
    }

    private static string MomentDescription(AudienceTraitId id, bool english)
    {
        if (english)
            switch (id)
            {
                case AudienceTraitId.RepetitiveHook:
                case AudienceTraitId.Catchy: return "the hook arrives and immediately sticks";
                case AudienceTraitId.DistinctiveSample: return "the opening sample catches first";
                case AudienceTraitId.HeavyBass: return "the low end first presses into the track";
                case AudienceTraitId.StrongGroove: return "the drums make the body react";
                case AudienceTraitId.RawEmotion: return "the vocal suddenly sounds exposed";
                default: return "one sound change becomes the replay point";
            }
        switch (id)
        {
            case AudienceTraitId.RepetitiveHook:
            case AudienceTraitId.Catchy: return "副歌一进来就开始赖在脑子里";
            case AudienceTraitId.DistinctiveSample: return "开头Sample最先抓住耳朵";
            case AudienceTraitId.HeavyBass: return "低频第一次压进来的那一下";
            case AudienceTraitId.StrongGroove: return "鼓一进来身体先有反应";
            case AudienceTraitId.RawEmotion: return "人声突然把情绪露出来";
            default: return "有一次声音变化成了重播点";
        }
    }

    private static string Timestamp(float seconds)
    {
        var total = Math.Max(0, (int)Math.Round(seconds));
        return string.Format("{0}:{1:00}", total / 60, total % 60);
    }

    private static AudienceReactionType TraitReaction(AudienceTraitId id,
        bool memeViral)
    {
        switch (id)
        {
            case AudienceTraitId.RawEmotion: return AudienceReactionType.Surprised;
            case AudienceTraitId.ThinStory: return AudienceReactionType.Critical;
            case AudienceTraitId.RepetitiveHook:
            case AudienceTraitId.Catchy: return AudienceReactionType.Addicted;
            case AudienceTraitId.HeavyBass:
            case AudienceTraitId.ComplexFlow:
            case AudienceTraitId.StrongGroove: return AudienceReactionType.Impressed;
            case AudienceTraitId.StrongStory: return AudienceReactionType.Impressed;
            case AudienceTraitId.DistinctiveSample: return AudienceReactionType.Surprised;
            case AudienceTraitId.VocalBuriedByBass:
            case AudienceTraitId.LooseFlow:
            case AudienceTraitId.OvercompressedMix:
            case AudienceTraitId.CrowdedMix:
                return AudienceReactionType.Critical;
            case AudienceTraitId.StrangeVocal: return AudienceReactionType.Curious;
            case AudienceTraitId.ChaoticMix:
                return memeViral ? AudienceReactionType.Laughing : AudienceReactionType.Confused;
            default: return AudienceReactionType.Curious;
        }
    }

    private static string TraitGene(AudienceTraitId id)
    {
        switch (id)
        {
            case AudienceTraitId.RawEmotion: return "vocal.emotion";
            case AudienceTraitId.ThinStory: return "lyrics.story";
            case AudienceTraitId.RepetitiveHook: return "hook.repetition";
            case AudienceTraitId.HeavyBass: return "beat.808.bass";
            case AudienceTraitId.VocalBuriedByBass: return "mix.bass.vocal";
            case AudienceTraitId.ComplexFlow:
            case AudienceTraitId.LooseFlow: return "performance.flow";
            case AudienceTraitId.StrangeVocal: return "vocal.pitch_variation";
            case AudienceTraitId.OvercompressedMix: return "mix.compression";
            case AudienceTraitId.ChaoticMix: return "mix.chaos";
            case AudienceTraitId.CrowdedMix: return "mix.collision";
            case AudienceTraitId.Catchy: return "hook.catchy";
            case AudienceTraitId.StrongStory: return "lyrics.story.punchline";
            case AudienceTraitId.DistinctiveSample: return "beat.sample.sound_design";
            case AudienceTraitId.MissingVocal: return "vocal.presence";
            case AudienceTraitId.SparseArrangement: return "arrangement.sparse";
            case AudienceTraitId.BeatOnly: return "beat.only";
            case AudienceTraitId.EmptyRecording: return "recording.empty";
            default: return "beat.rhythm.groove";
        }
    }

    private static string TraitLabel(AudienceTraitId id, bool english)
    {
        var zh = new[] { "情绪完全藏不住", "故事感很薄", "Hook反复出现", "低频压到最前面",
            "低频盖住人声", "Flow变化很多", "Flow一直差半步", "奇怪人声音色",
            "混音压得没有呼吸", "混音拥挤又失控", "有一段特别洗脑", "律动先让身体动了",
            "唱词留下具体画面", "开头Sample很抢耳", "人声几乎没听见",
            "编排中间很空", "基本只剩伴奏", "几乎没有可听内容",
            "多个声部争抢空间" };
        var en = new[] { "emotion left exposed", "more feeling than story", "a repeating hook",
            "low end pushed forward", "bass masking the vocal", "restless complex flow",
            "flow landing beside the beat", "an unusual vocal shape", "a breathless compressed mix",
            "an unpredictable crowded mix", "one stubbornly catchy part", "an immediate physical groove",
            "writing with a concrete scene", "a sample that catches first",
            "a barely audible vocal", "a noticeably sparse arrangement",
            "mostly backing track", "almost no audible content",
            "multiple layers competing for space" };
        return (english ? en : zh)[(int)id];
    }

    private static string ElementLabel(AudienceTraitId id, bool english)
    {
        var gene = TraitGene(id);
        var part = gene.Split('.')[0];
        if (!english)
            return part == "vocal" || part == "performance" ? "人声" :
                part == "lyrics" || part == "hook" ? "唱词/Hook" :
                part == "mix" ? "混音" : "Beat/鼓";
        return part == "performance" ? "vocal" : part;
    }

    private static string ReactionLabel(AudienceReactionType reaction,
        bool english)
    {
        var zh = new[] { "困惑但继续听", "突然被抓住", "真觉得有东西", "想笑和玩梗",
            "想再循环一次", "想替歌手说话", "直接批评", "想知道那是什么" };
        return english ? reaction.ToString().ToLowerInvariant() : zh[(int)reaction];
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (!values.Contains(value)) values.Add(value);
    }

    private static void AddUnique(List<AudienceReactionMotivation> values,
        AudienceReactionMotivation value)
    {
        if (!values.Contains(value)) values.Add(value);
    }

    private static float Clamp(float value) => Math.Max(0f, Math.Min(100f, value));

    private static void Add(List<AudiencePerceivedTrait> target,
        AudienceTraitId id, float salience,
        ReleaseAudienceCommentPurpose purpose, string text, bool active,
        string triggerReason = "")
    {
        if (!active) return;
        target.Add(new AudiencePerceivedTrait
        {
            id = id,
            salience = Math.Max(0f, Math.Min(100f, salience)),
            purpose = purpose,
            text = text,
            triggerReason = triggerReason
        });
    }

    private static float Extreme(float value) =>
        Math.Max(0f, Math.Min(100f, (value - 50f) * 2f));
    private static float ExtremeLow(float value) =>
        Math.Max(0f, Math.Min(100f, (50f - value) * 2f));
    private static float Contrast(float first, float second) =>
        Math.Max(0f, Math.Min(100f, Math.Abs(first - second)));
}
