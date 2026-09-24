using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Shipping flow: the launcher appears only after the owner introduction.
    private const bool RecordStoreDebugAccess = false;
    // The one traffic debug switch. Enable only when footage/debugging needs a
    // stocked, busy shop without changing saved inventory or sales totals.
    // Shipping gameplay uses popularity, stock, and real album sales.
    private const bool RecordStoreTrafficDebugMode = false;
    private const int RecordStoreOwnerLineCount = 8;
    private const string RecordStoreBackgroundResource =
        "UI/RecordStoreBackground";
    private const string RecordStoreShelfResource =
        "UI/RecordStoreShelf";
    private const string RecordStoreOwnerResource =
        "UI/RecordStoreOwner";
    private const string RecordStoreCounterResource =
        "UI/RecordStoreCounter";
    private const string RecordStoreOwnerIdleResource =
        "UI/RecordStoreOwnerIdleFrames";
    private const string RecordStoreOwnerCheckoutResource =
        "UI/RecordStoreOwnerCheckoutFrames";
    private const string RecordStoreLauncherIconResource =
        "UI/RecordStoreLauncherIcon";
    private const string RecordStoreBgmResource =
        "Audio/Ambience/RecordStoreElectricPiano";
    private const string RecordStorePlacementSaveKey =
        "ShowMeTheRap.RecordStorePlacement.v1";
    private const string RecordStoreOwnerThirdScaleMigrationKey =
        "ShowMeTheRap.RecordStoreOwnerThirdScale.v1";
    private const string RecordStoreOwnerFourNinthScaleMigrationKey =
        "ShowMeTheRap.RecordStoreOwnerFourNinthScale.v1";
    private const string RecordStorePosterTwoThirdsScaleMigrationKey =
        "ShowMeTheRap.RecordStorePosterTwoThirdsScale.v1";
    private const string RecordStoreTriplePosterPlacementMigrationKey =
        "ShowMeTheRap.RecordStoreTriplePosterPlacement.v1";
    private const float RecordStoreShelfWidth = 233f;
    private const float RecordStoreShelfHeight = 272f;
    private const float RecordStoreShelfFootWidth = 11f;
    private const float RecordStoreShelfFootBaseline = 1318f / 1354f;
    private const float RecordStoreShelfFootPadWidthScale = 1.18f;
    private const float RecordStoreShelfFootPadHeight = 4f;
    private const float RecordStoreShelfFootPadOverlap = 1f;
    private const float RecordStoreShelfContactShadowOffsetY = 2f;
    private const float RecordStoreShelfContactShadowWidthScale = 1.20f;
    private const float RecordStoreShelfContactShadowHeight = 3f;
    private const float RecordStoreShelfContactShadowOpacity = .40f;
    private const float RecordStoreShelfLeftFootCenter = .075f;
    private const float RecordStoreShelfRightFootCenter = .925f;
    private const float RecordStoreCounterWidth = 333f;
    private const float RecordStoreCounterHeight = 180f;
    private const float RecordStoreIdleOwnerWidth = 160f;
    private const float RecordStoreIdleOwnerHeight = 282f;
    private const int RecordStoreFixturePlacementCount = 4;
    private const int RecordStoreAlbumRowPlacementStart = 4;
    private const int RecordStoreAlbumRowCount = 8;
    private const int RecordStoreCustomerWaypointPlacementStart =
        RecordStoreAlbumRowPlacementStart + RecordStoreAlbumRowCount;
    private const int RecordStoreCustomerWaypointCount = 4;
    private const float RecordStoreCustomerWaypointHandleSize = 28f;
    private const int RecordStoreAlbumSlotsPerRow = 4;
    private const int RecordStorePlacementItemCount =
        RecordStorePosterPlacementIndex + RecordStorePosterPlacementCount;
    private const float RecordStoreAlbumRowWidth = 198f;
    private const float RecordStoreAlbumRowHeight = 42f;
    private const int RecordStorePageFloor = 0;
    private const int RecordStorePageOwner = 1;
    private const int RecordStorePageSongPicker = 2;
    private const int RecordStorePageCoverEditor = 3;
    private const int RecordStorePageAlbumPressing = 4;
    private const int RecordStorePageSales = 5;
    private const int RecordStorePageMarketing = 6;
    private const int RecordStorePageAlteredDialogue = 7;
    private const int RecordStorePageSignatureCreate = 8;
    private const int RecordStorePageSigningEvent = 9;
    private const int RecordStorePageSigningResult = 10;
    private const int RecordStoreAlbumTrackCount = 3;
    private const int RecordStoreAlbumPressingCount = 20;
    private const int RecordStoreAlbumMaxStock = 40;
    private const int RecordStoreAlbumPressingCost = 300;
    private const int RecordStoreAlbumSalePrice = 40;
    private const float RecordStoreWeekLengthDays = 7f;
    private const int RecordStoreShowcaseAlbumCoverCount = 16;
    private static readonly string[] RecordStoreShowcaseAlbumTitles =
    {
        "NIGHT BUS", "NO SIGNAL", "CONCRETE DREAMS", "LAST TRAIN",
        "BLUE HOUR", "STATIC HEART", "BLOCK STORIES", "AFTER RAIN",
        "CITY GHOSTS", "LOW BATTERY", "ROOFTOP TAPES", "SIDE B",
        "NEON DUST", "BASEMENT RADIO", "MISSED CALLS", "MIDNIGHT LOOP"
    };
    private static readonly string[] RecordStoreShowcaseAlbumGenres =
    {
        "boom bap underground", "hyperpop fast", "trap dark",
        "emo lonely", "pluggnb dreamy", "old school city",
        "g-funk warm", "drill aggressive"
    };

    [Serializable]
    private sealed class RecordStoreAlbumData
    {
        public string id = "";
        public string title = "";
        public string[] songIds = new string[RecordStoreAlbumTrackCount];
        public int pressed = RecordStoreAlbumPressingCount;
        public int sold;
        public int weeklySold;
        public int weeklyIncome;
        public int cumulativeIncome;
        // Number of settled sales already represented by an in-store customer.
        // This is visual bookkeeping only and never changes cash or inventory.
        public int customerSalesVisualized;
        public float releaseGameDay;
        public float salesRemainder;
        // Kept so JsonUtility can still read v33 and older career saves.
        public int createdDaysLeft;
        public int lastSalesDaysLeft;
        public float cohesion;
        // Per-copy price frozen at press time from the album's Vibe cohesion
        // tier. Career saves pressed before this field existed deserialize
        // it as 0; RecordStoreAlbumUnitPrice falls back to the legacy price.
        public int salePrice;
        // Full press-time evaluation (genre, grade, score breakdown, store
        // price). Null on albums pressed before the album-profile system.
        public RecordStoreAlbumProfile profile;
        public AlbumCoverData cover;

        public RecordStoreAlbumData Clone()
        {
            return new RecordStoreAlbumData
            {
                id = id,
                title = title,
                songIds = songIds == null ?
                    new string[RecordStoreAlbumTrackCount] :
                    (string[])songIds.Clone(),
                pressed = pressed,
                sold = sold,
                weeklySold = weeklySold,
                weeklyIncome = weeklyIncome,
                cumulativeIncome = cumulativeIncome,
                customerSalesVisualized = customerSalesVisualized,
                releaseGameDay = releaseGameDay,
                salesRemainder = salesRemainder,
                createdDaysLeft = createdDaysLeft,
                lastSalesDaysLeft = lastSalesDaysLeft,
                cohesion = cohesion,
                salePrice = salePrice,
                profile = profile == null ? null :
                    JsonUtility.FromJson<RecordStoreAlbumProfile>(
                        JsonUtility.ToJson(profile)),
                cover = cover == null ? null :
                    JsonUtility.FromJson<AlbumCoverData>(
                        JsonUtility.ToJson(cover))
            };
        }
    }

    [Serializable]
    private sealed class RecordStoreMarketingCampaignData
    {
        public int type;
        public float startedGameDay;
        public float endsGameDay;
        public string albumId = "";
        public string songId = "";
        public int posterStyle;

        public RecordStoreMarketingCampaignData Clone()
        {
            return new RecordStoreMarketingCampaignData
            {
                type = type,
                startedGameDay = startedGameDay,
                endsGameDay = endsGameDay,
                albumId = albumId,
                songId = songId,
                posterStyle = posterStyle
            };
        }
    }

    [Serializable]
    private sealed class RecordStoreAlbumLedger
    {
        public List<RecordStoreAlbumData> albums =
            new List<RecordStoreAlbumData>();
        public List<RecordStoreMarketingCampaignData> marketingCampaigns =
            new List<RecordStoreMarketingCampaignData>();
        public bool featuredShelfPurchased;
        public List<string> featuredAlbumIds = new List<string>();
        public bool signingEventUnlocked;
        public bool signingEventUnlockNoticePending;
        public PlayerSignatureTemplate playerSignatureTemplate;
        public int signingEventCount;
        public int lastSigningAverageScore;
        public int totalSigningEventRecordsSold;
        public float nextSigningEventGameDay;
        public string lastSigningAlbumId = "";
        public float lastSettlementGameDay;
        public bool statementUnread;
        public int unvisitedSettlementWeeks;

        public RecordStoreAlbumLedger Clone()
        {
            var copy = new RecordStoreAlbumLedger();
            copy.lastSettlementGameDay = lastSettlementGameDay;
            copy.statementUnread = statementUnread;
            copy.unvisitedSettlementWeeks = unvisitedSettlementWeeks;
            copy.featuredShelfPurchased = featuredShelfPurchased;
            if (featuredAlbumIds != null)
                copy.featuredAlbumIds.AddRange(featuredAlbumIds);
            copy.signingEventUnlocked = signingEventUnlocked;
            copy.signingEventUnlockNoticePending =
                signingEventUnlockNoticePending;
            copy.playerSignatureTemplate = playerSignatureTemplate == null
                ? null : playerSignatureTemplate.Clone();
            copy.signingEventCount = signingEventCount;
            copy.lastSigningAverageScore = lastSigningAverageScore;
            copy.totalSigningEventRecordsSold =
                totalSigningEventRecordsSold;
            copy.nextSigningEventGameDay = nextSigningEventGameDay;
            copy.lastSigningAlbumId = lastSigningAlbumId ?? "";
            if (marketingCampaigns != null)
                for (var index = 0; index < marketingCampaigns.Count; index++)
                    if (marketingCampaigns[index] != null)
                        copy.marketingCampaigns.Add(
                            marketingCampaigns[index].Clone());
            if (albums == null) return copy;
            for (var index = 0; index < albums.Count; index++)
                if (albums[index] != null)
                    copy.albums.Add(albums[index].Clone());
            return copy;
        }
    }

    [Serializable]
    private sealed class RecordStorePlacementSaveData
    {
        public float leftX = 247f;
        public float leftY = 245f;
        public float leftScale = 1f;
        public float rightX = 519f;
        public float rightY = 245f;
        public float rightScale = 1f;
        public float counterX = 810f;
        public float counterY = 356f;
        public float counterScale = 1f;
        public float ownerX = 954f;
        public float ownerY = 302.6667f;
        public float ownerScale = 4f / 9f;
        public bool ownerHalfSizeApplied = true;
        public bool ownerThirdSizeApplied = true;
        public float[] albumRowX =
            { 267f, 266f, 268f, 267f, 538f, 539f, 539f, 540f };
        public float[] albumRowY =
            { 275f, 329f, 381f, 431f, 274f, 331f, 385f, 433f };
        public float[] albumRowScale =
            { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        public float[] customerWaypointX = { -46f, 270f, 539f, 841f };
        public float[] customerWaypointY = { 579f, 520f, 520f, 508f };
        public float posterX = 72f;
        public float posterY = 420f;
        public float posterScale = 2f / 3f;
        public float[] marketingPosterX = { 72f, 210f, 348f };
        public float[] marketingPosterY = { 420f, 420f, 420f };
        public float[] marketingPosterScale =
            { 2f / 3f, 2f / 3f, 2f / 3f };

        public RecordStorePlacementSaveData Clone()
        {
            return new RecordStorePlacementSaveData
            {
                leftX = leftX,
                leftY = leftY,
                leftScale = leftScale,
                rightX = rightX,
                rightY = rightY,
                rightScale = rightScale,
                counterX = counterX,
                counterY = counterY,
                counterScale = counterScale,
                ownerX = ownerX,
                ownerY = ownerY,
                ownerScale = ownerScale,
                ownerHalfSizeApplied = ownerHalfSizeApplied,
                ownerThirdSizeApplied = ownerThirdSizeApplied,
                albumRowX = albumRowX == null ? null :
                    (float[])albumRowX.Clone(),
                albumRowY = albumRowY == null ? null :
                    (float[])albumRowY.Clone(),
                albumRowScale = albumRowScale == null ? null :
                    (float[])albumRowScale.Clone(),
                customerWaypointX = customerWaypointX == null ? null :
                    (float[])customerWaypointX.Clone(),
                customerWaypointY = customerWaypointY == null ? null :
                    (float[])customerWaypointY.Clone(),
                posterX = posterX,
                posterY = posterY,
                posterScale = posterScale,
                marketingPosterX = marketingPosterX == null ? null :
                    (float[])marketingPosterX.Clone(),
                marketingPosterY = marketingPosterY == null ? null :
                    (float[])marketingPosterY.Clone(),
                marketingPosterScale = marketingPosterScale == null ? null :
                    (float[])marketingPosterScale.Clone()
            };
        }
    }

    private bool recordStoreUnlocked;
    private bool recordStoreOwnerIntroduced;
    private bool recordStoreOwnerEventPending;
    private bool recordStoreOwnerEventActive;
    private string recordStoreOwnerIntroSongTitle = "";
    private bool recordStoreOpen;
    private int recordStoreOwnerDialogueIndex;
    private float recordStoreOwnerLineStartedAt;
    private int recordStoreOwnerLastVisibleCount;
    private Texture2D recordStoreBackgroundTexture;
    private Texture2D recordStoreShelfTexture;
    private Texture2D recordStoreShelfFootPadTexture;
    private Texture2D recordStoreShelfContactShadowTexture;
    private Texture2D recordStoreOwnerTexture;
    private Texture2D recordStoreCounterTexture;
    private Texture2D recordStoreOwnerIdleTexture;
    private Texture2D recordStoreOwnerCheckoutTexture;
    private Texture2D recordStoreLauncherIconTexture;
    private Font recordStorePressPixelFont;
    private Font recordStorePressPixelBoldFont;
    private Font recordStorePressBodyFont;
    [NonSerialized] private AlbumCoverData[] recordStoreShowcaseAlbumCovers;
    [NonSerialized] private bool recordStoreShowcaseCoverWarningLogged;
    private AudioSource recordStoreBgmSource;
    private RecordStoreAlbumLedger recordStoreAlbumLedger =
        new RecordStoreAlbumLedger();
    private readonly List<string> recordStoreSelectedSongIds =
        new List<string>();
    private int recordStorePage;
    private bool recordStoreOwnerShowingSales;
    private Vector2 recordStoreSongPickerScroll;
    private MusicFileData recordStoreHoveredSong;
    private string recordStoreSongSearch = "";
    private int recordStoreSongSortMode;
    private int recordStoreSalesTab;
    private int recordStoreSalesSortMode;
    private Vector2 recordStoreSalesScroll;
    private int recordStoreMarketingTab;
    private Vector2 recordStoreFeaturedShelfScroll;
    private string recordStoreAlbumTitle = "";
    private string recordStoreOwnerNotice = "";
    [NonSerialized] private PressingPanel recordStorePressingPanel;
    private RecordStorePlacementSaveData recordStorePlacement;
    private readonly Stack<RecordStorePlacementSaveData>
        recordStorePlacementUndo =
            new Stack<RecordStorePlacementSaveData>();
    private bool recordStorePlacementEditMode;
    private int recordStorePlacementSelected = -1;
    private bool recordStorePlacementDragging;
    private bool recordStorePlacementDragChanged;
    private Vector2 recordStorePlacementDragStartPointer;
    private Vector2 recordStorePlacementDragStartPosition;
    private RecordStorePlacementSaveData recordStorePlacementDragSnapshot;
    private string recordStorePlacementEditMessage = "";
    private float recordStorePlacementEditMessageUntil;
    private float recordStoreStatementNoticeUntil;

    private void QueueRecordStoreOwnerIntroduction(MusicFileData song)
    {
        if (recordStoreUnlocked || recordStoreOwnerIntroduced) return;
        recordStoreOwnerIntroSongTitle = RecordStoreSongTitle(song);
        recordStoreOwnerEventPending = true;
    }

    private static string RecordStoreSongTitle(MusicFileData song)
    {
        if (song == null || string.IsNullOrWhiteSpace(song.displayName))
            return "";
        var title = Path.GetFileNameWithoutExtension(song.displayName).Trim();
        return string.IsNullOrWhiteSpace(title) ? song.displayName.Trim() : title;
    }

    private string ResolveRecordStoreOwnerIntroSongTitle()
    {
        if (!string.IsNullOrWhiteSpace(recordStoreOwnerIntroSongTitle))
            return recordStoreOwnerIntroSongTitle;

        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        if (releaseOrder != null)
            for (var index = 0; index < releaseOrder.Length; index++)
            {
                var file = FindMusicFile(releaseOrder[index]);
                if (!StudioShelfIsReleasedSong(file) ||
                    ResolveMusicFileLyricTaskIndex(file) != 3) continue;
                recordStoreOwnerIntroSongTitle = RecordStoreSongTitle(file);
                if (!string.IsNullOrWhiteSpace(recordStoreOwnerIntroSongTitle))
                    return recordStoreOwnerIntroSongTitle;
            }

        for (var index = firstChapterMusicLibrary.Count - 1;
             index >= 0; index--)
        {
            var file = firstChapterMusicLibrary[index];
            if (!StudioShelfIsReleasedSong(file) ||
                ResolveMusicFileLyricTaskIndex(file) != 3) continue;
            recordStoreOwnerIntroSongTitle = RecordStoreSongTitle(file);
            if (!string.IsNullOrWhiteSpace(recordStoreOwnerIntroSongTitle))
                return recordStoreOwnerIntroSongTitle;
        }

        return SettingsText("Heartbreak", "Heartbreak");
    }

    private string RecordStoreOwnerIntroductionLine(int line)
    {
        var key = "story.record_store.owner.line." + line;
        return line == 0
            ? LocFormat(key, ResolveRecordStoreOwnerIntroSongTitle())
            : Loc(key);
    }

    private bool TryBeginRecordStoreOwnerIntroduction()
    {
        if (!recordStoreOwnerEventPending || recordStoreOwnerEventActive ||
            recordStoreOwnerIntroduced || recordStoreUnlocked)
            return false;

        recordStoreOwnerEventActive = true;
        recordStoreOwnerDialogueIndex = 0;
        recordStoreOwnerLineStartedAt = Time.unscaledTime;
        recordStoreOwnerLastVisibleCount = 0;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        return true;
    }

    private static bool RecordStoreOwnerLineIsPlayer(int line)
    {
        return line == 1 || line == 4 || line == 6;
    }

    private void DrawRecordStoreOwnerIntroduction()
    {
        DrawRecordStoreOwnerPortrait();

        var text = RecordStoreOwnerIntroductionLine(
            recordStoreOwnerDialogueIndex);
        var playerLine = RecordStoreOwnerLineIsPlayer(
            recordStoreOwnerDialogueIndex);
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - recordStoreOwnerLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 552f, 1064f, 164f);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref recordStoreOwnerLastVisibleCount,
                playerLine ? .78f : .91f, .020f, .70f);

        var speakerStyle = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        speakerStyle.normal.textColor = playerLine ? beatIce : acid;
        var ownerIntroName = playerLine
            ? Loc("story.dialogue.me")
            : Loc("story.record_store.owner.name");
        GUI.Label(new Rect(panel.x + 30f, panel.y + 13f,
                panel.width - 60f, 25f), ownerIntroName,
            FitSingleLineStyle(speakerStyle, ownerIntroName,
                panel.width - 60f));

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 21,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 44f,
                panel.width - 68f, 88f),
            text.Substring(0, visibleCount), dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        UseHandCursor(panel);
        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            recordStoreOwnerLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            recordStoreOwnerLastVisibleCount = text.Length;
            return;
        }

        if (recordStoreOwnerDialogueIndex < RecordStoreOwnerLineCount - 1)
        {
            recordStoreOwnerDialogueIndex++;
            recordStoreOwnerLineStartedAt = Time.unscaledTime;
            recordStoreOwnerLastVisibleCount = 0;
            PlayReleaseSfx(releaseTickClip,
                .91f + recordStoreOwnerDialogueIndex * .012f, .28f);
            return;
        }

        CompleteRecordStoreOwnerIntroduction();
    }

    private void DrawRecordStoreOwnerPortrait()
    {
        GUI.color = new Color(.005f, .003f, .012f, .22f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        if (recordStoreOwnerTexture == null)
        {
            recordStoreOwnerTexture =
                LoadBundledTexture(RecordStoreOwnerResource);
            if (recordStoreOwnerTexture != null)
            {
                recordStoreOwnerTexture.filterMode = FilterMode.Point;
                recordStoreOwnerTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        if (recordStoreOwnerTexture != null)
        {
            GUI.color = Color.white;
            // The source is a full-body portrait with generous transparent
            // padding. Crop to the upper body before drawing so the character
            // keeps a broad, readable silhouette instead of being squeezed
            // into a narrow full-body slot.
            var portrait = new Rect(64f, 233f, 247f, 319f);
            var upperBodyUv = new Rect(.245f, .323f, .510f, .611f);
            GUI.DrawTextureWithTexCoords(portrait,
                recordStoreOwnerTexture, upperBodyUv, true);
            return;
        }

        var body = new Rect(88f, 210f, 190f, 342f);
        GUI.color = new Color(.018f, .012f, .031f, .96f);
        GUI.DrawTexture(new Rect(body.x + 28f, body.y + 86f,
            body.width - 56f, body.height - 86f), whiteTexture);
        GUI.DrawTexture(new Rect(body.x + 52f, body.y + 22f,
            body.width - 104f, 92f), whiteTexture);
        GUI.color = new Color(.22f, .10f, .29f, .94f);
        GUI.DrawTexture(new Rect(body.x + 35f, body.y + 1f,
            body.width - 70f, 24f), whiteTexture);
        GUI.DrawTexture(new Rect(body.x + 65f, body.y - 22f,
            body.width - 130f, 32f), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(body.x + 73f, body.y + 60f, 8f, 5f),
            whiteTexture);
        GUI.DrawTexture(new Rect(body.x + 109f, body.y + 60f, 8f, 5f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void CompleteRecordStoreOwnerIntroduction()
    {
        recordStoreOwnerEventActive = false;
        recordStoreOwnerEventPending = false;
        recordStoreOwnerIntroduced = true;
        recordStoreUnlocked = true;
        studioToast = Loc("story.record_store.unlocked");
        studioToastUntil = Time.unscaledTime + 4f;
        status = studioToast;
        PlayReleaseSfx(releaseRevealClip, .96f, .62f);
        SaveCareerProgress();
    }

    private void DrawRecordStoreLauncher()
    {
        if (!recordStoreUnlocked && !RecordStoreDebugAccess) return;
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      roomPlacementEditMode || dissBattleOpen ||
                      livehouseSongPickerOpen || recordStoreOwnerEventActive;
        var button = new Rect(1098f, 120f, 72f, 76f);
        var hovered = !blocked && button.Contains(Event.current.mousePosition);
        var accent = hovered ? Color.white : new Color(.76f, .50f, .94f);

        if (recordStoreLauncherIconTexture == null)
        {
            recordStoreLauncherIconTexture =
                LoadBundledTexture(RecordStoreLauncherIconResource);
            if (recordStoreLauncherIconTexture != null)
            {
                recordStoreLauncherIconTexture.filterMode = FilterMode.Point;
                recordStoreLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        // Same soft hotspot aura the other room launchers get on hover,
        // but frameless: glow only, no hover outline.
        if (!blocked)
            DrawStudioHomeHotspotGlow(button, beatRose, hovered, .55f, false);

        var disc = new Rect(button.x + 8f, button.y, 56f, 56f);        if (recordStoreLauncherIconTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(disc, recordStoreLauncherIconTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUI.color = accent;
            GUI.DrawTexture(disc, whiteTexture);
            GUI.color = new Color(.018f, .013f, .032f, 1f);
            GUI.DrawTexture(new Rect(disc.center.x - 7f,
                disc.center.y - 7f, 14f, 14f), whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(disc.center.x - 2f,
                disc.center.y - 2f, 4f, 4f), whiteTexture);
        }

        // The disc art fills its slot and hides the under-glow's bright core,
        // so hover adds a soft bloom pass on top to make the light read.
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .24f);
            GUI.DrawTexture(new Rect(button.center.x - button.width * .85f,
                    button.center.y - button.height * .85f,
                    button.width * 1.7f, button.height * 1.7f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        GUI.color = Color.white;

        if (RecordStoreStatementIsUnread())
        {
            var badge = new Rect(button.xMax - 21f, button.y - 3f, 20f, 20f);
            GUI.color = beatRose;
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = Color.white;
            var badgeStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0)
            };
            badgeStyle.normal.textColor = Color.white;
            GUI.Label(badge, "!", badgeStyle);
            DrawRecordStoreStatementNotice(button);
        }

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !blocked;
        if (!blocked) UseHandCursor(button);
        if (UiButton(button,
                new GUIContent("", RecordStoreLauncherTooltip()),
                GUIStyle.none))
            OpenRecordStore();
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

    private void OpenRecordStore()
    {
        if (!recordStoreUnlocked && !RecordStoreDebugAccess) return;
        recordStoreOpen = true;
        recordStorePage = RecordStorePageFloor;
        recordStoreOwnerShowingSales = false;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        settingsOpen = false;
        UpdateRecordStoreSales();
        ResetRecordStoreCustomers();
        StopLobbyBgm();
        PlayRecordStoreBgm();
        status = Loc("record_store.status.entered");
        TryBeginRecordStoreHallucinationOnEntry();
    }

    private void CloseRecordStore()
    {
        CleanupHallucination();
        StopRecordStoreSigningPenLoop();
        recordStoreOpen = false;
        CancelRecordStoreAlteredDialogue();
        ClearRecordStoreCustomers();
        StopRecordStoreBgm();
        recordStorePage = RecordStorePageFloor;
        recordStoreSelectedSongIds.Clear();
        recordStorePressingPanel?.Close();
        DisposeRecordStoreCoverEditor();
        status = Loc("record_store.status.left");
    }

    private void PlayRecordStoreBgm()
    {
        if (recordStoreBgmSource == null)
        {
            recordStoreBgmSource = CreatePillMusicAudioSource(
                "Music · Record Store", PillAudioRole.Music);
            recordStoreBgmSource.playOnAwake = false;
            recordStoreBgmSource.loop = true;
            recordStoreBgmSource.spatialBlend = 0f;
            recordStoreBgmSource.priority = 0;
            recordStoreBgmSource.ignoreListenerPause = true;
        }
        var marketingClip = RecordStoreMarketingMusicClip();
        recordStoreBgmSource.clip = marketingClip != null
            ? marketingClip
            : Resources.Load<AudioClip>(RecordStoreBgmResource);
        recordStoreBgmSource.volume = marketingClip != null ? .26f : .18f;
        if (recordStoreBgmSource.clip == null) return;
        recordStoreBgmSource.time = 0f;
        recordStoreBgmSource.Play();
    }

    private void StopRecordStoreBgm()
    {
        if (recordStoreBgmSource == null) return;
        recordStoreBgmSource.Stop();
        if (recordStoreBgmSource.clip != null)
            recordStoreBgmSource.time = 0f;
    }

    private void DrawRecordStoreView()
    {
        if (recordStoreBackgroundTexture == null)
        {
            recordStoreBackgroundTexture =
                Resources.Load<Texture2D>(RecordStoreBackgroundResource);
            if (recordStoreBackgroundTexture != null)
            {
                recordStoreBackgroundTexture.filterMode = FilterMode.Bilinear;
                recordStoreBackgroundTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        var unshakenMatrix = GUI.matrix;
        var shake = RecordStoreHallucinationShakeOffset();
        if (shake.sqrMagnitude > .001f)
            GUI.matrix = GUI.matrix * Matrix4x4.Translate(
                new Vector3(shake.x, shake.y, 0f));
        var screen = new Rect(0f, 0f, 1180f, 760f);
        GUI.color = Color.white;
        if (recordStoreBackgroundTexture != null)
            GUI.DrawTexture(screen, recordStoreBackgroundTexture,
                ScaleMode.ScaleAndCrop, true);
        else
        {
            GUI.color = new Color(.018f, .012f, .031f);
            GUI.DrawTexture(screen, whiteTexture);
        }
        GUI.color = Color.white;

        EnsureRecordStorePlacementLoaded();
        DrawRecordStoreHallucinationBackdrop();
        DrawRecordStoreMarketingPoster();
        DrawRecordStoreShelfContactShadowLayer();
        DrawRecordStoreFixtures();
        DrawRecordStoreShelfAlbums();
        DrawRecordStoreCustomers();
        DrawRecordStoreFeaturedShelf();
        DrawRecordStoreCounterForeground();
        GUI.matrix = unshakenMatrix;

        // The pressing transition is presentation-only. The room stays
        // visible behind it, while the regular store pages are temporarily
        // hidden so input cannot leak through the panel.
        if (recordStorePressingPanel != null &&
            recordStorePressingPanel.IsOpen)
        {
            recordStorePressingPanel.Draw(whiteTexture, titleStyle,
                bodyStyle, smallStyle, beatRose, acid);
            return;
        }

        if (RecordStoreHallucinationActive())
        {
            DrawRecordStoreHallucination();
            DrawRecordStoreHallucinationTransitionFlash();
            return;
        }

        // Marketing owns the whole screen and draws its back control at the
        // bottom like the reference. Other record-store pages retain the
        // shared top bar.
        if (recordStorePage != RecordStorePageMarketing)
        {
            GUI.color = new Color(.004f, .003f, .012f, .88f);
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 60f), whiteTexture);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(0f, 58f, 1180f, 2f), whiteTexture);
            GUI.color = Color.white;

            var headingStyle = new GUIStyle(titleStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 24,
                fontStyle = FontStyle.Bold
            };
            headingStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(30f, 9f, 680f, 42f),
                Loc("record_store.title"), headingStyle);

            var close = new Rect(1060f, 10f, 84f, 40f);
            var backStyle = new GUIStyle(buttonStyle)
            {
                // The shared button padding leaves too little room for
                // "BACK" inside this compact header control.
                padding = new RectOffset(8, 8, 6, 6),
                clipping = TextClipping.Clip
            };
            if (!RecordStoreSigningEventIsModalPage() &&
                !recordStoreSigningConfirmationOpen &&
                UiButton(close, recordStorePage == RecordStorePageFloor
                    ? Loc("record_store.back")
                    : SettingsText("返回", "BACK"), backStyle))
            {
                if (recordStorePage == RecordStorePageFloor)
                    CloseRecordStore();
                else
                    BackFromRecordStorePage();
            }
        }

        if (recordStorePage == RecordStorePageFloor)
        {
            if (RecordStoreSigningUnlockNoticePending())
                DrawRecordStoreSigningUnlockNotice();
            else
                DrawRecordStoreOwnerHotspot();
        }
        else if (recordStorePage == RecordStorePageOwner)
            DrawRecordStoreOwnerMenu();
        else if (recordStorePage == RecordStorePageSongPicker)
            DrawRecordStoreSongPicker();
        else if (recordStorePage == RecordStorePageCoverEditor)
            DrawRecordStoreCoverEditor();
        else if (recordStorePage == RecordStorePageAlbumPressing)
            DrawRecordStoreAlbumPressing();
        else if (recordStorePage == RecordStorePageSales)
            DrawRecordStoreSalesPage();
        else if (recordStorePage == RecordStorePageMarketing)
            DrawRecordStoreMarketingPanel();
        else if (recordStorePage == RecordStorePageAlteredDialogue)
            DrawRecordStoreAlteredDialogue();
        else if (recordStorePage == RecordStorePageSignatureCreate)
            DrawRecordStoreSignatureCreation();
        else if (recordStorePage == RecordStorePageSigningEvent)
            DrawRecordStoreSigningEvent();
        else if (recordStorePage == RecordStorePageSigningResult)
            DrawRecordStoreSigningResult();

        if (recordStorePage == RecordStorePageFloor)
            DrawRecordStoreHallucinationDebugPanel();
        DrawRecordStoreHallucinationTransitionFlash();
    }

    private void BackFromRecordStorePage()
    {
        if (RecordStoreSigningEventIsModalPage()) return;
        if (recordStorePage == RecordStorePageAlbumPressing)
            recordStorePage = RecordStorePageCoverEditor;
        else if (recordStorePage == RecordStorePageCoverEditor)
            recordStorePage = RecordStorePageSongPicker;
        else if (recordStorePage == RecordStorePageSongPicker)
            recordStorePage = RecordStorePageOwner;
        else if (recordStorePage == RecordStorePageSales)
            recordStorePage = RecordStorePageOwner;
        else if (recordStorePage == RecordStorePageMarketing)
            recordStorePage = RecordStorePageOwner;
        else if (recordStorePage == RecordStorePageAlteredDialogue)
        {
            CancelRecordStoreAlteredDialogue();
            recordStorePage = RecordStorePageOwner;
        }
        else
            recordStorePage = RecordStorePageFloor;
        recordStoreOwnerNotice = "";
    }

    private void DrawRecordStoreOwnerHotspot()
    {
        var owner = RecordStorePlacementRect(3);
        var hotspot = new Rect(owner.x, owner.y, owner.width,
            owner.height * .82f);
        var hint = RecordStoreOwnerHintRect(owner);
        DrawRecordStoreOwnerEntryHint(hint, owner);

        var tooltip = SettingsText(
            "和唱片店老板交谈", "TALK TO THE RECORD STORE OWNER");
        UseHandCursor(hotspot);
        var clicked = UiButton(hotspot, new GUIContent("", tooltip),
            GUIStyle.none);
        UseHandCursor(hint);
        clicked |= UiButton(hint, new GUIContent("", tooltip),
            GUIStyle.none);
        if (!clicked) return;
        recordStoreOwnerShowingSales = false;
        recordStoreOwnerNotice = "";
        recordStorePage = RecordStorePageOwner;
    }

    private static Rect RecordStoreOwnerHintRect(Rect owner)
    {
        const float width = 310f;
        const float height = 112f;
        var x = Mathf.Clamp(owner.center.x - width * .5f,
            24f, 1180f - width - 24f);
        var y = Mathf.Max(72f, owner.y - height - 16f);
        return new Rect(Mathf.Round(x), Mathf.Round(y), width, height);
    }

    private void DrawRecordStoreOwnerEntryHint(Rect bubble, Rect owner)
    {
        GUI.color = new Color(.012f, .007f, .025f, .96f);
        GUI.DrawTexture(bubble, whiteTexture);
        GUI.color = new Color(1f, .34f, .62f, .96f);
        DrawOutline(bubble, 2f);

        var tailX = Mathf.Clamp(owner.center.x - 8f,
            bubble.x + 18f, bubble.xMax - 34f);
        GUI.DrawTexture(new Rect(tailX, bubble.yMax, 24f, 5f),
            whiteTexture);
        GUI.DrawTexture(new Rect(tailX + 5f, bubble.yMax + 5f, 18f, 5f),
            whiteTexture);
        GUI.DrawTexture(new Rect(tailX + 10f, bubble.yMax + 10f, 12f, 5f),
            whiteTexture);
        GUI.color = Color.white;

        var speaker = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            // Faux bold makes the pixel-font glyphs bleed into each other.
            fontStyle = FontStyle.Normal,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        speaker.normal.textColor = acid;
        var ownerBubbleName = Loc("story.record_store.owner.name");
        GUI.Label(new Rect(bubble.x + 16f, bubble.y + 8f,
                bubble.width - 32f, 20f), ownerBubbleName,
            FitSingleLineStyle(speaker, ownerBubbleName,
                bubble.width - 32f));

        var dialogue = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 16,
            // The pixel font has no real bold CJK face. Unity's synthetic
            // bold pass overlaps adjacent strokes and makes Chinese dialogue
            // look horizontally compressed in this compact bubble.
            fontStyle = FontStyle.Normal,
            wordWrap = true,
            clipping = TextClipping.Clip,
            // bodyStyle reserves 8 px on every side. Two dialogue lines only
            // have 53 px here, so inheriting that padding clips the glyphs.
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogue.normal.textColor = Color.white;
        GUI.Label(new Rect(bubble.x + 16f, bubble.y + 29f,
            bubble.width - 32f, 53f), RecordStoreOwnerGreeting(), dialogue);

        var prompt = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 11,
            // Faux bold makes the Chinese pixel glyphs overlap and look
            // clipped inside this narrow footer prompt.
            fontStyle = FontStyle.Normal,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        prompt.normal.textColor = beatIce;
        GUI.Label(new Rect(bubble.x + 16f, bubble.yMax - 31f,
                bubble.width - 32f, 22f),
            SettingsText("点击老板开始对话  ▶",
                "CLICK THE OWNER TO TALK  ▶"), prompt);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreOwnerMenu()
    {
        var alteredDialogueAvailable =
            RecordStoreAlteredDialogueOptionAvailable();
        var panel = alteredDialogueAvailable
            ? new Rect(74f, 424f, 1032f, 284f)
            : new Rect(74f, 486f, 1032f, 222f);
        DrawRecordStoreOverlayPanel(panel, beatRose);
        var speaker = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        speaker.normal.textColor = acid;
        var ownerMenuName = Loc("story.record_store.owner.name");
        GUI.Label(new Rect(panel.x + 28f, panel.y + 18f,
                panel.width - 56f, 24f), ownerMenuName,
            FitSingleLineStyle(speaker, ownerMenuName, panel.width - 56f));

        var dialogue = new GUIStyle(bodyStyle)
        {
            fontSize = 21,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        dialogue.normal.textColor = Color.white;
        var message = !string.IsNullOrEmpty(recordStoreOwnerNotice)
            ? recordStoreOwnerNotice
            : recordStoreOwnerShowingSales
                ? RecordStoreSalesReport()
                : RecordStoreOwnerGreeting();
        GUI.Label(new Rect(panel.x + 28f, panel.y + 48f,
            panel.width - 56f, 78f), message, dialogue);

        var newAlbum = new Rect(panel.x + 28f, panel.y + 145f,
            294f, 52f);
        var sales = new Rect(panel.x + 338f, panel.y + 145f,
            294f, 52f);
        var marketing = new Rect(panel.x + 648f, panel.y + 145f,
            294f, 52f);
        if (UiButton(newAlbum,
                SettingsText("我有新专辑", "I HAVE A NEW ALBUM"),
                buttonStyle))
        {
            var songs = LivehouseSongs();
            if (songs.Count < RecordStoreAlbumTrackCount)
            {
                recordStoreOwnerNotice = SettingsText(
                    "三首才凑一张。\n你现在还拿不出来。",
                    "THREE TRACKS MAKE A RECORD.\nYOU DON'T HAVE ENOUGH YET.");
            }
            else
            {
                recordStoreSelectedSongIds.Clear();
                recordStoreAlbumTitle = "";
                recordStoreSongPickerScroll = Vector2.zero;
                recordStorePage = RecordStorePageSongPicker;
            }
        }
        if (UiButton(sales,
                RecordStoreStatementIsUnread()
                    ? SettingsText("查看销售情况  ·  新账目",
                        "CHECK SALES  ·  NEW STATEMENT")
                    : SettingsText("查看销售情况", "CHECK SALES"),
                buttonStyle))
        {
            UpdateRecordStoreSales();
            MarkRecordStoreStatementRead();
            recordStoreOwnerNotice = "";
            recordStoreOwnerShowingSales = false;
            recordStoreSalesTab = 0;
            recordStoreSalesScroll = Vector2.zero;
            recordStorePage = RecordStorePageSales;
        }
        if (UiButton(marketing,
                SettingsText("进行营销活动", "RUN MARKETING"),
                buttonStyle))
        {
            recordStoreOwnerNotice = "";
            recordStoreMarketingTab = 0;
            recordStorePage = RecordStorePageMarketing;
        }
        if (!alteredDialogueAvailable) return;

        var alteredDialogue = new Rect(panel.x + 28f, panel.y + 207f,
            panel.width - 56f, 52f);
        GUI.color = new Color(.86f, .62f, 1f);
        var clicked = UiButton(alteredDialogue,
            SettingsText("跟老板聊几句", "TALK WITH THE OWNER"),
            buttonStyle);
        GUI.color = Color.white;
        if (clicked) BeginRecordStoreAlteredDialogue();
    }

    private string RecordStoreOwnerGreeting()
    {
        var latest = LatestRecordStoreAlbum();
        if (latest == null)
            return SettingsText("架子还空着。\n你要真有东西，就拿来。",
                "THE SHELVES ARE STILL EMPTY.\nBRING ME SOMETHING REAL.");
        var remaining = RecordStoreAlbumStock(latest);
        if (remaining == 0)
            return SettingsText("先说好。\n下次多印点。",
                "ONE THING.\nPRESS MORE COPIES NEXT TIME.");
        if (latest.sold <= 1)
            return SettingsText("你那几张还在。\n放心，没人抢。",
                "YOUR COPIES ARE STILL HERE.\nNO ONE'S FIGHTING OVER THEM.");
        if (latest.sold < 8)
            return SettingsText("还行。\n每天都有人翻两下。",
                "NOT BAD.\nSOMEONE FLIPS THROUGH THEM EVERY DAY.");
        if (remaining <= 5)
            return SettingsText("你那张快没了。\n要不要补货？",
                "YOUR RECORD IS ALMOST GONE.\nTHINK ABOUT A REPRESS.");
        return SettingsText("卖得比我想的快。\n架子上还剩一些。",
            "IT'S MOVING FASTER THAN I EXPECTED.\nA FEW ARE STILL ON THE SHELF.");
    }

    private string RecordStoreSalesReport()
    {
        var latest = LatestRecordStoreAlbum();
        if (latest == null)
            return SettingsText("你还一张都没放这儿。\n我拿什么给你看？",
                "YOU HAVEN'T PUT A SINGLE RECORD HERE.\nWHAT AM I SUPPOSED TO SHOW YOU?");
        var stock = RecordStoreAlbumStock(latest);
        return SettingsText(
            $"《{latest.title}》\n已售 {latest.sold} / {latest.pressed} · 库存 {stock}",
            $"{latest.title}\nSOLD {latest.sold} / {latest.pressed} · STOCK {stock}");
    }

    private RecordStoreAlbumData LatestRecordStoreAlbum()
    {
        if (recordStoreAlbumLedger == null ||
            recordStoreAlbumLedger.albums == null ||
            recordStoreAlbumLedger.albums.Count == 0) return null;
        return recordStoreAlbumLedger.albums[
            recordStoreAlbumLedger.albums.Count - 1];
    }

    private void UpdateRecordStoreSales()
    {
        if (recordStoreAlbumLedger == null ||
            recordStoreAlbumLedger.albums == null) return;
        var currentGameDay = economyGameClock.CurrentGameDay;
        var settlementEnd = RecordStoreCompletedWeekDay(currentGameDay);
        var settlementStart = Mathf.Clamp(
            recordStoreAlbumLedger.lastSettlementGameDay,
            0f, settlementEnd);
        if (settlementEnd <= settlementStart + .0001f) return;
        var completedWeeks = Mathf.Max(1, Mathf.FloorToInt(
            (settlementEnd - settlementStart) / RecordStoreWeekLengthDays +
            .9999f));
        var changed = false;
        var totalSoldNow = 0;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album == null || album.sold >= album.pressed) continue;
            var salesStart = Mathf.Max(settlementStart,
                Mathf.Clamp(album.releaseGameDay, 0f, settlementEnd));
            var elapsedDays = Mathf.Max(0f, settlementEnd - salesStart);
            if (elapsedDays <= 0f) continue;
            var quality = RecordStoreAlbumAverageScore(album.songIds);
            var daily = Mathf.Clamp(Mathf.RoundToInt(1f + quality / 32f +
                album.cohesion * 2f + fans / 700f), 1, 8);
            album.salesRemainder += RecordStoreAlbumSalesForPeriod(
                album, daily, salesStart, settlementEnd);
            var availableSales = Mathf.FloorToInt(
                album.salesRemainder + .0001f);
            if (availableSales <= 0)
            {
                changed = true;
                continue;
            }
            var previousSold = album.sold;
            album.sold = Mathf.Min(album.pressed,
                album.sold + availableSales);
            var soldNow = Mathf.Max(0, album.sold - previousSold);
            album.salesRemainder = album.sold >= album.pressed
                ? 0f
                : Mathf.Max(0f, album.salesRemainder - soldNow);
            if (soldNow > 0)
            {
                var income = soldNow * RecordStoreAlbumUnitPrice(album);
                album.weeklySold += soldNow;
                album.weeklyIncome += income;
                album.cumulativeIncome += income;
                totalSoldNow += soldNow;
            }
            changed = true;
        }
        if (recordStoreAlbumLedger.lastSettlementGameDay != settlementEnd)
        {
            recordStoreAlbumLedger.lastSettlementGameDay = settlementEnd;
            changed = true;
        }
        if (PruneSettledRecordStoreMarketingCampaigns(settlementEnd))
            changed = true;
        if (totalSoldNow > 0)
        {
            recordStoreAlbumLedger.statementUnread = true;
            recordStoreAlbumLedger.unvisitedSettlementWeeks += completedWeeks;
            recordStoreStatementNoticeUntil = Time.unscaledTime + 6f;
        }
        if (changed) SaveCareerProgress();
    }

    private void UpdateRecordStoreWeeklySettlement()
    {
        UpdateRecordStoreSigningEventUnlock();
        UpdateRecordStoreSales();
    }

    private static float RecordStoreCompletedWeekDay(float gameDay)
    {
        if (float.IsNaN(gameDay) || float.IsInfinity(gameDay)) return 0f;
        return Mathf.Floor(Mathf.Max(0f, gameDay) /
                           RecordStoreWeekLengthDays) *
               RecordStoreWeekLengthDays;
    }

    private bool RecordStoreStatementIsUnread()
    {
        return recordStoreAlbumLedger != null &&
               recordStoreAlbumLedger.statementUnread &&
               RecordStorePendingIncome() > 0;
    }

    private int RecordStorePendingIncome()
    {
        if (recordStoreAlbumLedger?.albums == null) return 0;
        var income = 0;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album != null) income += Mathf.Max(0, album.weeklyIncome);
        }
        return income;
    }

    private void MarkRecordStoreStatementRead()
    {
        if (recordStoreAlbumLedger == null ||
            !recordStoreAlbumLedger.statementUnread) return;
        recordStoreAlbumLedger.statementUnread = false;
        recordStoreAlbumLedger.unvisitedSettlementWeeks = 0;
        SaveCareerProgress();
    }

    private string RecordStoreLauncherTooltip()
    {
        if (!RecordStoreStatementIsUnread())
            return Loc("record_store.launcher.tooltip");
        return SettingsText(
            $"有新账目 · 待领取 ¥{RecordStorePendingIncome()}",
            $"NEW STATEMENT · ¥{RecordStorePendingIncome()} TO COLLECT");
    }

    private void DrawRecordStoreStatementNotice(Rect launcher)
    {
        if (Time.unscaledTime >= recordStoreStatementNoticeUntil) return;
        var notice = new Rect(launcher.x - 254f, launcher.y - 3f,
            244f, 68f);
        GUI.color = new Color(.018f, .012f, .031f, .96f);
        GUI.DrawTexture(notice, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(notice, 2f);
        var title = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = beatLavender;
        var body = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 12,
            wordWrap = true
        };
        body.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(notice.x + 12f, notice.y + 8f,
            notice.width - 24f, 18f), "AFTERBLUE", title);
        var threeWeeks = recordStoreAlbumLedger != null &&
                         recordStoreAlbumLedger.unvisitedSettlementWeeks >= 3;
        GUI.Label(new Rect(notice.x + 12f, notice.y + 28f,
            notice.width - 24f, 34f), threeWeeks
                ? SettingsText("你的钱还在我这。有空自己来拿。",
                    "YOUR MONEY'S STILL HERE. COME GET IT.")
                : SettingsText("这周的账出来了。有空过来拿钱。",
                    "THIS WEEK'S BOOKS ARE DONE. COME BY."), body);
        GUI.color = Color.white;
    }

    private static int RecordStoreAlbumStock(RecordStoreAlbumData album)
    {
        if (album == null) return 0;
        // Older saves could contain unlimited restocks. Collapse any excess
        // into the new per-album shelf capacity the first time it is read.
        album.pressed = Mathf.Clamp(album.pressed, album.sold,
            album.sold + RecordStoreAlbumMaxStock);
        return Mathf.Max(0, album.pressed - album.sold);
    }

    private static int RecordStoreAlbumRestockCount(RecordStoreAlbumData album)
    {
        return Mathf.Min(RecordStoreAlbumPressingCount,
            Mathf.Max(0, RecordStoreAlbumMaxStock -
                         RecordStoreAlbumStock(album)));
    }

    private static int RecordStoreAlbumRestockCost(RecordStoreAlbumData album)
    {
        var copies = RecordStoreAlbumRestockCount(album);
        return copies <= 0 ? 0 : Mathf.CeilToInt(
            RecordStoreAlbumPressingCost *
            (copies / (float)RecordStoreAlbumPressingCount));
    }

    private int RecordStoreAlbumUnitPrice(RecordStoreAlbumData album)
    {
        if (album == null) return 0;
        // Legacy saves deserialize salePrice as 0; keep the old flat price
        // for albums pressed before cohesion-tier pricing existed.
        return album.salePrice > 0 ? album.salePrice : RecordStoreAlbumSalePrice;
    }

    private void DrawRecordStoreSalesPage()
    {
        GUI.color = new Color(.004f, .003f, .013f, .94f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = Color.white;

        var albums = RecordStoreSalesAlbums();
        var weeklyIncome = 0;
        var weeklySold = 0;
        var cumulativeIncome = 0;
        var selling = 0;
        var soldOut = 0;
        for (var index = 0; index < albums.Count; index++)
        {
            var album = albums[index];
            weeklyIncome += Mathf.Max(0, album.weeklyIncome);
            weeklySold += Mathf.Max(0, album.weeklySold);
            cumulativeIncome += Mathf.Max(0, album.cumulativeIncome);
            if (RecordStoreAlbumStock(album) > 0) selling++;
            else soldOut++;
        }

        var heading = new GUIStyle(titleStyle)
        {
            fontSize = 31,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        heading.normal.textColor = Color.white;
        GUI.Label(new Rect(30f, 70f, 330f, 45f),
            SettingsText("销售情况", "SALES REPORT"), heading);

        var subtitle = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        subtitle.normal.textColor = beatLavender;
        GUI.Label(new Rect(30f, 111f, 390f, 24f), SettingsText(
            "这里是你已上架专辑的销售记录。",
            "SALES RECORDS FOR YOUR RECORDS ON THE SHELF."), subtitle);

        DrawRecordStoreSalesMetric(new Rect(420f, 77f, 220f, 68f),
            "¥", SettingsText("待领取收入", "TO COLLECT"),
            $"¥ {weeklyIncome}");
        DrawRecordStoreSalesMetric(new Rect(652f, 77f, 220f, 68f),
            "●", SettingsText("待结销量", "UNCLAIMED SALES"),
            SettingsText($"{weeklySold} 张", $"{weeklySold} COPIES"));
        DrawRecordStoreSalesMetric(new Rect(884f, 77f, 242f, 68f),
            "▥", SettingsText("累计收入", "TOTAL INCOME"),
            $"¥ {cumulativeIncome}");

        var sellingTab = new Rect(30f, 165f, 180f, 38f);
        var soldOutTab = new Rect(216f, 165f, 180f, 38f);
        if (DrawRecordStoreSalesTab(sellingTab,
                SettingsText($"正在销售 ({selling})", $"ON SALE ({selling})"),
                recordStoreSalesTab == 0))
        {
            recordStoreSalesTab = 0;
            recordStoreSalesScroll = Vector2.zero;
        }
        if (DrawRecordStoreSalesTab(soldOutTab,
                SettingsText($"已售罄 ({soldOut})", $"SOLD OUT ({soldOut})"),
                recordStoreSalesTab == 1))
        {
            recordStoreSalesTab = 1;
            recordStoreSalesScroll = Vector2.zero;
        }

        var sort = new Rect(936f, 165f, 190f, 38f);
        var sortLabels = new[]
        {
            SettingsText("按上架时间  ⌄", "DATE ADDED  ⌄"),
            SettingsText("按本周销量  ⌄", "WEEKLY SALES  ⌄"),
            SettingsText("按总销量  ⌄", "TOTAL SALES  ⌄")
        };
        GUI.color = new Color(.055f, .035f, .078f, .98f);
        GUI.DrawTexture(sort, whiteTexture);
        GUI.color = beatLavender;
        DrawLivehousePixelFrame(sort, 1f);
        GUI.color = Color.white;
        var sortStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        sortStyle.normal.textColor = beatLavender;
        UseHandCursor(sort);
        if (UiButton(sort, sortLabels[Mathf.Clamp(
                recordStoreSalesSortMode, 0, sortLabels.Length - 1)],
                sortStyle))
        {
            recordStoreSalesSortMode =
                (recordStoreSalesSortMode + 1) % sortLabels.Length;
            recordStoreSalesScroll = Vector2.zero;
        }

        var visibleAlbums = RecordStoreVisibleSalesAlbums(albums);
        var viewport = new Rect(30f, 218f, 1096f, 352f);
        var rows = Mathf.CeilToInt(visibleAlbums.Count / 4f);
        var content = new Rect(0f, 0f, viewport.width - 18f,
            Mathf.Max(viewport.height, rows * 344f));
        recordStoreSalesScroll = GUI.BeginScrollView(viewport,
            recordStoreSalesScroll, content, false, rows > 1);
        for (var index = 0; index < visibleAlbums.Count; index++)
        {
            var column = index % 4;
            var row = index / 4;
            DrawRecordStoreSalesAlbumCard(new Rect(column * 270f,
                row * 344f, 258f, 332f), visibleAlbums[index]);
        }
        if (visibleAlbums.Count == 0)
            DrawRecordStoreEmptySalesState(new Rect(0f, 36f,
                content.width, 220f));
        GUI.EndScrollView();

        DrawRecordStoreSalesFooter(weeklyIncome, weeklySold);
    }

    private void DrawRecordStoreSalesMetric(Rect rect, string icon,
        string label, string value)
    {
        GUI.color = new Color(.022f, .014f, .036f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.36f, .25f, .46f);
        DrawLivehousePixelFrame(rect, 1f);
        GUI.color = Color.white;
        var iconStyle = new GUIStyle(titleStyle)
        {
            fontSize = 25,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        iconStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 8f, rect.y + 10f, 46f, 46f),
            icon, iconStyle);
        var labelStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        labelStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 58f, rect.y + 7f,
            rect.width - 66f, 18f), label, labelStyle);
        var valueStyle = new GUIStyle(titleStyle)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        valueStyle.normal.textColor = beatRose;
        GUI.Label(new Rect(rect.x + 58f, rect.y + 27f,
            rect.width - 66f, 34f), value, valueStyle);
    }

    private bool DrawRecordStoreSalesTab(Rect rect, string label,
        bool selected)
    {
        GUI.color = selected ? beatRose : new Color(.055f, .035f, .078f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = selected
            ? new Color(.04f, .008f, .035f) : beatLavender;
        UseHandCursor(rect);
        return UiButton(rect, label, style);
    }

    private List<RecordStoreAlbumData> RecordStoreSalesAlbums()
    {
        var result = new List<RecordStoreAlbumData>();
        if (recordStoreAlbumLedger?.albums == null) return result;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album != null) result.Add(album);
        }
        return result;
    }

    private List<RecordStoreAlbumData> RecordStoreVisibleSalesAlbums(
        List<RecordStoreAlbumData> albums)
    {
        var result = new List<RecordStoreAlbumData>();
        for (var index = 0; index < albums.Count; index++)
        {
            var album = albums[index];
            var soldOut = RecordStoreAlbumStock(album) <= 0;
            if ((recordStoreSalesTab == 1) == soldOut) result.Add(album);
        }
        result.Sort((left, right) =>
        {
            if (recordStoreSalesSortMode == 1)
                return right.weeklySold.CompareTo(left.weeklySold);
            if (recordStoreSalesSortMode == 2)
                return right.sold.CompareTo(left.sold);
            return left.createdDaysLeft.CompareTo(right.createdDaysLeft);
        });
        return result;
    }

    private void DrawRecordStoreEmptySalesState(Rect rect)
    {
        GUI.color = new Color(.018f, .012f, .031f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.24f, .17f, .31f);
        DrawLivehousePixelFrame(rect, 1f);
        GUI.color = Color.white;
        var style = new GUIStyle(bodyStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        style.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 30f, rect.y + 30f,
            rect.width - 60f, rect.height - 60f),
            recordStoreSalesTab == 0
                ? SettingsText("货架还是空的。\n先做一张专辑放进来。",
                    "THE SHELVES ARE EMPTY.\nPUT A RECORD HERE FIRST.")
                : SettingsText("暂时没有售罄的专辑。",
                    "NO SOLD-OUT RECORDS YET."), style);
    }

    private void DrawRecordStoreSalesAlbumCard(Rect rect,
        RecordStoreAlbumData album)
    {
        var stock = RecordStoreAlbumStock(album);
        GUI.color = new Color(.016f, .011f, .028f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = stock <= 0 ? new Color(.34f, .23f, .38f) :
            new Color(.32f, .23f, .43f);
        DrawLivehousePixelFrame(rect, 1f);
        GUI.color = Color.white;

        var cover = new Rect(rect.x + 10f, rect.y + 10f,
            rect.width - 20f, 166f);
        if (!DrawRecordStoreAlbumCover(cover, album))
        {
            GUI.color = new Color(.065f, .04f, .085f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = Color.white;
        }

        var titleStyleLocal = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(),
            wordWrap = false
        };
        titleStyleLocal.normal.textColor = Color.white;
        GUI.Label(new Rect(rect.x + 11f, rect.y + 179f,
            rect.width - 22f, 25f), album.title, titleStyleLocal);

        var detailStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        detailStyle.normal.textColor = beatLavender;
        var unitPrice = RecordStoreAlbumUnitPrice(album);
        GUI.Label(new Rect(rect.x + 11f, rect.y + 203f,
            rect.width - 22f, 18f), SettingsText(
            $"待结销量  {album.weeklySold} 张     单价 ¥{unitPrice}",
            $"UNCLAIMED  {album.weeklySold}     ¥{unitPrice} EACH"),
            detailStyle);
        GUI.Label(new Rect(rect.x + 11f, rect.y + 222f,
            rect.width - 22f, 18f), SettingsText(
            $"总销量  {album.sold} 张     库存  {stock} 张",
            $"TOTAL  {album.sold}     STOCK  {stock}"), detailStyle);

        var track = new Rect(rect.x + 11f, rect.y + 246f,
            rect.width - 22f, 8f);
        GUI.color = new Color(.15f, .10f, .19f);
        GUI.DrawTexture(track, whiteTexture);
        if (stock > 0)
        {
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(track.x, track.y,
                track.width * Mathf.Clamp01(
                    stock / (float)RecordStoreAlbumMaxStock),
                track.height), whiteTexture);
        }
        GUI.color = Color.white;

        var incomeStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        incomeStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 11f, rect.y + 259f,
            110f, 24f), SettingsText("待领取收入", "TO COLLECT"),
            incomeStyle);
        var amountStyle = new GUIStyle(titleStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            padding = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        amountStyle.normal.textColor = beatRose;
        GUI.Label(new Rect(rect.x + 118f, rect.y + 258f,
            rect.width - 129f, 25f), $"¥ {album.weeklyIncome}", amountStyle);

        var restock = new Rect(rect.x + 11f, rect.y + 288f,
            rect.width - 22f, 34f);
        var restockCount = RecordStoreAlbumRestockCount(album);
        var restockCost = RecordStoreAlbumRestockCost(album);
        var restockLabel = restockCount <= 0
            ? SettingsText("库存已满 · 40 / 40", "STOCK FULL · 40 / 40")
            : SettingsText(
                $"补货 {restockCount} 张 · ¥{restockCost}",
                $"RESTOCK {restockCount} · ¥{restockCost}");
        var restockLabelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(),
            margin = new RectOffset(),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        restockLabelStyle.normal.textColor = Color.white;
        var enabled = GUI.enabled;
        GUI.enabled = enabled && restockCount > 0 && cash >= restockCost;
        // Draw the button surface and its label separately. The shared button
        // skin reserves 24 pixels of vertical padding, which compresses this
        // compact 34-pixel control and makes CJK glyphs overlap.
        var restockClicked = UiButton(restock, GUIContent.none, buttonStyle);
        GUI.Label(restock, restockLabel, restockLabelStyle);
        if (restockClicked)
            RestockRecordStoreAlbum(album);
        GUI.enabled = enabled;
    }

    private bool DrawRecordStoreAlbumCover(Rect rect,
        RecordStoreAlbumData album)
    {
        if (album == null) return false;
        if (album.cover == null)
        {
            var firstSong = album.songIds != null && album.songIds.Length > 0
                ? FindMusicFile(album.songIds[0]) : null;
            return DrawMusicFileAlbumCover(rect, firstSong);
        }
        if (Event.current.type != EventType.Repaint) return true;
        try
        {
            var texture = CoverService().Get(album.cover,
                MusicLibraryDirectory(), !suppressCareerSaveForTitleReload);
            if (texture == null) return false;
            GUI.color = Color.white;
            var side = Mathf.Min(rect.width, rect.height);
            var square = new Rect(rect.center.x - side * .5f,
                rect.center.y - side * .5f, side, side);
            GUI.DrawTexture(square, texture, ScaleMode.ScaleToFit, false);
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Record-store sales cover unavailable: " +
                             exception.Message);
            var firstSong = album.songIds != null && album.songIds.Length > 0
                ? FindMusicFile(album.songIds[0]) : null;
            return DrawMusicFileAlbumCover(rect, firstSong);
        }
    }

    private void RestockRecordStoreAlbum(RecordStoreAlbumData album)
    {
        if (album == null) return;
        var count = RecordStoreAlbumRestockCount(album);
        var cost = RecordStoreAlbumRestockCost(album);
        if (count <= 0 || cash < cost) return;
        cash -= cost;
        album.pressed += count;
        album.salesRemainder = 0f;
        // Sold-out albums cannot host customers. Do not replay their old,
        // unshown sales after the player presses a new batch.
        album.customerSalesVisualized = Mathf.Max(
            album.customerSalesVisualized, album.sold);
        status = SettingsText($"《{album.title}》已补货 {count} 张 · 库存上限 40",
            $"{album.title} RESTOCKED: {count} · MAX STOCK 40");
        PlayReleaseSfx(releaseTickClip, .94f, .34f);
        SaveCareerProgress();
    }

    private void DrawRecordStoreSalesFooter(int weeklyIncome, int weeklySold)
    {
        var panel = new Rect(30f, 584f, 1096f, 146f);
        DrawRecordStoreOverlayPanel(panel, new Color(.27f, .19f, .35f));
        var portrait = RecordStoreSalesOwnerPortraitRect(panel);
        if (recordStoreOwnerIdleTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(portrait, recordStoreOwnerIdleTexture,
                new Rect(.025f, .18f, .20f, .65f), true);
        }
        var owner = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        owner.normal.textColor = beatLavender;
        GUI.Label(RecordStoreSalesOwnerNameRect(panel),
            SettingsText("老板", "OWNER"), owner);
        var quote = new GUIStyle(bodyStyle)
        {
            fontSize = 15,
            wordWrap = true
        };
        quote.normal.textColor = Color.white;
        GUI.Label(RecordStoreSalesOwnerQuoteRect(panel),
            RecordStoreSalesOwnerQuote(weeklySold), quote);

        var collect = new Rect(panel.xMax - 280f, panel.y + 20f,
            250f, 104f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && weeklyIncome > 0;
        if (DrawRecordStorePrimaryButton(collect, weeklyIncome > 0
                ? SettingsText($"收取待领取收入\n¥ {weeklyIncome}",
                    $"COLLECT INCOME\n¥ {weeklyIncome}")
                : SettingsText("暂无可领取收入", "NO INCOME TO COLLECT")))
            CollectRecordStoreIncome();
        GUI.enabled = enabled;
    }

    private static Rect RecordStoreSalesOwnerPortraitRect(Rect panel) =>
        new Rect(panel.x + 18f, panel.y - 11f, 83f, 146f);

    private static Rect RecordStoreSalesOwnerNameRect(Rect panel) =>
        new Rect(panel.x + 150f, panel.y + 24f, 478f, 18f);

    private static Rect RecordStoreSalesOwnerQuoteRect(Rect panel) =>
        new Rect(panel.x + 150f, panel.y + 49f, 583f, 70f);

    private string RecordStoreSalesOwnerQuote(int weeklySold)
    {
        if (recordStoreAlbumLedger?.albums == null ||
            recordStoreAlbumLedger.albums.Count == 0)
            return SettingsText("“架子空着的时候，账也最好算。”",
                "\"EMPTY SHELVES MAKE EASY ACCOUNTING.\"");
        if (weeklySold <= 0)
            return SettingsText("“这周很安静。再等等，别急着乱动。”",
                "\"QUIET WEEK. WAIT IT OUT. DON'T PANIC.\"");
        if (weeklySold < 6)
            return SettingsText("“有人在买。别急着把钱全花了。”",
                "\"PEOPLE ARE BUYING. DON'T SPEND IT ALL YET.\"");
        if (weeklySold < 15)
            return SettingsText("“这周还不错。继续做吧，说不定下次更好。”",
                "\"GOOD WEEK. KEEP GOING; THE NEXT ONE MAY DO BETTER.\"");
        return SettingsText("“架子补得勤一点。你这次是真的卖得动。”",
            "\"KEEP THE SHELF STOCKED. THIS ONE'S REALLY MOVING.\"");
    }

    private void CollectRecordStoreIncome()
    {
        if (recordStoreAlbumLedger?.albums == null) return;
        var income = 0;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album == null) continue;
            income += Mathf.Max(0, album.weeklyIncome);
            album.weeklyIncome = 0;
            album.weeklySold = 0;
        }
        if (income <= 0) return;
        cash += income;
        recordStoreAlbumLedger.statementUnread = false;
        recordStoreAlbumLedger.unvisitedSettlementWeeks = 0;
        status = SettingsText($"已收取唱片销售收入 ¥{income}",
            $"COLLECTED RECORD SALES: ¥{income}");
        PlayReleaseSfx(releaseRevealClip, .97f, .56f);
        SaveCareerProgress();
    }

    private void DrawRecordStoreSongPicker()
    {
        recordStoreHoveredSong = null;
        // Keep the shop itself visible behind the album-making UI.  The old
        // near-opaque black wash made this page feel detached from the record
        // store; this purple-black grade preserves the shelves and warm lamps
        // while leaving enough contrast for the song cards and copy.
        GUI.color = new Color(.018f, .006f, .035f, .70f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .055f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 118f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(titleStyle)
        {
            fontSize = 32,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Overflow,
            padding = new RectOffset(0, 0, 0, 0)
        };
        title.normal.textColor = Color.white;
        GUI.BeginGroup(new Rect(116f, 78f, 520f, 72f));
        GUI.Label(new Rect(0f, 0f, 520f, 72f),
            SettingsText("制作新专辑", "MAKE A NEW ALBUM"), title);
        GUI.EndGroup();

        var instruction = new GUIStyle(bodyStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        instruction.normal.textColor = beatLavender;
        GUI.Label(new Rect(118f, 148f, 455f, 32f),
            SettingsText("选择 3 首已经发布的歌曲，制作你的实体专辑。",
                "CHOOSE 3 RELEASED SONGS FOR YOUR PHYSICAL ALBUM."),
            instruction);
        DrawRecordStorePreferenceBadge();

        DrawRecordStorePickerControls();

        var songs = RecordStoreFilteredSongs();
        var viewport = new Rect(116f, 242f, 708f, 354f);
        var rows = Mathf.CeilToInt(songs.Count / 4f);
        var content = new Rect(0f, 0f, viewport.width - 18f,
            Mathf.Max(viewport.height, rows * 176f));
        recordStoreSongPickerScroll = GUI.BeginScrollView(viewport,
            recordStoreSongPickerScroll, content);
        for (var index = 0; index < songs.Count; index++)
        {
            var column = index % 4;
            var row = index / 4;
            DrawRecordStoreSongCard(new Rect(column * 174f,
                row * 176f, 160f, 162f), songs[index]);
        }
        GUI.EndScrollView();

        DrawRecordStoreSelectedSidebar();
        DrawRecordStorePickerOwnerComment();

        var next = new Rect(866f, 624f, 284f, 102f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && recordStoreSelectedSongIds.Count == 3 &&
                      !RecordStoreSelectionMatchesExistingAlbum();
        if (DrawRecordStorePrimaryButton(next,
                SettingsText("下一步  →", "NEXT  →")))
        {
            recordStoreAlbumTitle = "";
            BeginRecordStoreCoverEditor();
            recordStorePage = RecordStorePageCoverEditor;
        }
        GUI.enabled = enabled;
        DrawRecordStoreSongVibeHover();
    }

    private void DrawRecordStorePreferenceBadge()
    {
        // Reference-inspired shop recommendation: a small hanging-card
        // composition with a record, neon genre strip, and the owner's note.
        var rect = new Rect(574f, 76f, 250f, 102f);
        GUI.color = new Color(.026f, .012f, .043f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.32f, .22f, .42f, .92f);
        DrawLivehousePixelFrame(rect, 1f);

        var kicker = new Rect(rect.x + 12f, rect.y + 7f, 112f, 18f);
        GUI.color = new Color(.13f, .065f, .17f, .98f);
        GUI.DrawTexture(kicker, whiteTexture);
        GUI.color = Color.white;
        var kickerStyle = new GUIStyle(smallStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(6, 2, 0, 0)
        };
        kickerStyle.normal.textColor = beatLavender;
        GUI.Label(kicker, SettingsText("唱片店偏好", "STORE PREFERS"),
            kickerStyle);

        var strip = new Rect(rect.x + 12f, rect.y + 28f,
            rect.width - 24f, 31f);
        GUI.color = beatRose;
        GUI.DrawTexture(strip, whiteTexture);

        var disc = new Rect(strip.x + 5f, strip.y + 3f, 25f, 25f);
        if (recordStoreLauncherIconTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(disc, recordStoreLauncherIconTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUI.color = new Color(.055f, .018f, .070f, 1f);
            GUI.DrawTexture(disc, whiteTexture);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(disc.center.x - 3f,
                disc.center.y - 3f, 6f, 6f), whiteTexture);
        }

        var genreStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        genreStyle.normal.textColor = new Color(.055f, .015f, .065f);
        GUI.color = Color.white;
        GUI.Label(new Rect(strip.x + 36f, strip.y, strip.width - 40f,
            strip.height), "BOOM BAP · JAZZ · HIP-HOP", genreStyle);

        var quoteStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        quoteStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 65f,
                rect.width - 28f, 16f),
            SettingsText("“我们一直在找这种有灵魂的声音。”",
                "\"WE'RE ALWAYS LOOKING FOR SOUNDS WITH SOUL.\""),
            quoteStyle);
        var ownerStyle = new GUIStyle(kickerStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 8,
            padding = new RectOffset(0, 0, 0, 0)
        };
        ownerStyle.normal.textColor = new Color(.61f, .46f, .70f);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 82f,
                rect.width - 28f, 13f),
            SettingsText("— 店长", "— OWNER"), ownerStyle);
        GUI.color = Color.white;
    }

    private void DrawRecordStorePickerControls()
    {
        var labels = new[]
        {
            SettingsText("全部歌曲", "ALL SONGS"),
            SettingsText("按风格 ⌄", "BY STYLE ⌄"),
            SettingsText("按评分 ⌄", "BY SCORE ⌄")
        };
        for (var index = 0; index < labels.Length; index++)
        {
            var rect = new Rect(118f + index * 124f, 190f, 122f, 40f);
            var active = recordStoreSongSortMode == index;
            GUI.color = active ? beatRose : new Color(.055f, .035f, .075f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            var style = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = active ? new Color(.04f, .01f, .04f) :
                beatLavender;
            if (UiButton(rect, labels[index], style))
            {
                recordStoreSongSortMode = index;
                recordStoreSongPickerScroll = Vector2.zero;
            }
        }

        var searchRect = new Rect(636f, 190f, 188f, 40f);
        GUI.color = new Color(.025f, .016f, .041f, .98f);
        GUI.DrawTexture(searchRect, whiteTexture);
        GUI.color = new Color(.34f, .26f, .43f);
        DrawLivehousePixelFrame(searchRect, 1f);
        GUI.color = Color.white;
        var searchStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(34, 8, 0, 0)
        };
        searchStyle.normal.textColor = Color.white;
        searchStyle.normal.background = null;
        searchStyle.hover.background = null;
        searchStyle.active.background = null;
        searchStyle.focused.background = null;
        recordStoreSongSearch = GUI.TextField(searchRect,
            recordStoreSongSearch ?? "", 32, searchStyle);
        var searchIcon = new GUIStyle(titleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        searchIcon.normal.textColor = beatLavender;
        GUI.Label(new Rect(searchRect.x + 7f, searchRect.y + 6f,
            26f, 28f), "⌕", searchIcon);
        if (string.IsNullOrEmpty(recordStoreSongSearch))
        {
            var placeholder = new GUIStyle(searchStyle);
            placeholder.normal.textColor = new Color(.54f, .43f, .64f);
            GUI.Label(searchRect,
                SettingsText("搜索歌曲…", "SEARCH SONGS…"), placeholder);
        }
    }

    private List<MusicFileData> RecordStoreFilteredSongs()
    {
        var source = LivehouseSongs();
        var result = new List<MusicFileData>();
        var query = (recordStoreSongSearch ?? "").Trim();
        for (var index = 0; index < source.Count; index++)
        {
            var song = source[index];
            if (song == null) continue;
            if (!string.IsNullOrEmpty(query))
            {
                var haystack = (song.displayName ?? "") + " " +
                    string.Join(" ", song.tags ?? new List<string>());
                if (haystack.IndexOf(query,
                        StringComparison.OrdinalIgnoreCase) < 0) continue;
            }
            result.Add(song);
        }
        if (recordStoreSongSortMode == 1)
            result.Sort((a, b) => string.Compare(
                RecordStoreSongGenre(a), RecordStoreSongGenre(b),
                StringComparison.OrdinalIgnoreCase));
        else if (recordStoreSongSortMode == 2)
            result.Sort((a, b) => RecordStoreSongScore(b).CompareTo(
                RecordStoreSongScore(a)));
        return result;
    }

    private void DrawRecordStoreSelectedSidebar()
    {
        var panel = new Rect(850f, 100f, 300f, 496f);
        DrawRecordStoreOverlayPanel(panel, new Color(.25f, .19f, .34f));
        var heading = new GUIStyle(titleStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleLeft
        };
        heading.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 12f, 150f, 38f),
            SettingsText("已选择", "SELECTED"), heading);
        var count = new GUIStyle(heading)
        {
            alignment = TextAnchor.MiddleRight
        };
        count.normal.textColor = beatRose;
        GUI.Label(new Rect(panel.x + 180f, panel.y + 12f, 94f, 38f),
            $"{recordStoreSelectedSongIds.Count} / 3", count);

        for (var index = 0; index < RecordStoreAlbumTrackCount; index++)
            DrawRecordStoreSelectedSongRow(new Rect(panel.x + 18f,
                panel.y + 62f + index * 92f, panel.width - 36f, 78f),
                index);

        GUI.color = new Color(.30f, .23f, .38f);
        GUI.DrawTexture(new Rect(panel.x + 20f, panel.y + 346f,
            panel.width - 40f, 1f), whiteTexture);
        GUI.color = Color.white;
        var sub = new GUIStyle(heading) { fontSize = 15 };
        sub.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 360f,
                panel.width - 40f, 28f),
            SettingsText("专辑感觉", "ALBUM FEEL"), sub);
        var feel = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft
        };
        feel.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 397f,
            panel.width - 40f, 76f), RecordStoreSelectionQuote(), feel);
    }

    private void DrawRecordStoreSelectedSongRow(Rect rect, int index)
    {
        var song = index < recordStoreSelectedSongIds.Count
            ? FindMusicFile(recordStoreSelectedSongIds[index]) : null;
        GUI.color = song == null ? new Color(.025f, .018f, .040f, .82f) :
            new Color(.065f, .042f, .082f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = song == null ? new Color(.18f, .14f, .23f) :
            new Color(.28f, .20f, .35f);
        DrawLivehousePixelFrame(rect, 1f);
        GUI.color = Color.white;
        var cover = new Rect(rect.x + 8f, rect.y + 8f, 62f, 62f);
        if (song != null)
            DrawMusicFileAlbumCover(cover, song);
        else
        {
            GUI.color = new Color(.04f, .028f, .055f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = Color.white;
        }
        var name = song == null ? "________" : song.displayName;
        var genre = song == null ? "—" : RecordStoreSongGenreLabel(song);
        var indexStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        indexStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(rect.x + 80f, rect.y + 11f, 28f, 36f),
            $"0{index + 1}", indexStyle);

        // bodyStyle carries vertical padding. In this compact row that left
        // only a single partial line for wrapped titles, making the song name
        // look as if another layer was covering it. Give the title its own
        // padding-free column and shrink unusually long names to two lines.
        var nameRect = new Rect(rect.x + 111f, rect.y + 9f,
            rect.width - 151f, 36f);
        var nameStyle = new GUIStyle(indexStyle)
        {
            wordWrap = true,
            clipping = TextClipping.Clip
        };
        var nameContent = new GUIContent(name);
        const int minimumSelectedNameFontSize = 9;
        while (nameStyle.fontSize > minimumSelectedNameFontSize &&
               nameStyle.CalcHeight(nameContent, nameRect.width) >
               nameRect.height)
            nameStyle.fontSize--;
        GUI.Label(nameRect, nameContent, nameStyle);
        var genreStyle = new GUIStyle(smallStyle) { fontSize = 10 };
        genreStyle.padding = new RectOffset(0, 0, 0, 0);
        genreStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(rect.x + 80f, rect.y + 47f,
            rect.width - 112f, 22f), genre, genreStyle);
        if (song == null) return;
        var remove = new Rect(rect.xMax - 32f, rect.y + 22f, 24f, 32f);
        var removeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 21,
            alignment = TextAnchor.MiddleCenter
        };
        removeStyle.normal.textColor = beatLavender;
        if (UiButton(remove, "×", removeStyle))
        {
            recordStoreSelectedSongIds.RemoveAt(index);
            PlayReleaseSfx(releaseTickClip, .82f, .20f);
        }
    }

    private void DrawRecordStorePickerOwnerComment()
    {
        var panel = new Rect(26f, 616f, 808f, 110f);
        DrawRecordStoreOverlayPanel(panel, new Color(.27f, .20f, .35f));
        if (recordStoreOwnerIdleTexture != null)
        {
            GUI.color = Color.white;
            // Keep the same 160:282 aspect ratio used by the in-store NPC.
            // The previous square destination made the portrait look short
            // and unnaturally wide.
            GUI.DrawTextureWithTexCoords(new Rect(panel.x + 46f,
                panel.y - 28f, 78f, 138f), recordStoreOwnerIdleTexture,
                new Rect(.025f, .18f, .20f, .65f), true);
        }
        var owner = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        owner.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 150f, panel.y + 22f, 500f, 20f),
            SettingsText("老板", "OWNER"), owner);
        var quote = new GUIStyle(bodyStyle)
        {
            fontSize = 16,
            wordWrap = true
        };
        quote.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 150f, panel.y + 49f,
            panel.width - 174f, 50f), RecordStoreSelectionQuote(), quote);
    }

    private string RecordStoreSelectionQuote()
    {
        if (recordStoreSelectedSongIds.Count < 2)
            return SettingsText("“先挑满三首。”", "\"PICK THREE TRACKS.\"");
        if (RecordStoreSelectionMatchesExistingAlbum())
            return SettingsText("“这三首不是刚做过一张吗？换一首。”",
                "\"DIDN'T YOU JUST MAKE THIS RECORD? SWAP ONE.\"");
        return RecordStoreSelectionOwnerComment();
    }

    private bool DrawRecordStorePrimaryButton(Rect rect, string label)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        GUI.color = GUI.enabled
            ? hovered ? new Color(1f, .38f, .72f) : beatRose
            : new Color(.24f, .17f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(titleStyle)
        {
            fontSize = 23,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = GUI.enabled
            ? new Color(.045f, .01f, .04f) : new Color(.48f, .42f, .50f);
        if (GUI.enabled) UseHandCursor(rect);
        return UiButton(rect, label, style);
    }

    private void DrawRecordStoreSongCard(Rect rect, MusicFileData song)
    {
        if (song == null) return;
        var selectedIndex = recordStoreSelectedSongIds.IndexOf(song.id);
        var selected = selectedIndex >= 0;
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = selected ? new Color(.11f, .035f, .13f, .98f) :
            hovered ? new Color(.065f, .040f, .085f, .98f) :
            new Color(.022f, .016f, .036f, .97f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = selected ? beatRose : new Color(.32f, .27f, .40f);
        DrawLivehousePixelFrame(rect, selected ? 3f : 1f);
        GUI.color = Color.white;
        var cover = new Rect(rect.x + 8f, rect.y + 8f,
            rect.width - 16f, 102f);
        if (!DrawMusicFileAlbumCover(cover, song))
        {
            GUI.color = new Color(.08f, .05f, .11f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = Color.white;
        }
        var nameStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Overflow,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        nameStyle.normal.textColor = Color.white;
        GUI.BeginGroup(new Rect(rect.x + 9f, rect.y + 111f,
            rect.width - 18f, 27f));
        GUI.Label(new Rect(0f, 0f, rect.width - 18f, 27f),
            song.displayName, nameStyle);
        GUI.EndGroup();
        var infoStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            wordWrap = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            // smallStyle inherits the body style's 8 px vertical padding.
            // This row is only 18 px tall, so that padding clipped the lower
            // half of genre names such as HYPERPOP.
            padding = new RectOffset(0, 0, 0, 0)
        };
        infoStyle.normal.textColor = beatLavender;
        var genre = RecordStoreSongGenreLabel(song);
        // The joined tags can exceed the card width at 10 px; shrink to fit
        // instead of clipping mid-word, and expose the full text on hover.
        const int minimumGenreFontSize = 7;
        var genreRect = new Rect(rect.x + 9f, rect.y + 139f,
            rect.width - 50f, 18f);
        var genreContent = new GUIContent(genre);
        while (infoStyle.fontSize > minimumGenreFontSize &&
               infoStyle.CalcSize(genreContent).x > genreRect.width)
            infoStyle.fontSize--;
        GUI.Label(genreRect, genreContent, infoStyle);
        var scoreStyle = new GUIStyle(nameStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 15
        };
        scoreStyle.normal.textColor = beatRose;
        GUI.Label(new Rect(rect.x + rect.width - 48f, rect.y + 137f,
            38f, 21f), RecordStoreSongGrade(song), scoreStyle);
        if (selected)
        {
            var badge = new Rect(rect.x + rect.width - 34f,
                rect.y + 8f, 24f, 24f);
            GUI.color = beatRose;
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(badge, "✓", tagStyle);
        }
        if (hovered) recordStoreHoveredSong = song;
        UseHandCursor(rect);
        if (!UiButton(rect, GUIContent.none, GUIStyle.none)) return;
        if (selected)
            recordStoreSelectedSongIds.RemoveAt(selectedIndex);
        else if (recordStoreSelectedSongIds.Count < RecordStoreAlbumTrackCount)
            recordStoreSelectedSongIds.Add(song.id);
        PlayReleaseSfx(releaseTickClip, selected ? .82f : .96f, .22f);
    }

    private void DrawRecordStoreSongVibeHover()
    {
        var song = recordStoreHoveredSong;
        if (song == null) return;
        if (!song.vibeManualOverride && !song.vibeAutoGenerated)
            VibeProfileResolver.RebuildMaterialVibe(song);
        var profile = song.vibeProfile;

        var popup = new Rect(Event.current.mousePosition.x + 14f,
            Event.current.mousePosition.y + 14f, 292f,
            profile == null ? 112f : 208f);
        const float edge = 10f;
        if (popup.xMax > 1180f - edge)
            popup.x = Event.current.mousePosition.x - popup.width - 14f;
        if (popup.yMax > 760f - edge)
            popup.y = Event.current.mousePosition.y - popup.height - 14f;
        popup.x = Mathf.Clamp(popup.x, edge, 1180f - popup.width - edge);
        popup.y = Mathf.Clamp(popup.y, 62f, 760f - popup.height - edge);

        DrawRecordStoreOverlayPanel(popup, beatRose);
        var titleStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        titleStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(popup.x + 12f, popup.y + 8f,
            popup.width - 24f, 22f), song.displayName, titleStyle);

        var metaStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        metaStyle.normal.textColor = beatLavender;
        var style = profile == null
            ? SettingsText("未定型", "UNDEFINED")
            : SongGenreResolver.HeaderLabel(
                SongGenreResolver.Resolve(profile), UsesEnglishContent());
        GUI.Label(new Rect(popup.x + 12f, popup.y + 33f,
                popup.width - 24f, 18f),
            SettingsText("风格 · ", "STYLE · ") + style, metaStyle);

        if (profile == null)
        {
            GUI.Label(new Rect(popup.x + 12f, popup.y + 59f,
                    popup.width - 24f, 20f),
                SettingsText("暂无 Vibe 数据", "NO VIBE DATA"), metaStyle);
            return;
        }

        GUI.Label(new Rect(popup.x + 12f, popup.y + 56f,
            popup.width - 24f, 17f), "VIBE", metaStyle);
        var top = StoreDesktopTopVibeIndices(profile);
        for (var rank = 0; rank < top.Length; rank++)
        {
            var value = Mathf.Clamp(
                StoreDesktopVibeValue(profile, top[rank]), 0f, 100f);
            var row = new Rect(popup.x + 12f,
                popup.y + 78f + rank * 31f, popup.width - 24f, 25f);
            GUI.color = new Color(.15f, .10f, .21f, .98f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = rank == 0
                ? new Color(.82f, .20f, .55f, .92f)
                : new Color(.48f, .28f, .66f, .90f);
            GUI.DrawTexture(new Rect(row.x + 1f, row.y + 1f,
                Mathf.Max(0f, (row.width - 2f) * value / 100f),
                row.height - 2f), whiteTexture);
            GUI.color = new Color(.48f, .38f, .60f);
            DrawLivehousePixelFrame(row, 1f);
            GUI.color = Color.white;
            var scoreStyle = new GUIStyle(metaStyle)
            {
                alignment = TextAnchor.MiddleRight
            };
            metaStyle.normal.textColor = Color.white;
            scoreStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(row.x + 8f, row.y,
                row.width - 72f, row.height),
                StoreDesktopVibeLabel(top[rank]), metaStyle);
            GUI.Label(new Rect(row.x, row.y,
                row.width - 8f, row.height),
                $"{Mathf.RoundToInt(value)}/100", scoreStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordStoreAlbumPressing()
    {
        EnsureRecordStorePressFonts();
        var englishContent = UsesEnglishContent();
        // Pixel Operator gives headings and metrics the authored game-like
        // display face. Noto Sans CJK stays on body copy and all Chinese UI
        // so mixed-language song titles never fall back glyph by glyph.
        var displayFont = englishContent && recordStorePressPixelFont != null
            ? recordStorePressPixelFont : recordStorePressBodyFont;
        var displayBoldFont = englishContent &&
                              recordStorePressPixelBoldFont != null
            ? recordStorePressPixelBoldFont : recordStorePressBodyFont;
        var metricFont = recordStorePressPixelBoldFont != null
            ? recordStorePressPixelBoldFont : displayBoldFont;
        var copyFont = recordStorePressBodyFont != null
            ? recordStorePressBodyFont : bodyStyle.font;

        // Final check is intentionally wider than the editor screens: the
        // cover remains the visual anchor on the left, while track details,
        // appraisal and the owner's verdict get distinct blocks on the right.
        var panel = new Rect(44f, 76f, 1092f, 650f);
        DrawRecordStoreOverlayPanel(panel, beatRose);
        var titleStyleLocal = new GUIStyle(titleStyle)
        {
            font = displayBoldFont,
            fontSize = 29,
            fontStyle = englishContent ? FontStyle.Normal : FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        titleStyleLocal.normal.textColor = new Color(.94f, 1f, .70f);
        GUI.Label(new Rect(panel.x + 32f, panel.y + 16f, 560f, 40f),
            SettingsText("准备压片", "READY FOR PRESSING"),
            titleStyleLocal);
        var eyebrowStyle = new GUIStyle(smallStyle)
        {
            font = displayFont,
            fontSize = 10,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        eyebrowStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 55f, 400f, 20f),
            SettingsText("发行前最终确认", "FINAL CHECK BEFORE RELEASE"),
            eyebrowStyle);

        var complete = recordStoreSelectedSongIds.Count >=
                       RecordStoreAlbumTrackCount;
        var evaluation = complete ? RecordStoreSelectionCohesion() : null;
        RecordStoreAlbumProfile preview = null;
        if (complete)
        {
            var previewSongs = new List<MusicFileData>();
            foreach (var songId in recordStoreSelectedSongIds)
                previewSongs.Add(FindMusicFile(songId));
            preview = RecordStoreAlbumAnalyzer.Analyze(
                recordStoreAlbumTitle, previewSongs, evaluation);
        }

        // Album identity / cover column.
        var cover = new Rect(panel.x + 34f, panel.y + 104f, 272f, 272f);
        var customCover = RecordStoreCoverPreview();
        if (customCover != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(cover, customCover, ScaleMode.ScaleToFit, false);
        }
        else
        {
            GUI.color = new Color(.07f, .04f, .09f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = Color.white;
        }
        var albumNameStyle = new GUIStyle(bodyStyle)
        {
            font = displayBoldFont,
            fontSize = 24,
            fontStyle = englishContent ? FontStyle.Normal : FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        albumNameStyle.normal.textColor = Color.white;
        var albumTitle = string.IsNullOrWhiteSpace(recordStoreAlbumTitle)
            ? SettingsText("还没取名", "UNTITLED")
            : recordStoreAlbumTitle.Trim();
        var fittedAlbumStyle = FitSingleLineStyle(albumNameStyle, albumTitle,
            272f);
        GUI.Label(new Rect(panel.x + 34f, panel.y + 391f, 272f, 36f),
            albumTitle, fittedAlbumStyle);
        GUI.color = new Color(.55f, .37f, .66f);
        GUI.DrawTexture(new Rect(panel.x + 34f, panel.y + 433f, 150f, 2f),
            whiteTexture);
        GUI.color = Color.white;
        var albumMetaStyle = new GUIStyle(eyebrowStyle) { fontSize = 11 };
        albumMetaStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 444f, 272f, 24f),
            SettingsText(
                $"{recordStoreSelectedSongIds.Count} 首曲目  |  " +
                RecordStoreAlbumStyle(recordStoreSelectedSongIds),
                $"{recordStoreSelectedSongIds.Count} TRACKS  |  " +
                RecordStoreAlbumStyle(recordStoreSelectedSongIds)),
            albumMetaStyle);
        var mottoStyle = new GUIStyle(bodyStyle)
        {
            font = copyFont,
            fontSize = 13,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        mottoStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 486f, 272f, 48f),
            SettingsText("同一种声音，\n不一样的明天。",
                "SAME SOUNDS.\nA DIFFERENT TOMORROW."), mottoStyle);

        // Tracklist block.
        var rightX = panel.x + 360f;
        var rightWidth = panel.width - 394f;
        var trackPanel = new Rect(rightX, panel.y + 104f, rightWidth, 174f);
        GUI.color = new Color(.018f, .012f, .029f, .96f);
        GUI.DrawTexture(trackPanel, whiteTexture);
        GUI.color = new Color(.30f, .22f, .39f);
        DrawLivehousePixelFrame(trackPanel, 1f);
        var sectionHeader = new Rect(trackPanel.x, trackPanel.y,
            trackPanel.width, 32f);
        GUI.color = new Color(.22f, .15f, .29f, .98f);
        GUI.DrawTexture(sectionHeader, whiteTexture);
        GUI.color = Color.white;
        var sectionStyle = new GUIStyle(bodyStyle)
        {
            font = displayBoldFont,
            fontSize = 12,
            fontStyle = englishContent ? FontStyle.Normal : FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 0, 0, 0)
        };
        sectionStyle.normal.textColor = new Color(.84f, .70f, .94f);
        GUI.Label(sectionHeader, SettingsText("曲目列表", "TRACKLIST"),
            sectionStyle);
        var countStyle = new GUIStyle(sectionStyle)
        {
            alignment = TextAnchor.MiddleRight,
            padding = new RectOffset(0, 12, 0, 0)
        };
        GUI.Label(sectionHeader,
            SettingsText($"{recordStoreSelectedSongIds.Count} 首",
                $"{recordStoreSelectedSongIds.Count} TRACKS"), countStyle);

        var trackStyle = new GUIStyle(bodyStyle)
        {
            font = copyFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        trackStyle.normal.textColor = Color.white;
        var numberStyle = new GUIStyle(trackStyle)
        {
            font = metricFont,
            fontSize = 12,
            fontStyle = FontStyle.Normal
        };
        numberStyle.normal.textColor = beatLavender;
        for (var index = 0; index < recordStoreSelectedSongIds.Count; index++)
        {
            var song = FindMusicFile(recordStoreSelectedSongIds[index]);
            var row = new Rect(trackPanel.x, trackPanel.y + 32f + index * 47f,
                trackPanel.width, 47f);
            if (index > 0)
            {
                GUI.color = new Color(.21f, .16f, .27f);
                GUI.DrawTexture(new Rect(row.x + 12f, row.y,
                    row.width - 24f, 1f), whiteTexture);
                GUI.color = Color.white;
            }
            GUI.Label(new Rect(row.x + 14f, row.y, 42f, row.height),
                $"0{index + 1}", numberStyle);
            var trackName = song == null ? "—" : song.displayName;
            GUI.Label(new Rect(row.x + 64f, row.y, row.width - 84f,
                    row.height), trackName,
                FitSingleLineStyle(trackStyle, trackName, row.width - 84f));
        }

        // Release appraisal: genre, grade and per-copy price carry the
        // strongest hierarchy because they are the player's key decision.
        var infoPanel = new Rect(rightX, panel.y + 296f, rightWidth, 142f);
        GUI.color = new Color(.018f, .012f, .029f, .97f);
        GUI.DrawTexture(infoPanel, whiteTexture);
        GUI.color = new Color(.30f, .22f, .39f);
        DrawLivehousePixelFrame(infoPanel, 1f);
        var infoHeader = new Rect(infoPanel.x, infoPanel.y,
            infoPanel.width, 32f);
        GUI.color = new Color(.22f, .15f, .29f, .98f);
        GUI.DrawTexture(infoHeader, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(infoHeader, SettingsText("发行信息", "RELEASE INFO"),
            sectionStyle);

        var bodyTop = infoPanel.y + 42f;
        var genreWidth = 190f;
        var cohesionWidth = 170f;
        var gradeWidth = 130f;
        var priceWidth = infoPanel.width - genreWidth - cohesionWidth -
                         gradeWidth;
        var columnXs = new[]
        {
            infoPanel.x, infoPanel.x + genreWidth,
            infoPanel.x + genreWidth + cohesionWidth,
            infoPanel.x + genreWidth + cohesionWidth + gradeWidth
        };
        for (var divider = 1; divider < columnXs.Length; divider++)
        {
            GUI.color = new Color(.28f, .21f, .35f);
            GUI.DrawTexture(new Rect(columnXs[divider], bodyTop + 2f, 1f,
                88f), whiteTexture);
        }
        GUI.color = Color.white;
        var infoLabel = new GUIStyle(eyebrowStyle)
        {
            fontSize = 9,
            padding = new RectOffset(14, 0, 0, 0)
        };
        infoLabel.normal.textColor = beatLavender;
        GUI.Label(new Rect(columnXs[0], bodyTop, genreWidth, 18f),
            SettingsText("风格", "GENRE"), infoLabel);
        GUI.Label(new Rect(columnXs[1], bodyTop, cohesionWidth, 18f),
            SettingsText("统一度", "COHESION"), infoLabel);
        GUI.Label(new Rect(columnXs[2], bodyTop, gradeWidth, 18f),
            SettingsText("评级", "QUALITY"), infoLabel);
        GUI.Label(new Rect(columnXs[3], bodyTop, priceWidth, 18f),
            SettingsText("单张售价", "RETAIL PRICE"), infoLabel);

        var genreValue = preview == null ||
                         string.IsNullOrWhiteSpace(preview.primaryGenre)
            ? "—"
            : preview.primaryGenre;
        var genreValueStyle = new GUIStyle(titleStyle)
        {
            font = metricFont,
            fontSize = 19,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(14, 8, 0, 0)
        };
        genreValueStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(columnXs[0], bodyTop + 22f, genreWidth, 50f),
            genreValue, FitSingleLineStyle(genreValueStyle, genreValue,
                genreWidth - 22f));
        if (preview != null &&
            !string.IsNullOrWhiteSpace(preview.secondaryGenre))
        {
            var influenceStyle = new GUIStyle(infoLabel) { fontSize = 8 };
            influenceStyle.normal.textColor = beatLavender;
            GUI.Label(new Rect(columnXs[0], bodyTop + 67f,
                    genreWidth - 8f, 18f),
                SettingsText($"+ {preview.secondaryGenre} 影响",
                    $"+ {preview.secondaryGenre} INFLUENCE"),
                influenceStyle);
        }

        var cohesionPercent = evaluation == null ? 0 : Mathf.RoundToInt(
            (evaluation.evaluated ? evaluation.cohesion : .5f) * 100f);
        var metricStyle = new GUIStyle(titleStyle)
        {
            font = metricFont,
            fontSize = 22,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(14, 0, 0, 0)
        };
        metricStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(columnXs[1], bodyTop + 19f, cohesionWidth, 36f),
            preview == null ? "—" : $"{cohesionPercent}%", metricStyle);
        for (var bar = 0; bar < 5; bar++)
        {
            var filled = preview != null && cohesionPercent >= (bar + 1) * 20;
            GUI.color = filled ? new Color(.77f, .53f, .93f) :
                new Color(.22f, .17f, .29f);
            GUI.DrawTexture(new Rect(columnXs[1] + 14f + bar * 27f,
                bodyTop + 61f, 22f, 9f), whiteTexture);
        }
        GUI.color = Color.white;

        var gradeStyle = new GUIStyle(titleStyle)
        {
            font = metricFont,
            fontSize = 48,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        gradeStyle.normal.textColor = preview == null ? beatLavender :
            preview.grade == "S" ? acid :
            preview.grade == "A" ? beatRose : new Color(.79f, .57f, .94f);
        GUI.Label(new Rect(columnXs[2], bodyTop + 14f, gradeWidth, 70f),
            preview == null ? "—" : preview.grade, gradeStyle);

        var retailStyle = new GUIStyle(titleStyle)
        {
            font = metricFont,
            fontSize = 29,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(18, 0, 0, 0)
        };
        retailStyle.normal.textColor = acid;
        GUI.Label(new Rect(columnXs[3], bodyTop + 18f, priceWidth, 42f),
            preview == null ? "—" : $"¥{preview.price}", retailStyle);
        var copyStyle = new GUIStyle(infoLabel) { fontSize = 9 };
        GUI.Label(new Rect(columnXs[3] + 4f, bodyTop + 59f,
                priceWidth - 4f, 20f),
            SettingsText("/ 张", "/ COPY"), copyStyle);

        // Owner feedback card.
        var feedbackPanel = new Rect(rightX, panel.y + 456f,
            rightWidth, 98f);
        GUI.color = new Color(.10f, .085f, .12f, .96f);
        GUI.DrawTexture(feedbackPanel, whiteTexture);
        GUI.color = new Color(.34f, .27f, .40f);
        DrawLivehousePixelFrame(feedbackPanel, 1f);
        GUI.color = Color.white;
        var feedbackTag = new Rect(feedbackPanel.x + 8f,
            feedbackPanel.y - 9f, 132f, 24f);
        GUI.color = new Color(.26f, .19f, .33f, .99f);
        GUI.DrawTexture(feedbackTag, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(feedbackTag, SettingsText("店长评价", "LABEL FEEDBACK"),
            sectionStyle);
        var feedbackStyle = new GUIStyle(bodyStyle)
        {
            font = copyFont,
            fontSize = 14,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        feedbackStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(feedbackPanel.x + 24f, feedbackPanel.y + 18f,
                feedbackPanel.width - 48f, 66f),
            complete ? RecordStoreSelectionOwnerComment() :
                SettingsText("“先把三首歌凑齐。”",
                    "\"PICK THREE TRACKS FIRST.\""), feedbackStyle);

        // Bottom action row.
        var modify = new Rect(panel.x + 34f, panel.y + 575f, 230f, 52f);
        var modifyStyle = new GUIStyle(buttonStyle)
        {
            font = displayBoldFont,
            fontSize = 16,
            fontStyle = englishContent ? FontStyle.Normal : FontStyle.Bold
        };
        if (UiButton(modify, SettingsText("修改曲目", "EDIT TRACKS"),
                modifyStyle))
            recordStorePage = RecordStorePageSongPicker;
        var costStyle = new GUIStyle(bodyStyle)
        {
            font = displayFont,
            fontSize = 15,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        costStyle.normal.textColor = cash >= RecordStoreAlbumPressingCost
            ? Color.white : warning;
        GUI.Label(new Rect(panel.x + 320f, panel.y + 575f, 430f, 52f),
            SettingsText(
                $"压片 {RecordStoreAlbumPressingCount} 张   |   成本 ¥{RecordStoreAlbumPressingCost}   |   余额 ¥{cash}",
                $"PRESS {RecordStoreAlbumPressingCount} COPIES   |   COST ¥{RecordStoreAlbumPressingCost}   |   BALANCE ¥{cash}"),
            costStyle);
        var produce = new Rect(panel.x + panel.width - 286f,
            panel.y + 575f, 252f, 52f);
        var enabled = GUI.enabled;
        var canPress = cash >= RecordStoreAlbumPressingCost && complete &&
                       !RecordStoreSelectionMatchesExistingAlbum();
        GUI.color = canPress ? acid : new Color(.22f, .24f, .20f);
        GUI.DrawTexture(produce, whiteTexture);
        GUI.color = Color.white;
        var produceStyle = new GUIStyle(titleStyle)
        {
            font = displayBoldFont,
            fontSize = 18,
            fontStyle = englishContent ? FontStyle.Normal : FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        produceStyle.normal.textColor = canPress
            ? new Color(.03f, .04f, .015f) : new Color(.46f, .48f, .42f);
        produceStyle.normal.background = null;
        produceStyle.hover.background = null;
        produceStyle.active.background = null;
        GUI.enabled = enabled && canPress;
        if (UiButton(produce, SettingsText("压制专辑  →", "PRESS ALBUM  >"),
                produceStyle))
            PressRecordStoreAlbum();
        GUI.enabled = enabled;
        GUI.color = Color.white;
    }

    private void EnsureRecordStorePressFonts()
    {
        if (recordStorePressPixelFont == null)
            recordStorePressPixelFont = Resources.Load<Font>(
                "Fonts/PixelOperator");
        if (recordStorePressPixelBoldFont == null)
            recordStorePressPixelBoldFont = Resources.Load<Font>(
                "Fonts/PixelOperator-Bold");
        if (recordStorePressBodyFont == null)
            recordStorePressBodyFont = Resources.Load<Font>(
                "Fonts/NotoSansCJKsc-Light");
    }

    private void PressRecordStoreAlbum()
    {
        if (recordStoreSelectedSongIds.Count != RecordStoreAlbumTrackCount ||
            cash < RecordStoreAlbumPressingCost ||
            RecordStoreSelectionMatchesExistingAlbum()) return;
        if (recordStoreAlbumLedger == null)
            recordStoreAlbumLedger = new RecordStoreAlbumLedger();
        if (recordStoreAlbumLedger.albums == null)
            recordStoreAlbumLedger.albums = new List<RecordStoreAlbumData>();
        var title = string.IsNullOrWhiteSpace(recordStoreAlbumTitle)
            ? SettingsText("还没取名", "UNTITLED")
            : recordStoreAlbumTitle.Trim();
        var evaluation = RecordStoreSelectionCohesion();
        var songs = new List<MusicFileData>();
        foreach (var songId in recordStoreSelectedSongIds)
            songs.Add(FindMusicFile(songId));
        // The full press-time evaluation: genre from the songs' own frozen
        // identities, grade from quality × cohesion × consistency, price
        // from grade × cohesion × the store's taste.
        var profile = RecordStoreAlbumAnalyzer.Analyze(title, songs,
            evaluation);
        var album = new RecordStoreAlbumData
        {
            id = "record_" + DateTime.UtcNow.Ticks,
            title = title,
            songIds = recordStoreSelectedSongIds.ToArray(),
            pressed = RecordStoreAlbumPressingCount,
            sold = 0,
            releaseGameDay = economyGameClock.CurrentGameDay,
            createdDaysLeft = daysLeft,
            lastSalesDaysLeft = daysLeft,
            cohesion = evaluation.cohesion,
            salePrice = profile.price,
            profile = profile,
            cover = CloneRecordStoreCoverRecipe(recordStoreCoverRecipe)
        };
        cash -= RecordStoreAlbumPressingCost;
        recordStoreAlbumLedger.albums.Add(album);
        var pressedCoverTexture = PersistRecordStoreAlbumCover(album.cover);
        recordStoreSelectedSongIds.Clear();
        recordStoreOwnerShowingSales = false;
        recordStoreOwnerNotice = SettingsText(
            $"《{title}》先印二十张，一张 ¥{album.salePrice}。\n我给你摆上去。",
            $"TWENTY COPIES OF {title}, ¥{album.salePrice} EACH.\nI'LL PUT THEM ON THE SHELF.");
        status = SettingsText($"《{title}》已送往唱片店",
            $"{title} SENT TO THE RECORD STORE");
        PlayReleaseSfx(releaseRevealClip, .92f, .54f);
        SaveCareerProgress();
        if (recordStorePressingPanel == null)
            recordStorePressingPanel = new PressingPanel();
        recordStorePressingPanel.Open(
            pressedCoverTexture != null
                ? pressedCoverTexture
                : recordStoreCoverPreviewTexture,
            title, PlayRecordStorePressingImpactSfx,
            FinishRecordStorePressingTransition);
        DisposeRecordStoreCoverEditor();
    }

    private void FinishRecordStorePressingTransition()
    {
        // Album creation is already committed before the presentation starts.
        // Closing/collecting now advances from confirmation to the owner page.
        if (!recordStoreOpen) return;
        recordStorePage = RecordStorePageOwner;
        recordStoreOwnerShowingSales = false;
    }

    private void PlayRecordStorePressingImpactSfx()
    {
        if (dissSubImpactClip == null)
            dissSubImpactClip = LoadBundledAudioClip(
                DissImpactResourceRoot + "FXT_fx_sub_impact_dry");
        var impact = dissSubImpactClip != null
            ? dissSubImpactClip
            : dissDamageCalculateClip != null
                ? dissDamageCalculateClip
                : releaseRevealClip;
        PlayReleaseSfx(impact, .78f, .72f);
    }

    private static void DrawRecordStoreOverlayPanel(Rect panel, Color accent)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(panel.x + 8f, panel.y + 10f,
            panel.width, panel.height), Texture2D.whiteTexture);
        GUI.color = new Color(.008f, .005f, .017f, .975f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 3f),
            Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 3f,
            panel.width, 3f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 3f, panel.height),
            Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 3f, panel.y,
            3f, panel.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private string RecordStoreSelectionFeedback()
    {
        if (recordStoreSelectedSongIds.Count < 2)
            return SettingsText("老板评价：\n“先把三首歌凑齐。”",
                "OWNER: \"PICK THREE TRACKS FIRST.\"");
        if (RecordStoreSelectionMatchesExistingAlbum())
            return SettingsText("老板评价：\n“这三首已经出过一张了。换首歌，我再给你印。”",
                "OWNER: \"THESE THREE ARE ALREADY A RECORD. SWAP A TRACK.\"");
        return SettingsText("老板评价：\n", "OWNER:\n") +
               RecordStoreSelectionOwnerComment();
    }

    /// <summary>
    /// Owner comment for the current three-track pick: the cohesion tier
    /// sets the price sentence, and a detected outlier is called out by
    /// name instead of describing the album as a whole.
    /// </summary>
    private string RecordStoreSelectionOwnerComment()
    {
        var evaluation = RecordStoreSelectionCohesion();
        var tailZh = RecordStoreTierPriceTailZh(evaluation.tier);
        var tailEn = RecordStoreTierPriceTailEn(evaluation.tier);
        if (evaluation.outlierIndex >= 0)
        {
            var name = RecordStoreSelectedSongDisplayName(
                evaluation.outlierIndex);
            return SettingsText(
                $"“另外两首挺顺，但《{name}》这首一进来就断了。{tailZh}”",
                $"\"THE OTHER TWO FLOW, BUT {name} BREAKS IT THE MOMENT " +
                $"IT COMES IN. {tailEn}\"");
        }
        switch (evaluation.tier)
        {
            case RecordStoreVibeCohesion.Tier.Cohesive:
                return SettingsText(
                    $"“这三首放一起挺完整的。{tailZh}”",
                    $"\"THESE THREE MAKE ONE WHOLE RECORD. {tailEn}\"");
            case RecordStoreVibeCohesion.Tier.Mixed:
                return SettingsText(
                    $"“这三首各唱各的。{tailZh}”",
                    $"\"THESE THREE ARE EACH DOING THEIR OWN THING. " +
                    $"{tailEn}\"");
            default:
                return SettingsText(
                    $"“有点跳，不过还能听出是一张。{tailZh}”",
                    $"\"IT JUMPS A BIT, BUT IT STILL READS AS ONE RECORD. " +
                    $"{tailEn}\"");
        }
    }

    // The final price now comes from grade × cohesion × the store's taste,
    // so the selection-time comment only hints at the direction.
    private static string RecordStoreTierPriceTailZh(
        RecordStoreVibeCohesion.Tier tier)
    {
        switch (tier)
        {
            case RecordStoreVibeCohesion.Tier.Cohesive:
                return "这个统一度，价钱好谈。";
            case RecordStoreVibeCohesion.Tier.Mixed:
                return "这样拼，价钱上不去。";
            default: return "还行，价钱看整张的表现。";
        }
    }

    private static string RecordStoreTierPriceTailEn(
        RecordStoreVibeCohesion.Tier tier)
    {
        switch (tier)
        {
            case RecordStoreVibeCohesion.Tier.Cohesive:
                return "WITH THIS COHESION, PRICE IS EASY.";
            case RecordStoreVibeCohesion.Tier.Mixed:
                return "THROWN TOGETHER LIKE THIS, THE PRICE STAYS LOW.";
            default: return "DECENT. THE PRICE DEPENDS ON THE WHOLE RECORD.";
        }
    }

    private string RecordStoreTierLabel(RecordStoreVibeCohesion.Tier tier)
    {
        switch (tier)
        {
            case RecordStoreVibeCohesion.Tier.Cohesive:
                return SettingsText("统一", "COHESIVE");
            case RecordStoreVibeCohesion.Tier.Mixed:
                return SettingsText("混合", "MIXED");
            default: return SettingsText("正常", "NORMAL");
        }
    }

    private string RecordStoreSelectedSongDisplayName(int index)
    {
        if (recordStoreSelectedSongIds == null ||
            index < 0 || index >= recordStoreSelectedSongIds.Count)
            return SettingsText("那首", "THAT ONE");
        var song = FindMusicFile(recordStoreSelectedSongIds[index]);
        return string.IsNullOrWhiteSpace(song?.displayName)
            ? SettingsText("那首", "THAT ONE") : song.displayName;
    }

    // Songs may be reused across albums, but the exact same three-track
    // combination may not be pressed twice. Order of selection is not part
    // of the identity, so compare the ids as a sorted set.
    private bool RecordStoreSelectionMatchesExistingAlbum()
    {
        if (recordStoreSelectedSongIds == null ||
            recordStoreSelectedSongIds.Count != RecordStoreAlbumTrackCount)
            return false;
        if (recordStoreAlbumLedger == null ||
            recordStoreAlbumLedger.albums == null)
            return false;
        var selected = new List<string>(recordStoreSelectedSongIds);
        selected.Sort(StringComparer.Ordinal);
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count; index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album == null || album.songIds == null ||
                album.songIds.Length != RecordStoreAlbumTrackCount)
                continue;
            var tracks = new List<string>(album.songIds);
            tracks.Sort(StringComparer.Ordinal);
            var same = true;
            for (var track = 0; track < RecordStoreAlbumTrackCount; track++)
                if (selected[track] != tracks[track])
                {
                    same = false;
                    break;
                }
            if (same) return true;
        }
        return false;
    }

    private float RecordStoreAlbumCohesion(IReadOnlyList<string> songIds)
    {
        if (songIds == null || songIds.Count < 2) return 1f;
        // Coherence is judged on the 8-vibe profiles FinalVibeResolver froze
        // onto each finished song. Never re-derive vibes from materials or
        // musicDNA here — the mix desk already resolved the final identity.
        var profiles = new List<VibeProfile>();
        for (var index = 0; index < songIds.Count; index++)
        {
            var song = FindMusicFile(songIds[index]);
            profiles.Add(song?.vibeProfile);
        }
        return RecordStoreVibeCohesion.Evaluate(profiles).cohesion;
    }

    private RecordStoreVibeCohesion.Result RecordStoreSelectionCohesion()
    {
        return RecordStoreVibeCohesion.Evaluate(
            RecordStoreSelectedSongVibeProfiles());
    }

    private List<VibeProfile> RecordStoreSelectedSongVibeProfiles()
    {
        var profiles = new List<VibeProfile>();
        if (recordStoreSelectedSongIds == null) return profiles;
        for (var index = 0; index < recordStoreSelectedSongIds.Count;
             index++)
        {
            var song = FindMusicFile(recordStoreSelectedSongIds[index]);
            profiles.Add(song?.vibeProfile);
        }
        return profiles;
    }

    private int RecordStoreSongScore(MusicFileData song)
    {
        if (song == null) return 0;
        if (song.evaluationResult != null &&
            song.evaluationResult.taskScore > 0)
            return Mathf.Clamp(song.evaluationResult.taskScore, 0, 100);
        return Mathf.Clamp(Mathf.RoundToInt(song.mixQuality), 0, 100);
    }

    private float RecordStoreAlbumAverageScore(IReadOnlyList<string> songIds)
    {
        if (songIds == null || songIds.Count == 0) return 0f;
        var total = 0f;
        var count = 0;
        for (var index = 0; index < songIds.Count; index++)
        {
            var song = FindMusicFile(songIds[index]);
            if (song == null) continue;
            total += RecordStoreSongScore(song);
            count++;
        }
        return count == 0 ? 0f : total / count;
    }

    /// <summary>The song's judged genre (SongGenreResolver over its frozen
    /// vibe), not the mix result tags — this is what the picker cards and
    /// sidebar show as 风格.</summary>
    private string RecordStoreSongGenreLabel(MusicFileData song)
    {
        if (song == null || song.vibeProfile == null) return "—";
        var genre = SongGenreResolver.Resolve(song.vibeProfile);
        return genre.genre == SongGenre.Undefined ? "—"
            : SongGenreResolver.GenreLabel(genre.genre,
                UsesEnglishContent());
    }

    /// <summary>The song's release grade letter (S/A/B/C/D); an unreleased
    /// song shows a placeholder instead of a fabricated grade.</summary>
    private static string RecordStoreSongGrade(MusicFileData song)
    {
        return song != null && song.releasedRating > 0
            ? EnglishReleaseReviewPolicy.GradeForRating(song.releasedRating)
            : "—";
    }

    private static string RecordStoreSongGenre(MusicFileData song)
    {
        if (song == null || song.tags == null || song.tags.Count == 0)
            return "—";
        var result = new List<string>();
        for (var index = 0; index < song.tags.Count && result.Count < 2;
             index++)
        {
            var tag = song.tags[index];
            if (string.IsNullOrWhiteSpace(tag) ||
                tag.IndexOf("master", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            result.Add(tag.Replace('_', ' '));
        }
        return result.Count == 0 ? "—" : string.Join(" / ", result);
    }

    private string RecordStoreAlbumStyle(IReadOnlyList<string> songIds)
    {
        // The album's genre only exists once all three tracks are chosen:
        // fewer than that shows a placeholder, never a single song's style.
        if (songIds == null ||
            songIds.Count < RecordStoreAlbumTrackCount) return "—";
        var songs = new List<MusicFileData>();
        foreach (var songId in songIds) songs.Add(FindMusicFile(songId));
        var genre = AlbumGenreResolver.Resolve(songs);
        if (string.IsNullOrEmpty(genre.primaryGenre)) return "—";
        return string.IsNullOrEmpty(genre.secondaryGenre)
            ? genre.primaryGenre
            : genre.primaryGenre + " + " + genre.secondaryGenre;
    }

    private void DrawRecordStoreFixtures()
    {
        if (recordStoreShelfTexture == null)
        {
            var source = LoadBundledTexture(RecordStoreShelfResource);
            if (source != null)
                recordStoreShelfTexture =
                    BuildRecordStoreFixtureCutout(source);
        }
        if (recordStoreCounterTexture == null)
        {
            var source = LoadBundledTexture(RecordStoreCounterResource);
            if (source != null)
            {
                recordStoreCounterTexture =
                    BuildRecordStoreFixtureCutout(source);
                recordStoreCounterTexture.filterMode = FilterMode.Point;
                recordStoreCounterTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        GUI.color = new Color(1f, 1f, 1f, .98f);
        if (recordStoreShelfTexture != null)
        {
            DrawRecordStoreShelfWithRoomLighting(
                RecordStorePlacementRect(0), recordStoreShelfTexture);
            DrawRecordStoreShelfWithRoomLighting(
                RecordStorePlacementRect(1), recordStoreShelfTexture);
            DrawRecordStoreShelfFootPadLayer();
        }
        DrawRecordStoreOwnerIdle();
        if (recordStoreCounterTexture != null)
            GUI.DrawTexture(RecordStorePlacementRect(2),
                recordStoreCounterTexture, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    // ShelfContactShadow is an independent transparent layer between the
    // floor and shelf sprites. It follows placement/scale but never changes
    // the authored shelf texture or perspective.
    private void DrawRecordStoreShelfContactShadowLayer()
    {
        if (recordStoreShelfContactShadowTexture == null)
            recordStoreShelfContactShadowTexture =
                BuildRecordStoreShelfContactShadowTexture();
        DrawRecordStoreShelfContactShadows(RecordStorePlacementRect(0));
        DrawRecordStoreShelfContactShadows(RecordStorePlacementRect(1));
        GUI.color = Color.white;
    }

    private void DrawRecordStoreShelfContactShadows(Rect shelf)
    {
        var scale = shelf.width / RecordStoreShelfWidth;
        var width = RecordStoreShelfFootWidth *
                    RecordStoreShelfContactShadowWidthScale * scale;
        var height = RecordStoreShelfContactShadowHeight * scale;
        // The source PNG contains transparent pixels below the feet, so yMax
        // is not the contact line. Anchor to the authored foot baseline and
        // overlap that row to guarantee there is no cast-shadow gap.
        var top = shelf.y + shelf.height * RecordStoreShelfFootBaseline +
                  RecordStoreShelfContactShadowOffsetY * scale;
        GUI.color = new Color(.055f, .025f, .085f,
            RecordStoreShelfContactShadowOpacity);
        DrawRecordStoreShelfContactShadow(shelf, top, width, height,
            RecordStoreShelfLeftFootCenter);
        DrawRecordStoreShelfContactShadow(shelf, top, width, height,
            RecordStoreShelfRightFootCenter);
    }

    private void DrawRecordStoreShelfContactShadow(Rect shelf, float top,
        float width, float height, float normalizedFootCenter)
    {
        var center = shelf.x + shelf.width * normalizedFootCenter;
        GUI.DrawTexture(new Rect(Mathf.Round(center - width * .5f),
                Mathf.Floor(top), Mathf.Round(width), Mathf.Round(height)),
            recordStoreShelfContactShadowTexture,
            ScaleMode.StretchToFill, true);
    }

    // ShelfFootPad is separate overlay geometry. Each pad overlaps its leg by
    // one pixel, adding a tiny load-bearing metal base without touching the
    // shelf sprite, placement, or perspective.
    private void DrawRecordStoreShelfFootPadLayer()
    {
        if (recordStoreShelfFootPadTexture == null)
            recordStoreShelfFootPadTexture =
                BuildRecordStoreShelfFootPadTexture();
        DrawRecordStoreShelfFootPads(RecordStorePlacementRect(0));
        DrawRecordStoreShelfFootPads(RecordStorePlacementRect(1));
        GUI.color = Color.white;
    }

    private void DrawRecordStoreShelfFootPads(Rect shelf)
    {
        var scale = shelf.width / RecordStoreShelfWidth;
        var width = RecordStoreShelfFootWidth *
                    RecordStoreShelfFootPadWidthScale * scale;
        var height = RecordStoreShelfFootPadHeight * scale;
        var top = shelf.y + shelf.height * RecordStoreShelfFootBaseline -
                  RecordStoreShelfFootPadOverlap * scale;
        GUI.color = Color.white;
        DrawRecordStoreShelfFootPad(shelf, top, width, height,
            RecordStoreShelfLeftFootCenter);
        DrawRecordStoreShelfFootPad(shelf, top, width, height,
            RecordStoreShelfRightFootCenter);
    }

    private void DrawRecordStoreShelfFootPad(Rect shelf, float top,
        float width, float height, float normalizedFootCenter)
    {
        var center = shelf.x + shelf.width * normalizedFootCenter;
        GUI.DrawTexture(new Rect(Mathf.Round(center - width * .5f),
                Mathf.Floor(top), Mathf.Round(width), Mathf.Round(height)),
            recordStoreShelfFootPadTexture, ScaleMode.StretchToFill, true);
    }

    // Preserve the upper-left/upper-center warm highlight while gently
    // reducing the lower shelf brightness. The original PNG is unchanged;
    // UV bands redraw the exact same pixels in the exact same rectangle.
    private static void DrawRecordStoreShelfWithRoomLighting(Rect rect,
        Texture2D texture)
    {
        const int bandCount = 12;
        var previous = GUI.color;
        var upperTint = new Color(1f, .985f, .965f, .98f);
        var lowerTint = new Color(.68f, .64f, .69f, .98f);
        for (var band = 0; band < bandCount; band++)
        {
            var top = band / (float)bandCount;
            var bottom = (band + 1f) / bandCount;
            var bandRect = new Rect(rect.x, rect.y + rect.height * top,
                rect.width, rect.height * (bottom - top));
            var uv = new Rect(0f, 1f - bottom, 1f, bottom - top);
            // Keep the upper shelf and its warm key light intact. Only the
            // lower quarter loses edge contrast and inherits the cool floor
            // ambience, with most of the change confined to the final 18%.
            var blend = Mathf.SmoothStep(.72f, 1f,
                (top + bottom) * .5f);
            GUI.color = Color.Lerp(upperTint, lowerTint, blend);
            GUI.DrawTextureWithTexCoords(bandRect, texture, uv, true);
        }
        GUI.color = previous;
    }

    private static Texture2D BuildRecordStoreShelfContactShadowTexture()
    {
        const int width = 12;
        const int height = 3;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "ShelfContactShadow",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            // Contact AO is darkest and widest on the foot baseline, then
            // loses both density and reach on each pixel away from the foot.
            var inset = y == 0 ? 0 : y == 1 ? 1 : 3;
            var alpha = x >= inset && x < width - inset
                ? y == 0 ? 255 : y == 1 ? 176 : 80
                : 0;
            pixels[y * width + x] = new Color32(255, 255, 255,
                (byte)alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Texture2D BuildRecordStoreShelfFootPadTexture()
    {
        const int width = 14;
        const int height = 4;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "ShelfFootPad",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var edgeInset = y == 0 || y == 3 ? 1 : 0;
            if (x < edgeInset || x >= width - edgeInset)
            {
                pixels[y * width + x] = new Color32(0, 0, 0, 0);
                continue;
            }

            var color = y == 0 ? new Color32(47, 29, 49, 255) :
                y == 1 && x >= 2 && x < width - 2
                    ? new Color32(103, 57, 67, 255) :
                y == 2 && x >= 2 && x < width - 2
                    ? new Color32(58, 35, 52, 255) :
                y == 3 ? new Color32(20, 12, 28, 255) :
                new Color32(29, 18, 37, 255);
            pixels[y * width + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void DrawRecordStoreShelfAlbums()
    {
        var albums = recordStoreAlbumLedger?.albums;
        var realAlbumCount = albums == null ? 0 : albums.Count;
        var shelfCapacity = RecordStoreAlbumRowCount *
                            RecordStoreAlbumSlotsPerRow;
        var visibleCount = RecordStoreTrafficDebugMode
            ? shelfCapacity
            : Mathf.Min(realAlbumCount, shelfCapacity);
        for (var index = 0; index < visibleCount; index++)
        {
            var cover = RecordStoreAlbumSlotRect(index);
            GUI.color = new Color(0f, 0f, 0f, .48f);
            GUI.DrawTexture(new Rect(cover.x + 2f, cover.y + 2f,
                cover.width, cover.height), whiteTexture);
            GUI.color = Color.white;
            var album = index < realAlbumCount ? albums[index] : null;
            if (album != null)
            {
                if (!DrawRecordStoreAlbumCover(cover, album))
                {
                    GUI.color = new Color(.10f, .055f, .13f);
                    GUI.DrawTexture(cover, whiteTexture);
                }
            }
            else
                DrawRecordStoreShowcaseAlbumCover(cover, index);
            GUI.color = new Color(.80f, .43f, .24f, .82f);
            DrawOutline(cover, 1f);
            GUI.color = Color.white;
        }
    }

    private bool DrawRecordStoreShowcaseAlbumCover(Rect cover, int index)
    {
        if (Event.current.type != EventType.Repaint) return true;
        try
        {
            EnsureRecordStoreShowcaseAlbumCovers();
            var recipe = recordStoreShowcaseAlbumCovers[
                Mathf.Abs(index) % recordStoreShowcaseAlbumCovers.Length];
            var texture = CoverService().Get(recipe,
                MusicLibraryDirectory(), false);
            if (texture == null) return false;
            GUI.color = Color.white;
            GUI.DrawTexture(cover, texture, ScaleMode.ScaleToFit, false);
            return true;
        }
        catch (Exception exception)
        {
            if (!recordStoreShowcaseCoverWarningLogged)
            {
                recordStoreShowcaseCoverWarningLogged = true;
                Debug.LogWarning("Record-store showcase covers unavailable: " +
                                 exception.Message);
            }
            return false;
        }
    }

    private void EnsureRecordStoreShowcaseAlbumCovers()
    {
        if (recordStoreShowcaseAlbumCovers != null) return;
        var catalog = AlbumCoverService.LoadCatalog();
        var generatedCovers =
            new AlbumCoverData[RecordStoreShowcaseAlbumCoverCount];
        for (var index = 0;
             index < generatedCovers.Length; index++)
        {
            var genre = RecordStoreShowcaseAlbumGenres[
                index % RecordStoreShowcaseAlbumGenres.Length];
            var context = new AlbumCoverContext
            {
                songId = "record-store-showcase-" + index,
                title = RecordStoreShowcaseAlbumTitles[index],
                genre = genre,
                lyrics = genre,
                bpm = 82f + index * 7f,
                energy = 34f + index % 5 * 13f,
                chaos = 18f + index % 6 * 11f,
                darkness = index % 3 == 0 ? 76f : 38f,
                aggression = index % 4 == 0 ? 78f : 42f,
                cuteness = index % 5 == 1 ? 72f : 20f,
                beatScore = 68 + index % 4 * 7,
                vocalScore = 62 + index % 5 * 6,
                tags = new List<string> { genre }
            };
            var seed = AlbumCoverGenerator.StableSeed(context.songId);
            var recipe = AlbumCoverGenerator.GenerateAlbumCoverConfig(
                context, catalog, seed);
            recipe.pngFile = "record_store_showcase_" + index + ".png";
            generatedCovers[index] = recipe;
        }
        recordStoreShowcaseAlbumCovers = generatedCovers;
    }

    private Rect RecordStoreAlbumSlotRect(int albumIndex)
    {
        var row = Mathf.Clamp(albumIndex / RecordStoreAlbumSlotsPerRow,
            0, RecordStoreAlbumRowCount - 1);
        var column = Mathf.Abs(albumIndex) % RecordStoreAlbumSlotsPerRow;
        var rowRect = RecordStorePlacementRect(
            RecordStoreAlbumRowPlacementStart + row);
        var cellWidth = rowRect.width / RecordStoreAlbumSlotsPerRow;
        var coverSize = Mathf.Min(rowRect.height, cellWidth * .88f);
        return new Rect(rowRect.x + column * cellWidth +
                        (cellWidth - coverSize) * .5f,
            rowRect.y + rowRect.height - coverSize,
            coverSize, coverSize);
    }

    private void DrawRecordStoreAlbumRowLocators()
    {
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 7,
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = new Color(1f, .94f, .35f);
        for (var row = 0; row < RecordStoreAlbumRowCount; row++)
        {
            var placementIndex = RecordStoreAlbumRowPlacementStart + row;
            var rowRect = RecordStorePlacementRect(placementIndex);
            GUI.color = new Color(1f, .80f, .12f, .78f);
            DrawOutline(rowRect, 1f);
            var cellWidth = rowRect.width / RecordStoreAlbumSlotsPerRow;
            for (var column = 0;
                 column < RecordStoreAlbumSlotsPerRow; column++)
            {
                var slot = new Rect(rowRect.x + column * cellWidth,
                    rowRect.y, cellWidth, rowRect.height);
                DrawOutline(slot, 1f);
            }
            GUI.color = new Color(.015f, .008f, .025f, .88f);
            GUI.DrawTexture(new Rect(rowRect.x + 2f, rowRect.y + 2f,
                24f, 11f), whiteTexture);
            GUI.color = Color.white;
            var shelf = row / 4 + 1;
            var shelfRow = row % 4 + 1;
            GUI.Label(new Rect(rowRect.x + 4f, rowRect.y + 1f,
                30f, 12f), $"S{shelf}R{shelfRow}", labelStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordStoreOwnerIdle()
    {
        if (recordStoreOwnerIdleTexture == null)
        {
            var source = LoadBundledTexture(RecordStoreOwnerIdleResource);
            if (source != null)
                recordStoreOwnerIdleTexture =
                    BuildRecordStoreFixtureCutout(source);
            if (recordStoreOwnerIdleTexture != null)
            {
                recordStoreOwnerIdleTexture.filterMode = FilterMode.Point;
                recordStoreOwnerIdleTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }
        if (recordStoreOwnerIdleTexture == null) return;

        var checkoutClock = RecordStoreOwnerCheckoutAnimationClock();
        if (checkoutClock >= 0f && recordStoreOwnerCheckoutTexture == null)
        {
            var source = LoadBundledTexture(
                RecordStoreOwnerCheckoutResource);
            if (source != null)
                recordStoreOwnerCheckoutTexture =
                    BuildRecordStoreFixtureCutout(source);
            if (recordStoreOwnerCheckoutTexture != null)
            {
                recordStoreOwnerCheckoutTexture.filterMode = FilterMode.Point;
                recordStoreOwnerCheckoutTexture.wrapMode =
                    TextureWrapMode.Clamp;
            }
        }

        const float cellWidth = .25f;
        var drawRect = RecordStorePlacementRect(3);
        Texture2D texture;
        Rect uv;
        if (checkoutClock >= 0f && recordStoreOwnerCheckoutTexture != null)
        {
            var frame = Mathf.Clamp(
                Mathf.FloorToInt(checkoutClock / .2875f), 0, 3);
            texture = recordStoreOwnerCheckoutTexture;
            uv = new Rect(frame * cellWidth, .18f, cellWidth, .65f);
            // Checkout hands extend into the normal horizontal crop margin.
            // Widen the draw rect by the same ratio so the body keeps its idle
            // size while the full gesture remains visible toward the left.
            drawRect.x -= drawRect.width * .125f;
            drawRect.width *= 1.25f;
        }
        else
        {
            var phase = Mathf.FloorToInt(Time.unscaledTime / .36f) % 10;
            var frame = phase == 3 || phase == 4 ? 1 :
                phase == 7 ? 2 : phase == 9 ? 3 : 0;
            texture = recordStoreOwnerIdleTexture;
            uv = new Rect(frame * cellWidth + .025f, .18f,
                .20f, .65f);
        }
        DrawRecordStoreHallucinationOwnerEchoes(texture, uv, drawRect);
        if (!DrawRecordStoreHallucinationOwnerOverride(drawRect))
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(drawRect, texture, uv, true);
        }
        DrawRecordStoreHallucinationOwnerAccessories(drawRect);
        GUI.color = Color.white;
    }

    private static Texture2D BuildRecordStoreFixtureCutout(Texture2D source)
    {
        Color32[] sourcePixels;
        try
        {
            sourcePixels = source.GetPixels32();
        }
        catch (UnityException)
        {
            return source;
        }

        var background = new bool[sourcePixels.Length];
        var pending = new Queue<int>();
        for (var x = 0; x < source.width; x++)
        {
            QueueRecordStoreFixtureBackgroundPixel(x, sourcePixels,
                background, pending);
            QueueRecordStoreFixtureBackgroundPixel(
                (source.height - 1) * source.width + x, sourcePixels,
                background, pending);
        }
        for (var y = 1; y < source.height - 1; y++)
        {
            QueueRecordStoreFixtureBackgroundPixel(y * source.width,
                sourcePixels, background, pending);
            QueueRecordStoreFixtureBackgroundPixel(
                y * source.width + source.width - 1, sourcePixels,
                background, pending);
        }

        while (pending.Count > 0)
        {
            var index = pending.Dequeue();
            var x = index % source.width;
            var y = index / source.width;
            if (x > 0)
                QueueRecordStoreFixtureBackgroundPixel(index - 1,
                    sourcePixels, background, pending);
            if (x < source.width - 1)
                QueueRecordStoreFixtureBackgroundPixel(index + 1,
                    sourcePixels, background, pending);
            if (y > 0)
                QueueRecordStoreFixtureBackgroundPixel(index - source.width,
                    sourcePixels, background, pending);
            if (y < source.height - 1)
                QueueRecordStoreFixtureBackgroundPixel(index + source.width,
                    sourcePixels, background, pending);
        }

        for (var index = 0; index < sourcePixels.Length; index++)
        {
            if (!background[index]) continue;
            var pixel = sourcePixels[index];
            pixel.a = 0;
            sourcePixels[index] = pixel;
        }

        var result = new Texture2D(source.width, source.height,
            TextureFormat.RGBA32, false)
        {
            name = "Record Store Fixture Cutout",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        result.SetPixels32(sourcePixels);
        result.Apply(false, false);
        return result;
    }

    private static void QueueRecordStoreFixtureBackgroundPixel(int index,
        Color32[] pixels, bool[] background, Queue<int> pending)
    {
        if (index < 0 || index >= pixels.Length || background[index] ||
            !IsRecordStoreFixtureBackground(pixels[index]))
            return;
        background[index] = true;
        pending.Enqueue(index);
    }

    private static bool IsRecordStoreFixtureBackground(Color32 pixel)
    {
        if (pixel.a == 0) return true;
        var high = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
        var low = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
        return high >= 160f && high - low <= 30f;
    }

    private void EnsureRecordStorePlacementLoaded()
    {
        if (recordStorePlacement != null) return;
        recordStorePlacement = new RecordStorePlacementSaveData();
        var json = PlayerPrefs.GetString(RecordStorePlacementSaveKey, "");
        if (string.IsNullOrEmpty(json))
        {
            PlayerPrefs.SetInt(RecordStoreOwnerThirdScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStoreOwnerFourNinthScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStorePosterTwoThirdsScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStoreTriplePosterPlacementMigrationKey, 1);
            PlayerPrefs.Save();
            return;
        }
        try
        {
            var loaded = JsonUtility.FromJson<RecordStorePlacementSaveData>(
                json);
            if (loaded != null)
            {
                recordStorePlacement = loaded;
                if (recordStorePlacement.counterScale <= 0f)
                {
                    var defaults = new RecordStorePlacementSaveData();
                    recordStorePlacement.counterX = defaults.counterX;
                    recordStorePlacement.counterY = defaults.counterY;
                    recordStorePlacement.counterScale =
                        defaults.counterScale;
                }
                var albumRowsMigrated =
                    EnsureRecordStoreAlbumRowPlacementData(
                        recordStorePlacement);
                var customerWaypointsMigrated =
                    EnsureRecordStoreCustomerWaypointPlacementData(
                        recordStorePlacement);
                var posterPlacementMigrated =
                    EnsureRecordStorePosterPlacementData(
                        recordStorePlacement);
                var ownerPlacementMigrated = false;
                if (recordStorePlacement.ownerScale <= 0f)
                {
                    var defaults = new RecordStorePlacementSaveData();
                    recordStorePlacement.ownerX = defaults.ownerX;
                    recordStorePlacement.ownerY = defaults.ownerY;
                    recordStorePlacement.ownerScale = defaults.ownerScale;
                    recordStorePlacement.ownerHalfSizeApplied = true;
                    recordStorePlacement.ownerThirdSizeApplied = true;
                    ownerPlacementMigrated = true;
                }
                else
                {
                    if (!recordStorePlacement.ownerHalfSizeApplied)
                    {
                        var oldHeight = RecordStoreIdleOwnerHeight *
                                        recordStorePlacement.ownerScale;
                        recordStorePlacement.ownerY += oldHeight * .5f;
                        recordStorePlacement.ownerScale *= .5f;
                        recordStorePlacement.ownerHalfSizeApplied = true;
                        ownerPlacementMigrated = true;
                    }
                    if (!recordStorePlacement.ownerThirdSizeApplied)
                    {
                        // Move from one-half to one-third of the original
                        // size, keeping the bottom edge in the same place.
                        var oldHeight = RecordStoreIdleOwnerHeight *
                                        recordStorePlacement.ownerScale;
                        recordStorePlacement.ownerScale *= 2f / 3f;
                        var newHeight = RecordStoreIdleOwnerHeight *
                                        recordStorePlacement.ownerScale;
                        recordStorePlacement.ownerY += oldHeight - newHeight;
                        recordStorePlacement.ownerThirdSizeApplied = true;
                        ownerPlacementMigrated = true;
                    }
                }
                if (PlayerPrefs.GetInt(
                        RecordStoreOwnerThirdScaleMigrationKey, 0) == 0)
                {
                    // The previous bool field used for this migration could
                    // be initialized to true by JsonUtility even when the old
                    // JSON did not contain it. Use an independent revision
                    // key and force the requested one-third scale exactly.
                    var oldHeight = RecordStoreIdleOwnerHeight *
                                    recordStorePlacement.ownerScale;
                    recordStorePlacement.ownerScale = 1f / 3f;
                    var newHeight = RecordStoreIdleOwnerHeight *
                                    recordStorePlacement.ownerScale;
                    recordStorePlacement.ownerY += oldHeight - newHeight;
                    recordStorePlacement.ownerHalfSizeApplied = true;
                    recordStorePlacement.ownerThirdSizeApplied = true;
                    PlayerPrefs.SetInt(
                        RecordStoreOwnerThirdScaleMigrationKey, 1);
                    ownerPlacementMigrated = true;
                }
                if (PlayerPrefs.GetInt(
                        RecordStoreOwnerFourNinthScaleMigrationKey, 0) == 0)
                {
                    // Enlarge the counter portrait by one third while keeping
                    // its feet anchored to the same bottom edge.
                    var oldHeight = RecordStoreIdleOwnerHeight *
                                    recordStorePlacement.ownerScale;
                    recordStorePlacement.ownerScale *= 4f / 3f;
                    var newHeight = RecordStoreIdleOwnerHeight *
                                    recordStorePlacement.ownerScale;
                    recordStorePlacement.ownerY += oldHeight - newHeight;
                    PlayerPrefs.SetInt(
                        RecordStoreOwnerFourNinthScaleMigrationKey, 1);
                    ownerPlacementMigrated = true;
                }
                var posterScaleMigrated = false;
                if (PlayerPrefs.GetInt(
                        RecordStorePosterTwoThirdsScaleMigrationKey, 0) == 0)
                {
                    if (!posterPlacementMigrated)
                    {
                        // Shrink the existing poster by one third while
                        // keeping its feet on the same floor position.
                        var oldHeight = RecordStorePosterStandHeight *
                                        recordStorePlacement.posterScale;
                        recordStorePlacement.posterScale *= 2f / 3f;
                        var newHeight = RecordStorePosterStandHeight *
                                        recordStorePlacement.posterScale;
                        recordStorePlacement.posterY += oldHeight - newHeight;
                    }
                    PlayerPrefs.SetInt(
                        RecordStorePosterTwoThirdsScaleMigrationKey, 1);
                    posterScaleMigrated = true;
                }
                var triplePosterPlacementMigrated = false;
                if (PlayerPrefs.GetInt(
                        RecordStoreTriplePosterPlacementMigrationKey, 0) == 0)
                {
                    // Keep the user's original poster as the first stand and
                    // place the two new variants beside it for F8 positioning.
                    var firstX = recordStorePlacement.posterX;
                    var firstY = recordStorePlacement.posterY;
                    var firstScale = recordStorePlacement.posterScale;
                    recordStorePlacement.marketingPosterX = new[]
                    {
                        firstX, firstX + 138f, firstX + 276f
                    };
                    recordStorePlacement.marketingPosterY = new[]
                    {
                        firstY, firstY, firstY
                    };
                    recordStorePlacement.marketingPosterScale = new[]
                    {
                        firstScale, firstScale, firstScale
                    };
                    PlayerPrefs.SetInt(
                        RecordStoreTriplePosterPlacementMigrationKey, 1);
                    triplePosterPlacementMigrated = true;
                }
                if (ownerPlacementMigrated || albumRowsMigrated ||
                    customerWaypointsMigrated || posterPlacementMigrated ||
                    posterScaleMigrated || triplePosterPlacementMigrated)
                {
                    PlayerPrefs.SetString(RecordStorePlacementSaveKey,
                        JsonUtility.ToJson(recordStorePlacement));
                    PlayerPrefs.Save();
                }
            }
        }
        catch (ArgumentException)
        {
            recordStorePlacement = new RecordStorePlacementSaveData();
            PlayerPrefs.SetInt(RecordStoreOwnerThirdScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStoreOwnerFourNinthScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStorePosterTwoThirdsScaleMigrationKey, 1);
            PlayerPrefs.SetInt(
                RecordStoreTriplePosterPlacementMigrationKey, 1);
            PlayerPrefs.Save();
        }
    }

    private static bool EnsureRecordStoreAlbumRowPlacementData(
        RecordStorePlacementSaveData placement)
    {
        if (placement == null) return false;
        var defaults = new RecordStorePlacementSaveData();
        var changed = false;
        if (placement.albumRowX == null ||
            placement.albumRowX.Length != RecordStoreAlbumRowCount)
        {
            placement.albumRowX = (float[])defaults.albumRowX.Clone();
            changed = true;
        }
        if (placement.albumRowY == null ||
            placement.albumRowY.Length != RecordStoreAlbumRowCount)
        {
            placement.albumRowY = (float[])defaults.albumRowY.Clone();
            changed = true;
        }
        if (placement.albumRowScale == null ||
            placement.albumRowScale.Length != RecordStoreAlbumRowCount)
        {
            placement.albumRowScale =
                (float[])defaults.albumRowScale.Clone();
            changed = true;
        }
        for (var row = 0; row < RecordStoreAlbumRowCount; row++)
        {
            if (placement.albumRowScale[row] > 0f) continue;
            placement.albumRowScale[row] = defaults.albumRowScale[row];
            changed = true;
        }
        return changed;
    }

    private static bool EnsureRecordStoreCustomerWaypointPlacementData(
        RecordStorePlacementSaveData placement)
    {
        if (placement == null) return false;
        var defaults = new RecordStorePlacementSaveData();
        var changed = false;
        if (placement.customerWaypointX == null ||
            placement.customerWaypointX.Length !=
            RecordStoreCustomerWaypointCount)
        {
            placement.customerWaypointX =
                (float[])defaults.customerWaypointX.Clone();
            changed = true;
        }
        if (placement.customerWaypointY == null ||
            placement.customerWaypointY.Length !=
            RecordStoreCustomerWaypointCount)
        {
            placement.customerWaypointY =
                (float[])defaults.customerWaypointY.Clone();
            changed = true;
        }
        return changed;
    }

    private void SaveRecordStorePlacements()
    {
        EnsureRecordStorePlacementLoaded();
        PlayerPrefs.SetString(RecordStorePlacementSaveKey,
            JsonUtility.ToJson(recordStorePlacement));
        PlayerPrefs.Save();
    }

    private Rect RecordStorePlacementRect(int index)
    {
        EnsureRecordStorePlacementLoaded();
        var position = RecordStorePlacementPosition(index);
        var scale = Mathf.Max(.1f, RecordStorePlacementScale(index));
        var customerWaypoint =
            index >= RecordStoreCustomerWaypointPlacementStart &&
            index < RecordStorePosterPlacementIndex;
        if (customerWaypoint)
        {
            var half = RecordStoreCustomerWaypointHandleSize * .5f;
            var visibleCenter = new Vector2(
                Mathf.Clamp(position.x, half, 1180f - half),
                Mathf.Clamp(position.y, 60f + half, 760f - half));
            return new Rect(visibleCenter.x - half,
                visibleCenter.y - half,
                RecordStoreCustomerWaypointHandleSize,
                RecordStoreCustomerWaypointHandleSize);
        }
        if (RecordStoreIsPosterPlacement(index))
            return new Rect(position.x, position.y,
                RecordStorePosterStandWidth * scale,
                RecordStorePosterStandHeight * scale);
        var albumRow = index >= RecordStoreAlbumRowPlacementStart &&
                       index < RecordStoreCustomerWaypointPlacementStart;
        var width = albumRow ? RecordStoreAlbumRowWidth :
            index == 2 ? RecordStoreCounterWidth :
            index == 3 ? RecordStoreIdleOwnerWidth :
            RecordStoreShelfWidth;
        var height = albumRow ? RecordStoreAlbumRowHeight :
            index == 2 ? RecordStoreCounterHeight :
            index == 3 ? RecordStoreIdleOwnerHeight :
            RecordStoreShelfHeight;
        return new Rect(position.x, position.y, width * scale,
            height * scale);
    }

    private Vector2 RecordStorePlacementPosition(int index)
    {
        EnsureRecordStorePlacementLoaded();
        if (index == 0)
            return new Vector2(recordStorePlacement.leftX,
                recordStorePlacement.leftY);
        if (index == 1)
            return new Vector2(recordStorePlacement.rightX,
                recordStorePlacement.rightY);
        if (index == 2)
            return new Vector2(recordStorePlacement.counterX,
                recordStorePlacement.counterY);
        if (index == 3)
            return new Vector2(recordStorePlacement.ownerX,
                recordStorePlacement.ownerY);
        if (RecordStoreIsPosterPlacement(index))
        {
            var poster = index - RecordStorePosterPlacementIndex;
            return new Vector2(
                recordStorePlacement.marketingPosterX[poster],
                recordStorePlacement.marketingPosterY[poster]);
        }
        if (index >= RecordStoreCustomerWaypointPlacementStart &&
            index < RecordStorePosterPlacementIndex)
        {
            var waypoint = Mathf.Clamp(
                index - RecordStoreCustomerWaypointPlacementStart,
                0, RecordStoreCustomerWaypointCount - 1);
            return new Vector2(
                recordStorePlacement.customerWaypointX[waypoint],
                recordStorePlacement.customerWaypointY[waypoint]);
        }
        var row = Mathf.Clamp(index - RecordStoreAlbumRowPlacementStart,
            0, RecordStoreAlbumRowCount - 1);
        return new Vector2(recordStorePlacement.albumRowX[row],
            recordStorePlacement.albumRowY[row]);
    }

    private float RecordStorePlacementScale(int index)
    {
        EnsureRecordStorePlacementLoaded();
        if (index == 0) return recordStorePlacement.leftScale;
        if (index == 1) return recordStorePlacement.rightScale;
        if (index == 2) return recordStorePlacement.counterScale;
        if (index == 3) return recordStorePlacement.ownerScale;
        if (RecordStoreIsPosterPlacement(index))
            return recordStorePlacement.marketingPosterScale[
                index - RecordStorePosterPlacementIndex];
        if (index >= RecordStoreCustomerWaypointPlacementStart &&
            index < RecordStorePosterPlacementIndex) return 1f;
        var row = Mathf.Clamp(index - RecordStoreAlbumRowPlacementStart,
            0, RecordStoreAlbumRowCount - 1);
        return recordStorePlacement.albumRowScale[row];
    }

    private void ApplyRecordStorePlacement(int index, Vector2 position,
        float scale)
    {
        EnsureRecordStorePlacementLoaded();
        scale = Mathf.Clamp(scale, .1f, 3f);
        if (index == 0)
        {
            recordStorePlacement.leftX = Mathf.Round(position.x);
            recordStorePlacement.leftY = Mathf.Round(position.y);
            recordStorePlacement.leftScale = scale;
        }
        else if (index == 1)
        {
            recordStorePlacement.rightX = Mathf.Round(position.x);
            recordStorePlacement.rightY = Mathf.Round(position.y);
            recordStorePlacement.rightScale = scale;
        }
        else if (index == 2)
        {
            recordStorePlacement.counterX = Mathf.Round(position.x);
            recordStorePlacement.counterY = Mathf.Round(position.y);
            recordStorePlacement.counterScale = scale;
        }
        else if (index == 3)
        {
            recordStorePlacement.ownerX = Mathf.Round(position.x);
            recordStorePlacement.ownerY = Mathf.Round(position.y);
            recordStorePlacement.ownerScale = scale;
        }
        else if (RecordStoreIsPosterPlacement(index))
        {
            var poster = index - RecordStorePosterPlacementIndex;
            recordStorePlacement.marketingPosterX[poster] =
                Mathf.Round(position.x);
            recordStorePlacement.marketingPosterY[poster] =
                Mathf.Round(position.y);
            recordStorePlacement.marketingPosterScale[poster] = scale;
        }
        else if (index >= RecordStoreCustomerWaypointPlacementStart &&
                 index < RecordStorePosterPlacementIndex)
        {
            var waypoint = Mathf.Clamp(
                index - RecordStoreCustomerWaypointPlacementStart,
                0, RecordStoreCustomerWaypointCount - 1);
            recordStorePlacement.customerWaypointX[waypoint] =
                Mathf.Round(position.x);
            recordStorePlacement.customerWaypointY[waypoint] =
                Mathf.Round(position.y);
        }
        else
        {
            var row = Mathf.Clamp(index - RecordStoreAlbumRowPlacementStart,
                0, RecordStoreAlbumRowCount - 1);
            recordStorePlacement.albumRowX[row] = Mathf.Round(position.x);
            recordStorePlacement.albumRowY[row] = Mathf.Round(position.y);
            recordStorePlacement.albumRowScale[row] = scale;
        }
    }

    private void ResetRecordStorePlacement(int index)
    {
        var defaults = new RecordStorePlacementSaveData();
        Vector2 position;
        float scale;
        if (index == 0)
        {
            position = new Vector2(defaults.leftX, defaults.leftY);
            scale = defaults.leftScale;
        }
        else if (index == 1)
        {
            position = new Vector2(defaults.rightX, defaults.rightY);
            scale = defaults.rightScale;
        }
        else if (index == 2)
        {
            position = new Vector2(defaults.counterX, defaults.counterY);
            scale = defaults.counterScale;
        }
        else if (index == 3)
        {
            position = new Vector2(defaults.ownerX, defaults.ownerY);
            scale = defaults.ownerScale;
        }
        else if (RecordStoreIsPosterPlacement(index))
        {
            var poster = index - RecordStorePosterPlacementIndex;
            position = new Vector2(defaults.marketingPosterX[poster],
                defaults.marketingPosterY[poster]);
            scale = defaults.marketingPosterScale[poster];
        }
        else if (index >= RecordStoreCustomerWaypointPlacementStart &&
                 index < RecordStorePosterPlacementIndex)
        {
            var waypoint = Mathf.Clamp(
                index - RecordStoreCustomerWaypointPlacementStart,
                0, RecordStoreCustomerWaypointCount - 1);
            position = new Vector2(
                defaults.customerWaypointX[waypoint],
                defaults.customerWaypointY[waypoint]);
            scale = 1f;
        }
        else
        {
            var row = Mathf.Clamp(index - RecordStoreAlbumRowPlacementStart,
                0, RecordStoreAlbumRowCount - 1);
            position = new Vector2(defaults.albumRowX[row],
                defaults.albumRowY[row]);
            scale = defaults.albumRowScale[row];
        }
        ApplyRecordStorePlacement(index, position, scale);
    }

    private void PushRecordStorePlacementUndo(
        RecordStorePlacementSaveData snapshot)
    {
        if (snapshot == null) return;
        recordStorePlacementUndo.Push(snapshot.Clone());
        if (recordStorePlacementUndo.Count <= 100) return;
        var entries = recordStorePlacementUndo.ToArray();
        recordStorePlacementUndo.Clear();
        for (var index = Mathf.Min(99, entries.Length - 1);
             index >= 0; index--)
            recordStorePlacementUndo.Push(entries[index]);
    }

    private void HandleRecordStorePlacementEditInput()
    {
        var current = Event.current;
        if (current == null) return;
        if (!recordStorePlacementEditMode) return;

        if (current.type == EventType.MouseDown && current.button == 0)
        {
            var panel = RecordStorePlacementEditPanelRect();
            if (panel.Contains(current.mousePosition))
            {
                if (RecordStorePlacementEditExitRect(panel).Contains(
                        current.mousePosition))
                    SetRecordStorePlacementEditMode(false);
                current.Use();
                return;
            }

            recordStorePlacementSelected = -1;
            var hitOrder = new[]
            {
                RecordStorePosterPlacementIndex + 2,
                RecordStorePosterPlacementIndex + 1,
                RecordStorePosterPlacementIndex,
                15, 14, 13, 12,
                11, 10, 9, 8, 7, 6, 5, 4,
                2, 3, 1, 0
            };
            for (var orderIndex = 0;
                 orderIndex < RecordStorePlacementItemCount; orderIndex++)
            {
                var index = hitOrder[orderIndex];
                if (!RecordStorePlacementRect(index).Contains(
                        current.mousePosition)) continue;
                recordStorePlacementSelected = index;
                break;
            }
            recordStorePlacementDragging =
                recordStorePlacementSelected >= 0;
            recordStorePlacementDragChanged = false;
            if (recordStorePlacementDragging)
            {
                recordStorePlacementDragStartPointer =
                    current.mousePosition;
                recordStorePlacementDragStartPosition =
                    RecordStorePlacementPosition(
                        recordStorePlacementSelected);
                recordStorePlacementDragSnapshot =
                    recordStorePlacement.Clone();
            }
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDrag && current.button == 0 &&
            recordStorePlacementDragging)
        {
            if (!recordStorePlacementDragChanged)
            {
                PushRecordStorePlacementUndo(
                    recordStorePlacementDragSnapshot);
                recordStorePlacementDragChanged = true;
            }
            var position = recordStorePlacementDragStartPosition +
                           current.mousePosition -
                           recordStorePlacementDragStartPointer;
            ApplyRecordStorePlacement(recordStorePlacementSelected,
                position,
                RecordStorePlacementScale(recordStorePlacementSelected));
            current.Use();
            return;
        }

        if (current.type == EventType.MouseUp && current.button == 0)
        {
            if (recordStorePlacementDragChanged)
                SaveRecordStorePlacements();
            recordStorePlacementDragging = false;
            recordStorePlacementDragChanged = false;
            recordStorePlacementDragSnapshot = null;
            current.Use();
            return;
        }

        if (current.type != EventType.KeyDown) return;
        var saveModifier = current.control || current.command;
        if (saveModifier && current.keyCode == KeyCode.S)
        {
            SaveRecordStorePlacements();
            SetRecordStorePlacementMessage("ALL PLACEMENTS SAVED", 1.8f);
            current.Use();
            return;
        }
        if (saveModifier && current.keyCode == KeyCode.Z)
        {
            if (recordStorePlacementUndo.Count > 0)
            {
                recordStorePlacement = recordStorePlacementUndo.Pop();
                SaveRecordStorePlacements();
                SetRecordStorePlacementMessage("UNDO", 1.2f);
            }
            current.Use();
            return;
        }
        if (recordStorePlacementSelected < 0) return;

        var selected = recordStorePlacementSelected;
        var positionValue = RecordStorePlacementPosition(selected);
        var scaleValue = RecordStorePlacementScale(selected);
        var changed = false;
        var step = current.shift ? 5f : 1f;
        switch (current.keyCode)
        {
            case KeyCode.LeftArrow:
                positionValue.x -= step; changed = true; break;
            case KeyCode.RightArrow:
                positionValue.x += step; changed = true; break;
            case KeyCode.UpArrow:
                positionValue.y -= step; changed = true; break;
            case KeyCode.DownArrow:
                positionValue.y += step; changed = true; break;
            case KeyCode.LeftBracket:
                if (RecordStorePlacementSupportsScale(selected))
                {
                    scaleValue -= .02f; changed = true;
                }
                break;
            case KeyCode.RightBracket:
                if (RecordStorePlacementSupportsScale(selected))
                {
                    scaleValue += .02f; changed = true;
                }
                break;
            case KeyCode.R:
                PushRecordStorePlacementUndo(recordStorePlacement);
                ResetRecordStorePlacement(selected);
                SaveRecordStorePlacements();
                SetRecordStorePlacementMessage("SELECTED RESET", 1.2f);
                current.Use();
                return;
        }
        if (!changed && current.character == '[' &&
            RecordStorePlacementSupportsScale(selected))
        {
            scaleValue -= .02f;
            changed = true;
        }
        else if (!changed && current.character == ']' &&
                 RecordStorePlacementSupportsScale(selected))
        {
            scaleValue += .02f;
            changed = true;
        }
        if (!changed) return;
        PushRecordStorePlacementUndo(recordStorePlacement);
        ApplyRecordStorePlacement(selected, positionValue,
            Mathf.Round(Mathf.Clamp(scaleValue, .1f, 3f) * 100f) / 100f);
        SaveRecordStorePlacements();
        current.Use();
    }

    private void SetRecordStorePlacementEditMode(bool enabled)
    {
        if (recordStorePlacementEditMode == enabled) return;
        recordStorePlacementEditMode = enabled;
        recordStorePlacementDragging = false;
        recordStorePlacementDragChanged = false;
        recordStorePlacementDragSnapshot = null;
        if (enabled)
        {
            recordStorePlacementSelected = -1;
            SetRecordStorePlacementMessage("PLACEMENT EDIT MODE", 1.8f);
        }
        else
        {
            SaveRecordStorePlacements();
            recordStorePlacementSelected = -1;
            SetRecordStorePlacementMessage("PLACEMENT LOCKED", 1.8f);
        }
    }

    private void SetRecordStorePlacementMessage(string message,
        float duration)
    {
        recordStorePlacementEditMessage = message;
        recordStorePlacementEditMessageUntil =
            Time.unscaledTime + duration;
    }

    private void DrawRecordStorePlacementSelection()
    {
        if (recordStorePlacementSelected < 0) return;
        var rect = RecordStorePlacementRect(recordStorePlacementSelected);
        GUI.color = new Color(1f, .88f, .14f, 1f);
        DrawOutline(new Rect(rect.x - 3f, rect.y - 3f,
            rect.width + 6f, rect.height + 6f), 3f);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreCustomerWaypointHandles()
    {
        var markerStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset()
        };
        markerStyle.normal.textColor = Color.black;
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset()
        };
        labelStyle.normal.textColor = new Color(1f, .9f, .25f);

        for (var waypoint = 0; waypoint <
             RecordStoreCustomerWaypointCount; waypoint++)
        {
            var index = RecordStoreCustomerWaypointPlacementStart +
                        waypoint;
            var rect = RecordStorePlacementRect(index);
            GUI.color = new Color(1f, .82f, .12f, .94f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, (waypoint + 1).ToString(), markerStyle);
            var label = waypoint == 0 ? "DOOR" :
                waypoint == 1 ? "LEFT SHELF" :
                waypoint == 2 ? "RIGHT SHELF" : "COUNTER";
            GUI.Label(new Rect(rect.center.x - 48f, rect.y - 18f,
                96f, 16f), label, labelStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordStorePlacementEditPanel()
    {
        var panel = RecordStorePlacementEditPanelRect();
        GUI.color = new Color(.008f, .009f, .018f, .94f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .78f, .12f, .96f);
        DrawOutline(panel, 2f);

        var title = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = new Color(1f, .88f, .28f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 8f,
            panel.width - 76f, 22f), "RECORD STORE PLACEMENT · F8",
            title);

        var exitStyle = new GUIStyle(title)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8
        };
        var exit = RecordStorePlacementEditExitRect(panel);
        GUI.color = new Color(.18f, .07f, .08f, .95f);
        GUI.DrawTexture(exit, whiteTexture);
        GUI.color = new Color(1f, .45f, .25f, .9f);
        DrawOutline(exit, 1f);
        GUI.color = Color.white;
        if (GUI.Button(exit, "EXIT", exitStyle))
            SetRecordStorePlacementEditMode(false);

        var body = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            wordWrap = false,
            richText = false
        };
        body.normal.textColor = new Color(.86f, .88f, .96f);
        var selected = recordStorePlacementSelected;
        var selectedName = RecordStoreIsPosterPlacement(selected)
            ? "MARKETING POSTER " +
              (selected - RecordStorePosterPlacementIndex + 1) :
            selected == 2 ? "COUNTER" :
            selected == 3 ? "OWNER" :
            selected >= RecordStoreCustomerWaypointPlacementStart
                ? "CUSTOMER · " +
                  (selected == RecordStoreCustomerWaypointPlacementStart
                      ? "DOOR"
                      : selected ==
                        RecordStoreCustomerWaypointPlacementStart + 1
                          ? "LEFT SHELF"
                          : selected ==
                            RecordStoreCustomerWaypointPlacementStart + 2
                              ? "RIGHT SHELF"
                              : "COUNTER")
                :
            selected >= RecordStoreAlbumRowPlacementStart
                ? string.Format("SHELF {0} · ALBUM ROW {1}",
                    (selected - RecordStoreAlbumRowPlacementStart) / 4 + 1,
                    (selected - RecordStoreAlbumRowPlacementStart) % 4 + 1)
                : "SHELF " + (selected + 1);
        var details = selected >= 0
            ? string.Format("Selected: {0}\nX: {1:0}\nY: {2:0}\nScale: {3:0.00}",
                selectedName, RecordStorePlacementPosition(selected).x,
                RecordStorePlacementPosition(selected).y,
                RecordStorePlacementScale(selected))
            : "Selected: NONE\nX: --\nY: --\nScale: --";
        GUI.Label(new Rect(panel.x + 12f, panel.y + 34f,
            panel.width - 24f, 76f), details, body);

        var help = new GUIStyle(body) { fontSize = 8 };
        help.normal.textColor = new Color(.56f, .62f, .76f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 112f,
            panel.width - 24f, 48f),
            "DRAG · ARROWS 1PX · SHIFT 5PX\n[ ] SCALE · R RESET\nCTRL/CMD+S SAVE · CTRL/CMD+Z UNDO", help);
        if (!string.IsNullOrEmpty(recordStorePlacementEditMessage) &&
            Time.unscaledTime < recordStorePlacementEditMessageUntil)
        {
            GUI.color = new Color(.58f, 1f, .15f);
            GUI.Label(new Rect(panel.x + 12f, panel.yMax - 22f,
                panel.width - 24f, 18f), recordStorePlacementEditMessage,
                help);
        }
        GUI.color = Color.white;
    }

    private static Rect RecordStorePlacementEditPanelRect()
    {
        return new Rect(908f, 78f, 254f, 188f);
    }

    private static Rect RecordStorePlacementEditExitRect(Rect panel)
    {
        return new Rect(panel.xMax - 58f, panel.y + 7f, 48f, 22f);
    }
}
