using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class DissRhymeScoringTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Diss rhyme scoring test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [TestCase("你自称街头之王 其实每天都在流浪")]
    [TestCase("你自称街头之王其实每天都在流浪")]
    [TestCase("你说自己是王我看你更像只狼")]
    [TestCase("You claim you own the night but run away from every light")]
    public void OneSentenceDissRecognizesNaturalClauseRhymes(string bars)
    {
        Assert.GreaterOrEqual(RhymePairs(bars), 1, bars);
    }

    [Test]
    public void RepeatingTheExactEndingStillDoesNotFarmRhymePoints()
    {
        Assert.AreEqual(0, RhymePairs("你说自己称王 其实还在称王"));
    }

    private int RhymePairs(string bars)
    {
        var method = typeof(ShowMeTheRapDemo).GetMethod(
            "AnalyzeDissRhymes", Private);
        Assert.NotNull(method);
        var analysis = method.Invoke(demo, new object[] { bars });
        var field = analysis.GetType().GetField("pairCount",
            BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (int)field.GetValue(analysis);
    }
}
