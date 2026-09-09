using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int RecordStoreMarketingPosterCampaign = 0;
    private const int RecordStoreMarketingMusicCampaign = 1;
    private const int RecordStorePosterCampaignCost = 500;
    private const int RecordStoreMusicCampaignCost = 300;
    private const float RecordStorePosterSalesBonus = .15f;
    private const float RecordStoreMusicSalesBonus = .10f;
    private const float RecordStoreMarketingDurationDays = 7f;
    private const int RecordStorePosterPlacementIndex =
        RecordStoreCustomerWaypointPlacementStart +
        RecordStoreCustomerWaypointCount;
    private const int RecordStorePosterPlacementCount = 3;
    private const float RecordStorePosterStandWidth = 180f;
    private const float RecordStorePosterStandHeight = 240f;

    private static readonly string[] RecordStorePosterStandResources =
    {
        "UI/RecordStoreMarketing/PosterStandIndustrial",
        "UI/RecordStoreMarketing/PosterStandAFrame",
        "UI/RecordStoreMarketing/PosterStandTall"
    };

    private Texture2D[] recordStorePosterStandTextures;

    private void DrawRecordStoreMarketingPanel()
    {
        var panel = new Rect(74f, 104f, 1032f, 604f);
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
                "活动持续 7 个游戏日。海报和店内音乐可以同时生效。",
                "CAMPAIGNS LAST 7 GAME DAYS. POSTERS AND IN-STORE MUSIC CAN STACK."),
            intro);

        var posterCard = new Rect(panel.x + 28f, panel.y + 110f,
            472f, 456f);
        var musicCard = new Rect(panel.x + 516f, panel.y + 110f,
            488f, 456f);
        DrawRecordStorePosterCampaignCard(posterCard);
        DrawRecordStoreMusicCampaignCard(musicCard);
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
        for (var style = 0; style < RecordStorePosterStandResources.Length;
             style++)
            DrawRecordStorePosterFixture(new Rect(card.x + 18f + style * 70f,
                card.y + 100f, 66f, 88f), album, style, 1f);

        var body = RecordStoreMarketingBodyStyle();
        GUI.Label(new Rect(card.x + 235f, card.y + 94f,
            card.width - 259f, 146f), SettingsText(
                "购买后随机抽取一张已上架专辑封面，直接生成三款落地海报并摆进店内。\n\n持续：7 天\n加成：销量 +15%",
                "AFTER PURCHASE, A RANDOM SHELVED ALBUM COVER IS USED TO CREATE ALL THREE IN-STORE POSTERS.\n\nDURATION: 7 DAYS\nBONUS: SALES +15%"), body);
        var allThree = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        allThree.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 18f, card.y + 196f, 206f, 24f),
            SettingsText("三款海报架同时摆出", "ALL 3 STANDS INCLUDED"),
            allThree);

        DrawRecordStoreCampaignState(new Rect(card.x + 235f,
            card.y + 250f, card.width - 259f, 66f), active);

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
        GUI.Label(new Rect(card.x + 24f, card.y + 85f, 150f, 150f),
            "♫", iconStyle);

        var body = RecordStoreMarketingBodyStyle();
        GUI.Label(new Rect(card.x + 200f, card.y + 94f,
            card.width - 224f, 126f), SettingsText(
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
        GUI.Label(new Rect(card.x + 27f, card.y + 258f,
            card.width - 54f, 48f), nowPlaying, trackStyle);
        DrawRecordStoreCampaignState(new Rect(card.x + 27f,
            card.y + 316f, card.width - 54f, 40f), active);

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
