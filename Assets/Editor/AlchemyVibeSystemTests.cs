using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class AlchemyVibeSystemTests
{
    [Test]
    public void ChiliCoffeeDoseThreeMatchesDesignExample()
    {
        var foods = new[] { false, true, false, true, false };

        var result = AlchemyVibeSystem.Evaluate(
            AlchemyVibeSystem.DefaultBaseDrugId, 3, foods,
            new string[0], "example");

        Assert.That(result.finalVibe.dreamy, Is.EqualTo(10.5f).Within(.001f));
        Assert.That(result.finalVibe.dark, Is.EqualTo(8.75f).Within(.001f));
        Assert.That(result.finalVibe.energetic,
            Is.EqualTo(29.75f).Within(.001f));
        Assert.That(result.finalVibe.aggressive,
            Is.EqualTo(21f).Within(.001f));
        Assert.That(result.finalVibe.digital,
            Is.EqualTo(12.25f).Within(.001f));
    }

    [Test]
    public void RareStainsIsSelectedBeforeUncommonDarkness()
    {
        var result = AlchemyVibeSystem.Evaluate(
            AlchemyVibeSystem.DefaultBaseDrugId, 3,
            new[] { false, true, false, true, false },
            new string[0], "rarity-priority");

        CollectionAssert.Contains(result.eligibleSfx.ConvertAll(item => item.id),
            "alchemy_sfx_808_darkness_c");
        CollectionAssert.Contains(result.eligibleSfx.ConvertAll(item => item.id),
            "alchemy_sfx_808_stains_fsharp");
        Assert.That(result.selectedSfx.id,
            Is.EqualTo("alchemy_sfx_808_stains_fsharp"));
    }

    [Test]
    public void LockedEligibleSoundIsPreferredOverUnlockedSound()
    {
        var result = AlchemyVibeSystem.Evaluate(
            AlchemyVibeSystem.DefaultBaseDrugId, 3,
            new[] { false, true, false, true, false },
            new[] { "alchemy_sfx_808_stains_fsharp" }, "locked-first");

        Assert.That(result.selectedSfx.id,
            Is.EqualTo("alchemy_sfx_808_darkness_c"));
        Assert.That(result.selectedWasLocked, Is.True);
        Assert.That(result.selectedAlreadyUnlocked, Is.False);
    }

    [Test]
    public void FutureIngredientAndDoseConditionsAreSupported()
    {
        var definition = new AlchemySfxDefinition
        {
            id = "future_test",
            minimumDose = 3,
            requiredIngredients = new[] { AlchemyIngredientId.Chili },
            forbiddenIngredients = new[] { AlchemyIngredientId.Sugar },
            vibeRequirements = new[]
            {
                new AlchemyVibeRequirement
                {
                    dimension = AlchemyVibeDimension.Aggressive,
                    hasMinValue = true,
                    minValue = 20f
                }
            }
        };
        var vibe = new AlchemyVibeVector { aggressive = 25f };

        Assert.That(AlchemyVibeSystem.IsEligible(definition, vibe, 3,
            new[] { AlchemyIngredientId.Chili }), Is.True);
        Assert.That(AlchemyVibeSystem.IsEligible(definition, vibe, 2,
            new[] { AlchemyIngredientId.Chili }), Is.False);
        Assert.That(AlchemyVibeSystem.IsEligible(definition, vibe, 3,
            new[] { AlchemyIngredientId.Chili, AlchemyIngredientId.Sugar }),
            Is.False);
    }

    [Test]
    public void MaximumRequirementIsExclusive()
    {
        var definition = new AlchemySfxDefinition
        {
            vibeRequirements = new[]
            {
                new AlchemyVibeRequirement
                {
                    dimension = AlchemyVibeDimension.Energetic,
                    hasMaxValue = true,
                    maxValue = 28f
                }
            }
        };

        Assert.That(AlchemyVibeSystem.IsEligible(definition,
            new AlchemyVibeVector { energetic = 27.99f }, 1, null), Is.True);
        Assert.That(AlchemyVibeSystem.IsEligible(definition,
            new AlchemyVibeVector { energetic = 28f }, 1, null), Is.False);
    }

    [Test]
    public void AllConfiguredSfxHaveLoadableAudio()
    {
        Assert.That(AlchemyVibeSystem.AllSfx.Count, Is.EqualTo(10));
        foreach (var definition in AlchemyVibeSystem.AllSfx)
            Assert.That(definition.LoadClip(), Is.Not.Null,
                definition.displayName + " is missing " +
                definition.resourcePath);
    }

    [Test]
    public void InsertRangeCreatesClipWithoutChangingSource()
    {
        var source = AudioClip.Create("range-source", 1000, 1, 1000, false);
        var samples = new float[1000];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = index / 1000f;
        source.SetData(samples, 0);

        var range = AlchemySfxDefinition.CreateInsertRange(source, .2f,
            .3f, "range-test");

        Assert.That(source.samples, Is.EqualTo(1000));
        Assert.That(range.samples, Is.EqualTo(300));
        var rangeSamples = new float[300];
        range.GetData(rangeSamples, 0);
        Assert.That(rangeSamples[0], Is.EqualTo(.2f).Within(.001f));
        Assert.That(rangeSamples[299], Is.EqualTo(.499f).Within(.001f));
        Object.DestroyImmediate(range);
        Object.DestroyImmediate(source);
    }

    [Test]
    public void RealSfxMusicVibeIsStoredSeparatelyFromAlchemyResult()
    {
        var darkness = AlchemyVibeSystem.FindSfx(
            "alchemy_sfx_808_darkness_c");

        Assert.That(darkness.musicVibe.dark, Is.EqualTo(55f));
        Assert.That(darkness.musicVibe.energetic, Is.EqualTo(76f));
        Assert.That(darkness.musicVibe.aggressive, Is.EqualTo(82f));
    }

    [Test]
    public void BalanceMatrixCoversAllTenDefinitionsAndReportsCoverage()
    {
        var report = AlchemyVibeBalanceDebug.BuildReport();

        foreach (var definition in AlchemyVibeSystem.AllSfx)
            StringAssert.Contains(definition.displayName, report);
        StringAssert.Contains("EligibleSfx:", report);
        StringAssert.Contains("[Discovery Coverage]", report);
        StringAssert.Contains("[Coverage Warnings]", report);
    }

    [TestCase(1, 1f)]
    [TestCase(2, 1.35f)]
    [TestCase(3, 1.75f)]
    [TestCase(4, 2.25f)]
    public void DoseMultiplierUsesConfiguredCurve(int dose, float expected)
    {
        Assert.That(AlchemyVibeSystem.DoseMultiplier(dose),
            Is.EqualTo(expected).Within(.001f));
    }
}
