using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public sealed class RecordStoreHallucinationTests
{
    [TestCase(0, 0f)]
    [TestCase(1, 0f)]
    [TestCase(2, 0f)]
    [TestCase(3, .30f)]
    [TestCase(4, .50f)]
    [TestCase(5, 0f)]
    [TestCase(99, 0f)]
    public void DoseMapsToAuthoredEntryChance(int dose, float expected)
    {
        Assert.AreEqual(expected,
            RecordStoreHallucinationController.ChanceForDose(dose), .0001f);
    }

    [Test]
    public void RollsRespectDoseBoundaries()
    {
        var controller = new RecordStoreHallucinationController();
        Assert.IsFalse(controller.TryTrigger(2, 0f, 0));
        Assert.IsTrue(controller.TryTrigger(3, .2999f, 0));
        controller.CleanupHallucination();
        Assert.IsFalse(controller.TryTrigger(3, .30f, 0));
        Assert.IsTrue(controller.TryTrigger(4, .4999f, 0));
        controller.CleanupHallucination();
        Assert.IsFalse(controller.TryTrigger(4, .50f, 0));
        Assert.IsFalse(controller.TryTrigger(5, 0f, 0));
    }

    [Test]
    public void DefaultPoolContainsExactlyFourEqualWeightOriginalEvents()
    {
        var definitions =
            RecordStoreHallucinationController.CreateDefaultDefinitions();
        CollectionAssert.AreEquivalent(new[]
        {
            "record_demon", "ninja_rival", "final_boss", "pirate_legend"
        }, definitions.Select(item => item.id).ToArray());
        Assert.AreEqual(4, definitions.Count);
        Assert.IsTrue(definitions.All(item => item.minDose == 3));
        Assert.IsTrue(definitions.All(item => item.weight == 1f));
    }

    [Test]
    public void RecentTwoEventsAreExcludedFromNextSelection()
    {
        var controller = new RecordStoreHallucinationController();
        var sequence = new List<string>();
        Assert.IsTrue(controller.ForceTrigger("record_demon"));
        sequence.Add("record_demon");
        controller.CleanupHallucination();
        Assert.IsTrue(controller.ForceTrigger("ninja_rival"));
        sequence.Add("ninja_rival");
        controller.CleanupHallucination();

        for (var seed = 0; seed < 20; seed++)
        {
            Assert.IsTrue(controller.TryTrigger(4, 0f, seed * 4999));
            Assert.That(controller.ActiveDefinition.id,
                Is.Not.EqualTo(sequence[sequence.Count - 1]) &
                Is.Not.EqualTo(sequence[sequence.Count - 2]));
            sequence.Add(controller.ActiveDefinition.id);
            controller.CleanupHallucination();
        }
    }

    [Test]
    public void EveryAuthoredDialogueKeyHasChineseAndEnglishText()
    {
        var definitions =
            RecordStoreHallucinationController.CreateDefaultDefinitions();
        foreach (var definition in definitions)
            foreach (var line in definition.dialogue)
            {
                var chinese = GameLocalization.Get(GameUiLanguage.Chinese,
                    line.localizationKey);
                var english = GameLocalization.Get(GameUiLanguage.English,
                    line.localizationKey);
                Assert.IsFalse(chinese.StartsWith("["), line.localizationKey);
                Assert.IsFalse(english.StartsWith("["), line.localizationKey);
                Assert.IsNotEmpty(chinese);
                Assert.IsNotEmpty(english);
            }
    }

    [Test]
    public void CleanupEndsPresentationButKeepsBoundedAntiRepeatHistory()
    {
        var controller = new RecordStoreHallucinationController();
        foreach (var id in new[]
                 { "record_demon", "ninja_rival", "final_boss" })
        {
            Assert.IsTrue(controller.ForceTrigger(id));
            controller.CleanupHallucination();
        }

        Assert.IsFalse(controller.IsActive);
        Assert.IsNull(controller.ActiveDefinition);
        Assert.AreEqual(0, controller.LineIndex);
        CollectionAssert.AreEqual(new List<string>
        {
            "ninja_rival", "final_boss"
        }, controller.RecentEvents.ToArray());
    }

    [Test]
    public void AdvancingPastLastLineAlwaysCleansUp()
    {
        var controller = new RecordStoreHallucinationController();
        Assert.IsTrue(controller.ForceTrigger("record_demon"));
        var guard = 100;
        while (controller.IsActive && guard-- > 0)
            controller.AdvanceLine();
        Assert.Greater(guard, 0);
        Assert.IsFalse(controller.IsActive);
    }
}
