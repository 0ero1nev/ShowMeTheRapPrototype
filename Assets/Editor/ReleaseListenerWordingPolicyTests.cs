using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public sealed class ReleaseListenerWordingPolicyTests
{
    [Test]
    public void OverCompressionCasualWordingAvoidsEngineeringTerms()
    {
        var forbidden = new[]
        {
            "平均电平", "电平", "动态范围", "瞬态", "起音", "频段",
            "压缩比", "响度", "LUFS", "RMS", "peak"
        };
        foreach (PerceptionFactKind fact in new[]
                 {
                     PerceptionFactKind.FlatDynamics,
                     PerceptionFactKind.SoftTransient,
                     PerceptionFactKind.ConstantIntensity
                 })
        foreach (DiscussionStance perspective in Enum.GetValues(
                     typeof(DiscussionStance)))
        foreach (var entry in ReleaseListenerWordingPolicy
                     .GetNaturalObservations(fact,
                         ListenerWordingLevel.Casual, perspective, false))
        {
            Assert.That(forbidden.Any(term => entry.zh.IndexOf(term,
                StringComparison.OrdinalIgnoreCase) >= 0), Is.False,
                entry.id + ": " + entry.zh);
            string reason;
            Assert.That(ReleaseListenerWordingPolicy
                .ValidateTechnicalityForPersona(entry.zh,
                    ListenerWordingLevel.Casual, false, out reason), Is.True,
                entry.id + ": " + reason);
        }
    }

    [Test]
    public void OverCompressionProfessionalWordingIsTechnicalButNotAReport()
    {
        string reason;
        Assert.That(ReleaseListenerWordingPolicy
            .ValidateTechnicalityForPersona("瞬态被压掉了一些",
                ListenerWordingLevel.Professional, false, out reason), Is.True);
        Assert.That(ReleaseListenerWordingPolicy
            .ValidateTechnicalityForPersona("动态范围压得有点窄",
                ListenerWordingLevel.Professional, false, out reason), Is.True);
        Assert.That(ReleaseListenerWordingPolicy
            .ValidateTechnicalityForPersona("检测结果显示 Compression = 82 LUFS",
                ListenerWordingLevel.Professional, false, out reason), Is.False);
    }

    [Test]
    public void SixCommentsAllowAtMostOneQuestionStyle()
    {
        var topic = OverCompressionTopic();
        var plan = DiscussionTopicPolicy.Plan(6, new DiscussionProfile
        {
            topics = new List<DiscussionTopic> { topic }
        }, 17);

        Assert.That(plan, Has.Count.EqualTo(6));
        Assert.That(plan.Count(item =>
            item.perspective == DiscussionStance.Questions),
            Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void SameFactUsesDifferentWordingForThreePerspectives()
    {
        var fact = new PerceptionFact
        {
            id = "flat",
            kind = PerceptionFactKind.FlatDynamics,
            confidence = 1f,
            allowCasual = true,
            allowMusicAware = true,
            allowProfessional = true
        };
        var excluded = new HashSet<string>();
        var observations = new List<HumanObservation>();
        foreach (var perspective in new[]
                 {
                     DiscussionStance.Questions,
                     DiscussionStance.Disagrees,
                     DiscussionStance.Defends
                 })
        {
            var observation = ReleaseListenerWordingPolicy.PickObservation(
                new[] { fact }, ListenerWordingLevel.Casual, perspective,
                false, 0, excluded);
            Assert.That(observation, Is.Not.Null);
            observations.Add(observation);
            excluded.Add(observation.id);
        }

        Assert.That(observations.Select(item => item.id).Distinct().Count(),
            Is.EqualTo(3));
        Assert.That(observations.Select(item => item.observation)
            .Distinct().Count(), Is.EqualTo(3));
    }

    [Test]
    public void EnglishCasualWordingUsesItsOwnListenerVocabulary()
    {
        var fact = new PerceptionFact
        {
            id = "soft",
            kind = PerceptionFactKind.SoftTransient,
            confidence = 1f,
            allowCasual = true
        };
        var observation = ReleaseListenerWordingPolicy.PickObservation(
            new[] { fact }, ListenerWordingLevel.Casual,
            DiscussionStance.Disagrees, true, 0);

        Assert.That(observation, Is.Not.Null);
        Assert.That(observation.observation,
            Is.EqualTo("drums feel kinda flat here"));
        Assert.That(observation.observation, Does.Not.Contain(
            "average level remains constant while transient attack decreases"));
    }

    [Test]
    public void OverCompressionTopicStoresFactsNotPremadeTechnicalComments()
    {
        var topic = OverCompressionTopic();

        Assert.That(topic.perceptionFacts, Has.Count.EqualTo(3));
        Assert.That(topic.perceptionFacts.All(fact =>
            !string.IsNullOrWhiteSpace(fact.debugDescription)), Is.True);
        Assert.That(topic.observations, Is.Empty);
        var plan = DiscussionTopicPolicy.Plan(6, new DiscussionProfile
        {
            topics = new List<DiscussionTopic> { topic }
        }, 5);
        Assert.That(plan.Where(item => !item.freeListenerReaction).All(item =>
            item.observation != null && item.observation.fact != null), Is.True);
    }

    [Test]
    public void SkeletonRejectsARepeatedStancePattern()
    {
        var skeletons = new[]
        {
            new ReleaseListenerSkeleton
            {
                id = "question", wordingLevel = "casual",
                perspective = "questions", patternType = "question",
                allowQuestion = true, zh = "是不是{observation}",
                en = "is it just me or {observation}"
            }
        };
        var observation = new HumanObservation
        {
            observation = "是不是鼓没那么弹了",
            canUseQuestionPrefix = true,
            wordingLevel = ListenerWordingLevel.Casual
        };
        string id;
        string raw;
        var rendered = ReleaseListenerSkeletonPolicy.Render(skeletons,
            observation, DiscussionStance.Questions,
            ListenerWordingLevel.Casual, false, 1, out id, out raw);

        Assert.That(rendered, Is.Empty);
    }

    private static DiscussionTopic OverCompressionTopic()
    {
        var topic = new DiscussionTopic
        {
            id = "overcompressedmix",
            kind = DiscussionTopicKind.OverCompressed,
            salience = 100f,
            importance = 1f,
            perspectives = new List<DiscussionStance>
            {
                DiscussionStance.Questions,
                DiscussionStance.Disagrees,
                DiscussionStance.Observes,
                DiscussionStance.Defends,
                DiscussionStance.Replays
            }
        };
        topic.perceptionFacts = ReleaseListenerWordingPolicy.FactsFor(topic);
        return topic;
    }
}
