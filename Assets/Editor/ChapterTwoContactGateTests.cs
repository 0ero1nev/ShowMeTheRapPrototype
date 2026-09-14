using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ChapterTwoContactGateTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Chapter two contact gate test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void FinishingFirstTaskDoesNotRevealChapterTwoContacts()
    {
        Get<bool[]>("completedTasks")[0] = true;

        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 10),
            "The influencer challenge must stay out of chapter one.");
        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 12),
            "The pill seller must stay out of chapter one.");
        Assert.IsFalse((bool)Call("PillSellerHasUnread"));
        Assert.IsFalse(Get<bool>("pillSellerContactUnlocked"));
    }

    [Test]
    public void SavedChapterTwoUnlockFlagsRestoreContacts()
    {
        Set("internetChallengeContactUnlocked", true);
        Set("internetChallengeContactUnread", true);
        Set("pillSellerContactUnlocked", true);
        Set("pillSellerContactUnread", true);

        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 10));
        Assert.IsTrue((bool)Call("InternetChallengeContactHasUnread"));
        Assert.IsTrue((bool)Call("IsPhoneContactUnlocked", 12));
        Assert.IsTrue((bool)Call("PillSellerHasUnread"));
        Assert.IsTrue((bool)Call("AnyPhoneMessageUnread"));
    }

    [Test]
    public void CompletedLiveTaskNeverReportsAnotherUnreadInvite()
    {
        Set("internetChallengeContactUnlocked", true);
        Set("internetChallengeContactUnread", true);
        var record = Get<object>("viralChallengeRecord");
        record.GetType().GetField("challengeType").SetValue(record, "COOL");

        Assert.IsFalse((bool)Call("InternetChallengeContactHasUnread"));
    }

    [Test]
    public void InternetDistrictRestoresFromSavedUnlockFlag()
    {
        Set("internetDistrictStoryUnlocked", true);

        Assert.IsTrue((bool)Call("IsInternetDistrictUnlocked"),
            "The chapter-two map hotspot must restore from its saved flag.");
    }

#if UNITY_EDITOR
    [Test]
    public void EditorStartupInjectsUnlockedChapterTwoInvite()
    {
        Set("showingPrologue", false);
        Set("internetChallengeContactUnlocked", true);
        Set("taskUnread", false);
        Set("contactsUnread", false);

        Call("EnsureInternetChallengeDebugAccess");

        Assert.IsTrue(Get<bool>("internetChallengeDebugAccessInitialized"));
        Assert.IsTrue(Get<bool>("taskUnread"));
        Assert.IsTrue(Get<bool>("contactsUnread"));
    }

    [Test]
    public void EditorStartupDoesNotReinjectCompletedLiveTaskInvite()
    {
        Set("showingPrologue", false);
        Set("internetChallengeContactUnlocked", true);
        Set("internetChallengeContactUnread", false);
        Set("taskUnread", false);
        Set("contactsUnread", false);
        var record = Get<object>("viralChallengeRecord");
        record.GetType().GetField("challengeType").SetValue(record, "VIRAL");

        Call("EnsureInternetChallengeDebugAccess");

        Assert.IsTrue(Get<bool>("internetChallengeDebugAccessInitialized"));
        Assert.IsFalse(Get<bool>("internetChallengeDebugInviteUnread"));
        Assert.IsFalse(Get<bool>("taskUnread"));
        Assert.IsFalse(Get<bool>("contactsUnread"));
    }
#endif

    [MenuItem("Tools/Show Me The Rap/Tests/Chapter Two Contact Gate")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(ChapterTwoContactGateTests).GetMethods())
        {
            if (!method.IsDefined(typeof(TestAttribute), false)) continue;
            var tests = new ChapterTwoContactGateTests();
            try
            {
                tests.SetUp();
                method.Invoke(tests, Array.Empty<object>());
                count++;
            }
            finally { tests.TearDown(); }
        }
        Debug.Log($"[CHAPTER TWO CONTACT GATE TESTS] {count} checks passed.");
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);
}
