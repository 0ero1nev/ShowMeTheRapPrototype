using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public enum WeaknessHitState
{
    Miss,
    PossibleHit,
    Hit
}

[Serializable]
public sealed class DissWeaknessScoringConfig
{
    public float legacyRuleWeight = .20f;
    public float conceptWeight = .30f;
    public float exampleWeight = .20f;
    public float aiWeight = .30f;
    public float hitThreshold = .68f;
    public float possibleThreshold = .48f;
    public float strongRuleThreshold = .85f;
    public float strongConceptThreshold = .92f;
    public float aiGateThreshold = .18f;
    // A local model needs time to process the full weakness prompt and finish
    // the non-streamed JSON response. The previous 800 ms budget routinely
    // aborted healthy Ollama requests before their first complete response.
    public float aiTimeBudgetSeconds = 4f;
    // Draft checks start only after the player pauses, so normal typing does
    // not create one inference request per keystroke.
    public float aiDraftDebounceSeconds = .90f;
    public int aiDraftMaximumAttempts = 2;

    public static readonly DissWeaknessScoringConfig Default =
        new DissWeaknessScoringConfig();
}

[Serializable]
public sealed class DissRuleMatchResult
{
    public float score;
    public bool targetFound;
    public bool attackFound;
    public bool relatedFound;
    public bool positiveExampleFound;
    public bool negativeExampleFound;
    public List<string> matchedTerms = new List<string>();
}

[Serializable]
public sealed class DissConceptMatchResult
{
    public float score;
    public float targetScore;
    public float explicitTargetScore;
    public float implicitTargetScore;
    public float weaknessScore;
    public float weaknessMeaningScore;
    public float relationScore;
    public float opponentDirectedScore;
    public float negativeIntentScore;
    public float contradictionPenalty;
    public bool impliedTarget;
    public bool strongSemanticPatternEvidence;
    public string matchedImplicitTargetPatternId;
    public List<string> matchedConcepts = new List<string>();
    public List<string> matchedTerms = new List<string>();
}

[Serializable]
public sealed class DissExampleMatchResult
{
    public float score;
    public float positiveSimilarity;
    public float negativeSimilarity;
}

[Serializable]
public sealed class AiWeaknessJudgement
{
    public bool targetMatched;
    public bool weaknessMatched;
    public bool opponentDirected;
    public bool contradiction;
    public float confidence;
    public string reason;
}

[Serializable]
public sealed class WeaknessMatchResult
{
    public string weaknessId;
    public WeaknessHitState state;
    public float finalScore;
    public float preAiScore;
    public float hitThreshold = .68f;
    public float possibleHitThreshold = .48f;
    public float legacyRuleScore;
    public float conceptScore;
    public float exampleScore;
    public float aiScore;
    public float targetScore;
    public float explicitTargetScore;
    public float implicitTargetScore;
    public float weaknessScore;
    public float weaknessMeaningScore;
    public float opponentDirectedScore;
    public float negativeIntentScore;
    public float contradictionPenalty;
    public bool aiAvailable;
    public bool strongDirectMatch;
    public bool strongSemanticPatternEvidence;
    public string matchedImplicitTargetPatternId;
    public bool creativeBonus;
    public string bestWindow;
    public int bestWindowStartLine;
    public int bestWindowEndLine;
    public List<string> matchedConcepts = new List<string>();
    public List<string> matchedTerms = new List<string>();
    public string aiReason;

    public bool IsHit => state == WeaknessHitState.Hit ||
                         state == WeaknessHitState.PossibleHit &&
                         targetScore >= .65f &&
                         opponentDirectedScore >= .60f &&
                         contradictionPenalty < .30f;

    public bool StrongEvidence => strongDirectMatch ||
                                  strongSemanticPatternEvidence;

    public bool ShouldRunAi
    {
        get
        {
            var config = DissWeaknessScoringConfig.Default;
            return !StrongEvidence &&
                   contradictionPenalty < .70f &&
                   preAiScore >= config.aiGateThreshold;
        }
    }
}

public sealed class DissContextWindow
{
    public string text;
    public int startLine;
    public int endLine;
}

public static class DissWeaknessProfileAdapter
{
    public static string[] Targets(DissWeakness weakness)
    {
        return Effective(weakness.targetConcepts,
            weakness.coreKeywordsCN, weakness.coreKeywordsEN);
    }

    public static string[] Weaknesses(DissWeakness weakness)
    {
        return Effective(weakness.weaknessConcepts,
            weakness.attackKeywordsCN, weakness.attackKeywordsEN);
    }

    public static string[] Related(DissWeakness weakness)
    {
        return Effective(weakness.relatedConcepts,
            weakness.relatedKeywordsCN, weakness.relatedKeywordsEN);
    }

    public static string[] PositiveExamples(DissWeakness weakness)
    {
        return Combined(weakness.positiveExamples,
            weakness.exampleHitsCN, weakness.exampleHitsEN);
    }

    public static string[] NegativeExamples(DissWeakness weakness)
    {
        return Combined(weakness.negativeExamples,
            weakness.exampleMissesCN, weakness.exampleMissesEN);
    }

    private static string[] Combined(string[] current,
        params string[][] legacy)
    {
        var values = new List<string>();
        if (current != null)
            for (var index = 0; index < current.Length; index++)
                if (!values.Contains(current[index])) values.Add(current[index]);
        for (var groupIndex = 0; groupIndex < legacy.Length; groupIndex++)
            if (legacy[groupIndex] != null)
                for (var index = 0; index < legacy[groupIndex].Length; index++)
                    if (!values.Contains(legacy[groupIndex][index]))
                        values.Add(legacy[groupIndex][index]);
        return values.ToArray();
    }

    private static string[] Effective(string[] current, params string[][] legacy)
    {
        if (current != null && current.Length > 0) return current;
        var values = new List<string>();
        for (var groupIndex = 0; groupIndex < legacy.Length; groupIndex++)
            if (legacy[groupIndex] != null)
                for (var index = 0; index < legacy[groupIndex].Length; index++)
                    if (!values.Contains(legacy[groupIndex][index]))
                        values.Add(legacy[groupIndex][index]);
        return values.ToArray();
    }
}

public static class DissTextNormalizer
{
    public static string Normalize(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return string.Empty;
        var value = source.Normalize(NormalizationForm.FormKC)
            .ToLowerInvariant()
            .Replace('’', '\'')
            .Replace('‘', '\'')
            .Replace('`', '\'')
            .Replace('，', ',')
            .Replace('。', '.')
            .Replace('！', '!')
            .Replace('？', '?')
            .Replace('；', ';')
            .Replace('：', ':');
        value = Regex.Replace(value, @"\baint\b", "ain't");
        value = Regex.Replace(value, @"\s+", " ");
        return value.Trim();
    }
}

public static class DissContextWindowBuilder
{
    public static List<string> SplitLines(string source)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(source)) return result;
        var pieces = source.Split(new[]
        {
            '\r', '\n', '。', '！', '!', ';', '；'
        }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < pieces.Length; index++)
        {
            var line = pieces[index].Trim();
            if (!string.IsNullOrWhiteSpace(line)) result.Add(line);
        }
        if (result.Count == 0) result.Add(source.Trim());
        return result;
    }

    public static List<DissContextWindow> Build(string source)
    {
        var lines = SplitLines(source);
        var result = new List<DissContextWindow>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < lines.Count; index++)
            Add(result, seen, lines[index], index, index);
        for (var index = 0; index + 1 < lines.Count; index++)
            Add(result, seen, lines[index] + "\n" + lines[index + 1],
                index, index + 1);
        if (lines.Count > 1)
            Add(result, seen, string.Join("\n", lines.ToArray()),
                0, lines.Count - 1);
        return result;
    }

    private static void Add(List<DissContextWindow> windows,
        HashSet<string> seen, string text, int start, int end)
    {
        var normalized = DissTextNormalizer.Normalize(text);
        if (normalized.Length == 0 || !seen.Add(normalized)) return;
        windows.Add(new DissContextWindow
        {
            text = text.Trim(), startLine = start, endLine = end
        });
    }
}

public static class DissConceptNormalizer
{
    public static HashSet<string> Concepts(string source,
        List<string> matchedTerms = null)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var evidence = DissSemanticConceptDictionary.Match(source,
            matchedTerms);
        foreach (var concept in evidence.Keys) result.Add(concept);
        return result;
    }

    public static bool HasNegativeAuthenticity(string source)
    {
        return Concepts(source).Contains("FAKE_OR_COUNTERFEIT");
    }

    public static float ContradictionPenalty(string source)
    {
        var text = DissTextNormalizer.Normalize(source);
        if (Regex.IsMatch(text,
                @"(?:可|并|绝对|根本)?不是(?:假|假的|假货|山寨|仿品|高仿)"))
            return 1f;
        if (Regex.IsMatch(text, @"谁说.{0,14}(?:假|山寨|仿品|高仿)"))
            return 1f;
        if (Regex.IsMatch(text,
                @"(?:确实|其实|本来|明明|我看倒|我看还)(?:是|都)?(?:真|真的|真货|正品)"))
            return 1f;
        if (!HasNegativeAuthenticity(text) &&
            Regex.IsMatch(text,
                @"(?:链子|金链|项链|珠宝|chain|chains|necklace).{0,8}(?:是|都|are|is)\s*(?:真|真的|真货|正品|real|genuine)"))
            return 1f;
        if (Regex.IsMatch(text,
                @"(?:没有|没|从没|并没)(?:有)?(?:偷|抄|抄袭|模仿|照搬|复制).{0,8}(?:任何|别人|人的)?") ||
            Regex.IsMatch(text,
                @"\b(?:didn't|never|did not)\s+(?:steal|copy|bite|imitate)\b"))
            return 1f;
        if (text.Contains("货真价实") ||
            Regex.IsMatch(text, @"\b(?:not|ain't)\s+fake\b") ||
            Regex.IsMatch(text, @"\b(?:is|are)\s+(?:actually\s+)?(?:real|genuine)\b") &&
            !Regex.IsMatch(text, @"\bnone\s+of"))
            return 1f;
        var self = Regex.IsMatch(text,
            @"(?:我的|我这|我那|\bmy\b|\bmine\b)");
        var opponent = Regex.IsMatch(text, @"(?:你|你的|你那|\byou\b|\byour\b)");
        return self && !opponent ? 1f : 0f;
    }

    public static float OpponentDirection(string source)
    {
        var text = DissTextNormalizer.Normalize(source);
        var opponent = Regex.IsMatch(text, @"(?:你|你的|你那|\byou\b|\byour\b|\bbro\b)");
        var self = Regex.IsMatch(text,
            @"(?:我的|我这|我那|\bmy\b|\bmine\b)");
        if (opponent) return 1f;
        if (self) return .1f;
        return .75f;
    }

    public static bool ContainsTerm(string source, string term)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(term))
            return false;
        var haystack = DissTextNormalizer.Normalize(source);
        var needle = DissTextNormalizer.Normalize(term);
        var start = 0;
        while (start < haystack.Length)
        {
            var found = haystack.IndexOf(needle, start, StringComparison.Ordinal);
            if (found < 0) return false;
            if (!IsAsciiWord(needle) || HasWordBoundaries(haystack, found,
                    needle.Length))
                return true;
            start = found + needle.Length;
        }
        return false;
    }

    private static bool IsAsciiWord(string value)
    {
        for (var index = 0; index < value.Length; index++)
            if (value[index] > 127) return false;
        return true;
    }

    private static bool HasWordBoundaries(string source, int start, int length)
    {
        var before = start == 0 || !IsAsciiLetterOrDigit(source[start - 1]);
        var end = start + length;
        var after = end >= source.Length ||
                    !IsAsciiLetterOrDigit(source[end]);
        return before && after;
    }

    private static bool IsAsciiLetterOrDigit(char value)
    {
        return value <= 127 && char.IsLetterOrDigit(value);
    }
}

public static class DissLegacyRuleMatcher
{
    public static DissRuleMatchResult Evaluate(string text,
        DissWeakness weakness)
    {
        var result = new DissRuleMatchResult();
        result.targetFound = MatchAny(text, weakness.coreKeywordsCN,
            result.matchedTerms) || MatchAny(text, weakness.coreKeywordsEN,
            result.matchedTerms);
        result.attackFound = MatchAny(text, weakness.attackKeywordsCN,
            result.matchedTerms) || MatchAny(text, weakness.attackKeywordsEN,
            result.matchedTerms);
        result.relatedFound = MatchAny(text, weakness.relatedKeywordsCN,
            result.matchedTerms) || MatchAny(text, weakness.relatedKeywordsEN,
            result.matchedTerms);
        result.positiveExampleFound = MatchExample(text,
            DissWeaknessProfileAdapter.PositiveExamples(weakness));
        result.negativeExampleFound = MatchExample(text,
            DissWeaknessProfileAdapter.NegativeExamples(weakness));

        if (result.negativeExampleFound) result.score = 0f;
        else if (result.positiveExampleFound) result.score = 1f;
        else if (result.targetFound && result.attackFound) result.score = .90f;
        else if (result.targetFound && result.relatedFound &&
                 DissConceptNormalizer.HasNegativeAuthenticity(text))
            result.score = .65f;
        else if (result.targetFound) result.score = .20f;
        else if (result.attackFound) result.score = .15f;
        else if (result.relatedFound) result.score = .08f;
        return result;
    }

    private static bool MatchAny(string source, string[] terms,
        List<string> matched)
    {
        var foundAny = false;
        for (var index = 0; index < terms.Length; index++)
        {
            if (!DissConceptNormalizer.ContainsTerm(source, terms[index])) continue;
            foundAny = true;
            if (!matched.Contains(terms[index])) matched.Add(terms[index]);
        }
        return foundAny;
    }

    private static bool MatchExample(string text, string[] examples)
    {
        var compact = Compact(text);
        if (compact.Length < 4) return false;
        for (var index = 0; index < examples.Length; index++)
        {
            var example = Compact(examples[index]);
            if (example.Length < 4) continue;
            if (compact.Contains(example)) return true;
            if (example.Contains(compact) &&
                compact.Length / (float)example.Length >= .72f)
                return true;
        }
        return false;
    }

    internal static string Compact(string text)
    {
        var builder = new StringBuilder();
        var normalized = DissTextNormalizer.Normalize(text);
        for (var index = 0; index < normalized.Length; index++)
            if (char.IsLetterOrDigit(normalized[index]))
                builder.Append(normalized[index]);
        return builder.ToString();
    }
}

public static class DissConceptMatcher
{
    public static DissConceptMatchResult Evaluate(string text,
        DissWeakness weakness)
    {
        var result = new DissConceptMatchResult();
        var evidence = DissSemanticConceptDictionary.Match(text,
            result.matchedTerms);
        if (weakness.migrationLevel == WeaknessMigrationLevel.FullSemantic)
        {
            result.explicitTargetScore = EvaluateExplicitTarget(text,
                evidence, weakness);
            var implicitTarget = EvaluateImplicitTarget(text, evidence,
                weakness);
            result.implicitTargetScore = implicitTarget.score;
            result.matchedImplicitTargetPatternId = implicitTarget.patternId;
            result.strongSemanticPatternEvidence =
                implicitTarget.canCreateStrongEvidence;
            result.targetScore = Mathf.Max(result.explicitTargetScore,
                result.implicitTargetScore);
            result.weaknessScore = Score(evidence,
                weakness.weaknessConceptIds);
            if (result.targetScore <= 0f &&
                ImpliedTargetFound(evidence, weakness.weaknessConceptIds))
            {
                result.targetScore = .72f;
                result.impliedTarget = true;
            }
            result.relationScore = Score(evidence,
                weakness.relatedConceptIds) * .78f;
            AddRelevantConcepts(result.matchedConcepts, evidence,
                weakness.targetConceptIds, weakness.weaknessConceptIds,
                weakness.relatedConceptIds);
        }
        else
        {
            var targetTerms = DissWeaknessProfileAdapter.Targets(weakness);
            var weaknessTerms = DissWeaknessProfileAdapter.Weaknesses(weakness);
            var relatedTerms = DissWeaknessProfileAdapter.Related(weakness);
            var textConcepts = new HashSet<string>(evidence.Keys,
                StringComparer.Ordinal);
            var targetConcepts = ProfileConcepts(targetTerms);
            var weaknessConcepts = ProfileConcepts(weaknessTerms);
            var relatedConcepts = ProfileConcepts(relatedTerms);
            result.targetScore = MatchesAny(text, targetTerms) ? 1f :
                Intersects(textConcepts, targetConcepts) ? .88f : 0f;
            result.explicitTargetScore = result.targetScore;
            result.weaknessScore = MatchesAny(text, weaknessTerms) ? 1f :
                Intersects(textConcepts, weaknessConcepts) ? .92f : 0f;
            result.relationScore = MatchesAny(text, relatedTerms) ? 1f :
                Intersects(textConcepts, relatedConcepts) ? .78f : 0f;
            AddRelevantConcepts(result.matchedConcepts, evidence,
                targetConcepts, weaknessConcepts, relatedConcepts);
        }
        result.weaknessMeaningScore = result.weaknessScore;
        result.opponentDirectedScore = DissConceptNormalizer.OpponentDirection(text);
        result.negativeIntentScore = result.weaknessScore > 0f ? 1f :
            Regex.IsMatch(DissTextNormalizer.Normalize(text),
                @"(?:可惜|不过|结果|还敢|装|笑|连|却|but|still|even)") ? .68f : 0f;
        result.contradictionPenalty = ContradictionPenalty(text, weakness,
            evidence);

        result.score = Mathf.Clamp01(
            result.targetScore * .30f +
            result.weaknessScore * .40f +
            result.opponentDirectedScore * .15f +
            result.negativeIntentScore * .15f -
            result.contradictionPenalty * .70f);
        return result;
    }

    private sealed class ImplicitTargetMatch
    {
        public float score;
        public string patternId;
        public bool canCreateStrongEvidence;
    }

    private static float EvaluateExplicitTarget(string text,
        Dictionary<string, float> evidence, DissWeakness weakness)
    {
        if (weakness.explicitTargets == null ||
            weakness.explicitTargets.Length == 0)
            return Score(evidence, weakness.targetConceptIds);
        return MatchesAny(text, weakness.explicitTargets) ? 1f : 0f;
    }

    private static ImplicitTargetMatch EvaluateImplicitTarget(string text,
        Dictionary<string, float> evidence, DissWeakness weakness)
    {
        var best = new ImplicitTargetMatch();
        var patterns = weakness.implicitTargetPatterns;
        if (patterns == null || patterns.Length == 0) return best;

        for (var patternIndex = 0; patternIndex < patterns.Length;
             patternIndex++)
        {
            var pattern = patterns[patternIndex];
            if (pattern == null || !AllGroupsMatch(evidence,
                    pattern.requiredConceptGroups))
                continue;
            var score = Mathf.Clamp01(pattern.targetScore);
            var optional = pattern.optionalConceptGroups;
            if (optional != null && optional.Length > 0)
            {
                var matchedOptional = CountMatchingGroups(evidence, optional);
                var optionalRatio = matchedOptional / (float)optional.Length;
                score += (1f - score) * optionalRatio * .5f;
            }
            if (score <= best.score) continue;
            best.score = score;
            best.patternId = pattern.id;
            best.canCreateStrongEvidence = pattern.canCreateStrongEvidence;
        }

        if (best.score > 0f && MatchesAny(text, weakness.competingTargets))
        {
            best.score = Mathf.Min(best.score, .20f);
            best.canCreateStrongEvidence = false;
        }
        return best;
    }

    private static bool AllGroupsMatch(Dictionary<string, float> evidence,
        string[][] groups)
    {
        if (groups == null || groups.Length == 0) return false;
        return CountMatchingGroups(evidence, groups) == groups.Length;
    }

    private static int CountMatchingGroups(Dictionary<string, float> evidence,
        string[][] groups)
    {
        var matched = 0;
        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
        {
            var group = groups[groupIndex];
            if (group == null) continue;
            for (var conceptIndex = 0; conceptIndex < group.Length;
                 conceptIndex++)
                if (evidence.ContainsKey(group[conceptIndex]))
                {
                    matched++;
                    break;
                }
        }
        return matched;
    }

    private static float Score(Dictionary<string, float> evidence,
        string[] conceptIds)
    {
        var best = 0f;
        if (conceptIds == null) return best;
        for (var index = 0; index < conceptIds.Length; index++)
            if (evidence.TryGetValue(conceptIds[index], out var score))
                best = Mathf.Max(best, score);
        return best;
    }

    private static bool ImpliedTargetFound(
        Dictionary<string, float> evidence, string[] weaknessConceptIds)
    {
        if (weaknessConceptIds == null) return false;
        for (var index = 0; index < weaknessConceptIds.Length; index++)
            if (evidence.ContainsKey(weaknessConceptIds[index]) &&
                DissSemanticConceptDictionary.ImpliesTarget(
                    weaknessConceptIds[index]))
                return true;
        return false;
    }

    private static float ContradictionPenalty(string text,
        DissWeakness weakness, Dictionary<string, float> evidence)
    {
        var generic = DissConceptNormalizer.ContradictionPenalty(text);
        foreach (var concept in evidence.Keys)
            if (DissSemanticConceptDictionary.IsContradiction(concept,
                    weakness.weaknessConceptIds,
                    weakness.contradictionConceptIds))
                return 1f;
        return generic;
    }

    private static void AddRelevantConcepts(List<string> destination,
        Dictionary<string, float> evidence, params string[][] groups)
    {
        foreach (var concept in evidence.Keys)
            for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                if (Contains(groups[groupIndex], concept))
                {
                    if (!destination.Contains(concept))
                        destination.Add(concept);
                    break;
                }
    }

    private static void AddRelevantConcepts(List<string> destination,
        Dictionary<string, float> evidence, params HashSet<string>[] groups)
    {
        foreach (var concept in evidence.Keys)
            for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                if (groups[groupIndex].Contains(concept))
                {
                    if (!destination.Contains(concept))
                        destination.Add(concept);
                    break;
                }
    }

    private static bool Contains(string[] values, string value)
    {
        if (values == null) return false;
        for (var index = 0; index < values.Length; index++)
            if (string.Equals(values[index], value, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static HashSet<string> ProfileConcepts(params string[][] groups)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            for (var termIndex = 0; termIndex < groups[groupIndex].Length;
                 termIndex++)
            {
                var concepts = DissConceptNormalizer.Concepts(
                    groups[groupIndex][termIndex]);
                foreach (var concept in concepts) result.Add(concept);
            }
        return result;
    }

    private static bool MatchesAny(string source, string[] terms)
    {
        for (var index = 0; index < terms.Length; index++)
            if (DissConceptNormalizer.ContainsTerm(source, terms[index]))
                return true;
        return false;
    }

    private static bool Intersects(HashSet<string> left, HashSet<string> right)
    {
        foreach (var value in left)
            if (right.Contains(value)) return true;
        return false;
    }
}

public interface IDissSimilarityProvider
{
    float CalculateSimilarity(string textA, string textB);
}

public sealed class DissConceptSimilarityProvider : IDissSimilarityProvider
{
    private const int FingerprintCacheLimit = 512;

    private sealed class SemanticFingerprint
    {
        public string compact;
        public HashSet<string> concepts;
        public HashSet<string> tokens;
        public HashSet<string> trigrams;
    }

    private static readonly Dictionary<string, SemanticFingerprint>
        Fingerprints = new Dictionary<string, SemanticFingerprint>(
            StringComparer.Ordinal);

    private static readonly Queue<string> FingerprintOrder =
        new Queue<string>();

    public float CalculateSimilarity(string textA, string textB)
    {
        var fingerprintA = Fingerprint(textA);
        var fingerprintB = Fingerprint(textB);
        if (fingerprintA.compact.Length == 0 ||
            fingerprintB.compact.Length == 0)
            return 0f;
        if (fingerprintA.compact == fingerprintB.compact) return 1f;

        var conceptSimilarity = Jaccard(fingerprintA.concepts,
            fingerprintB.concepts);
        var tokenSimilarity = Jaccard(fingerprintA.tokens,
            fingerprintB.tokens);
        var characterSimilarity = Jaccard(fingerprintA.trigrams,
            fingerprintB.trigrams);
        var phraseBonus = PhraseBonus(fingerprintA.compact,
            fingerprintB.compact,
            conceptSimilarity);
        return Mathf.Clamp01(conceptSimilarity * .45f +
                             tokenSimilarity * .20f +
                             characterSimilarity * .20f +
                             phraseBonus * .15f);
    }

    private static SemanticFingerprint Fingerprint(string source)
    {
        var normalized = DissTextNormalizer.Normalize(source);
        if (Fingerprints.TryGetValue(normalized, out var cached))
            return cached;

        var compact = DissLegacyRuleMatcher.Compact(normalized);
        var created = new SemanticFingerprint
        {
            compact = compact,
            concepts = DissConceptNormalizer.Concepts(normalized),
            tokens = SemanticTokens(normalized),
            trigrams = Ngrams(compact, 3)
        };
        Fingerprints[normalized] = created;
        FingerprintOrder.Enqueue(normalized);
        while (FingerprintOrder.Count > FingerprintCacheLimit)
            Fingerprints.Remove(FingerprintOrder.Dequeue());
        return created;
    }

    private static HashSet<string> SemanticTokens(string source)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var normalized = DissTextNormalizer.Normalize(source);
        var matches = Regex.Matches(normalized, @"[a-z0-9']+|[\u3400-\u9fff]");
        for (var index = 0; index < matches.Count; index++)
            result.Add(matches[index].Value);
        return result;
    }

    private static HashSet<string> Ngrams(string value, int size)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (value.Length < size && value.Length > 0) result.Add(value);
        for (var index = 0; index + size <= value.Length; index++)
            result.Add(value.Substring(index, size));
        return result;
    }

    private static float PhraseBonus(string compactA, string compactB,
        float conceptSimilarity)
    {
        if (compactA.Length >= 4 && compactB.Contains(compactA) ||
            compactB.Length >= 4 && compactA.Contains(compactB))
            return 1f;
        return conceptSimilarity >= .50f ? .75f : 0f;
    }

    private static float Jaccard(HashSet<string> left, HashSet<string> right)
    {
        if (left.Count == 0 || right.Count == 0) return 0f;
        var intersection = 0;
        foreach (var value in left)
            if (right.Contains(value)) intersection++;
        var union = left.Count + right.Count - intersection;
        return union > 0 ? intersection / (float)union : 0f;
    }
}

public static class DissExampleMatcher
{
    private static readonly IDissSimilarityProvider Similarity =
        new DissConceptSimilarityProvider();

    public static DissExampleMatchResult Evaluate(string text,
        DissWeakness weakness)
    {
        var result = new DissExampleMatchResult();
        result.positiveSimilarity = Max(text,
            DissWeaknessProfileAdapter.PositiveExamples(weakness));
        result.negativeSimilarity = Max(text,
            DissWeaknessProfileAdapter.NegativeExamples(weakness));
        result.score = Mathf.Clamp01(result.positiveSimilarity -
                                     result.negativeSimilarity * .45f);
        if (result.negativeSimilarity > result.positiveSimilarity)
            result.score *= .25f;
        return result;
    }

    private static float Max(string text, params string[][] groups)
    {
        var best = 0f;
        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            for (var index = 0; index < groups[groupIndex].Length; index++)
                best = Mathf.Max(best, Similarity.CalculateSimilarity(
                    text, groups[groupIndex][index]));
        return best;
    }
}

public static class DissWeaknessEvidenceFusion
{
    public static void Fuse(WeaknessMatchResult result,
        AiWeaknessJudgement ai = null)
    {
        var config = DissWeaknessScoringConfig.Default;
        var weighted = result.legacyRuleScore * config.legacyRuleWeight +
                       result.conceptScore * config.conceptWeight +
                       result.exampleScore * config.exampleWeight;
        var weight = config.legacyRuleWeight + config.conceptWeight +
                     config.exampleWeight;
        if (ai != null && result.aiAvailable)
        {
            result.aiScore = AiScore(ai);
            weighted += result.aiScore * config.aiWeight;
            weight += config.aiWeight;
        }
        result.finalScore = weight > 0f ? weighted / weight : 0f;

        if (result.StrongEvidence)
            result.finalScore = Mathf.Max(result.finalScore, .78f);
        if (ai != null && ai.targetMatched && ai.weaknessMatched &&
            ai.opponentDirected && !ai.contradiction)
        {
            result.targetScore = Mathf.Max(result.targetScore, .80f);
            result.weaknessScore = Mathf.Max(result.weaknessScore, .80f);
            result.opponentDirectedScore = Mathf.Max(
                result.opponentDirectedScore, .80f);
            result.finalScore = Mathf.Max(result.finalScore,
                ai.confidence >= .85f ? .70f : .58f);
        }
        if (result.contradictionPenalty >= .70f ||
            !result.StrongEvidence && ai != null && ai.contradiction)
            result.finalScore = Mathf.Min(result.finalScore, .22f);
        if (result.opponentDirectedScore < .25f)
            result.finalScore = Mathf.Min(result.finalScore, .35f);

        result.finalScore = Mathf.Clamp01(result.finalScore);
        var hitThreshold = result.hitThreshold > 0f
            ? result.hitThreshold : config.hitThreshold;
        var possibleThreshold = result.possibleHitThreshold > 0f
            ? result.possibleHitThreshold : config.possibleThreshold;
        result.state = result.finalScore >= hitThreshold
            ? WeaknessHitState.Hit
            : result.finalScore >= possibleThreshold
                ? WeaknessHitState.PossibleHit
                : WeaknessHitState.Miss;
    }

    public static float AiScore(AiWeaknessJudgement judgement)
    {
        if (judgement == null) return 0f;
        var score = Mathf.Clamp01(judgement.confidence);
        if (!judgement.targetMatched) score *= .35f;
        if (!judgement.weaknessMatched) score *= .25f;
        if (!judgement.opponentDirected) score *= .40f;
        if (judgement.contradiction) score *= .10f;
        return score;
    }
}

public static class DissWeaknessEvidenceAnalyzer
{
    public static WeaknessMatchResult EvaluateWindow(string text,
        int startLine, int endLine, DissWeakness weakness)
    {
        var rule = DissLegacyRuleMatcher.Evaluate(text, weakness);
        var concept = DissConceptMatcher.Evaluate(text, weakness);
        var example = DissExampleMatcher.Evaluate(text, weakness);
        var exampleSupportsWeakness =
            example.positiveSimilarity >= .72f &&
            example.positiveSimilarity >= example.negativeSimilarity + .15f;
        if (exampleSupportsWeakness && concept.contradictionPenalty < .30f)
        {
            // A close semantic example is itself concept evidence. This lets
            // inferential punchlines establish an implied target without
            // requiring the target noun to be repeated literally.
            concept.targetScore = Mathf.Max(concept.targetScore, .72f);
            concept.weaknessScore = Mathf.Max(concept.weaknessScore, .80f);
            concept.weaknessMeaningScore = concept.weaknessScore;
            concept.negativeIntentScore = Mathf.Max(
                concept.negativeIntentScore, .80f);
            concept.score = Mathf.Clamp01(
                concept.targetScore * .30f +
                concept.weaknessScore * .40f +
                concept.opponentDirectedScore * .15f +
                concept.negativeIntentScore * .15f -
                concept.contradictionPenalty * .70f);
        }
        var result = new WeaknessMatchResult
        {
            weaknessId = weakness.id,
            hitThreshold = weakness.hitThreshold,
            possibleHitThreshold = weakness.possibleHitThreshold,
            legacyRuleScore = rule.score,
            conceptScore = concept.score,
            exampleScore = example.score,
            targetScore = concept.targetScore,
            explicitTargetScore = concept.explicitTargetScore,
            implicitTargetScore = concept.implicitTargetScore,
            weaknessScore = concept.weaknessScore,
            weaknessMeaningScore = concept.weaknessMeaningScore,
            opponentDirectedScore = concept.opponentDirectedScore,
            negativeIntentScore = concept.negativeIntentScore,
            contradictionPenalty = Mathf.Max(concept.contradictionPenalty,
                rule.negativeExampleFound ? 1f : 0f),
            bestWindow = text,
            bestWindowStartLine = startLine,
            bestWindowEndLine = endLine,
            matchedConcepts = concept.matchedConcepts,
            matchedTerms = Merge(rule.matchedTerms, concept.matchedTerms)
        };
        result.preAiScore = rule.score * .25f + concept.score * .45f +
                            example.score * .30f;
        result.strongDirectMatch = result.contradictionPenalty < .30f &&
            (rule.positiveExampleFound ||
             example.positiveSimilarity >= .88f &&
             example.positiveSimilarity >= example.negativeSimilarity + .20f ||
             rule.score >= DissWeaknessScoringConfig.Default
                 .strongRuleThreshold && concept.targetScore >= .65f ||
             concept.impliedTarget && concept.weaknessScore >= .90f &&
             concept.negativeIntentScore >= .80f ||
             concept.targetScore >= .85f &&
             concept.weaknessScore >= .85f &&
             concept.negativeIntentScore >= .65f);
        result.strongSemanticPatternEvidence =
            concept.strongSemanticPatternEvidence &&
            result.weaknessMeaningScore >= .75f &&
            result.opponentDirectedScore >= .60f &&
            result.negativeIntentScore >= .60f &&
            result.contradictionPenalty < .30f;
        result.matchedImplicitTargetPatternId =
            concept.matchedImplicitTargetPatternId;
        DissWeaknessEvidenceFusion.Fuse(result);
        result.creativeBonus = result.IsHit && !rule.targetFound &&
                               (rule.positiveExampleFound ||
                                concept.targetScore >= .65f);
        return result;
    }

    public static WeaknessMatchResult SelectBest(string source,
        DissWeakness weakness)
    {
        var windows = DissContextWindowBuilder.Build(source);
        WeaknessMatchResult best = null;
        for (var index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            var candidate = EvaluateWindow(window.text, window.startLine,
                window.endLine, weakness);
            if (best == null || candidate.preAiScore > best.preAiScore ||
                Mathf.Approximately(candidate.preAiScore, best.preAiScore) &&
                candidate.finalScore > best.finalScore)
                best = candidate;
        }
        return best ?? EvaluateWindow(source ?? string.Empty, 0, 0, weakness);
    }

    private static List<string> Merge(List<string> first,
        List<string> second)
    {
        var result = new List<string>();
        for (var index = 0; index < first.Count; index++)
            if (!result.Contains(first[index])) result.Add(first[index]);
        for (var index = 0; index < second.Count; index++)
            if (!result.Contains(second[index])) result.Add(second[index]);
        return result;
    }
}
