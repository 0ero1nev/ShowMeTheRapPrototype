using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RecordStoreAlteredDialogueTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Record-store altered dialogue test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("uiLanguageIndex", 0);
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void ExtraOwnerOptionOnlyAppearsDuringCurrentAlteredState()
    {
        Set("pillEffectActive", false);
        Assert.IsFalse(Call<bool>("RecordStoreAlteredDialogueOptionAvailable"));

        Call("ActivateAlteredState", 1);
        Assert.IsTrue(Call<bool>("RecordStoreAlteredDialogueOptionAvailable"));

        Call("CompletePillEffectSession");
        Assert.IsFalse(Call<bool>("RecordStoreAlteredDialogueOptionAvailable"));
    }

    [Test]
    public void ClickingAlteredOptionStartsMultiLineOwnerConversation()
    {
        Call("BeginRecordStoreAlteredDialogue", 3);

        Assert.IsTrue(Get<bool>("recordStoreAlteredDialogueActive"));
        Assert.AreEqual(3, Get<int>("recordStoreAlteredDialogueLevel"));
        Assert.AreEqual(0, Get<int>("recordStoreAlteredDialogueLineIndex"));
        Assert.Greater(CallStatic<int>("RecordStoreAlteredDialogueVariantCount",
            3), 1);
        Assert.IsNotEmpty(Call<string>("CurrentRecordStoreAlteredDialogueText"));
    }

    [Test]
    public void FirstLevelFourConversationUsesTheStoreBoundaryDialogue()
    {
        Call("ResetRecordStoreAlteredDialogueSession");
        Call("BeginRecordStoreAlteredDialogue", 4);

        Assert.AreEqual(0, Get<int>("recordStoreAlteredDialogueVariant"));
        Assert.AreEqual("最近卖得怎么样？",
            Call<string>("CurrentRecordStoreAlteredDialogueText"));
    }

    [Test]
    public void SameSessionExhaustsLevelPoolWithoutRepeating()
    {
        Set("pillEffectActivatedUtcTicks", 123456789L);
        Call("ResetRecordStoreAlteredDialogueSession");
        var variants = new HashSet<int>();

        for (var index = 0; index < 3; index++)
        {
            Call("BeginRecordStoreAlteredDialogue", 1);
            variants.Add(Get<int>("recordStoreAlteredDialogueVariant"));
        }

        Assert.AreEqual(3, variants.Count);
        var previous = Get<int>("recordStoreAlteredDialogueVariant");
        Call("BeginRecordStoreAlteredDialogue", 1);
        Assert.AreNotEqual(previous,
            Get<int>("recordStoreAlteredDialogueVariant"));
    }

    [Test]
    public void NewPillSessionRestoresLevelFourPriorityDialogue()
    {
        Call("BeginRecordStoreAlteredDialogue", 4);
        Call("BeginRecordStoreAlteredDialogue", 4);
        Assert.AreNotEqual(0, Get<int>("recordStoreAlteredDialogueVariant"));

        Call("ResetRecordStoreAlteredDialogueSession");
        Call("BeginRecordStoreAlteredDialogue", 4);

        Assert.AreEqual(0, Get<int>("recordStoreAlteredDialogueVariant"));
    }

    [Test]
    public void DialoguePoolsMatchAuthoredVariantCounts()
    {
        CollectionAssert.AreEqual(new[] { 3, 3, 4, 5 }, new[]
        {
            CallStatic<int>("RecordStoreAlteredDialogueVariantCount", 1),
            CallStatic<int>("RecordStoreAlteredDialogueVariantCount", 2),
            CallStatic<int>("RecordStoreAlteredDialogueVariantCount", 3),
            CallStatic<int>("RecordStoreAlteredDialogueVariantCount", 4)
        });
    }

    private void Set(string name, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);
    }

    private T Get<T>(string name)
    {
        return (T)typeof(ShowMeTheRapDemo).GetField(name, Private)
            .GetValue(demo);
    }

    private void Call(string name, params object[] args)
    {
        Method(name, args).Invoke(demo, args);
    }

    private T Call<T>(string name, params object[] args)
    {
        return (T)Method(name, args).Invoke(demo, args);
    }

    private static T CallStatic<T>(string name, params object[] args)
    {
        return (T)Method(name, args).Invoke(null, args);
    }

    private static MethodInfo Method(string name, object[] args)
    {
        var types = new Type[args.Length];
        for (var index = 0; index < args.Length; index++)
            types[index] = args[index].GetType();
        var method = typeof(ShowMeTheRapDemo).GetMethod(name, Private,
            null, types, null);
        Assert.NotNull(method, name);
        return method;
    }
}
