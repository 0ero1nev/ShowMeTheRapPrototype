using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public enum DiscussionTopicKind
{
    LyricLine,
    LyricMeaning,
    VocalMoment,
    Hook,
    BassImpact,
    MixCollision,
    StrangeSound,
    Groove,
    SampleMoment,
    Emotion,
    MissingVocal,
    OverCompressed,
    Chaos
}

public enum DiscussionStance
{
    Resonates,
    Questions,
    Interprets,
    Disagrees,
    Replays,
    Jokes,
    NoticesDelivery,
    Defends,
    Observes
}

public enum ReactionType
{
    Shock,
    Confused,
    Emotional,
    Nostalgic,
    Funny,
    Defensive,
    Critical,
    Curious,
    Analytical
}

public enum ReleaseCommentSourceType
{
    SpecialEvent,
    GradeOverlay,
    DiscussionSkeleton,
    DiscussionAI,
    DiscussionFallback,
    FreeListenerReaction,
    // Appended to preserve the serialized numeric values of legacy sources.
    ListenerReaction
}

public static class FreeListenerReactionPolicy
{
    [Serializable]
    public sealed class Entry
    {
        public string id;
        public GradeCommentSentiment sentiment;
        public float cWeight;
        public float dWeight;
        public string zh;
        public string en;
    }

    private static readonly string[] Chinese =
    {
        "本来想划走 又听完了", "我又放了一遍",
        "说不上来 但这版我还挺喜欢", "没听懂 但我还在听",
        "不太是我的菜", "先留在这 晚点再听", "行吧 再来一遍",
        "有点怪 但我没关", "听完了 还没想好", "这首我先留着",
        "可能还会回来听", "路过留个脚印"
    };

    private static readonly string[] English =
    {
        "ok run that back", "yeah im playing this again", "one more listen",
        "third listen already", "why did i come back to this", "came back again",
        "almost skipped ngl", "i almost left too early",
        "somehow i listened to the whole thing", "wait why do i like this",
        "ok this kinda works", "yeah this grew on me",
        "idk what i just listened to", "still processing this one",
        "bro what 😭", "yeah not for me", "lost me here", "i tried 😭",
        "sending this to somebody rn", "i need someone else to hear this",
        "leaving this here so i can come back", "saving this for later",
        "i hate that this is growing on me",
        "why is this getting better every listen"
    };

    private static readonly Entry[] GradeAware =
    {
        new Entry { id = "free_grade_01", sentiment = GradeCommentSentiment.Positive, cWeight = .5f, dWeight = .1f, zh = "这首我会再放一次", en = "yeah I am replaying this" },
        new Entry { id = "free_grade_02", sentiment = GradeCommentSentiment.Neutral, cWeight = 1f, dWeight = .8f, zh = "听完了 还在想", en = "still deciding on this one" },
        new Entry { id = "free_grade_03", sentiment = GradeCommentSentiment.Negative, cWeight = 1.2f, dWeight = 1.8f, zh = "这版不太行", en = "yeah not for me" },
        new Entry { id = "free_grade_04", sentiment = GradeCommentSentiment.Confused, cWeight = 1f, dWeight = 1.5f, zh = "我刚才到底听了什么", en = "what did I just listen to" },
        new Entry { id = "free_grade_05", sentiment = GradeCommentSentiment.ReluctantPositive, cWeight = 1f, dWeight = .8f, zh = "挺糙的 但我又回来了", en = "this is rough but I came back" },
        new Entry { id = "free_grade_06", sentiment = GradeCommentSentiment.Negative, cWeight = 1.1f, dWeight = 1.7f, zh = "努力听完了", en = "I tried to finish it" },
        new Entry { id = "free_grade_07", sentiment = GradeCommentSentiment.Confused, cWeight = .8f, dWeight = 1.4f, zh = "这首把我听迷路了", en = "this one lost me" },
        new Entry { id = "free_grade_08", sentiment = GradeCommentSentiment.ReluctantPositive, cWeight = 1f, dWeight = .7f, zh = "问题很多 但有一下我记住了", en = "a mess but one part stayed with me" },
        new Entry { id = "free_grade_09", sentiment = GradeCommentSentiment.Neutral, cWeight = 1f, dWeight = .7f, zh = "先放这 晚点再判断", en = "leaving this here before I decide" },
        new Entry { id = "free_grade_10", sentiment = GradeCommentSentiment.Negative, cWeight = 1.2f, dWeight = 1.9f, zh = "不会点第二次了", en = "not clicking that twice" }
    };

    public static string Pick(bool english, int seed, out string templateId)
    {
        var pool = english ? English : Chinese;
        var index = (seed & int.MaxValue) % pool.Length;
        templateId = $"free_listener_{index + 1:00}";
        return pool[index];
    }

    public static string Pick(bool english, int seed, string grade,
        GradeCommentSentiment desired, out string templateId,
        out GradeCommentSentiment selectedSentiment)
    {
        grade = string.IsNullOrWhiteSpace(grade)
            ? "" : grade.Trim().ToUpperInvariant();
        var matching = GradeAware.Where(item => item.sentiment == desired &&
            (grade == "D" ? item.dWeight : item.cWeight) > 0f).ToList();
        if (matching.Count == 0) matching = GradeAware.ToList();
        var weighted = new List<Entry>();
        foreach (var entry in matching)
        {
            var weight = grade == "D" ? entry.dWeight : entry.cWeight;
            var copies = Math.Max(1, (int)Math.Round(weight * 10f));
            for (var index = 0; index < copies; index++) weighted.Add(entry);
        }
        var selected = weighted[(seed & int.MaxValue) % weighted.Count];
        templateId = selected.id;
        selectedSentiment = selected.sentiment;
        return english ? selected.en : selected.zh;
    }
}

[Serializable]
public sealed class HumanObservation
{
    public string id;
    public string topicId;
    public string observation;
    public float confidence;
    public PerceptionFact fact;
    public PerceptionFactKind factKind;
    public ListenerWordingLevel wordingLevel;
    public bool canUseQuestionPrefix;
    public bool canUseReplayPrefix;
    public bool canUseAgreementPrefix;
    public bool canUseMetaphor;
    public float weight;
}

[Serializable]
public sealed class ReleaseCommentTrace
{
    public string releaseId;
    public string planInstanceId;
    public ReleaseCommentSourceType sourceType;
    public bool specialEvent;
    public string eventName;
    public string sourceMethod;
    public string occupiedFamily;
    public string topicId;
    public string topicKind;
    public string targetGene;
    public float importance;
    public string subject;
    public string evidence;
    public string context;
    public string triggerReason;
    public string perspective;
    public string reactionType;
    public string identity;
    public bool metaphorAllowed;
    public bool professionalAnalysis;
    public string englishVoiceProfile;
    public string englishExpressionIntent;
    public string englishCommentShape;
    public string englishSlangToken;
    public int englishEmojiCount;
    public string trustedTimestamp;
    public string chosenAccount;
    public string observationId;
    public string humanObservation;
    public string observation;
    public string counterObservation;
    public string metaphor;
    public string personalReaction;
    public string templateId;
    public string templateSource;
    public string rawTemplate;
    public string filledText;
    public bool aiUsed;
    public bool aiFailed;
    public string aiRejectedReason;
    public bool fallbackUsed;
    public string fallbackSource;
    public string fallbackReason;
    public string gradePoolId;
    public string gradeSentiment;
    public string gradeTopicCompatibility;
    public bool gradeFactValidation;
    public string factKind;
    public string wordingLevel;
    public string observationEntryId;
    public string technicalityValidation;
    public string reactionTag;
    public string reactionPoolId;
    public string reactionFamily;
    public float reactionWeight;
    public bool contrarianReaction;
    public string finalText;
}

[Serializable]
public sealed class DiscussionTopic
{
    public string id;
    public string triggerType;
    public string targetGene;
    public float importance;
    public float controversy;
    public List<string> availablePerspectives = new List<string>();

    // Typed/runtime companions. The public fields above are the stable
    // boundary used by forum generation and serialization.
    public DiscussionTopicKind kind;
    public float salience;
    public string subject;
    public string evidence;
    public string context;
    public string triggerReason;
    public string detail;
    public string interpretation;
    // Expression material belongs to the topic/skeleton layer. A
    // HumanObservation stores only an audible content fact.
    public string counterExpression;
    public string metaphorExpression;
    public string personalExpression;
    public bool hasAudibleVocal;
    public bool hasBeat;
    public bool hasMultipleAudibleElements;
    public string focusGene;
    public AudienceReactionType reaction;
    public AudienceMemorableMoment memorableMoment;
    public List<DiscussionStance> perspectives = new List<DiscussionStance>();
    public List<PerceptionFact> perceptionFacts = new List<PerceptionFact>();
    public List<HumanObservation> observations = new List<HumanObservation>();
}

[Serializable]
public sealed class DiscussionProfile
{
    public bool english;
    public bool presenceEvidenceProvided;
    public bool hasAudibleVocal;
    public bool hasBeat;
    public int audibleBeatElementCount;
    public bool hasMultipleAudibleElements;
    public List<DiscussionTopic> topics = new List<DiscussionTopic>();

    public DiscussionTopic MainTopic => topics.FirstOrDefault();
}

[Serializable]
public sealed class CommentReaction
{
    public string planInstanceId;
    public string topicId;
    public string personality;
    public ReactionType reactionType;
    public string style;
    public string text;

    // Typed companions used before the final text is rendered.
    public DiscussionTopic topic;
    public DiscussionStance perspective;
    public ListenerIdentityId identity;
    public ReleaseAudienceLengthBand lengthBand;
    public bool casualAside;
    public bool freeListenerReaction;
    public bool gradeOverlay;
    public bool hasPlannedGradeSentiment;
    public GradeCommentSentiment gradeSentiment;
    public GradeCommentEntry gradeComment;
    public string gradeTopicCompatibility;
    public bool gradeFactValidation;
    public bool signatureRoast;
    public bool metaphorAllowed;
    public HumanObservation observation;
    public EnglishInternetVoicePlan englishVoice;
    public bool listenerReaction;
    public ListenerReactionTag listenerReactionTag;
    public string reactionPoolId;
    public string reactionFamily;
    public float reactionWeight;
    public bool contrarianReaction;
    public bool lowInformationReaction;
    public bool technicalReaction;
}

/// <summary>
/// Chooses what this release is actually about in public conversation. It is
/// intentionally allowed to omit beat, vocal, lyrics, mix, fan, or hater lanes.
/// Multiple perspectives may point at the same topic.
/// </summary>
public static class DiscussionTopicPolicy
{
    public static DiscussionProfile Build(AudiencePerception perception,
        string lyricAnchor, string lyricContext, bool lyricEvidenceAllowed)
    {
        var profile = new DiscussionProfile
        {
            english = perception != null && perception.english,
            presenceEvidenceProvided =
                perception?.presenceEvidenceProvided ?? false,
            hasAudibleVocal = perception?.hasAudibleVocal ?? false,
            hasBeat = perception?.hasBeat ?? false,
            audibleBeatElementCount =
                perception?.audibleBeatElementCount ?? 0,
            hasMultipleAudibleElements =
                perception?.hasMultipleAudibleElements ?? false
        };
        var candidates = new List<DiscussionTopic>();
        var traits = perception?.traits ?? new List<AudiencePerceivedTrait>();
        var lyricCue = traits.FirstOrDefault(item => item != null &&
            (item.id == AudienceTraitId.StrongStory ||
             item.id == AudienceTraitId.ThinStory ||
             item.id == AudienceTraitId.RepetitiveHook));
        if (lyricEvidenceAllowed &&
            (perception?.presenceEvidenceProvided != true ||
             perception.hasAudibleVocal) &&
            !string.IsNullOrWhiteSpace(lyricAnchor) &&
            lyricCue != null)
        {
            var story = Trait(traits, AudienceTraitId.StrongStory)?.salience ?? 0f;
            var emotion = Trait(traits, AudienceTraitId.RawEmotion)?.salience ?? 0f;
            var salience = Math.Min(100f, Math.Max(lyricCue.salience,
                68f + story * .20f + emotion * .10f));
            candidates.Add(FinalizeTopic(new DiscussionTopic
            {
                id = "lyric_line",
                triggerType = "memorable_lyric",
                kind = DiscussionTopicKind.LyricLine,
                salience = salience,
                subject = lyricAnchor.Trim(),
                evidence = profile.english
                    ? $"The performed lyric contains the exact line: \"{lyricAnchor.Trim()}\"."
                    : $"实际演唱确认存在这句：“{lyricAnchor.Trim()}”。",
                context = lyricContext ?? "",
                detail = profile.english ? "that line" : "这句",
                interpretation = lyricContext ?? "",
                focusGene = "lyrics.memorable_line",
                reaction = AudienceReactionType.Surprised,
                perspectives = new List<DiscussionStance>
                {
                    DiscussionStance.Resonates, DiscussionStance.Interprets,
                    DiscussionStance.Disagrees, DiscussionStance.Replays,
                    DiscussionStance.NoticesDelivery, DiscussionStance.Questions,
                    DiscussionStance.Defends
                }
            }, perception));
        }

        foreach (var trait in traits.Where(item => item != null))
        {
            var topic = FromTrait(trait, profile.english, perception);
            if (topic == null) continue;
            // Emotion around a strong lyric becomes another perspective on
            // that lyric instead of forcing a separate emotion category.
            if (topic.kind == DiscussionTopicKind.Emotion &&
                candidates.Any(item => item.kind == DiscussionTopicKind.LyricLine))
                continue;
            candidates.Add(topic);
        }

        foreach (var candidate in candidates.OrderByDescending(item => item.salience))
        {
            if (profile.topics.Any(item => SameSubjectFamily(item, candidate)))
                continue;
            profile.topics.Add(FinalizeTopic(candidate, perception));
            if (profile.topics.Count == 4) break;
        }
        // No synthetic "first impression" topic: when perception exposes no
        // valid subject, Plan() spends every slot on ordinary listener posts
        // instead of manufacturing opinions about a topic that was not found.
        return profile;
    }

    public static List<CommentReaction> Plan(int count,
        DiscussionProfile profile, int seed)
    {
        count = Math.Max(0, count);
        var result = new List<CommentReaction>();
        if (count == 0) return result;
        var topics = profile?.topics ?? new List<DiscussionTopic>();
        var allocation = Allocate(count, topics.Count);
        var allocations = allocation.topicCounts;
        var observationCursors = new Dictionary<DiscussionTopic, int>();
        var usedNaturalObservationIds = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        var questionStyleCount = 0;
        var questionStyleLimit = ReleaseListenerWordingPolicy
            .QuestionStyleLimit(count);
        for (var topicIndex = 0; topicIndex < allocations.Length; topicIndex++)
        {
            var topic = topics[topicIndex];
            var analyticalUsed = false;
            for (var index = 0; index < allocations[topicIndex]; index++)
            {
                // Perspective is sampled, not covered. Repetition is allowed,
                // and a topic never gets more than one professional analysis.
                var stance = PickPerspective(topic,
                    seed + topicIndex * 41 + index * 13, analyticalUsed,
                    questionStyleCount < questionStyleLimit);
                if (stance == DiscussionStance.Questions)
                    questionStyleCount++;
                var reactionType = ReactionFor(topic, stance, false);
                if (reactionType == ReactionType.Analytical)
                    analyticalUsed = true;
                var identity = IdentityFor(topic, stance);
                var metaphorAllowed = index ==
                    ((seed + topicIndex * 11 & int.MaxValue) %
                     Math.Max(1, allocations[topicIndex]));
                var observation = topic.kind ==
                                  DiscussionTopicKind.OverCompressed
                    ? ReleaseListenerWordingPolicy.PickObservation(
                        topic.perceptionFacts,
                        ReleaseListenerWordingPolicy.WordingLevelFor(identity),
                        stance, profile?.english ?? false,
                        seed + topicIndex * 71 + index * 29,
                        usedNaturalObservationIds)
                    : TakeNextObservation(topic, observationCursors, seed,
                        topicIndex, profile?.english ?? false,
                        metaphorAllowed);
                if (observation != null && topic.kind ==
                    DiscussionTopicKind.OverCompressed)
                    usedNaturalObservationIds.Add(observation.id);
                result.Add(new CommentReaction
                {
                    topicId = topic.id,
                    personality = identity.ToString(),
                    reactionType = reactionType,
                    style = stance == DiscussionStance.Observes
                        ? "one casual observation" : StyleFor(reactionType),
                    topic = topic,
                    perspective = stance,
                    identity = identity,
                    lengthBand = LengthFor(stance),
                    casualAside = false,
                    metaphorAllowed = metaphorAllowed,
                    observation = observation
                });
            }
        }
        for (var index = 0; index < allocation.freeListenerCount; index++)
        {
            var stance = FreeListenerPerspective(seed + index * 29);
            if (stance == DiscussionStance.Questions &&
                questionStyleCount >= questionStyleLimit)
                stance = DiscussionStance.Resonates;
            if (stance == DiscussionStance.Questions)
                questionStyleCount++;
            var reactionType = ReactionFor(null, stance, true);
            result.Add(new CommentReaction
            {
                topicId = "",
                personality = ListenerIdentityId.RandomScroller.ToString(),
                reactionType = reactionType,
                style = StyleFor(reactionType),
                topic = null,
                perspective = stance,
                identity = ListenerIdentityId.RandomScroller,
                lengthBand = ReleaseAudienceLengthBand.Short,
                casualAside = true,
                freeListenerReaction = true,
                observation = null
            });
        }
        return result;
    }

    private sealed class DiscussionAllocation
    {
        public int[] topicCounts;
        public int freeListenerCount;
    }

    private static DiscussionAllocation Allocate(int count, int topicCount)
    {
        topicCount = Math.Max(0, Math.Min(topicCount, count));
        // Low-information reactions are a deliberate part of the plan, not a
        // fallback after topic generation fails. Ceiling keeps 6 comments at
        // 3 casual posts and guarantees at least 40% for every count.
        var minimumFreeListeners = (int)Math.Ceiling(count * .40f);
        var topicBudget = Math.Max(0, count - minimumFreeListeners);
        var perTopicCap = count <= 6 ? 3 : count <= 8 ? 4 : 5;
        var usedTopics = Math.Min(topicCount, topicBudget);
        var result = new int[usedTopics];
        var remaining = topicBudget;
        while (remaining > 0 && result.Length > 0)
        {
            var added = false;
            for (var index = 0; index < result.Length && remaining > 0; index++)
            {
                if (result[index] >= perTopicCap) continue;
                result[index]++;
                remaining--;
                added = true;
            }
            if (!added) break;
        }
        return new DiscussionAllocation
        {
            topicCounts = result,
            freeListenerCount = count - result.Sum()
        };
    }

    private static DiscussionStance PickPerspective(DiscussionTopic topic,
        int seed, bool analyticalUsed, bool questionAllowed = true)
    {
        var available = topic?.perspectives ?? new List<DiscussionStance>();
        if (available.Count == 0) return analyticalUsed
            ? DiscussionStance.Questions : DiscussionStance.Observes;
        // Repeated entries are weights. There is intentionally no coverage
        // pass: a release may have no defender, critic, or analyst at all.
        var weighted = new[]
        {
            DiscussionStance.Questions, DiscussionStance.Questions,
            DiscussionStance.Replays, DiscussionStance.Replays,
            DiscussionStance.Resonates, DiscussionStance.Resonates,
            DiscussionStance.Jokes,
            DiscussionStance.Observes,
            DiscussionStance.Disagrees,
            DiscussionStance.Defends,
            DiscussionStance.Interprets,
            DiscussionStance.NoticesDelivery
        }.Where(available.Contains)
            .Where(stance => questionAllowed ||
                             stance != DiscussionStance.Questions)
            .Where(stance => !analyticalUsed ||
                ReactionFor(topic, stance, false) != ReactionType.Analytical)
            .ToList();
        if (weighted.Count == 0)
            weighted = available
                .Where(stance => questionAllowed ||
                                 stance != DiscussionStance.Questions)
                .Where(stance => !analyticalUsed ||
                    ReactionFor(topic, stance, false) !=
                    ReactionType.Analytical).ToList();
        if (weighted.Count == 0)
            weighted.Add(questionAllowed ? DiscussionStance.Questions :
                DiscussionStance.Observes);
        return weighted[(seed & int.MaxValue) % weighted.Count];
    }

    private static DiscussionStance FreeListenerPerspective(int seed)
    {
        var choices = new[]
        {
            DiscussionStance.Replays,
            DiscussionStance.Questions,
            DiscussionStance.Resonates,
            DiscussionStance.Disagrees,
            DiscussionStance.Replays,
            DiscussionStance.Jokes
        };
        return choices[(seed & int.MaxValue) % choices.Length];
    }

    private static DiscussionTopic FromTrait(AudiencePerceivedTrait trait,
        bool english, AudiencePerception perception)
    {
        if (perception?.presenceEvidenceProvided == true)
        {
            var requiresVocal = trait.id == AudienceTraitId.RawEmotion ||
                trait.id == AudienceTraitId.ThinStory ||
                trait.id == AudienceTraitId.RepetitiveHook ||
                trait.id == AudienceTraitId.VocalBuriedByBass ||
                trait.id == AudienceTraitId.ComplexFlow ||
                trait.id == AudienceTraitId.LooseFlow ||
                trait.id == AudienceTraitId.StrangeVocal ||
                trait.id == AudienceTraitId.StrongStory;
            if (requiresVocal && !perception.hasAudibleVocal) return null;
            if (trait.id == AudienceTraitId.CrowdedMix &&
                !perception.hasMultipleAudibleElements)
                return null;
            if (trait.id == AudienceTraitId.VocalBuriedByBass &&
                (!perception.hasBeat || !perception.hasAudibleVocal))
                return null;
        }
        var topic = new DiscussionTopic
        {
            id = trait.id.ToString().ToLowerInvariant(),
            salience = trait.salience,
            evidence = trait.text,
            context = "",
            triggerReason = trait.triggerReason ?? "",
            detail = trait.label,
            focusGene = trait.gene,
            reaction = trait.reaction,
            memorableMoment = perception?.memorableMoments.FirstOrDefault(item =>
                item != null && item.focusGene == trait.gene),
            hasAudibleVocal = perception?.hasAudibleVocal ?? false,
            hasBeat = perception?.hasBeat ?? false,
            hasMultipleAudibleElements =
                perception?.hasMultipleAudibleElements ?? false
        };
        switch (trait.id)
        {
            case AudienceTraitId.RawEmotion:
                topic.kind = DiscussionTopicKind.Emotion;
                topic.subject = english ? "the exposed emotion" : "藏不住的情绪";
                topic.perspectives.AddRange(new[] { DiscussionStance.Resonates,
                    DiscussionStance.Replays, DiscussionStance.Disagrees });
                break;
            case AudienceTraitId.RepetitiveHook:
            case AudienceTraitId.Catchy:
                topic.kind = DiscussionTopicKind.Hook;
                topic.subject = english ? "the recurring hook" : "反复出现的Hook";
                topic.perspectives.AddRange(new[] { DiscussionStance.Replays,
                    DiscussionStance.Jokes, DiscussionStance.Disagrees,
                    DiscussionStance.Questions, DiscussionStance.Defends });
                break;
            case AudienceTraitId.HeavyBass:
                topic.kind = DiscussionTopicKind.BassImpact;
                topic.subject = english ? "the low-end impact" : "低频压进来的感觉";
                topic.perspectives.AddRange(new[] { DiscussionStance.Replays,
                    DiscussionStance.Jokes, DiscussionStance.Disagrees,
                    DiscussionStance.Observes, DiscussionStance.Defends });
                break;
            case AudienceTraitId.VocalBuriedByBass:
                topic.kind = DiscussionTopicKind.MixCollision;
                topic.subject = english ? "the low end masking the vocal"
                    : "低频和人声争抢前景的位置";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Jokes, DiscussionStance.Disagrees,
                    DiscussionStance.Observes, DiscussionStance.Defends });
                break;
            case AudienceTraitId.ComplexFlow:
            case AudienceTraitId.LooseFlow:
                topic.kind = DiscussionTopicKind.VocalMoment;
                topic.subject = english ? "the way the vocal sits on the beat" : "人声在拍子上的落点";
                topic.perspectives.AddRange(new[] { DiscussionStance.NoticesDelivery,
                    DiscussionStance.Disagrees, DiscussionStance.Replays });
                break;
            case AudienceTraitId.StrangeVocal:
                topic.kind = DiscussionTopicKind.StrangeSound;
                topic.subject = english ? "the unusual vocal sound" : "那个奇怪的人声";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Jokes, DiscussionStance.Replays,
                    DiscussionStance.Disagrees, DiscussionStance.Defends });
                break;
            case AudienceTraitId.OvercompressedMix:
                topic.kind = DiscussionTopicKind.OverCompressed;
                topic.subject = english ? "the flattened dynamics"
                    : "被压平的强弱动态";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Disagrees, DiscussionStance.Observes,
                    DiscussionStance.Defends });
                break;
            case AudienceTraitId.ChaoticMix:
                topic.kind = DiscussionTopicKind.Chaos;
                topic.subject = english ? "the unstable sound relationships"
                    : "一直变化的声音关系";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Jokes, DiscussionStance.Disagrees,
                    DiscussionStance.Observes, DiscussionStance.Defends });
                break;
            case AudienceTraitId.CrowdedMix:
                topic.kind = DiscussionTopicKind.MixCollision;
                topic.subject = !topic.hasAudibleVocal
                    ? english ? "instrumental layers overlapping"
                        : "伴奏内部声部叠在一起的地方"
                    : english ? "the crowded collision of sounds"
                        : "几层声音撞在一起的地方";
                if (!topic.hasAudibleVocal)
                    topic.evidence = english
                        ? "At least two confirmed instrumental layers overlap tightly."
                        : "至少两个已确认的伴奏声部叠得很紧。";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Jokes, DiscussionStance.Disagrees,
                    DiscussionStance.Observes, DiscussionStance.Defends });
                break;
            case AudienceTraitId.StrongGroove:
                topic.kind = DiscussionTopicKind.Groove;
                topic.subject = english ? "the rhythm that makes you move" : "身体先跟上的律动";
                topic.perspectives.AddRange(new[] { DiscussionStance.Replays,
                    DiscussionStance.Resonates, DiscussionStance.Observes });
                break;
            case AudienceTraitId.DistinctiveSample:
                topic.kind = DiscussionTopicKind.SampleMoment;
                topic.subject = english ? "the opening sample" : "开头那个Sample";
                topic.perspectives.AddRange(new[] { DiscussionStance.Questions,
                    DiscussionStance.Replays, DiscussionStance.Jokes,
                    DiscussionStance.Observes });
                break;
            case AudienceTraitId.StrongStory:
            case AudienceTraitId.ThinStory:
                topic.kind = DiscussionTopicKind.LyricMeaning;
                topic.subject = english ? "what the lyrics are really saying" : "歌词到底在说谁";
                topic.perspectives.AddRange(new[] { DiscussionStance.Interprets,
                    DiscussionStance.Disagrees, DiscussionStance.Questions });
                break;
            case AudienceTraitId.MissingVocal:
            case AudienceTraitId.SparseArrangement:
            case AudienceTraitId.BeatOnly:
            case AudienceTraitId.EmptyRecording:
                topic.kind = DiscussionTopicKind.MissingVocal;
                topic.subject = english
                    ? "the missing audible center"
                    : "中间缺少的可听声部";
                topic.perspectives.AddRange(new[]
                {
                    DiscussionStance.Questions,
                    DiscussionStance.Observes,
                    DiscussionStance.Disagrees
                });
                break;
            default:
                return null;
        }
        return topic;
    }

    private static DiscussionTopic FinalizeTopic(DiscussionTopic topic,
        AudiencePerception perception)
    {
        if (topic == null) return null;
        if (string.IsNullOrWhiteSpace(topic.triggerType))
            topic.triggerType = TriggerTypeFor(topic.kind);
        topic.targetGene = string.IsNullOrWhiteSpace(topic.focusGene)
            ? "reaction" : topic.focusGene;
        topic.importance = Clamp01(topic.salience / 100f);
        var baseControversy = (perception?.controversy ?? 0f) / 100f;
        if (topic.kind == DiscussionTopicKind.StrangeSound ||
            topic.kind == DiscussionTopicKind.MixCollision)
            baseControversy += .1f;
        if (topic.perspectives.Contains(DiscussionStance.Disagrees))
            baseControversy += .08f;
        topic.controversy = Clamp01(baseControversy);
        topic.availablePerspectives = topic.perspectives
            .Select(item => item.ToString().ToLowerInvariant())
            .Distinct().ToList();
        topic.perceptionFacts = ReleaseListenerWordingPolicy.FactsFor(topic);
        // Migrated topics keep technical facts and listener wording separate.
        // Their NaturalObservation is selected only after a listener identity
        // and perspective are known.
        topic.observations = topic.perceptionFacts.Count > 0
            ? new List<HumanObservation>()
            : BuildHumanObservations(topic,
                perception != null && perception.english);
        return topic;
    }

    public static ReactionType ReactionForPerspective(DiscussionTopic topic,
        DiscussionStance perspective, bool casual = false) =>
        ReactionFor(topic, perspective, casual);

    private static HumanObservation TakeNextObservation(DiscussionTopic topic,
        IDictionary<DiscussionTopic, int> cursors, int seed, int topicIndex,
        bool english, bool metaphorAllowed)
    {
        if (topic?.observations == null || topic.observations.Count == 0)
            return null;
        int cursor;
        if (!cursors.TryGetValue(topic, out cursor))
            cursor = (seed + topicIndex * 31 & int.MaxValue) %
                     topic.observations.Count;
        for (var offset = 0; offset < topic.observations.Count; offset++)
        {
            var observation = topic.observations[(cursor + offset) %
                                                  topic.observations.Count];
            if (!metaphorAllowed &&
                ReleaseAudienceCommentPolicy.LooksLikeObviousMetaphor(
                    observation?.observation, english))
                continue;
            cursors[topic] = cursor + offset + 1;
            return observation;
        }
        return null;
    }

    private static List<HumanObservation> BuildHumanObservations(
        DiscussionTopic topic, bool english)
    {
        string[] observations;
        string counter;
        string metaphor;
        string personal;
        var subject = topic?.subject ?? (english ? "that line" : "这句");
        switch (topic?.kind)
        {
            case DiscussionTopicKind.LyricLine:
                observations = english ? new[]
                {
                    $"“{subject}” is the line that stayed",
                    "the line makes the earlier emotion click",
                    "those few words are easier to remember than the lines around them",
                    "attention shifts as soon as that line lands",
                    "the line is much clearer on the second listen",
                    "that line can stand on its own",
                    "the emotion finally has somewhere to land there"
                } : new[]
                {
                    $"“{subject}”这句一下留住了",
                    "这句落下来以后 前面的情绪才接上",
                    "这几个字比周围的句子更容易记住",
                    "唱到这里时注意力会被拉过去",
                    "第一次听只觉得顺 第二遍才听清这句",
                    "这句单独拿出来也能站住",
                    "前面的情绪到这里才有了落点"
                };
                counter = english ? "the line says it a little too directly"
                    : "这句说得有点太直了";
                metaphor = english ? "everything before it was a hallway and this line opened the door"
                    : "前面都在走廊里 到这句才把门推开";
                personal = english ? "I stopped scrolling when that line landed"
                    : "听到这里我突然不想划走了";
                break;
            case DiscussionTopicKind.LyricMeaning:
                observations = english ? new[]
                {
                    "the words keep circling the same unresolved thing",
                    "what is unsaid matters more than the explanation",
                    "the story feels personal without naming everything",
                    "the point seems to arrive between the lines",
                    "the writing keeps returning to one image",
                    "the feeling is clearer than the literal story",
                    "the verse sounds like an argument with himself"
                } : new[]
                {
                    "这些词一直绕着同一件没解决的事打转",
                    "没说出来的部分反而比解释更明显",
                    "故事没把一切讲完 但听起来很私人",
                    "真正的意思好像都落在句子中间",
                    "唱词一直回到同一个画面",
                    "情绪比字面故事更清楚",
                    "这一段听起来像在跟自己较劲"
                };
                counter = english ? "people may be reading more story into it than is there"
                    : "大家可能把这段想得比它实际更深";
                metaphor = english ? "the verse keeps knocking on a door it will not open"
                    : "这段像一直在敲一扇不肯开的门";
                personal = english ? "this sounds uncomfortably familiar"
                    : "这一段听着有点像我不愿意承认的事";
                break;
            case DiscussionTopicKind.VocalMoment:
                var loose = topic.id == AudienceTraitId.LooseFlow.ToString()
                    .ToLowerInvariant();
                observations = english
                    ? loose ? new[]
                    {
                        "the vocal keeps landing just beside the pocket",
                        "a few endings arrive after the drums",
                        "the words drag behind when the beat gets busier",
                        "some accents miss where the drums expect them",
                        "the timing feels looser on the second listen",
                        "the beat keeps moving before the line is finished",
                        "the vocal and drums almost meet but never settle"
                    } : new[]
                    {
                        "the vocal keeps changing position around the drums",
                        "the accents move before the pattern gets predictable",
                        "one phrase sits inside the beat and the next jumps outside",
                        "the delivery keeps taking different routes",
                        "the pocket changes more clearly on replay",
                        "the line endings keep reshaping the rhythm",
                        "the voice treats the drums like something to move around"
                    }
                    : loose ? new[]
                    {
                        "人声总落在拍子的旁边",
                        "有几个句尾比鼓晚到一点",
                        "鼓一忙起来 字就开始往后拖",
                        "有些重音没落在鼓等它的位置",
                        "第二遍更容易听出拍点有点松",
                        "句子还没说完 Beat已经往前走了",
                        "人声和鼓每次快碰上又散开"
                    } : new[]
                    {
                        "人声一直在鼓点周围换位置",
                        "重音还没变得可预测就又换了",
                        "上一句钻进拍子里 下一句又跳出去",
                        "唱法一直在换路线",
                        "第二遍更容易听出Pocket在变",
                        "每个句尾都在重新切节奏",
                        "这段人声像把鼓当成可以绕着走的东西"
                    };
                counter = english ? "the loose timing feels intentional to me"
                    : "我反而觉得这种松动是故意的";
                metaphor = english ? "the vocal and beat keep missing the same train"
                    : "人声和Beat像每站都错过同一班车";
                personal = english ? "the timing made me lean in instead of leave"
                    : "这个落点让我没划走 反而又听了一遍";
                break;
            case DiscussionTopicKind.Hook:
                observations = english ? new[]
                {
                    "the hook is still there after the song stops",
                    "the repeated phrase gets harder to ignore each time",
                    "the shortest part is doing most of the remembering",
                    "the hook arrives before I decide whether I like it",
                    "the repeat feels stronger on the second listen",
                    "one small pattern keeps pulling the song back",
                    "the chorus sticks without asking permission"
                } : new[]
                {
                    "歌停了以后Hook还在脑子里",
                    "那句每重复一次就更难忽略",
                    "最短的那一段反而最容易记住",
                    "还没想好喜不喜欢 Hook已经进来了",
                    "第二遍更容易被那个重复抓住",
                    "一个很小的循环一直把歌拉回来",
                    "副歌根本没问我就留下了"
                };
                counter = english ? "the hook repeats more than it develops"
                    : "这个Hook重复得比它展开得更多";
                metaphor = english ? "the hook moved into my head without paying rent"
                    : "这个Hook没交房租就住进脑子里了";
                personal = english ? "I caught myself repeating it after the song ended"
                    : "歌停了我才发现自己还在重复那句";
                break;
            case DiscussionTopicKind.BassImpact:
                var buried = topic.id == AudienceTraitId.VocalBuriedByBass
                    .ToString().ToLowerInvariant();
                observations = english
                    ? buried ? new[]
                    {
                        "the low end stays pressed against the vocal",
                        "the drums and voice are both fighting for the front",
                        "the vocal loses room whenever the bass fills out",
                        "the words get harder to separate from the low end",
                        "the masking is easier to notice on replay",
                        "the voice has almost nowhere to step back",
                        "the bass keeps touching every vocal phrase"
                    } : new[]
                    {
                        "the low end arrives before everything else",
                        "the desk reacts before the opinion does",
                        "the bass keeps pushing air through the whole track",
                        "the first low hit changes the size of the song",
                        "the weight is clearer on the second listen",
                        "the drums feel built around the low end",
                        "the bass never really leaves the foreground"
                    }
                    : buried ? new[]
                    {
                        "低频一直贴着人声走",
                        "鼓和人声都在抢最前面的位置",
                        "低频一铺满 人声就快没地方站了",
                        "有些字已经很难和低频分开",
                        "第二遍才听出是低频一直压着人声",
                        "人声几乎没有往后退的空间",
                        "每句人声旁边都贴着一层低频"
                    } : new[]
                    {
                        "低频比别的声音更早冲进来",
                        "低频进来时桌子先有反应",
                        "Bass从头到尾都在往外推空气",
                        "第一下低频进来以后歌突然变大了",
                        "第二遍更容易听出那层重量",
                        "整套鼓像是围着低频搭起来的",
                        "低频几乎一直站在最前面"
                    };
                counter = english ? "I actually like the low end taking up that much room"
                    : "我反而喜欢低频占这么多位置";
                metaphor = english ? "the bass walked in and moved everyone else's chair"
                    : "低频一进门就把别人的椅子都挪了";
                personal = english ? "that first low hit made me replay it"
                    : "第一下低频过来我就倒回去了";
                break;
            case DiscussionTopicKind.MixCollision:
                if (!topic.hasAudibleVocal)
                {
                    observations = english ? new[]
                    {
                        "two instrumental layers occupy the same space",
                        "one instrumental tail overlaps the next entrance",
                        "two instrumental layers peak at the same moment",
                        "the instrumental layers leave little room between them"
                    } : new[]
                    {
                        "两个伴奏声部占着同一块空间",
                        "前一层伴奏的尾音叠到了下一层入口",
                        "两个伴奏声部在同一时刻顶到前面",
                        "伴奏声部之间几乎没有留下空间"
                    };
                    counter = english
                        ? "the instrumental collision gives the beat its weight"
                        : "这几层伴奏撞在一起反而撑住了重量";
                    metaphor = english
                        ? "two instrumental layers keep reaching for the same chair"
                        : "两层伴奏一直在抢同一把椅子";
                    personal = english
                        ? "I noticed the overlap before anything else"
                        : "我最先听到的就是伴奏内部叠在一起";
                    break;
                }
                observations = english ? new[]
                {
                    "the drums and vocal are both pushed to the front",
                    "several layers arrive without leaving each other room",
                    "the crowded part gets narrower the louder it becomes",
                    "it is hard to tell which sound is supposed to step back",
                    "the lack of space is clearer on the second listen",
                    "every layer seems to want the center",
                    "the mix feels tightest when everything enters together"
                } : new[]
                {
                    "鼓和人声都被推到了最前面",
                    "几层声音一起进来 谁也没给谁留位置",
                    "越响的地方听起来反而越窄",
                    "很难听出到底该让哪一层往后站",
                    "第二遍才发现问题是空间一直不够",
                    "感觉每条轨都想站C位",
                    "所有东西一起上来时最容易听出拥挤"
                };
                counter = english ? "I actually like everything being packed together like that"
                    : "我反而挺喜欢所有东西挤在一起的感觉";
                metaphor = english ? "every track is trying to get through the same door"
                    : "每条轨都在抢同一扇门";
                personal = english ? "the crowding should bother me but I kept listening"
                    : "明明这么挤 我还是没舍得划走";
                break;
            case DiscussionTopicKind.Chaos:
                observations = english ? new[]
                {
                    "the sound relationships change before a pattern settles",
                    "the section keeps switching what deserves attention",
                    "one idea starts before the previous direction resolves",
                    "the hierarchy changes from moment to moment",
                    "the structure feels less predictable on replay"
                } : new[]
                {
                    "声音关系还没稳定就又换了方向",
                    "这一段一直在换谁该被注意",
                    "上一个方向还没收住 下一个想法就开始了",
                    "声音主次几乎每个瞬间都在变",
                    "第二遍听结构还是很难预测"
                };
                counter = english
                    ? "the instability is the part that gives it character"
                    : "这种不稳定反而是它最有性格的地方";
                metaphor = english
                    ? "the arrangement keeps changing the map while it moves"
                    : "编排像边走边改地图";
                personal = english
                    ? "I lost the structure but remembered the turn"
                    : "结构跟丢了 但那次转向我记住了";
                break;
            case DiscussionTopicKind.StrangeSound:
                observations = english ? new[]
                {
                    "the vocal shape changes before the ear can settle",
                    "one voice sound keeps pulling focus from the words",
                    "the strangest tone is also the easiest part to remember",
                    "the voice bends in a way the beat does not prepare for",
                    "the odd sound becomes clearer on replay",
                    "the vocal keeps turning into a different texture",
                    "one small vocal detail changes the whole character"
                } : new[]
                {
                    "耳朵还没适应 人声形状就又变了",
                    "有个音色一直把注意力从字上拉走",
                    "最怪的那个声音反而最好记",
                    "人声拐的那一下 Beat完全没提前打招呼",
                    "第二遍才听清那个怪声音怎么进来的",
                    "人声一直在变成另一种质感",
                    "一个很小的人声细节把整首的性格改了"
                };
                counter = english ? "the weird voice is the part that gives the song an identity"
                    : "我反而觉得这个怪声音才让歌有了身份";
                metaphor = english ? "the vocal sounds like it changed masks mid-line"
                    : "人声像唱到一半突然换了张面具";
                personal = english ? "I came back just to hear that odd sound again"
                    : "我回来就是想再听一次那个怪声音";
                break;
            case DiscussionTopicKind.Groove:
                observations = english ? new[]
                {
                    "the drums make the head move before the hook arrives",
                    "the rhythm keeps pulling the next beat forward",
                    "the pocket feels more physical than complicated",
                    "the groove gets easier once the body follows it",
                    "the bounce is clearer on the second listen",
                    "the drums leave just enough space to move",
                    "the rhythm keeps its grip without getting louder"
                } : new[]
                {
                    "Hook还没来 鼓已经让人开始点头了",
                    "节奏一直把下一拍往前拉",
                    "这个Pocket不复杂 但身体会先有反应",
                    "身体跟上以后这段突然顺了",
                    "第二遍更容易听出那层弹性",
                    "鼓刚好留了一点能跟着动的空间",
                    "节奏没变得更响 但一直抓着人"
                };
                counter = english ? "the groove works but it never really changes"
                    : "律动是顺 但后面没有再往前走";
                metaphor = english ? "the drums keep tugging the sleeve on every beat"
                    : "鼓像每一拍都在拽一下袖子";
                personal = english ? "I noticed my head moving before I had an opinion"
                    : "我还没想好怎么评价 头已经开始动了";
                break;
            case DiscussionTopicKind.SampleMoment:
                observations = english ? new[]
                {
                    "the opening sound catches the ear before the drums",
                    "one sample gives the track its first bit of character",
                    "the sample changes how the next sound is heard",
                    "the opening detail is small but hard to forget",
                    "the sample is easier to place on the second listen",
                    "the track feels different as soon as that sound appears",
                    "the first texture does more work than its length suggests"
                } : new[]
                {
                    "开头那个声音比鼓更早抓住耳朵",
                    "一个Sample先把整首的性格立住了",
                    "那个采样让后面进来的声音都变了",
                    "开头细节很短 但很难忘",
                    "第二遍才听清Sample落在哪里",
                    "那个声音一出现 整首的气质就换了",
                    "第一层质感很短 做的事却不少"
                };
                counter = english ? "the sample draws more attention than the song around it"
                    : "这个Sample抢走的注意力比它帮到的还多";
                metaphor = english ? "the sample is a strange sign above an ordinary door"
                    : "这个Sample像普通门上挂了一块很怪的招牌";
                personal = english ? "the opening sound is why I stayed"
                    : "我没划走就是因为开头那个声音";
                break;
            case DiscussionTopicKind.MissingVocal:
                var emptyRecording = topic.id == AudienceTraitId.EmptyRecording
                    .ToString().ToLowerInvariant();
                var sparse = topic.id == AudienceTraitId.SparseArrangement
                    .ToString().ToLowerInvariant();
                observations = english
                    ? emptyRecording ? new[]
                    {
                        "there is almost no clearly audible content",
                        "most of the timeline stays nearly empty",
                        "no stable foreground element arrives",
                        "the audible level remains extremely low"
                    } : sparse ? new[]
                    {
                        "the middle stays noticeably open",
                        "one layer is barely present",
                        "the arrangement has a large empty center",
                        "the backing leaves more space than it fills"
                    } : new[]
                    {
                        "the backing track stays present while the vocal is barely audible",
                        "most of the version is carried by the instrumental",
                        "the vocal rarely enters the foreground",
                        "the center remains open above the backing track"
                    }
                    : emptyRecording ? new[]
                    {
                        "这版几乎没有清楚可听的内容",
                        "大部分时间都接近空白",
                        "没有稳定的前景声部进入",
                        "整体可听电平一直很低"
                    } : sparse ? new[]
                    {
                        "中间空得很明显",
                        "有一层声音几乎没有出现",
                        "编排中央留着很大一块空位",
                        "伴奏留下的空间比填满的更多"
                    } : new[]
                    {
                        "伴奏一直在 人声几乎没怎么进来",
                        "这版大部分时间只剩伴奏",
                        "人声很少进入前景",
                        "伴奏上方一直留着明显空位"
                    };
                counter = english ? "the open center is the clearest thing here"
                    : "最明显的就是中间那块空位";
                metaphor = english ? "the backing waits for a center that never arrives"
                    : "伴奏像一直在等一个没有进来的中心";
                personal = english ? "I kept waiting for another layer to enter"
                    : "我一直在等另一层声音进来";
                break;
            default:
                observations = english ? new[]
                {
                    "the feeling arrives before the meaning",
                    "the voice sounds more exposed than polished",
                    "one small lift changes the mood",
                    "the emotion is clearer when nothing else changes",
                    "the vulnerable part stands out more on replay",
                    "the performance holds back and then lets something through",
                    "the song feels closest when the voice stops protecting itself"
                } : new[]
                {
                    "意思还没听清 情绪已经先到了",
                    "人声听起来更像露出来了 而不是修漂亮了",
                    "一个很小的抬起把气氛改了",
                    "别的东西没变时 情绪反而最明显",
                    "第二遍更容易听出那点没藏住的东西",
                    "演唱先收着 后面才漏出一点情绪",
                    "声音不再保护自己的时候离人最近"
                };
                counter = english ? "the emotion feels pushed harder than it needs to be"
                    : "这个情绪用力得有点超过需要了";
                metaphor = english ? "the voice sounds like a crack in a closed window"
                    : "人声像关着的窗上突然裂了一条缝";
                personal = english ? "that exposed moment caught me off guard"
                    : "那点没藏住的情绪突然碰到我了";
                break;
        }

        if (topic?.kind != DiscussionTopicKind.MissingVocal)
            observations = observations.Concat(
                SupplementalObservations(
                    topic?.kind ?? DiscussionTopicKind.Emotion,
                    english)).Take(12).ToArray();
        topic.counterExpression = counter;
        topic.metaphorExpression = metaphor;
        topic.personalExpression = personal;
        var result = new List<HumanObservation>();
        for (var index = 0; index < observations.Length; index++)
        {
            var fact = NormalizeContentObservation(observations[index],
                english);
            if (!topic.hasAudibleVocal &&
                ReleaseAudienceCommentPolicy.RequiresAudibleVocal(fact))
                continue;
            if (!topic.hasMultipleAudibleElements &&
                ReleaseAudienceCommentPolicy.ClaimsUnverifiedLayerCollision(
                    fact))
                continue;
            result.Add(new HumanObservation
            {
                id = $"{topic.id}_observation_{index + 1}",
                topicId = topic.id,
                observation = fact,
                confidence = Math.Max(.35f, topic.importance)
            });
        }
        return result;
    }

    private static string NormalizeContentObservation(string value, bool english)
    {
        var result = (value ?? "").Trim();
        if (english)
        {
            foreach (var prefix in new[]
                     {
                         "I think ", "I feel ", "feels like ",
                         "on replay I noticed that ",
                         "only caught on replay that "
                     })
                if (result.StartsWith(prefix,
                        StringComparison.OrdinalIgnoreCase))
                    result = result.Substring(prefix.Length).Trim();
            result = result.Replace(" is clearer on the second listen", "")
                .Replace(" is clearer on replay", "")
                .Replace(" becomes clearer on replay", "").Trim();
            return result;
        }

        if (result == "很难听出到底该让哪一层往后站")
            return "没有一层明显往后站";
        if (result == "所有东西一起上来时最容易听出拥挤")
            return "所有东西一起上来时最拥挤";
        foreach (var prefix in new[]
                 {
                     "第一次听只觉得顺 第二遍才听清",
                     "第二遍才听出来", "第二遍才发现问题是",
                     "第二遍才发现", "第二遍才听出是",
                     "第二遍才听出", "第二遍才听清",
                     "第二遍听",
                     "第二遍更容易听出", "第二遍更明显",
                     "第二遍更容易被",
                     "我反而觉得", "我觉得", "感觉", "是不是"
                 })
            if (result.StartsWith(prefix, StringComparison.Ordinal))
            {
                result = result.Substring(prefix.Length).Trim();
                break;
            }
        result = result.Replace("更有感觉", "更有情绪")
            .Replace("那个感觉", "那股情绪").Trim();
        return string.IsNullOrWhiteSpace(result) ? (value ?? "").Trim() : result;
    }

    private static IEnumerable<string> SupplementalObservations(
        DiscussionTopicKind kind, bool english)
    {
        switch (kind)
        {
            case DiscussionTopicKind.LyricLine:
                return english ? new[]
                {
                    "the last few words carry more weight than the opening",
                    "the verse turns from description into a statement there",
                    "everything circles until that moment finally says it plainly",
                    "the words look simple but sound heavier when performed",
                    "the silence after the line is doing part of the work"
                } : new[]
                {
                    "最后几个字比开头更有分量",
                    "这一句把整段从叙述变成了表态",
                    "前后都在绕 到这里才肯说清楚",
                    "字面很简单 唱出来却比读起来重",
                    "这句结束后的留白也在说话"
                };
            case DiscussionTopicKind.LyricMeaning:
                return english ? new[]
                {
                    "the first half explains while the second half admits",
                    "the repeated thing is not an answer but the same hesitation",
                    "the story stops exactly where it gets hardest to explain",
                    "the more specific words seem to avoid the real question",
                    "the lack of a conclusion is why the verse lingers"
                } : new[]
                {
                    "前半像解释 后半更像承认",
                    "反复出现的不是答案 是同一个犹豫",
                    "故事故意停在最难说清的地方",
                    "越具体的词反而越像在躲真正的问题",
                    "这段没有下结论 所以才一直留着"
                };
            case DiscussionTopicKind.VocalMoment:
                return english ? new[]
                {
                    "the starts and endings of the lines carry different weight",
                    "the vocal moves farther off the center beat as it goes",
                    "the pauses catch more attention than the continuous phrases",
                    "moving one accent changes the shape of the whole line",
                    "one breath opens more rhythm than another syllable would"
                } : new[]
                {
                    "句头和句尾踩的是两种力气",
                    "越往后人声越敢离开正拍",
                    "停顿比连续唱的时候更抓耳",
                    "重音换位置以后整句的形状也变了",
                    "有一下呼吸反而把节奏撑开了"
                };
            case DiscussionTopicKind.Hook:
                return english ? new[]
                {
                    "the hook feels more natural the second time it returns",
                    "the melody stays still while each return gains weight",
                    "the stickiest part is the small turn at the end",
                    "the ear starts waiting for it before the verse finishes",
                    "the repetition eventually becomes part of the rhythm"
                } : new[]
                {
                    "Hook第二次回来时比第一次更自然",
                    "旋律没变 但每次回来重量都不一样",
                    "最黏人的不是整句 是最后那个转弯",
                    "主歌还没结束 耳朵已经在等它回来",
                    "重复到后面已经成了节奏的一部分"
                };
            case DiscussionTopicKind.BassImpact:
                return english ? new[]
                {
                    "the low end lingers after the kick has already landed",
                    "the heaviest bass moment is not actually the loudest one",
                    "the drum shape appears as soon as the bass pulls back",
                    "each bass return shifts the vocal a little",
                    "headphones reveal how closely the low end follows everything"
                } : new[]
                {
                    "Kick落下去以后低频还多留了一会儿",
                    "低频最重的时候反而不是最响的地方",
                    "Bass一收 鼓的轮廓才露出来",
                    "每次低频回来 人声的位置都变了一点",
                    "耳机里更容易听出低频贴得有多近"
                };
            case DiscussionTopicKind.MixCollision:
                return english ? new[]
                {
                    "the first half has room before the later layers narrow it",
                    "the mix suddenly exhales whenever the vocal stops",
                    "the tightest point comes while the previous tails are still there",
                    "one layer stepping back would open the whole section",
                    "the layers sit closer together in headphones than on speakers"
                } : new[]
                {
                    "前半段还有空间 后面一起进来就变窄了",
                    "人声一停 混音突然松了一口气",
                    "最挤的不是最响那一下 是尾音还没走的时候",
                    "有一层往后退一点 整段可能就会打开",
                    "耳机里几层声音贴得比外放更近"
                };
            case DiscussionTopicKind.Chaos:
                return english ? new[]
                {
                    "the section changes direction before the first idea resolves",
                    "attention jumps between sounds without a stable hierarchy",
                    "the second half follows a different internal logic",
                    "the transitions make the structure harder to predict"
                } : new[]
                {
                    "第一个想法还没收住 整段就换了方向",
                    "注意力在声音之间跳 主次一直没稳定",
                    "后半段突然换了一套内部逻辑",
                    "几次转场让结构越来越难预测"
                };
            case DiscussionTopicKind.StrangeSound:
                return english ? new[]
                {
                    "the odd tone appears for less time than the memory of it",
                    "the voice sounds familiar until one edge bends away",
                    "the strangest detail sits quietly behind the main phrase",
                    "the sound changes character more than it changes pitch",
                    "removing that small oddity would make the section too ordinary"
                } : new[]
                {
                    "那个怪音色出现得很短 记得却很久",
                    "人声本来很熟悉 到边缘突然拐了一下",
                    "最奇怪的细节其实藏在主句后面",
                    "那个声音变的是性格 不只是音高",
                    "少了这点古怪 这一段反而会太普通"
                };
            case DiscussionTopicKind.Groove:
                return english ? new[]
                {
                    "the groove settles in more through the gaps than the hits",
                    "the snare pulls the body back while the kick pushes ahead",
                    "the smallest pause makes the next beat feel faster",
                    "the rhythm loosens right when the section could feel repetitive",
                    "the bounce survives even when the drums briefly thin out"
                } : new[]
                {
                    "这段律动更靠空隙站住 不是只靠重拍",
                    "Snare往回拽 Kick又在往前推",
                    "最小的那个停顿让下一拍突然变快了",
                    "快要重复的时候 节奏刚好松了一下",
                    "鼓暂时变少以后 那层弹性还在"
                };
            case DiscussionTopicKind.SampleMoment:
                return english ? new[]
                {
                    "the sample leaves before the ear finishes placing it",
                    "the next drum hit feels different because of the opening texture",
                    "the sound is tucked lower than its effect suggests",
                    "a tiny cut in the sample gives the entrance its shape",
                    "the opening would feel much flatter without that brief texture"
                } : new[]
                {
                    "Sample先走了 耳朵还没来得及认清它",
                    "因为开头那层质感 下一下鼓也听着不一样",
                    "那个声音藏得不高 影响却很明显",
                    "采样里一个很小的切口把开场形状做出来了",
                    "少了那一下 开头会平很多"
                };
            default:
                return english ? new[]
                {
                    "the held-back moment feels more exposed than the loud one",
                    "the emotion changes when the voice stops pushing",
                    "one unfinished ending carries more feeling than a clean finish",
                    "the quietest phrase is where the performance feels closest",
                    "the feeling remains even after the words become unclear"
                } : new[]
                {
                    "收着唱的地方比最响的时候更露出来",
                    "人声不再往前推时 情绪反而变了",
                    "一个没收干净的句尾比唱完整更有感觉",
                    "最轻的那句反而离人最近",
                    "字听不清以后 那个感觉还留着"
                };
        }
    }

    private static string TriggerTypeFor(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.LyricLine: return "memorable_lyric";
            case DiscussionTopicKind.LyricMeaning: return "lyric_meaning";
            case DiscussionTopicKind.VocalMoment: return "vocal_delivery";
            case DiscussionTopicKind.Hook: return "repeated_hook";
            case DiscussionTopicKind.BassImpact: return "bass_impact";
            case DiscussionTopicKind.MixCollision: return "mix_collision";
            case DiscussionTopicKind.OverCompressed: return "over_compressed";
            case DiscussionTopicKind.Chaos: return "mix_chaos";
            case DiscussionTopicKind.StrangeSound: return "strange_sound";
            case DiscussionTopicKind.Groove: return "groove";
            case DiscussionTopicKind.SampleMoment: return "distinctive_sample";
            case DiscussionTopicKind.MissingVocal: return "missing_vocal";
            default: return "emotional_exposure";
        }
    }

    private static ReactionType ReactionFor(DiscussionTopic topic,
        DiscussionStance perspective, bool casual)
    {
        switch (perspective)
        {
            case DiscussionStance.Resonates:
                return topic != null &&
                       (topic.kind == DiscussionTopicKind.LyricLine ||
                        topic.kind == DiscussionTopicKind.LyricMeaning)
                    ? ReactionType.Nostalgic : ReactionType.Emotional;
            case DiscussionStance.Questions:
                return topic != null &&
                       (topic.kind == DiscussionTopicKind.StrangeSound ||
                        topic.kind == DiscussionTopicKind.MixCollision ||
                        topic.kind == DiscussionTopicKind.Chaos)
                    ? ReactionType.Confused : ReactionType.Curious;
            case DiscussionStance.Interprets:
            case DiscussionStance.NoticesDelivery:
                return ReactionType.Analytical;
            case DiscussionStance.Observes: return ReactionType.Curious;
            case DiscussionStance.Disagrees: return ReactionType.Critical;
            case DiscussionStance.Replays: return ReactionType.Shock;
            case DiscussionStance.Jokes: return ReactionType.Funny;
            case DiscussionStance.Defends: return ReactionType.Defensive;
            default: return casual ? ReactionType.Confused : ReactionType.Curious;
        }
    }

    private static string StyleFor(ReactionType reaction)
    {
        switch (reaction)
        {
            case ReactionType.Shock: return "short replay reaction";
            case ReactionType.Confused: return "brief confused question";
            case ReactionType.Emotional: return "personal emotional response";
            case ReactionType.Nostalgic: return "quiet personal association";
            case ReactionType.Funny: return "short forum joke";
            case ReactionType.Defensive: return "brief pushback";
            case ReactionType.Critical: return "blunt disagreement";
            case ReactionType.Curious: return "ordinary listener question";
            default: return "one concrete observation";
        }
    }

    private static DiscussionStance CasualPerspective(int seed)
    {
        var choices = new[]
        {
            DiscussionStance.Questions,
            DiscussionStance.Jokes,
            DiscussionStance.Replays
        };
        return choices[(seed & int.MaxValue) % choices.Length];
    }

    private static float Clamp01(float value) =>
        Math.Max(0f, Math.Min(1f, value));

    private static bool SameSubjectFamily(DiscussionTopic first,
        DiscussionTopic second) =>
        first.kind == second.kind ||
        (first.kind == DiscussionTopicKind.LyricLine &&
         second.kind == DiscussionTopicKind.LyricMeaning ||
         first.kind == DiscussionTopicKind.LyricMeaning &&
         second.kind == DiscussionTopicKind.LyricLine);

    private static ListenerIdentityId IdentityFor(DiscussionTopic topic,
        DiscussionStance stance)
    {
        if (stance == DiscussionStance.Interprets)
            return ListenerIdentityId.BarReader;
        if (stance == DiscussionStance.NoticesDelivery)
            return ListenerIdentityId.FlowWatcher;
        if (stance == DiscussionStance.Defends)
            return ListenerIdentityId.LoyalFan;
        if (stance == DiscussionStance.Disagrees)
            return ListenerIdentityId.Skeptic;
        if (stance == DiscussionStance.Resonates)
            return topic.kind == DiscussionTopicKind.LyricLine
                ? ListenerIdentityId.LyricResonator
                : ListenerIdentityId.LateNightListener;
        if (stance == DiscussionStance.Observes &&
            (topic.kind == DiscussionTopicKind.MixCollision ||
             topic.kind == DiscussionTopicKind.BassImpact ||
             topic.kind == DiscussionTopicKind.OverCompressed ||
             topic.kind == DiscussionTopicKind.Chaos))
            return ListenerIdentityId.Producer;
        return stance == DiscussionStance.Replays
            ? ListenerIdentityId.HookLooper : ListenerIdentityId.RandomScroller;
    }

    private static ReleaseAudienceLengthBand LengthFor(DiscussionStance stance)
    {
        return stance == DiscussionStance.Interprets ||
               stance == DiscussionStance.NoticesDelivery
            ? ReleaseAudienceLengthBand.Long
            : stance == DiscussionStance.Jokes || stance == DiscussionStance.Questions
                ? ReleaseAudienceLengthBand.Short
                : ReleaseAudienceLengthBand.Medium;
    }

    private static AudiencePerceivedTrait Trait(
        IEnumerable<AudiencePerceivedTrait> traits, AudienceTraitId id) =>
        traits.FirstOrDefault(item => item != null && item.id == id);
}

[Serializable]
public sealed class DiscussionCommentSkeleton
{
    public string id;
    public string topicKind;
    public string perspective;
    public string reaction;
    public string identity;
    public string trigger;
    public string zh;
    public string en;
}

// LEGACY: ordinary release comments are generated by
// ListenerReactionCommentPolicy. This renderer remains for compatibility with
// existing tests, traces and previously serialized data.
public static class DiscussionCommentSkeletonPolicy
{
    public static List<DiscussionCommentSkeleton> Parse(string csv)
    {
        var result = new List<DiscussionCommentSkeleton>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        var lines = csv.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 1; index < lines.Length; index++)
        {
            var fields = ParseRow(lines[index]);
            if (fields.Count < 8) continue;
            result.Add(new DiscussionCommentSkeleton
            {
                id = fields[0].Trim(), topicKind = fields[1].Trim().ToLowerInvariant(),
                perspective = fields[2].Trim().ToLowerInvariant(),
                reaction = fields[3].Trim().ToLowerInvariant(),
                identity = fields[4].Trim().ToLowerInvariant(),
                trigger = fields[5].Trim().ToLowerInvariant(),
                zh = fields[6].Trim(), en = fields[7].Trim()
            });
        }
        return result;
    }

    public static string Render(IEnumerable<DiscussionCommentSkeleton> source,
        CommentReaction plan, bool english, int seed)
    {
        string ignored;
        return Render(source, plan, english, seed, out ignored);
    }

    public static string Render(IEnumerable<DiscussionCommentSkeleton> source,
        CommentReaction plan, bool english, int seed, out string templateId)
    {
        string ignored;
        return Render(source, plan, english, seed, out templateId, out ignored);
    }

    public static string Render(IEnumerable<DiscussionCommentSkeleton> source,
        CommentReaction plan, bool english, int seed, out string templateId,
        out string rawTemplate)
    {
        templateId = "";
        rawTemplate = "";
        if (plan?.topic == null) return "";
        var kind = plan.topic.kind.ToString().ToLowerInvariant();
        var perspective = plan.perspective.ToString().ToLowerInvariant();
        var reaction = plan.reactionType.ToString().ToLowerInvariant();
        var identity = plan.identity.ToString().ToLowerInvariant();
        var trigger = (plan.topic.triggerType ?? "").Trim().ToLowerInvariant();
        var matches = (source ?? new DiscussionCommentSkeleton[0])
            .Where(item => (item.topicKind == "any" || item.topicKind == kind) &&
                           (item.perspective == "any" || item.perspective == perspective) &&
                           (item.reaction == "any" || item.reaction == reaction) &&
                           (item.identity == "any" || item.identity == identity) &&
                           (item.trigger == "any" || item.trigger == trigger) &&
                           (plan.metaphorAllowed ||
                            !TemplateFor(item, english).Contains("{metaphor}")) &&
                           !UsesLegacyFactPlaceholder(TemplateFor(item, english)) &&
                           (!TemplateFor(item, english).Contains("{interpretation}") ||
                            !string.IsNullOrWhiteSpace(plan.topic.interpretation) ||
                            !string.IsNullOrWhiteSpace(plan.topic.context)))
            .OrderByDescending(item => Specificity(item, kind, perspective,
                reaction, identity, trigger))
            .ThenBy(item => StableHash(item.id) ^ seed).ToList();
        if (matches.Count == 0) return "";
        templateId = matches[0].id;
        var template = TemplateFor(matches[0], english);
        rawTemplate = template ?? "";
        var observation = plan.observation;
        var rendered = (template ?? "")
            .Replace("{observation}", observation?.observation ?? "")
            .Replace("{counterObservation}",
                plan.topic.counterExpression ?? "")
            .Replace("{metaphor}", plan.topic.metaphorExpression ?? "")
            .Replace("{personalReaction}",
                plan.topic.personalExpression ?? "")
            .Replace("  ", " ").Trim();
        if (!plan.metaphorAllowed &&
            ReleaseAudienceCommentPolicy.LooksLikeObviousMetaphor(
                rendered, english))
        {
            templateId = "";
            rawTemplate = "";
            return "";
        }
        return rendered;
    }

    private static string TemplateFor(DiscussionCommentSkeleton skeleton,
        bool english) => english ? skeleton?.en ?? "" : skeleton?.zh ?? "";

    private static int Specificity(DiscussionCommentSkeleton skeleton,
        string kind, string perspective, string reaction, string identity,
        string trigger)
    {
        var score = 0;
        if (skeleton.topicKind == kind) score += 4;
        if (skeleton.perspective == perspective) score += 4;
        if (skeleton.trigger == trigger) score += 4;
        if (skeleton.reaction == reaction) score += 2;
        if (skeleton.identity == identity) score += 1;
        return score;
    }

    private static bool UsesLegacyFactPlaceholder(string template)
    {
        if (string.IsNullOrWhiteSpace(template)) return false;
        return template.Contains("{subject}") ||
               template.Contains("{detail}") ||
               template.Contains("{lyric}") ||
               template.Contains("{moment}") ||
               template.Contains("{interpretation}") ||
               template.Contains("{context}");
    }

    private static List<string> ParseRow(string row)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < row.Length; index++)
        {
            var character = row[index];
            if (character == '"')
            {
                if (quoted && index + 1 < row.Length && row[index + 1] == '"')
                { current.Append('"'); index++; }
                else quoted = !quoted;
            }
            else if (character == ',' && !quoted)
            { fields.Add(current.ToString()); current.Length = 0; }
            else current.Append(character);
        }
        fields.Add(current.ToString());
        return fields;
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in value ?? "") hash = hash * 31 + character;
            return hash & int.MaxValue;
        }
    }
}
