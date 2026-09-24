using NUnit.Framework;
using UnityEngine;

public sealed class MelodyTimbreVibeTests
{
    private static readonly float[] PremiumEmotional =
        { 92f, 60f, 30f, 40f, 20f, 55f, 15f, 30f };

    private static readonly float[] StandardNeutral =
        { 50f, 50f, 50f, 50f, 50f, 50f, 50f, 50f };

    [Test]
    public void GradeBands_FollowContinuousQuality()
    {
        Assert.AreEqual(MelodyTimbreGrade.Standard,
            MelodyTimbreVibePolicy.GradeFor(45));
        Assert.AreEqual(MelodyTimbreGrade.Standard,
            MelodyTimbreVibePolicy.GradeFor(59));
        Assert.AreEqual(MelodyTimbreGrade.Quality,
            MelodyTimbreVibePolicy.GradeFor(60));
        Assert.AreEqual(MelodyTimbreGrade.Quality,
            MelodyTimbreVibePolicy.GradeFor(74));
        Assert.AreEqual(MelodyTimbreGrade.Premium,
            MelodyTimbreVibePolicy.GradeFor(75));
        Assert.AreEqual(MelodyTimbreGrade.Premium,
            MelodyTimbreVibePolicy.GradeFor(95));
    }

    [Test]
    public void ExpressionGate_SoftFloorKeepsCharacter()
    {
        Assert.That(MelodyTimbreVibePolicy.ExpressionGate(30),
            Is.EqualTo(.55f).Within(.001f));
        Assert.That(MelodyTimbreVibePolicy.ExpressionGate(90),
            Is.EqualTo(1f).Within(.001f));
        Assert.That(MelodyTimbreVibePolicy.ExpressionGate(60),
            Is.EqualTo(.55f + .45f * (30f / 60f)).Within(.001f));
        // Below the low anchor clamps to the floor, never to zero.
        Assert.That(MelodyTimbreVibePolicy.ExpressionGate(0),
            Is.EqualTo(.55f).Within(.001f));
    }

    [Test]
    public void MappedDimensions_GateByDna_UnmappedKeepTimbre()
    {
        // Premium emotional timbre, player performs emotionally.
        var expressed = MelodyTimbreVibePolicy.Evaluate(PremiumEmotional,
            grooveDna: 40, emotionDna: 90, catchyDna: 40);
        Assert.That(expressed.materialVibe.emotional,
            Is.EqualTo(92f).Within(.5f), "full expression at Emotion 90");
        Assert.That(expressed.materialVibe.dreamy,
            Is.EqualTo(60f * .6f).Within(.5f),
                "secondary lanes only ever release their share");

        // Same timbre, player writes flat emotion: character stays audible.
        var suppressed = MelodyTimbreVibePolicy.Evaluate(PremiumEmotional,
            grooveDna: 40, emotionDna: 30, catchyDna: 40);
        Assert.That(suppressed.materialVibe.emotional,
            Is.EqualTo(92f * .55f).Within(.5f),
            "low expression floors at 55% of the timbre's character");
        Assert.That(suppressed.materialVibe.emotional,
            Is.GreaterThan(45f),
            "a premium timbre never collapses to nothing");

        // Unmapped dimensions pass through untouched.
        Assert.That(expressed.materialVibe.aggressive,
            Is.EqualTo(20f).Within(.001f));
        Assert.That(expressed.materialVibe.digital,
            Is.EqualTo(15f).Within(.001f));
        Assert.That(expressed.materialVibe.oldSchool,
            Is.EqualTo(30f).Within(.001f));
    }

    [Test]
    public void SecondaryMappings_TakeTheStrongestGate()
    {
        // Catchy is fed by Groove (0.3) and Catchy (1.0): with a high Catchy
        // DNA and mid Groove, the primary mapping wins.
        var result = MelodyTimbreVibePolicy.Evaluate(StandardNeutral,
            grooveDna: 50, emotionDna: 50, catchyDna: 90);
        var catchyGate = 1f - 0f + 0f; // primary gate at DNA 90 == 1.0
        Assert.That(result.gates[5], Is.EqualTo(1f).Within(.001f));

        // Energetic fed by Groove(1.0) and Catchy(0.3): even with the
        // player's groove unexpressed, the primary mapping's soft floor
        // (0.55) still outranks the fully-expressed secondary share (0.3).
        var grooveOff = MelodyTimbreVibePolicy.Evaluate(StandardNeutral,
            grooveDna: 30, emotionDna: 50, catchyDna: 90);
        Assert.That(grooveOff.gates[3],
            Is.EqualTo(.55f).Within(.001f));
    }

    [Test]
    public void AuthoredTimbres_RespectGradeBands_AndStaySpecialized()
    {
        // Read the authored table through the demo type's private array.
        var host = new GameObject("timbre table");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var field = typeof(ShowMeTheRapDemo).GetField(
                "melodyInstrumentTimbres",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            var timbres = (SoundTimbreAttributes[])field.GetValue(demo);
            Assert.IsNotNull(timbres);
            foreach (var timbre in timbres)
            {
                var vibe = timbre.timbreVibe;
                Assert.IsNotNull(vibe, "every timbre carries a vibe identity");
                Assert.AreEqual(8, vibe.Length);
                var strong = 0;
                foreach (var value in vibe)
                {
                    Assert.That(value, Is.InRange(0f, 100f));
                    if (value >= 60f) strong++;
                }
                Assert.That(strong, Is.LessThanOrEqualTo(4),
                    "no timbre is strong everywhere");
                var max = Mathf.Max(vibe);
                switch (timbre.grade)
                {
                    case MelodyTimbreGrade.Premium:
                        Assert.That(max, Is.InRange(85f, 95f),
                            "premium strong lanes live in 85-95");
                        break;
                    case MelodyTimbreGrade.Quality:
                        Assert.That(max, Is.InRange(70f, 85f),
                            "quality strong lanes live in 70-85");
                        break;
                    default:
                        Assert.That(max, Is.InRange(45f, 75f),
                            "standard lanes live at/below 75 (neutral allowed)");
                        break;
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void BeatVibeResolver_FusesSourcesWithWeights()
    {
        var tags = new VibeProfile { oldSchool = 80f, emotional = 30f };
        var material = new VibeProfile { emotional = 90f, oldSchool = 20f };

        var fused = BeatVibeResolver.Resolve(tags, material);

        Assert.That(fused.emotional,
            Is.EqualTo(90f * .65f + 30f * .35f).Within(.01f));
        Assert.That(fused.oldSchool,
            Is.EqualTo(20f * .65f + 80f * .35f).Within(.01f));
        // Legacy fallbacks: a missing side passes the other through.
        Assert.AreSame(tags, BeatVibeResolver.Resolve(tags, null));
        Assert.AreSame(material, BeatVibeResolver.Resolve(null, material));
    }

    [Test]
    public void SampledTimbres_CapStrongLanesByGrade()
    {
        var evidence = new SampleTimbreEvidence
        {
            duration = .3f, transientDensity = .9f, tonalConfidence = .95f,
            zeroCrossingComplexity = .1f, dynamicContrast = .8f
        };
        var timbre = SoundTimbreAttributePolicy.Evaluate(evidence);
        Assert.That(timbre.timbreQuality, Is.GreaterThanOrEqualTo(75f),
            "clean punchy sample reaches premium");
        Assert.IsNotNull(timbre.timbreVibe);
        foreach (var value in timbre.timbreVibe)
            Assert.That(value, Is.LessThanOrEqualTo(85f),
                "homemade premium caps below authored premium lanes");
    }
}
