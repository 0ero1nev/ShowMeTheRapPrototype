using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

public enum GradeCommentSentiment
{
    Positive,
    ReluctantPositive,
    Neutral,
    Confused,
    Negative,
    Roast
}

[Serializable]
public sealed class GradeCommentEntry
{
    public string id;
    public string grade;
    public GradeCommentSentiment sentiment;
    public string reactionType;
    public string persona;
    public string topicKind;
    public bool requiresVocal;
    public bool requiresLyrics;
    public bool requiresBeat;
    public bool requiresMixCollision;
    public float intensity;
    public string zh;
    public string en;
}

[Serializable]
public sealed class GradeOverlayPlan
{
    public int targetCount;
    public int negativeTarget;
    public int neutralTarget;
    public int positiveTarget;
    public int signatureRoastBudget;
    public readonly List<GradeCommentSentiment> plannedSentiments =
        new List<GradeCommentSentiment>();
}

[Serializable]
public sealed class ReleaseSentimentBudget
{
    public int positive;
    public int neutral;
    public int negative;
}

[Serializable]
public sealed class ReleaseEvidence
{
    public bool hasAudibleVocal;
    public bool hasReliableLyrics;
    public bool hasBeat;
    public bool hasMixCollision;
}

/// <summary>
/// Plans grade tone without replacing the evidence/topic pipeline. Entries are
/// selected for an already allocated discussion slot, so grade can change the
/// stance of a HeavyBass/Hook/etc. conversation but cannot invent that topic.
/// </summary>
public static class GradeCommentOverlayPolicy
{
    public static GradeOverlayPlan BuildGradeOverlayPlan(string grade,
        int totalCommentCount, int specialCommentCount,
        int discussionTopicCount)
    {
        grade = NormalizeGrade(grade);
        totalCommentCount = Math.Max(0, totalCommentCount);
        specialCommentCount = Math.Max(0,
            Math.Min(totalCommentCount, specialCommentCount));
        var available = Math.Max(0, totalCommentCount - specialCommentCount);
        var share = grade == "D" ? .55f : grade == "C" ? .40f :
            grade == "B" ? .20f : grade == "A" ? .15f : .12f;
        var requested = (int)Math.Ceiling(totalCommentCount * share);

        // Preserve actual conversation: when slots permit, keep two topic
        // reactions and one ordinary listener outside the grade layer.
        var topicReserve = Math.Min(Math.Max(0, discussionTopicCount), 2);
        var freeReserve = available - topicReserve > 0 ? 1 : 0;
        var maximum = Math.Max(0, available - topicReserve - freeReserve);
        if ((grade == "C" || grade == "D") && maximum == 0)
            maximum = Math.Max(0, available - topicReserve);
        var target = Math.Min(requested, maximum);

        var plan = new GradeOverlayPlan { targetCount = target };
        if (grade == "D")
            FillDPlan(plan);
        else if (grade == "C")
            FillCPlan(plan);
        else
            FillLightPlan(plan, grade);
        plan.signatureRoastBudget = grade == "D"
            ? Math.Min(3, plan.plannedSentiments.Count(item =>
                item == GradeCommentSentiment.Roast)) : 0;
        plan.negativeTarget = plan.plannedSentiments.Count(IsNegativeLike);
        plan.neutralTarget = plan.plannedSentiments.Count(IsNeutralLike);
        plan.positiveTarget = plan.plannedSentiments.Count(IsPositiveLike);
        return plan;
    }

    public static ReleaseSentimentBudget BuildSentimentBudget(string grade,
        int totalCommentCount)
    {
        grade = NormalizeGrade(grade);
        totalCommentCount = Math.Max(0, totalCommentCount);
        if (grade == "D")
            return new ReleaseSentimentBudget
            {
                negative = (int)Math.Ceiling(totalCommentCount * .55f),
                neutral = (int)Math.Floor(totalCommentCount * .20f),
                positive = (int)Math.Floor(totalCommentCount * .20f)
            };
        if (grade == "C")
            return new ReleaseSentimentBudget
            {
                negative = (int)Math.Ceiling(totalCommentCount * .35f),
                neutral = (int)Math.Floor(totalCommentCount * .25f),
                positive = totalCommentCount
            };
        if (grade == "B")
            return new ReleaseSentimentBudget
            {
                positive = (int)Math.Ceiling(totalCommentCount * .30f),
                neutral = totalCommentCount,
                negative = 0
            };
        if (grade == "A" || grade == "S")
            return new ReleaseSentimentBudget
            {
                positive = (int)Math.Ceiling(totalCommentCount *
                    (grade == "S" ? .55f : .45f)),
                neutral = totalCommentCount,
                negative = 0
            };
        return new ReleaseSentimentBudget
            { positive = 0, neutral = totalCommentCount, negative = 0 };
    }

    public static bool IsGradeCommentFactuallyAllowed(GradeCommentEntry entry,
        ReleaseEvidence evidence)
    {
        if (entry == null || evidence == null) return false;
        if (entry.requiresVocal && !evidence.hasAudibleVocal) return false;
        if (entry.requiresLyrics && !evidence.hasReliableLyrics) return false;
        if (entry.requiresBeat && !evidence.hasBeat) return false;
        if (entry.requiresMixCollision && !evidence.hasMixCollision)
            return false;
        return true;
    }

    public static List<GradeCommentEntry> Parse(string csv)
    {
        var result = new List<GradeCommentEntry>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        var rows = ParseRows(csv);
        if (rows.Count < 2) return result;
        var header = rows[0].Select(NormalizeToken).ToList();
        for (var rowIndex = 1; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace)) continue;
            var entry = new GradeCommentEntry
            {
                id = Cell(row, header, "id"),
                grade = NormalizeGrade(Cell(row, header, "grade")),
                reactionType = Cell(row, header, "reactiontype"),
                persona = Cell(row, header, "persona"),
                topicKind = Cell(row, header, "topickind"),
                requiresVocal = ParseBool(Cell(row, header,
                    "requiresvocal")),
                requiresLyrics = ParseBool(Cell(row, header,
                    "requireslyrics")),
                requiresBeat = ParseBool(Cell(row, header,
                    "requiresbeat")),
                requiresMixCollision = ParseBool(Cell(row, header,
                    "requiresmixcollision")),
                zh = Cell(row, header, "zh"),
                en = Cell(row, header, "en")
            };
            GradeCommentSentiment sentiment;
            if (!Enum.TryParse(Cell(row, header, "sentiment"), true,
                    out sentiment))
                continue;
            entry.sentiment = sentiment;
            float intensity;
            entry.intensity = float.TryParse(Cell(row, header, "intensity"),
                NumberStyles.Float, CultureInfo.InvariantCulture,
                out intensity) ? Math.Max(0f, Math.Min(1f, intensity)) : .5f;
            if (!string.IsNullOrWhiteSpace(entry.id) &&
                !string.IsNullOrWhiteSpace(entry.grade) &&
                !string.IsNullOrWhiteSpace(entry.zh) &&
                !string.IsNullOrWhiteSpace(entry.en))
                result.Add(entry);
        }
        return result;
    }

    public static GradeCommentEntry Select(IEnumerable<GradeCommentEntry> pool,
        string grade, GradeCommentSentiment sentiment, string topicKind,
        string persona, float intensity, ReleaseEvidence evidence, int seed,
        ISet<string> excludedIds = null)
    {
        grade = NormalizeGrade(grade);
        var candidates = (pool ?? Enumerable.Empty<GradeCommentEntry>())
            .Where(entry => entry != null &&
                string.Equals(entry.grade, grade,
                    StringComparison.OrdinalIgnoreCase) &&
                IsGradeCommentFactuallyAllowed(entry, evidence) &&
                (excludedIds == null || !excludedIds.Contains(entry.id)) &&
                TopicMatches(entry.topicKind, topicKind))
            .Select(entry => new
            {
                entry,
                score = 100 +
                    (ExactTopicMatch(entry.topicKind, topicKind) ? 60 : 0) +
                    (entry.sentiment == sentiment ? 40 : 0) +
                    (TokenEquals(entry.persona, persona) ? 20 : 0) +
                    (int)Math.Round((1f - Math.Abs(entry.intensity -
                        intensity)) * 10f)
            })
            .OrderByDescending(item => item.score)
            .ThenBy(item => StableHash(item.entry.id, seed))
            .ToList();
        return candidates.FirstOrDefault()?.entry;
    }

    public static List<GradeCommentEntry> SelectBatch(
        IEnumerable<GradeCommentEntry> pool, string grade, int count,
        ReleaseEvidence evidence, int seed)
    {
        grade = NormalizeGrade(grade);
        count = Math.Max(0, count);
        if ((grade != "C" && grade != "D") || count == 0)
            return new List<GradeCommentEntry>();
        return (pool ?? Enumerable.Empty<GradeCommentEntry>())
            .Where(entry => entry != null &&
                string.Equals(entry.grade, grade,
                    StringComparison.OrdinalIgnoreCase) &&
                IsGradeCommentFactuallyAllowed(entry, evidence))
            .OrderBy(entry => StableHash(entry.id, seed))
            .Take(count)
            .ToList();
    }

    public static bool IsNegativeLike(GradeCommentSentiment sentiment) =>
        sentiment == GradeCommentSentiment.Negative ||
        sentiment == GradeCommentSentiment.Roast;

    public static bool IsPositiveLike(GradeCommentSentiment sentiment) =>
        sentiment == GradeCommentSentiment.Positive ||
        sentiment == GradeCommentSentiment.ReluctantPositive;

    public static bool IsNeutralLike(GradeCommentSentiment sentiment) =>
        sentiment == GradeCommentSentiment.Neutral ||
        sentiment == GradeCommentSentiment.Confused;

    public static GradeCommentSentiment InferSentiment(CommentReaction reaction)
    {
        if (reaction != null && reaction.hasPlannedGradeSentiment)
            return reaction.gradeSentiment;
        if (reaction == null) return GradeCommentSentiment.Neutral;
        if (reaction.perspective == DiscussionStance.Disagrees ||
            reaction.reactionType == ReactionType.Critical)
            return GradeCommentSentiment.Negative;
        if (reaction.perspective == DiscussionStance.Replays ||
            reaction.perspective == DiscussionStance.Defends ||
            reaction.perspective == DiscussionStance.Resonates)
            return GradeCommentSentiment.Positive;
        if (reaction.reactionType == ReactionType.Confused ||
            reaction.perspective == DiscussionStance.Questions)
            return GradeCommentSentiment.Confused;
        return GradeCommentSentiment.Neutral;
    }

    public static string TopicCompatibility(GradeCommentEntry entry,
        string topicKind)
    {
        if (entry == null) return "none";
        return ExactTopicMatch(entry.topicKind, topicKind)
            ? "Exact" : TokenEquals(entry.topicKind, "Any")
                ? "GenericAny" : "Rejected";
    }

    private static void FillCPlan(GradeOverlayPlan plan)
    {
        if (plan.targetCount <= 0) return;
        for (var index = 0; index < plan.targetCount; index++)
        {
            // C releases used to have a memorable, lightly comic comment
            // lane. Keep one roast when there is room instead of letting the
            // newer grade overlay turn every C response into dry critique.
            if (index == 0 && plan.targetCount >= 2)
                plan.plannedSentiments.Add(GradeCommentSentiment.Roast);
            else if (index == plan.targetCount - 1 && plan.targetCount >= 3)
                plan.plannedSentiments.Add(
                    GradeCommentSentiment.ReluctantPositive);
            else if (index % 5 == 3)
                plan.plannedSentiments.Add(GradeCommentSentiment.Neutral);
            else
                plan.plannedSentiments.Add(GradeCommentSentiment.Negative);
        }
    }

    private static void FillDPlan(GradeOverlayPlan plan)
    {
        if (plan.targetCount <= 0) return;
        var pattern = new[]
        {
            GradeCommentSentiment.Roast,
            GradeCommentSentiment.Roast,
            GradeCommentSentiment.Roast,
            GradeCommentSentiment.Negative,
            GradeCommentSentiment.ReluctantPositive,
            GradeCommentSentiment.Confused
        };
        for (var index = 0; index < plan.targetCount; index++)
            plan.plannedSentiments.Add(pattern[index % pattern.Length]);
        if (plan.targetCount >= 3 && !plan.plannedSentiments.Contains(
                GradeCommentSentiment.ReluctantPositive))
            plan.plannedSentiments[plan.targetCount - 1] =
                GradeCommentSentiment.ReluctantPositive;
    }

    private static void FillLightPlan(GradeOverlayPlan plan, string grade)
    {
        for (var index = 0; index < plan.targetCount; index++)
            plan.plannedSentiments.Add(grade == "S" || grade == "A"
                ? GradeCommentSentiment.Positive
                : index % 2 == 0 ? GradeCommentSentiment.Positive
                    : GradeCommentSentiment.Neutral);
    }

    private static bool TopicMatches(string entryTopic, string actualTopic) =>
        TokenEquals(entryTopic, "Any") ||
        ExactTopicMatch(entryTopic, actualTopic);

    private static bool ExactTopicMatch(string left, string right)
    {
        var a = NormalizeTopic(left);
        var b = NormalizeTopic(right);
        if (a == b) return !string.IsNullOrEmpty(a) && a != "any";
        return (a == "heavybass" || a == "bassimpact") &&
               (b == "heavybass" || b == "bassimpact");
    }

    private static string NormalizeTopic(string value) =>
        NormalizeToken(value).Replace("discussiontopickind", "");

    private static string NormalizeGrade(string grade) =>
        string.IsNullOrWhiteSpace(grade) ? "" : grade.Trim().ToUpperInvariant();

    private static bool TokenEquals(string left, string right) =>
        string.Equals(NormalizeToken(left), NormalizeToken(right),
            StringComparison.Ordinal);

    private static string NormalizeToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var builder = new StringBuilder();
        foreach (var character in value.Trim().ToLowerInvariant())
            if (char.IsLetterOrDigit(character)) builder.Append(character);
        return builder.ToString();
    }

    private static bool ParseBool(string value) =>
        string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase) ||
        value?.Trim() == "1";

    private static string Cell(IList<string> row, IList<string> header,
        string name)
    {
        var index = header.IndexOf(name);
        return index >= 0 && index < row.Count ? row[index].Trim() : "";
    }

    private static List<List<string>> ParseRows(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < csv.Length; index++)
        {
            var character = csv[index];
            if (character == '"')
            {
                if (quoted && index + 1 < csv.Length && csv[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else quoted = !quoted;
            }
            else if (character == ',' && !quoted)
            {
                row.Add(field.ToString());
                field.Length = 0;
            }
            else if ((character == '\n' || character == '\r') && !quoted)
            {
                if (character == '\r' && index + 1 < csv.Length &&
                    csv[index + 1] == '\n') index++;
                row.Add(field.ToString());
                field.Length = 0;
                rows.Add(row);
                row = new List<string>();
            }
            else field.Append(character);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    private static int StableHash(string value, int seed)
    {
        unchecked
        {
            var hash = seed ^ 486187739;
            foreach (var character in value ?? "") hash = hash * 31 + character;
            return hash & int.MaxValue;
        }
    }
}
