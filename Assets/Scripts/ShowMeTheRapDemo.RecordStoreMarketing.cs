using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int RecordStoreMarketingPosterCampaign = 0;
    private const int RecordStoreMarketingMusicCampaign = 1;
    private const int RecordStorePosterCampaignCost = 500;
    private const int RecordStoreMusicCampaignCost = 300;
    private const int RecordStoreFeaturedShelfCost = 1000;
    private const int RecordStoreFeaturedShelfCapacity = 5;
    private const float RecordStorePosterSalesBonus = .15f;
    private const float RecordStoreMusicSalesBonus = .10f;
    private const float RecordStoreFeaturedShelfSalesMultiplier = 1.8f;
    private const float RecordStoreMarketingDurationDays = 7f;
    private const int RecordStorePosterPlacementIndex =
        RecordStoreCustomerWaypointPlacementStart +
        RecordStoreCustomerWaypointCount;
    private const int RecordStorePosterPlacementCount = 3;
    private const float RecordStorePosterStandWidth = 180f;
    private const float RecordStorePosterStandHeight = 240f;
    private const string RecordStoreFeaturedShelfResource =
        "UI/RecordStoreFeaturedShelf";
    private const string RecordStoreMarketingPosterSceneResource =
        "UI/RecordStoreMarketing/CampaignPosterScene";
    private const string RecordStoreMarketingMusicSceneResource =
        "UI/RecordStoreMarketing/CampaignMusicScene";
    private const string RecordStoreMarketingSigningSceneResource =
        "UI/RecordStoreMarketing/CampaignSigningScene";

    private static readonly string[] RecordStorePosterStandResources =
    {
        "UI/RecordStoreMarketing/PosterStandIndustrial",
        "UI/RecordStoreMarketing/PosterStandAFrame",
        "UI/RecordStoreMarketing/PosterStandTall"
    };

    private Texture2D[] recordStorePosterStandTextures;
    private Texture2D recordStoreFeaturedShelfTexture;
    private Texture2D recordStoreMarketingPosterSceneTexture;
    private Texture2D recordStoreMarketingMusicSceneTexture;
    private Texture2D recordStoreMarketingSigningSceneTexture;
    private Texture2D recordStoreMarketingStickerTexture;
    private Texture2D recordStoreMarketingCrownTexture;

    private void DrawRecordStoreMarketingPanel()
    {
        var enabledBeforeConfirmation = GUI.enabled;
        if (recordStoreSigningConfirmationOpen)
            GUI.enabled = false;

        EnsureRecordStoreMarketingSceneTextures();

        // Full-screen campaign wall, rebuilt to the supplied composition.
        // The store remains visible at the edges,
        // but a strong plum grade gives the page the same poster-board
        // silhouette as the reference instead of looking like a modal.
        GUI.color = new Color(.012f, .004f, .024f, .73f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f);
        DrawOutline(new Rect(1f, 16f, 1178f, 728f), 1f);
        GUI.color = Color.white;

        var header = new Rect(42f, 16f, 1096f, 102f);
        GUI.color = new Color(.010f, .006f, .020f, .73f);
        GUI.DrawTexture(header, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .70f);
        GUI.DrawTexture(new Rect(header.x, header.yMax - 1f,
            header.width, 1f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 34,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        var marketingTitle = SettingsText("营销活动", "MARKETING CAMPAIGNS");
        var titleRect = new Rect(74f, 24f,
            UsesEnglishContent() ? 500f : 190f, 44f);
        GUI.Label(titleRect, marketingTitle,
            FitSingleLineStyle(title, marketingTitle, titleRect.width));

        DrawRecordStoreMarketingCrownSticker(new Rect(
            UsesEnglishContent() ? 590f : 266f, 20f, 58f, 48f));

        var overline = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 8,
            fontStyle = FontStyle.Bold
        };
        overline.normal.textColor = new Color(.70f, .51f, .78f);
        GUI.Label(new Rect(76f, 60f, 210f, 14f),
            "PROMOTION", overline);

        var intro = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            wordWrap = true
        };
        intro.normal.textColor = beatLavender;
        GUI.Label(new Rect(74f, 75f, 630f, 38f), SettingsText(
                recordStoreMarketingTab == 0
                    ? "海报和店内音乐持续 7 个游戏日；签售可以随时举办。"
                    : "购买永久主推位，把最多 5 张专辑摆上专属货架。",
                recordStoreMarketingTab == 0
                    ? "POSTERS + MUSIC: 7 DAYS · SIGNINGS: ANY TIME"
                    : "BUY A PERMANENT FEATURED DISPLAY FOR UP TO 5 ALBUMS."),
            intro);

        DrawRecordStoreMarketingTabs(header);

        if (recordStoreMarketingTab == 1)
        {
            DrawRecordStoreFeaturedShelfPanel(new Rect(74f, 142f,
                1032f, 548f));
            DrawRecordStoreMarketingBackButton();
            GUI.enabled = enabledBeforeConfirmation;
            if (recordStoreSigningConfirmationOpen)
                DrawRecordStoreSigningConfirmation();
            return;
        }

        var posterCard = new Rect(74f, 142f, 330f, 548f);
        var musicCard = new Rect(421f, 142f, 330f, 548f);
        var signingCard = new Rect(768f, 142f, 330f, 548f);
        DrawRecordStorePosterCampaignCard(posterCard);
        DrawRecordStoreMusicCampaignCard(musicCard);
        DrawRecordStoreSigningEventMarketingCard(signingCard);
        DrawRecordStoreMarketingBackButton();
        GUI.enabled = enabledBeforeConfirmation;
        if (recordStoreSigningConfirmationOpen)
            DrawRecordStoreSigningConfirmation();
    }

    private void DrawRecordStoreSigningEventMarketingCard(Rect card)
    {
        DrawRecordStoreMarketingCardBackground(card,
            new Color(.66f, .15f, .22f));
        DrawRecordStoreMarketingCardTag(card, "SIGNING",
            new Color(.72f, .18f, .43f));
        var inventory = RecordStoreSigningEventInventory();
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("店内签售", "IN-STORE SIGNING"),
            SettingsText("随时举办 · ¥1000", "ANY TIME · $1000"));

        DrawRecordStoreMarketingScene(new Rect(card.x + 14f,
            card.y + 94f, card.width - 28f, 158f),
            recordStoreMarketingSigningSceneTexture,
            new Color(.58f, .12f, .29f));

        var detail = RecordStoreMarketingBodyStyle();
        detail.fontSize = 14;
        DrawRecordStoreMarketingBody(new Rect(card.x + 22f, card.y + 270f,
            card.width - 44f, 60f),
            SettingsText(
                "举办一场店内签售，看看今天能来多少人。\n有机会吸引大量新粉丝。",
                "HOST AN IN-STORE SIGNING AND SEE HOW MANY PEOPLE SHOW UP. ATTRACT NEW FANS."),
            detail);

        var perks = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        perks.normal.textColor = beatRose;
        GUI.Label(new Rect(card.x + 22f, card.y + 338f,
            card.width - 44f, 38f), SettingsText(
                "♟  随机到访人数      ★  提升粉丝与口碑",
                "CROWD SIZE VARIES    ★  GAIN FANS + BUZZ"), perks);

        var state = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        state.normal.textColor = inventory > 0 &&
                                 cash >= RecordStoreSigningEventCost
            ? acid : beatLavender;
        GUI.Label(new Rect(card.x + 22f, card.y + 382f,
            card.width - 44f, 28f), inventory <= 0
                ? SettingsText("货架都空了，先补点货。",
                    "SHELVES ARE EMPTY. STOCK UP FIRST.")
                : cash < RecordStoreSigningEventCost
                    ? SettingsText("你现在办不起。",
                        "YOU CAN'T AFFORD THIS RIGHT NOW.")
                    : SettingsText($"现有库存：{inventory} 张",
                        $"STOCK: {inventory}"), state);

        var quote = new Rect(card.x + 22f, card.y + 414f,
            card.width - 44f, 54f);
        GUI.color = new Color(.18f, .09f, .22f, .96f);
        GUI.DrawTexture(quote, whiteTexture);
        var quoteStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        quoteStyle.normal.textColor = new Color(1f, .45f, .70f);
        GUI.color = Color.white;
        GUI.Label(new Rect(quote.x + 10f, quote.y + 5f,
            quote.width - 20f, quote.height - 10f),
            SettingsText("“音乐不是产品，是见面的理由。”  — 店长",
                "\"MUSIC ISN'T PRODUCT. IT'S A REASON TO MEET.\" — OWNER"),
            quoteStyle);

        var action = new Rect(card.x + 22f, card.yMax - 72f,
            card.width - 44f, 54f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && inventory > 0 &&
                      cash >= RecordStoreSigningEventCost;
        if (DrawRecordStoreMarketingActionButton(action,
                SettingsText("举办签售\n¥1000", "HOST SIGNING\n¥1000"),
                beatRose))
            OpenRecordStoreSigningConfirmation();
        GUI.enabled = enabled;
    }

    private void DrawRecordStoreSignedAlbumPreview(Rect rect)
    {
        var album = RecordStoreSigningAlbumForRound(0) ??
                    LatestRecordStoreAlbum();
        DrawRecordStoreSigningAlbumCover(rect, album);
    }

    private void DrawRecordStoreMarketingTabs(Rect panel)
    {
        var campaign = new Rect(748f, 40f, 190f, 52f);
        var featured = new Rect(938f, 40f, 190f, 52f);
        DrawRecordStoreMarketingTab(campaign,
            SettingsText("限时活动\nLIMITED", "CAMPAIGNS\nLIMITED"), 0);
        DrawRecordStoreMarketingTab(featured,
            SettingsText("主推货架\nFEATURED", "FEATURED SHELF\nPERMANENT"), 1);
    }

    private void DrawRecordStoreMarketingTab(Rect rect, string label,
        int tab)
    {
        var selected = recordStoreMarketingTab == tab;
        GUI.color = selected ? beatRose : new Color(.10f, .07f, .14f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected ? beatRose : new Color(.35f, .25f, .42f);
        DrawOutline(rect, selected ? 2f : 1f);
        GUI.color = Color.white;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        style.normal.textColor = selected
            ? new Color(.05f, .01f, .05f) : beatLavender;
        if (!selected) UseHandCursor(rect);
        if (UiButton(rect, label, style))
        {
            recordStoreMarketingTab = tab;
            recordStoreFeaturedShelfScroll = Vector2.zero;
        }
    }

    private void DrawRecordStorePosterCampaignCard(Rect card)
    {
        DrawRecordStoreMarketingCardBackground(card, new Color(.46f,
            .18f, .48f));
        DrawRecordStoreMarketingCardTag(card, "POSTER",
            new Color(.69f, .52f, .72f));
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("张贴海报", "PUT UP A POSTER"),
            SettingsText("¥ 500  ·  销量 +15%",
                "¥ 500  ·  SALES +15%"));

        var active = RecordStoreActiveMarketingCampaign(
            RecordStoreMarketingPosterCampaign,
            economyGameClock.CurrentGameDay);
        var album = active == null
            ? LatestRecordStoreAlbum()
            : FindRecordStoreAlbum(active.albumId);
        DrawRecordStoreMarketingScene(new Rect(card.x + 14f,
            card.y + 94f, card.width - 28f, 158f),
            recordStoreMarketingPosterSceneTexture,
            new Color(.52f, .15f, .46f));

        var body = RecordStoreMarketingBodyStyle();
        DrawRecordStoreMarketingBody(new Rect(card.x + 22f,
            card.y + 270f, card.width - 44f, 78f), SettingsText(
                "购买后随机抽取一张已上架专辑封面，生成三款海报并张贴在店内各处，吸引更多顾客进店。",
                "USE A RANDOM SHELVED ALBUM COVER TO CREATE THREE POSTERS AROUND THE STORE AND DRAW MORE CUSTOMERS."), body);
        var stats = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        stats.normal.textColor = new Color(.84f, .72f, .88f);
        GUI.Label(new Rect(card.x + 22f, card.y + 360f,
            card.width - 44f, 54f), SettingsText(
                "▣  持续：7 天\n▥  加成：销量 +15%",
                "DURATION: 7 DAYS\nBONUS: SALES +15%"), stats);

        var campaignReady = album != null &&
                            cash >= RecordStorePosterCampaignCost;
        if (active != null || campaignReady)
            DrawRecordStoreCampaignState(new Rect(card.x + 22f,
                card.y + 425f, card.width - 44f, 34f), active);

        var buy = new Rect(card.x + 22f, card.yMax - 72f,
            card.width - 44f, 54f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && active == null && campaignReady;
        if (DrawRecordStoreMarketingActionButton(buy, active != null
                ? SettingsText("海报活动进行中",
                    "POSTER CAMPAIGN ACTIVE")
                : SettingsText("支付 ¥500\n随机生成海报",
                    "PAY ¥500\nGENERATE POSTERS"), beatRose))
            PurchaseRecordStorePosterCampaign();
        GUI.enabled = enabled;
        DrawRecordStoreMarketingRequirement(card, album != null,
            cash >= RecordStorePosterCampaignCost, active != null);
    }

    private void DrawRecordStoreMusicCampaignCard(Rect card)
    {
        DrawRecordStoreMarketingCardBackground(card, new Color(.13f,
            .29f, .48f));
        DrawRecordStoreMarketingCardTag(card, "IN-STORE",
            new Color(.27f, .55f, .76f));
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("店内播放音乐", "PLAY MUSIC IN STORE"),
            SettingsText("¥ 300  ·  销量 +10%",
                "¥ 300  ·  SALES +10%"));

        var active = RecordStoreActiveMarketingCampaign(
            RecordStoreMarketingMusicCampaign,
            economyGameClock.CurrentGameDay);
        DrawRecordStoreMarketingScene(new Rect(card.x + 14f,
            card.y + 94f, card.width - 28f, 158f),
            recordStoreMarketingMusicSceneTexture,
            new Color(.12f, .39f, .58f));

        var body = RecordStoreMarketingBodyStyle();
        DrawRecordStoreMarketingBody(new Rect(card.x + 22f,
            card.y + 270f, card.width - 44f, 78f), SettingsText(
                "从已上架专辑中随机选择一首歌，在唱片店内循环播放，让更多路过的人被你的声音吸引。",
                "PICK A RANDOM TRACK FROM A SHELVED ALBUM AND LOOP IT IN THE STORE TO PULL PEOPLE IN."), body);

        var stats = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        stats.normal.textColor = beatIce;
        GUI.Label(new Rect(card.x + 22f, card.y + 360f,
            card.width - 44f, 54f), SettingsText(
                "▣  持续：7 天\n▥  加成：销量 +10%",
                "DURATION: 7 DAYS\nBONUS: SALES +10%"), stats);

        var nowPlaying = active == null
            ? SettingsText("购买后随机选曲",
                "TRACK PICKED AFTER PURCHASE")
            : SettingsText("正在播放：",
                "NOW PLAYING: ") +
              RecordStoreMarketingSongName(active.songId);
        var trackStyle = new GUIStyle(body)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        trackStyle.normal.textColor = beatIce;
        var trackRect = new Rect(card.x + 22f, card.y + 414f,
            card.width - 44f, 28f);
        GUI.Label(trackRect, nowPlaying,
            FitSingleLineStyle(trackStyle, nowPlaying, trackRect.width));

        var hasSongs = RecordStoreMarketingSongIds().Count > 0;
        var campaignReady = hasSongs &&
                            cash >= RecordStoreMusicCampaignCost;
        // "购买后随机选曲" already communicates the inactive state. Only
        // reserve this bottom row for a live campaign; otherwise the extra
        // "当前：未开启" line crowds the action button at smaller scales.
        if (active != null)
            DrawRecordStoreCampaignState(new Rect(card.x + 22f,
                card.y + 446f, card.width - 44f, 24f), active);
        var buy = new Rect(card.x + 22f, card.yMax - 62f,
            card.width - 44f, 48f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && active == null && campaignReady;
        if (DrawRecordStoreMarketingActionButton(buy, active != null
                ? SettingsText("店内音乐进行中",
                    "IN-STORE MUSIC ACTIVE")
                : SettingsText("支付 ¥300\n播放音乐",
                    "PAY ¥300\nPLAY MUSIC"), beatIce))
            PurchaseRecordStoreMusicCampaign();
        GUI.enabled = enabled;
        DrawRecordStoreMarketingRequirement(card, hasSongs,
            cash >= RecordStoreMusicCampaignCost, active != null);
    }

    private void DrawRecordStoreFeaturedShelfPanel(Rect card)
    {
        EnsureRecordStoreFeaturedShelfData();
        DrawRecordStoreMarketingCardBackground(card, new Color(.58f,
            .24f, .12f));
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("主推货架", "FEATURED SHELF"),
            SettingsText("¥ 1000  ·  主推专辑销量 ×1.8",
                "¥ 1000  ·  FEATURED ALBUM SALES ×1.8"));

        if (!recordStoreAlbumLedger.featuredShelfPurchased)
        {
            var preview = new Rect(card.x + 38f, card.y + 120f,
                430f, 172f);
            DrawRecordStoreFeaturedShelfFixture(preview, false);
            var body = RecordStoreMarketingBodyStyle();
            body.fontSize = 17;
            DrawRecordStoreMarketingBody(new Rect(card.x + 510f,
                card.y + 104f, card.width - 550f, 188f), SettingsText(
                "一次性购买后，店内会永久出现一个 5 槽主推货架。你可以随时更换摆放的专辑，货架上的专辑销量按 1.8 倍结算。\n\n容量：5 张专辑\n效果：销量 ×1.8",
                "BUY ONCE TO ADD A PERMANENT 5-SLOT DISPLAY TO THE STORE. SWAP ALBUMS AT ANY TIME; FEATURED ALBUMS SETTLE AT 1.8× SALES.\n\nCAPACITY: 5 ALBUMS\nEFFECT: SALES ×1.8"), body);

            var buy = new Rect(card.x + 510f, card.yMax - 100f,
                card.width - 550f, 56f);
            var enabled = GUI.enabled;
            GUI.enabled = enabled &&
                          cash >= RecordStoreFeaturedShelfCost;
            if (DrawRecordStorePrimaryButton(buy,
                    SettingsText("支付 ¥1000 购买货架",
                        "PAY ¥1000 · BUY SHELF")))
                PurchaseRecordStoreFeaturedShelf();
            GUI.enabled = enabled;
            if (cash < RecordStoreFeaturedShelfCost)
            {
                var warningStyle = new GUIStyle(smallStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold
                };
                warningStyle.normal.textColor = new Color(1f, .48f, .42f);
                GUI.Label(new Rect(buy.x, buy.y - 28f, buy.width, 22f),
                    SettingsText("现金不足", "NOT ENOUGH CASH"),
                    warningStyle);
            }
            return;
        }

        var shelf = new Rect(card.center.x - 185f, card.y + 82f,
            370f, 148f);
        DrawRecordStoreFeaturedShelfFixture(shelf, true);

        var count = RecordStoreFeaturedAlbumCount();
        var countStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        countStyle.normal.textColor = count >= RecordStoreFeaturedShelfCapacity
            ? acid : beatLavender;
        GUI.Label(new Rect(card.x + 28f, card.y + 240f,
            card.width - 56f, 26f), SettingsText(
            $"选择要主推的专辑  ·  {count} / {RecordStoreFeaturedShelfCapacity}",
            $"CHOOSE FEATURED ALBUMS  ·  {count} / {RecordStoreFeaturedShelfCapacity}"),
            countStyle);

        DrawRecordStoreFeaturedAlbumPicker(new Rect(card.x + 24f,
            card.y + 274f, card.width - 48f, 158f));
    }

    private void DrawRecordStoreFeaturedAlbumPicker(Rect viewport)
    {
        var albums = recordStoreAlbumLedger?.albums;
        if (albums == null || albums.Count == 0)
        {
            var empty = new GUIStyle(bodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16
            };
            empty.normal.textColor = beatLavender;
            GUI.Label(viewport, SettingsText("先上架一张专辑，再回来选择。",
                "SHELF AN ALBUM FIRST, THEN COME BACK TO FEATURE IT."),
                empty);
            return;
        }

        const float gap = 12f;
        var cardWidth = (viewport.width - 28f - gap) * .5f;
        const float cardHeight = 68f;
        var rowCount = Mathf.CeilToInt(albums.Count / 2f);
        var content = new Rect(0f, 0f, viewport.width - 18f,
            Mathf.Max(viewport.height, rowCount * (cardHeight + gap)));
        recordStoreFeaturedShelfScroll = GUI.BeginScrollView(viewport,
            recordStoreFeaturedShelfScroll, content);
        for (var index = 0; index < albums.Count; index++)
        {
            var album = albums[index];
            if (album == null) continue;
            var column = index % 2;
            var row = index / 2;
            DrawRecordStoreFeaturedAlbumCard(new Rect(
                column * (cardWidth + gap), row * (cardHeight + gap),
                cardWidth, cardHeight), album);
        }
        GUI.EndScrollView();
    }

    private void DrawRecordStoreFeaturedAlbumCard(Rect rect,
        RecordStoreAlbumData album)
    {
        var selected = RecordStoreAlbumIsFeatured(album);
        var full = RecordStoreFeaturedAlbumCount() >=
                   RecordStoreFeaturedShelfCapacity;
        var enabled = GUI.enabled;
        GUI.enabled = enabled && (selected || !full);
        GUI.color = selected
            ? new Color(.20f, .065f, .08f, .98f)
            : new Color(.026f, .018f, .04f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected ? beatRose : new Color(.30f, .23f, .38f);
        DrawOutline(rect, selected ? 2f : 1f);
        GUI.color = Color.white;

        var cover = new Rect(rect.x + 8f, rect.y + 8f, 52f, 52f);
        if (!DrawRecordStoreAlbumCover(cover, album))
        {
            GUI.color = new Color(.09f, .05f, .12f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = Color.white;
        }
        var name = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        name.normal.textColor = Color.white;
        GUI.Label(new Rect(rect.x + 70f, rect.y + 9f,
            rect.width - 154f, 28f), album.title, name);
        var state = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        state.normal.textColor = selected ? acid : beatLavender;
        GUI.Label(new Rect(rect.x + 70f, rect.y + 39f,
            rect.width - 154f, 20f), selected
                ? SettingsText("主推中 · ×1.8", "FEATURED · ×1.8")
                : SettingsText("普通货架", "STANDARD SHELF"), state);

        var action = new Rect(rect.xMax - 76f, rect.y + 17f, 64f, 34f);
        var actionStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        actionStyle.normal.textColor = selected
            ? new Color(1f, .70f, .76f) : acid;
        if (GUI.enabled) UseHandCursor(action);
        if (UiButton(action, selected
                ? SettingsText("移除", "REMOVE")
                : SettingsText("放入", "ADD"), actionStyle))
            ToggleRecordStoreFeaturedAlbum(album);
        GUI.enabled = enabled;
        GUI.color = Color.white;
    }

    private void DrawRecordStoreMarketingCardBackground(Rect card,
        Color accentColor)
    {
        GUI.color = Color.Lerp(new Color(.014f, .008f, .024f, .96f),
            new Color(accentColor.r, accentColor.g, accentColor.b, .94f),
            .055f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .08f);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 94f),
            whiteTexture);
        GUI.color = accentColor;
        DrawOutline(card, 2f);
        GUI.DrawTexture(new Rect(card.x, card.y, 5f, card.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void EnsureRecordStoreMarketingSceneTextures()
    {
        if (recordStoreMarketingPosterSceneTexture == null)
            recordStoreMarketingPosterSceneTexture = Resources.Load<Texture2D>(
                RecordStoreMarketingPosterSceneResource);
        if (recordStoreMarketingMusicSceneTexture == null)
            recordStoreMarketingMusicSceneTexture = Resources.Load<Texture2D>(
                RecordStoreMarketingMusicSceneResource);
        if (recordStoreMarketingSigningSceneTexture == null)
            recordStoreMarketingSigningSceneTexture = Resources.Load<Texture2D>(
                RecordStoreMarketingSigningSceneResource);

        if (recordStoreMarketingPosterSceneTexture != null)
            recordStoreMarketingPosterSceneTexture.filterMode =
                FilterMode.Bilinear;
        if (recordStoreMarketingMusicSceneTexture != null)
            recordStoreMarketingMusicSceneTexture.filterMode =
                FilterMode.Bilinear;
        if (recordStoreMarketingSigningSceneTexture != null)
            recordStoreMarketingSigningSceneTexture.filterMode =
                FilterMode.Bilinear;
    }

    private void DrawRecordStoreMarketingCardTag(Rect card, string label,
        Color color)
    {
        if (recordStoreMarketingStickerTexture == null)
            recordStoreMarketingStickerTexture =
                BuildRecordStoreMarketingStickerTexture();

        var width = Mathf.Max(104f, label.Length * 9f + 34f);
        var tag = new Rect(card.x + 12f, card.y - 13f, width, 34f);
        var angle = label == "POSTER" ? -2.2f :
            label == "IN-STORE" ? 1.4f : -1.1f;
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, tag.center);

        GUI.color = new Color(.005f, .002f, .012f, .68f);
        GUI.DrawTexture(new Rect(tag.x + 4f, tag.y + 5f,
            tag.width, tag.height), recordStoreMarketingStickerTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = color;
        GUI.DrawTexture(tag, recordStoreMarketingStickerTexture,
            ScaleMode.StretchToFill, true);

        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(8, 8, 0, 1)
        };
        style.normal.textColor = new Color(.055f, .015f, .065f);
        GUI.color = Color.white;
        GUI.Label(tag, label, style);
        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }

    private static Texture2D BuildRecordStoreMarketingStickerTexture()
    {
        const int width = 160;
        const int height = 40;
        var texture = new Texture2D(width, height,
            TextureFormat.RGBA32, false)
        {
            name = "MarketingTornPaperSticker",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var topTear = 1 + Mathf.Abs((x * 17 + x / 9 * 13) % 4);
            var bottomTear = 1 + Mathf.Abs((x * 11 + x / 7 * 19) % 4);
            var leftTear = 2 + Mathf.Abs((y * 7 + y / 5 * 11) % 6);
            var rightTear = 2 + Mathf.Abs((y * 13 + y / 4 * 7) % 6);
            if (y < topTear || y >= height - bottomTear ||
                x < leftTear || x >= width - rightTear)
            {
                pixels[y * width + x] = new Color32(0, 0, 0, 0);
                continue;
            }

            var hash = Mathf.Abs(x * 47 + y * 97 + x * y * 3);
            var grain = (byte)(220 + hash % 36);
            if (y == 7 || y == height - 8) grain = (byte)(grain * .84f);
            if (hash % 79 == 0) grain = (byte)(grain * .72f);
            var alpha = (byte)(hash % 113 == 0 ? 190 : 255);
            pixels[y * width + x] = new Color32(grain, grain, grain, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void DrawRecordStoreMarketingCrownSticker(Rect rect)
    {
        if (recordStoreMarketingStickerTexture == null)
            recordStoreMarketingStickerTexture =
                BuildRecordStoreMarketingStickerTexture();
        if (recordStoreMarketingCrownTexture == null)
            recordStoreMarketingCrownTexture =
                BuildRecordStoreMarketingCrownTexture();

        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(-3.4f, rect.center);
        GUI.color = new Color(.002f, .001f, .008f, .72f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), recordStoreMarketingStickerTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = new Color(.27f, .075f, .25f, .94f);
        GUI.DrawTexture(rect, recordStoreMarketingStickerTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 1f,
                rect.width - 8f, rect.height - 3f),
            recordStoreMarketingCrownTexture, ScaleMode.ScaleToFit, true);
        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }

    private static Texture2D BuildRecordStoreMarketingCrownTexture()
    {
        const int width = 64;
        const int height = 52;
        var texture = new Texture2D(width, height,
            TextureFormat.RGBA32, false)
        {
            name = "MarketingHandDrawnCrown",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];

        void Put(int x, int y, Color32 color, int thickness)
        {
            for (var oy = -thickness; oy <= thickness; oy++)
            for (var ox = -thickness; ox <= thickness; ox++)
            {
                var px = x + ox;
                var py = y + oy;
                if (px < 0 || px >= width || py < 0 || py >= height)
                    continue;
                // Tiny missing flecks keep the mark from reading as a clean
                // font glyph while preserving its silhouette.
                if (color.r > 200 &&
                    Mathf.Abs(px * 31 + py * 17) % 43 == 0) continue;
                pixels[py * width + px] = color;
            }
        }

        void Line(int x0, int y0, int x1, int y1, Color32 color,
            int thickness, int offsetX, int offsetY)
        {
            x0 += offsetX;
            x1 += offsetX;
            y0 += offsetY;
            y1 += offsetY;
            var dx = Mathf.Abs(x1 - x0);
            var sx = x0 < x1 ? 1 : -1;
            var dy = -Mathf.Abs(y1 - y0);
            var sy = y0 < y1 ? 1 : -1;
            var error = dx + dy;
            while (true)
            {
                Put(x0, y0, color, thickness);
                if (x0 == x1 && y0 == y1) break;
                var twice = error * 2;
                if (twice >= dy)
                {
                    error += dy;
                    x0 += sx;
                }
                if (twice <= dx)
                {
                    error += dx;
                    y0 += sy;
                }
            }
        }

        var shadow = new Color32(52, 5, 48, 210);
        var pink = new Color32(255, 51, 137, 255);
        var shine = new Color32(255, 154, 199, 220);
        var segments = new[,]
        {
            { 10, 14, 8, 38 }, { 8, 38, 22, 27 },
            { 22, 27, 31, 44 }, { 31, 44, 40, 27 },
            { 40, 27, 56, 39 }, { 56, 39, 52, 14 },
            { 52, 14, 10, 14 }, { 12, 8, 51, 8 },
            { 12, 8, 10, 14 }, { 51, 8, 52, 14 }
        };
        for (var index = 0; index < segments.GetLength(0); index++)
            Line(segments[index, 0], segments[index, 1],
                segments[index, 2], segments[index, 3], shadow,
                1, 2, -2);
        for (var index = 0; index < segments.GetLength(0); index++)
            Line(segments[index, 0], segments[index, 1],
                segments[index, 2], segments[index, 3], pink,
                1, 0, 0);
        Line(14, 11, 49, 11, shine, 0, 0, 0);
        Put(8, 40, pink, 2);
        Put(31, 47, pink, 2);
        Put(56, 41, pink, 2);
        Put(19, 18, shine, 0);
        Put(44, 18, shine, 0);

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void DrawRecordStoreMarketingScene(Rect rect, Texture2D texture,
        Color accentColor)
    {
        GUI.color = Color.white;
        if (texture != null)
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleAndCrop, true);
        else
        {
            GUI.color = new Color(.07f, .035f, .09f, 1f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = new Color(accentColor.r, accentColor.g,
            accentColor.b, .28f);
        DrawOutline(rect, 1f);
        GUI.color = Color.white;
    }

    private bool DrawRecordStoreMarketingActionButton(Rect rect,
        string label, Color accentColor)
    {
        var interactable = GUI.enabled;
        var hovered = interactable &&
                      rect.Contains(Event.current.mousePosition);
        GUI.color = interactable
            ? hovered ? Color.Lerp(accentColor, Color.white, .18f)
                : accentColor
            : new Color(.30f, .13f, .23f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, interactable ? .20f : .11f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f),
            whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            padding = new RectOffset(6, 6, 2, 2)
        };
        style.normal.textColor = interactable
            ? new Color(.04f, .012f, .04f)
            : new Color(.78f, .48f, .66f);

        // Unity dims button content a second time whenever GUI.enabled is
        // false. Keep the hit target disabled, then paint the label in a
        // separate enabled pass so disabled actions remain readable.
        var clicked = false;
        if (interactable)
        {
            UseHandCursor(rect);
            clicked = UiButton(rect, GUIContent.none, GUIStyle.none);
        }
        var previousEnabled = GUI.enabled;
        GUI.enabled = true;
        GUI.Label(rect, label, style);
        GUI.enabled = previousEnabled;
        return clicked;
    }

    private void DrawRecordStoreMarketingBackButton()
    {
        if (recordStoreSigningConfirmationOpen) return;
        var rect = new Rect(42f, 704f, 140f, 40f);
        GUI.color = new Color(.018f, .010f, .030f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.60f, .44f, .70f, .90f);
        DrawOutline(rect, 1f);
        GUI.color = Color.white;
        var style = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(5, 5, 4, 4)
        };
        style.normal.textColor = beatLavender;
        if (GUI.enabled) UseHandCursor(rect);
        if (UiButton(rect, SettingsText("←  返回", "←  BACK"), style))
            BackFromRecordStorePage();
    }

    private void DrawRecordStoreMarketingCardTitle(Rect card, string heading,
        string price)
    {
        var headingStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        headingStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(card.x + 28f, card.y + 28f,
            card.width - 44f, 34f), heading, headingStyle);
        var priceStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        priceStyle.normal.textColor = acid;
        GUI.Label(new Rect(card.x + 29f, card.y + 62f,
            card.width - 46f, 24f), price, priceStyle);
    }

    private GUIStyle RecordStoreMarketingBodyStyle()
    {
        var body = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 14,
            wordWrap = true
        };
        body.normal.textColor = Color.white;
        return body;
    }

    // English copy wraps to more lines than the Chinese it localizes, so
    // campaign card bodies shrink their font until the wrapped text fits the
    // fixed card layout instead of clipping the last lines.
    private void DrawRecordStoreMarketingBody(Rect rect, string text,
        GUIStyle style)
    {
        var fitted = new GUIStyle(style);
        var content = new GUIContent(text);
        while (fitted.fontSize > 9 &&
               fitted.CalcHeight(content, rect.width) > rect.height)
            fitted.fontSize--;
        GUI.Label(rect, content, fitted);
    }

    private void DrawRecordStoreCampaignState(Rect rect,
        RecordStoreMarketingCampaignData campaign)
    {
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        if (campaign == null)
        {
            style.normal.textColor = beatLavender;
            GUI.Label(rect, SettingsText("当前：未开启",
                "STATUS: INACTIVE"), style);
            return;
        }
        var remaining = Mathf.Max(0f, campaign.endsGameDay -
            economyGameClock.CurrentGameDay);
        style.normal.textColor = acid;
        GUI.Label(rect, SettingsText(
            $"进行中  ·  剩余 {remaining:0.0} 天",
            $"ACTIVE  ·  {remaining:0.0} DAYS LEFT"), style);
    }

    private void DrawRecordStoreMarketingRequirement(Rect card,
        bool hasAlbumOrSongs, bool canAfford, bool active)
    {
        if (active || hasAlbumOrSongs && canAfford) return;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = new Color(1f, .48f, .42f);
        var message = !hasAlbumOrSongs
            ? SettingsText("需要先上架一张专辑",
                "PUT AN ALBUM ON THE SHELF FIRST")
            : SettingsText("现金不足", "NOT ENOUGH CASH");
        GUI.Label(new Rect(card.x + 22f, card.yMax - 103f,
            card.width - 44f, 22f), message, style);
    }

    private void PurchaseRecordStorePosterCampaign()
    {
        var album = ChooseRecordStoreMarketingPosterAlbum();
        var day = economyGameClock.CurrentGameDay;
        if (album == null || cash < RecordStorePosterCampaignCost ||
            RecordStoreActiveMarketingCampaign(
                RecordStoreMarketingPosterCampaign, day) != null) return;
        EnsureRecordStoreMarketingCampaigns();
        cash -= RecordStorePosterCampaignCost;
        recordStoreAlbumLedger.marketingCampaigns.Add(
            new RecordStoreMarketingCampaignData
            {
                type = RecordStoreMarketingPosterCampaign,
                startedGameDay = day,
                endsGameDay = day + RecordStoreMarketingDurationDays,
                albumId = album.id
            });
        status = SettingsText("三款海报架已摆出 · 未来 7 天销量 +15%",
            "3 POSTER STANDS UP · SALES +15% FOR 7 DAYS");
        PlayReleaseSfx(releaseRevealClip, .94f, .48f);
        SaveCareerProgress();
    }

    private RecordStoreAlbumData ChooseRecordStoreMarketingPosterAlbum()
    {
        if (recordStoreAlbumLedger?.albums == null) return null;
        var albums = new List<RecordStoreAlbumData>();
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album != null) albums.Add(album);
        }
        return albums.Count == 0 ? null : albums[UnityEngine.Random.Range(
            0, albums.Count)];
    }

    private void PurchaseRecordStoreMusicCampaign()
    {
        var day = economyGameClock.CurrentGameDay;
        var songId = ChooseRecordStoreMarketingSongId();
        if (string.IsNullOrEmpty(songId) ||
            cash < RecordStoreMusicCampaignCost ||
            RecordStoreActiveMarketingCampaign(
                RecordStoreMarketingMusicCampaign, day) != null) return;
        EnsureRecordStoreMarketingCampaigns();
        cash -= RecordStoreMusicCampaignCost;
        recordStoreAlbumLedger.marketingCampaigns.Add(
            new RecordStoreMarketingCampaignData
            {
                type = RecordStoreMarketingMusicCampaign,
                startedGameDay = day,
                endsGameDay = day + RecordStoreMarketingDurationDays,
                songId = songId
            });
        status = SettingsText(
            $"店内开始播放《{RecordStoreMarketingSongName(songId)}》 · 销量 +10%",
            $"NOW PLAYING {RecordStoreMarketingSongName(songId)} · SALES +10%");
        PlayReleaseSfx(releaseRevealClip, 1.04f, .44f);
        if (recordStoreOpen) PlayRecordStoreBgm();
        SaveCareerProgress();
    }

    private void PurchaseRecordStoreFeaturedShelf()
    {
        EnsureRecordStoreFeaturedShelfData();
        if (recordStoreAlbumLedger.featuredShelfPurchased ||
            cash < RecordStoreFeaturedShelfCost) return;
        cash -= RecordStoreFeaturedShelfCost;
        recordStoreAlbumLedger.featuredShelfPurchased = true;
        status = SettingsText(
            "主推货架已摆进店内 · 可放入 5 张专辑",
            "FEATURED SHELF INSTALLED · CHOOSE UP TO 5 ALBUMS");
        PlayReleaseSfx(releaseRevealClip, .90f, .52f);
        SaveCareerProgress();
    }

    private void EnsureRecordStoreFeaturedShelfData()
    {
        if (recordStoreAlbumLedger == null)
            recordStoreAlbumLedger = new RecordStoreAlbumLedger();
        if (recordStoreAlbumLedger.featuredAlbumIds == null)
            recordStoreAlbumLedger.featuredAlbumIds = new List<string>();

        var cleaned = new List<string>();
        for (var index = 0;
             index < recordStoreAlbumLedger.featuredAlbumIds.Count; index++)
        {
            var id = recordStoreAlbumLedger.featuredAlbumIds[index];
            if (string.IsNullOrWhiteSpace(id) || cleaned.Contains(id) ||
                FindRecordStoreAlbum(id) == null) continue;
            cleaned.Add(id);
            if (cleaned.Count >= RecordStoreFeaturedShelfCapacity) break;
        }
        recordStoreAlbumLedger.featuredAlbumIds = cleaned;
    }

    private int RecordStoreFeaturedAlbumCount()
    {
        EnsureRecordStoreFeaturedShelfData();
        return recordStoreAlbumLedger.featuredAlbumIds.Count;
    }

    private bool RecordStoreAlbumIsFeatured(RecordStoreAlbumData album)
    {
        if (album == null) return false;
        EnsureRecordStoreFeaturedShelfData();
        if (!recordStoreAlbumLedger.featuredShelfPurchased) return false;
        return recordStoreAlbumLedger.featuredAlbumIds.Contains(album.id);
    }

    private void ToggleRecordStoreFeaturedAlbum(RecordStoreAlbumData album)
    {
        if (album == null) return;
        EnsureRecordStoreFeaturedShelfData();
        if (!recordStoreAlbumLedger.featuredShelfPurchased) return;
        var selected = recordStoreAlbumLedger.featuredAlbumIds.IndexOf(
            album.id);
        if (selected >= 0)
            recordStoreAlbumLedger.featuredAlbumIds.RemoveAt(selected);
        else
        {
            if (recordStoreAlbumLedger.featuredAlbumIds.Count >=
                RecordStoreFeaturedShelfCapacity) return;
            recordStoreAlbumLedger.featuredAlbumIds.Add(album.id);
        }
        PlayReleaseSfx(releaseTickClip, selected >= 0 ? .82f : 1.02f,
            .24f);
        SaveCareerProgress();
    }

    private void EnsureRecordStoreMarketingCampaigns()
    {
        if (recordStoreAlbumLedger == null)
            recordStoreAlbumLedger = new RecordStoreAlbumLedger();
        if (recordStoreAlbumLedger.marketingCampaigns == null)
            recordStoreAlbumLedger.marketingCampaigns =
                new List<RecordStoreMarketingCampaignData>();
    }

    private RecordStoreMarketingCampaignData
        RecordStoreActiveMarketingCampaign(int type, float gameDay)
    {
        if (recordStoreAlbumLedger?.marketingCampaigns == null) return null;
        RecordStoreMarketingCampaignData active = null;
        for (var index = 0;
             index < recordStoreAlbumLedger.marketingCampaigns.Count; index++)
        {
            var campaign = recordStoreAlbumLedger.marketingCampaigns[index];
            if (campaign == null || campaign.type != type ||
                gameDay + .0001f < campaign.startedGameDay ||
                gameDay >= campaign.endsGameDay - .0001f) continue;
            if (active == null ||
                campaign.startedGameDay > active.startedGameDay)
                active = campaign;
        }
        return active;
    }

    private float RecordStoreSalesForPeriod(float dailySales,
        float periodStart, float periodEnd)
    {
        var elapsed = Mathf.Max(0f, periodEnd - periodStart);
        var result = Mathf.Max(0f, dailySales) * elapsed;
        if (elapsed <= 0f || recordStoreAlbumLedger?.marketingCampaigns == null)
            return result;
        for (var index = 0;
             index < recordStoreAlbumLedger.marketingCampaigns.Count; index++)
        {
            var campaign = recordStoreAlbumLedger.marketingCampaigns[index];
            if (campaign == null) continue;
            var activeDays = RecordStoreMarketingOverlapDays(periodStart,
                periodEnd, campaign.startedGameDay, campaign.endsGameDay);
            if (activeDays <= 0f) continue;
            var bonus = campaign.type == RecordStoreMarketingPosterCampaign
                ? RecordStorePosterSalesBonus
                : campaign.type == RecordStoreMarketingMusicCampaign
                    ? RecordStoreMusicSalesBonus
                    : 0f;
            result += dailySales * activeDays * bonus;
        }
        return result;
    }

    private float RecordStoreAlbumSalesForPeriod(
        RecordStoreAlbumData album, float dailySales, float periodStart,
        float periodEnd)
    {
        var sales = RecordStoreSalesForPeriod(dailySales, periodStart,
            periodEnd);
        return RecordStoreAlbumIsFeatured(album)
            ? sales * RecordStoreFeaturedShelfSalesMultiplier
            : sales;
    }

    private static float RecordStoreMarketingOverlapDays(float periodStart,
        float periodEnd, float campaignStart, float campaignEnd)
    {
        return Mathf.Max(0f, Mathf.Min(periodEnd, campaignEnd) -
            Mathf.Max(periodStart, campaignStart));
    }

    private bool PruneSettledRecordStoreMarketingCampaigns(
        float settlementEnd)
    {
        if (recordStoreAlbumLedger?.marketingCampaigns == null) return false;
        return recordStoreAlbumLedger.marketingCampaigns.RemoveAll(
            campaign => campaign == null ||
                        campaign.endsGameDay <= settlementEnd + .0001f) > 0;
    }

    private List<string> RecordStoreMarketingSongIds()
    {
        var result = new List<string>();
        if (recordStoreAlbumLedger?.albums == null) return result;
        for (var albumIndex = 0;
             albumIndex < recordStoreAlbumLedger.albums.Count; albumIndex++)
        {
            var album = recordStoreAlbumLedger.albums[albumIndex];
            if (album?.songIds == null) continue;
            for (var songIndex = 0; songIndex < album.songIds.Length;
                 songIndex++)
            {
                var songId = album.songIds[songIndex];
                if (!string.IsNullOrWhiteSpace(songId) &&
                    !result.Contains(songId)) result.Add(songId);
            }
        }
        return result;
    }

    private string ChooseRecordStoreMarketingSongId()
    {
        var songs = RecordStoreMarketingSongIds();
        return songs.Count == 0 ? "" : songs[UnityEngine.Random.Range(
            0, songs.Count)];
    }

    private string RecordStoreMarketingSongName(string songId)
    {
        var song = FindMusicFile(songId);
        return song == null || string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未命名曲目", "UNTITLED TRACK")
            : song.displayName;
    }

    private AudioClip RecordStoreMarketingMusicClip()
    {
        var campaign = RecordStoreActiveMarketingCampaign(
            RecordStoreMarketingMusicCampaign,
            economyGameClock.CurrentGameDay);
        if (campaign == null) return null;
        var song = FindMusicFile(campaign.songId);
        EnsureMusicFileClip(song);
        return song?.clip;
    }

    private void UpdateRecordStoreMarketingAudio()
    {
        if (!recordStoreOpen || recordStoreBgmSource == null) return;
        // Hallucinations temporarily own the record-store mix. Updating the
        // regular/marketing track here every frame would immediately restore
        // its normal volume and mask the dedicated boss battle music.
        if (RecordStoreHallucinationActive()) return;
        var marketingClip = RecordStoreMarketingMusicClip();
        var desired = marketingClip != null
            ? marketingClip
            : Resources.Load<AudioClip>(RecordStoreBgmResource);
        if (recordStoreBgmSource.clip == desired)
        {
            recordStoreBgmSource.volume = marketingClip != null ? .26f : .18f;
            return;
        }
        recordStoreBgmSource.Stop();
        recordStoreBgmSource.clip = desired;
        recordStoreBgmSource.loop = true;
        recordStoreBgmSource.volume = marketingClip != null ? .26f : .18f;
        if (desired != null)
        {
            recordStoreBgmSource.time = 0f;
            recordStoreBgmSource.Play();
        }
    }

    private RecordStoreAlbumData FindRecordStoreAlbum(string albumId)
    {
        if (string.IsNullOrEmpty(albumId) ||
            recordStoreAlbumLedger?.albums == null) return null;
        return recordStoreAlbumLedger.albums.Find(album =>
            album != null && album.id == albumId);
    }

    private void DrawRecordStoreFeaturedShelf()
    {
        if (recordStoreAlbumLedger == null ||
            !recordStoreAlbumLedger.featuredShelfPurchased) return;
        EnsureRecordStoreFeaturedShelfData();
        var rect = RecordStoreFeaturedShelfFloorRect();
        DrawRecordStoreFeaturedShelfFixture(rect, true);
        var tooltip = SettingsText(
            "管理主推货架 · 专辑销量 ×1.8",
            "MANAGE FEATURED SHELF · ALBUM SALES ×1.8");
        if (recordStorePage != RecordStorePageFloor) return;
        UseHandCursor(rect);
        if (!UiButton(rect, new GUIContent("", tooltip), GUIStyle.none))
            return;
        recordStoreMarketingTab = 1;
        recordStoreFeaturedShelfScroll = Vector2.zero;
        recordStoreOwnerNotice = "";
        recordStorePage = RecordStorePageMarketing;
    }

    private static Rect RecordStoreFeaturedShelfFloorRect()
    {
        return new Rect(407f, 548f, 356f, 142f);
    }

    private void DrawRecordStoreFeaturedShelfFixture(Rect rect,
        bool showAlbums)
    {
        var texture = RecordStoreFeaturedShelfTexture();
        if (texture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
        }
        else
        {
            GUI.color = new Color(.035f, .018f, .045f, .98f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = new Color(.52f, .27f, .22f);
            DrawOutline(rect, 2f);
        }

        var header = new Rect(rect.x + rect.width * .09f,
            rect.y + rect.height * .075f, rect.width * .82f,
            rect.height * .205f);
        GUI.color = Color.white;
        var headerStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = Mathf.Clamp(Mathf.RoundToInt(rect.height / 12f),
                10, 17),
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(Mathf.RoundToInt(rect.width * .02f),
                5, 0, 0)
        };
        headerStyle.normal.textColor = new Color(.62f, .36f, .61f);
        GUI.Label(header, SettingsText("主推货架", "FEATURED PICKS"),
            headerStyle);
        var badgeStyle = new GUIStyle(headerStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = Mathf.Clamp(Mathf.RoundToInt(rect.height / 13f),
                10, 15),
            padding = new RectOffset(0,
                Mathf.RoundToInt(rect.width * .02f), 0, 0)
        };
        badgeStyle.normal.textColor = new Color(1f, .58f, .34f);
        GUI.Label(header, "×1.8", badgeStyle);

        for (var index = 0; index < RecordStoreFeaturedShelfCapacity;
             index++)
        {
            var slot = RecordStoreFeaturedShelfSlotRect(rect, index);
            var album = showAlbums &&
                        index < recordStoreAlbumLedger.featuredAlbumIds.Count
                ? FindRecordStoreAlbum(
                    recordStoreAlbumLedger.featuredAlbumIds[index])
                : null;
            GUI.color = Color.white;
            if (album != null)
            {
                DrawRecordStoreAlbumCover(slot, album);
                GUI.color = new Color(1f, .48f, .30f, .74f);
                DrawOutline(slot, 1f);
                if (RecordStoreFeaturedAlbumIsSoldOut(album))
                    DrawRecordStoreFeaturedSoldOutOverlay(slot);
            }
            else if (showAlbums &&
                     recordStorePage == RecordStorePageMarketing)
            {
                var emptyStyle = new GUIStyle(titleStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(slot.height * .5f),
                        18, 34),
                    fontStyle = FontStyle.Normal
                };
                emptyStyle.normal.textColor = new Color(.46f, .31f, .48f);
                GUI.Label(slot, "+", emptyStyle);
            }
        }
        GUI.color = Color.white;
    }

    private static bool RecordStoreFeaturedAlbumIsSoldOut(
        RecordStoreAlbumData album)
    {
        return album != null && RecordStoreAlbumStock(album) <= 0;
    }

    private void DrawRecordStoreFeaturedSoldOutOverlay(Rect cover)
    {
        var bandHeight = Mathf.Max(22f, cover.height * .58f);
        var band = new Rect(cover.x - 1f,
            cover.center.y - bandHeight * .5f,
            cover.width + 2f, bandHeight);
        GUI.color = new Color(.025f, .005f, .012f, .86f);
        GUI.DrawTexture(band, whiteTexture);

        var soldOutStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(
                Mathf.RoundToInt(cover.height * .23f), 8, 14),
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        soldOutStyle.normal.textColor = new Color(1f, .12f, .16f);
        GUI.color = Color.white;
        GUI.Label(band, "SOLD\nOUT", soldOutStyle);
    }

    private Texture2D RecordStoreFeaturedShelfTexture()
    {
        if (recordStoreFeaturedShelfTexture != null)
            return recordStoreFeaturedShelfTexture;
        recordStoreFeaturedShelfTexture = LoadBundledTexture(
            RecordStoreFeaturedShelfResource);
        if (recordStoreFeaturedShelfTexture != null)
        {
            recordStoreFeaturedShelfTexture.filterMode = FilterMode.Bilinear;
            recordStoreFeaturedShelfTexture.wrapMode = TextureWrapMode.Clamp;
        }
        return recordStoreFeaturedShelfTexture;
    }

    private static Rect RecordStoreFeaturedShelfSlotRect(Rect shelf,
        int index)
    {
        index = Mathf.Clamp(index, 0,
            RecordStoreFeaturedShelfCapacity - 1);
        var size = shelf.height * .27f;
        var centerX = shelf.x + shelf.width * (.16f + index * .17f);
        var centerY = shelf.y + shelf.height * .48f;
        return new Rect(centerX - size * .5f, centerY - size * .5f,
            size, size);
    }

    private void DrawRecordStoreMarketingPoster()
    {
        var active = RecordStoreActiveMarketingCampaign(
            RecordStoreMarketingPosterCampaign,
            economyGameClock.CurrentGameDay);
        if (active == null && !recordStorePlacementEditMode) return;
        var album = active == null
            ? LatestRecordStoreAlbum()
            : FindRecordStoreAlbum(active.albumId);
        for (var style = 0; style < RecordStorePosterPlacementCount; style++)
            DrawRecordStorePosterFixture(RecordStorePlacementRect(
                RecordStorePosterPlacementIndex + style), album, style,
                active == null ? .46f : 1f);
    }

    private void DrawRecordStorePosterFixture(Rect rect,
        RecordStoreAlbumData album, int style, float alpha)
    {
        style = Mathf.Clamp(style, 0,
            RecordStorePosterStandResources.Length - 1);
        var stand = RecordStorePosterStandTexture(style);
        if (stand != null)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, stand, ScaleMode.StretchToFill, true);
        }
        else
        {
            GUI.color = new Color(.08f, .04f, .12f, alpha);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = new Color(1f, .44f, .18f, alpha);
            DrawOutline(rect, 4f);
        }
        var cover = RecordStorePosterCoverRect(rect, style);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        if (album != null && !DrawRecordStoreAlbumCover(cover, album))
        {
            GUI.color = new Color(.13f, .06f, .18f, alpha);
            GUI.DrawTexture(cover, whiteTexture);
        }
        GUI.color = new Color(1f, .44f, .18f, .72f * alpha);
        DrawOutline(cover, Mathf.Max(1f, rect.width / 180f));
        GUI.color = Color.white;
    }

    private Texture2D RecordStorePosterStandTexture(int style)
    {
        if (recordStorePosterStandTextures == null ||
            recordStorePosterStandTextures.Length !=
            RecordStorePosterStandResources.Length)
            recordStorePosterStandTextures =
                new Texture2D[RecordStorePosterStandResources.Length];
        style = Mathf.Clamp(style, 0,
            RecordStorePosterStandResources.Length - 1);
        if (recordStorePosterStandTextures[style] == null)
        {
            recordStorePosterStandTextures[style] = LoadBundledTexture(
                RecordStorePosterStandResources[style]);
            if (recordStorePosterStandTextures[style] != null)
            {
                recordStorePosterStandTextures[style].filterMode =
                    FilterMode.Bilinear;
                recordStorePosterStandTextures[style].wrapMode =
                    TextureWrapMode.Clamp;
            }
        }
        return recordStorePosterStandTextures[style];
    }

    private static Rect RecordStorePosterCoverRect(Rect stand, int style)
    {
        float sizeRatio;
        float topRatio;
        if (style == 1)
        {
            sizeRatio = .59f;
            topRatio = .22f;
        }
        else if (style == 2)
        {
            sizeRatio = .46f;
            topRatio = .105f;
        }
        else
        {
            sizeRatio = .58f;
            topRatio = .15f;
        }
        var size = stand.width * sizeRatio;
        return new Rect(stand.center.x - size * .5f,
            stand.y + stand.height * topRatio, size, size);
    }

    private static bool EnsureRecordStorePosterPlacementData(
        RecordStorePlacementSaveData placement)
    {
        if (placement == null) return false;
        var defaults = new RecordStorePlacementSaveData();
        var changed = false;
        if (placement.posterScale <= 0f)
        {
            placement.posterX = defaults.posterX;
            placement.posterY = defaults.posterY;
            placement.posterScale = defaults.posterScale;
            changed = true;
        }
        if (placement.marketingPosterX == null ||
            placement.marketingPosterX.Length !=
            RecordStorePosterPlacementCount)
        {
            placement.marketingPosterX =
                (float[])defaults.marketingPosterX.Clone();
            changed = true;
        }
        if (placement.marketingPosterY == null ||
            placement.marketingPosterY.Length !=
            RecordStorePosterPlacementCount)
        {
            placement.marketingPosterY =
                (float[])defaults.marketingPosterY.Clone();
            changed = true;
        }
        if (placement.marketingPosterScale == null ||
            placement.marketingPosterScale.Length !=
            RecordStorePosterPlacementCount)
        {
            placement.marketingPosterScale =
                (float[])defaults.marketingPosterScale.Clone();
            changed = true;
        }
        for (var poster = 0; poster < RecordStorePosterPlacementCount;
             poster++)
        {
            if (placement.marketingPosterScale[poster] > 0f) continue;
            placement.marketingPosterScale[poster] =
                defaults.marketingPosterScale[poster];
            changed = true;
        }
        return changed;
    }

    private static bool RecordStorePlacementSupportsScale(int index)
    {
        return index < RecordStoreCustomerWaypointPlacementStart ||
               RecordStoreIsPosterPlacement(index);
    }

    private static bool RecordStoreIsPosterPlacement(int index)
    {
        return index >= RecordStorePosterPlacementIndex &&
               index < RecordStorePosterPlacementIndex +
                       RecordStorePosterPlacementCount;
    }
}
