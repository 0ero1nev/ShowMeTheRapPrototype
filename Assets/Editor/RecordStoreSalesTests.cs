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

    [TestCase(0, "“这周很安静。再等等，别急着乱动。”")]
    [TestCase(1, "\"QUIET WEEK. WAIT IT OUT. DON'T PANIC.\"")]
    public void QuietWeekDoesNotSuggestUnavailableCoverEditing(
        int language, string expected)
    {
        Set("uiLanguageIndex", language);
        SetLedger(Album(20, 0, 0, 0, 0));

        Assert.AreEqual(expected,
            Call<string>("RecordStoreSalesOwnerQuote", 0));
    }

    [Test]
    public void SalesFooterOwnerNameClearsThePortrait()
    {
        var panel = new Rect(30f, 584f, 1096f, 146f);
        var portrait = Call<Rect>(
            "RecordStoreSalesOwnerPortraitRect", panel);
        var name = Call<Rect>("RecordStoreSalesOwnerNameRect", panel);
        var quote = Call<Rect>("RecordStoreSalesOwnerQuoteRect", panel);

        Assert.GreaterOrEqual(name.x, portrait.xMax + 40f);
        Assert.AreEqual(name.x, quote.x);
    }

    [Test]
    public void OwnerEntryHintSitsDirectlyAboveThePortrait()
    {
        var owner = new Rect(954f, 302.6667f, 160f * 4f / 9f,
            282f * 4f / 9f);

        var hint = Call<Rect>("RecordStoreOwnerHintRect", owner);

        Assert.LessOrEqual(hint.yMax, owner.y);
        Assert.Greater(hint.width, owner.width);
        Assert.GreaterOrEqual(hint.x, 0f);
        Assert.LessOrEqual(hint.xMax, 1180f);
        Assert.That(hint.center.x, Is.EqualTo(owner.center.x).Within(1f));
    }

    [TestCase(0, "你是那个做《After Rain》的？")]
    [TestCase(1, "You're the one who made After Rain?")]
    [TestCase(2, "After Rainを作ったのは君か？")]
    [TestCase(3, "After Rain 만든 사람이 너야?")]
    public void OwnerIntroductionUsesThePlayersReleasedSongName(
        int language, string expected)
    {
        Set("uiLanguageIndex", language);
        var song = new MusicFileData
        {
            id = "heartbreak-player-master",
            displayName = "After Rain.wav",
            type = MusicFileType.FullMix,
            lyricTaskIndex = 3,
            hasBeenReleased = true
        };

        Call("QueueRecordStoreOwnerIntroduction", song);

        Assert.AreEqual("After Rain",
            Get<string>("recordStoreOwnerIntroSongTitle"));
        Assert.AreEqual(expected,
            Call<string>("RecordStoreOwnerIntroductionLine", 0));
    }

    [Test]
    public void MarketingCampaignsChargeOnceStackAndLastExactlySevenDays()
    {
        var album = Album(40, 0, 0, 0, 0);
        Field(album, "id").SetValue(album, "campaign-album");
        Field(album, "songIds").SetValue(album,
            new[] { "track-a", "track-b", "track-c" });
        SetLedger(album);
        Set("cash", 800);
        var clock = Get<EconomyGameClock>("economyGameClock");
        clock.Restore(2f);

        Call("PurchaseRecordStorePosterCampaign");
        Call("PurchaseRecordStoreMusicCampaign");

        Assert.AreEqual(0, Get<int>("cash"));
        Assert.AreEqual(31.5f,
            Call<float>("RecordStoreSalesForPeriod", 2f, 0f, 14f),
            .0001f);
        Assert.NotNull(Call<object>("RecordStoreActiveMarketingCampaign",
            CampaignType("RecordStoreMarketingPosterCampaign"), 8.999f));
        Assert.NotNull(Call<object>("RecordStoreActiveMarketingCampaign",
            CampaignType("RecordStoreMarketingMusicCampaign"), 8.999f));
        Assert.IsNull(Call<object>("RecordStoreActiveMarketingCampaign",
            CampaignType("RecordStoreMarketingPosterCampaign"), 9f));
        Assert.IsNull(Call<object>("RecordStoreActiveMarketingCampaign",
            CampaignType("RecordStoreMarketingMusicCampaign"), 9f));
    }

    [Test]
    public void MarketingMusicChoosesOnlyFromShelvedAlbums()
    {
        var first = Album(20, 0, 0, 0, 0);
        Field(first, "songIds").SetValue(first,
            new[] { "shelf-a", "shelf-b", "shelf-c" });
        var second = Album(20, 0, 0, 0, 0);
        Field(second, "songIds").SetValue(second,
            new[] { "shelf-d", "shelf-e", "shelf-f" });
        SetLedger(first, second);

        CollectionAssert.Contains(new[]
            {
                "shelf-a", "shelf-b", "shelf-c",
                "shelf-d", "shelf-e", "shelf-f"
            }, Call<string>("ChooseRecordStoreMarketingSongId"));
    }

    [Test]
    public void MarketingPosterChoosesOnlyFromShelvedAlbums()
    {
        var first = Album(20, 0, 0, 0, 0);
        Field(first, "id").SetValue(first, "poster-a");
        var second = Album(20, 0, 0, 0, 0);
        Field(second, "id").SetValue(second, "poster-b");
        SetLedger(first, null, second);

        var chosen = Call<object>(
            "ChooseRecordStoreMarketingPosterAlbum");

        CollectionAssert.Contains(new[] { first, second }, chosen);
    }

    [Test]
    public void PurchasingPosterImmediatelyStoresTheRandomAlbum()
    {
        var first = Album(20, 0, 0, 0, 0);
        Field(first, "id").SetValue(first, "poster-a");
        var second = Album(20, 0, 0, 0, 0);
        Field(second, "id").SetValue(second, "poster-b");
        SetLedger(first, second);
        Set("cash", 500);

        Call("PurchaseRecordStorePosterCampaign");

        var campaign = Call<object>("RecordStoreActiveMarketingCampaign",
            CampaignType("RecordStoreMarketingPosterCampaign"), 0f);
        Assert.NotNull(campaign);
        CollectionAssert.Contains(new[] { "poster-a", "poster-b" },
            Field(campaign, "albumId").GetValue(campaign));
        Assert.AreEqual(0, Get<int>("cash"));
    }

    [Test]
    public void MarketingPostersHaveIndependentEditablePlacements()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));
        var firstPoster = CampaignType("RecordStorePosterPlacementIndex");
        var secondPoster = firstPoster + 1;

        Call("ApplyRecordStorePlacement", firstPoster,
            new Vector2(118f, 326f), 1.25f);
        Call("ApplyRecordStorePlacement", secondPoster,
            new Vector2(406f, 294f), .75f);

        var firstRect = Call<Rect>("RecordStorePlacementRect", firstPoster);
        var secondRect = Call<Rect>("RecordStorePlacementRect", secondPoster);
        Assert.AreEqual(new Vector2(118f, 326f), firstRect.position);
        Assert.AreEqual(225f, firstRect.width, .0001f);
        Assert.AreEqual(300f, firstRect.height, .0001f);
        Assert.AreEqual(new Vector2(406f, 294f), secondRect.position);
        Assert.AreEqual(135f, secondRect.width, .0001f);
        Assert.AreEqual(180f, secondRect.height, .0001f);
        Assert.IsTrue(Call<bool>("RecordStorePlacementSupportsScale",
            firstPoster));
        Assert.IsTrue(Call<bool>("RecordStorePlacementSupportsScale",
            secondPoster));
    }

    [Test]
    public void MarketingPosterDefaultsToTwoThirdsOfItsOriginalSize()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));
        var firstPoster = CampaignType("RecordStorePosterPlacementIndex");
        Assert.AreEqual(3,
            CampaignType("RecordStorePosterPlacementCount"));

        for (var style = 0; style < 3; style++)
        {
            var rect = Call<Rect>("RecordStorePlacementRect",
                firstPoster + style);
            Assert.AreEqual(120f, rect.width, .0001f);
            Assert.AreEqual(160f, rect.height, .0001f);
            Assert.AreEqual(580f, rect.yMax, .0001f);
        }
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
    public void VideoShowcaseStaggersCustomersAndCapsTheShopAtThree()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));

        Call("ResetRecordStoreCustomers");

        Assert.AreEqual(0, Get<IList>("recordStoreCustomers").Count);
        Assert.IsTrue(Call<bool>("TrySpawnRecordStoreCustomer", 1f));
        Assert.AreEqual(1, Get<IList>("recordStoreCustomers").Count);
        Assert.AreEqual(3, Call<int>("RecordStoreCustomerCapacity"));
    }

    [Test]
    public void VideoShowcaseAllowsOnlyOneCustomerToEnterAtATime()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));

        Assert.IsFalse(Call<bool>("RecordStoreCustomerIsEntering"));
        Assert.IsTrue(Call<bool>("TrySpawnRecordStoreCustomer", 1f));
        Assert.IsTrue(Call<bool>("RecordStoreCustomerIsEntering"));
    }

    [Test]
    public void ShowcaseCustomerSaleDoesNotMutateAlbumLedger()
    {
        var album = Album(20, 0, 0, 0, 0);
        SetLedger(album);
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "albumIndex").SetValue(customer, 0);
        Field(customer, "willBuy").SetValue(customer, true);
        Field(customer, "showcaseOnly").SetValue(customer, true);
        Field(customer, "position").SetValue(customer,
            new Vector2(841f, 508f));

        Call("CommitRecordStoreCustomerSale", customer, 1f);

        Assert.AreEqual(0, Field(album, "sold").GetValue(album));
        Assert.AreEqual(0, Field(album, "weeklyIncome").GetValue(album));
        Assert.AreEqual(1, Get<IList>("recordStoreSalePopups").Count);
    }

    [Test]
    public void CustomerWaypointsCanBePositionedIndependently()
    {
        var placementType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStorePlacementSaveData", BindingFlags.NonPublic);
        Set("recordStorePlacement", Activator.CreateInstance(placementType));
        var waypointStart = (int)typeof(ShowMeTheRapDemo).GetField(
            "RecordStoreCustomerWaypointPlacementStart", Private)
            .GetRawConstantValue();

        Assert.AreEqual(new Vector2(270f, 520f),
            Call<Vector2>("RecordStoreCustomerWaypoint", 1));

        Call("ApplyRecordStorePlacement", waypointStart + 1,
            new Vector2(332f, 544f), 1f);

        Assert.AreEqual(new Vector2(332f, 544f),
            Call<Vector2>("RecordStoreCustomerWaypoint", 1));
        Assert.AreNotEqual(new Vector2(332f, 544f),
            Call<Vector2>("RecordStoreCustomerWaypoint", 2));
    }

    [Test]
    public void CarryingCustomerUsesStablePoseWhileMoving()
    {
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var stateType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomerState", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "WalkingToCounter"));
        Field(customer, "animationClock").SetValue(customer, 0f);
        var first = Call<int>("RecordStoreCustomerFrame", customer);
        Field(customer, "animationClock").SetValue(customer, 9f);

        Assert.AreEqual(10, first);
        Assert.AreEqual(first,
            Call<int>("RecordStoreCustomerFrame", customer));
    }

    [Test]
    public void CarryingCustomerHasVisibleWalkingCadence()
    {
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var stateType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomerState", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "WalkingToCounter"));
        Field(customer, "animationClock").SetValue(customer, 0f);
        var planted = Call<Vector2>(
            "RecordStoreCustomerCarryWalkOffset", customer);
        Field(customer, "animationClock").SetValue(customer, .13f);
        var stepping = Call<Vector2>(
            "RecordStoreCustomerCarryWalkOffset", customer);

        Assert.AreEqual(Vector2.zero, planted);
        Assert.Less(stepping.y, planted.y);
        Assert.AreNotEqual(planted, stepping);
    }

    [Test]
    public void PurchasedCustomerLeavesWithLeftFacingSideCarryPose()
    {
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var stateType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomerState", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "willBuy").SetValue(customer, true);
        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "WalkingToExit"));

        Assert.AreEqual(8,
            Call<int>("RecordStoreCustomerFrame", customer));
        Assert.IsTrue(
            Call<bool>("RecordStoreCustomerFacesLeft", customer));

        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "WalkingToCounter"));
        Assert.IsFalse(
            Call<bool>("RecordStoreCustomerFacesLeft", customer));
    }

    [Test]
    public void CustomerAtlasBottomPaddingIsRemovedPerVariantAndFrame()
    {
        Assert.AreEqual(0f,
            Call<float>("RecordStoreCustomerBottomPadding", 0, 0));
        Assert.AreEqual(25f,
            Call<float>("RecordStoreCustomerBottomPadding", 1, 4));
        Assert.AreEqual(52f,
            Call<float>("RecordStoreCustomerBottomPadding", 2, 0));
        Assert.AreEqual(56f,
            Call<float>("RecordStoreCustomerBottomPadding", 2, 5));
    }

    [Test]
    public void SecondCustomerRowTrimsLeakedPixelsAboveTheHead()
    {
        Assert.AreEqual(0f,
            Call<float>("RecordStoreCustomerTopTrim", 0, 0));
        Assert.AreEqual(8f,
            Call<float>("RecordStoreCustomerTopTrim", 1, 0));
        Assert.AreEqual(8f,
            Call<float>("RecordStoreCustomerTopTrim", 1, 11));
        Assert.AreEqual(0f,
            Call<float>("RecordStoreCustomerTopTrim", 2, 0));
    }

    [Test]
    public void OwnerCheckoutAnimationFollowsPayingCustomer()
    {
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var stateType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomerState", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "Paying"));
        Field(customer, "animationClock").SetValue(customer, .42f);
        Get<IList>("recordStoreCustomers").Add(customer);

        Assert.AreEqual(.42f,
            Call<float>("RecordStoreOwnerCheckoutAnimationClock"), .0001f);

        Field(customer, "state").SetValue(customer,
            Enum.Parse(stateType, "Leaving"));
        Assert.AreEqual(-1f,
            Call<float>("RecordStoreOwnerCheckoutAnimationClock"));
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
        Field(customer, "willBuy").SetValue(customer, true);
        Field(customer, "position").SetValue(customer,
            new Vector2(860f, 626f));

        Call("CommitRecordStoreCustomerSale", customer, 1f);

        Assert.AreEqual(3, Field(album, "sold").GetValue(album));
        Assert.AreEqual(120, Field(album, "weeklyIncome").GetValue(album));
        Assert.AreEqual(3,
            Field(album, "customerSalesVisualized").GetValue(album));
        Assert.AreEqual(75, Get<int>("cash"));
    }

    [Test]
    public void LiveCustomerSaleAddsPendingIncomeWithoutPayingWallet()
    {
        var album = Album(20, 0, 0, 0, 0);
        SetLedger(album);
        Set("cash", 75);
        var customerType = typeof(ShowMeTheRapDemo).GetNestedType(
            "RecordStoreCustomer", BindingFlags.NonPublic);
        var customer = Activator.CreateInstance(customerType);
        Field(customer, "albumIndex").SetValue(customer, 0);
        Field(customer, "willBuy").SetValue(customer, true);
        Field(customer, "position").SetValue(customer,
            new Vector2(841f, 508f));

        Call("CommitRecordStoreCustomerSale", customer, 1f);

        Assert.AreEqual(1, Field(album, "sold").GetValue(album));
        Assert.AreEqual(1, Field(album, "weeklySold").GetValue(album));
        Assert.AreEqual(40, Field(album, "weeklyIncome").GetValue(album));
        Assert.AreEqual(40,
            Field(album, "cumulativeIncome").GetValue(album));
        Assert.AreEqual(1,
            Field(album, "customerSalesVisualized").GetValue(album));
        Assert.AreEqual(75, Get<int>("cash"));
    }

    [Test]
    public void StockedAlbumCanAttractBrowserWithoutPendingSale()
    {
        var album = Album(20, 0, 0, 0, 0);
        SetLedger(album);

        var chosen = Call<int>("ChooseRecordStoreCustomerAlbum");

        Assert.AreEqual(0, chosen);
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

    private static int CampaignType(string name) =>
        (int)typeof(ShowMeTheRapDemo).GetField(name, Private)
            .GetRawConstantValue();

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
