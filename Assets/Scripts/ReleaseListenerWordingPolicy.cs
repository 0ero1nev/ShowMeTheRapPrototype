using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public enum PerceptionFactKind
{
    FlatDynamics,
    SoftTransient,
    ConstantIntensity,
    HeavyBass,
    BassMasking,
    SparseVocal,
    VocalBuried,
    LooseFlow,
    TightGroove,
    RepetitiveHook,
    StrangeSound,
    MixCrowded,
    StrongEmotion,
    ThinStory,
    StrongStory
}

public enum ListenerWordingLevel
{
    Casual,
    MusicAware,
    Professional
}

[Serializable]
public sealed class PerceptionFact
{
    public string id;
    public PerceptionFactKind kind;
    public float confidence;
    public string debugDescription;
    public bool allowCasual;
    public bool allowMusicAware;
    public bool allowProfessional;
}

[Serializable]
public sealed class NaturalObservationEntry
{
    public string id;
    public PerceptionFactKind factKind;
    public ListenerWordingLevel wordingLevel;
    public string zh;
    public string en;
    public bool canUseQuestionPrefix;
    public bool canUseReplayPrefix;
    public bool canUseAgreementPrefix;
    public bool canUseMetaphor;
    public float weight;

    // Empty means the wording works for any perspective. Perspective-specific
    // wording is preferred so a stance changes the sentence, not only a prefix.
    public DiscussionStance[] perspectives = new DiscussionStance[0];
}

/// <summary>
/// Converts private perception facts into language that a particular listener
/// could plausibly use. Audio metrics and debug descriptions never leave this
/// boundary.
/// </summary>
public static class ReleaseListenerWordingPolicy
{
    private static readonly NaturalObservationEntry[] OverCompressionEntries =
    {
        E("flat_casual_critical", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Casual, "这版听着有点太平了",
            "this one feels kinda flat", false, false, false, false, 1.2f,
            DiscussionStance.Disagrees, DiscussionStance.Observes),
        E("flat_casual_question", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Casual, "整段都一个劲",
            "the whole thing stays at one intensity", true, false, false,
            false, 1f, DiscussionStance.Questions),
        E("flat_casual_replay", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Casual, "第二遍才发现前后起伏真的很少",
            "second listen and the whole thing still feels flat", false,
            false, false, false, 1f, DiscussionStance.Replays),
        E("flat_casual_defend", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Casual, "起伏不大但我还挺喜欢这股劲",
            "it stays pretty flat but i kinda like the energy", false,
            false, false, false, 1f, DiscussionStance.Defends,
            DiscussionStance.Resonates),
        E("flat_casual_plain", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Casual, "这块听着没什么高低",
            "this part does not rise or fall much", false, true, false,
            false, .9f),

        E("flat_music_critical", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.MusicAware, "这版动态有点太平",
            "the dynamics feel a little flat here", false, false, false,
            false, 1.2f, DiscussionStance.Disagrees,
            DiscussionStance.Observes),
        E("flat_music_question", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.MusicAware, "强弱变化没拉开",
            "the loud and soft parts never really separate", true, false,
            false, false, 1f, DiscussionStance.Questions),
        E("flat_music_replay", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.MusicAware, "第二遍才听出整体起伏有点小",
            "on replay the lack of movement stands out", false, false,
            false, false, 1f, DiscussionStance.Replays),
        E("flat_music_defend", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.MusicAware, "动态不大但这股持续感挺合适",
            "the dynamics are narrow but the steady push works", false,
            false, false, false, 1f, DiscussionStance.Defends),
        E("flat_music_plain", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.MusicAware, "整体起伏有点小",
            "there is not much dynamic movement", false, true, false,
            false, .9f),

        E("flat_pro_critical", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Professional, "动态范围压得有点窄",
            "the dynamic range feels a little squeezed", false, false,
            false, false, 1.2f, DiscussionStance.Disagrees,
            DiscussionStance.Observes),
        E("flat_pro_question", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Professional, "强弱差被压缩吃掉了一些",
            "compression is taking away some of the contrast", false,
            false, false, false, 1f, DiscussionStance.Questions),
        E("flat_pro_replay", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Professional, "再听一遍动态还是收得太紧",
            "on replay the dynamics still feel over-controlled", false,
            false, false, false, 1f, DiscussionStance.Replays),
        E("flat_pro_defend", PerceptionFactKind.FlatDynamics,
            ListenerWordingLevel.Professional, "压缩很重但整体推进感还在",
            "the compression is heavy but the forward motion survives",
            false, false, false, false, 1f, DiscussionStance.Defends),

        E("soft_casual_critical", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Casual, "鼓没那么弹了",
            "drums feel kinda flat here", true, true, false, false, 1.2f,
            DiscussionStance.Disagrees, DiscussionStance.Observes,
            DiscussionStance.Questions),
        E("soft_casual_plain", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Casual, "鼓进来的时候有点闷",
            "this part feels a little dull", true, true, false, false, 1f),
        E("soft_casual_hit", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Casual, "这一下没顶起来",
            "the hit does not pop as much", true, true, false, false, 1f),
        E("soft_casual_replay", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Casual, "第二遍听鼓还是有点软",
            "second listen and the drums still feel soft", false, false,
            false, false, 1f, DiscussionStance.Replays),
        E("soft_casual_defend", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Casual, "鼓是软了点但不耽误我继续听",
            "the drums are soft but i am still listening", false, false,
            false, false, 1f, DiscussionStance.Defends),

        E("soft_music_critical", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.MusicAware, "鼓的冲击感弱了一点",
            "the drums lost some punch", true, true, false, false, 1.2f,
            DiscussionStance.Disagrees, DiscussionStance.Observes,
            DiscussionStance.Questions),
        E("soft_music_attack", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.MusicAware, "起音没那么明显",
            "the attack feels softer here", true, true, false, false, 1f),
        E("soft_music_plain", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.MusicAware, "这版鼓的攻击感有点少",
            "the drums could use a little more attack", false, false,
            false, false, 1f),
        E("soft_music_replay", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.MusicAware, "再听一次鼓点还是不够弹",
            "on replay the drums still need more punch", false, false,
            false, false, 1f, DiscussionStance.Replays),
        E("soft_music_defend", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.MusicAware, "攻击感少一点反而更贴这段情绪",
            "the softer attack actually fits the mood", false, false,
            false, false, 1f, DiscussionStance.Defends),

        E("soft_pro_critical", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Professional, "瞬态被压掉了一些",
            "the transients are getting flattened", false, false, false,
            false, 1.2f, DiscussionStance.Disagrees,
            DiscussionStance.Observes),
        E("soft_pro_attack", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Professional, "起音被压缩吃掉了",
            "compression is eating the attack a bit", false, false, false,
            false, 1f),
        E("soft_pro_edge", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Professional, "瞬态边缘有点钝",
            "the transient edges feel softened", false, false, false,
            false, 1f),
        E("soft_pro_defend", PerceptionFactKind.SoftTransient,
            ListenerWordingLevel.Professional, "瞬态收得紧但鼓的轮廓还在",
            "the transients are tight but the drum shape is still there",
            false, false, false, false, 1f, DiscussionStance.Defends),

        E("constant_casual_critical", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Casual, "听久了有点累",
            "this gets tiring after a while", false, false, false, false,
            1.2f, DiscussionStance.Disagrees, DiscussionStance.Observes),
        E("constant_casual_question", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Casual, "一直这么顶着",
            "it stays pushed the whole time", true, false, false, false,
            1f, DiscussionStance.Questions),
        E("constant_casual_plain", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Casual, "整段都差不多一个劲",
            "the whole section has the same push", false, false, false,
            false, 1f),
        E("constant_casual_replay", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Casual, "第二遍还是觉得整段太满",
            "second listen and it still feels full the whole way", false,
            false, false, false, 1f, DiscussionStance.Replays),
        E("constant_casual_defend", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Casual, "一直顶着但这股劲我能接受",
            "it stays pushed but that energy works for me", false, false,
            false, false, 1f, DiscussionStance.Defends),

        E("constant_music_critical", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.MusicAware, "整段力度变化有点少",
            "the intensity barely changes through the section", false,
            false, false, false, 1.2f, DiscussionStance.Disagrees,
            DiscussionStance.Observes),
        E("constant_music_question", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.MusicAware, "听感一直维持在同一个强度",
            "the intensity stays in the same place", true, false, false,
            false, 1f, DiscussionStance.Questions),
        E("constant_music_replay", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.MusicAware, "再听一遍力度还是没怎么变化",
            "on replay the intensity still barely moves", false, false,
            false, false, 1f, DiscussionStance.Replays),
        E("constant_music_defend", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.MusicAware, "力度变化少但持续感挺稳",
            "there is little intensity change but the drive feels steady",
            false, false, false, false, 1f, DiscussionStance.Defends),

        E("constant_pro_critical", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Professional, "平均能量维持得太平",
            "the average energy stays too even", false, false, false,
            false, 1.2f, DiscussionStance.Disagrees,
            DiscussionStance.Observes),
        E("constant_pro_plain", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Professional, "压缩后的强度变化不够明显",
            "the compressed section lacks intensity movement", false,
            false, false, false, 1f),
        E("constant_pro_defend", PerceptionFactKind.ConstantIntensity,
            ListenerWordingLevel.Professional, "平均能量很稳但没有完全压死",
            "the average energy is steady without fully crushing the shape",
            false, false, false, false, 1f, DiscussionStance.Defends)
    };

    private static NaturalObservationEntry E(string id,
        PerceptionFactKind factKind, ListenerWordingLevel level, string zh,
        string en, bool question, bool replay, bool agreement,
        bool metaphor, float weight, params DiscussionStance[] perspectives)
    {
        return new NaturalObservationEntry
        {
            id = id,
            factKind = factKind,
            wordingLevel = level,
            zh = zh,
            en = en,
            canUseQuestionPrefix = question,
            canUseReplayPrefix = replay,
            canUseAgreementPrefix = agreement,
            canUseMetaphor = metaphor,
            weight = weight,
            perspectives = perspectives ?? new DiscussionStance[0]
        };
    }

    public static List<PerceptionFact> FactsFor(DiscussionTopic topic)
    {
        if (topic == null || topic.kind != DiscussionTopicKind.OverCompressed)
            return new List<PerceptionFact>();
        var confidence = Math.Max(0f, Math.Min(1f, topic.importance > 0f
            ? topic.importance : topic.salience / 100f));
        return new List<PerceptionFact>
        {
            Fact("overcompression_flat_dynamics", PerceptionFactKind.FlatDynamics,
                confidence, "compression high + dynamic range low"),
            Fact("overcompression_soft_transient", PerceptionFactKind.SoftTransient,
                confidence, "compression high + transient contrast reduced"),
            Fact("overcompression_constant_intensity",
                PerceptionFactKind.ConstantIntensity, confidence,
                "compression high + intensity remains constant")
        };
    }

    private static PerceptionFact Fact(string id, PerceptionFactKind kind,
        float confidence, string debugDescription)
    {
        return new PerceptionFact
        {
            id = id,
            kind = kind,
            confidence = confidence,
            debugDescription = debugDescription,
            allowCasual = true,
            allowMusicAware = true,
            allowProfessional = true
        };
    }

    public static ListenerWordingLevel WordingLevelFor(
        ListenerIdentityId identity)
    {
        if (identity == ListenerIdentityId.Producer)
            return ListenerWordingLevel.Professional;
        if (identity == ListenerIdentityId.BarReader ||
            identity == ListenerIdentityId.FlowWatcher)
            return ListenerWordingLevel.MusicAware;
        return ListenerWordingLevel.Casual;
    }

    public static List<NaturalObservationEntry> GetNaturalObservations(
        PerceptionFactKind fact, ListenerWordingLevel level,
        DiscussionStance perspective, bool english)
    {
        var exact = OverCompressionEntries.Where(entry =>
            entry.factKind == fact && entry.wordingLevel == level &&
            entry.perspectives.Contains(perspective)).ToList();
        var general = OverCompressionEntries.Where(entry =>
            entry.factKind == fact && entry.wordingLevel == level &&
            entry.perspectives.Length == 0).ToList();
        var result = exact.Concat(general).Where(entry =>
            !string.IsNullOrWhiteSpace(english ? entry.en : entry.zh)).ToList();
        return result;
    }

    public static HumanObservation PickObservation(
        IEnumerable<PerceptionFact> facts, ListenerWordingLevel level,
        DiscussionStance perspective, bool english, int seed,
        ISet<string> excludedIds = null)
    {
        var availableFacts = (facts ?? new PerceptionFact[0]).Where(fact =>
            fact != null && IsAllowed(fact, level)).ToList();
        if (availableFacts.Count == 0) return null;
        var start = (seed & int.MaxValue) % availableFacts.Count;
        for (var factOffset = 0; factOffset < availableFacts.Count;
             factOffset++)
        {
            var fact = availableFacts[(start + factOffset) %
                                      availableFacts.Count];
            var entries = GetNaturalObservations(fact.kind, level,
                perspective, english);
            if (entries.Count == 0) continue;
            var weighted = new List<NaturalObservationEntry>();
            foreach (var entry in entries)
            {
                var copies = Math.Max(1, (int)Math.Round(entry.weight * 10f));
                for (var index = 0; index < copies; index++) weighted.Add(entry);
            }
            var entryStart = (seed + factOffset * 37 & int.MaxValue) %
                             weighted.Count;
            for (var entryOffset = 0; entryOffset < weighted.Count;
                 entryOffset++)
            {
                var entry = weighted[(entryStart + entryOffset) %
                                     weighted.Count];
                if (excludedIds != null && excludedIds.Contains(entry.id))
                    continue;
                var text = english ? entry.en : entry.zh;
                string reason;
                if (!ValidateTechnicalityForPersona(text, level, english,
                        out reason))
                    continue;
                return new HumanObservation
                {
                    id = entry.id,
                    topicId = fact.id,
                    observation = text,
                    confidence = fact.confidence,
                    fact = fact,
                    factKind = fact.kind,
                    wordingLevel = level,
                    canUseQuestionPrefix = entry.canUseQuestionPrefix,
                    canUseReplayPrefix = entry.canUseReplayPrefix,
                    canUseAgreementPrefix = entry.canUseAgreementPrefix,
                    canUseMetaphor = entry.canUseMetaphor,
                    weight = entry.weight
                };
            }
        }
        return null;
    }

    private static bool IsAllowed(PerceptionFact fact,
        ListenerWordingLevel level)
    {
        if (level == ListenerWordingLevel.Casual) return fact.allowCasual;
        if (level == ListenerWordingLevel.MusicAware)
            return fact.allowMusicAware;
        return fact.allowProfessional;
    }

    public static bool ValidateTechnicalityForPersona(string text,
        ListenerWordingLevel level, bool english, out string reason)
    {
        reason = "PASS";
        if (string.IsNullOrWhiteSpace(text))
        {
            reason = "empty wording";
            return false;
        }
        var universal = english ? new[]
        {
            "in some sense", "which causes", "the results show",
            "compression =", "dynamicrange ="
        } : new[]
        {
            "是不是我一个人觉得", "平均电平不动时", "响和轻的地方",
            "几乎落在同一个", "反而变钝", "整体呈现", "从而导致",
            "可能是因为", "听起来像是因为", "在某种程度上"
        };
        if (ContainsAny(text, universal))
        {
            reason = "AI-like explanatory wording";
            return false;
        }
        string[] banned;
        if (level == ListenerWordingLevel.Casual)
            banned = english ? new[]
            {
                "average level", "dynamic range", "transient", "lufs",
                "rms", "compression ratio", "frequency band", "masking"
            } : new[]
            {
                "平均电平", "电平", "动态范围", "瞬态", "起音", "频段",
                "压缩比", "响度", "masking", "transient", "dynamic range",
                "lufs", "rms", "peak"
            };
        else if (level == ListenerWordingLevel.MusicAware)
            banned = english ? new[]
            {
                "lufs", "rms", "compression ratio", "spectral analysis",
                "average level"
            } : new[]
            {
                "rms", "lufs", "平均电平", "压缩比", "频谱"
            };
        else
            banned = english ? new[]
            {
                "compression =", "dynamicrange =", "analysis shows",
                "detected value"
            } : new[]
            {
                "是不是我一个人觉得", "整体呈现", "从而导致",
                "检测结果", "检测值"
            };
        if (!ContainsAny(text, banned)) return true;
        reason = "technical vocabulary exceeds " + level;
        return false;
    }

    private static bool ContainsAny(string text, IEnumerable<string> values)
    {
        return values.Any(value => text.IndexOf(value,
            StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static bool IsQuestionStyle(string text, bool english)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (english)
        {
            var lower = text.TrimStart().ToLowerInvariant();
            return lower.StartsWith("is it") || lower.StartsWith("does anyone") ||
                   lower.StartsWith("anyone else") || lower.StartsWith("wait is") ||
                   text.Contains("?");
        }
        var trimmed = text.TrimStart();
        return trimmed.StartsWith("是不是") ||
               trimmed.StartsWith("等下 是不是") ||
               trimmed.StartsWith("我怎么感觉") ||
               trimmed.StartsWith("有没有人觉得") ||
               trimmed.StartsWith("有人也觉得") || trimmed.Contains("？");
    }

    public static int QuestionStyleLimit(int commentCount)
    {
        if (commentCount <= 6) return 1;
        if (commentCount <= 9) return 2;
        return 3;
    }

    public static bool HasPatternCollision(string template,
        string observation, bool english)
    {
        if (string.IsNullOrWhiteSpace(template) ||
            string.IsNullOrWhiteSpace(observation)) return false;
        var markers = english ? new[]
        {
            "second listen", "on replay", "is it just me", "i think",
            "feels like", "wait"
        } : new[]
        {
            "第二遍", "是不是", "我觉得", "感觉", "我反而", "等下"
        };
        return markers.Any(marker =>
            template.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0 &&
            observation.IndexOf(marker,
                StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static string SafeFallback(PerceptionFactKind fact,
        ListenerWordingLevel level, bool english)
    {
        var candidates = GetNaturalObservations(fact, level,
            DiscussionStance.Observes, english);
        var entry = candidates.FirstOrDefault(item =>
            !item.canUseQuestionPrefix && !item.canUseReplayPrefix);
        if (entry == null) entry = candidates.FirstOrDefault();
        if (entry != null) return english ? entry.en : entry.zh;
        return english ? "this part feels a little flat"
            : "这块听着有点太平了";
    }
}

[Serializable]
public sealed class ReleaseListenerSkeleton
{
    public string id;
    public string wordingLevel;
    public string perspective;
    public string patternType;
    public bool allowQuestion;
    public string zh;
    public string en;
}

public static class ReleaseListenerSkeletonPolicy
{
    public static List<ReleaseListenerSkeleton> Parse(string csv)
    {
        var result = new List<ReleaseListenerSkeleton>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        var lines = csv.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 1; index < lines.Length; index++)
        {
            var fields = ParseRow(lines[index]);
            if (fields.Count < 7) continue;
            result.Add(new ReleaseListenerSkeleton
            {
                id = fields[0].Trim(),
                wordingLevel = fields[1].Trim().ToLowerInvariant(),
                perspective = fields[2].Trim().ToLowerInvariant(),
                patternType = fields[3].Trim().ToLowerInvariant(),
                allowQuestion = string.Equals(fields[4].Trim(), "true",
                    StringComparison.OrdinalIgnoreCase),
                zh = fields[5].Trim(),
                en = fields[6].Trim()
            });
        }
        return result;
    }

    public static string Render(IEnumerable<ReleaseListenerSkeleton> source,
        HumanObservation observation, DiscussionStance perspective,
        ListenerWordingLevel level, bool english, int seed,
        out string skeletonId, out string rawTemplate)
    {
        skeletonId = "";
        rawTemplate = "";
        if (observation == null) return "";
        var perspectiveKey = perspective.ToString().ToLowerInvariant();
        var levelKey = level.ToString().ToLowerInvariant();
        var candidates = (source ?? new ReleaseListenerSkeleton[0]).Where(item =>
                item.wordingLevel == levelKey &&
                (item.perspective == "any" ||
                 item.perspective == perspectiveKey) &&
                Compatible(item, observation, perspective))
            .OrderByDescending(item => item.perspective == perspectiveKey)
            .ThenBy(item => StableHash(item.id) ^ seed).ToList();
        foreach (var candidate in candidates)
        {
            var template = english ? candidate.en : candidate.zh;
            if (ReleaseListenerWordingPolicy.HasPatternCollision(template,
                    observation.observation, english))
                continue;
            var rendered = (template ?? "").Replace("{observation}",
                observation.observation ?? "").Replace("  ", " ").Trim();
            if (string.IsNullOrWhiteSpace(rendered)) continue;
            skeletonId = candidate.id;
            rawTemplate = template ?? "";
            return rendered;
        }
        return "";
    }

    private static bool Compatible(ReleaseListenerSkeleton skeleton,
        HumanObservation observation, DiscussionStance perspective)
    {
        if (skeleton.patternType == "question")
            return skeleton.allowQuestion &&
                   observation.canUseQuestionPrefix &&
                   perspective == DiscussionStance.Questions;
        if (skeleton.patternType == "replay")
            return observation.canUseReplayPrefix &&
                   perspective == DiscussionStance.Replays;
        if (skeleton.patternType == "agreement")
            return observation.canUseAgreementPrefix &&
                   perspective == DiscussionStance.Defends;
        return skeleton.patternType == "direct";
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

    private static List<string> ParseRow(string row)
    {
        var result = new List<string>();
        var builder = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < row.Length; index++)
        {
            var character = row[index];
            if (character == '"')
            {
                if (quoted && index + 1 < row.Length && row[index + 1] == '"')
                {
                    builder.Append('"');
                    index++;
                }
                else quoted = !quoted;
            }
            else if (character == ',' && !quoted)
            {
                result.Add(builder.ToString());
                builder.Length = 0;
            }
            else builder.Append(character);
        }
        result.Add(builder.ToString());
        return result;
    }
}
