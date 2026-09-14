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

    private static readonly string[] RecordStorePosterStandResources =
    {
        "UI/RecordStoreMarketing/PosterStandIndustrial",
        "UI/RecordStoreMarketing/PosterStandAFrame",
        "UI/RecordStoreMarketing/PosterStandTall"
    };

    private Texture2D[] recordStorePosterStandTextures;
    private Texture2D recordStoreFeaturedShelfTexture;

    private void DrawRecordStoreMarketingPanel()
    {
        var enabledBeforeConfirmation = GUI.enabled;
        if (recordStoreSigningConfirmationOpen)
            GUI.enabled = false;
        var panel = new Rect(74f, 76f, 1032f, 654f);
        DrawRecordStoreOverlayPanel(panel, beatRose);

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 27,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 16f,
            panel.width - 56f, 42f),
            SettingsText("营销活动", "MARKETING CAMPAIGNS"), title);

        var intro = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 15,
            wordWrap = true
        };
        intro.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 59f,
            panel.width - 60f, 42f), SettingsText(
                recordStoreMarketingTab == 0
                    ? "海报和店内音乐持续 7 个游戏日；签售每周一次，发新专辑可提前再办。"
                    : "购买永久主推位，把最多 5 张专辑摆上专属货架。",
                recordStoreMarketingTab == 0
                    ? "POSTERS AND MUSIC LAST 7 DAYS. SIGNINGS ARE WEEKLY, OR RESET WITH A NEW ALBUM."
                    : "BUY A PERMANENT FEATURED DISPLAY FOR UP TO 5 ALBUMS."),
            intro);

        DrawRecordStoreMarketingTabs(panel);

        if (recordStoreMarketingTab == 1)
        {
            DrawRecordStoreFeaturedShelfPanel(new Rect(panel.x + 28f,
                panel.y + 110f, panel.width - 56f,
                panel.height - 138f));
            GUI.enabled = enabledBeforeConfirmation;
            if (recordStoreSigningConfirmationOpen)
                DrawRecordStoreSigningConfirmation();
            return;
        }

        const float campaignGap = 14f;
        var campaignWidth = (panel.width - 56f - campaignGap * 2f) / 3f;
        var campaignY = panel.y + 110f;
        var campaignHeight = panel.height - 138f;
        var posterCard = new Rect(panel.x + 28f, campaignY,
            campaignWidth, campaignHeight);
        var musicCard = new Rect(posterCard.xMax + campaignGap, campaignY,
            campaignWidth, campaignHeight);
        var signingCard = new Rect(musicCard.xMax + campaignGap, campaignY,
            campaignWidth, campaignHeight);
        DrawRecordStorePosterCampaignCard(posterCard);
        DrawRecordStoreMusicCampaignCard(musicCard);
        DrawRecordStoreSigningEventMarketingCard(signingCard);
        GUI.enabled = enabledBeforeConfirmation;
        if (recordStoreSigningConfirmationOpen)
            DrawRecordStoreSigningConfirmation();
    }

    private void DrawRecordStoreSigningEventMarketingCard(Rect card)
    {
        DrawRecordStoreMarketingCardBackground(card,
            new Color(.66f, .15f, .22f));
        var unlocked = RecordStoreSigningEventUnlocked();
        var inventory = RecordStoreSigningEventInventory();
        var cooldownReady = RecordStoreSigningCooldownReady();
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("店内签售", "IN-STORE SIGNING"),
            SettingsText("每周一次 · ¥1000", "WEEKLY · $1000"));

        var signedAlbum = new Rect(card.center.x - 54f, card.y + 82f,
            108f, 108f);
        DrawRecordStoreSignedAlbumPreview(signedAlbum);

        var detail = RecordStoreMarketingBodyStyle();
        detail.fontSize = 16;
        GUI.Label(new Rect(card.x + 22f, card.y + 212f,
            card.width - 44f, 76f),
            unlocked
                ? SettingsText(
                    "有人开始专门跑来唱片店找你了。\n办一场店内签售，看看今天能来多少人。",
                    "PEOPLE ARE ACTUALLY SHOWING UP JUST TO SEE YOU NOW.\nSET UP A SIGNING AND SEE HOW PACKED THE STORE GETS.")
                : SettingsText(
                    $"粉丝数首次达到 {RecordStoreSigningEventFanRequirement} 后解锁。",
                    $"UNLOCKS AT {RecordStoreSigningEventFanRequirement} FANS."), detail);

        var state = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        state.normal.textColor = unlocked && cooldownReady && inventory > 0 &&
                                 cash >= RecordStoreSigningEventCost
            ? acid : beatLavender;
        GUI.Label(new Rect(card.x + 22f, card.y + 312f,
            card.width - 44f, 42f), unlocked
                ? inventory <= 0
                    ? SettingsText("货架都空了，先补点货。",
                        "SHELVES ARE EMPTY. STOCK UP FIRST.")
                    : !cooldownReady
                        ? SettingsText(
                            $"还要等 {RecordStoreSigningCooldownDaysRemaining()} 天，或发行新专辑。",
                            $"WAIT {RecordStoreSigningCooldownDaysRemaining()} MORE DAYS, OR RELEASE A NEW ALBUM.")
                    : cash < RecordStoreSigningEventCost
                        ? SettingsText("你现在办不起。",
                            "YOU CAN'T AFFORD THIS RIGHT NOW.")
                        : SettingsText($"现有库存：{inventory} 张",
                            $"STOCK: {inventory}")
                : SettingsText(
                    $"需要 {RecordStoreSigningEventFanRequirement} 粉丝",
                    $"REQUIRES {RecordStoreSigningEventFanRequirement} FANS"), state);

        var action = new Rect(card.x + 22f, card.yMax - 76f,
            card.width - 44f, 52f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && unlocked && cooldownReady && inventory > 0 &&
                      cash >= RecordStoreSigningEventCost;
        var label = !unlocked
            ? SettingsText("尚未解锁", "LOCKED")
            : !cooldownReady
                ? SettingsText("本周已举办", "ON COOLDOWN")
            : SettingsText("举办签售", "HOST SIGNING");
        if (DrawRecordStorePrimaryButton(action, label))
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
        var campaign = new Rect(panel.xMax - 334f, panel.y + 16f,
            142f, 34f);
        var featured = new Rect(panel.xMax - 184f, panel.y + 16f,
            156f, 34f);
        DrawRecordStoreMarketingTab(campaign,
            SettingsText("限时活动", "CAMPAIGNS"), 0);
        DrawRecordStoreMarketingTab(featured,
            SettingsText("主推货架", "FEATURED SHELF"), 1);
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
            fontStyle = FontStyle.Bold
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
        const float posterWidth = 60f;
        const float posterGap = 14f;
        var posterStart = card.center.x -
                          (posterWidth * 3f + posterGap * 2f) * .5f;
        for (var style = 0; style < RecordStorePosterStandResources.Length;
             style++)
            DrawRecordStorePosterFixture(new Rect(
                posterStart + style * (posterWidth + posterGap),
                card.y + 91f, posterWidth, 80f), album, style, 1f);

        var body = RecordStoreMarketingBodyStyle();
        GUI.Label(new Rect(card.x + 22f, card.y + 210f,
            card.width - 44f, 112f), SettingsText(
                "购买后随机抽取一张已上架专辑封面，直接生成三款落地海报并摆进店内。\n\n持续：7 天\n加成：销量 +15%",
                "AFTER PURCHASE, A RANDOM SHELVED ALBUM COVER IS USED TO CREATE ALL THREE IN-STORE POSTERS.\n\nDURATION: 7 DAYS\nBONUS: SALES +15%"), body);
        var allThree = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        allThree.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 22f, card.y + 176f,
            card.width - 44f, 24f),
            SettingsText("三款海报架同时摆出", "ALL 3 STANDS INCLUDED"),
            allThree);

        DrawRecordStoreCampaignState(new Rect(card.x + 22f,
            card.y + 336f, card.width - 44f, 44f), active);

        var buy = new Rect(card.x + 22f, card.yMax - 76f,
            card.width - 44f, 52f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && active == null && album != null &&
                      cash >= RecordStorePosterCampaignCost;
        if (DrawRecordStorePrimaryButton(buy, active != null
                ? SettingsText("海报活动进行中",
                    "POSTER CAMPAIGN ACTIVE")
                : SettingsText("支付 ¥500 随机生成海报",
                    "PAY ¥500 · GENERATE POSTERS")))
            PurchaseRecordStorePosterCampaign();
        GUI.enabled = enabled;
        DrawRecordStoreMarketingRequirement(card, album != null,
            cash >= RecordStorePosterCampaignCost, active != null);
    }

    private void DrawRecordStoreMusicCampaignCard(Rect card)
    {
        DrawRecordStoreMarketingCardBackground(card, new Color(.13f,
            .29f, .48f));
        DrawRecordStoreMarketingCardTitle(card,
            SettingsText("店内播放音乐", "PLAY MUSIC IN STORE"),
            SettingsText("¥ 300  ·  销量 +10%",
                "¥ 300  ·  SALES +10%"));

        var active = RecordStoreActiveMarketingCampaign(
            RecordStoreMarketingMusicCampaign,
            economyGameClock.CurrentGameDay);
        var iconStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 82,
            fontStyle = FontStyle.Bold
        };
        iconStyle.normal.textColor = beatIce;
        GUI.Label(new Rect(card.x + 22f, card.y + 82f,
            card.width - 44f, 88f),
            "♫", iconStyle);

        var body = RecordStoreMarketingBodyStyle();
        GUI.Label(new Rect(card.x + 22f, card.y + 184f,
            card.width - 44f, 120f), SettingsText(
                "从已上架专辑中随机选一首歌，在唱片店循环播放。\n\n持续：7 天\n加成：销量 +10%",
                "RANDOMLY PICK ONE TRACK FROM THE ALBUMS ON THE SHELVES AND LOOP IT IN THE STORE.\n\nDURATION: 7 DAYS\nBONUS: SALES +10%"), body);

        var nowPlaying = active == null
            ? SettingsText("购买后随机选曲",
                "A TRACK IS PICKED AFTER PURCHASE")
            : SettingsText("正在播放：",
                "NOW PLAYING: ") +
              RecordStoreMarketingSongName(active.songId);
        var trackStyle = new GUIStyle(body)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        trackStyle.normal.textColor = beatIce;
        GUI.Label(new Rect(card.x + 22f, card.y + 312f,
            card.width - 44f, 48f), nowPlaying, trackStyle);
        DrawRecordStoreCampaignState(new Rect(card.x + 22f,
            card.y + 364f, card.width - 44f, 36f), active);

        var hasSongs = RecordStoreMarketingSongIds().Count > 0;
        var buy = new Rect(card.x + 22f, card.yMax - 76f,
            card.width - 44f, 52f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && active == null && hasSongs &&
                      cash >= RecordStoreMusicCampaignCost;
        if (DrawRecordStorePrimaryButton(buy, active != null
                ? SettingsText("店内音乐进行中",
                    "IN-STORE MUSIC ACTIVE")
                : SettingsText("支付 ¥300 播放音乐",
                    "PAY ¥300 · PLAY MUSIC")))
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
            GUI.Label(new Rect(card.x + 510f, card.y + 104f,
                card.width - 550f, 188f), SettingsText(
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
        GUI.color = new Color(.008f, .006f, .018f, .94f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = accentColor;
        DrawOutline(card, 2f);
        GUI.DrawTexture(new Rect(card.x, card.y, 5f, card.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreMarketingCardTitle(Rect card, string heading,
        string price)
    {
        var headingStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 21,
            fontStyle = FontStyle.Bold
        };
        headingStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(card.x + 22f, card.y + 15f,
            card.width - 44f, 34f), heading, headingStyle);
        var priceStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        priceStyle.normal.textColor = acid;
        GUI.Label(new Rect(card.x + 23f, card.y + 51f,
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
