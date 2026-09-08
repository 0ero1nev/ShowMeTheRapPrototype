using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RecordStoreSalesTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private Type albumType;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Record-store sales test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        albumType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreAlbumData", BindingFlags.NonPublic);
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void StockUsesAllPressingsAndNeverDropsBelowZero()
    {
        var album = Album(40, 13, 0, 0, 0);

        Assert.AreEqual(27, Call<int>("RecordStoreAlbumStock", album));

        Field(album, "sold").SetValue(album, 52);
        Assert.AreEqual(0, Call<int>("RecordStoreAlbumStock", album));
    }

    [Test]
    public void CollectIncomePaysOnceAndKeepsLifetimeRevenue()
    {
        var first = Album(20, 8, 3, 81, 216);
        var second = Album(20, 5, 2, 54, 125);
        SetLedger(first, second);
        Set("cash", 40);

        Call("CollectRecordStoreIncome");

        Assert.AreEqual(175, Get<int>("cash"));
        Assert.AreEqual(0, Field(first, "weeklySold").GetValue(first));
        Assert.AreEqual(0, Field(first, "weeklyIncome").GetValue(first));
        Assert.AreEqual(216,
            Field(first, "cumulativeIncome").GetValue(first));
    }

    [Test]
    public void RestockAddsTwentyCopiesAndChargesPressingCost()
    {
        var album = Album(20, 20, 0, 0, 0);
        Set("cash", 500);
        Field(album, "salesRemainder").SetValue(album, .75f);

        Call("RestockRecordStoreAlbum", album);

        Assert.AreEqual(40, Field(album, "pressed").GetValue(album));
        Assert.AreEqual(200, Get<int>("cash"));
        Assert.AreEqual(0f,
            Field(album, "salesRemainder").GetValue(album));
    }

    [Test]
    public void SalesSettlementRunsAtWeekBoundaryAndKeepsFractionalProgress()
    {
        var album = Album(20, 0, 0, 0, 0);
        Field(album, "cohesion").SetValue(album, 0f);
        Field(album, "releaseGameDay").SetValue(album, 1.5f);
        SetLedger(album);
        LedgerField("lastSettlementGameDay").SetValue(
            Get<object>("recordStoreAlbumLedger"), 0f);
        var clock = Get<EconomyGameClock>("economyGameClock");
        clock.Restore(6.99f);

        Call("UpdateRecordStoreSales");

        Assert.AreEqual(0, Field(album, "sold").GetValue(album));

        clock.Restore(7.25f);
        Call("UpdateRecordStoreSales");

        Assert.AreEqual(5, Field(album, "sold").GetValue(album));
        Assert.AreEqual(.5f,
            (float)Field(album, "salesRemainder").GetValue(album), .0001f);
        Assert.AreEqual(200, Field(album, "weeklyIncome").GetValue(album));
        Assert.IsTrue((bool)LedgerField("statementUnread").GetValue(
            Get<object>("recordStoreAlbumLedger")));

        clock.Restore(13.99f);
        Call("UpdateRecordStoreSales");
        Assert.AreEqual(5, Field(album, "sold").GetValue(album));

        clock.Restore(14f);
        Call("UpdateRecordStoreSales");

        Assert.AreEqual(12, Field(album, "sold").GetValue(album));
        Assert.AreEqual(480, Field(album, "weeklyIncome").GetValue(album));
    }

    [Test]
    public void ViewingStatementDoesNotCollectPendingIncome()
    {
        var album = Album(20, 4, 4, 160, 160);
        SetLedger(album);
        var ledger = Get<object>("recordStoreAlbumLedger");
        LedgerField("statementUnread").SetValue(ledger, true);
        LedgerField("unvisitedSettlementWeeks").SetValue(ledger, 3);
        Set("cash", 25);

        Call("MarkRecordStoreStatementRead");

        Assert.IsFalse((bool)LedgerField("statementUnread").GetValue(ledger));
        Assert.AreEqual(0,
            LedgerField("unvisitedSettlementWeeks").GetValue(ledger));
        Assert.AreEqual(160, Field(album, "weeklyIncome").GetValue(album));
        Assert.AreEqual(25, Get<int>("cash"));
    }

    [Test]
    public void AlbumShelfProvidesEightRowsWithFourOrderedSlotsEach()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));

        var first = Call<Rect>("RecordStoreAlbumSlotRect", 0);
        var fourth = Call<Rect>("RecordStoreAlbumSlotRect", 3);
        var nextRow = Call<Rect>("RecordStoreAlbumSlotRect", 4);
        var rightShelf = Call<Rect>("RecordStoreAlbumSlotRect", 16);
        var finalSlot = Call<Rect>("RecordStoreAlbumSlotRect", 31);

        Assert.Greater(fourth.x, first.x);
        Assert.AreEqual(first.y, fourth.y, .001f);
        Assert.Greater(nextRow.y, first.y);
        Assert.Greater(rightShelf.x, first.x);
        Assert.Greater(finalSlot.x, rightShelf.x);
        Assert.Greater(finalSlot.y, rightShelf.y);
    }

    [Test]
    public void CustomerDensityFollowsPopularityBands()
    {
        Assert.AreEqual(1, Call<int>(
            "RecordStoreCustomerCapacityForPopularity", 0));
        Assert.AreEqual(2, Call<int>(
            "RecordStoreCustomerCapacityForPopularity", 100));
        Assert.AreEqual(3, Call<int>(
            "RecordStoreCustomerCapacityForPopularity", 300));
        Assert.AreEqual(4, Call<int>(
            "RecordStoreCustomerCapacityForPopularity", 600));
        Assert.AreEqual(5, Call<int>(
            "RecordStoreCustomerCapacityForPopularity", 1000));

        var quiet = Call<Vector2>(
            "RecordStoreCustomerSpawnRangeForPopularity", 99);
        var famous = Call<Vector2>(
            "RecordStoreCustomerSpawnRangeForPopularity", 1000);
        Assert.AreEqual(new Vector2(25f, 35f), quiet);
        Assert.AreEqual(new Vector2(6f, 12f), famous);
    }

    [Test]
    public void CustomerPaymentOnlyConsumesVisualQuota()
    {
        var album = Album(20, 3, 3, 120, 120);
        Field(album, "customerSalesVisualized").SetValue(album, 2);
        SetLedger(album);
        Set("cash", 75);

        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "albumIndex").SetValue(customer, 0);
        Field(customer, "position").SetValue(customer,
            new Vector2(860f, 626f));

        Call("CommitRecordStoreCustomerSale", customer, 1f);

        Assert.AreEqual(3, Field(album, "sold").GetValue(album));
        Assert.AreEqual(120, Field(album, "weeklyIncome").GetValue(album));
        Assert.AreEqual(3,
            Field(album, "customerSalesVisualized").GetValue(album));
        Assert.AreEqual(75, Get<int>("cash"));
    }

    private object Album(int pressed, int sold, int weeklySold,
        int weeklyIncome, int cumulativeIncome)
    {
        var album = Activator.CreateInstance(albumType);
        Field(album, "title").SetValue(album, "TEST PRESSING");
        Field(album, "pressed").SetValue(album, pressed);
        Field(album, "sold").SetValue(album, sold);
        Field(album, "weeklySold").SetValue(album, weeklySold);
        Field(album, "weeklyIncome").SetValue(album, weeklyIncome);
        Field(album, "cumulativeIncome").SetValue(album,
            cumulativeIncome);
        return album;
    }

    private void SetLedger(params object[] albums)
    {
        var ledgerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreAlbumLedger", BindingFlags.NonPublic);
        var ledger = Activator.CreateInstance(ledgerType);
        var list = (IList)ledgerType.GetField("albums",
            BindingFlags.Instance | BindingFlags.Public).GetValue(ledger);
        for (var index = 0; index < albums.Length; index++)
            list.Add(albums[index]);
        Set("recordStoreAlbumLedger", ledger);
    }

    private static FieldInfo Field(object target, string name)
    {
        return target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public);
    }

    private FieldInfo LedgerField(string name) =>
        Get<object>("recordStoreAlbumLedger").GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public);

    private void Set(string name, object value) =>
        typeof(ShowMeTheRapDemo).GetField(name, Private)
            .SetValue(demo, value);

    private T Get<T>(string name) =>
        (T)typeof(ShowMeTheRapDemo).GetField(name, Private)
            .GetValue(demo);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    private void Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);
}
