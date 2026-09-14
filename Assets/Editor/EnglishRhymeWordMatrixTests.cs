using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class EnglishRhymeWordMatrixTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("English rhyme word matrix test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private object Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private |
            BindingFlags.Static).Invoke(demo, args);

    private string Key(string word) => (string)Call(
        "FirstChapterRhymeKeyFromText", "The last word is " + word);

    [TestCase("night", "light")]
    [TestCase("flow", "show")]
    [TestCase("fire", "desire")]
    [TestCase("game", "flame")]
    public void PerfectRhymesCountAcrossEnglishLyricPaths(string left,
        string right)
    {
        AssertAcceptedEverywhere(left, right, RhymeLevel.Perfect);
    }

    [TestCase("room", "move")]
    [TestCase("truth", "choose")]
    [TestCase("heart", "dark")]
    [TestCase("late", "rain")]
    [TestCase("mind", "time")]
    [TestCase("on", "dawn")]
    [TestCase("cat", "bet")]
    [TestCase("ship", "deep")]
    [TestCase("luck", "rock")]
    [TestCase("full", "fool")]
    [TestCase("thought", "throat")]
    public void NearRhymesCountAcrossEnglishLyricPaths(string left,
        string right)
    {
        AssertAcceptedEverywhere(left, right, RhymeLevel.Good);
    }

    [TestCase("night", "room")]
    [TestCase("cat", "flow")]
    [TestCase("dawn", "deep")]
    [TestCase("flame", "truth")]
    public void UnrelatedEndingsDoNotCountAsRhymes(string left, string right)
    {
        Assert.IsFalse((bool)Call("FirstChapterRhymeKeysMatch",
            Key(left), Key(right)));
        Assert.AreEqual(RhymeLevel.None, Call("AnalyzeLyricRhyme",
            "The last word is " + left, "The last word is " + right));
        Assert.IsFalse((bool)Call("FreestyleLinesRhyme",
            "The last word is " + left, "The last word is " + right));
    }

    private void AssertAcceptedEverywhere(string left, string right,
        RhymeLevel expectedPreviewLevel)
    {
        var leftLine = "The last word is " + left;
        var rightLine = "The last word is " + right;
        Assert.IsTrue((bool)Call("FirstChapterRhymeKeysMatch",
            Key(left), Key(right)), left + " / " + right +
            " should count in guided lyrics.");
        Assert.AreEqual(expectedPreviewLevel, Call("AnalyzeLyricRhyme",
            leftLine, rightLine), left + " / " + right +
            " should count in the lyric preview.");
        Assert.IsTrue((bool)Call("FreestyleLinesRhyme", leftLine,
            rightLine), left + " / " + right +
            " should count in freestyle.");

        var analysis = Call("AnalyzeRecordedRhymes",
            leftLine + "\n" + rightLine, false);
        var analysisType = analysis.GetType();
        Assert.AreEqual(1, analysisType.GetField("pairCount")
            .GetValue(analysis), left + " / " + right +
            " should count in recorded lyrics.");
    }

    [UnityEditor.MenuItem(
        "Tools/Show Me The Rap/Tests/English Rhyme Word Matrix %#&r")]
    public static void RunChecks()
    {
        var perfect = new[]
        {
            new[] { "night", "light" }, new[] { "flow", "show" },
            new[] { "fire", "desire" }, new[] { "game", "flame" }
        };
        var near = new[]
        {
            new[] { "room", "move" }, new[] { "truth", "choose" },
            new[] { "heart", "dark" }, new[] { "late", "rain" },
            new[] { "mind", "time" }, new[] { "on", "dawn" },
            new[] { "cat", "bet" }, new[] { "ship", "deep" },
            new[] { "luck", "rock" }, new[] { "full", "fool" },
            new[] { "thought", "throat" }
        };
        var negative = new[]
        {
            new[] { "night", "room" }, new[] { "cat", "flow" },
            new[] { "dawn", "deep" }, new[] { "flame", "truth" }
        };
        var count = 0;
        foreach (var pair in perfect)
        {
            RunOne(test => test.PerfectRhymesCountAcrossEnglishLyricPaths(
                pair[0], pair[1]));
            count++;
        }
        foreach (var pair in near)
        {
            RunOne(test => test.NearRhymesCountAcrossEnglishLyricPaths(
                pair[0], pair[1]));
            count++;
        }
        foreach (var pair in negative)
        {
            RunOne(test => test.UnrelatedEndingsDoNotCountAsRhymes(
                pair[0], pair[1]));
            count++;
        }
        Debug.Log($"[ENGLISH RHYME WORD MATRIX] {count} checks passed.");
    }

    private static void RunOne(Action<EnglishRhymeWordMatrixTests> check)
    {
        var test = new EnglishRhymeWordMatrixTests();
        try
        {
            test.SetUp();
            check(test);
        }
        finally
        {
            test.TearDown();
        }
    }
}
