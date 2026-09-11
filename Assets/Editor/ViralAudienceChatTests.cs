using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ViralAudienceChatTests
{
    private const BindingFlags PrivateInstance =
        BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject demoObject;
    private ShowMeTheRapDemo demo;
    private UnityEngine.Random.State randomState;

    [SetUp]
    public void SetUp()
    {
        randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(4721);
        // No Awake, services, audio or career loading/saving in these tests.
        demoObject = new GameObject("Viral audience chat test");
        demoObject.SetActive(false);
        demo = demoObject.AddComponent<ShowMeTheRapDemo>();
        Set("playerId", "");
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(demoObject);
        UnityEngine.Random.state = randomState;
    }

    [TestCase("Zh")]
    [TestCase("En")]
    public void EveryResponseHasTenNativeChatLinesWithoutOldRareVariants(
        string language)
    {
        var cards = Static<Array>("ViralResponseCards");
        var ordinary = Static<string[][]>("ViralResponseCardClues" + language);
        var rare = Static<string[][]>("ViralResponseCardRareClues" + language);
        Assert.AreEqual(cards.Length, ordinary.Length);
        Assert.AreEqual(cards.Length, rare.Length);
        for (var card = 0; card < cards.Length; card++)
        {
            Assert.AreEqual(10, ordinary[card].Length);
            Assert.IsEmpty(rare[card]);
            foreach (var line in ordinary[card])
                AssertNaturalClue(line);
        }
    }

    [TestCase(0, "跟着 Groove", "FEEL THE GROOVE", 0)]
    [TestCase(1, "摆个 Pose", "STRIKE A POSE", 1)]
    [TestCase(2, "跟着跳", "DANCE ALONG", 2)]
    [TestCase(3, "回个爱心", "SEND SOME LOVE", 3)]
    [TestCase(4, "整个大的", "GO BIG", 6)]
    [TestCase(5, "回应弹幕", "REPLY TO CHAT", 5)]
    public void RenamedCardsDisplayLocalizedNamesAndKeepTheirAnimations(
        int index, string zh, string en, int action)
    {
        Set("uiLanguageIndex", 0);
        Assert.AreEqual(zh, Invoke("ViralResponseCardName", index));
        Set("uiLanguageIndex", 1);
        Assert.AreEqual(en, Invoke("ViralResponseCardName", index));
        var card = Static<Array>("ViralResponseCards").GetValue(index);
        Assert.AreEqual(action, Message<int>(card, "animationAction"));
    }

    [TestCase("Zh")]
    [TestCase("En")]
    public void FillerCannotAccidentallyNameAnAction(string language)
    {
        var pool = Static<string[]>("ViralMomentAmbientChat" + language);
        Assert.GreaterOrEqual(pool.Length, 20);
        foreach (var line in pool) AssertNaturalClue(line);
    }

    [Test]
    public void DanceLoveAndAttentionCluesStayInTheirOwnCardPools()
    {
        var zh = Static<string[][]>("ViralResponseCardCluesZh");
        var en = Static<string[][]>("ViralResponseCardCluesEn");
        CollectionAssert.Contains(zh[2], "这段不跳？");
        CollectionAssert.Contains(en[2], "MOVE BRO");
        CollectionAssert.Contains(zh[3], "我们还是爱你的");
        CollectionAssert.Contains(en[3], "WE LOVE U");
        CollectionAssert.Contains(zh[5], "主播看弹幕吗");
        CollectionAssert.Contains(en[5], "READ CHAT BRO");
        CollectionAssert.DoesNotContain(zh[5], "我们还是爱你的");
        CollectionAssert.DoesNotContain(en[5], "WE LOVE U");
        CollectionAssert.DoesNotContain(zh[3], "主播看弹幕吗");
        CollectionAssert.DoesNotContain(en[3], "READ CHAT BRO");
    }

    [TestCase(false, 0)]
    [TestCase(true, 0)]
    [TestCase(false, 1)]
    [TestCase(true, 1)]
    [TestCase(false, 2)]
    [TestCase(true, 2)]
    [TestCase(false, 3)]
    [TestCase(true, 3)]
    [TestCase(false, 4)]
    [TestCase(true, 4)]
    [TestCase(false, 5)]
    [TestCase(true, 5)]
    public void EvenRareRollsOnlyUseTheSuppliedChatPool(
        bool english, int card)
    {
        Set("uiLanguageIndex", english ? 1 : 0);
        Set("viralMomentPreferredCard", card);
        var language = english ? "En" : "Zh";
        var ordinary = Static<string[][]>("ViralResponseCardClues" + language)[card];
        foreach (var roll in new[] { 0f, .079f, .08f, 1f })
            for (var i = 0; i < 20; i++)
                CollectionAssert.Contains(ordinary,
                    (string)Invoke("PickViralPreferredCardClue", roll));
        Assert.IsFalse(Get<bool>("viralMomentRareClueUsed"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ActualChatMixUsesNativePoolsAndDistinctClueColors(bool english)
    {
        Set("uiLanguageIndex", english ? 1 : 0);
        var language = english ? "En" : "Zh";
        var ordinary = Static<string[][]>("ViralResponseCardClues" + language);
        var rare = Static<string[][]>("ViralResponseCardRareClues" + language);
        var filler = Static<string[]>("ViralMomentAmbientChat" + language);
        var messages = Get<IList>("viralLiveComments");
        for (var card = 0; card < 6; card++)
        {
            Invoke("RollViralMomentCards");
            Set("viralMomentPreferredCard", card);
            messages.Clear();
            var clueCount = 0;
            var rareCount = 0;
            string previous = null;
            Color? previousClueColor = null;
            var clueColors = new HashSet<Color>();
            for (var i = 0; i < 100; i++)
            {
                Invoke("SpawnViralPreMomentChat");
                var message = messages[messages.Count - 1];
                var text = Message<string>(message, "text");
                var type = Message<ViralChatMessageType>(message, "chatType");
                var color = Message<Color>(message, "color");
                Assert.AreEqual("Normal", Message<object>(message, "tag").ToString());
                Assert.AreNotEqual(previous, text);
                previous = text;
                if (i == 0) Assert.AreEqual(ViralChatMessageType.Ambient, type);
                if (type == ViralChatMessageType.Ambient)
                {
                    CollectionAssert.Contains(filler, text);
                    Assert.AreEqual(0f, Message<float>(message, "influence"));
                    Assert.AreEqual(Color.white, color);
                }
                else
                {
                    clueCount++;
                    Assert.Greater(Message<float>(message, "influence"), 0f);
                    Assert.AreNotEqual(Color.white, color);
                    if (previousClueColor.HasValue)
                        Assert.AreNotEqual(previousClueColor.Value, color);
                    previousClueColor = color;
                    clueColors.Add(color);
                    if (Array.IndexOf(rare[card], text) >= 0) rareCount++;
                    else CollectionAssert.Contains(ordinary[card], text);
                }
                Assert.LessOrEqual(Get<int>("viralPreMomentClueStreak"), 2);
                Assert.LessOrEqual(Get<int>("viralPreMomentAmbientStreak"), 2);
            }
            Assert.That(clueCount, Is.InRange(33, 66));
            Assert.LessOrEqual(rareCount, 1);
            Assert.AreEqual(5, clueColors.Count);
        }
    }

    [TestCase(ViralChatMessageType.Request)]
    [TestCase(ViralChatMessageType.Expectation)]
    [TestCase(ViralChatMessageType.Prediction)]
    public void EveryClueTypeUsesBrightColorsWithoutConsumingGameplayRandom(
        ViralChatMessageType type)
    {
        var before = UnityEngine.Random.state;
        var seen = new HashSet<Color>();
        Color? previous = null;
        for (var i = 0; i < 10; i++)
        {
            var color = (Color)Invoke("ViralLiveCommentColor", type);
            Assert.AreNotEqual(Color.white, color);
            Assert.AreEqual(1f, color.a);
            Assert.GreaterOrEqual(Mathf.Max(color.r, Mathf.Max(color.g, color.b)), .9f);
            if (previous.HasValue) Assert.AreNotEqual(previous.Value, color);
            seen.Add(color);
            previous = color;
        }
        Assert.AreEqual(5, seen.Count);
        Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(UnityEngine.Random.state));
    }

    [TestCase(ViralChatMessageType.Ambient)]
    [TestCase(ViralChatMessageType.Reaction)]
    [TestCase(ViralChatMessageType.Troll)]
    public void NonCluesAreWhiteForEveryTagAndDoNotAdvancePalette(
        ViralChatMessageType type)
    {
        var tagType = typeof(ShowMeTheRapDemo).GetNestedType(
            "ViralCommentTag", BindingFlags.NonPublic);
        var messages = Get<IList>("viralLiveComments");
        foreach (var tag in Enum.GetValues(tagType))
        {
            Invoke("SpawnViralTaggedComment", tag, 0f, "ordinary chat",
                null, 1f, type, "", 0f);
            Assert.AreEqual(Color.white,
                Message<Color>(messages[messages.Count - 1], "color"),
                type + " / " + tag);
        }
        Assert.AreEqual(0, Get<int>("viralClueColorIndex"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AmbientAudienceTrendsAlsoUseTheCluePalette(bool english)
    {
        Set("uiLanguageIndex", english ? 1 : 0);
        var messages = Get<IList>("viralLiveComments");
        var colors = new HashSet<Color>();
        var seen = new HashSet<int>();
        var previousCard = -1;
        Color? previous = null;
        for (var i = 0; i < 18; i++)
        {
            Invoke("SpawnViralAudienceTrendComment");
            var message = messages[messages.Count - 1];
            Assert.AreEqual(ViralChatMessageType.Expectation,
                Message<ViralChatMessageType>(message, "chatType"));
            var target = Message<string>(message, "targetResponse");
            var cards = Static<Array>("ViralResponseCards");
            var card = Get<int>("viralLastAmbientTrendCard");
            Assert.AreNotEqual(previousCard, card);
            previousCard = card;
            Assert.AreEqual(ViralResponseRelation.Strong,
                ViralResponseDealPolicy.RelationFor(target,
                    Message<string>(cards.GetValue(card), "id")));
            var pools = Static<string[][]>("ViralResponseCardClues" +
                (english ? "En" : "Zh"));
            CollectionAssert.Contains(pools[card], Message<string>(message, "text"));
            Assert.IsTrue(seen.Add(card));
            if (i % 6 == 5)
            {
                Assert.AreEqual(6, seen.Count);
                seen.Clear();
            }
            var color = Message<Color>(message, "color");
            Assert.AreNotEqual(Color.white, color);
            if (previous.HasValue) Assert.AreNotEqual(previous.Value, color);
            previous = color;
            colors.Add(color);
        }
        Assert.AreEqual(5, colors.Count);
        CollectionAssert.AreEqual(new int[6], Get<int[]>("viralMomentTrendUseCounts"),
            "Ambient chatter must not consume the Moment rotation.");
    }

    [TestCase(false, 5f)]
    [TestCase(true, 36f)]
    [TestCase(false, 65f)]
    [TestCase(true, 95f)]
    public void RealMomentSequenceCoversEveryMoveEvenWhenSkillAndHypeDominate(
        bool english, float hype)
    {
        var cards = Static<Array>("ViralResponseCards");
        var pools = Static<string[][]>("ViralResponseCardClues" +
            (english ? "En" : "Zh"));
        Set("uiLanguageIndex", english ? 1 : 0);
        Set("viralSongDuration", 60f);
        for (var seed = 0; seed < 20; seed++)
        {
            UnityEngine.Random.InitState(seed);
            Set("viralSelectedSong", seed % 5);
            Invoke("InitializeViralAudienceMood");
            // Reproduce the strongest version of the old feedback lock-in.
            var mood = Get<object>("viralAudienceMood");
            foreach (var field in new[] { "funny", "cute", "interaction" })
                mood.GetType().GetField(field).SetValue(mood, 0f);
            foreach (var field in new[] { "skill", "hype" })
                mood.GetType().GetField(field).SetValue(mood, 100f);
            Set("viralAudienceMood", mood);
            Set("viralTargetHype", hype);
            Invoke("GenerateViralChallengeNodes");
            var nodes = Get<IList>("viralChallengeNodes");
            Assert.AreEqual(6, nodes.Count);
            var previous = -1;
            for (var cycle = 0; cycle < 3; cycle++)
            {
                var seen = new HashSet<int>();
                foreach (var node in nodes)
                {
                    Set("viralActiveMomentNode", node);
                    Invoke("PrepareViralMomentChatTrend", node);
                    var planned = Get<int>("viralPlannedMomentCard");
                    Invoke("RollViralMomentCards");
                    var preferred = Get<int>("viralMomentPreferredCard");
                    Assert.AreEqual(planned, preferred);
                    Assert.AreNotEqual(previous, preferred);
                    previous = preferred;
                    Assert.IsTrue(seen.Add(preferred));

                    var trend = Get<object>("viralMomentTrendPrimary")
                        .ToString().ToLowerInvariant();
                    var choices = Get<int[]>("viralMomentCardChoices");
                    Assert.AreEqual(3, new HashSet<int>(choices).Count);
                    CollectionAssert.Contains(choices, preferred);
                    var relations = new HashSet<ViralResponseRelation>();
                    foreach (var choice in choices)
                        relations.Add(ViralResponseDealPolicy.RelationFor(trend,
                            Message<string>(cards.GetValue(choice), "id")));
                    Assert.AreEqual(3, relations.Count);
                    Assert.AreEqual(ViralResponseRelation.Strong,
                        ViralResponseDealPolicy.RelationFor(trend,
                            Message<string>(cards.GetValue(preferred), "id")));

                    var messages = Get<IList>("viralLiveComments");
                    messages.Clear();
                    var clues = 0;
                    for (var i = 0; i < 8; i++)
                    {
                        Invoke("SpawnViralPreMomentChat");
                        var message = messages[messages.Count - 1];
                        if (Message<ViralChatMessageType>(message, "chatType") ==
                            ViralChatMessageType.Ambient) continue;
                        clues++;
                        CollectionAssert.Contains(pools[preferred],
                            Message<string>(message, "text"));
                        Assert.AreEqual(trend, Message<string>(message, "targetResponse"));
                    }
                    Assert.Greater(clues, 0);
                }
                Assert.AreEqual(6, seen.Count);
            }
        }
    }

    [Test]
    public void NewStreamResetsBothRotationsAndGuideDoesNotConsumeMoments()
    {
        Invoke("PrepareViralMomentChatTrend", new object[] { null });
        Invoke("RollViralMomentCards");
        Invoke("SpawnViralAudienceTrendComment");

        Invoke("InitializeViralAudienceMood");

        CollectionAssert.AreEqual(new int[6], Get<int[]>("viralMomentTrendUseCounts"));
        CollectionAssert.AreEqual(new int[6], Get<int[]>("viralAmbientTrendUseCounts"));
        Assert.AreEqual(-1, Get<int>("viralLastMomentTrendCard"));
        Assert.AreEqual(-1, Get<int>("viralLastAmbientTrendCard"));
        Assert.AreEqual(-1, Get<int>("viralPlannedMomentCard"));
        Invoke("RollViralMomentCards");
        Invoke("BeginViralLiveGuide");
        CollectionAssert.AreEqual(new int[6], Get<int[]>("viralMomentTrendUseCounts"));
    }

    [Test]
    public void OpeningGuideAlsoContainsColoredCluesAndWhiteFiller()
    {
        Invoke("RollViralMomentCards");
        Invoke("BeginViralLiveGuide");
        var clueColors = new HashSet<Color>();
        var fillerCount = 0;
        foreach (var message in Get<IList>("viralLiveComments"))
        {
            var color = Message<Color>(message, "color");
            if (Message<ViralChatMessageType>(message, "chatType") == ViralChatMessageType.Ambient)
            {
                Assert.AreEqual(Color.white, color);
                fillerCount++;
            }
            else
            {
                Assert.AreNotEqual(Color.white, color);
                clueColors.Add(color);
            }
        }
        Assert.Greater(fillerCount, 0);
        Assert.GreaterOrEqual(clueColors.Count, 2);
    }

    [Test]
    public void NewMomentResetsMixAndRareAllowance()
    {
        Set("viralPreMomentClueStreak", 2);
        Set("viralPreMomentAmbientStreak", 1);
        Set("viralMomentRareClueUsed", true);

        Invoke("RollViralMomentCards");

        Assert.AreEqual(0, Get<int>("viralPreMomentClueStreak"));
        Assert.AreEqual(0, Get<int>("viralPreMomentAmbientStreak"));
        Assert.IsFalse(Get<bool>("viralMomentRareClueUsed"));
    }

    [Test]
    public void MomentUsesHintThenCardThenLockedTimingSequence()
    {
        var nodeType = typeof(ShowMeTheRapDemo).GetNestedType("ViralChallengeNode",
            BindingFlags.NonPublic);
        var node = Activator.CreateInstance(nodeType, true);
        nodeType.GetField("time").SetValue(node, 20f);
        Get<IList>("viralChallengeNodes").Add(node);
        Set("viralSongTime", 11f);
        Set("viralNextAutoPerformanceAt", float.PositiveInfinity);

        Invoke("UpdateViralMomentInteraction");

        var messages = Get<IList>("viralLiveComments");
        Assert.AreEqual("AudienceHint",
            Get<object>("viralMomentInteractionState").ToString());
        Assert.AreEqual(3, messages.Count);
        foreach (var message in messages)
            Assert.AreNotEqual(ViralChatMessageType.Ambient,
                Message<ViralChatMessageType>(message, "chatType"));
        Set("viralSongTime", 13f);
        Invoke("UpdateViralMomentInteraction");
        Assert.AreEqual("CardSelect",
            Get<object>("viralMomentInteractionState").ToString());
        foreach (var message in messages)
            message.GetType().GetField("bornAt").SetValue(message,
                Time.unscaledTime - 20f);
        Set("viralChallengeOpen", true);
        Invoke("UpdateViralChallenge");
        Assert.AreEqual(3, messages.Count,
            "Moment hints must remain visible for the full card choice.");
        var preferred = Get<int>("viralMomentPreferredCard");
        Set("viralCardSelectionStartedAt", Time.unscaledTime - 3f);
        Invoke("SelectViralResponseCard", preferred);
        Assert.AreEqual("CardLocked",
            Get<object>("viralMomentInteractionState").ToString());
        Assert.AreEqual(-1f, Get<float>("viralCardSelectionStartedAt"));
        Assert.GreaterOrEqual(Get<float>("viralCardSelectionPausedSeconds"),
            2.9f);
        Set("viralSongTime", 16f);
        Invoke("UpdateViralMomentInteraction");
        Assert.AreEqual("Timing",
            Get<object>("viralMomentInteractionState").ToString());
    }

    [Test]
    public void CardSelectionTimesOutAfterTenSecondsAndKeepsMomentAhead()
    {
        var nodeType = typeof(ShowMeTheRapDemo).GetNestedType(
            "ViralChallengeNode", BindingFlags.NonPublic);
        var node = Activator.CreateInstance(nodeType, true);
        nodeType.GetField("time").SetValue(node, 20f);
        Set("viralActiveMomentNode", node);
        Set("viralSongTime", 13f);
        Set("viralCardSelectionStartedAt", Time.unscaledTime - 10.1f);
        var stateType = typeof(ShowMeTheRapDemo).GetNestedType(
            "ViralMomentInteractionState", BindingFlags.NonPublic);
        Set("viralMomentInteractionState", Enum.Parse(stateType,
            "CardSelect"));

        Invoke("UpdateViralMomentInteraction");

        Assert.AreEqual("CardLocked",
            Get<object>("viralMomentInteractionState").ToString());
        Assert.GreaterOrEqual(Get<int>("viralMomentSelectedCard"), 0);
        Assert.AreEqual(13f, Get<float>("viralSongTime"));
    }

    private static void AssertNaturalClue(string text)
    {
        Assert.IsNotEmpty(text);
        foreach (var instruction in new[] { "比心", "枪指", "做个枪", "挥个手",
                     "摔倒", "选一", "按下", "finger gun", "do the heart",
                     "give chat a heart", "fall down", "wave if", "press ",
                     "click ", "pick a card" })
            StringAssert.DoesNotContain(instruction, text.ToLowerInvariant());
        Assert.IsFalse(ViralChatTextPolicy.ContainsBannedAiTerm(text));
    }

    private static T Static<T>(string name)
    {
        return (T)typeof(ShowMeTheRapDemo).GetField(name,
            BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    }

    private T Get<T>(string name)
    {
        return (T)typeof(ShowMeTheRapDemo).GetField(name, PrivateInstance).GetValue(demo);
    }

    private void Set(string name, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(name, PrivateInstance).SetValue(demo, value);
    }

    private object Invoke(string name, params object[] arguments)
    {
        return typeof(ShowMeTheRapDemo).GetMethod(name, PrivateInstance)
            .Invoke(demo, arguments);
    }

    private static T Message<T>(object message, string field)
    {
        return (T)message.GetType().GetField(field).GetValue(message);
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Viral Audience Chat")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(ViralAudienceChatTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                var tests = new ViralAudienceChatTests();
                try
                {
                    tests.SetUp();
                    method.Invoke(tests, args);
                    count++;
                }
                finally { tests.TearDown(); }
            }
        }
        Debug.Log($"[VIRAL AUDIENCE CHAT TESTS] {count} checks passed.");
    }
}
